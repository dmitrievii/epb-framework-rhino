using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public enum EawPhysicalSystemEditorLayer { Emissions, Circuits, Plants, Generators }

public sealed record EawPhysicalSystemEditorNode(
    string Id,
    EawPhysicalSystemEditorLayer Layer,
    string TechnologyId,
    EawTechnicalService Services,
    string Medium,
    string ThermalQuality,
    string SourceId,
    IReadOnlyList<string> ZoneIds,
    IReadOnlyList<string> UpstreamIds,
    IReadOnlyList<string> DownstreamIds,
    IReadOnlyList<string> H505xPayloadFingerprints);

public sealed record EawPhysicalSystemEditorConnection(
    string Id,
    string FromNodeId,
    string ToNodeId,
    EawTechnicalService Services,
    string CanonicalConnectionId,
    string SourceId);

/// <summary>
/// Phase 7.23.5 editor-facing projection. Canonical node IDs remain authoritative; the editor never
/// invents topology from labels. H505x payload fingerprints keep every displayed physical node traceable
/// to the lossless 7.23.4 authoring snapshot while numerical ownership remains unchanged until 7.23.6.
/// </summary>
public sealed record EawPhysicalSystemEditorModel(
    string SchemaVersion,
    IReadOnlyList<EawPhysicalSystemEditorNode> Emissions,
    IReadOnlyList<EawPhysicalSystemEditorNode> Circuits,
    IReadOnlyList<EawPhysicalSystemEditorNode> Plants,
    IReadOnlyList<EawPhysicalSystemEditorNode> Generators,
    IReadOnlyList<EawPhysicalSystemEditorConnection> Connections,
    string SourceId)
{
    public const string CurrentSchemaVersion = "7.23.5-zone-manager-physical-editor-1";
    public IReadOnlyList<EawPhysicalSystemEditorNode> Nodes(EawPhysicalSystemEditorLayer layer) => layer switch
    {
        EawPhysicalSystemEditorLayer.Emissions => Emissions,
        EawPhysicalSystemEditorLayer.Circuits => Circuits,
        EawPhysicalSystemEditorLayer.Plants => Plants,
        EawPhysicalSystemEditorLayer.Generators => Generators,
        _ => Array.Empty<EawPhysicalSystemEditorNode>()
    };
}
