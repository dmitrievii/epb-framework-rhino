using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Design-capacity check on the existing physical owner graph. A nameplate check
/// is not a dispatch or seasonal performance calculation. No assumed ratings for maps,
/// alternative/serial arrangements, or unresolved capacities. Undersizing remains visible
/// rather than silently increasing the generator or overriding its physical limit.</summary>
public static class PlantCapacity
{
    public enum State { Sufficient, Undersized, Unresolved }
    public sealed record Receipt(string PlantId, string Service, double EmitterRatedWatts,
        double? GeneratorRatedWatts, State Status, string Detail);
    public static IReadOnlyList<Receipt> Evaluate(EquipmentAdmission.Snapshot snapshot,
        IReadOnlyList<BuildingEquipmentGraph.Terminal> terminals, IReadOnlyDictionary<string,string> plantByEquipment)
    {
        var result=new List<Receipt>();
        foreach(var group in terminals.GroupBy(t=>(Plant:plantByEquipment[t.CircuitId],t.Service))
            .OrderBy(x=>x.Key.Plant,StringComparer.Ordinal).ThenBy(x=>x.Key.Service,StringComparer.Ordinal))
        {
            var p=snapshot.Plants.Single(x=>"draft-plant/"+Uri.EscapeDataString(x.SetId)==group.Key.Plant).Plant;
            var service=group.Key.Service=="Heating"?GeneratorService.Heating:GeneratorService.Cooling;
            var units=p.Generators.Where(g=>g.Enabled&&g.Services.HasFlag(service)).ToArray();
            var terminalWatts=group.Sum(t=>t.RatedWatts);
            bool additive=p.Arrangement==GeneratorArrangement.ParallelStaged || (p.Arrangement==GeneratorArrangement.Independent&&units.Length==1);
            var performance=units.Select(g=>service==GeneratorService.Heating?g.HeatingPerformance:g.CoolingPerformance).ToArray();
            double? watts=additive&&units.Length>0&&performance.All(x=>x is {Method:GeneratorPerformanceMethod.Constant,ConstantCapacityKw:double v}&&double.IsFinite(v)&&v>=0)
                ? 1000*performance.Sum(x=>x!.ConstantCapacityKw!.Value):null;
            if(watts.HasValue&&!double.IsFinite(watts.Value))watts=null;
            var status=watts is null?State.Unresolved:watts.Value+1e-8>=terminalWatts?State.Sufficient:State.Undersized;
            result.Add(new(group.Key.Plant,group.Key.Service,terminalWatts,watts,status,
                status==State.Unresolved?"Explicit simultaneous design-point generator capacity is required; no rating inferred.":"Plant-wide service nameplate check; not a hydraulic, DHW, simultaneous service or statutory qualification."));
        }
        return result.AsReadOnly();
    }
}
