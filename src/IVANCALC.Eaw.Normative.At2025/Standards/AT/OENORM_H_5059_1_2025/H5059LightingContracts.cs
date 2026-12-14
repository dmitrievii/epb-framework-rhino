using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5059_1;

/// <summary>Public calculation routes permitted by ÖNORM H 5059-1:2025-10.</summary>
public enum H5059LightingMethod
{
    FastTrack,
    Benchmark,
    Declared, // LEGACY: no independent normative admission; rejected by calculator.
    DetailedEn15193Method1, // H 5059-1:2025 §5.1, §5.3.3 permits a complete EN 15193-1 method.
}

/// <summary>ÖNORM H 5059-1:2025-10, Table 2 luminaire categories.</summary>
public enum H5059LuminaireType
{
    ClosedOpalBatten,
    Indirect,
    RasterPrismatic,
    MirrorLouvreOrDirectFloor,
    DirectIndirectPendant,
}

/// <summary>ÖNORM H 5059-1:2025-10, Table 3 lamp categories.</summary>
public enum H5059LampType
{
    StandardIncandescent,
    HalogenIncandescent,
    LowVoltageHalogen,
    CompactFluorescentEvg,
    FluorescentT26Kvg,
    FluorescentT26Vvg,
    FluorescentT26Evg,
    FluorescentT16Evg,
    MetalHalideHighPressureKvg,
    SodiumHighPressureKvg,
    MercuryHighPressureKvg,
    EnergySavingUnspecified,
    LedUnspecified,
}

/// <summary>ÖNORM H 5059-1:2025-10, Table 4 occupancy-control rows.</summary>
public enum H5059OccupancyControl
{
    ManualOnOff,
    ManualOnOffMotionAutoOff,
    AutoOnDimmed,
    AutoOnAutoOff,
    ManualOnDimmed,
    ManualOnAutoOff,
}

/// <summary>ÖNORM H 5059-1:2025-10, Table 5 constant-light/system-maintenance rows.</summary>
public enum H5059ConstantLightSystem
{
    NonDimmable,
    TungstenHalogenDimmableRecessedClean,
    FluorescentOpenSuspendedHfDimmableVeryClean,
    LedL80DimmableEnclosedSurfaceClean,
    FluorescentCableDuctOpenHfDimmableDirty,
}

/// <summary>
/// One lighting-equipment share within one EAW use zone. Several definitions may reference the same
/// zone; their AreaFraction values are then combined according to H 5059-1 section 5.3.3.
/// </summary>
public sealed record H5059LightingDefinition(
    ZoneId ZoneId,
    H5059LightingMethod Method,
    double AreaFraction,
    H5059LuminaireType LuminaireType,
    H5059LampType LampType,
    H5059OccupancyControl OccupancyControl,
    H5059ConstantLightSystem ConstantLightSystem,
    bool EmergencyLighting,
    double? SpecificConnectedLightingPowerWattsPerSquareMetre,
    double? DeclaredBelEbKilowattHoursPerSquareMetreYear,
    string SourceId,
    H5059DetailedEn15193Evidence? DetailedEvidence = null);

/// <summary>
/// Immutable, fully-sourced method-1 EN 15193-1 result for one Austrian use-zone. This is
/// NOT an arbitrary user-entered BelEB or the EN LENI copied into a BGF-based H 5059 field.
/// National/daylight/standby/control provenance is required. Annual kWh is the canonical transfer.
/// </summary>
public sealed record H5059DetailedEn15193Evidence(
    double AnnualLightingEnergyKilowattHours,
    double EnUsefulFloorAreaSquareMetres,
    double EnLeniKilowattHoursPerSquareMetreYear,
    double AustrianGrossFloorAreaSquareMetres,
    int CompleteCalendarHours,
    string MethodId,
    string SourceId,
    string NationalChoiceSourceId,
    string DaylightSourceId,
    string OccupancyControlSourceId,
    string StandbySourceId,
    string CalendarSourceId,
    MonthlyValues<EnergyKWh> MonthlyEnergyKilowattHours,
    bool Method1EligibilityConfirmed,
    bool SoftwareQualityEvidencePass);

/// <summary>Unrounded result of one area-share calculation.</summary>
public sealed record H5059LightingSegmentResult(
    ZoneId ZoneId,
    H5059LightingMethod Method,
    double AreaFraction,
    double? MaintainedIlluminanceLux,
    double? LuminaireEfficiency,
    double? LampLuminousEfficacyLumensPerWatt,
    double? SpecificConnectedLightingPowerWattsPerSquareMetre,
    double? OccupancyPartialUseFactor,
    double? DaylightPartialUseFactor,
    double? ConstantLightPartialUseFactor,
    double? EmergencyStandbyEnergyDensityKilowattHoursPerSquareMetreYear,
    double? ControlStandbyEnergyDensityKilowattHoursPerSquareMetreYear,
    double SegmentBelEbKilowattHoursPerSquareMetreYear,
    double WeightedBelEbContributionKilowattHoursPerSquareMetreYear,
    string SourceId);

/// <summary>ÖNORM H 5059-1 result for one use zone.</summary>
public sealed record H5059ZoneLightingResult(
    ZoneId ZoneId,
    UsageProfileId UsageProfileId,
    double GrossFloorAreaSquareMetres,
    double BelEbKilowattHoursPerSquareMetreYear,
    double AnnualLightingEnergyKilowattHours,
    MonthlyValues<EnergyKWh> MonthlyLightingEnergyKilowattHours,
    IReadOnlyList<H5059LightingSegmentResult> Segments);

/// <summary>Complete H 5059-1 lighting result. Downstream B 8110 hand-off is built by the orchestration layer.</summary>
public sealed record H5059LightingResult(
    IReadOnlyList<H5059ZoneLightingResult> Zones,
    double AnnualLightingEnergyKilowattHours,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}
