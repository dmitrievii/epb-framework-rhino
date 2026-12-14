using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52010;

public enum Iso52010BeamSplitMethod
{
    DefaultMethod1,
    ExternalMethod2,
}

public enum Iso52010GroundReflectivityMode
{
    Fixed,
    WeatherDataset,
    LocalCondition,
}

public enum Iso52010ShadingMethod
{
    Disabled,
    SimplifiedDirectDistantObjects,
    DetailedDirectAndDiffuseExternalIso52016,
}

public enum Iso52010IlluminanceMethod
{
    DefaultGlobalLuminousEfficacy,
    ExternalAlternative,
}

public enum Iso52010PerezConstantMode
{
    NormativeTable9,
    DemoSpreadsheetCompatibility,
}

public enum Iso52010CalculationStatus
{
    Calculated,
    CalculatedWithWarnings,
    ExternalMethodRequired,
    InvalidInput,
}

public sealed record Iso52010ChoiceSet(
    Iso52010BeamSplitMethod BeamSplitMethod,
    Iso52010GroundReflectivityMode GroundReflectivityMode,
    double FixedGroundReflectivity,
    Iso52010ShadingMethod ShadingMethod,
    int SkylineSegmentMaximum,
    bool SkylineSegmentsFixedWidth,
    Iso52010IlluminanceMethod IlluminanceMethod,
    Iso52010PerezConstantMode PerezConstantMode)
{
    public static Iso52010ChoiceSet AnnexBDefault { get; } = new(
        Iso52010BeamSplitMethod.DefaultMethod1,
        Iso52010GroundReflectivityMode.Fixed,
        0.20,
        Iso52010ShadingMethod.Disabled,
        15,
        false,
        Iso52010IlluminanceMethod.DefaultGlobalLuminousEfficacy,
        Iso52010PerezConstantMode.NormativeTable9);
}

public sealed record Iso52010Station(
    string DatasetId,
    string? StationName,
    double LatitudeDeg,
    double LongitudeDeg,
    double ElevationM,
    double TimeZoneHours,
    EpbSourceReference Provenance);

public sealed record Iso52010DistantObstacleSegment(
    string Id,
    double AzimuthMinDeg,
    double AzimuthMaxDeg,
    double ObstacleHeightM,
    double HorizontalDistanceM);

public sealed record Iso52010DistantShadingGeometry(
    double SurfaceBaseHeightM,
    double SurfaceHeightM,
    IReadOnlyList<Iso52010DistantObstacleSegment> Obstacles);

public sealed record Iso52010SolarPosition(
    int DayOfYear,
    double ClockHour,
    double EarthOrbitDeviationDeg,
    double SolarDeclinationDeg,
    double EquationOfTimeMin,
    double TimeShiftHours,
    double SolarTimeHours,
    double SolarHourAngleDeg,
    double SolarAltitudeDeg,
    double SolarZenithDeg,
    double? SolarAzimuthDeg,
    double IncidenceAngleDeg,
    double SunSurfaceAzimuthDeg,
    double SunSurfaceTiltDeg,
    double AirMass);

public sealed record Iso52010HourlyResult(
    DateTimeOffset Timestamp,
    Iso52010SolarPosition SolarPosition,
    double DiffuseHorizontalIrradianceWm2,
    double DirectNormalIrradianceWm2,
    string IrradianceComponentSource,
    double DirectIrradianceWm2,
    double DiffuseIrradianceWm2,
    double CircumsolarIrradianceWm2,
    double GroundReflectedDiffuseIrradianceWm2,
    double TotalDirectIrradianceWm2,
    double TotalDiffuseIrradianceWm2,
    double TotalHemisphericalIrradianceWm2,
    double ShadedTotalIrradianceWm2,
    double DirectShadingFactor,
    double GlobalIlluminanceLux,
    double PerezEpsilon,
    double SkyBrightnessDelta,
    int PerezBrightnessClass,
    double CircumsolarBrightnessF1,
    double HorizonBrightnessF2,
    double DryBulbTemperatureC,
    double? RelativeHumidityFraction,
    double? MoistureMixingRatioKgKg,
    double? WindSpeedMs,
    double? WindDirectionDegFromNorth,
    double? AtmosphericLongWaveIrradianceWm2,
    IReadOnlyList<string> Warnings);

public sealed record Iso52010DailyAggregate(
    int DayOfYear,
    int HourCount,
    double TotalHemisphericalIrradiationKWhM2,
    double ShadedTotalIrradiationKWhM2,
    double MeanDryBulbTemperatureC,
    double? MeanRelativeHumidityFraction);

public sealed record Iso52010MonthlyAggregate(
    int Month,
    int HourCount,
    double TotalHemisphericalIrradiationKWhM2,
    double ShadedTotalIrradiationKWhM2,
    double MeanDryBulbTemperatureC,
    double? MeanRelativeHumidityFraction);

public sealed record Iso52010ClimateResult(
    Iso52010CalculationStatus Status,
    Iso52010Station Station,
    EpbSolarSurfaceOrientation Surface,
    IReadOnlyList<Iso52010HourlyResult> Hourly,
    IReadOnlyList<Iso52010DailyAggregate> Daily,
    IReadOnlyList<Iso52010MonthlyAggregate> Monthly,
    double AnnualTotalHemisphericalIrradiationKWhM2,
    double AnnualShadedTotalIrradiationKWhM2,
    EpbSourceReference Provenance,
    IReadOnlyList<string> Diagnostics);

public sealed record Iso52010ResolvedIrradiance(
    double DiffuseHorizontalWm2,
    double DirectNormalWm2,
    string Source);

public sealed record Iso52010PerezCoefficients(
    int Index,
    double F11,
    double F12,
    double F13,
    double F21,
    double F22,
    double F23);
