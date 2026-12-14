using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 6F.4R3: one calculation owner. The typed EN48 hour-to-month receipt is
/// consumed by the FIRST full H5056 run of each real scenario, and the
/// resulting national H5056 ledger is the only source of H5050 fuel/auxiliary.
/// No generator service attribution from shared tank discharge fractions.
/// </summary>
public static class H5056En48Activation
{
    private static void Need(bool condition, string code)
    {
        if (!condition) throw new InvalidOperationException("EN48-6F4R3-"+code);
    }
    private static bool Close(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static H5056EnergyCarrier Map(H5050EnergyCarrier carrier) => carrier switch
    {
        H5050EnergyCarrier.GaseousFossil=>H5056EnergyCarrier.NaturalGas,
        H5050EnergyCarrier.LiquidFossil=>H5056EnergyCarrier.HeatingOil,
        H5050EnergyCarrier.SolidBiogenic=>H5056EnergyCarrier.Biomass,
        _=>throw new InvalidOperationException("EN48-6F4R3-FUEL_UNSUPPORTED")
    };
    public static IReadOnlyDictionary<ZoneId,H5056En48NativeGenerationSource>? Resolve(
        bool active, IReadOnlyList<H5050NativeEn48HeatingCandidate> candidates,
        H5050ScenarioKind scenario, IReadOnlyList<H5056HeatingDhwDefinition> definitions,
        H5056DhwPreBalanceResult pre, EawCalculationRequest request,
        IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>? storage)
    {
        if (!active) return null;
        ArgumentNullException.ThrowIfNull(candidates);
        H5050NativeEn48HeatingCoupling.ValidateClimatePair(candidates);
        if (scenario is not (H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate))
            return null;
        var selected=candidates.Where(x=>x.Scenario==scenario).ToArray();
        if(selected.Length==0) return null;
        Need(request.NativeBoilerCandidates.All(c=>c.Scenario!=scenario) &&
            request.NativeHeatPumpCandidates.All(c=>c.Scenario!=scenario) &&
            request.NativeChpCandidates.All(c=>c.Scenario!=scenario),"OTHER_GENERATOR_OWNER");
        Need((storage?.Count ?? 0)==0 &&
            request.NativeUnifiedStorageAtomicBindingsByClimate.Count==0 &&
            request.NativeUnifiedSharedPlantBindingsByClimate.Count==0 &&
            request.NativeSolarThermalPostingsByClimate.Count==0,
            "STORAGE_OR_SOLAR_OWNER_HOLD");
        Need(definitions.Select(x=>x.ZoneId).Distinct().Count()==definitions.Count &&
             pre.Zones.Select(x=>x.ZoneId).Distinct().Count()==pre.Zones.Count,"DUPLICATE_ZONE");
        var defs=definitions.ToDictionary(x=>x.ZoneId.Value,StringComparer.Ordinal);
        var preZones=pre.Zones.ToDictionary(x=>x.ZoneId.Value,StringComparer.Ordinal);
        var resolved=new Dictionary<ZoneId,H5056En48NativeGenerationSource>();
        foreach(var c in selected)
        {
            Need(defs.ContainsKey(c.ZoneId) && preZones.ContainsKey(c.ZoneId),"MISSING_FROZEN_ZONE");
            var def=defs[c.ZoneId];
            var zone=preZones[c.ZoneId];
            Need(def!.NativeGeneratorIdentity?.SystemId==c.SystemSetId &&
                 def.NativeGeneratorIdentity.GeneratorId==c.HeaterId &&
                 def.NativeGeneratorIdentity.ServesHeating &&
                 !def.NativeGeneratorIdentity.ServesDhw &&
                 def.NativeGeneratorIdentity.Source==c.FrozenGeneratorReceipt &&
                 zone!.UsefulDhwHeatDemandKilowattHours.AnnualSum<=1e-9,"HEATING_ONLY_IDENTITY");
            var typed=new H5056En48NativeGenerationSource(def.ZoneId,c.SystemSetId,
                c.HeaterId,Map(c.FuelCarrier),c.GeneratorDirectRoomHeat,
                c.FuelInput,c.GeneratorAuxiliaryElectricity,c.FrozenGeneratorReceipt,
                "EN15316-4-8:HOURLY_VERIFIED:"+c.Hourly.SourceBoundary);
            typed.Validate(def,zone);
            Need(resolved.TryAdd(def.ZoneId,typed),"DUPLICATE_HEATER_OWNER");
        }
        return resolved;
    }
    public static void VerifyH5056(H5056HeatingDhwResult result,
        IReadOnlyDictionary<ZoneId,H5056En48NativeGenerationSource>? sources)
    {
        if(sources is null || sources.Count==0)return;
        Need(result.Zones.Count>=sources.Count,"INCOMPLETE_H5056");
        foreach(var (id,source) in sources)
        {
            var matches=result.Zones.Where(z=>z.ZoneId==id).ToArray();
            Need(matches.Length==1,"H5056_ZONE");
            var zone=matches[0];
            Need(zone.En48NativeGenerationSource is not null &&
                 zone.En48NativeGenerationSource==source &&
                 zone.Readiness.NormativelyClosed &&
                 zone.FinalBalance is not null && zone.AuxiliaryEnergy is not null &&
                 zone.RequiredHeatingGeneratorInletKilowattHours is not null,"H5056_NATIVE_RECEIPT");
            var fuel=source.Fuel switch
            {
                H5056EnergyCarrier.NaturalGas=>zone.Ledger.GenerationFinalEnergyGaseousHeating,
                H5056EnergyCarrier.HeatingOil=>zone.Ledger.GenerationFinalEnergyLiquidFossilHeating,
                _=>zone.Ledger.GenerationFinalEnergySolidBiogenicHeating
            };
            for(int m=0;m<12;m++)
                Need(Close(fuel[m],source.FuelInput[m]) &&
                     Close(zone.RequiredHeatingGeneratorInletKilowattHours![m],source.DirectRoomHeat[m]) &&
                     Close(zone.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m],source.IndependentGeneratorAuxiliary[m]) &&
                     Close(zone.FinalBalance!.HeatingComponentKilowattHours[m],source.FuelInput[m]),
                     "H5056_ENERGY_CLOSURE");
        }
    }
    public static void VerifyH5050(H5050EnergyCarrierLedger ledger,H5056HeatingDhwResult h5056,
        IReadOnlyList<H5050NativeEn48HeatingCandidate> candidates,H5050ScenarioKind scenario)
    {
        foreach(var c in candidates.Where(c=>c.Scenario==scenario))
        {
            var zone=h5056.Zones.Single(z=>z.ZoneId.Value==c.ZoneId);
            Need(zone.En48NativeGenerationSource is not null,"H5056_NOT_INJECTED");
            var fuel=ledger.Flows.Where(f=>!f.IsExport && f.Use==H5050EnergyUse.SpaceHeating &&
                f.Carrier==c.FuelCarrier && f.NativeGeneratorComponents.Any(n=>n.ZoneId==c.ZoneId &&
                    n.SystemId==c.SystemSetId && n.GeneratorId==c.HeaterId)).ToArray();
            Need(fuel.Length==1 && fuel[0].NativeGeneratorComponents.Count==1,"H5050_EXCLUSIVE_FUEL");
            for(int m=0;m<12;m++) Need(Close(fuel[0].EnergyKilowattHours[m],c.FuelInput[m]),"H5050_FUEL_CLOSURE");
            var path=$"H5056/{c.ZoneId}/HEATING_GENERATION";
            var aux=ledger.Flows.Where(f=>!f.IsExport && f.Use==H5050EnergyUse.HeatingAuxiliary &&
                f.Carrier==H5050EnergyCarrier.Electricity &&
                f.NativeAuxiliaryComponents.Any(n=>n.SourceComponentPath==path)).ToArray();
            Need(aux.Length<=1,"H5050_AUX_DUPLICATE");
            if(aux.Length==0)Need(c.GeneratorAuxiliaryElectricity.AnnualSum<=1e-9,"H5050_AUX_MISSING");
            else
            {
                var parts=aux[0].NativeAuxiliaryComponents.Where(n=>n.SourceComponentPath==path).ToArray();
                Need(parts.Length==1,"H5050_AUX_OWNER");
                for(int m=0;m<12;m++)Need(Close(parts[0].MonthlyKilowattHours[m],c.GeneratorAuxiliaryElectricity[m]),"H5050_AUX_CLOSURE");
            }
        }
    }
}
