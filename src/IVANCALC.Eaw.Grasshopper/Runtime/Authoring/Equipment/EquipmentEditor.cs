using System.ComponentModel;
using IVANCALC.Eaw.Grasshopper.Goo;
using A=IVANCALC.Eaw.Grasshopper.Runtime.BuildingEquipmentAuthoring;
using G=IVANCALC.Eaw.Grasshopper.Runtime.PhysicalGraphExecution;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Projection and validated draft operations. Existing declarations remain the sole equipment authority.
internal static class EquipmentEditor
{
    internal static bool Applicable(object model,PropertyDescriptor property)
    {
        if(!property.IsBrowsable)return false;
        var k=property.Name;var v=property.GetValue(model);
        if(model is CoolingDraft c)
        {
            bool installed=c.SystemType!=CoolingDraft.Technology.NOT_INSTALLED;
            return k switch {
                nameof(c.NominalCapacityKilowatts)=>installed||v is not null,
                nameof(c.MonthlyRatedEer) or nameof(c.DxCompressorEer) or nameof(c.DxIndoorFanWatts)=>c.SystemType==CoolingDraft.Technology.AIR_COOLED_ROOM_COMPRESSION||v is not null,
                nameof(c.AbsorptionHeatCarrier) or nameof(c.AbsorptionDirectElectricEfficiency)=>c.SystemType==CoolingDraft.Technology.ABSORPTION_ACTIVATED_SLAB||v is not null,
                _=>true};
        }
        if(model is NormativeVentilationDraft a)
        {
            return k switch {
                nameof(a.DesignAirFlowCubicMetresPerHour)=>a.AirflowMode==NormativeVentilationDraft.AirflowModeChoice.CUSTOM||v is not null,
                nameof(a.HeatRecoveryTemperatureEfficiency)=>a.HeatRecoveryMode is NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE or NormativeVentilationDraft.HeatRecoveryModeChoice.HEAT_AND_MOISTURE||v is not null,
                nameof(a.HeatRecoveryMoistureEfficiency)=>a.HeatRecoveryMode==NormativeVentilationDraft.HeatRecoveryModeChoice.HEAT_AND_MOISTURE||v is not null,
                nameof(a.SupplySpecificFanPower) or nameof(a.ExtractSpecificFanPower)=>a.FanDefinitionMode==NormativeVentilationDraft.FanDefinitionModeChoice.CUSTOM_SFP||v is not null,
                nameof(a.SupplyPressureRisePascal) or nameof(a.ExtractPressureRisePascal) or nameof(a.SupplyFanEfficiency) or nameof(a.ExtractFanEfficiency)=>a.FanDefinitionMode==NormativeVentilationDraft.FanDefinitionModeChoice.PRESSURE_EFFICIENCY||v is not null,
                _=>true};
        }
        if(model is RltBranchDraft b)return k==nameof(b.Installed)||b.Installed||v is not null;
        return true;
    }
    internal sealed class Properties(object model):CustomTypeDescriptor
    {
        public override PropertyDescriptorCollection GetProperties()=>GetProperties(null);
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)=>new(TypeDescriptor.GetProperties(model,attributes).Cast<PropertyDescriptor>().Where(p=>Applicable(model,p)).ToArray(),true);
        public override object GetPropertyOwner(PropertyDescriptor? pd)=>model;
    }
    internal static IReadOnlyList<string> ConnectionChoices(EawZoneAssignmentPlan plan,string text,string zone)
    {
        if(string.IsNullOrWhiteSpace(text)||!IndependentPlantAuthoring.IsContract(text))return Array.Empty<string>();
        var draft=plan with{IndependentMonthlyPlantGroups=IndependentPlantAuthoring.Parse(text)};
        return ZoneServiceAuthoring.SwapChoices(draft,zone).Where(other=>ZoneServiceAuthoring.CanSwap(text,zone,other)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    internal static string ExchangeConnections(EawZoneAssignmentPlan plan,string text,string first,string second)
    {
        if(!ConnectionChoices(plan,text,first).Contains(second,StringComparer.Ordinal))throw new InvalidOperationException("Select two compatible zones in distinct independent plants. Conditioned component hosts cannot be moved.");
        var next=ZoneServiceAuthoring.SwapConnections(text,first,second);
        _=G.DescribeSaved(plan,next);
        return next;
    }
    internal sealed record DeviceRow(string Id,string Name,string Technology,string Services,int ZoneCount);
    internal static bool InSection(string kind,string section)=>section switch{
        "Generation"=>kind=="Generator",
        "Distribution"=>kind is "DistributionCircuit" or "Distribution" or "Circuit" or "Pipe" or "Pump",
        "Storage"=>kind=="Storage",
        _=>false};
    // Stable device identities from the existing graph; no second registry or matching by rating.
    internal static IReadOnlyList<DeviceRow> Devices(G.Graph graph,string section)
    {
        var result=new List<DeviceRow>();var counts=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var n in graph.Nodes.Where(n=>InSection(n.Kind,section)))
        {
            var ordinal=counts.GetValueOrDefault(n.Kind)+1;counts[n.Kind]=ordinal;
            var links=graph.Links.Where(l=>l.NodeId==n.Id).ToArray();
            result.Add(new(n.Id,n.Kind+" "+ordinal,n.Technology,string.Join(", ",links.Select(l=>l.Service switch{"SpaceHeating"=>"Heating","SpaceCooling"=>"Cooling","DomesticHotWater"=>"DHW",_=>l.Service}).Distinct().OrderBy(x=>x,StringComparer.Ordinal)),links.Select(l=>l.ZoneId).Distinct(StringComparer.Ordinal).Count()));
        }
        return result.AsReadOnly();
    }
    internal static IReadOnlyList<G.ServiceLink> SectionConnections(G.Graph graph,string section)
    {
        var ids=Devices(graph,section).Select(x=>x.Id).ToHashSet(StringComparer.Ordinal);
        return graph.Links.Where(l=>ids.Contains(l.NodeId)).ToArray();
    }
    internal static string? SectionDeviceFor(A.Field field,G.Graph graph,string section)
    {
        var id=DeviceFor(field,graph);return id is not null&&graph.Nodes.Any(n=>n.Id==id&&InSection(n.Kind,section))?id:null;
    }
    internal static bool ZoneEmitterProperty(string service,string key,bool technical)
    {
        // Capacity belongs to the zone table. Distribution and generator properties never belong here.
        if(key==service+"Emission"||key==service+"EmitterSubtype"||service=="Heating"&&key is "HeatingControl" or "HeatingAccounting")return true;
        if(!technical)return false;
        return key.StartsWith(service+"Emitter",StringComparison.Ordinal)&&key is not ("HeatingEmitterPower" or "CoolingEmitterPower" or "HeatingEmitterCircuit" or "CoolingEmitterCircuit" or "HeatingEmitterSetpoint" or "CoolingEmitterSetpoint")||key.StartsWith(service+"En2",StringComparison.Ordinal)||key.StartsWith(service+"C4",StringComparison.Ordinal);
    }
    internal static string? DeviceFor(A.Field field,G.Graph graph)
    {
        // Only unambiguous exact path ancestry; never guess an owner from numeric properties.
        var candidates=graph.Nodes.Where(n=>n.Kind!="Plant"&&!string.IsNullOrEmpty(n.PropertyPath)&&(field.Path==n.PropertyPath||field.Path.StartsWith(n.PropertyPath+"/",StringComparison.Ordinal)))
            .OrderByDescending(n=>n.PropertyPath.Length).ToArray();
        return candidates.Length>0&&(candidates.Length==1||candidates[0].PropertyPath.Length>candidates[1].PropertyPath.Length)?candidates[0].Id:null;
    }
}
