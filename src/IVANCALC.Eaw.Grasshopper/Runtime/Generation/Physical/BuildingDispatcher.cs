namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

// Explicit generation-side thermal demand. DHW IDs denote storage charging targets.
// Priority is ascending within each plant service; ties use ordinal physical ID.
public sealed record CircuitDemand(string Id,GeneratorService Service,double DemandKw,double SinkCelsius,int Priority=0)
{
    internal string[]? StorageSupplierIds { get; init; }
}
public sealed record GeneratorDelivery(string GeneratorId,double DeliveredKwh,double CapacityFraction);
public sealed record CircuitDelivery(string Id,GeneratorService Service,double DemandKwh,double UnmetKwh,
    IReadOnlyList<GeneratorDelivery> Generators);
public sealed record BuildingPlantDispatchHour(string PlantId,GeneratorHourResult Generation);
public sealed record OperatingPoint(string GeneratorId,GeneratorService Service,double OutletCelsius,double SourceCelsius,double DeliveredKwh,double CapacityFraction,double AvailableCapacityKw);
public sealed record BuildingHour(IReadOnlyList<BuildingPlantDispatchHour> Plants,IReadOnlyList<CircuitDelivery> Circuits)
{
    public IReadOnlyList<OperatingPoint> OperatingPoints {get;init;}=[];
}

/// <summary>Opt-in generation-side dispatch for an entire building registry. No independent
/// production ledger, storage-state or hydraulic solver. Demand is supplied by the caller.</summary>
public static class BuildingDispatcher
{
    internal static bool Connected(PhysicalGenerator g,CircuitDemand d)=>g.Enabled && g.Services.HasFlag(d.Service) &&
        (d.StorageSupplierIds is { } ids ? ids.Contains(g.Id,StringComparer.Ordinal) :
        d.Service==GeneratorService.Dhw?g.DhwStorageId==d.Id:g.CircuitIds(d.Service).Contains(d.Id,StringComparer.Ordinal));

    public static BuildingHour Step(BuildingGenerationRegistry registry,double durationHours,double outdoorCelsius,
        IReadOnlyList<CircuitDemand> demands)=>StepCore(registry,durationHours,outdoorCelsius,demands,null);
    internal static BuildingHour StepPrepared(PreparedPlant prepared,double durationHours,double outdoorCelsius,IReadOnlyList<CircuitDemand> demands)
        =>StepCore(prepared.Registry,durationHours,outdoorCelsius,demands,prepared);
    private static BuildingHour StepCore(BuildingGenerationRegistry registry,double durationHours,double outdoorCelsius,
        IReadOnlyList<CircuitDemand> demands,PreparedPlant? prepared)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_building_dispatch");
        if(prepared is null)BuildingGenerationRegistry.Validate(registry);
        PhysicalGenerator[] ConnectedUnits(BuildingPlantGroup p,CircuitDemand d)=>prepared is null?p.Plant.Generators.Where(g=>Connected(g,d)).ToArray():prepared.Groups[p.Id].Suppliers(d);
        ArgumentNullException.ThrowIfNull(demands);
        GenerationPlantValidator.Require(double.IsFinite(durationHours)&&durationHours>0&&double.IsFinite(outdoorCelsius),"R7H3B-02","Invalid hour");
        var requests=demands.ToArray();
        GenerationPlantValidator.Require(requests.All(d=>!string.IsNullOrWhiteSpace(d.Id)&&
            d.Service is GeneratorService.Heating or GeneratorService.Cooling or GeneratorService.Dhw &&
            double.IsFinite(d.DemandKw)&&d.DemandKw>=0&&double.IsFinite(d.SinkCelsius)&&double.IsFinite(d.DemandKw*durationHours)) &&
            requests.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()==requests.Length,"R7H3B-03","Invalid or duplicate target request");
        var deliveries=new List<CircuitDelivery>();
        var hours=new List<BuildingPlantDispatchHour>();
        var assigned=registry.Groups.ToDictionary(g=>g.Id,g=>new List<CircuitDemand>(),StringComparer.Ordinal);
        foreach(var d in requests)
        {
            var owners=registry.Groups.Where(p=>prepared is null?p.Plant.Generators.Any(g=>Connected(g,d)):ConnectedUnits(p,d).Length!=0).ToArray();
            GenerationPlantValidator.Require(owners.Length<=1,"R7H3B-04",$"{d.Id}: multiple plant responsibilities");
            if(owners.Length==0){deliveries.Add(new(d.Id,d.Service,d.DemandKw*durationHours,d.DemandKw*durationHours,[]));continue;}
            var owner=owners[0];var suppliers=ConnectedUnits(owner,d);
            GenerationPlantValidator.Require(suppliers.Length==1||owner.Plant.Arrangement!=GeneratorArrangement.Independent,"R7H3B-05",$"{d.Id}: independent suppliers overlap");
            if(owner.Plant.Arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel)
                GenerationPlantValidator.Require(suppliers.Any(g=>g.Id==owner.Plant.PrimaryGeneratorId)&&suppliers.Any(g=>g.Id!=owner.Plant.PrimaryGeneratorId),"R7H3B-06",$"{d.Id}: incomplete bivalent connection");
            assigned[owner.Id].Add(d);
        }
        foreach(var group in registry.Groups.OrderBy(g=>g.Id,StringComparer.Ordinal))
        {
            var local=assigned[group.Id];
            // Joint modulation is qualified for identical service, outlet and supplier set.
            // Aggregate before dispatch, then distribute the physical delivery by circuit priority.
            var batches=new List<CircuitDemand[]>();
            foreach(var idle in local.Where(d=>d.DemandKw==0))deliveries.Add(new(idle.Id,idle.Service,0,0,[]));
            var sorted=local.Where(d=>d.DemandKw>0).OrderBy(d=>Array.IndexOf(group.Plant.Priority,d.Service)).ThenBy(d=>d.Priority).ThenBy(d=>d.Id,StringComparer.Ordinal).ToArray();
            IEnumerable<string> Suppliers(CircuitDemand d)=>ConnectedUnits(group,d).Select(g=>g.Id).OrderBy(x=>x,StringComparer.Ordinal);
            static bool HasModulation(GeneratorPerformance? p)=>p?.PartLoadFactors is {Count:>0}||(p?.MinimumModulationFraction??0)>0;
            bool Modulated(PhysicalGenerator g)=>HasModulation(g.HeatingPerformance)||HasModulation(g.CoolingPerformance);
            foreach(var d in sorted)
            {
                var previous=batches.LastOrDefault();
                if(d.DemandKw>0&&previous is not null&&previous[0].DemandKw>0&&previous[0].Service==d.Service&&previous[0].SinkCelsius==d.SinkCelsius&&Suppliers(previous[0]).SequenceEqual(Suppliers(d),StringComparer.Ordinal)&&group.Plant.Generators.Any(g=>Connected(g,d)&&Modulated(g)))
                    batches[^1]=previous.Append(d).ToArray();
                else batches.Add([d]);
            }
            foreach(var g in group.Plant.Generators.Where(g=>g.Enabled))
            {
                var active=batches.Where(b=>b.Any(d=>d.DemandKw>0&&Connected(g,d))).ToArray();
                if(active.Length<=1)continue;
                GenerationPlantValidator.Require(!g.AllowsSimultaneousHeatingAndCooling,"R7H3B-07",$"{g.Id}: simultaneous recovery is outside qualification");
                GenerationPlantValidator.Require(!Modulated(g)|| (active.Count(b=>b[0].Service==GeneratorService.Cooling)<=1 && active.Count(b=>b[0].Service!=GeneratorService.Cooling)<=1),"R7H4C-01",$"{g.Id}: incompatible joint modulation operating points or supplier sets");
            }
            var aggregate=batches.Select(b=>b[0] with {DemandKw=b.Sum(d=>d.DemandKw)}).ToArray();
            var aggregated=new List<CircuitDelivery>();
            hours.Add(new(group.Id,GeneratorHourlyDispatcher.StepCircuits(group.Plant,durationHours,outdoorCelsius,aggregate,aggregated,prepared?.Groups[group.Id])));
            foreach(var batch in batches)
            {
                var result=aggregated.Single(d=>d.Id==batch[0].Id);
                var remaining=result.Generators.Select(g=>g.DeliveredKwh).ToArray();
                foreach(var d in batch)
                {
                    var left=d.DemandKw*durationHours;var rows=new List<GeneratorDelivery>();
                    for(var i=0;i<remaining.Length;i++)
                    {
                        var q=Math.Min(left,remaining[i]);if(q<=0)continue;
                        var g=result.Generators[i];rows.Add(new(g.GeneratorId,q,g.CapacityFraction*q/g.DeliveredKwh));
                        remaining[i]-=q;left-=q;
                    }
                    deliveries.Add(new(d.Id,d.Service,d.DemandKw*durationHours,Math.Max(0,left),rows.AsReadOnly()));
                }
            }
        }
        const double tol=1e-6;
        foreach(var d in deliveries)
            GenerationPlantValidator.Require(Math.Abs(d.DemandKwh-d.UnmetKwh-d.Generators.Sum(g=>g.DeliveredKwh))<=tol,"R7H3B-09",$"{d.Id}: demand closure");
        foreach(var unit in hours.SelectMany(h=>h.Generation.Units))
        {
            var fraction=deliveries.SelectMany(d=>d.Generators).Where(g=>g.GeneratorId==unit.Id).Sum(g=>g.CapacityFraction);
            GenerationPlantValidator.Require(double.IsFinite(fraction)&&fraction>=0&&fraction<=1+tol,"R7H3B-11",$"{unit.Id}: shared capacity fraction exceeded");
        }
        foreach(var unit in hours.SelectMany(h=>h.Generation.Units))
        foreach(var service in new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw})
        {
            var actual=deliveries.Where(d=>d.Service==service).SelectMany(d=>d.Generators).Where(g=>g.GeneratorId==unit.Id).Sum(g=>g.DeliveredKwh);
            var expected=service==GeneratorService.Heating?unit.HeatingKwh:service==GeneratorService.Cooling?unit.CoolingKwh:unit.DhwKwh;
            GenerationPlantValidator.Require(Math.Abs(actual-expected)<=tol,"R7H3B-10",$"{unit.Id}: circuit/unit closure");
        }
        var sinkById=requests.ToDictionary(d=>d.Id,d=>d.SinkCelsius,StringComparer.Ordinal);
        var points=deliveries.SelectMany(d=>d.Generators.Select(g=>(d,g)))
            .Where(x=>x.g.DeliveredKwh>0&&x.g.CapacityFraction>0)
            .GroupBy(x=>(x.g.GeneratorId,x.d.Service,Outlet:sinkById[x.d.Id]))
            .Select(g=>new OperatingPoint(g.Key.GeneratorId,g.Key.Service,g.Key.Outlet,outdoorCelsius,g.Sum(x=>x.g.DeliveredKwh),g.Sum(x=>x.g.CapacityFraction),g.Sum(x=>x.g.DeliveredKwh)/(durationHours*g.Sum(x=>x.g.CapacityFraction))))
            .OrderBy(x=>x.GeneratorId,StringComparer.Ordinal).ThenBy(x=>x.Service).ThenBy(x=>x.OutletCelsius).ToArray();
        return new(hours.AsReadOnly(),deliveries.OrderBy(d=>d.Id,StringComparer.Ordinal).ToList().AsReadOnly()){OperatingPoints=Array.AsReadOnly(points)};
    }
}
