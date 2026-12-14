using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Contracts;

public sealed record GrasshopperComponentContractDocument(
    string SchemaVersion,
    string Release,
    string NormativeEdition,
    string NamespaceGuid,
    string ContractStatus,
    IReadOnlyList<string> FreezeRules,
    ComponentCounts Counts,
    IReadOnlyList<ComponentContract> Components);

public sealed record ComponentCounts(
    int Components,
    int PublicComponents,
    int AdvancedComponents,
    int AuditComponents);

public sealed record ComponentContract(
    string ContractId,
    string ComponentGuid,
    string Name,
    string Nickname,
    string Description,
    string Category,
    string Subcategory,
    string PanelId,
    string Exposure,
    bool Advanced,
    string Lifecycle,
    string IntroducedIn,
    string ImplementationTarget,
    IReadOnlyList<ParameterContract> Inputs,
    IReadOnlyList<ParameterContract> Outputs);

public sealed record ParameterContract(
    string Name,
    string Nickname,
    string DataType,
    string Access,
    bool Required,
    string Description,
    int Slot,
    string Direction,
    string? Unit,
    JsonElement? Default,
    string? EnumId,
    string? GooTypeId,
    double? Minimum,
    double? Maximum,
    bool? ExpertOnly,
    IReadOnlyList<string>? AcceptedGooTypeIds);

public sealed record GrasshopperGooContractDocument(
    string SchemaVersion,
    string Release,
    string Status,
    IReadOnlyList<GooTypeContract> GooTypes);

public sealed record GooTypeContract(
    string TypeId,
    string ClrType,
    string ParameterGuid,
    string Description,
    string SchemaVersion,
    string Serialization,
    string Lifecycle);

public sealed record GrasshopperEnumContractDocument(
    string SchemaVersion,
    string Release,
    EnumExtensionPolicy ExtensionPolicy,
    IReadOnlyList<EnumContract> Enums);

public sealed record EnumExtensionPolicy(string ClosedEnums, string CatalogIds);

public sealed record EnumContract(string EnumId, IReadOnlyList<EnumValueContract> Values);
public sealed record EnumValueContract(string Name, int Ordinal);

public sealed record GrasshopperSerializationContractDocument(
    string SchemaVersion,
    string Release,
    string Status,
    string Format,
    string RootChunk,
    IReadOnlyList<SerializationFieldContract> RequiredFields,
    IReadOnlyList<string> FailurePolicy,
    IReadOnlyList<string> NonPersistentTypes,
    string GeometryUnitPolicy);

public sealed record SerializationFieldContract(string Key, string Type, string Rule);

public sealed record GrasshopperCleanRuntimePolicyDocument(
    string SchemaVersion,
    string Release,
    string Status,
    bool LegacyComponentSupport,
    int LegacyGuidReservationCount,
    bool MigrationAdapters,
    bool OldGrasshopperFileCompatibility,
    IReadOnlyList<string> Rules);

public sealed record ContractValidationIssue(string Code, string Message);

public sealed record ContractValidationResult(IReadOnlyList<ContractValidationIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}
