using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

public sealed record LocationClimateDataset(string SchemaVersion, string DatasetId, int RecordCount, IReadOnlyList<LocationClimateRecord> Records);
public sealed record LocationClimateRecord(
    int Sequence,
    int CadastralCommunityNumber,
    string Name,
    string FederalStateCode,
    int ElevationMinimumMetres,
    int ElevationMaximumMetres,
    string ClimateRegionCode,
    double NormalOutdoorTemperatureAtMinimumElevationCelsius,
    double SummerOutdoorTemperatureAtMinimumElevationCelsius);

public sealed record TemperatureRegressionDataset(string SchemaVersion, string DatasetId, string Source, string Equation, IReadOnlyList<TemperatureRegionCoefficients> Regions);
public sealed record TemperatureRegionCoefficients(string Code, string Name, IReadOnlyList<TemperatureElevationBand> ElevationBands);
public sealed record TemperatureElevationBand(double? MinimumExclusiveMetres, double? MaximumInclusiveMetres, IReadOnlyList<double> A, IReadOnlyList<double> B);

public sealed record IrradiationRegressionDataset(string SchemaVersion, string DatasetId, string Source, string Equation, IReadOnlyList<IrradiationRegionCoefficients> Regions);
public sealed record IrradiationRegionCoefficients(string Code, IReadOnlyList<double> A2, IReadOnlyList<double> A1, IReadOnlyList<double> A0);

public sealed record ClimateAmplitudeDataset(string SchemaVersion, string DatasetId, string Source, IReadOnlyList<ClimateAmplitudeRegion> Regions);
public sealed record ClimateAmplitudeRegion(string Code, IReadOnlyList<double> DailyAmplitudeKelvin, IReadOnlyList<double> MonthlyAmplitudeKelvin);

public sealed record TranspositionFactorDataset(string SchemaVersion, string DatasetId, string Source, IReadOnlyList<double> AbsoluteAzimuthDegrees, IReadOnlyList<TranspositionAltitudeBand> Bands);
public sealed record TranspositionAltitudeBand(int NominalElevationMetres, double? MinimumExclusiveMetres, double? MaximumInclusiveMetres, IReadOnlyList<TranspositionMonth> Months);
public sealed record TranspositionMonth(int Month, IReadOnlyList<TranspositionTilt> Tilts);
public sealed record TranspositionTilt(double TiltDegrees, IReadOnlyList<double> FactorsByAbsoluteAzimuth);

public sealed record ReferenceClimateDataset(
    string SchemaVersion,
    string DatasetId,
    string Source,
    IReadOnlyList<double> MonthlyTemperatureCelsius,
    IReadOnlyList<double> MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,
    double NormalOutdoorTemperatureCelsius,
    IReadOnlyList<ReferenceSurfaceIrradiation> SurfaceIrradiation);
public sealed record ReferenceSurfaceIrradiation(double TiltDegrees, IReadOnlyList<ReferenceOrientationIrradiation> Orientations);
public sealed record ReferenceOrientationIrradiation(string OrientationGroup, IReadOnlyList<double> MonthlyIrradiationKWhPerSquareMetre);

public sealed record UsageProfileDataset(string SchemaVersion, string DatasetId, string Source, IReadOnlyList<UsageProfileRecord> Profiles);
public sealed record UsageProfileRecord(
    string Id,
    string Name,
    string BuildingUseGroup,
    IReadOnlyList<int> MonthlyUsageDays,
    double DailyUsageHours,
    int? HumidityClass,
    double? MoistureExcessGramsPerCubicMetre,
    double? DailyRltHours,
    double? AnnualLightingHoursDay,
    double? AnnualLightingHoursNight,
    double HeatingSetpointCelsius,
    double? CoolingSetpointCelsius,
    string? HumidityRequirement,
    double? RltAirChangePerHour,
    double HygienicAirChangePerHour,
    double? NightAirChangePerHour,
    double? AnnualRltDays,
    double DailyHeatingHours,
    double AnnualHeatingDays,
    double? DailyCoolingHours,
    double? DailyNightVentilationHours,
    double? AnnualCoolingDays,
    double? MaintainedIlluminanceLux,
    double InternalGainsHeatingWattsPerSquareMetre,
    double? InternalGainsCoolingWattsPerSquareMetre,
    double PersonGainFraction,
    double EquipmentGainFraction,
    double DailyDhwHeatDemandWhPerSquareMetre);
