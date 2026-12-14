using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using P=IVANCALC.Eaw.Grasshopper.Runtime.Generation.ProfileBoundaries;
using E=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring;
using System.Text.Json.Nodes;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Read-only projection of canonical air inventories. No inferred equipment or flow.
public static class AhuWorkspace
{
    public sealed record Connection(string ZoneId,string? AhuId);
    public sealed record Edge(string Id,string From,string To,string Kind);
    public sealed record Unit(string Id,string? Source,string[] Zones,string Status,Edge[] Edges);
    public sealed record View(Unit[] Units,Connection[] Connections,string[] Issues);
    public sealed record Inventory(string? Ahus,string? Networks,string? Co2,string? Profiles=null,string? Environment=null);
    public sealed record Section(string Kind,string Detail,string Editor);
    public sealed record SectionConnection(string AhuId,string Section,string TargetKind,string TargetId,string Editor);
    public sealed record PlantGroup(string Service,string GeneratorId,string[] AhuIds,bool Resolved);
    public static PlantGroup[] PlantGroups(Inventory inventory,IReadOnlyCollection<string> heating,IReadOnlyCollection<string> cooling)
        => SectionConnections(inventory).Where(x=>x.TargetKind is "Heating generator" or "Cooling generator")
        .GroupBy(x=>(x.TargetKind,x.TargetId)).OrderBy(g=>g.Key.TargetKind,StringComparer.Ordinal).ThenBy(g=>g.Key.TargetId,StringComparer.Ordinal)
        .Select(g=>new PlantGroup(g.Key.TargetKind,g.Key.TargetId,g.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            (g.Key.TargetKind=="Heating generator"?heating:cooling).Contains(g.Key.TargetId,StringComparer.Ordinal))).ToArray();
    // This only stages a common source pair; the existing Calculate admission remains authoritative.
    public static Inventory RebindCommonPlant(Inventory inventory,IReadOnlyCollection<string> zones,IReadOnlyCollection<string> heating,IReadOnlyCollection<string> cooling,string heatingId,string coolingId)
    {
        ValidateTopology(inventory,zones);
        if(string.IsNullOrWhiteSpace(heatingId)||string.IsNullOrWhiteSpace(coolingId)||heatingId==coolingId||!heating.Contains(heatingId,StringComparer.Ordinal)||!cooling.Contains(coolingId,StringComparer.Ordinal))
            throw new InvalidOperationException("Select distinct existing heating and cooling generators.");
        var owners=H.ParseZoneManager(inventory.Ahus);var profile=P.Parse(inventory.Profiles);
        var branches=AhuSourceRegistry.Resolve(profile,zones,owners);
        if(branches.Count<2)throw new InvalidOperationException("A complete paired multi-AHU source roster is required.");
        if(branches[0].Heating.GeneratorId==heatingId&&branches[0].Cooling.GeneratorId==coolingId)return inventory;
        var root=JsonNode.Parse(inventory.Profiles!)!.AsObject();
        foreach(var row in root["Air"]!.AsArray()){
            var sections=row!["ActiveSections"]!.AsObject();sections["Heating"]!["GeneratorId"]=heatingId;sections["Cooling"]!["GeneratorId"]=coolingId;
        }
        var next=inventory with{Profiles=root.ToJsonString()};
        _=AhuSourceRegistry.Resolve(P.Parse(next.Profiles),zones,owners);
        return next;
    }
    /// <summary>Stage a service connection for an explicit subset of existing physical AHUs.
    /// Only the selected GeneratorId fields may change; the paired hourly and monthly gates remain authoritative.</summary>
    public static Inventory RebindPlantGroup(Inventory inventory,IReadOnlyCollection<string> zones,
        IReadOnlyCollection<string> heating,IReadOnlyCollection<string> cooling,
        IReadOnlyCollection<string> ahuIds,bool heatingService,string generatorId)
    {
        ValidateTopology(inventory,zones);
        var owners=H.ParseZoneManager(inventory.Ahus);
        var branches=AhuSourceRegistry.ResolveTopology(P.Parse(inventory.Profiles),zones,owners);
        var selected=ahuIds.ToHashSet(StringComparer.Ordinal);
        if(selected.Count==0||selected.Count!=ahuIds.Count||!selected.IsSubsetOf(branches.Select(b=>b.AhuId))||
            string.IsNullOrWhiteSpace(generatorId)||!(heatingService?heating:cooling).Contains(generatorId,StringComparer.Ordinal))
            throw new InvalidOperationException("Select existing AHUs and a generator compatible with the selected service.");
        if(branches.Where(b=>selected.Contains(b.AhuId)).All(b=>(heatingService?b.Heating.GeneratorId:b.Cooling.GeneratorId)==generatorId))return inventory;
        var root=JsonNode.Parse(inventory.Profiles!)!.AsObject();
        foreach(var row in root["Air"]!.AsArray())
            if(selected.Contains(row!["AhuId"]!.GetValue<string>()))
                row["ActiveSections"]![heatingService?"Heating":"Cooling"]!["GeneratorId"]=generatorId;
        var next=inventory with{Profiles=root.ToJsonString()};
        _=AhuSourceRegistry.ResolveTopology(P.Parse(next.Profiles),zones,owners);
        return next;
    }
    // These are actual declared owner-to-source links. No air-node placement
    // or equivalence between the two independent source contracts is inferred.
    public static SectionConnection[] SectionConnections(Inventory inventory)
    {
        var links=new List<SectionConnection>();
        var profile=P.Parse(inventory.Profiles);
        foreach(var a in profile?.Air??[]){
            if(a.ActiveSections is not {} sections)continue;
            links.Add(new(a.AhuId,"Heating coil","Heating generator",sections.Heating.GeneratorId,"profile"));
            links.Add(new(a.AhuId,"Wet cooling coil","Cooling generator",sections.Cooling.GeneratorId,"profile"));
        }
        var env=E.Parse(inventory.Environment);
        foreach(var c in env?.Coils??[])
            links.Add(new(c.AhuId,c.Reheat?"Reheat coil":c.Service+" coil","Hydronic circuit",c.CircuitId,"equipment"));
        return links.OrderBy(c=>c.AhuId,StringComparer.Ordinal).ThenBy(c=>c.Section,StringComparer.Ordinal).ThenBy(c=>c.TargetKind,StringComparer.Ordinal).ToArray();
    }
    // These are declared section families, not a fabricated airflow sequence.
    public static Section[] Sections(Inventory inventory,string id)
    {
        var owner=H.ParseZoneManager(inventory.Ahus).Single(x=>x.Plant.AhuId==id);
        var air=P.Parse(inventory.Profiles)?.Air?.SingleOrDefault(x=>x.AhuId==id);
        var env=E.Parse(inventory.Environment);var result=new List<Section>();
        if(air is not null){
            result.Add(new("Heat recovery",$"Sensible {air.SensibleRecoveryEfficiency:P0}; moisture {air.MoistureRecoveryEfficiency:P0}","profile"));
            if(air.GroundHeatExchanger is {} g)result.Add(new("Ground exchanger",$"UA {g.UaWattsPerK} W/K","profile"));
            if(air.ActiveSections is {} a){result.Add(new("Heating coil",$"{a.Heating.GeneratorId} · {a.Heating.MaximumKw} kW","profile"));result.Add(new("Wet cooling coil",$"{a.Cooling.GeneratorId} · {a.Cooling.MaximumKw} kW","profile"));}
            if(air.NightPath is not null)result.Add(new("Night ventilation","Declared bypass path","profile"));
            result.Add(new("Air control",air.VavCalendar is not null?"VAV calendar":air.CommonCavCalendar is not null?"CAV calendar":"Source-defined","profile"));
        }
        if(env is not null){foreach(var c in env.Coils.Where(x=>x.AhuId==id))result.Add(new(c.Reheat?"Reheat coil":c.Service+" coil",$"{c.CircuitId} · {c.MaximumKw} kW","equipment"));foreach(var h in env.Humidifiers.Where(x=>x.AhuId==id))result.Add(new(h.Evaporative?"Evaporative humidifier":"Steam humidifier",$"{h.MaximumElectricKw} kW electrical limit","equipment"));}
        if(owner.Plant.PredictiveFrost is not null)result.Add(new("Frost protection","Predictive frost passport","owner"));
        return result.ToArray();
    }
    // Replace exactly one existing owner row; creation of a complete roster is a separate staged operation.
    public static string ReplaceProfile(string? text,string id,JsonObject replacement)
    {
        var root=JsonNode.Parse(text??"{}")!.AsObject();var rows=root["Air"] as JsonArray??throw new InvalidOperationException("Author the complete air source roster first.");
        if(replacement["AhuId"]?.GetValue<string>()!=id)throw new InvalidOperationException("Physical AHU identity cannot be changed in a section editor.");
        var indices=Enumerable.Range(0,rows.Count).Where(i=>rows[i]?["AhuId"]?.GetValue<string>()==id).ToArray();
        if(indices.Length!=1)throw new InvalidOperationException("Select one existing AHU source row.");
        rows[indices[0]]=replacement.DeepClone();var next=root.ToJsonString();_=P.Parse(next);return next;
    }
    // A selected equipment editor can change its own physical row only.
    public static string ReplacePhysicalRow(string? text,string id,string replacement)
    {
        var rows=(text??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var incoming=H.ParseZoneManager(replacement);
        if(incoming.Count!=1||incoming[0].Plant.AhuId!=id)throw new InvalidOperationException("Selected AHU identity cannot be changed.");
        var matches=Enumerable.Range(0,rows.Length).Where(i=>rows[i].Split('|')[0].Trim()==id).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException("Select one existing physical AHU.");
        var old=H.ParseZoneManager(rows[matches[0]]).Single().Plant;
        if(!old.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(incoming[0].Plant.ZoneIds)||old.EquipmentSource!=incoming[0].Plant.EquipmentSource)
            throw new InvalidOperationException("Use the connection or inventory editor for topology and equipment identity changes.");
        rows[matches[0]]=replacement.Trim();var next=string.Join(";",rows);_=H.ParseZoneManager(next);return next;
    }
    // Explicit permutation of existing terminal assignments. The caller chooses
    // every old-zone -> new-zone mapping. Never infer duct dimensions, branch
    // creation, flow coefficients, source passports or calendar assignments.
    public static Inventory ReassignTerminals(Inventory inventory,IReadOnlyCollection<string> zones,IReadOnlyDictionary<string,string> mapping)
    {
        ValidateTopology(inventory,zones);
        var owners=H.ParseZoneManager(inventory.Ahus);
        var served=owners.SelectMany(x=>x.Plant.ZoneIds).ToHashSet(StringComparer.Ordinal);
        if(!served.SetEquals(mapping.Keys)||!served.SetEquals(mapping.Values)||mapping.Values.Distinct(StringComparer.Ordinal).Count()!=served.Count)
            throw new InvalidOperationException("Assign each existing served zone exactly once. Adding/removing terminals requires the physical network editor.");
        if(mapping.All(x=>x.Key==x.Value))return inventory;
        var rows=inventory.Ahus!.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        for(int i=0;i<rows.Length;i++){
            var fields=rows[i].Split('|');var old=fields[2].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            if(old.All(z=>mapping[z]==z))continue;
            fields[2]=string.Join(",",old.Select(z=>mapping[z]));rows[i]=string.Join("|",fields);
        }
        string? network=inventory.Networks;
        if(!string.IsNullOrWhiteSpace(network)){
            var root=JsonNode.Parse(network)!;
            var graphs=root is JsonArray a?a.Select(x=>x!.AsObject()):new[]{root.AsObject()};
            string Key(JsonObject obj,string name)=>obj.Select(k=>k.Key).Single(k=>string.Equals(k,name,StringComparison.OrdinalIgnoreCase));
            var parsed=J.ParseZoneManagerInventory(network);
            foreach(var graph in graphs){
                var owner=parsed.Single(x=>x.AhuId==graph[Key(graph,"AhuId")]!.GetValue<string>());
                var terminals=owner.Nodes.Where(n=>n.Kind==J.NodeKind.Zone).ToDictionary(n=>n.Id,StringComparer.Ordinal);
                foreach(var item in graph[Key(graph,"Nodes")]!.AsArray()){
                    var node=item!.AsObject();if(!terminals.TryGetValue(node[Key(node,"Id")]!.GetValue<string>(),out var terminal))continue;
                    var zone=terminal.ZoneId!;var target=mapping[zone];if(target!=zone)node[Key(node,"ZoneId")]=target;
                }
            }
            network=root.ToJsonString();
        }
        var next=inventory with{Ahus=string.Join(";",rows),Networks=network};ValidateTopology(next,zones);return next;
    }
    // Explicit graph authoring supplies every new physical path and coefficient.
    public static Inventory BindEditedNetworks(Inventory inventory,string? editedNetworks,IReadOnlyCollection<string> zones)
    {
        var owners=H.ParseZoneManager(inventory.Ahus);
        var before=J.ParseZoneManagerInventory(inventory.Networks);
        var after=J.ParseZoneManagerInventory(editedNetworks);
        var known=zones.ToHashSet(StringComparer.Ordinal);
        if(before.Any(g=>!after.Any(n=>n.AhuId==g.AhuId)))
            throw new InvalidOperationException("Use explicit AHU retirement or network removal before removing an entire graph.");
        foreach(var g in after){
            var owner=owners.SingleOrDefault(a=>a.Plant.AhuId==g.AhuId)?.Plant;
            if(owner is null||owner.EquipmentSource!=g.EquipmentSource)
                throw new InvalidOperationException("Graph requires an existing matching physical AHU: "+g.AhuId);
            if(g.Nodes.Where(n=>n.Kind==J.NodeKind.Zone).Any(n=>!known.Contains(n.ZoneId!)))
                throw new InvalidOperationException("Unknown building zone in edited graph: "+g.AhuId);
        }
        var rows=(inventory.Ahus??"").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        bool changed=false;
        for(int i=0;i<rows.Length;i++){
            var fields=rows[i].Split('|');var id=fields[0].Trim();
            var g=after.SingleOrDefault(n=>n.AhuId==id);if(g is null)continue;
            var served=g.Nodes.Where(n=>n.Kind==J.NodeKind.Zone).Select(n=>n.ZoneId!).ToArray();
            var old=owners.Single(a=>a.Plant.AhuId==id).Plant.ZoneIds;
            if(old.ToHashSet(StringComparer.Ordinal).SetEquals(served))continue;
            fields[2]=string.Join(",",served);rows[i]=string.Join("|",fields);changed=true;
        }
        var next=inventory with{Ahus=changed?string.Join(";",rows):inventory.Ahus,Networks=editedNetworks};
        ValidateTopology(next,zones);return next;
    }
    // Incomplete unconnected AHU drafts are allowed, but a declared graph must
    // match its physical owner. The existing hourly gate still checks readiness.
    public static void ValidateTopology(Inventory inventory,IReadOnlyCollection<string> zones)
    {
        var ahus=H.ParseZoneManager(inventory.Ahus);var networks=J.ParseZoneManagerInventory(inventory.Networks);var co2=C.ParseZoneManagerZones(inventory.Co2);
        var known=zones.ToHashSet(StringComparer.Ordinal);
        if(ahus.Any(a=>a.Plant.ZoneIds.Any(z=>!known.Contains(z)))||co2.Any(c=>!known.Contains(c.ZoneId)))throw new InvalidOperationException("Unknown building zone in air inventory.");
        foreach(var n in networks)
        {
            var p=ahus.SingleOrDefault(a=>a.Plant.AhuId==n.AhuId)?.Plant;
            if(p is null||p.EquipmentSource!=n.EquipmentSource||!p.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(n.Nodes.Where(x=>x.Kind==J.NodeKind.Zone).Select(x=>x.ZoneId!)))throw new InvalidOperationException("Pressure graph must match its AHU equipment source and served zones: "+n.AhuId);
        }
    }
    public static View Read(string? ahuText,string? networkText,string? co2Text,IReadOnlyCollection<string> zones)
    {
        var ahus=H.ParseZoneManager(ahuText);var networks=J.ParseZoneManagerInventory(networkText);var co2=C.ParseZoneManagerZones(co2Text);
        var units=ahus.Select(a=>a.Plant.AhuId).Concat(networks.Select(n=>n.AhuId)).Distinct(StringComparer.Ordinal).Select(id=>{
            var p=ahus.SingleOrDefault(a=>a.Plant.AhuId==id)?.Plant;var n=networks.SingleOrDefault(x=>x.AhuId==id);
            string[] nz=n?.Nodes.Where(x=>x.Kind==J.NodeKind.Zone).Select(x=>x.ZoneId!).ToArray()??[];
            string status=p is null?"Orphan graph":n is null?"Pressure graph not declared":p.EquipmentSource!=n.EquipmentSource||!p.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(nz)?"Connection mismatch":"Graph linked";
            string Label(string node){var item=n!.Nodes.Single(x=>x.Id==node);return item.Kind==J.NodeKind.Zone?node+" [zone: "+item.ZoneId+"]":node;}
            var edges=n is null?Array.Empty<Edge>():n.Ducts.Select(d=>new Edge(d.Id,Label(d.From),Label(d.To),d.Kind.ToString())).Concat(n.Fans.Select(f=>new Edge(f.Id,Label(f.From),Label(f.To),"Fan / "+f.Mode))).ToArray();
            return new Unit(id,p?.EquipmentSource??n?.EquipmentSource,p?.ZoneIds.ToArray()??nz,status,edges);
        }).ToArray();
        var connections=zones.Distinct(StringComparer.Ordinal).Select(z=>new Connection(z,ahus.SingleOrDefault(a=>a.Plant.ZoneIds.Contains(z,StringComparer.Ordinal))?.Plant.AhuId)).ToArray();
        return new View(units,connections,J.InspectZoneManagerInventory(ahus,networks,co2,zones).ToArray());
    }
}
