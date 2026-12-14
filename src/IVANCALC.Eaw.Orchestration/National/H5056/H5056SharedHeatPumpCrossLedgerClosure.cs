using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Stage 6B.6: independently audited, non-additive physical monthly allocation
/// of one plant's generation to individual zones. This is an evidence contract, not
/// permission to distribute plant energy using zone area or an arbitrary fraction.</summary>
public sealed record H5056SharedHeatPumpPlantEvidence(
    H5050ScenarioKind Scenario, string SystemId, string HeatPumpGeneratorId,
    string? BackupGeneratorId, IReadOnlyList<string> ZoneIds,
    MonthlyValues<EnergyKWh> PlantHeatPumpOutput,
    MonthlyValues<EnergyKWh> PlantBackupOutput,
    MonthlyValues<EnergyKWh> PlantCompressorElectricity,
    MonthlyValues<EnergyKWh> PlantEnvironmentalSource,
    MonthlyValues<EnergyKWh> PlantBackupFuel,
    MonthlyValues<EnergyKWh> PlantGeneratorAuxiliary,
    string EvidenceSource);

/// <summary>Multizone H5056-first physical rebase. Applies only with an independently
/// measured/per-hour generator-to-zone assignment reconciled to the full plant.
/// No DHW claim is accepted until separate sink-temperature and service validation.
/// Input results and source graph remain immutable; HOLD is wholly atomic.</summary>
public static class H5056SharedHeatPumpCrossLedgerClosure
{
    public sealed record Result(H5056HeatingDhwResult H5056, H5050EnergyCarrierLedger H5050,
        IReadOnlyList<string> GeneratorPaths, string Status);
    static bool Near(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    static MonthlyValues<EnergyKWh> M(Func<int,double> f) => new(Enumerable.Range(0,12).Select(f));
    static void R(bool ok,string code,string reason)
    { if(!ok)throw new InvalidOperationException($"EN4-6B6-{code}: {reason}"); }
    static double Flow(H5050EnergyCarrierLedger ledger,H5050EnergyUse use,
        H5050EnergyCarrier carrier,bool export,int month) => ledger.Flows
        .Where(x=>x.Use==use&&x.Carrier==carrier&&x.IsExport==export)
        .Sum(x=>x.EnergyKilowattHours[month]);
    static double Sum(IEnumerable<H5050NativeHeatPumpCandidate> candidates,
        Func<H5050NativeHeatPumpCandidate,MonthlyValues<EnergyKWh>> f,int month) =>
        candidates.Sum(c=>f(c)[month]);

    public static Result Apply(H5056HeatingDhwResult original,
        H5050EnergyCarrierLedger originalLedger,
        IReadOnlyList<H5050NativeHeatPumpCandidate> candidates,
        H5056SharedHeatPumpPlantEvidence evidence,
        H5050ScenarioKind scenario,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> rebuild)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(originalLedger);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(rebuild);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        R(scenario==H5050ScenarioKind.RealSiteClimate && evidence.Scenario==scenario &&
            evidence.EvidenceSource.StartsWith("EN15316-4-2:HOURLY_ZONE_ALLOCATION_AUDITED:",StringComparison.Ordinal),
            "100","shared allocation must come from same-site independently audited hourly plant-to-zone dispatch");
        R(selected.Length>=2 && selected.Length==original.Zones.Count &&
            selected.Length==original.PreBalance.Zones.Count && selected.Length==evidence.ZoneIds.Count,
            "101","complete multizone source allocation required, without inferred or unserved zones");
        R(selected.Select(c=>c.ZoneId).Distinct(StringComparer.Ordinal).Count()==selected.Length &&
            selected.Select(c=>c.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(
                evidence.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal)) &&
            original.Zones.Select(z=>z.ZoneId.Value).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(
                evidence.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal)),
            "102","source zones, pre-balance zones, and allocation zone IDs must match exactly");
        R(original.PreBalance.Zones.Select(z=>z.ZoneId.Value).OrderBy(x=>x,StringComparer.Ordinal)
            .SequenceEqual(evidence.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal)),"103",
            "H5056 pre-balance must cover exactly the shared plant zone set");
        R(selected.All(c=>c.SystemId==evidence.SystemId &&
            c.HeatPumpGeneratorId==evidence.HeatPumpGeneratorId &&
            c.BackupGeneratorId==evidence.BackupGeneratorId &&
            c.Source.StartsWith("EN15316-4-2:PHYSICAL_VERIFIED:",StringComparison.Ordinal)),
            "104","shared plant identity or source is not consistent across allocations");
        R(!selected.Any(c=>c.BackupGeneratorId is not null &&
             (c.BackupCarrier is not (H5050EnergyCarrier.GaseousFossil or
                 H5050EnergyCarrier.LiquidFossil or H5050EnergyCarrier.SolidBiogenic))) &&
           selected.Select(c=>c.BackupCarrier).Distinct().Count()==1,
           "105","backup carrier must be source-consistent for the shared plant");
        R(selected.All(c=>c.BackupGeneratorId is not null || c.BackupCarrier is null),
            "106","no fuel without an identified backup source");
        var arrays = new (MonthlyValues<EnergyKWh> plant,Func<H5050NativeHeatPumpCandidate,MonthlyValues<EnergyKWh>> part,string name)[] {
            (evidence.PlantHeatPumpOutput,c=>c.HeatPumpUsefulKwh,"HP output"),
            (evidence.PlantBackupOutput,c=>c.BackupUsefulKwh,"backup output"),
            (evidence.PlantCompressorElectricity,c=>c.CompressorElectricityKwh,"compressor"),
            (evidence.PlantEnvironmentalSource,c=>c.SourceExtractionKwh,"environment"),
            (evidence.PlantBackupFuel,c=>c.BackupFuelKwh,"backup fuel"),
            (evidence.PlantGeneratorAuxiliary,c=>c.GenerationAuxiliaryElectricityKwh,"generator auxiliary")};
        for(int m=0;m<12;m++)
        {
            foreach(var (plant,part,name) in arrays)
                R(double.IsFinite(plant[m]) && plant[m]>=0 &&
                    selected.All(c=>double.IsFinite(part(c)[m])&&part(c)[m]>=0) &&
                    Near(plant[m],Sum(selected,part,m)),"107",
                    $"shared plant {name} does not conserve zone allocation for month {m+1}");
            R(Near(evidence.PlantHeatPumpOutput[m],evidence.PlantCompressorElectricity[m]+
                evidence.PlantEnvironmentalSource[m]),"108","shared heat pump first law");
            foreach(var c in selected)
                R(Near(c.HeatPumpUsefulKwh[m],c.CompressorElectricityKwh[m]+
                    c.SourceExtractionKwh[m]),"109","per-zone heat pump first law");
        }
        R(original.Zones.All(z=>z.PhysicalHeatingGeneration is null &&
            z.AuxiliaryEnergy is not null && z.FinalBalance is not null &&
            z.Section17Indicators is not null && z.Readiness.NormativelyClosed &&
            z.CompleteHeatingEnergyDemandCalculated),"110","H5056 source incomplete or already rebased");
        R(original.Zones.All(z=>z.Ledger.PhotovoltaicGrossYield.AnnualSum<=1e-9 &&
            z.Ledger.SolarThermalYieldHeating.AnnualSum<=1e-9 &&
            z.Ledger.ChpElectricalYield.AnnualSum<=1e-9),"111","combined renewable plant allocation absent");
        R(original.Zones.All(z=>z.UsefulDhwHeatDemandKilowattHours.AnnualSum<=1e-9 &&
            z.FinalBalance!.DhwComponentKilowattHours.AnnualSum<=1e-9 &&
            z.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum<=1e-9 &&
            z.Ledger.GenerationFinalEnergyGaseousDhw.AnnualSum<=1e-9 &&
            z.Ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum<=1e-9 &&
            z.Ledger.GenerationFinalEnergyLiquidFossilDhw.AnnualSum<=1e-9 &&
            z.Ledger.AuxiliaryEnergyDhw.AnnualSum<=1e-9 &&
            z.Ledger.HeatPumpEnvironmentalYieldDhw.AnnualSum<=1e-9 &&
            z.Ledger.DhwGenerationLosses.AnnualSum<=1e-9),
            "112","DHW requires separate generator service dispatch and sink-temperature evidence");

        // Check the EXISTING unposted H5050 generator-carrier totals against the old
        // physical H5056 source. This avoids duplicate replacement of foreign heating rows.
        R(originalLedger.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating && !f.IsExport)
            .All(f=>f.SourceId.StartsWith("ÖNORM H 5056-1:2025-10 source-exact ",StringComparison.Ordinal)
                 && f.NativeGeneratorComponents.Count==0),"113","unattributed foreign heating generator row");
        var permittedCarrier=selected[0].BackupCarrier;
        R(originalLedger.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating && !f.IsExport &&
             f.Carrier!=H5050EnergyCarrier.Electricity && f.Carrier!=permittedCarrier)
             .All(f=>f.EnergyKilowattHours.AnnualSum<=1e-9) &&
          original.Zones.All(z=>z.Ledger.GenerationFinalEnergyHydrogenHeating.AnnualSum<=1e-9),
          "127","unclaimed third heating carrier cannot remain after physical multizone posting");
        // Prior generator-only auxiliary must belong to the exact H5056 zone
        // and must have a unique component path, not a blind area-weighted split.
        foreach(var z in original.Zones)
        {
            var path=$"H5056/{z.ZoneId.Value}/HEATING_GENERATION";
            var components=originalLedger.Flows.SelectMany(f=>f.NativeAuxiliaryComponents)
                .Where(c=>c.SourceComponentPath==path).ToArray();
            R(components.Length==1 && Enumerable.Range(0,12).All(m=>
                Near(components[0].MonthlyKilowattHours[m],z.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m])),
                "128","generator-only auxiliary lacks exact old H5056 zone ownership");
        }
        foreach(int m in Enumerable.Range(0,12))
        {
            var zones=original.Zones;
            R(Near(Flow(originalLedger,H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,false,m),
                zones.Sum(z=>z.Ledger.GenerationFinalEnergyElectricityHeating[m])) &&
              Near(Flow(originalLedger,H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,false,m),
                zones.Sum(z=>z.Ledger.GenerationFinalEnergyGaseousHeating[m])) &&
              Near(Flow(originalLedger,H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.LiquidFossil,false,m),
                zones.Sum(z=>z.Ledger.GenerationFinalEnergyLiquidFossilHeating[m])) &&
              Near(Flow(originalLedger,H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.SolidBiogenic,false,m),
                zones.Sum(z=>z.Ledger.GenerationFinalEnergySolidBiogenicHeating[m])),"114",
                $"old H5056/H5050 generator source carrier mismatch month {m+1}");
            R(Near(Flow(originalLedger,H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,false,m),
                zones.Sum(z=>z.Ledger.AuxiliaryEnergyHeating[m]+z.Ledger.AuxiliaryEnergyDhw[m])-
                zones.Sum(z=>z.Ledger.VentilationFanAuxiliaryElectricity[m])),"115",
                $"unattributed auxiliary or ventilation split month {m+1}");
        }
        var rebasedZones=new List<H5056ZoneHeatingDhwSystemResult>();
        foreach(var z in original.Zones)
        {
            var c=selected.Single(s=>s.ZoneId==z.ZoneId.Value);
            var pre=original.PreBalance.Zones.Single(p=>p.ZoneId==z.ZoneId);
            var area=pre.GrossFloorAreaSquareMetres;
            R(double.IsFinite(area)&&area>0,"116","missing canonical source-zone gross floor area");
            var old=z.AuxiliaryEnergy!;
            R(Enumerable.Range(0,12).All(m=>Near(old.HeatPumpAuxiliary[m],0)),
                "117","H5056 already assigns separate HP auxiliary to another component");
            var loss=M(m=>c.BackupFuelKwh[m]-c.BackupUsefulKwh[m]);
            var heating=M(m=>z.FinalBalance!.HeatingComponentKilowattHours[m]+
                (loss[m]-z.Ledger.HeatingGenerationLosses[m])-
                (c.SourceExtractionKwh[m]-z.Ledger.HeatPumpEnvironmentalYieldHeating[m]));
            var auxiliary=M(m=>z.Ledger.AuxiliaryEnergyHeating[m]-old.HeatingGenerationAuxiliary[m]+
                c.GenerationAuxiliaryElectricityKwh[m]);
            for(int m=0;m<12;m++)
            {
                R(Near((z.RequiredHeatingGeneratorInletKilowattHours??z.HeatingGeneration?.RequiredHeatingEnergy
                    ??throw new InvalidOperationException("EN4-6B6-118: missing source generator inlet"))[m],
                    c.HeatPumpUsefulKwh[m]+c.BackupUsefulKwh[m]),"119","H5056 inlet not equal physical zone output");
                R(Near(heating[m],c.CompressorElectricityKwh[m]+c.BackupFuelKwh[m]) &&
                    heating[m]>=-1e-9 && auxiliary[m]>=-1e-9,"120","H5056 final-energy physical closure failure");
                R(Near(z.HeatingEnergyDemandKilowattHours[m],z.FinalBalance!.HeatingComponentKilowattHours[m]+
                    z.FinalBalance.DhwComponentKilowattHours[m]+z.Ledger.AuxiliaryEnergyHeating[m]+
                    z.Ledger.AuxiliaryEnergyDhw[m]),"121","original H5056 Eq14 failure");
            }
            var qheb=M(m=>heating[m]+z.FinalBalance!.DhwComponentKilowattHours[m]+
                auxiliary[m]+z.Ledger.AuxiliaryEnergyDhw[m]);
            var hteb=M(m=>z.HeatingTechnologyEnergyDemandKilowattHours[m]+
                (qheb[m]-z.HeatingEnergyDemandKilowattHours[m])+
                (c.SourceExtractionKwh[m]-z.Ledger.HeatPumpEnvironmentalYieldHeating[m]));
            var diag=old with {
                Source=old.Source+"; EN15316-4-2 Stage6B6 shared plant verified zone allocation",
                HeatingGenerationAuxiliary=c.GenerationAuxiliaryElectricityKwh,
                HeatingTotalAuxiliary=M(m=>old.HeatingTotalAuxiliary[m]-old.HeatingGenerationAuxiliary[m]+c.GenerationAuxiliaryElectricityKwh[m]),
                TotalSection13Auxiliary=M(m=>old.TotalSection13Auxiliary[m]-old.HeatingGenerationAuxiliary[m]+c.GenerationAuxiliaryElectricityKwh[m])};
            var fuelCarrier=c.BackupCarrier;
            var l=z.Ledger with {
                HeatingGenerationLosses=loss,
                HeatPumpEnvironmentalYieldHeating=c.SourceExtractionKwh,
                GenerationFinalEnergyElectricityHeating=c.CompressorElectricityKwh,
                GenerationFinalEnergyGaseousHeating=fuelCarrier==H5050EnergyCarrier.GaseousFossil?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
                GenerationFinalEnergyLiquidFossilHeating=fuelCarrier==H5050EnergyCarrier.LiquidFossil?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
                GenerationFinalEnergySolidBiogenicHeating=fuelCarrier==H5050EnergyCarrier.SolidBiogenic?c.BackupFuelKwh:MonthlyValues<EnergyKWh>.Zero,
                AuxiliaryEnergyHeating=auxiliary};
            var indicators=z.Section17Indicators! with {
                SpecificAnnualHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=hteb.AnnualSum/area,
                SpecificAnnualSpaceHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear=
                    (heating.AnnualSum-z.UsefulSpaceHeatingDemandKilowattHours.AnnualSum)/area,
                Source=z.Section17Indicators.Source+"; Stage6B6 source-verified multizone rebase"};
            rebasedZones.Add(z with {
                Ledger=l,HeatingEnergyDemandKilowattHours=qheb,HeatingTechnologyEnergyDemandKilowattHours=hteb,
                AuxiliaryEnergy=diag,Section17Indicators=indicators,
                FinalBalance=z.FinalBalance! with {HeatingComponentKilowattHours=heating,
                    Source=z.FinalBalance.Source+"; Stage6B6 shared zone-rebased"},
                PhysicalHeatingGeneration=new(c.SystemId,c.HeatPumpGeneratorId,c.BackupGeneratorId,c.ZoneId,
                    c.BackupCarrier?.ToString(),c.HeatPumpUsefulKwh,c.BackupUsefulKwh,c.CompressorElectricityKwh,
                    c.SourceExtractionKwh,c.BackupFuelKwh,c.GenerationAuxiliaryElectricityKwh,loss,c.Source),
                CoverageNote=z.CoverageNote+" Stage6B6: source-verified shared plant allocation; DHW separately held."});
        }
        var rebased=original with { Zones=rebasedZones.AsReadOnly() };
        var rebuilt=rebuild(rebased);
        // Independent monthly global delta vector: no old H5050 carrier may be quietly
        // removed, added, or relabelled (including PV, cooling, and household electricity).
        var keys=originalLedger.Flows.Concat(rebuilt.Flows)
            .Select(x=>(x.Use,x.Carrier,x.IsExport)).Distinct().ToArray();
        foreach(var key in keys)
        for(var m=0;m<12;m++)
        {
            var delta=0.0;
            if(!key.IsExport && key.Use==H5050EnergyUse.SpaceHeating)
                delta=key.Carrier switch {
                    H5050EnergyCarrier.Electricity => Sum(selected,c=>c.CompressorElectricityKwh,m)-
                        original.Zones.Sum(z=>z.Ledger.GenerationFinalEnergyElectricityHeating[m]),
                    H5050EnergyCarrier.GaseousFossil => selected.Where(c=>c.BackupCarrier==key.Carrier)
                        .Sum(c=>c.BackupFuelKwh[m])-original.Zones.Sum(z=>z.Ledger.GenerationFinalEnergyGaseousHeating[m]),
                    H5050EnergyCarrier.LiquidFossil => selected.Where(c=>c.BackupCarrier==key.Carrier)
                        .Sum(c=>c.BackupFuelKwh[m])-original.Zones.Sum(z=>z.Ledger.GenerationFinalEnergyLiquidFossilHeating[m]),
                    H5050EnergyCarrier.SolidBiogenic => selected.Where(c=>c.BackupCarrier==key.Carrier)
                        .Sum(c=>c.BackupFuelKwh[m])-original.Zones.Sum(z=>z.Ledger.GenerationFinalEnergySolidBiogenicHeating[m]),
                    _=>0};
            if(!key.IsExport && key.Use==H5050EnergyUse.HeatingAuxiliary && key.Carrier==H5050EnergyCarrier.Electricity)
                delta=selected.Sum(c=>c.GenerationAuxiliaryElectricityKwh[m])-
                    original.Zones.Sum(z=>z.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m]);
            R(Near(Flow(rebuilt,key.Use,key.Carrier,key.IsExport,m),
                Flow(originalLedger,key.Use,key.Carrier,key.IsExport,m)+delta),"122",
                $"H5056->H5050 cross-ledger {key.Use}/{key.Carrier} mismatch month {m+1}");
        }
        R(rebuilt.PhotovoltaicAllocationSourceClosed==originalLedger.PhotovoltaicAllocationSourceClosed &&
            rebuilt.PhotovoltaicElectricalStoragePresent==originalLedger.PhotovoltaicElectricalStoragePresent &&
            rebuilt.PhotovoltaicMaximumCoverageFraction==originalLedger.PhotovoltaicMaximumCoverageFraction,
            "123","PV allocation metadata changed under shared plant rebase");
        var native=rebuilt.Flows.SelectMany(f=>f.NativeGeneratorComponents)
            .Where(g=>g.SystemId==evidence.SystemId).ToArray();
        foreach(var c in selected)
        {
            R(native.Count(x=>x.ZoneId==c.ZoneId && x.GeneratorId==c.HeatPumpGeneratorId &&
                x.Service==H5050EnergyUse.SpaceHeating && x.Carrier==H5050EnergyCarrier.Electricity)==1,
                "124","missing or repeated zone-exact HP lineage in H5050");
            if(c.BackupGeneratorId is not null)
                R(native.Count(x=>x.ZoneId==c.ZoneId && x.GeneratorId==c.BackupGeneratorId &&
                    x.Service==H5050EnergyUse.SpaceHeating && x.Carrier==c.BackupCarrier)==1,
                    "125","missing or repeated zone-exact backup lineage in H5050");
        }
        R(native.Select(x=>x.SourceComponentPath).Distinct(StringComparer.Ordinal).Count()==native.Length,
            "126","physical generator zone component double counted");
        return new(rebased,rebuilt,native.Select(x=>x.SourceComponentPath).ToArray(),
            "STAGE6B6_SHARED_H5056_H5050_MONTHLY_PHYSICAL_ZONE_EXACT");
    }
}
