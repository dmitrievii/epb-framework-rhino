using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public enum EawCanonicalH505xCapabilityState { Resolved, NotApplicable, Incomplete, Unsupported }

public sealed record EawCanonicalH505xCapability(
    string ProviderFamily,
    string PayloadFingerprint,
    EawCanonicalH505xCapabilityState State,
    IReadOnlyList<string> CanonicalNodeIds,
    IReadOnlyList<string> ZoneIds,
    string Detail);

/// <summary>Phase 7.23.6 production boundary: canonical topology is validated first and only then
/// releases the retained lossless H505x numerical payloads. Provider payloads remain normative and
/// are never reverse-engineered from display labels or technology names.</summary>
public sealed record EawCanonicalH505xNumericalAdapterResult(
    string SchemaVersion,
    IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhwDefinitions,
    IReadOnlyList<H5057RltDefinition> RltDefinitions,
    IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions,
    IReadOnlyList<EawCanonicalH505xCapability> Capabilities,
    bool IsCalculationReady,
    string SourceId)
{
    // Existing frozen graph, not an independently authored equipment inventory.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemModel? GroupedCanonicalGraph {get;init;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056CanonicalNwgNetwork.ExecutionEvidence? GroupedNwgNetworkEvidence {get;init;}

    public const string CurrentSchemaVersion = "7.23.12-stage-b-numerical-authority-1";

    // Stage B: provider-owned H5059 definitions are carried as-is; not mapped to fabricated
    // canonical HVAC nodes. Absent when called through the legacy two-argument API.
    public IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions { get; init; } = Array.Empty<EawLightingSystemDefinition>();
    public bool LightingProviderBound { get; init; }

    // Finalized numbers may legitimately differ from the early Stage-G authoring snapshot:
    // Phase43 applies independent DHW storage and renewable H5056 routes after Stage G.
    // These are the immutable, zone-owner-validated payloads actually released to Calculate.
    public IReadOnlyList<H5056HeatingDhwDefinition>? FinalHeatingDhwDefinitions { get; init; }
    public IReadOnlyList<H5057RltDefinition>? FinalRltDefinitions { get; init; }
    public IReadOnlyList<H5058CoolingDefinition>? FinalCoolingDefinitions { get; init; }
    public IReadOnlyList<EawLightingSystemDefinition>? FinalLightingDefinitions { get; init; }
    public string NumericalBindingStatus { get; init; } = "AUTHORING_SNAPSHOT_ONLY";
}
