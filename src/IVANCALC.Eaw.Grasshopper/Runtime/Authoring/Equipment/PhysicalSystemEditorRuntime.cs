using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class PhysicalSystemEditorRuntime
{
    public static EawPhysicalSystemEditorModel Resolve(EawTechnicalSystemProductionResolution canonical, EawH505xCompleteSystemAuthoringModel? h505x)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        var model=canonical.CanonicalModel;
        var portOwners=model.Emissions.SelectMany(x=>x.Ports.Select(p=>(PortId:p.Id,OwnerId:x.Id)))
            .Concat(model.Circuits.SelectMany(x=>x.Ports.Select(p=>(PortId:p.Id,OwnerId:x.Id))))
            .Concat(model.GeneratorUnits.SelectMany(x=>x.Ports.Select(p=>(PortId:p.Id,OwnerId:x.Id))))
            .Concat(model.StorageUnits.SelectMany(x=>x.Ports.Select(p=>(PortId:p.Id,OwnerId:x.Id))))
            .ToDictionary(x=>x.PortId,x=>x.OwnerId,StringComparer.Ordinal);
        var rawConnections=model.Connections.Select(c=>new EawPhysicalSystemEditorConnection(c.Id,
            portOwners.TryGetValue(c.FromPortId,out var f)?f:c.FromPortId,
            portOwners.TryGetValue(c.ToPortId,out var t)?t:c.ToPortId,c.Services,c.Id,c.SourceId)).ToList();
        foreach(var p in model.Plants)
        {
            foreach(var g in p.GeneratorUnitIds) rawConnections.Add(Link($"EDITOR:{p.Id}:GEN:{g}",g,p.Id,p.Services,p.SourceId));
            foreach(var c in p.CircuitIds) rawConnections.Add(Link($"EDITOR:{p.Id}:CIR:{c}",p.Id,c,p.Services,p.SourceId));
        }
        var links=rawConnections.GroupBy(x=>(x.FromNodeId,x.ToNodeId,x.Services)).Select(x=>x.First()).ToArray();
        var zoneByEmission=model.ZoneEmissionAssignments.GroupBy(x=>x.EmissionId).ToDictionary(x=>x.Key,x=>(IReadOnlyList<string>)x.Select(a=>a.ZoneId.Value).Distinct(StringComparer.Ordinal).OrderBy(z=>z,StringComparer.Ordinal).ToArray(),StringComparer.Ordinal);
        var bindings=(h505x?.CanonicalBindings??Array.Empty<EawH505xCanonicalAuthoringBinding>()).GroupBy(x=>x.CanonicalNodeId).ToDictionary(x=>x.Key,x=>(IReadOnlyList<string>)x.Select(v=>v.PayloadFingerprint).Distinct(StringComparer.Ordinal).ToArray(),StringComparer.Ordinal);
        IReadOnlyList<string> Empty=Array.Empty<string>();
        EawPhysicalSystemEditorNode Node(string id,EawPhysicalSystemEditorLayer layer,string tech,EawTechnicalService services,string medium,string quality,string source,IReadOnlyList<string>? zones=null)=>new(id,layer,tech,services,medium,quality,source,zones??Empty,links.Where(x=>x.ToNodeId==id).Select(x=>x.FromNodeId).Distinct().ToArray(),links.Where(x=>x.FromNodeId==id).Select(x=>x.ToNodeId).Distinct().ToArray(),bindings.TryGetValue(id,out var b)?b:Empty);
        var emissions=model.Emissions.Select(x=>Node(x.Id,EawPhysicalSystemEditorLayer.Emissions,x.TechnologyId,x.Services,x.SupplyMode.ToString(),"Zone terminal",x.SourceId,zoneByEmission.TryGetValue(x.Id,out var z)?z:Empty)).ToArray();
        var circuits=model.Circuits.Select(x=>Node(x.Id,EawPhysicalSystemEditorLayer.Circuits,x.TechnologyId,x.Services,x.Medium.ToString(),x.ThermalQuality.ToString(),x.SourceId)).ToArray();
        var plants=model.Plants.Select(x=>Node(x.Id,EawPhysicalSystemEditorLayer.Plants,x.TechnologyId,x.Services,"Assembly",x.DispatchPolicyId??"No dispatch",x.SourceId)).ToArray();
        var generators=model.GeneratorUnits.Select(x=>Node(x.Id,EawPhysicalSystemEditorLayer.Generators,x.TechnologyId,x.Services,string.Join(",",x.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Output).Select(p=>p.Medium).Distinct()),string.Join(",",x.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Output).Select(p=>p.ThermalQuality).Distinct()),x.SourceId)).ToArray();
        return new(EawPhysicalSystemEditorModel.CurrentSchemaVersion,emissions,circuits,plants,generators,links,"STAGE_G_ZONE_MANAGER_PHYSICAL_EDITOR");
    }
    private static EawPhysicalSystemEditorConnection Link(string id,string from,string to,EawTechnicalService services,string source)=>new(id,from,to,services,string.Empty,source);
}
