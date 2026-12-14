using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using R9 = IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R11 = IVANCALC.Eaw.Grasshopper.Runtime.NativeCoupledIterationRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// R12 production calculation seam for the narrowly supported physical boundary:
/// independent, one-zone SPACE-HEATING circuits with explicitly sourced, hourly
/// available terminal heat and an authored H5056 heating curve/OUTSIDE-zone UA.
/// Runs the existing EN15316-2 sourced terminal delivery reconciler and the
/// existing Stage H heating curve/pipe-loss solver on EVERY updated hour.
/// Does NOT infer delivery from ideal demand, create generator/storage capacity,
/// add a second H5050 posting, or claim cooling/DHW/shared-branch closure.
/// For all other topologies the host must return HOLD rather than applying this
/// single-circuit algorithm to an unsupported physical network.
/// </summary>
public sealed class ProductionNativeCircuitRecalculator : R11.INativeCircuitRecalculator
{
    public sealed record CircuitYearInput(
        string CircuitId, string TerminalZoneId,
        EawResolvedHourlyHeatingCircuit FrozenHeatingCircuit,
        IReadOnlyList<double> OutdoorTemperatureCelsius,
        IReadOnlyList<double> IndependentlyAvailableTerminalHeatingKwh,
        string CapacitySource, string WeatherSource,
        string FrozenTopologyEvidence);

    private readonly IReadOnlyDictionary<ClimateBasis,IReadOnlyDictionary<string,CircuitYearInput>> _inputs;
    public const string Boundary =
        "R12_NATIVE_EN2_EMISSION_DELIVERY_AND_H5056_HEATING_CURVE_REEXECUTION; " +
        "SPACE_HEATING_ONLY; NONRECOVERABLE_UA_ONLY; NO_GENERATOR_STORAGE_OR_H5050_POSTING";

    private static void Require(bool valid,string code)
    {
        if(!valid)throw new InvalidOperationException("EN15316-STAGE72R12-"+code);
    }

    public ProductionNativeCircuitRecalculator(
        IReadOnlyDictionary<ClimateBasis,IReadOnlyList<CircuitYearInput>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Require(source.Count==2&&source.ContainsKey(ClimateBasis.Site)&&
            source.ContainsKey(ClimateBasis.Reference),"BOTH_CLIMATES_REQUIRED");
        var inputs=new Dictionary<ClimateBasis,IReadOnlyDictionary<string,CircuitYearInput>>();
        foreach(var (climate,rows) in source)
        {
            Require(rows is {Count:>0} && rows.All(x=>x is not null &&
                !string.IsNullOrWhiteSpace(x.CircuitId) &&
                !string.IsNullOrWhiteSpace(x.TerminalZoneId) &&
                !string.IsNullOrWhiteSpace(x.FrozenTopologyEvidence) &&
                !string.IsNullOrWhiteSpace(x.WeatherSource) &&
                x.WeatherSource.StartsWith("CLIMATE:",StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(x.CapacitySource) &&
                (x.CapacitySource.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
                 x.CapacitySource.StartsWith("MEASURED:",StringComparison.Ordinal) ||
                 x.CapacitySource.StartsWith("MODEL:",StringComparison.Ordinal))),
                "SOURCE_PROVENANCE_MISSING");
            Require(rows.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()==rows.Count &&
                rows.Select(x=>x.TerminalZoneId).Distinct(StringComparer.Ordinal).Count()==rows.Count,
                "CIRCUIT_ZONE_OWNERSHIP_NOT_ONE_TO_ONE");
            foreach(var row in rows)
            {
                Require(row.FrozenHeatingCircuit is not null,"HEATING_SNAPSHOT_MISSING");
                row.FrozenHeatingCircuit!.Validate();
                Require(row.FrozenHeatingCircuit.NonRecoverableDistributionUaWattsPerKelvin.HasValue &&
                    row.FrozenHeatingCircuit.DistributionLossEnvironmentTemperatureCelsius.HasValue,
                    "NONRECOVERABLE_PIPE_BOUNDARY_UNRESOLVED");
                var n=row.OutdoorTemperatureCelsius?.Count??0;
                Require(n is 8760 or 8784 && row.IndependentlyAvailableTerminalHeatingKwh is { Count:>0 } &&
                    row.IndependentlyAvailableTerminalHeatingKwh.Count==n &&
                    row.OutdoorTemperatureCelsius!.All(double.IsFinite) &&
                    row.IndependentlyAvailableTerminalHeatingKwh.All(x=>double.IsFinite(x)&&x>=0),
                    "COMPLETE_INDEPENDENT_HOURLY_SOURCE_REQUIRED");
            }
            inputs.Add(climate,rows.ToDictionary(x=>x.CircuitId,StringComparer.Ordinal));
        }
        _inputs=inputs;
    }

    public R9.SourceYear Recalculate(ClimateBasis climate,int nextIteration,
        R9.SourceYear previous,
        IReadOnlyDictionary<string,IReadOnlyList<double>> observedSignedTerminalKwh)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(observedSignedTerminalKwh);
        Require(nextIteration>=1 && previous.Climate==climate,"CLIMATE_OR_ITERATION_MISMATCH");
        Require(_inputs.ContainsKey(climate),"CLIMATE_SOURCE_MISSING");
        var circuits=_inputs[climate];
        Require(previous.IndependentlySolvedIsoZoneHours is null,"DUPLICATE_ISO_OWNER");
        var n=DateTime.IsLeapYear(previous.Year)?8784:8760;
        Require(previous.Hours.Count==n*circuits!.Count &&
            previous.Hours.Select(x=>x.CircuitId).ToHashSet(StringComparer.Ordinal).SetEquals(circuits.Keys),
            "CIRCUIT_YEAR_INCOMPLETE");
        var zones=circuits.Values.Select(x=>x.TerminalZoneId).ToHashSet(StringComparer.Ordinal);
        Require(observedSignedTerminalKwh.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones),
            "ISO_ZONE_CIRCUIT_SET_MISMATCH");
        foreach(var c in circuits.Values)
        {
            Require(c.FrozenTopologyEvidence==previous.FrozenTopologyEvidence &&
                c.OutdoorTemperatureCelsius.Count==n &&
                observedSignedTerminalKwh[c.TerminalZoneId].Count==n,
                "FROZEN_TOPOLOGY_OR_TIME_AXIS_MISMATCH");
            Require(observedSignedTerminalKwh[c.TerminalZoneId].All(x=>double.IsFinite(x)&&x>=0),
                "COOLING_OR_NONFINITE_DEMAND_UNSUPPORTED");
        }
        var prior=previous.Hours.ToDictionary(x=>(x.HourIndex,x.CircuitId));
        Require(prior.Count==previous.Hours.Count &&
            previous.Hours.All(h=>h.HourIndex>=0&&h.HourIndex<n &&
                circuits.TryGetValue(h.CircuitId,out var c) &&
                h.TerminalZoneId==c.TerminalZoneId && h.Service==P.Service.Heating &&
                h.DistributionExchangeInZoneKwh==0 &&
                h.PhysicalStorageId is null &&
                !string.IsNullOrWhiteSpace(h.IndependentHourlySourceEvidence)),
            "UNSUPPORTED_SERVICE_STORAGE_OR_ZONE_PLACEMENT");

        var updated=new List<R9.OriginalCircuitHour>(previous.Hours.Count);
        foreach(var c in circuits.Values.OrderBy(x=>x.CircuitId,StringComparer.Ordinal))
        {
            var demand=observedSignedTerminalKwh[c.TerminalZoneId];
            // Existing EN 15316-2 reconciler is executed on the actual yearly
            // hour vectors. Available kWh is independently sourced, not set equal
            // to ISO demand. A limited terminal never invents supplied heat.
            var delivered=En15316Part2HourlyDeliveryRuntime.Reconcile(
                c.TerminalZoneId,demand, new double[n],
                c.IndependentlyAvailableTerminalHeatingKwh, new double[n],
                c.CapacitySource, Array.Empty<En15316Part2HourlyDeliveryRuntime.Auxiliary>());
            for(int hour=0;hour<n;hour++)
            {
                var old=prior[(hour,c.CircuitId)];
                var useful=delivered.Hours[hour].DeliveredHeatingKwh;
                var curve=HourlyHeatingCircuitRuntime.Evaluate(
                    c.FrozenHeatingCircuit,c.OutdoorTemperatureCelsius[hour],useful,1);
                Require(Math.Abs(curve.IdealZoneHeatingDemandKilowattHours-useful)<1e-9 &&
                    double.IsFinite(curve.NonRecoverableDistributionLossKilowattHours) &&
                    curve.NonRecoverableDistributionLossKilowattHours>=0,
                    "NATIVE_HOURLY_FIRST_LAW_NOT_CLOSED");
                updated.Add(old with {
                    TerminalUsefulKwh=useful,
                    DistributionExchangeKwh=curve.NonRecoverableDistributionLossKilowattHours,
                    DistributionExchangeInZoneKwh=0,
                    IndependentHourlySourceEvidence=
                        "NATIVE_HOURLY:R12_EN15316_2_DELIVERY_H5056_CURVE:"+c.CircuitId});
            }
        }
        return previous with{Hours=updated.AsReadOnly()};
    }
}
