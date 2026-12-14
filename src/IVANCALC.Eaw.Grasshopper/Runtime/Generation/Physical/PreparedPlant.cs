namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

/// <summary>Private per-calculation plant definitions and indexes. No trial state or results.
/// The snapshot is copied before preparation; no caller-owned mutable collections enter the index.
/// A runtime storage-ambient record copy retains this contract and the same plant arrays.
/// </summary>
internal sealed class PreparedPlant
{
    internal sealed class Group
    {
        internal readonly BuildingPlantGroup Definition;
        private readonly Dictionary<(GeneratorService,string),PhysicalGenerator[]> targets;
        private readonly Dictionary<GeneratorPerformance,GeneratorPerformanceEvaluator.Prepared> performance=new(ReferenceEqualityComparer.Instance);
        internal Group(BuildingPlantGroup group)
        {
            Definition=group;
            var pairs=new List<((GeneratorService,string) Key,PhysicalGenerator Unit)>();
            foreach(var g in group.Plant.Generators)
            {
                if((g.Services&(GeneratorService.Heating|GeneratorService.Dhw))!=0&&g.HeatingPerformance is {} h&&!performance.ContainsKey(h))performance.Add(h,new(h));
                if(g.Services.HasFlag(GeneratorService.Cooling)&&g.CoolingPerformance is {} c&&!performance.ContainsKey(c))performance.Add(c,new(c));
                if(!g.Enabled)continue;
                foreach(var service in new[]{GeneratorService.Heating,GeneratorService.Cooling})
                    if(g.Services.HasFlag(service))foreach(var id in g.CircuitIds(service))pairs.Add(((service,id),g));
                if(g.Services.HasFlag(GeneratorService.Dhw)&&g.DhwStorageId is {} dhw)pairs.Add(((GeneratorService.Dhw,dhw),g));
            }
            targets=pairs.GroupBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Select(y=>y.Unit).ToArray());
        }
        internal PhysicalGenerator[] Suppliers(CircuitDemand d)=>d.StorageSupplierIds is not null
            ?Definition.Plant.Generators.Where(g=>BuildingDispatcher.Connected(g,d)).ToArray()
            :targets.GetValueOrDefault((d.Service,d.Id))??[];
        internal GeneratorPerformanceEvaluator.Prepared Performance(GeneratorPerformance p)=>performance[p];
    }
    internal readonly BuildingGenerationRegistry Registry;
    internal readonly Dictionary<string,Group> Groups;
    private readonly Dictionary<string,EquipmentAdmission.Equipment[]> equipment;
    private readonly Dictionary<(string,string),EquipmentAdmission.Connection[]> connections;
    private PreparedPlant(EquipmentAdmission.Snapshot snapshot)
    {
        Registry=BuildingGenerationRegistry.Validate(new(snapshot.Plants.Select(p=>new BuildingPlantGroup(p.SetId,p.Plant,[])).ToArray()));
        foreach(var group in Registry.Groups)GeneratorTemplates.RequireQualified(group.Plant);
        Groups=Registry.Groups.ToDictionary(g=>g.Id,g=>new Group(g),StringComparer.Ordinal);
        equipment=snapshot.Equipment.GroupBy(x=>x.Id,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.ToArray(),StringComparer.Ordinal);
        connections=snapshot.Connections.GroupBy(x=>(x.OwnerId,x.TargetId)).ToDictionary(x=>x.Key,x=>x.ToArray());
    }
    internal bool Target(CircuitDemand d,string kind)=>equipment.TryGetValue(d.Id,out var rows)&&rows.Count(e=>e.Kind==kind&&(e.Services&(int)d.Service)!=0)==1;
    internal bool Resolved(PhysicalGenerator g,CircuitDemand d)
    {
        bool Has(string owner,string target,bool charging)=>connections.TryGetValue((owner,target),out var rows)&&rows.Any(c=>c.Resolved&&(c.Services&(int)d.Service)!=0&&(!charging||c.Role=="Storage charging"));
        return Has(g.Id,d.Id,false)||d.StorageSupplierIds is not null&&Has(d.Id,g.Id,true);
    }
    internal static EquipmentAdmission.Snapshot Bind(EquipmentAdmission.Snapshot snapshot)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_invariant_preparation");
        // Validate before copying so that invalid authored collections preserve public diagnostics.
        if(snapshot.CanonicalDraft?.Model is null||snapshot.Issues.Length!=0||snapshot.CanonicalDraft.Issues.Length!=0)
            throw new InvalidOperationException("R7H3B-ADMISSION: unresolved canonical draft; inspect topology diagnostics.");
        BuildingGenerationRegistry.Validate(new(snapshot.Plants.Select(p=>new BuildingPlantGroup(p.SetId,p.Plant,[])).ToArray()));
        GeneratorPerformance? Copy(GeneratorPerformance? p)=>p is null?null:p with {MapPoints=p.MapPoints is null?null:Array.AsReadOnly(p.MapPoints.ToArray()),PartLoadFactors=p.PartLoadFactors is null?null:Array.AsReadOnly(p.PartLoadFactors.ToArray())};
        PhysicalGenerator Unit(PhysicalGenerator g)=>g with {HeatingPerformance=Copy(g.HeatingPerformance),CoolingPerformance=Copy(g.CoolingPerformance),HeatingCircuitIds=g.HeatingCircuitIds?.ToArray(),CoolingCircuitIds=g.CoolingCircuitIds?.ToArray()};
        var frozen=snapshot with {Plants=snapshot.Plants.Select(p=>p with {Plant=p.Plant with {Generators=Array.AsReadOnly(p.Plant.Generators.Select(Unit).ToArray()),Priority=p.Plant.Priority.ToArray()}}).ToArray(),Equipment=snapshot.Equipment.ToArray(),Connections=snapshot.Connections.ToArray()};
        return frozen with {PreparedPlant=new(frozen)};
    }
}
