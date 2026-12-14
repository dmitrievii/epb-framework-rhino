using System;

namespace Ivancalc.Epb.Iso7730;

/// <summary>
/// The primary WP-01.3 route reuses the MRT computed by the same active thermal solver.
/// No solar, wall or HVAC state is recomputed. The occupied-point/view-factor MRT
/// remains unqualified; see GAP-7730-MRT-001.
/// </summary>
public static class ExistingMrtComfort
{
    public const string MrtGap = "GAP-7730-MRT-001";
    public const string Iso13790ProxyGap = "GAP-7730-MRT-13790-002";

    public enum MrtSource
    {
        Iso52016AreaWeightedLinear = 1,
        Iso13790EquivalentSurfaceNode = 2
    }

    public sealed record SolvedZoneHour(
        string ZoneId,
        DateTimeOffset Timestamp,
        string ThermalSolverId,
        string SourceTraceId,
        double AirTemperatureC,
        double SolverMeanRadiantTemperatureC,
        MrtSource Source);

    public sealed record OccupantHour(
        double MetabolicRateMet,
        double ClothingInsulationClo,
        double RelativeAirVelocityMS,
        double? RelativeHumidityPercent,
        double? WaterVapourPressurePa,
        double ExternalWorkMet,
        string OperationProfileSourceId,
        string HumiditySourceId);

    /// <summary>
    /// Separate legacy 5R1C theta_s from a physical surface collection.
    /// Allowing its use as MRT is an explicit, noncertifying research choice.
    /// </summary>
    public static HourlyComfortResult Calculate(
        SolvedZoneHour state,
        OccupantHour operation,
        bool allowLegacy13790Proxy = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(state.ZoneId);
        ArgumentException.ThrowIfNullOrWhiteSpace(state.ThermalSolverId);
        ArgumentException.ThrowIfNullOrWhiteSpace(state.SourceTraceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation.OperationProfileSourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation.HumiditySourceId);
        if (!double.IsFinite(state.AirTemperatureC) || !double.IsFinite(state.SolverMeanRadiantTemperatureC))
            throw new ArgumentOutOfRangeException(nameof(state), "A finite same-hour thermal state is required.");
        if (operation.RelativeHumidityPercent.HasValue == operation.WaterVapourPressurePa.HasValue)
            throw new ArgumentException("Exactly one sourced humidity variable is required.", nameof(operation));
        if (state.Source == MrtSource.Iso13790EquivalentSurfaceNode && !allowLegacy13790Proxy)
            throw new NotSupportedException("ISO 13790 5R1C theta_s is an equivalent node, not a geometric occupied-point MRT. Explicit research opt-in required.");
        if (state.Source != MrtSource.Iso13790EquivalentSurfaceNode && state.Source != MrtSource.Iso52016AreaWeightedLinear)
            throw new NotSupportedException("Unrecognized MRT provenance.");

        var method = state.Source == MrtSource.Iso52016AreaWeightedLinear
            ? "ISO52016-1-EXISTING-AREA-WEIGHTED-MRT"
            : "ISO13790-ANNEX-C-EQUIVALENT-NODE-PROXY-RESEARCH";
        var gap = state.Source == MrtSource.Iso52016AreaWeightedLinear ? MrtGap : Iso13790ProxyGap;
        var mrt = new MrtResult(state.SolverMeanRadiantTemperatureC,
            state.Source == MrtSource.Iso52016AreaWeightedLinear ? MrtMethod.SolverProvidedAreaWeightedLinear : MrtMethod.Iso13790EquivalentSurfaceNodeProxy,
            gap, state.SourceTraceId);
        var pmv = Iso7730Calculator.Calculate(new PmvInput(
            state.AirTemperatureC, mrt.MeanRadiantTemperatureC,
            operation.RelativeAirVelocityMS, operation.RelativeHumidityPercent,
            operation.WaterVapourPressurePa, operation.MetabolicRateMet,
            operation.ClothingInsulationClo, operation.ExternalWorkMet));
        return new HourlyComfortResult(state.ZoneId, state.Timestamp, state.ThermalSolverId,
            mrt, pmv, Iso7730Calculator.StandardEdition, $"ISO7730-2025|{method}|{operation.OperationProfileSourceId}|{operation.HumiditySourceId}");
    }
}
