using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Field projection over the one existing typed equipment contract. No calculation or defaults.</summary>
public static class EquipmentFieldEditor
{
    public sealed record Field(string Path, JsonValueKind Kind, string Value, bool ReadOnly);
    private static string Escape(string value)=>value.Replace("~","~0").Replace("/","~1");
    private static string Unescape(string value)=>value.Replace("~1","/").Replace("~0","~");
    private static bool Locked(string path)=>path.StartsWith("/sharedMonthly/owner/",StringComparison.Ordinal) || path=="/sharedMonthly/buildingId" || (path.StartsWith("/sharedMonthly/emissions/",StringComparison.Ordinal)&&path.Contains("/id/",StringComparison.Ordinal)) || (path.StartsWith("/sharedMonthly/physical/",StringComparison.Ordinal)&&path.Contains("/shares/",StringComparison.Ordinal)&&path.Contains("/zoneId/",StringComparison.Ordinal)) || (path.StartsWith("/zoneId",StringComparison.Ordinal)||path.StartsWith("/t59Ap/zoneId",StringComparison.Ordinal)) || path=="/equipment/usageProfileId" ||
        path.EndsWith("/sourceTranscribed",StringComparison.Ordinal) || path.EndsWith("/sourceInputsClosed",StringComparison.Ordinal) ||
        path.EndsWith("/projectDeclaredAndValidated",StringComparison.Ordinal) || path.EndsWith("/sourceNote",StringComparison.Ordinal);
    private static string Canonical(string contract)=>MonthlyEquipmentAuthoring.Canonical(contract);
    public static string Group(string path)
    {
        if(path.StartsWith("/sharedMonthly/owner/",StringComparison.Ordinal))return "Ownership / circuit links";
        if(path.Contains("/referencePlantCandidates/",StringComparison.Ordinal)||path.Contains("/referencePipeAllocation/",StringComparison.Ordinal))return "Independent reference equipment";
        if(path.Contains("/emissions/",StringComparison.Ordinal)||path.Contains("/emission/",StringComparison.Ordinal))return "Zone emitters";
        if(path.Contains("/dhw",StringComparison.OrdinalIgnoreCase))return "Building · DHW";
        if(path.Contains("/storage",StringComparison.OrdinalIgnoreCase)||path.Contains("Storage/",StringComparison.Ordinal))return "Building · storage";
        if(path.Contains("/distribution",StringComparison.OrdinalIgnoreCase)||path.Contains("/heatingNetwork/",StringComparison.Ordinal)||path.Contains("/heatingCircuit/",StringComparison.Ordinal))return "Building · distribution";
        if(path.Contains("/generator",StringComparison.OrdinalIgnoreCase)||path.Contains("/generation",StringComparison.OrdinalIgnoreCase)||path.Contains("/actualPhysicalGeneration/",StringComparison.Ordinal)||path.Contains("/chp",StringComparison.OrdinalIgnoreCase)||path.Contains("/backup",StringComparison.OrdinalIgnoreCase))return "Building · generation";
        if(path.Contains("/auxiliar",StringComparison.OrdinalIgnoreCase)||path.Contains("/heatingPump",StringComparison.Ordinal))return "Building · auxiliary energy";
        if(path.Contains("/pvPartition/",StringComparison.Ordinal)||path.Contains("solar",StringComparison.OrdinalIgnoreCase)||path.Contains("photovoltaic",StringComparison.OrdinalIgnoreCase))return "Building · renewables";
        return "Assessment / source / other physical inputs";
    }
    public static IReadOnlyList<Field> Read(string contract)
    {
        var canonical=Canonical(contract);
        using var doc=JsonDocument.Parse(canonical);
        var fields=new List<Field>();
        var grouped=IndependentPlantAuthoring.IsContract(canonical);
        void Visit(JsonElement element,string path)
        {
            if(element.ValueKind==JsonValueKind.Object)
                foreach(var p in element.EnumerateObject())Visit(p.Value,path+"/"+Escape(p.Name));
            else if(element.ValueKind==JsonValueKind.Array)
            {int i=0;foreach(var e in element.EnumerateArray())Visit(e,path+"/"+(i++).ToString(CultureInfo.InvariantCulture));}
            else fields.Add(new(path,element.ValueKind,element.ValueKind==JsonValueKind.String?element.GetString()!:element.GetRawText(),Locked(path)||grouped));
        }
        Visit(doc.RootElement,"");return fields;
    }
    public static string Apply(string contract,IReadOnlyDictionary<string,string> edits)
    {
        if(IndependentPlantAuthoring.IsContract(contract)){
            var saved=Canonical(contract);var locked=Read(saved).ToDictionary(f=>f.Path,StringComparer.Ordinal);
            foreach(var (path,value) in edits)if(!locked.TryGetValue(path,out var f)||f.Value!=value)throw new ArgumentException("Edit independent groups in the Building editor: "+path);
            return saved;
        }
        var canonical=Canonical(contract);
        var root=JsonNode.Parse(canonical)!;
        var fields=Read(canonical).ToDictionary(f=>f.Path,StringComparer.Ordinal);
        foreach(var (path,value) in edits)
        {
            if(!fields.TryGetValue(path,out var field))throw new ArgumentException("Unknown physical field: "+path);
            if(value==field.Value)continue;
            if(field.ReadOnly)throw new ArgumentException("Read-only physical field: "+path);
            JsonNode? replacement;
            switch(field.Kind)
            {
                case JsonValueKind.String: replacement=JsonValue.Create(value);break;
                case JsonValueKind.Number:
                    using(var doc=JsonDocument.Parse(value))
                    {
                        if(doc.RootElement.ValueKind!=JsonValueKind.Number || !doc.RootElement.TryGetDouble(out var d) || !double.IsFinite(d))throw new ArgumentException("Finite numeric value required: "+path);
                    }
                    replacement=JsonNode.Parse(value);break;
                case JsonValueKind.True: case JsonValueKind.False:
                    if(!bool.TryParse(value,out var flag))throw new ArgumentException("Boolean value required: "+path);
                    replacement=JsonValue.Create(flag);break;
                case JsonValueKind.Null:
                    // The declared contract decides the actual nullable CLR type. Complex objects require explicit import.
                    using(var doc=JsonDocument.Parse(value))if(doc.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array)throw new ArgumentException("Use advanced contract import for a new structured section: "+path);
                    replacement=JsonNode.Parse(value);break;
                default:throw new ArgumentException("Unsupported field: "+path);
            }
            var parts=path.Split('/').Skip(1).Select(Unescape).ToArray();
            JsonNode parent=root;
            for(int i=0;i<parts.Length-1;i++)parent=parent is JsonArray a?a[int.Parse(parts[i],CultureInfo.InvariantCulture)]!:parent[parts[i]]!;
            if(parent is JsonArray array)array[int.Parse(parts[^1],CultureInfo.InvariantCulture)]=replacement;
            else parent[parts[^1]]=replacement;
        }
        // Transactional admission uses exactly the same materializer as the port and saved owner.
        if(MonthlyEquipmentAuthoring.IsShared(contract)||T59AuthoringRuntime.IsContract(contract))return Canonical(root.ToJsonString());
        var source=InstalledEquipmentAuthoring.Parse(root.ToJsonString());
        var materialized=source.Materialize();
        H5056PhysicalOperatorResolution.ValidateBoundRows(materialized);
        return InstalledEquipmentAuthoring.Serialize(source);
    }
}
