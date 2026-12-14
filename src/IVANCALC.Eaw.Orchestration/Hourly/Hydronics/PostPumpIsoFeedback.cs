using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R10: lossless system-heat source materialization for an ACTUAL second
/// ISO 52016-1 execution. This prepares only in-room pipe and motor heat, not
/// terminal HVAC energy, user gains, pump electricity or national H5050 rows.
/// It cannot certify a thermal re-run by itself: ValidateExecutedRun must be
/// called with the actual delivery read from the post-injection ISO executor.
/// </summary>
public static class PostPumpIsoFeedback
{
    public sealed record ZonePartition(string ZoneId, double ConvectiveFraction,
        string IndependentlyAuthoredPartitionEvidence);
    public sealed record Prepared(int Year, ClimateBasis Climate, string FrozenTopologyEvidence,
        IReadOnlyDictionary<string, IReadOnlyList<double>> ConvectiveWatts,
        IReadOnlyDictionary<string, IReadOnlyList<double>> RadiantWatts,
        IReadOnlyDictionary<string, IReadOnlyList<double>> ExpectedTerminalKwh,
        IReadOnlyDictionary<string, IReadOnlyList<double>> ExpectedZoneNetKwh,
        int HourCount, IReadOnlyList<string> ReceiptZoneIds);
    public sealed record Verified(IReadOnlyList<P.IsoZoneHour> IndependentZoneReceipts,
        double MaximumTerminalResidualKwh, double AnnualInjectedZoneHeatKwh,
        string ExecutionBoundary);

    private static void Require(bool ok, string code)
    {
        if (!ok) throw new InvalidOperationException("EN15316-STAGE72R10-" + code);
    }
    private static bool Near(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-7 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)));

    public static Prepared Prepare(P.Plan plan, IReadOnlyList<string> isoZoneIds,
        IReadOnlyList<ZonePartition> partitions)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(isoZoneIds);
        ArgumentNullException.ThrowIfNull(partitions);
        Require(plan.Year >= 1900 && plan.Year <= 2200 &&
            !string.IsNullOrWhiteSpace(plan.FrozenTopologyEvidence), "INVALID_CALENDAR_OR_TOPOLOGY");
        int n = DateTime.IsLeapYear(plan.Year) ? 8784 : 8760;
        Require(isoZoneIds.Count > 0 && isoZoneIds.All(x => !string.IsNullOrWhiteSpace(x)) &&
            isoZoneIds.Distinct(StringComparer.Ordinal).Count() == isoZoneIds.Count,
            "ISO_ZONE_INVENTORY_INVALID");
        var known = isoZoneIds.ToHashSet(StringComparer.Ordinal);
        Require(plan.Circuits is {Count: > 0} &&
            plan.Circuits.All(x => x is not null && x.HourIndex >= 0 && x.HourIndex < n &&
                known.Contains(x.TerminalZoneId) && known.Contains(x.DistributionZoneId) &&
                !string.IsNullOrWhiteSpace(x.CircuitId) &&
                double.IsFinite(x.TerminalUsefulKwh) && x.TerminalUsefulKwh >= 0 &&
                double.IsFinite(x.DistributionExchangeInZoneKwh) && x.DistributionExchangeInZoneKwh >= 0 &&
                double.IsFinite(x.PumpHeatToZoneKwh) && x.PumpHeatToZoneKwh >= 0),
            "CIRCUIT_SOURCE_MISSING_OR_INVALID");
        var pair = new HashSet<(int, string)>();
        foreach (var row in plan.Circuits)
            Require(pair.Add((row.HourIndex, row.CircuitId)), "DUPLICATE_CIRCUIT_HOUR");
        foreach (var id in plan.Circuits.Select(x => x.CircuitId).Distinct(StringComparer.Ordinal))
            Require(plan.Circuits.Count(x => x.CircuitId == id) == n, "INCOMPLETE_CIRCUIT_YEAR");
        Require(partitions.All(x => x is not null && !string.IsNullOrWhiteSpace(x.ZoneId)) &&
            partitions.Select(x => x.ZoneId).Distinct(StringComparer.Ordinal).Count() == partitions.Count,
            "PARTITION_IDENTITY_INVALID");
        var byZone = partitions.ToDictionary(x => x.ZoneId, x => x, StringComparer.Ordinal);
        Require(partitions.Count == byZone.Count && partitions.All(p =>
            known.Contains(p.ZoneId) && double.IsFinite(p.ConvectiveFraction) &&
            p.ConvectiveFraction >= 0 && p.ConvectiveFraction <= 1 &&
            p.IndependentlyAuthoredPartitionEvidence?.StartsWith("ZONE_MANAGER:", StringComparison.Ordinal) == true),
            "EXPLICIT_RADIANT_CONVECTIVE_PARTITION_REQUIRED");
        var conv = isoZoneIds.ToDictionary(x => x, _ => new double[n], StringComparer.Ordinal);
        var rad = isoZoneIds.ToDictionary(x => x, _ => new double[n], StringComparer.Ordinal);
        var terminal = isoZoneIds.ToDictionary(x => x, _ => new double[n], StringComparer.Ordinal);
        var net = isoZoneIds.ToDictionary(x => x, _ => new double[n], StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in plan.Circuits)
        {
            var terminalSigned = row.Service == P.Service.Heating ? row.TerminalUsefulKwh :
                row.Service == P.Service.Cooling ? -row.TerminalUsefulKwh : 0d;
            terminal[row.TerminalZoneId][row.HourIndex] += terminalSigned;
            net[row.TerminalZoneId][row.HourIndex] += terminalSigned;
            var pipeSign = row.Service == P.Service.Cooling ? -1d : 1d;
            var zoneSource = pipeSign * row.DistributionExchangeInZoneKwh + row.PumpHeatToZoneKwh;
            if (row.DistributionExchangeInZoneKwh != 0 || row.PumpHeatToZoneKwh != 0)
                used.Add(row.DistributionZoneId);
            net[row.DistributionZoneId][row.HourIndex] += zoneSource;
            if (!byZone.TryGetValue(row.DistributionZoneId, out var split))
            {
                Require(zoneSource == 0, "UNOWNED_ZONE_SOURCE_PARTITION");
                continue;
            }
            conv[row.DistributionZoneId][row.HourIndex] += zoneSource * split.ConvectiveFraction * 1000d;
            rad[row.DistributionZoneId][row.HourIndex] += zoneSource * (1d - split.ConvectiveFraction) * 1000d;
        }
        Require(used.SetEquals(byZone.Keys), "PARTITION_TO_SOURCE_TOPOLOGY_MISMATCH");
        var receiptZones = plan.Circuits.Select(x => x.DistributionZoneId)
            .Concat(plan.Circuits.Where(x => x.Service != P.Service.Dhw).Select(x => x.TerminalZoneId))
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        return new(plan.Year, plan.Climate, plan.FrozenTopologyEvidence,
            conv.ToDictionary(k => k.Key, k => (IReadOnlyList<double>)Array.AsReadOnly(k.Value)),
            rad.ToDictionary(k => k.Key, k => (IReadOnlyList<double>)Array.AsReadOnly(k.Value)),
            terminal.ToDictionary(k => k.Key, k => (IReadOnlyList<double>)Array.AsReadOnly(k.Value)),
            net.ToDictionary(k => k.Key, k => (IReadOnlyList<double>)Array.AsReadOnly(k.Value)), n, receiptZones);
    }

    /// <summary>
    /// The caller MUST supply actual ISO executor terminal delivery from the
    /// post-pump-heat execution; passing baseline/ideal loads is not valid.
    /// Unaccounted terminal delivery, even in an otherwise empty zone, is an error.
    /// </summary>
    public static Verified ValidateExecutedRun(Prepared prepared,
        IReadOnlyDictionary<string, IReadOnlyList<double>> deliveredSignedTerminalKwh,
        string actualExecutorTraceEvidence)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(deliveredSignedTerminalKwh);
        Require(!string.IsNullOrWhiteSpace(actualExecutorTraceEvidence) &&
            actualExecutorTraceEvidence.StartsWith("ISO52016:R10_EXECUTED_AFTER_HEAT_INJECTION:", StringComparison.Ordinal) &&
            actualExecutorTraceEvidence.Length > "ISO52016:R10_EXECUTED_AFTER_HEAT_INJECTION:".Length,
            "ACTUAL_EXECUTOR_TRACE_REQUIRED");
        Require(deliveredSignedTerminalKwh.Count == prepared.ExpectedTerminalKwh.Count &&
            deliveredSignedTerminalKwh.Keys.ToHashSet(StringComparer.Ordinal)
                .SetEquals(prepared.ExpectedTerminalKwh.Keys), "REPLAY_ZONE_COVERAGE_INVALID");
        var receipts = new List<P.IsoZoneHour>();
        double maxError = 0, injected = 0;
        foreach (var zone in prepared.ExpectedTerminalKwh.Keys.OrderBy(x => x, StringComparer.Ordinal))
        {
            var delivered = deliveredSignedTerminalKwh[zone];
            Require(delivered is not null && delivered.Count == prepared.HourCount,
                "REPLAY_HOURLY_AXIS_INVALID");
            for (int hour = 0; hour < prepared.HourCount; hour++)
            {
                var actual = delivered![hour];
                var expected = prepared.ExpectedTerminalKwh[zone][hour];
                Require(Near(actual, expected), "ISO_DELIVERY_DIFFERS_FROM_PHYSICAL_CIRCUITS");
                maxError = Math.Max(maxError, Math.Abs(actual - expected));
                double zoneSource = (prepared.ConvectiveWatts[zone][hour] +
                    prepared.RadiantWatts[zone][hour]) / 1000d;
                injected += zoneSource;
                var expectedNet = prepared.ExpectedZoneNetKwh[zone][hour];
                Require(Near(actual + zoneSource, expectedNet), "ISO_NET_ZONE_HEAT_NOT_CLOSED");
                if (prepared.ReceiptZoneIds.Contains(zone, StringComparer.Ordinal))
                    receipts.Add(new P.IsoZoneHour(hour, zone, actual + zoneSource,
                        "ISO52016:POST_PUMP_FEEDBACK:" + actualExecutorTraceEvidence));
            }
        }
        return new(receipts.AsReadOnly(), maxError, injected,
            "ACTUAL_ISO52016_REEXECUTION_AUDITED_NO_H5050_POSTING");
    }
}
