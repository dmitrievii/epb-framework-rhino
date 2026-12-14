using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>
/// Production-side authoring state for one Zone Manager service after the authoring selection has been
/// projected onto the canonical technical-system graph.  This state is deliberately independent of
/// numerical-provider readiness: Phase 7.23.3 keeps H505x as the authoritative numerical provider.
/// </summary>
public enum EawTechnicalSystemAuthoringState
{
    NotInstalled,
    CanonicalResolved,
    CanonicalIncomplete,
    ProviderOnly,
    Unresolved,
}

public enum EawTechnicalSystemAuthoringFindingSeverity
{
    Information,
    Warning,
    Error,
}

public sealed record EawTechnicalSystemAuthoringFinding(
    string Code,
    EawTechnicalSystemAuthoringFindingSeverity Severity,
    string Message,
    string SourceId,
    string? ZoneId = null,
    string? AuthoringService = null);

/// <summary>
/// Stable per-zone ownership projection from a normal authoring service (Heating/Cooling/Ventilation)
/// onto provider-neutral Emission/Circuit/Plant/Generator identifiers.  Empty node collections are
/// meaningful for explicit NOT_INSTALLED and provider-only routes and are never auto-filled by similarity.
/// </summary>
public sealed record EawZoneTechnicalServiceOwnership(
    ZoneId ZoneId,
    string AuthoringService,
    EawTechnicalService CanonicalServices,
    EawTechnicalSystemAuthoringState State,
    string SelectionIdentity,
    string AuthoringSource,
    IReadOnlyList<string> EmissionIds,
    IReadOnlyList<string> CircuitIds,
    IReadOnlyList<string> StorageUnitIds,
    IReadOnlyList<string> GeneratorUnitIds,
    IReadOnlyList<string> PlantIds,
    IReadOnlyList<string> ConnectionIds,
    string NumericalProviderId,
    string SourceId)
{
    public bool IsExplicitNotInstalled => State == EawTechnicalSystemAuthoringState.NotInstalled;
    public bool HasCanonicalEmissionOwnership => EmissionIds.Count > 0;
    public bool HasCanonicalPlantOwnership => PlantIds.Count > 0;
    public bool IsCanonicalResolved => State == EawTechnicalSystemAuthoringState.CanonicalResolved;
}

/// <summary>
/// Phase 7.23.3 production seam.  The canonical graph is an authoring/ownership description attached to
/// Assignment Plan, while the legacy/national numerical provider remains authoritative until a later
/// adapter migration phase explicitly changes that boundary.
/// </summary>
public sealed record EawTechnicalSystemProductionResolution(
    string SchemaVersion,
    string BuildingModelId,
    EawTechnicalSystemModel CanonicalModel,
    EawTechnicalSystemTopologyResolution Topology,
    IReadOnlyList<EawZoneTechnicalServiceOwnership> ZoneServices,
    IReadOnlyList<EawTechnicalSystemAuthoringFinding> Findings,
    string NumericalProviderId,
    bool NumericalProviderAuthoritative,
    string SourceId)
{
    public bool HasCanonicalErrors => Findings.Any(x => x.Severity == EawTechnicalSystemAuthoringFindingSeverity.Error);
    public bool IsCanonicalTopologyResolved => Topology.IsTopologicallyResolved && !HasCanonicalErrors;

    /// <summary>
    /// This is intentionally not a production-calculation readiness flag.  It states only whether every
    /// installed Heating/Cooling branch authored in Zone Manager has a complete canonical physical path.
    /// Ventilation may remain ProviderOnly until the air-side emission/AHU transfer topology is authored.
    /// </summary>
    public bool AreConditioningBranchesResolved => ZoneServices
        .Where(x => x.AuthoringService is "Heating" or "Cooling")
        .All(x => x.State is EawTechnicalSystemAuthoringState.NotInstalled or EawTechnicalSystemAuthoringState.CanonicalResolved);

    public EawZoneTechnicalServiceOwnership? Find(ZoneId zoneId, string authoringService) =>
        ZoneServices.FirstOrDefault(x => x.ZoneId == zoneId && string.Equals(x.AuthoringService, authoringService, StringComparison.OrdinalIgnoreCase));
}
