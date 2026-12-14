using System.Reflection;
using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public sealed record EawFrozenComponentAlias(string ClassName, string SourceFile);

public sealed record EawFrozenComponentIdentity(
    string ClassName,
    string ComponentGuid,
    string SourceFile,
    IReadOnlyList<EawFrozenComponentAlias>? CompileTimeAliases,
    string CurrentName,
    string CurrentCategory,
    string CurrentSubcategory,
    string CurrentExposure,
    string MigrationPolicy,
    string TargetStage,
    string SuccessorConcept,
    string MigrationNote,
    [property: global::System.Text.Json.Serialization.JsonPropertyName("EffectiveStageAExposure"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("EffectiveStageAExposure")] string BaselineEffectiveExposure);

public sealed record EawFrozenPhysicsTree(int Files, string Sha256);

public sealed record EawContractFreezeManifest(
    string SchemaId,
    string SchemaVersion,
    string Release,
    string BaselineSourcePackage,
    int BaselineConcreteGrasshopperComponents,
    [property: global::System.Text.Json.Serialization.JsonPropertyName("Phase4CanonicalContractComponents"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Phase4CanonicalContractComponents")] int CanonicalContractComponents,
    string Stage,
    IReadOnlyList<string> Rules,
    IReadOnlyList<EawFrozenComponentIdentity> Components,
    IReadOnlyDictionary<string, EawFrozenPhysicsTree> FrozenPhysicsTrees);

/// <summary>
/// Stage-A compatibility ledger. It freezes the pre-remediation Grasshopper identities and
/// records migration intent without changing current exposure or normative behavior.
/// Later stages may hide an old component only after a replacement/shim gate succeeds.
/// </summary>
public static class EawComponentContractFreeze
{
    public const string ResourceName = "IVANCALC.Eaw.Grasshopper.Contracts.stage-a-freeze.json";
    public const string Release = "0.7.22-alpha.1-phase7.22-stage-a-contract-freeze";

    private static readonly Lazy<EawContractFreezeManifest> Manifest = new(Load);

    public static EawContractFreezeManifest Current => Manifest.Value;

    public static EawFrozenComponentIdentity Component(Guid guid)
    {
        var key = guid.ToString("D");
        return Current.Components.Single(x => string.Equals(x.ComponentGuid, key, StringComparison.OrdinalIgnoreCase));
    }

    public static EawFrozenComponentIdentity Component(string className) =>
        Current.Components.Single(x => string.Equals(x.ClassName, className, StringComparison.Ordinal));

    public static void ValidateOrThrow()
    {
        var manifest = Current;
        if (!string.Equals(manifest.SchemaId, "IVANCALC_EAW_GH_CONTRACT_FREEZE_STAGE_A_V1", StringComparison.Ordinal))
            throw new InvalidOperationException($"Unexpected Stage-A contract-freeze schema '{manifest.SchemaId}'.");
        if (!string.Equals(manifest.Release, Release, StringComparison.Ordinal))
            throw new InvalidOperationException($"Stage-A release mismatch: manifest={manifest.Release}, runtime={Release}.");
        if (manifest.BaselineConcreteGrasshopperComponents != 85 || manifest.Components.Count != 85)
            throw new InvalidOperationException($"Stage-A component census must remain 85, found {manifest.Components.Count}.");
        if (manifest.CanonicalContractComponents != EawGrasshopperRuntimeInfo.CanonicalComponentCount)
            throw new InvalidOperationException($"Phase-4 canonical component count drift: freeze={manifest.CanonicalContractComponents}, runtime={EawGrasshopperRuntimeInfo.CanonicalComponentCount}.");
        if (manifest.Components.Select(x => x.ComponentGuid).Distinct(StringComparer.OrdinalIgnoreCase).Count() != manifest.Components.Count)
            throw new InvalidOperationException("Duplicate ComponentGuid in Stage-A freeze manifest.");
        if (manifest.Components.Select(x => x.ClassName).Distinct(StringComparer.Ordinal).Count() != manifest.Components.Count)
            throw new InvalidOperationException("Duplicate canonical class name in Stage-A freeze manifest.");
        if (manifest.Components.Any(x => !string.Equals(x.CurrentExposure, x.BaselineEffectiveExposure, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Stage A may not change effective Grasshopper exposure.");
        if (manifest.Components.Any(x => !string.Equals(x.MigrationPolicy, "Preserve", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(x.TargetStage)))
            throw new InvalidOperationException("Every non-preserve migration entry requires a target stage.");
        if (manifest.FrozenPhysicsTrees.Count == 0)
            throw new InvalidOperationException("Stage-A manifest must freeze the normative/physics source-tree baselines.");
    }

    private static EawContractFreezeManifest Load()
    {
        var assembly = typeof(EawComponentContractFreeze).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded Stage-A contract-freeze resource '{ResourceName}' is missing from {assembly.GetName().Name}.");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<EawContractFreezeManifest>(stream, options)
            ?? throw new InvalidOperationException("Stage-A contract-freeze manifest deserialized to null.");
    }
}
