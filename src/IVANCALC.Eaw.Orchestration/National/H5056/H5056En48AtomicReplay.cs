using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>All-or-nothing H5056 + H5050 orchestration for an externally executed,
/// fully normative H5056 re-solve. No arbitrary arithmetic rebase of HEB/HTEB,
/// losses, circulation or recoverable gains. There are no writes before all
/// replay proofs, source-exact flow checks and national validations succeed.</summary>
public static class H5056En48AtomicReplay
{
    public sealed record Committed(H5056HeatingDhwResult H5056,H5050EnergyCarrierLedger H5050,
        IReadOnlyList<string> VerifiedGenerators,string Boundary);
    private static void Need(bool ok,string code)
    {if(!ok)throw new InvalidOperationException("EN48-6F4-ATOMIC-"+code);}
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Committed Reconcile(
        H5056HeatingDhwResult original,
        H5050EnergyCarrierLedger originalCarriers,
        IReadOnlyList<H5050NativeEn48HeatingCandidate> candidates,
        H5050ScenarioKind scenario,
        Func<H5056HeatingDhwResult,H5056HeatingDhwResult> normativeH5056FullReplay,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> nativeH5050Materialize)
    {
        ArgumentNullException.ThrowIfNull(original);ArgumentNullException.ThrowIfNull(originalCarriers);
        ArgumentNullException.ThrowIfNull(candidates);ArgumentNullException.ThrowIfNull(normativeH5056FullReplay);
        ArgumentNullException.ThrowIfNull(nativeH5050Materialize);
        Need(scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate,
            "SCENARIO");
        // Prevent injecting only a single scenario with cloned reference loads.
        H5050NativeEn48HeatingCoupling.ValidateClimatePair(candidates);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        Need(selected.Length>0,"NO_HOURLY_SOURCE");
        var originalZoneIds=original.Zones.Select(x=>x.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
        Need(selected.All(x=>originalZoneIds.Contains(x.ZoneId)),"ORIGINAL_ZONE");
        // Replay is deliberately performed by the authenticated caller's complete
        // normative engine. A value-only H5050 update would leave H5056 inconsistent.
        var rebuilt=normativeH5056FullReplay(original) ?? throw new InvalidOperationException("EN48-6F4-ATOMIC-REPLAY_NULL");
        Need(rebuilt.Zones.Count==original.Zones.Count &&
            rebuilt.Zones.Select(x=>x.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(originalZoneIds),
            "H5056_REPLAY_ZONES");
        foreach(var c in selected)
        {
            var before=original.Zones.Single(x=>x.ZoneId.Value==c.ZoneId);
            var after=rebuilt.Zones.Single(x=>x.ZoneId.Value==c.ZoneId);
            Need(after.NativeGeneratorIdentity is not null &&
                 before.NativeGeneratorIdentity==after.NativeGeneratorIdentity &&
                 after.NativeGeneratorIdentity!.GeneratorId==c.HeaterId &&
                 after.NativeGeneratorIdentity!.SystemId==c.SystemSetId &&
                 after.Readiness.NormativelyClosed && after.FinalBalance is not null &&
                 after.AuxiliaryEnergy is not null && after.HeatingGeneration is not null &&
                 after.PhysicalHeatingGeneration is null,"H5056_SOURCE_IDENTITY");
            for(var m=0;m<12;m++)
            {
                var sourceFuel=c.FuelCarrier switch
                {
                    H5050EnergyCarrier.GaseousFossil=>after.Ledger.GenerationFinalEnergyGaseousHeating[m],
                    H5050EnergyCarrier.LiquidFossil=>after.Ledger.GenerationFinalEnergyLiquidFossilHeating[m],
                    H5050EnergyCarrier.SolidBiogenic=>after.Ledger.GenerationFinalEnergySolidBiogenicHeating[m],
                    _=>throw new InvalidOperationException("EN48-6F4-ATOMIC-UNSUPPORTED_FUEL")
                };
                Need(Close(sourceFuel,c.FuelInput[m]) &&
                    Close(after.AuxiliaryEnergy!.HeatingGenerationAuxiliary[m],c.GeneratorAuxiliaryElectricity[m]) &&
                    Close(after.HeatingGeneration!.RequiredHeatingEnergy[m],c.GeneratorDirectRoomHeat[m]),
                    "H5056_NUMERICAL_REPLAY");
            }
        }
        var regenerated=nativeH5050Materialize(rebuilt);
        ArgumentNullException.ThrowIfNull(regenerated);
        // The existing Stage6F3 binding is strict about unique H5056 native identities,
        // generator-only auxiliary, non-shared DHW and source-exact existing rows.
        var verified=H5050NativeEn48HeatingCoupling.Apply(regenerated,rebuilt.Zones,candidates,scenario);
        // No unrelated energy carrier flow is changed by EN48 proof annotation.
        foreach(var other in regenerated.Flows.Where(x=>!x.NativeGeneratorComponents.Any(n=>
            selected.Any(c=>c.SystemSetId==n.SystemId && c.HeaterId==n.GeneratorId && c.ZoneId==n.ZoneId)) &&
            !x.NativeAuxiliaryComponents.Any(n=>selected.Any(c=>n.SourceComponentPath==
                $"H5056/{c.ZoneId}/HEATING_GENERATION"))))
        {
            Need(verified.Flows.Any(f=>ReferenceEquals(f,other)),"UNRELATED_ENERGY_OWNER");
        }
        return new Committed(rebuilt,verified,selected.Select(x=>x.HeaterId).ToArray(),
            "H5056_RECALCULATED_FIRST; H5050_MATERIALIZED_FROM_NEW_H5056; SOURCE_EXACT_EN48_REPLAY; ATOMIC_NO_IN_PLACE_MUTATION");
    }
}
