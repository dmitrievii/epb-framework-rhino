using System;
using System.Collections.Generic;
using System.Linq;
using Ivancalc.Epb.Iso7730;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Read-only postprocessing of one already solved hourly thermal series.
/// No default met/clo/air velocity or RH is invented. Zone Manager must resolve
/// an explicitly sourced operational schedule before this bridge is called.
/// </summary>
public static class EawIso7730ComfortBridge
{
    public enum ComfortStatus
    {
        CalculatedWholeBodyOnly,
        InitializationExcluded,
        Unoccupied,
        MissingOperationalInputs,
        MissingHumidity,
        OutsideIso7730Applicability,
        LegacyMrtNotQualified
    }

    public sealed record OperationalHour(
        bool Occupied,
        double? MetabolicRateMet,
        double? ClothingInsulationClo,
        double? RelativeAirVelocityMS,
        double? ExternalWorkMet,
        string? OperationSourceId,
        double? RelativeHumidityPercent = null,
        double? WaterVapourPressurePa = null,
        string? HumiditySourceId = null);

    public sealed record HourlyAssessment(
        int StepIndex,
        DateTimeOffset Timestamp,
        ComfortStatus Status,
        HourlyComfortResult? Comfort,
        string Diagnostic);

    public sealed record ZoneAssessment(
        string ZoneId,
        string ThermalSolverId,
        string ThermalSourceTraceId,
        IReadOnlyList<HourlyAssessment> Hours);

    public static ZoneAssessment EvaluateZone(
        string zoneId,
        string solverId,
        string traceId,
        EpbThermalBalanceHourlyResult hourly,
        IReadOnlyList<DateTimeOffset> timestamps,
        IReadOnlyList<OperationalHour> operations,
        bool allowLegacy13790Proxy = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zoneId);
        ArgumentException.ThrowIfNullOrWhiteSpace(traceId);
        ArgumentNullException.ThrowIfNull(hourly);
        ArgumentNullException.ThrowIfNull(timestamps);
        ArgumentNullException.ThrowIfNull(operations);
        var source = solverId switch
        {
            "ISO52016" => ExistingMrtComfort.MrtSource.Iso52016AreaWeightedLinear,
            "ISO13790" => ExistingMrtComfort.MrtSource.Iso13790EquivalentSurfaceNode,
            _ => throw new NotSupportedException("The thermal solver must be explicitly identified as ISO52016 or ISO13790.")
        };
        hourly.Validate();
        var n = hourly.SignedLoadWatts.Count;
        if (timestamps.Count != n || operations.Count != n)
            throw new InvalidOperationException("Actual source timestamps and resolved operation profiles must match all thermal hours, including initialization.");
        for (var i = 1; i < n; i++)
            if ((timestamps[i] - timestamps[i - 1]).TotalSeconds != 3600d)
                throw new InvalidOperationException($"Invalid consecutive one-hour UTC chronology at step {i}; do not silently guess DST/holiday policy.");
        var result = new HourlyAssessment[n];
        for (var i = 0; i < n; i++)
        {
            if (i < hourly.InitializationHours)
            {
                result[i] = new(i, timestamps[i], ComfortStatus.InitializationExcluded, null, "Warm-up state; not an occupied reporting result.");
                continue;
            }
            var op = operations[i];
            if (!op.Occupied)
            {
                result[i] = new(i, timestamps[i], ComfortStatus.Unoccupied, null, "No occupied-person PMV/PPD calculated for this hour.");
                continue;
            }
            if (op.MetabolicRateMet is null || op.ClothingInsulationClo is null ||
                op.RelativeAirVelocityMS is null || op.ExternalWorkMet is null ||
                string.IsNullOrWhiteSpace(op.OperationSourceId))
            {
                result[i] = new(i, timestamps[i], ComfortStatus.MissingOperationalInputs, null,
                    "Hourly met/clo/relative velocity/external work and their source must be explicitly resolved by the zone-use owner.");
                continue;
            }
            // The thermal-result humidity is authoritative when present. A competing
            // independently authored humidity value would be ambiguous double ownership.
            var solvedRh = hourly.RelativeHumidityPercent is null ? (double?)null : hourly.RelativeHumidityPercent[i];
            if (solvedRh.HasValue && (op.RelativeHumidityPercent.HasValue || op.WaterVapourPressurePa.HasValue))
                throw new InvalidOperationException($"Ambiguous double humidity ownership for zone {zoneId}, hour {i}.");
            var rh = solvedRh ?? op.RelativeHumidityPercent;
            var pa = op.WaterVapourPressurePa;
            var humiditySource = solvedRh.HasValue ? $"{traceId}:SOLVED-RH" : op.HumiditySourceId;
            if (rh.HasValue == pa.HasValue || string.IsNullOrWhiteSpace(humiditySource))
            {
                result[i] = new(i, timestamps[i], ComfortStatus.MissingHumidity, null,
                    "Exactly one physical humidity value (sourced RH or vapour pressure) is required. EN 16798 humidity limits are not actual zone humidity.");
                continue;
            }
            if (source == ExistingMrtComfort.MrtSource.Iso13790EquivalentSurfaceNode && !allowLegacy13790Proxy)
            {
                result[i] = new(i, timestamps[i], ComfortStatus.LegacyMrtNotQualified, null,
                    "ISO 13790 SurfaceC is the 5R1C equivalent node, not per-face or occupied-point MRT; research-only opt-in required.");
                continue;
            }
            var state = new ExistingMrtComfort.SolvedZoneHour(zoneId, timestamps[i], solverId, traceId,
                hourly.AirTemperatureCelsius[i], hourly.MeanRadiantTemperatureCelsius[i], source);
            var usage = new ExistingMrtComfort.OccupantHour(
                op.MetabolicRateMet.Value, op.ClothingInsulationClo.Value,
                op.RelativeAirVelocityMS.Value, rh, pa, op.ExternalWorkMet.Value,
                op.OperationSourceId!, humiditySource!);
            try
            {
                var comfort = ExistingMrtComfort.Calculate(state, usage, allowLegacy13790Proxy);
                result[i] = new(i, timestamps[i], ComfortStatus.CalculatedWholeBodyOnly, comfort,
                    "Whole-body PMV/PPD only; ISO 7730 local comfort/category evaluation remains incomplete until local measurements are supplied.");
            }
            catch (ArgumentException e)
            {
                result[i] = new(i, timestamps[i], ComfortStatus.OutsideIso7730Applicability, null,
                    $"Fail-closed ISO 7730 applicability/input check: {e.Message}");
            }
            catch (InvalidOperationException e) when (e.Message.Contains("did not converge", StringComparison.OrdinalIgnoreCase))
            {
                result[i] = new(i, timestamps[i], ComfortStatus.OutsideIso7730Applicability, null,
                    $"ISO 7730 iteration not converged: {e.Message}");
            }
        }
        return new(zoneId, solverId, traceId, Array.AsReadOnly(result));
    }

    /// <summary>Consumes the existing EPB zone result and never posts energy back to the ledger.</summary>
    public static IReadOnlyList<ZoneAssessment> EvaluateBuilding(
        EpbThermalBalanceResult thermal,
        string sourceTraceId,
        IReadOnlyDictionary<string, IReadOnlyList<DateTimeOffset>> timestampsByZone,
        IReadOnlyDictionary<string, IReadOnlyList<OperationalHour>> operationsByZone,
        bool allowLegacy13790Proxy = false)
    {
        ArgumentNullException.ThrowIfNull(thermal);
        ArgumentNullException.ThrowIfNull(timestampsByZone);
        ArgumentNullException.ThrowIfNull(operationsByZone);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceTraceId);
        var solver = thermal.MethodOwner.Contains("ISO 52016-1", StringComparison.OrdinalIgnoreCase) ? "ISO52016" :
            thermal.MethodOwner.Contains("ISO 13790", StringComparison.OrdinalIgnoreCase) ? "ISO13790" :
            throw new NotSupportedException("No qualified ISO 7730 MRT source for this EPB thermal method.");
        var known = thermal.Zones.Select(z => z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if (timestampsByZone.Keys.Any(x => !known.Contains(x)) || operationsByZone.Keys.Any(x => !known.Contains(x)))
            throw new InvalidOperationException("Comfort inputs reference an unknown thermal zone.");
        var results = new List<ZoneAssessment>();
        foreach (var z in thermal.Zones)
        {
            if (z.Hourly is null)
                throw new InvalidOperationException($"Zone '{z.ZoneId}' does not contain hourly thermal results.");
            if (!timestampsByZone.TryGetValue(z.ZoneId, out var timestamps) ||
                !operationsByZone.TryGetValue(z.ZoneId, out var operations))
                throw new InvalidOperationException($"Zone '{z.ZoneId}' lacks a complete timestamp or operational schedule; no defaults permitted.");
            results.Add(EvaluateZone(z.ZoneId, solver, sourceTraceId, z.Hourly, timestamps, operations, allowLegacy13790Proxy));
        }
        return results;
    }
}
