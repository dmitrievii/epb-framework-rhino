using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>R7F2 Basic authoring, not an admitted physical solver. One registry per Zone Manager.
/// Terminal definitions are per-zone templates; a circuit is a shared object, never multiplied by zone count.</summary>
public static class MultiEmitterAuthoring
{
    public sealed record Circuit([property:JsonRequired] string Id,[property:JsonRequired] string Name,
        [property:JsonRequired] string Service,[property:JsonRequired] double Supply,[property:JsonRequired] double Return,TemperatureCurveAuthoring.Point[]? SupplyCurve=null);
    public sealed record Terminal([property:JsonRequired] string Id,[property:JsonRequired] string SetId,
        [property:JsonRequired] string Service,[property:JsonRequired] string Technology,
        string? CircuitId=null,double? RatedWattsPerZone=null,double? RefSupply=null,double? RefReturn=null,
        double? RefRoom=null,double? Exponent=null,double? ConvectiveFraction=null,
        string Sensor="AIR",string Algorithm="ON_OFF",string SetpointMode="ZONE",double? Target=null,
        double? Hysteresis=null,double? PBand=null,double? IntegralMinutes=null,bool DewPointProtection=false);
    public sealed record Graph([property:JsonRequired] Circuit[] Circuits,[property:JsonRequired] Terminal[] Terminals)
    {
        public static Graph Empty => new([],[]);
    }
    public sealed record ZoneOwner(string ZoneId,string Service,string? SetId);
    public sealed record Instance(string Id,string ZoneId,Terminal Definition);
    public sealed record Projection(Instance[] Instances,string[] Issues);
    public static string[] Technologies(string service)=>service switch {
        "Heating"=>["FLOOR_HEATING","RADIATOR","FAN_COIL","WALL_HEATING","DIRECT_ELECTRIC"],
        "Cooling"=>["COOLING_CEILING","FAN_COIL","ACTIVATED_SLAB","DIRECT_EXPANSION"],
        _=>throw new ArgumentException("Only heating and cooling are supported.")};
    public static bool Hydronic(string technology)=>technology is not ("DIRECT_ELECTRIC" or "DIRECT_EXPANSION");
    public static bool RadiantCooling(Terminal t)=>t.Service=="Cooling" && t.Technology is "COOLING_CEILING" or "ACTIVATED_SLAB";
    public static string NewId(string prefix)=>prefix+"-"+Guid.NewGuid().ToString("N");
    static void Require(bool ok,string text){if(!ok)throw new ArgumentException(text);}
    static bool Range(double? x,double min,double max)=>x is null||double.IsFinite(x.Value)&&x>=min&&x<=max;
    static bool Positive(double? x)=>x is null||double.IsFinite(x.Value)&&x>0;
    static bool Identity(string? x)=>!string.IsNullOrWhiteSpace(x)&&!x.Contains(':');
    static void Temperatures(string service,double? supply,double? ret){
        Require(Range(supply,service=="Heating"?0:-20,service=="Heating"?120:60)&&Range(ret,service=="Heating"?0:-20,service=="Heating"?120:60),"Invalid water temperature.");
        Require(supply is null||ret is null||(service=="Heating"?supply>ret:supply<ret),"Supply/return order contradicts service.");
    }
    public static Graph Validate(Graph g,IEnumerable<string>? validSetIds=null){
        ArgumentNullException.ThrowIfNull(g);Require(g.Circuits is not null&&g.Terminals is not null,"Missing registry arrays.");
        var ids=new HashSet<string>(StringComparer.Ordinal);var owners=validSetIds?.ToHashSet(StringComparer.Ordinal);
        foreach(var c in g.Circuits!){ArgumentNullException.ThrowIfNull(c);Require(Identity(c.Id)&&ids.Add(c.Id)&&!string.IsNullOrWhiteSpace(c.Name),"Missing or duplicate circuit identity.");
            Require(c.Service is "Heating" or "Cooling","Invalid circuit service.");Temperatures(c.Service,c.Supply,c.Return);if(c.SupplyCurve is {Length:>0})_=TemperatureCurveAuthoring.Validate(c.SupplyCurve,c.Service=="Heating");}
        var circuits=g.Circuits!.ToDictionary(c=>c.Id,StringComparer.Ordinal);
        foreach(var t in g.Terminals!){ArgumentNullException.ThrowIfNull(t);Require(Identity(t.Id)&&ids.Add(t.Id)&&!string.IsNullOrWhiteSpace(t.SetId),"Missing or duplicate terminal identity/owner.");
            Require(owners is null||owners.Contains(t.SetId),"Unknown terminal System Set owner.");
            Require(Technologies(t.Service).Contains(t.Technology,StringComparer.Ordinal),"Technology incompatible with service.");
            if(t.CircuitId is not null)Require(Hydronic(t.Technology)&&circuits.TryGetValue(t.CircuitId,out var c)&&c.Service==t.Service,"Missing or incompatible hydronic circuit.");
            Require(Positive(t.RatedWattsPerZone)&&Positive(t.Exponent)&&Range(t.ConvectiveFraction,0,1),"Invalid rated output, exponent or convective fraction.");
            Require(t.Technology=="RADIATOR"||t.Exponent is null,"Radiator exponent not applicable to this technology.");
            Require(Hydronic(t.Technology)||t.RefSupply is null&&t.RefReturn is null,"Water references not applicable.");
            Temperatures(t.Service,t.RefSupply,t.RefReturn);Require(Range(t.RefRoom,-20,60),"Invalid rated room temperature.");
            if(t.RefRoom is { } room&&t.RefSupply is { } s&&t.RefReturn is { } r)Require(t.Service=="Heating"?s>room&&r>room:s<room&&r<room,"Reference water temperatures cannot deliver the declared service.");
            Require((t.Sensor is "AIR" or "OPERATIVE")&&(t.Algorithm is "ON_OFF" or "P" or "PI"),"Invalid controller or sensor.");
            Require(t.SetpointMode is "ZONE" or "ABSOLUTE" or "ENABLE_THRESHOLD","Invalid setpoint mode.");
            Require(t.SetpointMode=="ZONE"?t.Target is null:t.Target.HasValue&&Range(t.Target,-20,60),"Setpoint/threshold must be explicitly declared (or use zone setpoint).");
            Require(Positive(t.Hysteresis)&&Positive(t.PBand)&&Positive(t.IntegralMinutes),"Nonpositive controller parameter.");
            Require(t.Algorithm=="ON_OFF"?t.PBand is null&&t.IntegralMinutes is null:t.Hysteresis is null&&(t.Algorithm=="PI"||t.IntegralMinutes is null),"Inactive control parameter must be cleared.");
            Require(!t.DewPointProtection||RadiantCooling(t),"Dew-point option applies to radiant cooling.");
        }
        return new(g.Circuits!.Select(c=>c with {SupplyCurve=c.SupplyCurve is {Length:>0}?TemperatureCurveAuthoring.Validate(c.SupplyCurve,c.Service=="Heating"):null}).OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray(),g.Terminals!.OrderBy(t=>t.Id,StringComparer.Ordinal).ToArray());
    }
    public static string Save(Graph g,IEnumerable<string>? owners=null)=>JsonSerializer.Serialize(Validate(g,owners));
    public static Graph Read(string? json,IEnumerable<string>? owners=null)=>string.IsNullOrEmpty(json)?Graph.Empty:Validate(JsonSerializer.Deserialize<Graph>(json)??throw new FormatException("Invalid R7F2 registry"),owners);
    public static Graph Put(Graph g,Circuit c)=>Validate(g with {Circuits=g.Circuits.Where(x=>x.Id!=c.Id).Append(c).ToArray()});
    public static Graph Put(Graph g,Terminal t)=>Validate(g with {Terminals=g.Terminals.Where(x=>x.Id!=t.Id).Append(t).ToArray()});
    public static Graph RemoveCircuit(Graph g,string id){Require(!g.Terminals.Any(t=>t.CircuitId==id),"Disconnect all terminals before removing this circuit.");return Validate(g with {Circuits=g.Circuits.Where(c=>c.Id!=id).ToArray()});}
    public static Graph RemoveTerminal(Graph g,string id)=>Validate(g with {Terminals=g.Terminals.Where(t=>t.Id!=id).ToArray()});
    public static Terminal NewTerminal(string set,string service,string tech)=>new(NewId("EM"),set,service,tech,DewPointProtection:service=="Cooling"&&tech is "COOLING_CEILING" or "ACTIVATED_SLAB");
    public static Projection Resolve(Graph g,IEnumerable<ZoneOwner> zoneOwners){
        g=Validate(g);var owners=zoneOwners.ToArray();Require(owners.All(o=>!string.IsNullOrWhiteSpace(o.ZoneId)&&o.Service is "Heating" or "Cooling"),"Invalid zone/service binding.");
        Require(owners.GroupBy(o=>(o.ZoneId,o.Service)).All(x=>x.Count()==1),"Ambiguous zone/service owner.");
        var instances=new List<Instance>();var issues=new List<string>();
        foreach(var t in g.Terminals){var zones=owners.Where(o=>o.Service==t.Service&&o.SetId==t.SetId).Select(o=>o.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(zones.Length==0)issues.Add(t.Id+": no effective zones for this service.");
            if(Hydronic(t.Technology)&&t.CircuitId is null)issues.Add(t.Id+": circuit not connected.");
            if(t.RatedWattsPerZone is null)issues.Add(t.Id+": rated watts per zone not declared.");
            if(Hydronic(t.Technology)&&(t.RefSupply is null||t.RefReturn is null||t.RefRoom is null))issues.Add(t.Id+": rated reference temperatures incomplete.");
            if(t.Technology=="RADIATOR"&&t.Exponent is null)issues.Add(t.Id+": radiator exponent not declared.");
            if(t.ConvectiveFraction is null)issues.Add(t.Id+": convective fraction not declared.");
            if(t.Algorithm=="ON_OFF"&&t.Hysteresis is null||(t.Algorithm is "P" or "PI")&&t.PBand is null||t.Algorithm=="PI"&&t.IntegralMinutes is null)issues.Add(t.Id+": control parameters incomplete.");
            if(RadiantCooling(t)&&!t.DewPointProtection)issues.Add(t.Id+": dew-point protection missing.");
            foreach(var zone in zones)instances.Add(new(t.Id+"/"+Uri.EscapeDataString(zone),zone,t));
        }
        return new(instances.ToArray(),issues.ToArray());
    }
    public static string Number(double? x)=>x?.ToString("R",CultureInfo.InvariantCulture)??"Not declared";
}
