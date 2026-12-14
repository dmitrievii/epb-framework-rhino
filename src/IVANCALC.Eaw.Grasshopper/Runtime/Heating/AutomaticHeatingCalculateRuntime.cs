using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Iso52016;
using R6 = IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R8 = IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using R9 = IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R10 = IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;
using R11 = IVANCALC.Eaw.Grasshopper.Runtime.NativeCoupledIterationRuntime;
using R12 = IVANCALC.Eaw.Grasshopper.Runtime.ProductionNativeCircuitRecalculator;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Native, no-manual-hourly-plan entry to R11 for the R12 supported HEATING-only
/// boundary. Produces first-pass circuit hours from actual baseline ISO execution,
/// then re-runs EN15316-2 terminal delivery + H5056 distribution for every R11
/// iteration. The terminal availability schedule is an independently supplied
/// physical capacity, NOT inferred from demand or month/annual H505x values.
/// This entry does not post H5050, allocate generators, or prove all-service
/// HVAC integration. Other services, shared emitters, and storage remain HOLD.
/// </summary>
public static class AutomaticHeatingCalculateRuntime
{
    public sealed record Result(bool NativeHeatingConverged,
        IReadOnlyList<string> Blockers, R11.Result? Iteration,
        string PostingStatus)
    {
        public bool H5050ProductionClosed => false;
    }
    private static void Require(bool ok,string code)
    {
        if(!ok)throw new InvalidOperationException("EN15316-STAGE72R12-"+code);
    }

    /// <summary>Production-facing admission: never turn incomplete circuits,
    /// mismatched source climate, or unsupported services into a completed energy
    /// certificate. Recoverable validation errors yield a documented HOLD.</summary>
    public static Result TryExecute(
        int year,string topology,
        IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<R8.PumpControl> pumpsControl,
        IReadOnlyList<R8.CircuitControl> circuitsControl,
        IReadOnlyList<R9.PumpRouting> routings,
        IReadOnlyDictionary<ClimateBasis,IReadOnlyList<R12.CircuitYearInput>> nativeCircuits,
        IReadOnlyDictionary<ClimateBasis,R11.ClimateExecutionInput> isoInputs,
        int maxIterations=8)
    {
        try
        {
            return Execute(year,topology,pumps,pumpsControl,circuitsControl,
                routings,nativeCircuits,isoInputs,maxIterations);
        }
        catch(InvalidOperationException ex) when(ex.Message.StartsWith("EN15316-",StringComparison.Ordinal) ||
            ex.Message.StartsWith("EN2-",StringComparison.Ordinal) ||
            ex.Message.StartsWith("REPAIR7-",StringComparison.Ordinal))
        {
            return new(false, new[]{ex.Message}, null,
                "HOLD: SOURCE_OR_NATIVE_PHYSICAL_CLOSURE_UNRESOLVED; H5050_NOT_POSTED");
        }
    }

    public static Result Execute(
        int year,string topology,
        IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<R8.PumpControl> pumpsControl,
        IReadOnlyList<R8.CircuitControl> circuitsControl,
        IReadOnlyList<R9.PumpRouting> routings,
        IReadOnlyDictionary<ClimateBasis,IReadOnlyList<R12.CircuitYearInput>> nativeCircuits,
        IReadOnlyDictionary<ClimateBasis,R11.ClimateExecutionInput> isoInputs,
        int maxIterations=8)
    {
        ArgumentNullException.ThrowIfNull(pumps);
        ArgumentNullException.ThrowIfNull(pumpsControl);
        ArgumentNullException.ThrowIfNull(circuitsControl);
        ArgumentNullException.ThrowIfNull(routings);
        ArgumentNullException.ThrowIfNull(nativeCircuits);
        ArgumentNullException.ThrowIfNull(isoInputs);
        Require(!string.IsNullOrWhiteSpace(topology) && year is >=1900 and <=2200,
            "YEAR_OR_TOPOLOGY_INVALID");
        Require(nativeCircuits.Count==2 && isoInputs.Count==2 &&
            nativeCircuits.ContainsKey(ClimateBasis.Site) &&
            nativeCircuits.ContainsKey(ClimateBasis.Reference) &&
            isoInputs.ContainsKey(ClimateBasis.Site) &&
            isoInputs.ContainsKey(ClimateBasis.Reference),"SITE_REFERENCE_REQUIRED");
        var recalculator=new R12(nativeCircuits);
        int n=DateTime.IsLeapYear(year)?8784:8760;
        var initial=new Dictionary<ClimateBasis,R9.SourceYear>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var execution=isoInputs[climate];
            Require(execution is not null && execution.BaseMaterialization is {IsReady:true},
                "BASE_ISO_MATERIALIZATION_MISSING");
            var materialization=execution!.BaseMaterialization;
            var inputs=nativeCircuits[climate];
            Require(inputs.Count>0 && inputs.All(x=>x.FrozenTopologyEvidence==topology),
                "SOURCE_TOPOLOGY_MISMATCH");
            var set=inputs.Select(x=>x.TerminalZoneId).ToHashSet(StringComparer.Ordinal);
            Require(set.SetEquals(materialization.InputsByZoneId.Keys) &&
                set.SetEquals(execution.FrozenTerminalCapacities.Keys),
                "ZONE_AND_EMITTER_CAPACITIES_INCOMPLETE");
            var axis=materialization.InputsByZoneId.Values.First();
            Require(axis.AnnualHours==n && axis.Boundary.Count==n+axis.InitializationHours &&
                materialization.PreparedWeatherSamples.Count==axis.Boundary.Count,
                "YEAR_AND_INITIALIZATION_AXIS_MISMATCH");
            // R12's independently authored terminal supply and circuit weather must
            // refer to THIS executed ISO axis. A matching zone name or a free-text
            // CLIMATE: label alone does not prove that linkage.
            foreach(var circuit in inputs)
            {
                var cap=execution.FrozenTerminalCapacities[circuit.TerminalZoneId];
                Require(cap.ZoneId==circuit.TerminalZoneId &&
                    cap.AvailableHeatingWatts.Count==axis.Boundary.Count &&
                    cap.AvailableCoolingWatts.Count==axis.Boundary.Count &&
                    circuit.OutdoorTemperatureCelsius.Count==n &&
                    circuit.IndependentlyAvailableTerminalHeatingKwh.Count==n &&
                    circuit.FrozenHeatingCircuit.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
                    "FROZEN_ZONE_AND_TERMINAL_SOURCE_UNLINKED");
                Require(Enumerable.Range(0,n).All(h=>
                    Math.Abs(circuit.OutdoorTemperatureCelsius[h]-
                        materialization.PreparedWeatherSamples[axis.InitializationHours+h].DryBulbTemperatureC)<=1e-7 &&
                    Math.Abs(circuit.IndependentlyAvailableTerminalHeatingKwh[h]-
                        cap.AvailableHeatingWatts[axis.InitializationHours+h]/1000d)<=1e-7 &&
                    Math.Abs(cap.AvailableCoolingWatts[axis.InitializationHours+h])<=1e-9),
                    "HOURLY_CLIMATE_OR_TERMINAL_CAPACITY_NOT_SOURCE_MATCHED");
            }
            // Actual stateful execution supplies the INITIAL physical ISO terminal
            // delivery. No copied or month-disaggregated first-pass circuit year.
            var executed=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,
                "ISO52016-R12-BASELINE-NATIVE",execution.AdaptiveControls,
                execution.AvfControls,null,execution.FrozenTerminalCapacities);
            var observed=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
            foreach(var zone in executed.ThermalBalance.Zones)
            {
                var hourly=zone.Hourly;
                Require(hourly is not null && hourly.SignedLoadWatts.Count==axis.Boundary.Count,
                    "ACTUAL_ISO_HOURLY_EXECUTION_MISSING");
                observed.Add(zone.ZoneId,hourly!.SignedLoadWatts.Skip(axis.InitializationHours)
                    .Take(n).Select(x=>x/1000d).ToArray());
            }
            var hours=inputs.SelectMany(c=>Enumerable.Range(0,n).Select(i=>
                new R9.OriginalCircuitHour(i,c.CircuitId,P.Service.Heating,
                    c.TerminalZoneId,c.TerminalZoneId,0,0,0,
                    "NATIVE_HOURLY:R12_ACTUAL_ISO_BASELINE"))).ToArray();
            var skeleton=new R9.SourceYear(year,climate,topology,hours);
            initial.Add(climate,recalculator.Recalculate(climate,1,skeleton,observed));
        }
        var result=R11.Execute(pumps,pumpsControl,circuitsControl,routings,
            initial,isoInputs,recalculator,maxIterations);
        return new(result.CoupledConverged,result.Blockers,result,
            "HEATING_ONLY_NATIVE_ITERATION; NATIONAL_H5050_ALL_DEVICE_CLOSURE_HOLD");
    }
}
