using System;
using System.Collections.Generic;
using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Converts frozen Zone Manager operational data into the per-hour input of ISO 7730.
/// Does not infer met/clo/velocity from EN 16798 energy-gain density or its humidity limits.
/// Missing values stay missing, so the read-only ISO 7730 bridge marks the hour incomplete.
/// </summary>
public static class EawIso7730OperationalResolver
{
    public sealed record PersonConditions(
        double? MetabolicRateMet,
        double? ClothingInsulationClo,
        double? RelativeAirVelocityMS,
        double? ExternalWorkMet,
        string? AuthoredSourceId,
        double? RelativeHumidityPercent = null,
        double? WaterVapourPressurePa = null,
        string? HumiditySourceId = null);

    public static IReadOnlyList<EawIso7730ComfortBridge.OperationalHour> Resolve(
        IReadOnlyList<EpbHourlyOperatingState> frozenUseHours,
        IReadOnlyList<PersonConditions> frozenPersonHours)
    {
        ArgumentNullException.ThrowIfNull(frozenUseHours);
        ArgumentNullException.ThrowIfNull(frozenPersonHours);
        if (frozenUseHours.Count != frozenPersonHours.Count)
            throw new InvalidOperationException("Zone use and person-condition hourly series must align exactly, including initialization.");
        var result = new EawIso7730ComfortBridge.OperationalHour[frozenUseHours.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var occupancy = frozenUseHours[i].OccupancyFactor;
            if (!double.IsFinite(occupancy) || occupancy < 0)
                throw new ArgumentOutOfRangeException(nameof(frozenUseHours), $"Invalid occupancy factor at hour {i}.");
            var person = frozenPersonHours[i];
            if (person is null) throw new ArgumentException($"Missing person-condition record at hour {i}.", nameof(frozenPersonHours));
            result[i] = new EawIso7730ComfortBridge.OperationalHour(
                occupancy > 0,
                person.MetabolicRateMet,
                person.ClothingInsulationClo,
                person.RelativeAirVelocityMS,
                person.ExternalWorkMet,
                person.AuthoredSourceId,
                person.RelativeHumidityPercent,
                person.WaterVapourPressurePa,
                person.HumiditySourceId);
        }
        return Array.AsReadOnly(result);
    }
}
