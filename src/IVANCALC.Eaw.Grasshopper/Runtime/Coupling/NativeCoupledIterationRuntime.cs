using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Iso52016;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R6 = IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R8 = IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using R9 = IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator;
using R10 = IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 7.2R11. Executes R9 network/pump physics and the *actual* ISO 52016
/// solver until terminal deliveries and physical circuit duties agree.
/// A NATIVE, independently executed emission/distribution recalculator is
/// mandatory to advance a non-converged iteration. No demand scaling, invented
/// distribution losses, month-to-hour disaggregation, or national H5050 posting.
/// The source model is frozen across iterations and both climate cases.
/// </summary>
public static class NativeCoupledIterationRuntime
{
    public interface INativeCircuitRecalculator
    {
        /// <summary>Must re-execute source emitter/distribution physics, not
        /// copy values or label guessed hours as independent source data.</summary>
        R9.SourceYear Recalculate(ClimateBasis climate, int nextIteration,
            R9.SourceYear previous,
            IReadOnlyDictionary<string,IReadOnlyList<double>> observedSignedTerminalKwh);
    }

    public sealed record ClimateExecutionInput(
        EawIso52016HourlyMaterialization BaseMaterialization,
        IReadOnlyList<R10.ZonePartition> FrozenZonePartitions,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> FrozenTerminalCapacities,
        IReadOnlyList<EawAdaptiveControlDefinition>? AdaptiveControls = null,
        IReadOnlyList<EawAvfControlDefinition>? AvfControls = null);

    public sealed record IterationMetric(int Iteration, ClimateBasis Climate,
        double MaxAbsTerminalResidualKwh,double AnnualAbsTerminalResidualKwh,
        double AnnualPumpHydraulicElectricityKwh);

    public sealed record Result(bool CoupledConverged,
        IReadOnlyList<string> Blockers, IReadOnlyList<IterationMetric> Iterations,
        IReadOnlyDictionary<ClimateBasis,P.Plan> ExecutedPhysicalPlans,
        IReadOnlyDictionary<ClimateBasis,R10.Verified> VerifiedIsoResults,
        string NationalPostingStatus)
    {
        public bool H5050ProductionClosed => false; // never certify ownership from iteration alone
    }

    private static void Require(bool ok,string code)
    {
        if (!ok) throw new InvalidOperationException("EN15316-STAGE72R11-" + code);
    }
    private static bool SameTopology(R9.SourceYear a,R9.SourceYear b)
    {
        if(a.Year!=b.Year || a.Climate!=b.Climate ||
           a.FrozenTopologyEvidence!=b.FrozenTopologyEvidence ||
           a.Hours.Count!=b.Hours.Count) return false;
        var old=a.Hours.ToDictionary(x=>(x.HourIndex,x.CircuitId));
        if(old.Count!=a.Hours.Count)return false;
        foreach(var h in b.Hours)
        {
            if(!old.TryGetValue((h.HourIndex,h.CircuitId),out var o) ||
                o.Service!=h.Service || o.TerminalZoneId!=h.TerminalZoneId ||
                o.DistributionZoneId!=h.DistributionZoneId ||
                o.PhysicalStorageId!=h.PhysicalStorageId)return false;
        }
        return true;
    }
    private static bool EquivalentSource(R9.SourceYear a,R9.SourceYear b)
    {
        var old=a.Hours.ToDictionary(x=>(x.HourIndex,x.CircuitId));
        return b.Hours.All(h=>
            old.TryGetValue((h.HourIndex,h.CircuitId),out var x) &&
            x.TerminalUsefulKwh==h.TerminalUsefulKwh &&
            x.DistributionExchangeKwh==h.DistributionExchangeKwh &&
            x.DistributionExchangeInZoneKwh==h.DistributionExchangeInZoneKwh);
    }

    public static Result Execute(
        IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<R8.PumpControl> pumpControls,
        IReadOnlyList<R8.CircuitControl> circuitControls,
        IReadOnlyList<R9.PumpRouting> routings,
        IReadOnlyDictionary<ClimateBasis,R9.SourceYear> frozenOriginalSourceYears,
        IReadOnlyDictionary<ClimateBasis,ClimateExecutionInput> isoInputs,
        INativeCircuitRecalculator? nativeCircuitRecalculator,
        int maximumIterations = 8)
    {
        ArgumentNullException.ThrowIfNull(pumps);
        ArgumentNullException.ThrowIfNull(pumpControls);
        ArgumentNullException.ThrowIfNull(circuitControls);
        ArgumentNullException.ThrowIfNull(routings);
        ArgumentNullException.ThrowIfNull(frozenOriginalSourceYears);
        ArgumentNullException.ThrowIfNull(isoInputs);
        Require(maximumIterations is >=1 and <=100,"ITERATION_LIMIT_INVALID");
        var climates=new[]{ClimateBasis.Site,ClimateBasis.Reference};
        Require(climates.All(x=>frozenOriginalSourceYears.ContainsKey(x) &&
            isoInputs.ContainsKey(x)) && frozenOriginalSourceYears.Count==2 && isoInputs.Count==2,
            "SITE_REFERENCE_INPUTS_MISSING");
        var current=climates.ToDictionary(x=>x,x=>frozenOriginalSourceYears[x]);
        var metrics=new List<IterationMetric>();
        for(int iter=0;iter<maximumIterations;iter++)
        {
            // R9 re-executes the frozen R8 hydraulic/network model from original
            // source circuit receipts. It never changes national H505x kWh.
            var network=R9.Generate(pumps,pumpControls,circuitControls,routings,current);
            if(!network.Complete)
                return new(false,network.Blockers,metrics,
                    new Dictionary<ClimateBasis,P.Plan>(),
                    new Dictionary<ClimateBasis,R10.Verified>(),"HOLD");
            var observed=new Dictionary<ClimateBasis,PostPumpIsoExecutionRuntime.Observation>();
            var verified=new Dictionary<ClimateBasis,R10.Verified>();
            bool allClosed=true;
            foreach(var climate in climates)
            {
                var input=isoInputs[climate];
                Require(input is not null,"ISO_SOURCE_MISSING");
                var response=PostPumpIsoExecutionRuntime.Observe(network.Plans[climate],
                    input!.BaseMaterialization,input.FrozenZonePartitions,
                    input.FrozenTerminalCapacities,input.AdaptiveControls,input.AvfControls);
                observed.Add(climate,response);
                double max=0,sum=0;
                foreach(var zone in response.Prepared.ExpectedTerminalKwh.Keys)
                {
                    var actual=response.DeliveredSignedTerminalKwh[zone];
                    var expected=response.Prepared.ExpectedTerminalKwh[zone];
                    for(int h=0;h<response.Prepared.HourCount;h++)
                    {
                        var diff=Math.Abs(actual[h]-expected[h]);
                        Require(double.IsFinite(diff),"ISO_NONFINITE_DELIVERY");
                        max=Math.Max(max,diff);
                        sum+=diff;
                    }
                }
                // R10 is authoritative for the ultimate pointwise tolerance.
                // Do not loosen R10 by a user-chosen R11 stopping threshold.
                try
                {
                    verified.Add(climate,R10.ValidateExecutedRun(response.Prepared,
                        response.DeliveredSignedTerminalKwh,response.ActualExecutorTraceEvidence));
                }
                catch(InvalidOperationException ex) when(ex.Message.Contains(
                    "ISO_DELIVERY_DIFFERS_FROM_PHYSICAL_CIRCUITS",StringComparison.Ordinal))
                {
                    allClosed=false;
                }
                // Hydraulic electrical work is recorded here as a DIAGNOSTIC,
                // not a second H5050 posting or heating/DHW proportional share.
                double pumpKwh=network.HydraulicOperatingPoints.Where(p=>p.Climate==climate)
                    .Sum(p=>p.PressurePa*p.VolumeFlowM3s/1000d*p.OperatingHours*p.ResolvedExpenditureFactor);
                metrics.Add(new(iter,climate,max,sum,pumpKwh));
            }
            if(allClosed)
            {
                var plans=climates.ToDictionary(x=>x,x=>network.Plans[x] with{
                    IndependentIsoZoneHours=verified[x].IndependentZoneReceipts});
                return new(true,Array.Empty<string>(),metrics,plans,verified,
                    "ITERATED_THERMAL_HYDRAULIC_PHYSICS_ONLY; H5050_PRODUCTION_HOLD");
            }
            if(nativeCircuitRecalculator is null)
                return new(false,new[]{"NATIVE_EMISSION_DISTRIBUTION_RECALCULATOR_MISSING"},
                    metrics,new Dictionary<ClimateBasis,P.Plan>(),
                    new Dictionary<ClimateBasis,R10.Verified>(),"HOLD");
            if(iter==maximumIterations-1) break;
            var next=new Dictionary<ClimateBasis,R9.SourceYear>();
            foreach(var climate in climates)
            {
                var candidate=nativeCircuitRecalculator.Recalculate(climate,iter+1,
                    current[climate],observed[climate].DeliveredSignedTerminalKwh);
                Require(candidate is not null && candidate.IndependentlySolvedIsoZoneHours is null &&
                    SameTopology(current[climate],candidate!),
                    "RECALCULATED_CIRCUIT_TOPOLOGY_CHANGED");
                // Completely unchanged circuit input cannot be a corrective step.
                if(!verified.ContainsKey(climate))
                    Require(!EquivalentSource(current[climate],candidate!),
                        "NONCONVERGED_SOURCE_NOT_RECALCULATED");
                next.Add(climate,candidate!);
            }
            current=next;
        }
        return new(false,new[]{"MAXIMUM_COUPLED_ITERATIONS_EXCEEDED"},metrics,
            new Dictionary<ClimateBasis,P.Plan>(),
            new Dictionary<ClimateBasis,R10.Verified>(),"HOLD");
    }
}
