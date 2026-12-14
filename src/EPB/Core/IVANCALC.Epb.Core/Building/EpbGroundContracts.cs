using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

public enum EpbGroundContactType
{
    SlabOnGround,
    SuspendedFloor,
    HeatedBasement,
    UnheatedBasement,
    PartlyHeatedBasement,
}

public enum EpbGroundSoilCategory
{
    ClayOrSilt = 1,
    SandOrGravel = 2,
    HomogeneousRock = 3,
    Custom = 100,
}

public enum EpbGroundEdgeInsulationKind
{
    None,
    Horizontal,
    Vertical,
}

public enum EpbGroundThermalBridgeSourceKind
{
    Explicit,
    Iso14683,
    Iso10211,
    Catalogue,
    Manual,
    PendingIso14683,
}

public sealed record EpbGroundProperties(
    double ThermalConductivityWattsPerMetreKelvin,
    double VolumetricHeatCapacityJoulesPerCubicMetreKelvin,
    EpbSourceReference Source,
    EpbGroundSoilCategory SoilCategory = EpbGroundSoilCategory.Custom);

public sealed record EpbGroundContactGeometry(
    double AreaSquareMetres,
    double ExposedPerimeterMetres,
    double FloorElevationMetres = 0.0,
    double ExternalGroundElevationMetres = 0.0,
    double BasementDepthMetres = 0.0,
    double FloorHeightAboveGroundMetres = 0.0)
{
    public double CharacteristicDimensionMetres => AreaSquareMetres / (0.5 * ExposedPerimeterMetres);
}

public sealed record EpbGroundThermalBridge(
    double? LinearThermalTransmittanceWattsPerMetreKelvin,
    EpbGroundThermalBridgeSourceKind SourceKind,
    EpbSourceReference? Source = null);

public sealed record EpbGroundEdgeInsulation(
    EpbGroundEdgeInsulationKind Kind,
    double WidthOrDepthMetres,
    double InsulationThicknessMetres,
    double ThermalResistanceSquareMetreKelvinPerWatt,
    EpbSourceReference Source);

public sealed record EpbGroundThermalPerformance(
    EpbGroundContactType ContactType,
    double AreaSquareMetres,
    double ExposedPerimeterMetres,
    double CharacteristicDimensionMetres,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double? SteadyStateGroundHeatTransferCoefficientWattsPerKelvin,
    double? FloorResistanceSquareMetreKelvinPerWatt,
    double? EffectiveFloorResistanceSquareMetreKelvinPerWatt,
    IReadOnlyList<double>? MonthlyGroundHeatTransferCoefficientsWattsPerKelvin,
    double? HeatingSeasonAdjustedGroundCoefficientWattsPerKelvin,
    double? CoolingSeasonAdjustedGroundCoefficientWattsPerKelvin,
    double? InternalPeriodicHeatTransferCoefficientWattsPerKelvin,
    double? ExternalPeriodicHeatTransferCoefficientWattsPerKelvin,
    double? VirtualLayerResistanceSquareMetreKelvinPerWatt,
    IReadOnlyList<double>? VirtualGroundTemperaturesCelsius,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics)
{
    public bool IncludesWallFloorThermalBridge => SteadyStateGroundHeatTransferCoefficientWattsPerKelvin.HasValue;
}

/// <summary>
/// Country-neutral authoring payload for a ground-contact calculation. It deliberately contains no
/// building footprint area/perimeter: those are analytical geometry outputs resolved by BuildingCreator.
/// </summary>
public sealed record EpbGroundModelDefinition(
    EpbGroundContactType ContactType,
    EpbGroundProperties GroundProperties,
    double WallThicknessMetres,
    EpbConstructionThermalPerformance? FloorConstruction,
    EpbConstructionThermalPerformance? BasementWallConstruction,
    EpbGroundThermalBridge WallFloorThermalBridge,
    EpbGroundEdgeInsulation? EdgeInsulation,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics);
