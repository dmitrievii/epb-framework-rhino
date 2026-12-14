using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>EN 15316-4-2:2017 calculation route. Method A uses time steps (Clause 6);
/// Method B uses bins (Clause 7). This selector does not alter existing dispatch.</summary>
public enum EawEn15316Part42Method { MethodA, MethodB }

/// <summary>Declared source of performance values, never selected by Calculate.</summary>
public enum EawEn15316Part42PerformanceSource
{
    ManufacturerEN14511,
    ManufacturerEN14825,
    ExplicitNationalAnnex,
    MeasuredPerformance
}

/// <summary>Only Zone Manager authors this source contract. It carries no COP approximation,
/// creates no additional generator or backup device, and performs no electricity posting.</summary>
public sealed record EawEn15316Part42HeatPumpAuthoring(
    EawEn15316Part42Method Method,
    EawEn15316Part42PerformanceSource PerformanceSource,
    string HeatPumpTypeCode,
    string HeatPumpUseCode,
    string HeatPumpFuelCode,
    string SourceTemperatureContractId,
    string SinkTemperatureContractId,
    string? MonthlyBinClimateContractId,
    string PerformanceEvidenceReference,
    bool AnnexCDefaultsExplicitlySelected,
    IReadOnlyList<string> CompressorAndGeneratorAuxiliaryDeviceIds,
    IReadOnlyList<string> DistributionPumpDeviceIds,
    string Source)
{
    /// <summary>Optional source-backed full-load performance data. Numerical runtime is HOLD without it.</summary>
    public EawEn15316Part42PerformanceMap? PerformanceMap { get; init; }
}

/// <summary>One manufacturer/test or explicitly selected national full-load condition;
/// COP covers COMPRESSOR electricity only (not pump/fan electricity).</summary>
public sealed record EawEn15316Part42MapPoint(
    double SourceTemperatureCelsius,double SinkTemperatureCelsius,
    double CompressorOnlyCop,double AvailableThermalPowerKilowatts);

/// <summary>Frozen rectangular source/sink map, no implicit extrapolation, no computed
/// EN 15316-4-2 eq (19) cycling factor. A sourced continuous minimum factor is optional.
/// Independent auxiliary power is separate from the compressor COP boundary.</summary>
public sealed record EawEn15316Part42PerformanceMap(
    IReadOnlyList<EawEn15316Part42MapPoint> Points,
    double MinimumContinuousLoadFraction,
    double? MinimumContinuousNetCopFactor,
    double GeneratorAuxiliaryPowerKilowatts,
    string CompressorElectricityBoundary,
    string EvidenceReference)
{
    /// <summary>Separate product/measurement support for the factor used in Eq (21),
    /// not an unverified result of source-conflicted Eq (19).</summary>
    public string? MinimumContinuousFactorEvidenceReference { get; init; }
    /// <summary>Independent generator-only auxiliary power source; not compressor COP.</summary>
    public string? AuxiliaryPowerEvidenceReference { get; init; }
    /// <summary>Independently product/measurement-backed OFF/standby generator electricity.
    /// Absence means no annual closure; ON auxiliary power is NEVER used in OFF hours.</summary>
    public double? OffStandbyAuxiliaryPowerKilowatts { get; init; }
    public string? OffStandbyEvidenceReference { get; init; }
}

/// <summary>Snapshot on the REAL G1/G2 generator in EawUniversalGenerationPlant.
/// Backup remains with EawUniversalGenerationControl and other canonical generator nodes.</summary>
public sealed record EawEn15316Part42FrozenHeatPump(
    string GeneratorId,
    H5056GeneratorKind GeneratorKind,
    H5056EnergyCarrier Carrier,
    double RatedThermalPowerKilowatts,
    H5056HeatPumpSourceSinkFamily Family,
    string PhysicalSourceId,
    string PhysicalSinkId,
    EawEn15316Part42Method Method,
    EawEn15316Part42PerformanceSource PerformanceSource,
    string HeatPumpTypeCode,
    string HeatPumpUseCode,
    string HeatPumpFuelCode,
    string SourceTemperatureContractId,
    string SinkTemperatureContractId,
    string? MonthlyBinClimateContractId,
    string PerformanceEvidenceReference,
    bool AnnexCDefaultsExplicitlySelected,
    IReadOnlyList<string> CompressorAndGeneratorAuxiliaryDeviceIds,
    IReadOnlyList<string> DistributionPumpDeviceIds,
    string AuthoringSource)
{
    public EawEn15316Part42PerformanceMap? PerformanceMap { get; init; }
    public const string Standard = "EN 15316-4-2:2017";
    public const string Boundary = "ONE_CANONICAL_GENERATOR__HP_GENERATION_ONLY__BACKUP_IN_PLANT_CONTROLLER__DISTRIBUTION_PUMPS_EXCLUDED__NO_NEW_ENERGY_POSTING";
}
