using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>Prepared opaque envelope input. Area is the net thermally active area assigned to one use zone.</summary>
public sealed record OpaqueEnvelopeElement(
    ElementId Id,
    ZoneId ZoneId,
    string Name,
    BoundaryType BoundaryType,
    double AreaSquareMetres,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TemperatureCorrectionFactorHeating,
    double TemperatureCorrectionFactorCooling,
    double AzimuthDegrees,
    double TiltDegrees,
    ValueProvenance? Provenance = null,
    double? MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = null,
    double? MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = null)
{
    /// <summary>External solar absorptance used by H 5058-1 Annex A opaque design-load estimation.</summary>
    public double SolarAbsorptance { get; init; } = 0.60;
}

/// <summary>Fixed and movable solar-control properties for one transparent element.</summary>
public sealed record SolarShadingDefinition(
    ShadingControlMode ControlMode,
    double FixedShadingFactorHeating,
    double FixedShadingFactorCooling,
    double? TotalSolarEnergyTransmittanceActivated = null,
    MonthlyValues<DimensionlessFraction>? UserDefinedActivationFraction = null,
    string? LowTotalSolarEnergyTransmittanceJustification = null);

/// <summary>Prepared transparent envelope input. Geographic azimuth: north 0°, east 90°, south 180°, west 270°.</summary>
public sealed record TransparentEnvelopeElement(
    ElementId Id,
    ZoneId ZoneId,
    string Name,
    BoundaryType BoundaryType,
    double GrossAreaSquareMetres,
    double EffectiveGlazingFraction,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double SolarEnergyTransmittance,
    double AzimuthDegrees,
    double TiltDegrees,
    SolarShadingDefinition Shading,
    ValueProvenance? Provenance = null,
    double TemperatureCorrectionFactorHeating = 1.0,
    double TemperatureCorrectionFactorCooling = 1.0);

/// <summary>
/// Prepared linear thermal bridge. Signed psi-values are allowed because values may depend on the
/// selected geometric reference dimensions. Validation rejects only non-finite values.
/// </summary>
public sealed record LinearThermalBridge(
    ElementId Id,
    ZoneId ZoneId,
    string Name,
    double LengthMetres,
    double LinearThermalTransmittanceWattsPerMetreKelvin,
    ValueProvenance? Provenance = null);

/// <summary>Prepared point thermal bridge. Signed chi-values are preserved for the same reference-system reason as psi.</summary>
public sealed record PointThermalBridge(
    ElementId Id,
    ZoneId ZoneId,
    string Name,
    int Count,
    double PointThermalTransmittanceWattsPerKelvin,
    ValueProvenance? Provenance = null);
