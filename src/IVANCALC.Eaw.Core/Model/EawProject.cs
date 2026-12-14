using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>
/// Immutable, Rhino-independent prepared input boundary for the B 8110 demand calculation.
/// Collection arguments are defensively copied. Missing JSON collections become empty and are then
/// reported through structured validation rather than causing null-reference failures.
/// </summary>
public sealed record EawProject
{
    public SchemaVersion SchemaVersion { get; init; }
    public ProjectId ProjectId { get; init; }
    public ProjectMetadata Metadata { get; init; }
    public RegulatoryContext RegulatoryContext { get; init; }
    public ClimateLocation Location { get; init; }
    public BuildingDefinition Building { get; init; }
    public IReadOnlyList<EawUseZone> UseZones { get; init; }
    public IReadOnlyList<OpaqueEnvelopeElement> OpaqueElements { get; init; }
    public IReadOnlyList<TransparentEnvelopeElement> TransparentElements { get; init; }
    public IReadOnlyList<LinearThermalBridge> LinearThermalBridges { get; init; }
    public IReadOnlyList<PointThermalBridge> PointThermalBridges { get; init; }
    public IReadOnlyList<AirTightnessDefinition> AirTightnessDefinitions { get; init; }
    public IReadOnlyList<VentilationDefinition> VentilationDefinitions { get; init; }
    public ExternalBalanceTransfers ExternalBalanceTransfers { get; init; }

    [JsonConstructor]
    public EawProject(
        SchemaVersion schemaVersion,
        ProjectId projectId,
        ProjectMetadata metadata,
        RegulatoryContext regulatoryContext,
        ClimateLocation location,
        BuildingDefinition building,
        IReadOnlyList<EawUseZone>? useZones,
        IReadOnlyList<OpaqueEnvelopeElement>? opaqueElements,
        IReadOnlyList<TransparentEnvelopeElement>? transparentElements,
        IReadOnlyList<LinearThermalBridge>? linearThermalBridges,
        IReadOnlyList<PointThermalBridge>? pointThermalBridges,
        IReadOnlyList<AirTightnessDefinition>? airTightnessDefinitions,
        IReadOnlyList<VentilationDefinition>? ventilationDefinitions,
        ExternalBalanceTransfers? externalBalanceTransfers)
    {
        SchemaVersion = schemaVersion;
        ProjectId = projectId;
        Metadata = metadata;
        RegulatoryContext = regulatoryContext;
        Location = location;
        Building = building;
        UseZones = (useZones ?? Array.Empty<EawUseZone>()).ToArray();
        OpaqueElements = (opaqueElements ?? Array.Empty<OpaqueEnvelopeElement>()).ToArray();
        TransparentElements = (transparentElements ?? Array.Empty<TransparentEnvelopeElement>()).ToArray();
        LinearThermalBridges = (linearThermalBridges ?? Array.Empty<LinearThermalBridge>()).ToArray();
        PointThermalBridges = (pointThermalBridges ?? Array.Empty<PointThermalBridge>()).ToArray();
        AirTightnessDefinitions = (airTightnessDefinitions ?? Array.Empty<AirTightnessDefinition>()).ToArray();
        VentilationDefinitions = (ventilationDefinitions ?? Array.Empty<VentilationDefinition>()).ToArray();
        ExternalBalanceTransfers = externalBalanceTransfers ?? ExternalBalanceTransfers.Empty;
    }
}
