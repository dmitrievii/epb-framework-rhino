using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Iso52016;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R10=IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Executable R10 seam to the REAL ISO 52016 solver. This is an explicit
/// re-execution, not a synthetic zone receipt and not a second H5050 posting.
/// It requires source-backed emitter capacities, frozen zone heat partitions,
/// and physical R9/R6 circuit receipts from the SAME hourly scenario.
/// Fails closed when terminal delivery changes after system-heat injection;
/// solving that mismatch requires an outer thermal/hydraulic fixed-point loop.
/// </summary>
public static class PostPumpIsoExecutionRuntime
{
    public sealed record Execution(EawIso52016HourlyExecutionResult ExecutedIso,
        EawIso52016HourlyMaterialization InjectedMaterialization,
        P.Plan IndependentlyReplayedPlan,
        R10.Prepared Prepared,
        R10.Verified Verified,
        string Boundary);

    /// <summary>Actual executed ISO trace before strict demand/delivery matching.
    /// Only the R11 coupled iteration may use this diagnostic result to request
    /// an independently recomputed circuit year. It is NOT a validated receipt.</summary>
    public sealed record Observation(EawIso52016HourlyExecutionResult ExecutedIso,
        EawIso52016HourlyMaterialization InjectedMaterialization,
        P.Plan OriginalPlan,R10.Prepared Prepared,
        IReadOnlyDictionary<string,IReadOnlyList<double>> DeliveredSignedTerminalKwh,
        string ActualExecutorTraceEvidence);

    private static void Check(bool valid, string code) {
        if(!valid) throw new InvalidOperationException("EN15316-STAGE72R10-ISO-"+code);
    }

    public static Observation Observe(P.Plan physicalPlan,
        EawIso52016HourlyMaterialization baseMaterialization,
        IReadOnlyList<R10.ZonePartition> explicitlyAuthoredZonePartitions,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> nativeTerminalCapacities,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls=null,
        IReadOnlyList<EawAvfControlDefinition>? avfControls=null)
    {
        ArgumentNullException.ThrowIfNull(physicalPlan);
        ArgumentNullException.ThrowIfNull(baseMaterialization);
        ArgumentNullException.ThrowIfNull(nativeTerminalCapacities);
        Check(baseMaterialization.IsReady && baseMaterialization.InputsByZoneId.Count>0,
            "MATERIALIZATION_NOT_READY");
        Check(physicalPlan.IndependentIsoZoneHours is null,
            "SECOND_INDEPENDENT_ISO_OWNER_FORBIDDEN");
        var prepared=R10.Prepare(physicalPlan,baseMaterialization.InputsByZoneId.Keys.ToArray(),
            explicitlyAuthoredZonePartitions);
        var first=baseMaterialization.InputsByZoneId.Values.First();
        var n=first.Boundary.Count;
        var start=first.InitializationHours;
        Check(first.AnnualHours==prepared.HourCount && start>=0 && start+prepared.HourCount==n,
            "YEAR_OR_INITIALIZATION_AXIS_MISMATCH");
        Check(nativeTerminalCapacities.Count==baseMaterialization.InputsByZoneId.Count &&
            nativeTerminalCapacities.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(
                baseMaterialization.InputsByZoneId.Keys),"SOURCE_TERMINAL_CAPACITIES_MISSING");
        var injected=new Dictionary<string,Iso52016HourlySolverInput>(StringComparer.Ordinal);
        foreach(var (zone,input) in baseMaterialization.InputsByZoneId)
        {
            Check(input.InitializationHours==start && input.AnnualHours==prepared.HourCount &&
                input.Boundary.Count==n,"ZONE_AXIS_MISMATCH");
            Check(input.Boundary.DurationSeconds.Skip(start).Take(prepared.HourCount).All(
                x=>double.IsFinite(x)&&Math.Abs(x-3600d)<1e-8),"NON_HOURLY_REPORTING_AXIS");
            foreach(var previous in new[]{input.Boundary.AdditionalSystemConvectiveHeatWatts,
                                          input.Boundary.AdditionalSystemRadiantHeatWatts})
                if(previous is not null)
                    Check(previous.Count==n && previous.All(x=>double.IsFinite(x)&&x==0),
                        "PREEXISTING_SYSTEM_HEAT_OWNER_NOT_RECONCILED");
            var conv=new double[n];var rad=new double[n];
            for(int h=0;h<prepared.HourCount;h++)
            {
                conv[start+h]=prepared.ConvectiveWatts[zone][h];
                rad[start+h]=prepared.RadiantWatts[zone][h];
            }
            var boundary=input.Boundary with {
                AdditionalSystemConvectiveHeatWatts=Array.AsReadOnly(conv),
                AdditionalSystemRadiantHeatWatts=Array.AsReadOnly(rad)};
            var next=input with{Boundary=boundary};
            next.Validate();
            injected.Add(zone,next);
        }
        var materialization=baseMaterialization with{InputsByZoneId=injected};
        // This call really re-executes stateful ISO 52016 with added system heat;
        // it is NOT a reuse of RequiredLoadWattsByZoneId from the baseline run.
        var executed=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,
            "ISO52016-R10-ACTUAL-POST-PUMP",adaptiveControls,avfControls,null,nativeTerminalCapacities);
        var delivered=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        foreach(var zone in executed.ThermalBalance.Zones)
        {
            var physical=zone.Hourly;
            Check(physical is not null && physical.SignedLoadWatts.Count==n &&
                physical.InitializationHours==start,"EXECUTED_ZONE_HOURLY_TRACE_MISSING");
            delivered.Add(zone.ZoneId,physical!.SignedLoadWatts.Skip(start).Take(prepared.HourCount)
                .Select(x=>x/1000d).ToArray());
        }
        var trace="ISO52016:R10_EXECUTED_AFTER_HEAT_INJECTION:"+physicalPlan.Year+":"+
            physicalPlan.Climate+":"+physicalPlan.FrozenTopologyEvidence;
        return new(executed,materialization,physicalPlan,prepared,delivered,trace);
    }

    /// <summary>Strict R10 behaviour retained for all previous callers.</summary>
    public static Execution Execute(P.Plan physicalPlan,
        EawIso52016HourlyMaterialization baseMaterialization,
        IReadOnlyList<R10.ZonePartition> explicitlyAuthoredZonePartitions,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> nativeTerminalCapacities,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls=null,
        IReadOnlyList<EawAvfControlDefinition>? avfControls=null)
    {
        var observed=Observe(physicalPlan,baseMaterialization,explicitlyAuthoredZonePartitions,
            nativeTerminalCapacities,adaptiveControls,avfControls);
        var verified=R10.ValidateExecutedRun(observed.Prepared,
            observed.DeliveredSignedTerminalKwh,observed.ActualExecutorTraceEvidence);
        return new(observed.ExecutedIso,observed.InjectedMaterialization,
            physicalPlan with{IndependentIsoZoneHours=verified.IndependentZoneReceipts},
            observed.Prepared,verified,
            "ACTUAL_STATEFUL_ISO52016_SECOND_PASS; NO_NATIONAL_H5050_POSTING");
    }
}
