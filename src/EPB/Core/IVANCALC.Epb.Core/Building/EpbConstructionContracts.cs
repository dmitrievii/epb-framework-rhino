using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

/// <summary>Direction of heat flow used by steady-state component-property standards.</summary>
public enum EpbHeatFlowDirection
{
    Upward,
    Horizontal,
    Downward,
}

public enum EpbConstructionScopeKind
{
    OpaqueBuildingComponent,
    Door,
    WindowOrOtherGlazedUnit,
    CurtainWall,
    GroundContact,
    IntentionallyAirPermeable,
}

public enum EpbConstructionLayerKind
{
    Material,
    AirLayer,
}

public enum EpbAirLayerVentilationKind
{
    Unventilated,
    SlightlyVentilated,
    WellVentilated,
}

/// <summary>How the physical U-value supplied to a building surface was established.</summary>
public enum EpbThermalTransmittanceSourceKind
{
    CalculatedByStandard,
    DeclaredProductValue,
    ExternalDetailedCalculation,
    NationalRegulatoryFallback,
    ProjectOverride,
}

/// <summary>
/// Design thermal property of a material/product. ISO 6946 consumes this contract; a later ISO 10456
/// provider may produce it. Exactly one of design conductivity and design resistance is normally supplied.
/// </summary>
public sealed record EpbMaterialDynamicProperty(
    double DensityKilogramsPerCubicMetre,
    double SpecificHeatCapacityJoulesPerKilogramKelvin,
    EpbSourceReference Source)
{
    public void Validate()
    {
        if (!(DensityKilogramsPerCubicMetre > 0.0) || !double.IsFinite(DensityKilogramsPerCubicMetre))
            throw new ArgumentOutOfRangeException(nameof(DensityKilogramsPerCubicMetre), DensityKilogramsPerCubicMetre, "Density must be finite and > 0 kg/m³.");
        if (!(SpecificHeatCapacityJoulesPerKilogramKelvin > 0.0) || !double.IsFinite(SpecificHeatCapacityJoulesPerKilogramKelvin))
            throw new ArgumentOutOfRangeException(nameof(SpecificHeatCapacityJoulesPerKilogramKelvin), SpecificHeatCapacityJoulesPerKilogramKelvin, "Specific heat capacity must be finite and > 0 J/(kg·K).");
    }
}

public sealed record EpbMaterialThermalProperty(
    double? DesignThermalConductivityWattsPerMetreKelvin,
    double? DesignThermalResistanceSquareMetreKelvinPerWatt,
    EpbSourceReference Source)
{
    public void Validate()
    {
        var lambda = DesignThermalConductivityWattsPerMetreKelvin;
        var resistance = DesignThermalResistanceSquareMetreKelvinPerWatt;
        var hasLambda = lambda.HasValue;
        var hasResistance = resistance.HasValue;
        if (hasLambda == hasResistance)
            throw new InvalidOperationException("Exactly one of design thermal conductivity or design thermal resistance must be supplied.");
        if (lambda is { } lambdaValue && (!(lambdaValue > 0.0) || !double.IsFinite(lambdaValue)))
            throw new ArgumentOutOfRangeException(nameof(DesignThermalConductivityWattsPerMetreKelvin), lambdaValue, "Design thermal conductivity must be finite and > 0 W/(m·K).");
        if (resistance is { } resistanceValue && (!(resistanceValue > 0.0) || !double.IsFinite(resistanceValue)))
            throw new ArgumentOutOfRangeException(nameof(DesignThermalResistanceSquareMetreKelvinPerWatt), resistanceValue, "Design thermal resistance must be finite and > 0 m²·K/W.");
    }
}

public interface IEpbConstructionLayer
{
    string Id { get; }
    string Name { get; }
    EpbConstructionLayerKind Kind { get; }
    double ThicknessMetres { get; }
    EpbSourceReference Source { get; }
}

public sealed record EpbMaterialLayer(
    string Id,
    string Name,
    double ThicknessMetres,
    EpbMaterialThermalProperty ThermalProperty,
    EpbSourceReference Source) : IEpbConstructionLayer
{
    public EpbConstructionLayerKind Kind => EpbConstructionLayerKind.Material;

    /// <summary>Optional dynamic material data consumed by EN ISO 13786. Kept separate from steady-state λ/R ownership.</summary>
    public EpbMaterialDynamicProperty? DynamicProperty { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Material layer id is required.", nameof(Id));
        if (string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("Material layer name is required.", nameof(Name));
        if (!(ThicknessMetres > 0.0) || !double.IsFinite(ThicknessMetres))
            throw new ArgumentOutOfRangeException(nameof(ThicknessMetres), ThicknessMetres, "Layer thickness must be finite and > 0 m.");
        ThermalProperty.Validate();
        DynamicProperty?.Validate();
    }
}

/// <summary>
/// Physical air-layer input. Air is deliberately not represented by an invented material conductivity.
/// ISO 6946 resolves its resistance from thickness, heat-flow direction and, where applicable, ventilation
/// and radiative boundary data.
/// </summary>
public sealed record EpbAirLayer(
    string Id,
    string Name,
    double ThicknessMetres,
    EpbAirLayerVentilationKind VentilationKind,
    double? OpeningAreaSquareMillimetres,
    double SurfaceEmissivity1,
    double SurfaceEmissivity2,
    double? WidthMetres,
    EpbSourceReference Source) : IEpbConstructionLayer
{
    public EpbConstructionLayerKind Kind => EpbConstructionLayerKind.AirLayer;

    /// <summary>
    /// Explicit confirmation that the simplified Clause 6.9/Table-8 geometric applicability conditions
    /// (effectively parallel bounding surfaces, lateral dimensions each > 10× thickness, no indoor-air exchange)
    /// have been checked upstream. This avoids silently treating arbitrary cavities as a tabulated air layer.
    /// </summary>
    public bool SimplifiedTableApplicabilityConfirmed { get; init; }

    public string? SimplifiedTableApplicabilityBasis { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Air-layer id is required.", nameof(Id));
        if (!(ThicknessMetres > 0.0) || !double.IsFinite(ThicknessMetres))
            throw new ArgumentOutOfRangeException(nameof(ThicknessMetres), ThicknessMetres, "Air-layer thickness must be finite and > 0 m.");
        if (ThicknessMetres > 0.3 + 1e-12)
            throw new InvalidOperationException("Air layers thicker than 0.3 m are outside the ISO 6946 layer model and require an explicit heat-balance route (ISO 13789 dependency).");
        if (OpeningAreaSquareMillimetres is { } opening && (opening < 0.0 || !double.IsFinite(opening)))
            throw new ArgumentOutOfRangeException(nameof(OpeningAreaSquareMillimetres), opening, "Opening area must be finite and >= 0 mm².");
        if (!(SurfaceEmissivity1 > 0.0 && SurfaceEmissivity1 <= 1.0) || !double.IsFinite(SurfaceEmissivity1))
            throw new ArgumentOutOfRangeException(nameof(SurfaceEmissivity1));
        if (!(SurfaceEmissivity2 > 0.0 && SurfaceEmissivity2 <= 1.0) || !double.IsFinite(SurfaceEmissivity2))
            throw new ArgumentOutOfRangeException(nameof(SurfaceEmissivity2));
        if (WidthMetres is { } width && (!(width > 0.0) || !double.IsFinite(width)))
            throw new ArgumentOutOfRangeException(nameof(WidthMetres));
    }
}

public sealed record EpbOpaqueConstruction(
    string Id,
    string Name,
    IReadOnlyList<IEpbConstructionLayer> Layers,
    EpbSourceReference Source)
{
    /// <summary>Scope classification used by standard routers. ISO 6946 only accepts OpaqueBuildingComponent.</summary>
    public EpbConstructionScopeKind ScopeKind { get; init; } = EpbConstructionScopeKind.OpaqueBuildingComponent;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Construction id is required.", nameof(Id));
        if (string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("Construction name is required.", nameof(Name));
        if (Layers is null || Layers.Count == 0) throw new ArgumentException("At least one construction layer is required.", nameof(Layers));
        foreach (var layer in Layers)
        {
            switch (layer)
            {
                case EpbMaterialLayer material: material.Validate(); break;
                case EpbAirLayer air: air.Validate(); break;
                default: throw new NotSupportedException($"Unsupported EPB construction layer type '{layer.GetType().FullName}'.");
            }
        }
    }
}

public sealed record EpbDirectionalThermalPerformance(
    EpbHeatFlowDirection HeatFlowDirection,
    double InternalSurfaceResistanceSquareMetreKelvinPerWatt,
    double ExternalSurfaceResistanceSquareMetreKelvinPerWatt,
    double ComponentResistanceSquareMetreKelvinPerWatt,
    double TotalResistanceSquareMetreKelvinPerWatt,
    double UncorrectedThermalTransmittanceWattsPerSquareMetreKelvin,
    double AppliedCorrectionWattsPerSquareMetreKelvin,
    double ThermalTransmittanceWattsPerSquareMetreKelvin);

/// <summary>Country-neutral steady-state construction performance with all three ISO 6946 heat-flow directions.</summary>
public sealed record EpbConstructionThermalPerformance(
    string StandardId,
    EpbDirectionalThermalPerformance Upward,
    EpbDirectionalThermalPerformance Horizontal,
    EpbDirectionalThermalPerformance Downward,
    EpbThermalTransmittanceSourceKind SourceKind,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics)
{
    public EpbDirectionalThermalPerformance For(EpbHeatFlowDirection direction) => direction switch
    {
        EpbHeatFlowDirection.Upward => Upward,
        EpbHeatFlowDirection.Horizontal => Horizontal,
        EpbHeatFlowDirection.Downward => Downward,
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null),
    };
}
