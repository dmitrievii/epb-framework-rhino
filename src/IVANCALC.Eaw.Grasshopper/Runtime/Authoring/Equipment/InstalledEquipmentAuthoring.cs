using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Persistent authoring of the existing installed-equipment contract, not a second solver.</summary>
public static class InstalledEquipmentAuthoring
{
    private static readonly JsonSerializerOptions Options=new() {
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(), WriteIndented=true,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}
    };
    public static H5056InstalledPhysicalSelection Parse(string text)
    {
        if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("REF10B: explicit installed equipment contract required.");
        using var doc=JsonDocument.Parse(text);
        void Check(JsonElement e)
        {
            if(e.ValueKind==JsonValueKind.Object)
            {
                var names=new HashSet<string>(StringComparer.Ordinal);
                foreach(var p in e.EnumerateObject()){
                    if(!names.Add(p.Name))throw new ArgumentException("REF10B: duplicate equipment field "+p.Name);
                    Check(p.Value);
                }
            }
            else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Check(x);
        }
        Check(doc.RootElement);
        var source=JsonSerializer.Deserialize<H5056InstalledPhysicalSelection>(text,Options)
            ?? throw new ArgumentException("REF10B: invalid installed equipment contract.");
        if(source.ClimateAndAssessment is null)throw new ArgumentException("REF10B: missing assessment source.");
        _=source.DhwTopology?.Validate();
        return source.Freeze();
    }
    public static string Serialize(H5056InstalledPhysicalSelection source)
    {
        var frozen=source.Freeze();
        var text=JsonSerializer.Serialize(frozen,Options);
        if(EawFingerprint.Of(Parse(text))!=EawFingerprint.Of(frozen))
            throw new InvalidOperationException("REF10B: equipment serialization changes the physical contract.");
        return text;
    }
    public static H5056InstalledPhysicalSelection? Resolve(string? stored,H5056InstalledPhysicalSelection? connected,bool hasConnection)
    {
        if(connected is null && hasConnection)throw new InvalidOperationException("Connected Installed Physical Equipment produced no typed data.");
        if(!string.IsNullOrWhiteSpace(stored))
        {
            if(connected is not null || hasConnection)throw new InvalidOperationException("REF10B: saved and connected installed equipment are competing owners; clear one explicitly.");
            return Parse(stored);
        }
        return connected;
    }
}
