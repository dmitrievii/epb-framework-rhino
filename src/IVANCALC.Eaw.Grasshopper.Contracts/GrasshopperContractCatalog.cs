using System.Reflection;
using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Contracts;

public sealed class GrasshopperContractCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private GrasshopperContractCatalog(
        GrasshopperComponentContractDocument components,
        GrasshopperGooContractDocument goo,
        GrasshopperEnumContractDocument enums,
        GrasshopperSerializationContractDocument serialization,
        GrasshopperCleanRuntimePolicyDocument cleanRuntimePolicy)
    {
        Components = components;
        Goo = goo;
        Enums = enums;
        Serialization = serialization;
        CleanRuntimePolicy = cleanRuntimePolicy;
    }

    public GrasshopperComponentContractDocument Components { get; }
    public GrasshopperGooContractDocument Goo { get; }
    public GrasshopperEnumContractDocument Enums { get; }
    public GrasshopperSerializationContractDocument Serialization { get; }
    public GrasshopperCleanRuntimePolicyDocument CleanRuntimePolicy { get; }

    public static GrasshopperContractCatalog LoadFrozenV1() => new(
        Load<GrasshopperComponentContractDocument>("IVANCALC.Eaw.Grasshopper.Contracts.component.json"),
        Load<GrasshopperGooContractDocument>("IVANCALC.Eaw.Grasshopper.Contracts.goo.json"),
        Load<GrasshopperEnumContractDocument>("IVANCALC.Eaw.Grasshopper.Contracts.enums.json"),
        Load<GrasshopperSerializationContractDocument>("IVANCALC.Eaw.Grasshopper.Contracts.serialization.json"),
        Load<GrasshopperCleanRuntimePolicyDocument>("IVANCALC.Eaw.Grasshopper.Contracts.clean-policy.json"));

    public ContractValidationResult Validate()
    {
        var issues = new List<ContractValidationIssue>();
        Require(Components.SchemaVersion == "1.0.0", "EAW-GH-CONTRACT-001", "Component schema must be 1.0.0.");
        Require(Components.ContractStatus is "FROZEN" or "REBASELINED_PUBLIC_PRODUCTION_CONTRACT", "EAW-GH-CONTRACT-002", "Component contract must be FROZEN or an explicitly rebaselined public-production contract.");
        Require(Components.Components.Count == Components.Counts.Components, "EAW-GH-CONTRACT-003", "Component count does not match declared count.");
        Require(Components.Components.Count == 51, "EAW-GH-CONTRACT-004", "Canonical component count must be 51 after the Phase 6.9 removal of the redundant Use Profile component.");
        Require(Goo.GooTypes.Count == 43, "EAW-GH-CONTRACT-005", "Typed Goo count must be 43.");
        Require(Enums.Enums.Count == 55, "EAW-GH-CONTRACT-006", "Enum count must be 55 after the Phase 5.9 canonical §18 BoilerType selector expansion.");
        Require(CleanRuntimePolicy.Status == "ACTIVE", "EAW-GH-CONTRACT-007", "Clean runtime policy must be ACTIVE.");
        Require(!CleanRuntimePolicy.LegacyComponentSupport, "EAW-GH-CONTRACT-008", "Legacy component support must be disabled.");
        Require(CleanRuntimePolicy.LegacyGuidReservationCount == 0, "EAW-GH-CONTRACT-009", "Legacy GUID reservation count must be zero.");
        Require(!CleanRuntimePolicy.MigrationAdapters && !CleanRuntimePolicy.OldGrasshopperFileCompatibility, "EAW-GH-CONTRACT-010", "Legacy adapters and old .gh compatibility must be disabled.");

        ValidateUnique(Components.Components.Select(x => x.ContractId), "EAW-GH-CONTRACT-011", "component contract ID");
        ValidateUnique(Components.Components.Select(x => x.ComponentGuid), "EAW-GH-CONTRACT-012", "component GUID");
        ValidateUnique(Goo.GooTypes.Select(x => x.TypeId), "EAW-GH-CONTRACT-013", "Goo type ID");
        ValidateUnique(Goo.GooTypes.Select(x => x.ParameterGuid), "EAW-GH-CONTRACT-014", "parameter GUID");
        ValidateUnique(Enums.Enums.Select(x => x.EnumId), "EAW-GH-CONTRACT-015", "enum ID");

        var canonicalGuids = Components.Components.Select(x => x.ComponentGuid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var gooGuids = Goo.GooTypes.Select(x => x.ParameterGuid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Require(!canonicalGuids.Overlaps(gooGuids), "EAW-GH-CONTRACT-016", "Component GUID collides with a typed parameter GUID.");
        foreach (var value in canonicalGuids.Concat(gooGuids))
            Require(Guid.TryParse(value, out _), "EAW-GH-CONTRACT-019", $"Invalid GUID: {value}.");

        var gooIds = Goo.GooTypes.Select(x => x.TypeId).ToHashSet(StringComparer.Ordinal);
        var enumIds = Enums.Enums.Select(x => x.EnumId).ToHashSet(StringComparer.Ordinal);
        var forbiddenTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Generic", "Object", "Dictionary", "Json" };

        foreach (var component in Components.Components)
        {
            ValidateParameters(component, component.Inputs, "Input");
            ValidateParameters(component, component.Outputs, "Output");
            Require(component.Outputs.Any(x => x.GooTypeId == "eaw.gh.diagnostics"), "EAW-GH-CONTRACT-020", $"{component.ContractId} must expose structured Diagnostics.");
            foreach (var parameter in component.Inputs.Concat(component.Outputs))
            {
                // Narrow, runtime-validated exceptions for Result Export only:
                // slot 5 carries an opaque EawHourlyTraceHandle from Calculate;
                // slot 6 carries a frozen EawModel through generic GH transport
                // to avoid a Goo conversion failure before explicit type/fingerprint
                // validation. All other generic payloads remain prohibited.
                var isValidatedTraceSlot = component.ContractId == "eaw.result.export"
                    && parameter.Direction == "Input" && parameter.Slot == 5
                    && parameter.Name == "Validation Trace" && parameter.DataType == "Generic";
                var isValidatedModelSlot = component.ContractId == "eaw.result.export"
                    && parameter.Direction == "Input" && parameter.Slot == 6
                    && parameter.Name == "Model" && parameter.DataType == "Generic";
                Require(isValidatedTraceSlot || isValidatedModelSlot || !forbiddenTypes.Contains(parameter.DataType), "EAW-GH-CONTRACT-021", $"{component.ContractId}/{parameter.Name} uses forbidden untyped payload {parameter.DataType}.");
                if (parameter.GooTypeId is not null)
                    Require(gooIds.Contains(parameter.GooTypeId), "EAW-GH-CONTRACT-022", $"{component.ContractId}/{parameter.Name} references unknown Goo type {parameter.GooTypeId}.");
                if (parameter.AcceptedGooTypeIds is not null)
                    foreach (var accepted in parameter.AcceptedGooTypeIds)
                        Require(gooIds.Contains(accepted), "EAW-GH-CONTRACT-023", $"{component.ContractId}/{parameter.Name} accepts unknown Goo type {accepted}.");
                if (parameter.EnumId is not null)
                    Require(enumIds.Contains(parameter.EnumId), "EAW-GH-CONTRACT-024", $"{component.ContractId}/{parameter.Name} references unknown enum {parameter.EnumId}.");
            }
        }

        var calculate = Components.Components.SingleOrDefault(x => x.ContractId == "eaw.calculate.complete");
        Require(calculate is not null, "EAW-GH-CONTRACT-030", "EAW Complete Calculation contract is missing.");
        if (calculate is not null)
        {
            Require(calculate.Inputs.Select(x => x.Name).SequenceEqual(new[] { "Model", "Run" }), "EAW-GH-CONTRACT-031", "EAW Complete Calculation may expose only Model and Run inputs.");
            Require(calculate.Inputs.All(x => x.EnumId != "ValidationReplayProfile"), "EAW-GH-CONTRACT-032", "Part2Compatibility must not be reachable from production calculation.");
        }
        var replay = Components.Components.SingleOrDefault(x => x.ContractId == "eaw.audit.validation-replay");
        Require(replay?.Inputs.Any(x => x.EnumId == "ValidationReplayProfile") == true, "EAW-GH-CONTRACT-033", "Validation replay must own the compatibility-profile selector.");

        var coolingIds = new[] { "eaw.system.presets", "eaw.system.advanced.cooling-distribution", "eaw.system.advanced.cooling-generator", "eaw.system.advanced.cooling-system" };
        foreach (var id in coolingIds)
        {
            var component = Components.Components.Single(x => x.ContractId == id);
            Require(component.Subcategory is "04 Systems" or "04 Systems Advanced", "EAW-GH-CONTRACT-034", $"{id} is incorrectly grouped outside Systems.");
        }
        var preset = Components.Components.SingleOrDefault(x => x.ContractId == "eaw.system.presets");
        Require(preset is not null, "EAW-GH-CONTRACT-035", "Unified EAW System Presets component is missing.");
        Require(preset?.Inputs.Select(x => x.Name).SequenceEqual(new[] { "Zones", "Heating System", "Cooling System", "Ventilation System", "Photovoltaic", "Thermal Bridge Policy" }) == true
                && preset.Inputs[4].GooTypeId == "eaw.gh.photovoltaic-system",
            "EAW-GH-CONTRACT-036", "System Presets must expose Zones + three preset selectors + optional independent PV + explicit thermal-bridge policy; engineering overrides remain prohibited.");
        Require(Components.Components.All(x => x.ContractId is not ("eaw.system.heating-preset" or "eaw.system.rlt-preset" or "eaw.system.cooling-preset")),
            "EAW-GH-CONTRACT-037", "Superseded standalone preset components must not remain in the clean Phase 4.6 runtime.");
        Require(Components.Components.Any(x => x.ContractId == "eaw.utility.unpack"), "EAW-GH-CONTRACT-038", "Universal EAW Unpack component is missing.");

        var requiredSerializationKeys = new[] { "contract_type_id", "schema_major", "schema_minor", "schema_patch", "normative_edition", "core_contract_fingerprint", "payload" };
        Require(Serialization.Format == "GH_IO_CHUNK_V1", "EAW-GH-CONTRACT-040", "Serialization format must be GH_IO_CHUNK_V1.");
        Require(Serialization.RequiredFields.Select(x => x.Key).SequenceEqual(requiredSerializationKeys), "EAW-GH-CONTRACT-041", "Serialization field order or names changed.");

        foreach (var enumContract in Enums.Enums)
        {
            Require(enumContract.Values.Count > 0, "EAW-GH-CONTRACT-050", $"Enum {enumContract.EnumId} is empty.");
            Require(enumContract.Values.Select(x => x.Ordinal).SequenceEqual(Enumerable.Range(0, enumContract.Values.Count)), "EAW-GH-CONTRACT-051", $"Enum {enumContract.EnumId} ordinals are not contiguous from zero.");
            ValidateUnique(enumContract.Values.Select(x => x.Name), "EAW-GH-CONTRACT-052", $"value in enum {enumContract.EnumId}");
        }

        return new ContractValidationResult(issues);

        void Require(bool condition, string code, string message)
        {
            if (!condition) issues.Add(new ContractValidationIssue(code, message));
        }
        void ValidateUnique(IEnumerable<string> values, string code, string subject)
        {
            foreach (var group in values.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1))
                issues.Add(new ContractValidationIssue(code, $"Duplicate {subject}: {group.Key}."));
        }
        void ValidateParameters(ComponentContract component, IReadOnlyList<ParameterContract> parameters, string direction)
        {
            Require(parameters.Select(x => x.Slot).SequenceEqual(Enumerable.Range(0, parameters.Count)), "EAW-GH-CONTRACT-070", $"{component.ContractId} {direction} slots are not contiguous from zero.");
            foreach (var group in parameters.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1))
                issues.Add(new ContractValidationIssue("EAW-GH-CONTRACT-071", $"{component.ContractId} has duplicate {direction} name {group.Key}."));
            foreach (var parameter in parameters)
            {
                Require(parameter.Direction == direction, "EAW-GH-CONTRACT-072", $"{component.ContractId}/{parameter.Name} direction metadata is inconsistent.");
                Require(parameter.Access is "Item" or "List" or "Tree", "EAW-GH-CONTRACT-073", $"{component.ContractId}/{parameter.Name} has unsupported access {parameter.Access}.");
                if (parameter.Minimum.HasValue && parameter.Maximum.HasValue)
                    Require(parameter.Minimum <= parameter.Maximum, "EAW-GH-CONTRACT-074", $"{component.ContractId}/{parameter.Name} has inverted limits.");
            }
        }
    }

    private static T Load<T>(string resourceName)
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded contract resource not found: {resourceName}.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Embedded contract resource is empty: {resourceName}.");
    }
}
