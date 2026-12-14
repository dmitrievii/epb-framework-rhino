using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage6F4R1 native H5056 replay: unlike the earlier externally supplied replay
/// callback, this recomputes from actual H5056-1 typed normative inputs. It does
/// NOT fabricate an EN48 generator method inside H5056. An independent source-
/// exact EN48/H5056 comparison is mandatory before H5050 publication.
/// For a shared heating+DHW tank service attribution is unresolved and must not
/// pass through the heating-only H5050 candidate path.
/// </summary>
public static class H5056En48NativeReplay
{
    public sealed record Inputs(
        EawProject Project, IReadOnlyList<H5056HeatingDhwDefinition> Definitions,
        H5056DhwPreBalanceResult PreBalance, MonthlyDemandResult MonthlyDemand,
        ClimateResult Climate, IUsageProfileService UsageProfiles,
        H5056HeatingPeriodResult? HeatingPeriods = null,
        TransmissionConductanceResult? Transmission = null,
        VentilationConductanceResult? Ventilation = null,
        H5057RltResult? Rlt = null,
        IReadOnlyList<H5057RltDefinition>? RltDefinitions = null);

    private static void Require(bool valid,string code)
    { if(!valid)throw new InvalidOperationException("EN48-6F4R1-NATIVE-"+code); }

    public static H5056HeatingDhwResult Recalculate(Inputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(inputs.Project);
        ArgumentNullException.ThrowIfNull(inputs.Definitions);
        ArgumentNullException.ThrowIfNull(inputs.PreBalance);
        ArgumentNullException.ThrowIfNull(inputs.MonthlyDemand);
        ArgumentNullException.ThrowIfNull(inputs.Climate);
        ArgumentNullException.ThrowIfNull(inputs.UsageProfiles);
        Require(inputs.Definitions.Count>0 &&
            inputs.Definitions.Select(d=>d.ZoneId).Distinct().Count()==inputs.Definitions.Count &&
            inputs.Definitions.All(d=>inputs.PreBalance.Zones.Any(z=>z.ZoneId==d.ZoneId)),
            "COMPLETE_FROZEN_ZONE_SET");
        var computed=new H5056HeatingDhwCalculator().CompleteSystemCalculation(
            inputs.Project,inputs.Definitions,inputs.PreBalance,inputs.MonthlyDemand,
            inputs.Climate,inputs.UsageProfiles,inputs.HeatingPeriods,inputs.Transmission,
            inputs.Ventilation,rlt:inputs.Rlt,rltDefinitions:inputs.RltDefinitions);
        computed=H5056RltCoupling.Apply(computed,inputs.Rlt,inputs.RltDefinitions);
        Require(computed.Zones.Count==inputs.PreBalance.Zones.Count &&
            computed.Zones.All(z=>z.FinalBalance is not null && z.AuxiliaryEnergy is not null &&
                z.HeatingGeneration is not null &&
                z.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite)),
            "FULL_NORMATIVE_RESULT_NOT_CLOSED");
        return computed;
    }

    /// <summary>Only heating-only and per-generator uniquely attributable native
    /// carrier results can close. For a shared DHW plant no split of mixed-tank
    /// generator fuel into two services is inferred.</summary>
    public static H5056En48AtomicReplay.Committed CommitHeatingOnly(
        Inputs inputs, H5056HeatingDhwResult original,
        H5050EnergyCarrierLedger originalH5050,
        IReadOnlyList<H5050NativeEn48HeatingCandidate> sourceExactCandidates,
        H5050ScenarioKind scenario,
        Func<H5056HeatingDhwResult,H5050EnergyCarrierLedger> nativeH5050Materialize)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(sourceExactCandidates);
        ArgumentNullException.ThrowIfNull(nativeH5050Materialize);
        Require(sourceExactCandidates.Count>0,"NO_GENERATOR_SOURCE");
        var selected=sourceExactCandidates.Where(c=>c.Scenario==scenario).ToArray();
        Require(selected.Length>0 && selected.Select(c=>c.HeaterId).Distinct(StringComparer.Ordinal).Count()==selected.Length,
            "EXCLUSIVE_SOURCE_IDENTITIES");
        // Native heating-only source route cannot take over an undivided
        // mixed-service physical plant. That requires separate H5056 service
        // accounting from normative equations, not a load-fraction shortcut.
        Require(original.Zones.All(z=>z.UsefulDhwHeatDemandKilowattHours.AnnualSum==0),
            "SHARED_DHW_SERVICE_HOLD");
        var recomputed=Recalculate(inputs);
        Require(recomputed.Zones.All(z=>z.UsefulDhwHeatDemandKilowattHours.AnnualSum==0),
            "RECALCULATED_DHW_HOLD");
        return H5056En48AtomicReplay.Reconcile(original,originalH5050,
            sourceExactCandidates,scenario,_=>recomputed,nativeH5050Materialize);
    }
}
