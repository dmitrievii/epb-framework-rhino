using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using System.Text.Json;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public interface IEawContractGoo
{
    string ContractTypeId { get; }
    EawContractValue ContractValue { get; }
}

public abstract class EawContractGoo<TValue> : GH_Goo<TValue>, IEawContractGoo where TValue : EawContractValue
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
        PropertyNameCaseInsensitive = true,
    };
    private bool _loadBlocked;

    protected EawContractGoo() { }
    protected EawContractGoo(TValue value) : base(value) { }

    public abstract string ContractTypeId { get; }
    EawContractValue IEawContractGoo.ContractValue => Value;
    public abstract bool IsPersistent { get; }
    protected abstract TValue CreateValue(string summary, string valueFingerprint, bool isPlaceholder);
    protected abstract EawContractGoo<TValue> CreateDuplicate(TValue value);

    public override bool IsValid => Value is not null
        && !_loadBlocked
        && string.Equals(Value.ContractTypeId, ContractTypeId, StringComparison.Ordinal);

    public override string IsValidWhyNot => IsValid
        ? string.Empty
        : _loadBlocked
            ? "EAW-GH-SER-003: Core contract fingerprint mismatch; calculation is blocked."
            : "The typed EAW value is null or has a mismatched contract type.";

    public override IGH_Goo Duplicate() => CreateDuplicate(Value);
    public override object? ScriptVariable() => Value;

    public override bool CastFrom(object source)
    {
        if (source is TValue value)
        {
            Value = value;
            _loadBlocked = false;
            return true;
        }
        if (source is EawContractGoo<TValue> goo && goo.Value is not null)
        {
            Value = goo.Value;
            _loadBlocked = !goo.IsValid;
            return true;
        }
        return false;
    }

    public override bool CastTo<Q>(ref Q target)
    {
        if (Value is Q typed)
        {
            target = typed;
            return true;
        }
        return false;
    }

    public override bool Write(GH_IWriter writer)
    {
        if (!IsPersistent || Value is null) return false;
        var root = writer.CreateChunk(EawGrasshopperRuntimeInfo.RootChunk);
        root.SetString("contract_type_id", ContractTypeId);
        root.SetInt32("schema_major", 1);
        root.SetInt32("schema_minor", 0);
        root.SetInt32("schema_patch", 0);
        root.SetString("normative_edition", EawGrasshopperRuntimeInfo.NormativeEdition);
        root.SetString("core_contract_fingerprint", EawGrasshopperRuntimeInfo.CoreContractFingerprint);
        var payload = root.CreateChunk("payload");
        payload.SetString("summary", Value.Summary ?? string.Empty);
        payload.SetString("value_fingerprint", Value.ValueFingerprint ?? string.Empty);
        payload.SetBoolean("is_placeholder", Value.IsPlaceholder);
        payload.SetString("payload_json", JsonSerializer.Serialize(Value, JsonOptions));
        return true;
    }

    public override bool Read(GH_IReader reader)
    {
        if (!IsPersistent) return false;
        var root = reader.FindChunk(EawGrasshopperRuntimeInfo.RootChunk);
        if (root is null || !root.ItemExists("contract_type_id") || !root.ItemExists("normative_edition")) return false;
        if (root.GetInt32("schema_major") != 1) return false;
        if (!string.Equals(root.GetString("contract_type_id"), ContractTypeId, StringComparison.Ordinal)) return false;
        if (!string.Equals(root.GetString("normative_edition"), EawGrasshopperRuntimeInfo.NormativeEdition, StringComparison.Ordinal)) return false;
        var payload = root.FindChunk("payload");
        if (payload is null) return false;
        var fingerprint = root.GetString("core_contract_fingerprint");
        _loadBlocked = !string.Equals(fingerprint, EawGrasshopperRuntimeInfo.CoreContractFingerprint, StringComparison.Ordinal);
        var payloadJson = payload.ItemExists("payload_json") ? payload.GetString("payload_json") : string.Empty;
        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            try
            {
                Value = JsonSerializer.Deserialize<TValue>(payloadJson, JsonOptions)
                    ?? CreateValue(payload.GetString("summary"), payload.GetString("value_fingerprint"), payload.GetBoolean("is_placeholder"));
            }
            catch (JsonException)
            {
                Value = CreateValue(payload.GetString("summary"), payload.GetString("value_fingerprint"), payload.GetBoolean("is_placeholder"));
            }
        }
        else
        {
            Value = CreateValue(payload.GetString("summary"), payload.GetString("value_fingerprint"), payload.GetBoolean("is_placeholder"));
        }
        return !_loadBlocked;
    }

    public override string ToString() => Value is null ? $"{TypeName}: null" : $"{TypeName}: {Value.Summary}";
}
