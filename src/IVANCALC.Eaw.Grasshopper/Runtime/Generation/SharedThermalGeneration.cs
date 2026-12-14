using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Reuses ONE accepted ISO52016+Stage-J thermal year as the generator demand
/// input, replacing the former disjoint J-versus-generator route. Generators
/// remain post-solve (Stage H): this does not claim hourly thermal feedback,
/// delivered source heat or full normative AC qualification.
/// </summary>
public static class SharedThermalGeneration
{
    public sealed record Prepared(
        HourlyGenerationProductionRuntime.Projection Dispatch,
        En15316Part42BivalentHourlyRuntime.Result HeatPumps,
        En15316Part4BoilerPhysicalRuntime.Result Boilers,
        IReadOnlyList<H5050NativeHeatPumpCandidate> HpCandidates,
        IReadOnlyList<H5050NativeBoilerCandidate> BoilerCandidates,
        IReadOnlyList<string> Holds);

    public static Prepared? FromAcceptedVentilationYear(EawBuildingSystems? systems,
        EawIso52016HourlyMaterialization materialization,EpbThermalBalanceResult thermal,
        bool alreadyGeneratorCoupledFromAhuHeating)
    {
        if(systems is null||systems.Heating.Count==0)return null;
        // Stage J5 already consumed the native H5056 source inside its causal
        // AHU loop. Preserve that valid route; do not create a competing StageH
        // post-solve dispatcher. The Stage-J4 national proof remains partial.
        if(alreadyGeneratorCoupledFromAhuHeating)return null;
        var axes=materialization.InputsByZoneId.Values.ToArray();
        if(axes.Length==0)throw new InvalidOperationException("WP21-R2-DISPATCH-HOLD: no ISO materialization");
        var first=axes[0];
        if(first.AnnualHours is not (8760 or 8784) ||
            axes.Any(x=>x.AnnualHours!=first.AnnualHours ||
                x.InitializationHours!=first.InitializationHours ||
                x.Boundary.MonthIndexOneBased is null ||
                !x.Boundary.MonthIndexOneBased.SequenceEqual(first.Boundary.MonthIndexOneBased!)))
            throw new InvalidOperationException("WP21-R2-DISPATCH-HOLD: different zone calendars or incomplete accepted year");
        var weather=materialization.PreparedWeatherSamples.Select((w,i)=>
            new HourlyGenerationProductionRuntime.WeatherStep(
                first.Boundary.DurationSeconds[i]/3600d,w.DryBulbTemperatureC)).ToArray();
        var physicalHeatBasisEvidence=FrozenTopologyHeatBasisRuntime.Reconcile(
            materialization,thermal,null,systems);
        var projection=HourlyGenerationProductionRuntime.Execute(systems,thermal,weather,materialization);
        var numerical=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.FromCalculate(
            systems,projection,weather,first.InitializationHours);
        var physical=En15316Part42BivalentHourlyRuntime.FromCalculate(
            systems,projection,numerical);
        var boilers=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.Audit(
            systems,projection,weather,first.InitializationHours);
        var boilerMonths=En15316Part4BoilerMonthlyRuntime.FromCalculate(materialization,boilers);
        var hp=En15316Part42NativePostingRuntime.FromCalculate(systems,
            physical,boilerMonths,materialization,physicalHeatBasisEvidence.AppliedToH505x);
        var combustion=En15316Part4NativePostingRuntime.Propose(
            systems,boilerMonths,physicalHeatBasisEvidence.AppliedToH505x);
        // No false national heat-basis certification from a post-solve
        // generator run: a native hourly emitter/source closed-loop is required.
        var holds=hp.Holds.Concat(combustion.Holds)
            .Append("GENERATION:POST_SOLVE_NOT_ISO_ZONE_COUPLED")
            .Distinct(StringComparer.Ordinal).ToArray();
        return new(projection,physical,boilers,hp.Candidates,combustion.Candidates,holds);
    }
}
