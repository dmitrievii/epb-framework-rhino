using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 6C.8: a SOURCE-EXACT and SERVICE-EXCLUSIVE atomic candidate.
/// No input apportions mixed-tank discharge to generators.  Each device reports
/// its independently calculated carrier, ambient-source heat, and conversion loss.
/// A heating+DHW shared tank is intentionally NOT assigned fictitious service fuel.
/// </summary>
public sealed record H5056UnifiedStorageDeviceBinding(
    string DeviceId, H5050EnergyCarrier Carrier,
    MonthlyValues<EnergyKWh> EnvironmentalHeatKwh,
    MonthlyValues<EnergyKWh> GenerationLossKwh,
    string FrozenGeneratorEvidence)
{
    /// <summary>CHP electricity is a co-product, not a thermal generation loss.</summary>
    public MonthlyValues<EnergyKWh> ElectricalCoproductKwh { get; init; } = MonthlyValues<EnergyKWh>.Zero;
}

public sealed record H5056UnifiedStorageAtomicBinding(
    H5050ScenarioKind Scenario, ZoneId ZoneId, string PhysicalStorageId,
    string SystemId, IReadOnlyList<H5056UnifiedStorageDeviceBinding> Devices,
    string FrozenTopologyEvidence);

public sealed record H5056UnifiedStorageAtomicResult(
    H5056HeatingDhwResult H5056, H5050EnergyCarrierLedger H5050,
    string PhysicalStorageId, IReadOnlyList<string> ReplacedDeviceIds,
    string Proof);

/// <summary>
/// The only atomic posting entry point: validate ownership and the physical
/// source/energy identities, create a candidate H5056 state, rebuild H5050,
/// then independently compare every carrier, service and monthly source receipt.
/// On failure NO mutation occurs. At present only heating-only (not shared DHW)
/// source-exact plants can be posted without a new regulatory service allocation.
/// </summary>
public static class H5056UnifiedStorageAtomicClosure
{
    private static void Require(bool ok,string id,string message)
    { if(!ok) throw new InvalidOperationException("EN15316-5-6C8-"+id+": "+message); }
    private static bool Close(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static MonthlyValues<EnergyKWh> Monthly(Func<int,double> get) =>
        new(Enumerable.Range(0,12).Select(get));
    private static H5050EnergyCarrier ResolveCarrier(string c)=> c switch
    {
        "Electricity"=>H5050EnergyCarrier.Electricity,
        "GaseousFuel"=>H5050EnergyCarrier.GaseousFossil,
        "LiquidFuel"=>H5050EnergyCarrier.LiquidFossil,
        "SolidFuel"=>H5050EnergyCarrier.SolidBiogenic,
        "DistrictHeat"=>H5050EnergyCarrier.DistrictHeatNonRenewable,
        _=>throw new InvalidOperationException("EN15316-5-6C8-CARRIER: unsupported source-specific carrier "+c)
    };
    private static MonthlyValues<EnergyKWh> CarrierOf(H5056MonthlySystemLedger l,H5050EnergyCarrier c)=>c switch
    {
        H5050EnergyCarrier.Electricity=>l.GenerationFinalEnergyElectricityHeating,
        H5050EnergyCarrier.GaseousFossil=>l.GenerationFinalEnergyGaseousHeating,
        H5050EnergyCarrier.LiquidFossil=>l.GenerationFinalEnergyLiquidFossilHeating,
        H5050EnergyCarrier.SolidBiogenic=>l.GenerationFinalEnergySolidBiogenicHeating,
        _=>MonthlyValues<EnergyKWh>.Zero
    };
    public static H5056UnifiedStorageAtomicResult Apply(
        H5056HeatingDhwResult original,H5050EnergyCarrierLedger originalLedger,
        EawUnifiedStoragePhysicalEvidence physical,H5056UnifiedStorageAtomicBinding binding,
        H5056HeatingDhwDefinition frozenDefinition,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> replay,
        IReadOnlyList<H5050NativeHeatPumpCandidate>? verifiedHeatPumps = null,
        IReadOnlyList<H5050NativeBoilerCandidate>? verifiedBoilers = null)
    {
        ArgumentNullException.ThrowIfNull(original);ArgumentNullException.ThrowIfNull(originalLedger);
        ArgumentNullException.ThrowIfNull(physical);ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(frozenDefinition);ArgumentNullException.ThrowIfNull(replay);
        physical.Validate();
        Require(binding.Scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate,
            "SCENARIO","only real climate state can post actual authored plant");
        Require(binding.ZoneId==physical.ZoneId&&binding.ZoneId==frozenDefinition.ZoneId&&
            binding.PhysicalStorageId==physical.PhysicalStorageId&&
            binding.FrozenTopologyEvidence==physical.FrozenSourceEvidence&&
            !string.IsNullOrWhiteSpace(binding.SystemId),"IDENTITY","tank, scenario, zone and frozen plant do not match");
        Require(original.Zones.Count==1&&original.PreBalance.Zones.Count==1&&
            original.Zones[0].ZoneId==binding.ZoneId&&
            original.PreBalance.Zones[0].ZoneId==binding.ZoneId,
            "ZONE","plant-exclusive single zone and canonical prebalance required");
        physical.RequireNationalPostingBoundary(binding.Scenario==H5050ScenarioKind.RealReferenceClimate
            ? ClimateBasis.Reference : ClimateBasis.Site);
        var zone=original.Zones[0];
        Require(zone.FinalBalance is not null&&zone.AuxiliaryEnergy is not null&&zone.Section17Indicators is not null&&
            zone.PhysicalHeatingGeneration is null&&
            zone.ExecutionProfileId==H5056ExecutionProfiles.ReconciledProduction.ProfileId,
            "H5056","source-closed original national balance and generator diagnostics required");
        // Neither physical discharge nor input fuel is allocated between two services.
        Require(physical.Months.All(x=>Close(x.DhwDeliveredKwh,0)&&Close(x.SolarAcceptedKwh+x.NonSolarAcceptedKwh-
            x.HeatingDeliveredKwh-x.StorageLossKwh+x.InitialStorageKwh-x.FinalStorageKwh,0)) &&
            Close(zone.UsefulDhwHeatDemandKilowattHours.AnnualSum,0) &&
            Close(zone.FinalBalance!.DhwComponentKilowattHours.AnnualSum,0) &&
            Close(zone.Ledger.DhwStorageLosses.AnnualSum,0) &&
            Close(zone.Ledger.DhwGenerationLosses.AnnualSum,0),
            "SHARED-SERVICE","heating+DHW tank requires independently sourced normative carrier service allocation; none is inferred");
        Require(frozenDefinition.HeatingStorageAuthoring is not null&&
            frozenDefinition.HeatingStorageAuthoring.PhysicalStorageId==physical.PhysicalStorageId &&
            frozenDefinition.StorageTopology.Count(x=>x.PhysicalStorageId==physical.PhysicalStorageId)==1 &&
            frozenDefinition.StorageTopology.Count<=1,
            "STORAGE-OWNER","H5056 storage-loss row is not exclusively attributed to the same physical tank");
        Require(binding.Devices is {Count: >0} &&
            binding.Devices.All(x=>x is not null && !string.IsNullOrWhiteSpace(x.DeviceId)&&
                !string.IsNullOrWhiteSpace(x.FrozenGeneratorEvidence)) &&
            binding.Devices.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==binding.Devices.Count,
            "DEVICES","all non-solar generators need distinct frozen physical identities");
        var nonSolar=physical.Months.SelectMany(x=>x.SourceAcceptedHeatByDeviceKwh.Keys)
            .Distinct(StringComparer.Ordinal).Except(physical.Months.SelectMany(x=>x.SolarAcceptedHeatByDeviceKwh.Keys),StringComparer.Ordinal)
            .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Require(nonSolar.SequenceEqual(binding.Devices.Select(x=>x.DeviceId).OrderBy(x=>x,StringComparer.Ordinal)),
            "DEVICE-COVERAGE","physical non-solar generators differ from authored carrier devices");
        // The source ledger to be replaced must itself be source-exact.  A
        // mixed-presets proxy or a generator shared with unrelated service rows
        // cannot be removed by replacing the zone's carrier totals.
        var oldGeneratorRows=originalLedger.Flows.Where(r=>r.Use==H5050EnergyUse.SpaceHeating&&
            !r.IsExport&&r.EnergyKilowattHours.AnnualSum>1e-10).ToArray();
        Require(oldGeneratorRows.Length>0 &&
            oldGeneratorRows.All(r=>r.SourceId.StartsWith(
                "ÖNORM H 5056-1:2025-10 source-exact ",StringComparison.Ordinal)) &&
            oldGeneratorRows.Select(r=>r.Carrier).Distinct().Count()==oldGeneratorRows.Length,
            "OLD-CARRIER-OWNER","original generator rows must be unique source-exact H5056 carrier receipts");
        foreach(var row in oldGeneratorRows)
            for(int m=0;m<12;m++)
                Require(Close(row.EnergyKilowattHours[m],CarrierOf(zone.Ledger,row.Carrier)[m]),
                    "OLD-CARRIER-REPLAY","original national carrier row differs from original H5056 source-exact amount");
        Require(oldGeneratorRows.Select(x=>x.Carrier).OrderBy(x=>x).SequenceEqual(
            binding.Devices.Select(x=>x.Carrier).Distinct().OrderBy(x=>x)),
            "OLD-DEVICES","existing H5056 carriers cannot be replaced by unclaimed new carrier rows");
        var originalAuxRows=originalLedger.Flows.Where(r=>r.Use==H5050EnergyUse.HeatingAuxiliary&&
            !r.IsExport&&r.Carrier==H5050EnergyCarrier.Electricity).ToArray();
        Require(originalAuxRows.Length==1 &&
            originalAuxRows[0].NativeAuxiliaryComponents.Count(x=>x.SourceComponentPath==
                $"H5056/{binding.ZoneId.Value}/HEATING_GENERATION")==1,
            "OLD-AUX-OWNER","the original H5056 generation pump must be a unique source-exact auxiliary component");
        var oldSourceAux=originalAuxRows[0].NativeAuxiliaryComponents.Single(x=>x.SourceComponentPath==
                $"H5056/{binding.ZoneId.Value}/HEATING_GENERATION").MonthlyKilowattHours;
        for(var m=0;m<12;m++)
            Require(Close(oldSourceAux[m],zone.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m]),
                "OLD-AUX-REPLAY","original H5050 generation pump component differs from H5056");
        var aux=zone.AuxiliaryEnergy!;
        Require(Close(aux.HeatingStorageAuxiliary.AnnualSum,0)&&
            Close(aux.HeatPumpAuxiliary.AnnualSum,0)&&Close(aux.SolarAuxiliary.AnnualSum,0)&&
            Close(aux.DhwTotalAuxiliary.AnnualSum,0),
            "AUX-OWNER","separately accounted pump owners prevent atomic one-pump replacement");
        var monthlyFuel=new Dictionary<H5050EnergyCarrier,MonthlyValues<EnergyKWh>>();
        foreach(var carrier in binding.Devices.Select(x=>x.Carrier).Distinct())
            monthlyFuel[carrier]=Monthly(m=>binding.Devices.Where(x=>x.Carrier==carrier).Sum(d=>
                physical.Months[m].DeviceCarrierReceipts.Where(r=>r.DeviceId==d.DeviceId&&
                    ResolveCarrier(r.Carrier)==d.Carrier).Sum(r=>r.FinalInputKwh)));
        // A nonempty text "frozen evidence" is not proof of generator fuel or
        // heat-pump COP.  Match every device to the already dispatched native
        // boiler/HP numerical candidate. Those candidates are USED AS PROOF,
        // never independently posted a second time.
        var hpClaims=(verifiedHeatPumps ?? Array.Empty<H5050NativeHeatPumpCandidate>())
            .Where(x=>x.Scenario==binding.Scenario).ToArray();
        var boilerClaims=(verifiedBoilers ?? Array.Empty<H5050NativeBoilerCandidate>())
            .Where(x=>x.Scenario==binding.Scenario).ToArray();
        Require(hpClaims.All(x=>x.Source.StartsWith("EN15316-4-2:PHYSICAL_VERIFIED:",StringComparison.Ordinal))&&
            boilerClaims.All(x=>x.Source.StartsWith("EN15316-4-1:PHYSICAL_VERIFIED:",StringComparison.Ordinal)),
            "SOURCE-VERIFICATION","only dispatched native generation candidates are evidence");
        foreach(var d in binding.Devices)
        {
            var hp=hpClaims.Where(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                x.HeatPumpGeneratorId==d.DeviceId).ToArray();
            var backed=hpClaims.Where(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                x.BackupGeneratorId==d.DeviceId).ToArray();
            var boilers=boilerClaims.Where(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                x.GeneratorId==d.DeviceId).ToArray();
            Require(hp.Length+backed.Length+boilers.Length==1,
                "SOURCE-VERIFICATION","each device requires exactly one independently computed numerical generator proof");
            for(var m=0;m<12;m++)
            {
                var q=physical.Months[m].SourceAcceptedHeatByDeviceKwh.GetValueOrDefault(d.DeviceId);
                var fuel=physical.Months[m].DeviceCarrierReceipts.Single(x=>x.DeviceId==d.DeviceId).FinalInputKwh;
                if(hp.Length==1)
                    Require(d.Carrier==H5050EnergyCarrier.Electricity &&
                        Close(q,hp[0].HeatPumpUsefulKwh[m])&&Close(fuel,hp[0].CompressorElectricityKwh[m])&&
                        Close(d.EnvironmentalHeatKwh[m],hp[0].SourceExtractionKwh[m])&&
                        Close(d.GenerationLossKwh[m],0),
                        "HP-PROOF","physical tank input and independently dispatched HP energy disagree");
                else if(backed.Length==1)
                    Require(d.Carrier==backed[0].BackupCarrier&&
                        Close(q,backed[0].BackupUsefulKwh[m])&&Close(fuel,backed[0].BackupFuelKwh[m])&&
                        Close(d.EnvironmentalHeatKwh[m],0)&&Close(d.GenerationLossKwh[m],fuel-q),
                        "BACKUP-PROOF","physical backup heat/fuel disagrees with independently dispatched bivalent source");
                else
                    Require(d.Carrier==boilers[0].Carrier&&Close(q,boilers[0].GeneratorUsefulKilowattHours[m])&&
                        Close(fuel,boilers[0].FuelKilowattHours[m])&&Close(d.EnvironmentalHeatKwh[m],0)&&
                        Close(d.GenerationLossKwh[m],fuel-q),
                        "BOILER-PROOF","physical boiler heat/fuel disagrees with independent native boiler computation");
            }
        }
        Require(hpClaims.All(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
            binding.Devices.Any(d=>d.DeviceId==x.HeatPumpGeneratorId) &&
            (x.BackupGeneratorId is null || binding.Devices.Any(d=>d.DeviceId==x.BackupGeneratorId))) &&
            boilerClaims.All(x=>x.ZoneId==binding.ZoneId.Value&&x.SystemId==binding.SystemId&&
                binding.Devices.Any(d=>d.DeviceId==x.GeneratorId)),
            "SOURCE-COVERAGE","unclaimed or cross-zone native generator candidates cannot be silently dropped");
        var newLoss=Monthly(m=>binding.Devices.Sum(x=>x.GenerationLossKwh[m]));
        var newEnv=Monthly(m=>binding.Devices.Sum(x=>x.EnvironmentalHeatKwh[m]));
        var solar=Monthly(m=>physical.Months[m].SolarAcceptedKwh);
        var store=Monthly(m=>physical.Months[m].StorageLossKwh);
        var pump=Monthly(m=>physical.Months[m].PumpElectricKwh);
        for(int m=0;m<12;m++)
        {
            var p=physical.Months[m];
            foreach(var d in binding.Devices)
            {
                var receipts=p.DeviceCarrierReceipts.Where(r=>r.DeviceId==d.DeviceId).ToArray();
                Require(receipts.Length==1 && ResolveCarrier(receipts[0].Carrier)==d.Carrier,
                    "RECEIPT","physical source has missing/multiple/mismatched device carrier receipts");
                var fuel=receipts[0].FinalInputKwh;
                var q=p.SourceAcceptedHeatByDeviceKwh.GetValueOrDefault(d.DeviceId);
                Require(Close(fuel+d.EnvironmentalHeatKwh[m],q+d.GenerationLossKwh[m]) &&
                    d.EnvironmentalHeatKwh[m]>=0 && double.IsFinite(d.GenerationLossKwh[m]),
                    "GEN-FIRST-LAW","per-device fuel+environment must equal accepted heat+generation loss");
            }
            var allInputs=monthlyFuel.Sum(x=>x.Value[m]);
            Require(Close(allInputs,p.GeneratorCarrierInputsKwh.Sum(x=>x.Value)),
                "CARRIER-TOTAL","individual device energy fails source-carrier aggregate");
        }
        var newHeatingComponent=Monthly(m=>zone.FinalBalance!.HeatingComponentKilowattHours[m]+
            store[m]-zone.Ledger.HeatingStorageLosses[m]+
            newLoss[m]-zone.Ledger.HeatingGenerationLosses[m]-
            (solar[m]-zone.Ledger.SolarThermalYieldHeating[m])-
            (newEnv[m]-zone.Ledger.HeatPumpEnvironmentalYieldHeating[m]));
        // THIS is the normative discriminant: only after its actual demand/loss
        // relation matches independently metered carrier inputs can posting proceed.
        for(int m=0;m<12;m++)
            Require(Close(newHeatingComponent[m],monthlyFuel.Sum(x=>x.Value[m])) &&
                newHeatingComponent[m]>=-1e-9,
                "NORMATIVE-CLOSURE","H5056 Eq.(15) and actual physical generator carriers disagree in month "+(m+1));
        var newAux=Monthly(m=>zone.Ledger.AuxiliaryEnergyHeating[m]-aux.HeatingGenerationAuxiliary[m]+pump[m]);
        Require(Enumerable.Range(0,12).All(m=>newAux[m]>=-1e-9),"AUX-NEG","invalid auxiliary replacement");
        var qheb=Monthly(m=>newHeatingComponent[m]+newAux[m]);
        var hteb=Monthly(m=>H5056NormativeEquationKernel.Eq320MonthlyHeatingTechnologyEnergyDemand(
            qheb[m],zone.UsefulSpaceHeatingDemandKilowattHours[m],0,newEnv[m],0,solar[m]));
        var l=zone.Ledger with {
            HeatingStorageLosses=store,HeatingGenerationLosses=newLoss,
            SolarThermalYieldHeating=solar,HeatPumpEnvironmentalYieldHeating=newEnv,
            AuxiliaryEnergyHeating=newAux,
            GenerationFinalEnergyElectricityHeating=monthlyFuel.GetValueOrDefault(H5050EnergyCarrier.Electricity,MonthlyValues<EnergyKWh>.Zero),
            GenerationFinalEnergyGaseousHeating=monthlyFuel.GetValueOrDefault(H5050EnergyCarrier.GaseousFossil,MonthlyValues<EnergyKWh>.Zero),
            GenerationFinalEnergyLiquidFossilHeating=monthlyFuel.GetValueOrDefault(H5050EnergyCarrier.LiquidFossil,MonthlyValues<EnergyKWh>.Zero),
            GenerationFinalEnergySolidBiogenicHeating=monthlyFuel.GetValueOrDefault(H5050EnergyCarrier.SolidBiogenic,MonthlyValues<EnergyKWh>.Zero)
        };
        var newAuxDiag=aux with {
            HeatingGenerationAuxiliary=pump,
            HeatingTotalAuxiliary=Monthly(m=>aux.HeatingTotalAuxiliary[m]-aux.HeatingGenerationAuxiliary[m]+pump[m]),
            TotalSection13Auxiliary=Monthly(m=>aux.TotalSection13Auxiliary[m]-aux.HeatingGenerationAuxiliary[m]+pump[m]),
            Source=aux.Source+"; 6C8 exact physical storage pump replacement"
        };
        var bgf=original.PreBalance.Zones[0].GrossFloorAreaSquareMetres;
        Require(bgf>0 && double.IsFinite(bgf),"AREA","canonical floor area missing");
        var indicators=zone.Section17Indicators! with {
            SpecificAnnualHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=hteb.AnnualSum/bgf,
            SpecificAnnualSpaceHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=
                (newHeatingComponent.AnnualSum-zone.UsefulSpaceHeatingDemandKilowattHours.AnnualSum)/bgf,
            Source=zone.Section17Indicators.Source+"; 6C8 physical source-owned rebase"
        };
        var newZone=zone with {
            Ledger=l,HeatingEnergyDemandKilowattHours=qheb,HeatingTechnologyEnergyDemandKilowattHours=hteb,
            FinalBalance=zone.FinalBalance! with {HeatingComponentKilowattHours=newHeatingComponent,
                Source=zone.FinalBalance!.Source+"; 6C8 atomically rebased heating"},
            AuxiliaryEnergy=newAuxDiag,Section17Indicators=indicators,
            CoverageNote=zone.CoverageNote+" 6C8: only physical device carrier receipts; no solar discharge allocation."
        };
        var rebased=original with {Zones=new[]{newZone}};
        var result=replay(rebased);
        Require(result is not null,"REPLAY","H5050 replay was not generated");
        // Independent month-by-month carrier check and preserved foreign service rows.
        foreach(var carrier in binding.Devices.Select(x=>x.Carrier).Distinct())
            for(int m=0;m<12;m++)
            {
                var rows=result!.Flows.Where(r=>r.Use==H5050EnergyUse.SpaceHeating &&
                    r.Carrier==carrier&&!r.IsExport).ToArray();
                Require(rows.Length==1 && Close(rows[0].EnergyKilowattHours[m],monthlyFuel[carrier][m]),
                    "REPLAY-CARRIER","reconstructed H5050 source differs from accepted physical carrier");
            }
        var used=binding.Devices.Select(x=>x.Carrier).Distinct().ToArray();
        foreach(var row in result!.Flows.Where(r=>r.Use==H5050EnergyUse.SpaceHeating && !r.IsExport &&
            r.Carrier!=H5050EnergyCarrier.Electricity && !used.Contains(r.Carrier)))
            Require(Close(row.EnergyKilowattHours.AnnualSum,0),"FOREIGN-SOURCE","unowned heating source still billed");
        var originalOther=originalLedger.Flows.Where(x=>x.Use!=H5050EnergyUse.SpaceHeating &&
            x.Use!=H5050EnergyUse.HeatingAuxiliary).ToArray();
        var newOther=result.Flows.Where(x=>x.Use!=H5050EnergyUse.SpaceHeating &&
            x.Use!=H5050EnergyUse.HeatingAuxiliary).ToArray();
        Require(originalOther.Length==newOther.Length && originalOther.Zip(newOther)
            .All(p=>p.First.Use==p.Second.Use&&p.First.Carrier==p.Second.Carrier&&
                p.First.IsExport==p.Second.IsExport&&Enumerable.Range(0,12).All(m=>
                Close(p.First.EnergyKilowattHours[m],p.Second.EnergyKilowattHours[m]))),
            "UNRELATED","physical rebase must preserve every unrelated H5050 carrier and service");
        var auxRows=result.Flows.Where(r=>r.Use==H5050EnergyUse.HeatingAuxiliary&&
            r.Carrier==H5050EnergyCarrier.Electricity&&!r.IsExport).ToArray();
        Require(auxRows.Length==1 || (auxRows.Length==0 && Close(newAux.AnnualSum,0)),
            "REPLAY-AUX","ambiguous generated H5050 pump auxiliary");
        return new(rebased,result,physical.PhysicalStorageId,binding.Devices.Select(x=>x.DeviceId).ToArray(),
            "EN15316-5-6C8-ATOMIC-SINGLE-SERVICE-PHYSICAL-CARRIER-EXACT");
    }
}
