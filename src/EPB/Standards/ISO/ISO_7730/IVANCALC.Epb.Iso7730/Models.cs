using System;
using System.Collections.Generic;

namespace Ivancalc.Epb.Iso7730;

/// <summary>ISO 7730:2025 Annex D inputs. Exactly one humidity representation must be supplied.</summary>
public sealed record PmvInput(
    double AirTemperatureC,
    double MeanRadiantTemperatureC,
    double RelativeAirVelocityMS,
    double? RelativeHumidityPercent,
    double? WaterVapourPressurePa,
    double MetabolicRateMet,
    double ClothingInsulationClo,
    double ExternalWorkMet = 0.0);

/// <summary>Whole-body comfort calculation. Do not interpret PMV alone as category acceptance.</summary>
public sealed record PmvResult(
    double Pmv,
    double PpdPercent,
    double ClothingSurfaceTemperatureC,
    double ConvectiveHeatTransferCoefficientWM2K,
    double ClothingAreaFactor,
    double WaterVapourPressurePa,
    int IterationCount);

public sealed record ClothingSurfaceTemperatureResult(
    double ClothingSurfaceTemperatureC,
    double ConvectiveHeatTransferCoefficientWM2K,
    int IterationCount,
    double Xn);

public sealed record DynamicClothingCorrectionResult(
    double RelativeAirVelocityUsedMS,
    double WalkingSpeedUsedMS,
    double ResultantTotalInsulationDressedClo,
    double ResultantAirLayerInsulationClo,
    double ResultantDynamicClothingInsulationClo,
    string CorrectionBranch);

public sealed record CategoryInputs(
    double Pmv,
    double PpdPercent,
    double? DraughtRatePercent = null,
    double? VerticalTemperatureDifferencePdPercent = null,
    double? FloorTemperaturePdPercent = null,
    double? RadiantAsymmetryPdPercent = null,
    double? VerticalAirTemperatureDifferenceC = null,
    double? FloorTemperatureC = null,
    double? RadiantTemperatureAsymmetryK = null,
    string? AsymmetryType = null);

public sealed record CriterionCheckResult(
    string CriterionId,
    string SourceReference,
    double? Value,
    string Comparison,
    string? Limit,
    bool? Passed,
    bool RequiredForCompleteCategory,
    string Comments);

public sealed record CategoryComplianceResult(
    string Category,
    bool WholeBodyPassed,
    bool LocalComfortEvaluated,
    bool AllEvaluatedChecksPassed,
    bool CompleteCategoryEvaluation,
    bool? CategoryPassedIfComplete,
    IReadOnlyList<CriterionCheckResult> Checks,
    IReadOnlyList<string> Notes);

/// <summary>Surface temperature from the active thermal solver (not an air/mass-node temperature).</summary>
public sealed record InteriorSurfaceTemperature(
    string SurfaceId,
    double NetInteriorAreaM2,
    double SurfaceTemperatureC);

/// <summary>Immutable one-zone/one-timestep thermal solver surface-temperature snapshot.</summary>
public sealed record ZoneSurfaceSnapshot(
    string ZoneId,
    DateTimeOffset Timestamp,
    string ThermalSolverId,
    IReadOnlyList<InteriorSurfaceTemperature> Surfaces,
    string SourceTraceId);

public interface IZoneSurfaceTemperatureProvider
{
    ZoneSurfaceSnapshot GetInteriorSurfaceTemperatures(string zoneId, DateTimeOffset timestamp);
}

public enum MrtMethod
{
    SolverProvidedAreaWeightedLinear = 0,
    // Future view-factor method is not included in this release.
    Iso13790EquivalentSurfaceNodeProxy = 3
}

public sealed record MrtResult(double MeanRadiantTemperatureC, MrtMethod Method, string GapId, string SourceTraceId);

/// <summary>Explicit EPB temperature provenance to avoid silent ISO 13790/52016 model mixing.</summary>
public sealed record HourlyComfortResult(
    string ZoneId,
    DateTimeOffset Timestamp,
    string ThermalSolverId,
    MrtResult Mrt,
    PmvResult WholeBody,
    string StandardEdition,
    string CalculationMethodId);
