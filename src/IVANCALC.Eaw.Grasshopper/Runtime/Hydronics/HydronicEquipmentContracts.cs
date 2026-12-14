using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using Auth=IVANCALC.Eaw.Grasshopper.Runtime.MultiEmitterAuthoring;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>One binding to existing authored objects and native graph IDs, not another equipment registry.
/// National service rows do not establish physical pump IDs or a one-to-one multi-emitter allocation.</summary>
public static class HydronicEquipmentContracts
{
    public sealed record CircuitBinding(Auth.Circuit Circuit, EawDistributionCircuit Node,
        Hydro.Circuit Passport, IReadOnlyList<Auth.Instance> Terminals);
    public sealed record NationalComparison(string ZoneId,string? EmitterId,string? CircuitId,
        bool Comparable,bool EmitterClassMatches,bool TemperaturesMatch,string Reason);

    private static void Need(bool condition,string message)
    { if(!condition)throw new InvalidOperationException("REF3C-HOLD: "+message); }
    private static EawTechnicalService Service(string value)=>value switch {
        "Heating"=>EawTechnicalService.SpaceHeating,"Cooling"=>EawTechnicalService.SpaceCooling,
        _=>throw new InvalidOperationException("REF3C-HOLD: Unknown service "+value)};
    private static bool Equal(double? a,double? b)=>a.HasValue&&b.HasValue&&Math.Abs(a.Value-b.Value)<1e-9;

    /// <summary>Bind the native equipment once before hourly materialization. Device IDs must
    /// not alias any other physical graph node, template, or terminal instance.</summary>
    public static IReadOnlyList<CircuitBinding> Bind(EawTechnicalSystemModel model,Auth.Graph graph,
        IReadOnlyList<Auth.Instance> instances,IReadOnlyList<Hydro.Circuit> passports)
    {
        var allIds=model.Emissions.Select(n=>n.Id).Concat(model.Circuits.Select(n=>n.Id))
            .Concat(model.GeneratorUnits.Select(n=>n.Id)).Concat(model.StorageUnits.Select(n=>n.Id))
            .Concat(model.Plants.Select(n=>n.Id)).ToArray();
        Need(allIds.All(id=>!string.IsNullOrWhiteSpace(id))&&allIds.Distinct(StringComparer.Ordinal).Count()==allIds.Length,"Ambiguous physical graph identities");
        var reserved=allIds.Concat(graph.Terminals.Select(t=>t.Id)).ToHashSet(StringComparer.Ordinal);
        Need(passports.Count==graph.Circuits.Length&&passports.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()==passports.Count,"Circuit passport coverage");
        Need(instances.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()==instances.Count&&model.Emissions.Count==instances.Count,"Terminal instance coverage");
        foreach(var t in instances)
        {
            Need(graph.Terminals.Count(x=>x==t.Definition)==1,"Stale emitter definition "+t.Id);
            var node=model.Emissions.SingleOrDefault(x=>x.Id==t.Id);
            Need(node is not null&&node.TechnologyId==t.Definition.Technology&&node.Services==Service(t.Definition.Service),"Emitter graph mismatch "+t.Id);
            Need(model.ZoneEmissionAssignments.Count(x=>x.EmissionId==t.Id&&x.ZoneId.Value==t.ZoneId&&x.Service==Service(t.Definition.Service))==1,"Emitter zone owner mismatch "+t.Id);
        }
        Need(model.Circuits.Count==graph.Circuits.Length,"Circuit graph coverage");
        var ports=model.Emissions.SelectMany(x=>x.Ports).Concat(model.Circuits.SelectMany(x=>x.Ports)).ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var result=new List<CircuitBinding>();
        foreach(var c in graph.Circuits)
        {
            var node=model.Circuits.SingleOrDefault(n=>n.Id==c.Id);
            Need(node is not null&&node.Services==Service(c.Service)&&node.Medium==EawTransferMedium.Water&&Equal(node.DesignSupplyTemperatureCelsius,c.Supply)&&Equal(node.DesignReturnTemperatureCelsius,c.Return),"Circuit graph mismatch "+c.Id);
            var passport=passports.SingleOrDefault(p=>p.Id==c.Id)??throw new InvalidOperationException("REF3C-HOLD: Missing circuit passport "+c.Id);
            var terminals=instances.Where(t=>t.Definition.CircuitId==c.Id).ToArray();
            foreach(var terminal in terminals)
                Need(model.Connections.Count(e=>ports.TryGetValue(e.FromPortId,out var from)&&ports.TryGetValue(e.ToPortId,out var to)&&from.OwnerId==c.Id&&to.OwnerId==terminal.Id&&e.Services==Service(c.Service))==1,"Missing or ambiguous circuit-to-emitter edge "+terminal.Id);
            if(passport.Distribution is {} d)
                foreach(var id in new[]{d.Supply.Id,d.Return.Id,d.Pump.Id})
                    Need(!string.IsNullOrWhiteSpace(id)&&reserved.Add(id),"Duplicate or conflicting pipe/pump identity "+id);
            result.Add(new(c,node!,passport,Array.AsReadOnly(terminals)));
        }
        Need(instances.All(t=>result.Any(c=>c.Terminals.Contains(t))),"Unowned hydronic terminal");
        return result.AsReadOnly();
    }

    /// <summary>Observational comparison: one national zone-service row cannot identify a unique
    /// installed object by zone alone. A match proves property agreement, not identity or admission.</summary>
    public static IReadOnlyList<NationalComparison> CompareNationalHeating(Auth.Graph graph,
        IReadOnlyList<Auth.Instance> instances,IReadOnlyList<H5056HeatingDhwDefinition> definitions)
    {
        var result=new List<NationalComparison>();
        var zones=instances.Where(i=>i.Definition.Service=="Heating").Select(i=>i.ZoneId)
            .Concat(definitions.Select(d=>d.ZoneId.Value)).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal);
        foreach(var zone in zones)
        {
            var ts=instances.Where(i=>i.ZoneId==zone&&i.Definition.Service=="Heating").ToArray();
            var ds=definitions.Where(d=>d.ZoneId.Value==zone).ToArray();
            if(ts.Length!=1||ds.Length!=1){result.Add(new(zone,null,null,false,false,false,"Requires one terminal and one national row; no implicit allocation"));continue;}
            var t=ts[0];var c=graph.Circuits.SingleOrDefault(c=>c.Id==t.Definition.CircuitId&&c.Service=="Heating");
            H5056EmitterType? kind=t.Definition.Technology switch {
                "RADIATOR"=>H5056EmitterType.RadiatorOrIndividualHeater,
                "FLOOR_HEATING" or "WALL_HEATING"=>H5056EmitterType.SurfaceHeating,
                "FAN_COIL"=>H5056EmitterType.FanCoil,_=>null};
            if(c is null||kind is null){result.Add(new(zone,t.Id,t.Definition.CircuitId,false,false,false,"No supported hydronic class/circuit"));continue;}
            try {
                var d=ds[0];var row=H5056ResolvedHeatingEquipment.Distribution(d);
                result.Add(new(zone,t.Id,c.Id,true,kind==row.EmitterType&&kind==H5056ResolvedHeatingEquipment.Emission(d).EmitterType,
                    Equal(c.Supply,row.DesignFlowTemperatureCelsius)&&Equal(c.Return,row.DesignReturnTemperatureCelsius),
                    "Property comparison only; national row has no physical pump ID or terminal allocation"));
            } catch(InvalidOperationException e){result.Add(new(zone,t.Id,c.Id,false,false,false,"National row unresolved: "+e.Message));}
            catch(ArgumentException e){result.Add(new(zone,t.Id,c.Id,false,false,false,"National row invalid: "+e.Message));}
        }
        return result.AsReadOnly();
    }
}
