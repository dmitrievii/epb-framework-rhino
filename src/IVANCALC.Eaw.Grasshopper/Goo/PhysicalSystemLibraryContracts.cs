namespace IVANCALC.Eaw.Grasshopper.Goo;

public enum EawPhysicalSystemTemplateScope { BuiltIn, Project, UserLibrary }
public enum EawPhysicalSystemInstanceState { Template, Modified, Custom, Incomplete }

/// <summary>7.23.10 immutable template descriptor. A template is an authoring starting point, never the calculation result itself.</summary>
public sealed record EawPhysicalSystemTemplate(
    string Id,
    string Service,
    string DisplayName,
    string ProviderId,
    string PresetId,
    EawPhysicalSystemTemplateScope Scope,
    bool ReadOnly,
    string Provenance);

/// <summary>One service of an instantiated project physical system. PresetId is retained as provenance/capability identity.</summary>
public sealed record EawPhysicalSystemServiceInstance(
    string Service,
    string TemplateId,
    string PresetId,
    EawPhysicalSystemInstanceState State,
    IReadOnlyList<string> CanonicalNodeIds,
    string Provenance)
{
    /// <summary>Stable project-service identity. Not a replacement for the numerical preset.</summary>
    public string InstanceId { get; init; } = string.Empty;
    public IReadOnlyList<string> EquipmentIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ZoneIds { get; init; } = Array.Empty<string>();
    /// <summary>Provider-only and catalog-only services must not advertise an H505x numerical closure.</summary>
    public bool IsCanonicalResolved { get; init; }
}

/// <summary>Project-owned physical system instance referenced by a Zone Manager System Set.</summary>
public sealed record EawPhysicalSystemInstance(
    string Id,
    string Name,
    string SystemSetName,
    IReadOnlyList<EawPhysicalSystemServiceInstance> Services,
    EawPhysicalSystemInstanceState State,
    string Provenance)
{
    public string SystemSetId { get; init; } = string.Empty;
}

/// <summary>One physical object with one ID across all referencing sets and services. Never a duplicated generator.</summary>
public sealed record EawPhysicalEquipmentEntry(
    string Id,
    string Role,
    string TechnologyId,
    IReadOnlyList<string> ServiceInstanceIds,
    string SourceId,
    string Provenance);

/// <summary>Effective zone-to-service-to-system link; links never imply an unspecified load fraction.</summary>
public sealed record EawPhysicalZoneServiceLink(
    string ZoneId,
    string Service,
    string SystemSetId,
    string ServiceInstanceId,
    IReadOnlyList<string> EquipmentIds,
    string Source);

/// <summary>7.23.10 library seam: immutable built-ins plus editable project instances. User-library persistence is intentionally a later storage concern.</summary>
public sealed record EawPhysicalSystemLibrary(
    string SchemaVersion,
    IReadOnlyList<EawPhysicalSystemTemplate> BuiltInTemplates,
    IReadOnlyList<EawPhysicalSystemInstance> ProjectSystems,
    string SourceId)
{
    public const string CurrentSchemaVersion = "7.23.12-stage-a-physical-system-library-3";
    public IReadOnlyList<EawPhysicalEquipmentEntry> Equipment { get; init; } = Array.Empty<EawPhysicalEquipmentEntry>();
    public IReadOnlyList<EawPhysicalZoneServiceLink> ZoneServiceLinks { get; init; } = Array.Empty<EawPhysicalZoneServiceLink>();
    public IReadOnlyList<string> Findings { get; init; } = Array.Empty<string>();
}
