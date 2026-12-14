using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>
/// Phase 7.23.4 lossless bridge between the provider-neutral canonical graph and the complete
/// H5056/H5057/H5058 authoring contracts that already exist in Grasshopper.  The typed payloads are
/// retained verbatim; canonical node identity is carried separately so no H505x field has to be
/// flattened into a generic dictionary or re-inferred from a preset name.
/// </summary>
public sealed record EawH505xCanonicalAuthoringBinding(
    string CanonicalNodeId,
    string CanonicalRole,
    string ProviderFamily,
    string PayloadFingerprint,
    IReadOnlyList<string> ZoneIds,
    string SourceId);

public sealed record EawH505xCompleteSystemAuthoringModel(
    string SchemaVersion,
    IReadOnlyList<EawHeatingSystemData> HeatingSystems,
    IReadOnlyList<EawRltSystemData> RltSystems,
    IReadOnlyList<H5057RltDefinition> RltCoreDefinitions,
    IReadOnlyList<EawCoolingSystemData> CoolingSystems,
    IReadOnlyList<EawH505xCanonicalAuthoringBinding> CanonicalBindings,
    string SourceId)
{
    public const string CurrentSchemaVersion = "7.23.12-stage-b-h505x-and-h5059-authoring-2";

    // Provider-native independent service snapshots; no fabricated canonical HVAC nodes.
    public IReadOnlyList<EawDhwSystemData> DhwSystems { get; init; } = Array.Empty<EawDhwSystemData>();
    public IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions { get; init; } = Array.Empty<EawLightingSystemDefinition>();
    public bool H5059BindingAttached { get; init; }

    public bool IsLosslessSnapshot => HeatingSystems.All(x => x.CoreDefinitions is not null)
        && CoolingSystems.All(x => x.CoreDefinition is not null);

    public IReadOnlyList<EawH505xCanonicalAuthoringBinding> ForNode(string canonicalNodeId) =>
        CanonicalBindings.Where(x => string.Equals(x.CanonicalNodeId, canonicalNodeId, StringComparison.Ordinal)).ToArray();
}
