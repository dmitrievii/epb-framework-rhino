using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 6C.9: one physical mixed-service plant, with a single carrier ledger.
/// This is a source-verified physical accounting bridge, NOT a spurious
/// normative allocation of generator purchases to heating vs DHW.
/// </summary>
public sealed record H5056UnifiedSharedPlantResult(
    H5056HeatingDhwResult H5056,
    H5050EnergyCarrierLedger H5050,
    string PhysicalStorageId,
    string Proof,
    bool ServiceSpecificH5056CarrierAttributionClosed);

public static class H5056UnifiedStorageSharedPlantClosure
{
    private static void Check(bool ok,string code,string detail)
    {
        if(!ok) throw new InvalidOperationException("EN15316-5-6C9-"+code+": "+detail);
    }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static MonthlyValues<EnergyKWh> Monthly(Func<int,double> f)=>
        new(Enumerable.Range(0,12).Select(f));
    private static H5050EnergyCarrier ParseCarrier(string s)=>s switch
    {
        "Electricity"=>H5050EnergyCarrier.Electricity,
        "GaseousFuel"=>H5050EnergyCarrier.GaseousFossil,
        "LiquidFuel"=>H5050EnergyCarrier.LiquidFossil,
        "SolidFuel"=>H5050EnergyCarrier.SolidBiogenic,
        "DistrictHeat"=>H5050EnergyCarrier.DistrictHeatNonRenewable,
        _=>throw new InvalidOperationException("EN15316-5-6C9-CARRIER: unsupported device fuel "+s)
    };
    private static double OldCarrier(H5056MonthlySystemLedger l,H5050EnergyCarrier c,int m)=>c switch
    {
        H5050EnergyCarrier.Electricity=>l.GenerationFinalEnergyElectricityHeating[m]+l.GenerationFinalEnergyElectricityDhw[m],
        H5050EnergyCarrier.GaseousFossil=>l.GenerationFinalEnergyGaseousHeating[m]+l.GenerationFinalEnergyGaseousDhw[m],
        H5050EnergyCarrier.LiquidFossil=>l.GenerationFinalEnergyLiquidFossilHeating[m]+l.GenerationFinalEnergyLiquidFossilDhw[m],
        H5050EnergyCarrier.SolidBiogenic=>l.GenerationFinalEnergySolidBiogenicHeating[m]+l.GenerationFinalEnergySolidBiogenicDhw[m],
        _=>0
    };

    public static H5056UnifiedSharedPlantResult Apply(
        H5056HeatingDhwResult original,H5050EnergyCarrierLedger oldLedger,
        EawUnifiedStoragePhysicalEvidence physical,H5056UnifiedStorageAtomicBinding binding,
        H5056HeatingDhwDefinition frozenDefinition,
        IReadOnlyList<H5050NativeHeatPumpCandidate>? verifiedHeatPumps = null,
        IReadOnlyList<H5050NativeBoilerCandidate>? verifiedBoilers = null,
        IReadOnlyList<H5050NativeChpCandidate>? verifiedChps = null)
        => ApplyCore(original,oldLedger,physical,binding,frozenDefinition,verifiedHeatPumps,verifiedBoilers,verifiedChps,false);

    internal static H5056UnifiedSharedPlantResult ApplyNationalConversion(
        H5056HeatingDhwResult original,H5050EnergyCarrierLedger oldLedger,
        EawUnifiedStoragePhysicalEvidence physical,H5056UnifiedStorageAtomicBinding binding,
        H5056HeatingDhwDefinition frozenDefinition,H5050NativeHeatPumpCandidate heatPump,H5050NativeBoilerCandidate boiler)
        => ApplyCore(original,oldLedger,physical,binding,frozenDefinition,new[]{heatPump},new[]{boiler},null,true);

    private static H5056UnifiedSharedPlantResult ApplyCore(
        H5056HeatingDhwResult original,H5050EnergyCarrierLedger oldLedger,
        EawUnifiedStoragePhysicalEvidence physical,H5056UnifiedStorageAtomicBinding binding,
        H5056HeatingDhwDefinition frozenDefinition,
        IReadOnlyList<H5050NativeHeatPumpCandidate>? verifiedHeatPumps,
        IReadOnlyList<H5050NativeBoilerCandidate>? verifiedBoilers,
        IReadOnlyList<H5050NativeChpCandidate>? verifiedChps, bool nationalConversion)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(oldLedger);
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(frozenDefinition);
        physical.Validate();
        Check(binding.Scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate,
            "SCENARIO","only installed plant actual-climate states can settle");
        Check(binding.ZoneId==physical.ZoneId&&binding.ZoneId==frozenDefinition.ZoneId&&
              binding.PhysicalStorageId==physical.PhysicalStorageId&&
              binding.FrozenTopologyEvidence==physical.FrozenSourceEvidence&&
              !string.IsNullOrWhiteSpace(binding.SystemId),"IDENTITY","unmatched frozen zone / physical storage / topology");
        Check(original.Zones.Count==1&&original.PreBalance.Zones.Count==1&&
            original.Zones[0].ZoneId==binding.ZoneId&&original.PreBalance.Zones[0].ZoneId==binding.ZoneId,
            "ZONE","single exclusively owned zone required; shared-zone systems need separate ownership evidence");
        physical.RequireNationalPostingBoundary(binding.Scenario==H5050ScenarioKind.RealReferenceClimate
            ? ClimateBasis.Reference : ClimateBasis.Site);
        var zone=original.Zones[0];
        Check(zone.FinalBalance!=null&&zone.AuxiliaryEnergy!=null&&zone.Section17Indicators!=null&&
            zone.PhysicalHeatingGeneration==null&&
            zone.ExecutionProfileId==H5056ExecutionProfiles.ReconciledProduction.ProfileId,
            "H5056","existing H5056 source-exact production result required");
        Check(physical.Months.Any(x=>x.HeatingDeliveredKwh>0)&&physical.Months.Any(x=>x.DhwDeliveredKwh>0),
            "SHARED","both real heating and DHW outputs must exist");
        Check(frozenDefinition.StorageTopology.Count(x=>x.PhysicalStorageId==physical.PhysicalStorageId)==1&&
            frozenDefinition.StorageTopology.Count==1&&
            frozenDefinition.HeatingStorageAuthoring?.PhysicalStorageId==physical.PhysicalStorageId,
            "STORAGE-OWNER","all replaced tank losses must belong to exactly the same physical tank");
        Check(binding.Devices is {Count:>0}&&
            binding.Devices.All(x=>x!=null&&!string.IsNullOrWhiteSpace(x.DeviceId)&&
                !string.IsNullOrWhiteSpace(x.FrozenGeneratorEvidence))&&
            binding.Devices.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==binding.Devices.Count,
            "DEVICES","generator identities incomplete/duplicated");
        var solarIds=physical.Months.SelectMany(x=>x.SolarAcceptedHeatByDeviceKwh.Keys)
            .ToHashSet(StringComparer.Ordinal);
        var nonSolarIds=physical.Months.SelectMany(x=>x.SourceAcceptedHeatByDeviceKwh.Keys)
            .Where(x=>!solarIds.Contains(x)).Distinct(StringComparer.Ordinal)
            .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Check(nonSolarIds.SequenceEqual(binding.Devices.Select(x=>x.DeviceId).OrderBy(x=>x,StringComparer.Ordinal)),
            "DEVICE-COVERAGE","generator sources do not match frozen physical devices");
        var hp=(verifiedHeatPumps??Array.Empty<H5050NativeHeatPumpCandidate>())
            .Where(x=>x.Scenario==binding.Scenario).ToArray();
        var boilers=(verifiedBoilers??Array.Empty<H5050NativeBoilerCandidate>())
            .Where(x=>x.Scenario==binding.Scenario).ToArray();
        var chps=(verifiedChps??Array.Empty<H5050NativeChpCandidate>())
            .Where(x=>x.Scenario==binding.Scenario).ToArray();
        Check(chps.Select(x=>x.GeneratorId).Distinct(StringComparer.Ordinal).Count()==chps.Length &&
            chps.All(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                x.StorageId==physical.PhysicalStorageId&&x.Year==physical.Year&&
                binding.Devices.Any(d=>d.DeviceId==x.GeneratorId&&d.Carrier==x.FuelCarrier)),
            "CHP-OWNER","CHP must be generated by the exact frozen storage/zone/plant device");
        Check(chps.Select(x=>x.ElectricalBusId).Distinct(StringComparer.Ordinal).Count()==chps.Length,
            "CHP-BUS","Multiple CHP units sharing one bus require explicit meter reconciliation");
        Check(hp.All(x=>x.Source.StartsWith(nationalConversion?"H5056:REF7T:COMPARATIVE_HP:":"EN15316-4-2:PHYSICAL_VERIFIED:",StringComparison.Ordinal))&&
            boilers.All(x=>x.Source.StartsWith(nationalConversion?"H5056:REF7T:COMBINED_BOILER:":"EN15316-4-1:PHYSICAL_VERIFIED:",StringComparison.Ordinal)),
            "SOURCE-PROOF","dispatch receipts must originate from validated native generators");
        Check(hp.All(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
            binding.Devices.Any(d=>d.DeviceId==x.HeatPumpGeneratorId)&&
            (x.BackupGeneratorId==null||binding.Devices.Any(d=>d.DeviceId==x.BackupGeneratorId)))&&
            boilers.All(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                binding.Devices.Any(d=>d.DeviceId==x.GeneratorId)),
            "SOURCE-COVERAGE","unclaimed native generator evidence detected");
        foreach(var d in binding.Devices)
        {
            var pumps=hp.Where(x=>x.HeatPumpGeneratorId==d.DeviceId).ToArray();
            var backups=hp.Where(x=>x.BackupGeneratorId==d.DeviceId).ToArray();
            var standalone=boilers.Where(x=>x.GeneratorId==d.DeviceId).ToArray();
            var cogen=chps.Where(x=>x.GeneratorId==d.DeviceId).ToArray();
            Check(pumps.Length+backups.Length+standalone.Length+cogen.Length==1,"SOURCE-VERIFICATION",
                "each generator must match exactly one independently computed native candidate");
            for(int m=0;m<12;m++)
            {
                var p=physical.Months[m];
                var receipts=p.DeviceCarrierReceipts.Where(x=>x.DeviceId==d.DeviceId).ToArray();
                Check(receipts.Length==1&&ParseCarrier(receipts[0].Carrier)==d.Carrier,
                    "RECEIPT","missing/duplicated device receipt");
                var f=receipts[0].FinalInputKwh;
                var q=p.SourceAcceptedHeatByDeviceKwh.GetValueOrDefault(d.DeviceId);
                Check(Near(f+d.EnvironmentalHeatKwh[m],q+d.GenerationLossKwh[m]+d.ElectricalCoproductKwh[m])&&
                    d.EnvironmentalHeatKwh[m]>=0&&double.IsFinite(d.GenerationLossKwh[m]),
                    "FIRST-LAW","generator carrier/environment/output/loss do not close");
                if(pumps.Length==1)
                    Check(d.Carrier==H5050EnergyCarrier.Electricity&&
                        Near(q,pumps[0].HeatPumpUsefulKwh[m])&&Near(f,pumps[0].CompressorElectricityKwh[m])&&
                        Near(d.EnvironmentalHeatKwh[m],pumps[0].SourceExtractionKwh[m])&&Near(d.GenerationLossKwh[m],0),
                        "HP-PROOF","source-native HP candidate disagrees with tank");
                else if(backups.Length==1)
                    Check(d.Carrier==backups[0].BackupCarrier&&
                        Near(q,backups[0].BackupUsefulKwh[m])&&Near(f,backups[0].BackupFuelKwh[m])&&
                        Near(d.EnvironmentalHeatKwh[m],0)&&Near(d.GenerationLossKwh[m],f-q),
                        "BACKUP-PROOF","source-native backup candidate disagrees with tank");
                else if(cogen.Length==1)
                    Check(d.Carrier==cogen[0].FuelCarrier&&
                        Near(q,cogen[0].UsefulHeat[m])&&Near(f,cogen[0].FuelInput[m])&&
                        Near(d.EnvironmentalHeatKwh[m],0)&&
                        Near(d.GenerationLossKwh[m],cogen[0].GenerationLoss[m])&&
                        Near(d.ElectricalCoproductKwh[m],cogen[0].GrossElectricity[m]),
                        "CHP-PROOF","EN15316-4-4 independently calculated fuel, tank heat, coproduct and losses disagree");
                else
                    Check(d.Carrier==standalone[0].Carrier&&
                        Near(q,standalone[0].GeneratorUsefulKilowattHours[m])&&Near(f,standalone[0].FuelKilowattHours[m])&&
                        Near(d.EnvironmentalHeatKwh[m],0)&&Near(d.GenerationLossKwh[m],f-q),
                        "BOILER-PROOF","source-native boiler candidate disagrees with tank");
            }
        }
        // CHP internal auxiliary pump and storage hydraulic pump are independent
        // physical devices. The same physical pump can never be billed twice.
        var physicalPumpIds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var c in chps)
          foreach(var pumpId in c.AuxiliaryDeviceIds)
            Check(physicalPumpIds.Add(pumpId) && binding.Devices.All(d=>d.DeviceId!=pumpId),
                "CHP-AUX-OWNER","CHP auxiliary identity collides with another plant device/pump");
        var oldServiceRows=oldLedger.Flows.Where(x=>!x.IsExport&&
            x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater).ToArray();
        Check(oldServiceRows.Any(x=>x.Use==H5050EnergyUse.SpaceHeating)&&
            oldServiceRows.Any(x=>x.Use==H5050EnergyUse.DomesticHotWater),
            "OLD-OWNER","both pre-existing services must be uniquely identifiable");
        Check(oldServiceRows.Length>0&&oldServiceRows.All(x=>x.SourceId.StartsWith(
            "ÖNORM H 5056-1:2025-10 source-exact ",StringComparison.Ordinal))&&
            oldServiceRows.GroupBy(x=>(x.Use,x.Carrier)).All(x=>x.Count()==1)&&
            oldServiceRows.Select(x=>x.Carrier).Distinct().OrderBy(x=>x)
                .SequenceEqual(binding.Devices.Select(x=>x.Carrier).Distinct().OrderBy(x=>x))&&
            oldServiceRows.All(x=>binding.Devices.Any(d=>d.Carrier==x.Carrier)),
            "OLD-OWNER","old heating and DHW source rows must be exclusively source-exact and nonambiguous");
        foreach(var c in binding.Devices.Select(x=>x.Carrier).Distinct())
        for(int m=0;m<12;m++)
            Check(Near(oldServiceRows.Where(x=>x.Carrier==c).Sum(x=>x.EnergyKilowattHours[m]),
                OldCarrier(zone.Ledger,c,m)),"OLD-REPLAY","old device carrier rows mismatch original H5056 monthly records");
        var oldAuxRows=oldLedger.Flows.Where(x=>!x.IsExport&&x.Use==H5050EnergyUse.HeatingAuxiliary&&
            x.Carrier==H5050EnergyCarrier.Electricity).ToArray();
        Check(oldAuxRows.Length==1&&zone.AuxiliaryEnergy!=null,
            "AUX-OWNER","unique heating/DHW auxiliary row required");
        var oldAux=oldAuxRows[0];
        var oldComponents=oldAux.NativeAuxiliaryComponents;
        var gen=oldComponents.Where(x=>x.SourceComponentPath==$"H5056/{binding.ZoneId.Value}/HEATING_GENERATION").ToArray();
        Check(gen.Length==1,"AUX-OWNER","unique physical generator auxiliary component required");
        // Do not silently remove unrelated storage, circulation or DHW pumps.
        var otherPump=oldComponents.Where(x=>x.SourceComponentPath!=gen[0].SourceComponentPath)
            .Where(x=>x.SourceComponentPath.Contains("STORAGE",StringComparison.OrdinalIgnoreCase)||
                x.SourceComponentPath.Contains("SOLAR",StringComparison.OrdinalIgnoreCase)||
                x.SourceComponentPath.Contains("HEAT_PUMP",StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(otherPump.All(x=>Near(x.MonthlyKilowattHours.AnnualSum,0)),"PUMP-OWNER",
            "shared plant already billed by another storage/solar/HP pump");
        for(int m=0;m<12;m++)
            Check(Near(gen[0].MonthlyKilowattHours[m],zone.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m])&&
                oldAux.EnergyKilowattHours[m]+1e-9>=gen[0].MonthlyKilowattHours[m],
                "OLD-AUX","old pump cannot be replaced source-exactly");
        var fuelByCarrier=binding.Devices.Select(x=>x.Carrier).Distinct().ToDictionary(x=>x,
            x=>Monthly(m=>physical.Months[m].DeviceCarrierReceipts.Where(r=>ParseCarrier(r.Carrier)==x).Sum(r=>r.FinalInputKwh)));
        var legacyChp=oldLedger.Flows.Where(x=>x.Use==H5050EnergyUse.OnSiteGeneration &&
            x.IsExport && x.Carrier==H5050EnergyCarrier.Electricity).ToArray();
        if(chps.Length>0)
            Check(legacyChp.Length<=1 && legacyChp.All(x=>x.SourceId.StartsWith(
                "ÖNORM H 5056-1:2025-10 CHP electrical yield",StringComparison.Ordinal)),
                "CHP-OLD-ELECTRIC","Existing CHP electrical row is not exclusively replaceable");
        var newFlows=oldLedger.Flows.Where(x=>
            (x.IsExport || (x.Use!=H5050EnergyUse.SpaceHeating&&
                x.Use!=H5050EnergyUse.DomesticHotWater&&x.Use!=H5050EnergyUse.HeatingAuxiliary)) &&
            !(chps.Length>0&&x.Use==H5050EnergyUse.OnSiteGeneration)).ToList();
        foreach(var c in fuelByCarrier.Keys.OrderBy(x=>x))
            newFlows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.SharedHeatingDhwPlant,c,fuelByCarrier[c],
                $"EN15316-5-6C9 physical unified plant {physical.PhysicalStorageId}; device receipts: "+
                string.Join(",",binding.Devices.Where(d=>d.Carrier==c).Select(d=>d.DeviceId))));
        if(chps.Length>0)
        {
            var gross=Monthly(m=>chps.Sum(c=>c.GrossElectricity[m]));
            newFlows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.OnSiteGeneration,
                H5050EnergyCarrier.Electricity,gross,
                "EN15316-4-4:2017/Stage6D3 source-exact gross CHP electricity; buses: "+
                string.Join(",",chps.Select(c=>c.ElectricalBusId)),true));
        }
        // Preserve unrelated H5056 pumps, overwrite ONLY the verified generator component.
        var physicalTankPumps=Monthly(m=>physical.Months[m].PumpElectricKwh);
        var chpAuxiliaries=Monthly(m=>chps.Sum(c=>c.AuxiliaryElectricity[m]));
        var newPump=Monthly(m=>physicalTankPumps[m]+chpAuxiliaries[m]);
        var preserved=Monthly(m=>oldAux.EnergyKilowattHours[m]-gen[0].MonthlyKilowattHours[m]);
        var newAux=Monthly(m=>preserved[m]+newPump[m]);
        var newComponents=oldComponents.Where(x=>x.SourceComponentPath!=gen[0].SourceComponentPath).ToList();
        newComponents.Add(new H5050NativeAuxiliaryComponent(
            $"EN15316-5/{physical.PhysicalStorageId}/SHARED_PLANT_PUMP","STORAGE",
            physicalTankPumps,"EN15316-5 physical tank/source pumps, exclusive owner",true));
        foreach(var c in chps)
            newComponents.Add(new H5050NativeAuxiliaryComponent(
                $"EN15316-4-4/{c.GeneratorId}/INTERNAL_AUXILIARY","CHP_GENERATOR",
                c.AuxiliaryElectricity,
                "EN15316-4-4:2017 §6.4.3; frozen device IDs: "+string.Join(",",c.AuxiliaryDeviceIds),true));
        if(newAux.AnnualSum>1e-10)
            newFlows.Add(oldAux with {EnergyKilowattHours=newAux,NativeAuxiliaryComponents=newComponents});
        var audit=new H5050SharedHeatingDhwPlantEvidence(
            physical.PhysicalStorageId,binding.ZoneId.Value,binding.Scenario.ToString(),
            Monthly(m=>physical.Months[m].HeatingDeliveredKwh),
            Monthly(m=>physical.Months[m].DhwDeliveredKwh),
            Monthly(m=>physical.Months[m].StorageLossKwh),
            Monthly(m=>physical.Months[m].FinalStorageKwh-physical.Months[m].InitialStorageKwh),
            Monthly(m=>physical.Months[m].SolarAcceptedKwh),
            Monthly(m=>binding.Devices.Sum(d=>d.EnvironmentalHeatKwh[m])),
            Monthly(m=>binding.Devices.Sum(d=>d.GenerationLossKwh[m])),
            physicalTankPumps,binding.Devices.Select(x=>x.DeviceId).ToArray(),binding.FrozenTopologyEvidence,false);
        for(int m=0;m<12;m++)
        {
            var f=fuelByCarrier.Sum(x=>x.Value[m]);
            Check(Near(f+audit.EnvironmentalHeat[m]+audit.SolarAccepted[m],
                audit.DeliveredHeating[m]+audit.DeliveredDhw[m]+audit.StorageLoss[m]+
                audit.StoredEnergyChange[m]+audit.GenerationLoss[m]+
                chps.Sum(c=>c.GrossElectricity[m])) ,
                "JOINT-FIRST-LAW","joint multi-source thermal and carrier balance not conserved in month "+(m+1));
            Check(Near(newFlows.Where(x=>!x.IsExport && x.Use==H5050EnergyUse.SharedHeatingDhwPlant)
                .Sum(x=>x.EnergyKilowattHours[m]),f),"JOINT-CARRIER","plant imported energy differs from device fuel");
            Check(Near(oldLedger.Flows.Where(x=>x.Use!=H5050EnergyUse.SpaceHeating&&
                x.Use!=H5050EnergyUse.DomesticHotWater&&x.Use!=H5050EnergyUse.HeatingAuxiliary&&
                !(chps.Length>0&&x.Use==H5050EnergyUse.OnSiteGeneration))
                .Sum(x=>x.EnergyKilowattHours[m]),
                newFlows.Where(x=>x.Use!=H5050EnergyUse.SharedHeatingDhwPlant&&
                x.Use!=H5050EnergyUse.HeatingAuxiliary&&
                !(chps.Length>0&&x.Use==H5050EnergyUse.OnSiteGeneration)).Sum(x=>x.EnergyKilowattHours[m])),
                "FOREIGN","unrelated carrier rows changed");
        }
        // This ledger is a single transaction. Its carrier totals are suitable
        // for technical H5050 aggregation, but national per-service H5056 HEB/HTEB
        // are NOT certified, therefore the original H5056 is not altered/falsified.
        var result=oldLedger with {
            Flows=newFlows.ToArray(),
            SharedHeatingDhwPlantEvidence=oldLedger.SharedHeatingDhwPlantEvidence.Concat(new[]{audit}).ToArray()
        };
        Check(result.Flows.All(x=>x.Use!=H5050EnergyUse.SpaceHeating&&
            x.Use!=H5050EnergyUse.DomesticHotWater || x.IsExport),
            "DOUBLE-POST","some old thermal generation row survived replacement");
        return new H5056UnifiedSharedPlantResult(original,result,physical.PhysicalStorageId,
            nationalConversion ? "H5056-REF7T-COMPARATIVE-CONVERSION-UNDIVIDED-PLANT; H5056-SERVICE-ATTRIBUTION-OPEN" : chps.Length>0
                ? "EN15316-4-4-6D3-CHP-COGENERATION-AND-EN15316-5-STORAGE-ATOMIC-H5050; H5056-SERVICE-ATTRIBUTION-OPEN"
                : "EN15316-5-6C9-UNDIVIDED-PLANT-ACCOUNTING; H5056-SERVICE-ATTRIBUTION-OPEN",false);
    }
}
