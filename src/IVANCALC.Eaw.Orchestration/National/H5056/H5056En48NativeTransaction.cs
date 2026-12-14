using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// True typed EN48 -> H5056 injection and subsequent H5050 *rematerialization*.
/// This is deliberately heating-only: the shared H+DHW fuel attribution remains
/// physically underdetermined and cannot be inferred from tank discharge fractions.
/// A failed assertion never publishes a partial national result.
/// </summary>
public static class H5056En48NativeTransaction
{
    public sealed record Committed(H5056HeatingDhwResult H5056,
        H5050EnergyCarrierLedger H5050, IReadOnlyList<string> SourceIds,
        string SourceBoundary);

    private static void Need(bool valid,string code)
    { if(!valid) throw new InvalidOperationException("EN48-6F4R2-TRANSACTION-"+code); }
    private static bool Close(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    private static H5056EnergyCarrier MapFuel(H5050EnergyCarrier carrier) => carrier switch
    {
        H5050EnergyCarrier.GaseousFossil=>H5056EnergyCarrier.NaturalGas,
        H5050EnergyCarrier.LiquidFossil=>H5056EnergyCarrier.HeatingOil,
        H5050EnergyCarrier.SolidBiogenic=>H5056EnergyCarrier.Biomass,
        _=>throw new InvalidOperationException("EN48-6F4R2-TRANSACTION-UNSUPPORTED_FUEL")
    };
    private static MonthlyValues<EnergyKWh> NativeFuel(H5056ZoneHeatingDhwSystemResult zone,
        H5050EnergyCarrier carrier) => carrier switch
    {
        H5050EnergyCarrier.GaseousFossil => zone.Ledger.GenerationFinalEnergyGaseousHeating,
        H5050EnergyCarrier.LiquidFossil => zone.Ledger.GenerationFinalEnergyLiquidFossilHeating,
        H5050EnergyCarrier.SolidBiogenic => zone.Ledger.GenerationFinalEnergySolidBiogenicHeating,
        _=>throw new InvalidOperationException("EN48-6F4R2-TRANSACTION-UNSUPPORTED_FUEL")
    };

    public static Committed CommitHeatingOnly(
        H5056En48NativeReplay.Inputs inputs,
        IReadOnlyList<H5050NativeEn48HeatingCandidate> allCandidates,
        H5050ScenarioKind scenario,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> nativeH5050Materialize)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(allCandidates);
        ArgumentNullException.ThrowIfNull(nativeH5050Materialize);
        Need(scenario is H5050ScenarioKind.RealSiteClimate or
            H5050ScenarioKind.RealReferenceClimate,"SCENARIO");
        H5050NativeEn48HeatingCoupling.ValidateClimatePair(allCandidates);
        var selected=allCandidates.Where(c=>c.Scenario==scenario).ToArray();
        Need(selected.Length>0 && selected.Select(c=>c.ZoneId).Distinct(StringComparer.Ordinal).Count()==selected.Length,
            "EXCLUSIVE_ZONES");
        ArgumentNullException.ThrowIfNull(inputs.Definitions);
        ArgumentNullException.ThrowIfNull(inputs.PreBalance);
        Need(inputs.Definitions.Select(d=>d.ZoneId).Distinct().Count()==inputs.Definitions.Count,
            "FROZEN_DEFINITIONS");
        var defs=inputs.Definitions.ToDictionary(d=>d.ZoneId.Value,StringComparer.Ordinal);
        var pre=inputs.PreBalance.Zones.ToDictionary(d=>d.ZoneId.Value,StringComparer.Ordinal);
        var source=new Dictionary<ZoneId,H5056En48NativeGenerationSource>();
        foreach(var c in selected)
        {
            if(!defs.TryGetValue(c.ZoneId,out var def) || !pre.TryGetValue(c.ZoneId,out var preZone))
                throw new InvalidOperationException("EN48-6F4R2-TRANSACTION-ZONE_SOURCE_MISSING");
            Need(preZone!.UsefulDhwHeatDemandKilowattHours.AnnualSum<=1e-9,
                "SHARED_HEATING_DHW_HOLD");
            var s=new H5056En48NativeGenerationSource(def!.ZoneId,c.SystemSetId,c.HeaterId,
                MapFuel(c.FuelCarrier),c.GeneratorDirectRoomHeat,c.FuelInput,
                c.GeneratorAuxiliaryElectricity,c.FrozenGeneratorReceipt,
                "EN15316-4-8:HOURLY_VERIFIED:"+c.Hourly.SourceBoundary);
            source.Add(def.ZoneId,s.Validate(def,preZone));
        }
        // The normative engine runs ONCE with the typed source. The result is
        // computed anew, not spliced into an old H5056 or old H5050 ledger.
        var result=new H5056HeatingDhwCalculator().CompleteSystemCalculation(
            inputs.Project,inputs.Definitions,inputs.PreBalance,inputs.MonthlyDemand,
            inputs.Climate,inputs.UsageProfiles,inputs.HeatingPeriods,inputs.Transmission,
            inputs.Ventilation,rlt:inputs.Rlt,rltDefinitions:inputs.RltDefinitions,
            en48GenerationSources:source);
        result=H5056RltCoupling.Apply(result,inputs.Rlt,inputs.RltDefinitions);
        Need(result.Diagnostics.All(d=>d.Severity != IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error) &&
            result.Zones.Count==inputs.PreBalance.Zones.Count,"H5056_COMPLETE_REPLAY");
        foreach(var c in selected)
        {
            var zone=result.Zones.Single(z=>z.ZoneId.Value==c.ZoneId);
            Need(zone.En48NativeGenerationSource is not null &&
                zone.En48NativeGenerationSource.GeneratorId==c.HeaterId &&
                zone.En48NativeGenerationSource.SystemId==c.SystemSetId &&
                zone.FinalBalance is not null && zone.AuxiliaryEnergy is not null &&
                zone.RequiredHeatingGeneratorInletKilowattHours is not null,
                "H5056_SOURCE_RECEIPT");
            var national=NativeFuel(zone,c.FuelCarrier);
            var auxiliary=zone.AuxiliaryEnergy!;
            var inlet=zone.RequiredHeatingGeneratorInletKilowattHours!;
            var balance=zone.FinalBalance!;
            for(int m=0;m<12;m++)
                Need(Close(national[m],c.FuelInput[m]) &&
                    Close(inlet[m],c.GeneratorDirectRoomHeat[m]) &&
                    Close(auxiliary.HeatingGenerationAuxiliary[m],c.GeneratorAuxiliaryElectricity[m]) &&
                    Close(balance.HeatingComponentKilowattHours[m],c.FuelInput[m]),
                    "H5056_SOURCE_EXACT_BALANCE");
        }
        var h5050=nativeH5050Materialize(result);
        ArgumentNullException.ThrowIfNull(h5050);
        var rows=h5050.Flows;
        var used=new HashSet<int>();
        foreach(var c in selected)
        {
            var hits=rows.Select((r,i)=>(r,i)).Where(t=>
                !t.r.IsExport && t.r.Use==H5050EnergyUse.SpaceHeating && t.r.Carrier==c.FuelCarrier &&
                t.r.NativeGeneratorComponents.Any(n=>n.GeneratorId==c.HeaterId &&
                    n.SystemId==c.SystemSetId && n.ZoneId==c.ZoneId &&
                    n.SingleGeneratorTopologyVerified)).ToArray();
            Need(hits.Length==1 && used.Add(hits[0].i) &&
                hits[0].r.NativeGeneratorComponents.Count==1,"H5050_UNIQUE_NATIVE_FUEL_ROW");
            var flow=hits[0].r;
            for(var m=0;m<12;m++)
                Need(Close(flow.EnergyKilowattHours[m],c.FuelInput[m]) &&
                    Close(flow.NativeGeneratorComponents[0].MonthlyKilowattHours[m],c.FuelInput[m]),
                    "H5050_SOURCE_FUEL_BALANCE");
            var path=$"H5056/{c.ZoneId}/HEATING_GENERATION";
            var auxiliary=rows.Where(r=>r.Use==H5050EnergyUse.HeatingAuxiliary && !r.IsExport &&
                r.Carrier==H5050EnergyCarrier.Electricity &&
                r.NativeAuxiliaryComponents.Any(n=>n.SourceComponentPath==path)).ToArray();
            Need(auxiliary.Length<=1,"H5050_UNIQUE_AUXILIARY_ROW");
            if(auxiliary.Length==0)
                Need(c.GeneratorAuxiliaryElectricity.AnnualSum<=1e-9,"H5050_MISSING_AUXILIARY");
            else
            {
                var parts=auxiliary[0].NativeAuxiliaryComponents;
                H5050NativeAuxiliaryProvenance.Validate(auxiliary[0].EnergyKilowattHours,parts);
                var own=parts.Where(p=>p.SourceComponentPath==path).ToArray();
                Need(own.Length==1,"H5050_EXCLUSIVE_GENERATOR_AUXILIARY");
                for(int m=0;m<12;m++)
                    Need(Close(own[0].MonthlyKilowattHours[m],c.GeneratorAuxiliaryElectricity[m]),
                        "H5050_GENERATOR_AUXILIARY_BALANCE");
            }
        }
        // Distinct national service allocations are not synthesized. H5050 was
        // rebuilt from the new H5056, never edited in-place.
        return new Committed(result,h5050,selected.Select(x=>x.HeaterId).ToArray(),
            H5056En48NativeGenerationSource.Boundary+"; H5056_FIRST; H5050_NEW; HEATING_ONLY");
    }
}
