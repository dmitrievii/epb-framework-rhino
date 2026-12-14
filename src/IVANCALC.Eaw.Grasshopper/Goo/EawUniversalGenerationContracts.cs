using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Generator identity and physical description; no embedded bivalence semantics.
/// Null fields are valid only when physically irrelevant or for deliberately unresolved parameters.</summary>
public sealed record EawUniversalGenerator(
    string Id,
    H5056GeneratorKind Kind,
    H5056EnergyCarrier Carrier,
    double? RatedThermalPowerKilowatts,
    double? DeclaredAvailablePowerAtDesignPointKilowatts,
    double? AbsoluteThermalPowerLimitKilowatts,
    double? MinimumModulationFraction,
    double? ThermodynamicQualityFactor,
    double? ConversionEfficiency,
    H5056HeatPumpSourceSinkFamily? HeatPumpFamily,
    string? HeatPumpYearClass,
    string? ThermalSourceId,
    string? HeatSinkId,
    bool ServesHeating,
    bool ServesDhw,
    string Provenance)
{
    public double? MinimumSourceOperatingTemperatureCelsius { get; init; }
    public double? MaximumSinkOperatingTemperatureCelsius { get; init; }
    /// <summary>Null unless Zone Manager explicitly selected EN 15316-4-1.
    /// The generator Id is shared with H5056 and the physical generator, never invented.</summary>
    public EawEn15316Part4FrozenBoiler? En15316Part4Boiler { get; init; }
    /// <summary>Frozen EN 15316-4-2 heat-pump evidence on the SAME canonical generator.</summary>
    public EawEn15316Part42FrozenHeatPump? En15316Part42HeatPump { get; init; }
}

/// <summary>Controller belongs to the plant, not to a particular generator.
/// Cut-out may be absent for Alternative/Parallel but is required for PartParallel.</summary>
public sealed record EawUniversalGenerationControl(
    string Mode,
    string PrimaryGeneratorId,
    string? SecondaryGeneratorId,
    double? BivalenceOutdoorTemperatureCelsius,
    double? HeatPumpCutoutOutdoorTemperatureCelsius,
    double TemperatureHysteresisKelvin = 0.0,
    double MinimumOnTimeHours = 0.0,
    double MinimumOffTimeHours = 0.0,
    string DispatchPriority = "PrimaryFirst");

/// <summary>One immutable, method-independent source of truth for Monthly and Hourly.
/// Algorithms and validation status differ by time resolution.</summary>
public sealed record EawUniversalGenerationPlant(
    IReadOnlyList<EawUniversalGenerator> Generators,
    EawUniversalGenerationControl Control,
    string Provenance);
