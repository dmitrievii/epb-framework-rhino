using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One component-wide ownership projection of the draft registries. Never a numerical source.</summary>
public static class EquipmentAdmission
{
    public sealed record SetPlant(string SetId, PhysicalGenerationPlant Plant);
    public sealed record Curve(string SetId,string Service,TemperatureCurveAuthoring.Point[] Points);
    public sealed record Setting(string SetId,string Key,string Value);
    public sealed record Equipment(string Id,string Kind,string Owner,int Services);
    public sealed record Connection(string OwnerId,string TargetId,string Role,int Services,bool Resolved);
    public sealed record Snapshot(Equipment[] Equipment,string[] Issues,string Fingerprint,bool HasDraft,bool AcceptedOnlyAcknowledged,Setting[] UnexecutedSettings,SetPlant[] Plants,PhysicalStoragePlant? Storage,Curve[] Curves,Equipment[] AcceptedCircuitReferences,Connection[] Connections)
    {
        internal MultiEmitterAuthoring.Graph? AuthoredGraph {get;init;}
        internal MultiEmitterAuthoring.Projection? AuthoredProjection {get;init;}
        public CanonicalDraftReconciliation.Result? CanonicalDraft { get; init; }
        internal string? PhysicalPayloadFingerprint {get;init;}
        internal PreparedPlant? PreparedPlant {get;init;}
        public bool CanUseAcceptedCalculation=>!HasDraft||AcceptedOnlyAcknowledged;
        public string Status=>!HasDraft?"Accepted source path":AcceptedOnlyAcknowledged?"Accepted source only — draft excluded":"HOLD — review draft or explicitly run accepted source only";
        // Human-readable, deterministic and limited to the *active* inspection projection.
        // Inactive service scalar settings/terminals excluded upstream are not listed.
        public string[] ActiveDraftItems=>Equipment.Select(x=>$"{x.Kind} '{x.Id}' (owner: {x.Owner})")
            .Concat(Curves.Select(x=>$"{x.Service} supply curve (System Set: {x.SetId}; {x.Points.Length} points)"))
            .Concat(UnexecutedSettings.Select(x=>$"Unexecuted setting {x.Key} (System Set: {x.SetId})"))
            .ToArray();
        public string DraftExplanation(int limit=12)
        {
            var items=ActiveDraftItems;
            if(items.Length==0)return "No active draft item is recorded.";
            return string.Join("; ",items.Take(limit))+(items.Length>limit?$"; and {items.Length-limit} more (inspect Zone Manager > Calculation scope > Info)":"");
        }
    }
    public static Snapshot Inspect(MultiEmitterAuthoring.Graph graph,MultiEmitterAuthoring.Projection projection,
        IEnumerable<SetPlant> sourcePlants,PhysicalStoragePlant? storage,IEnumerable<Curve> sourceCurves,
        IEnumerable<Equipment> acceptedCircuits,string acceptedFingerprint,string? acknowledgement=null,IEnumerable<Setting>? sourceSettings=null)
    {
        var plants=sourcePlants.OrderBy(x=>x.SetId,StringComparer.Ordinal).ToArray();
        var curves=sourceCurves.OrderBy(x=>x.SetId,StringComparer.Ordinal).ThenBy(x=>x.Service,StringComparer.Ordinal).ToArray();
        var settings=(sourceSettings??Array.Empty<Setting>()).OrderBy(x=>x.SetId,StringComparer.Ordinal).ThenBy(x=>x.Key,StringComparer.Ordinal).ToArray();
        var accepted=acceptedCircuits.OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        var units=storage?.Units??Array.Empty<PhysicalStorageUnit>();
        int Mask(string service)=>service=="Heating"?1:2;
        var equipment=graph.Circuits.Select(c=>new Equipment(c.Id,"Draft circuit","Zone Manager",Mask(c.Service)))
            .Concat(graph.Terminals.Select(t=>new Equipment(t.Id,"Terminal template",t.SetId,Mask(t.Service))))
            .Concat(plants.SelectMany(p=>p.Plant.Generators.Select(g=>new Equipment(g.Id,"Generator",p.SetId,(int)g.Services))))
            .Concat(units.Select(u=>new Equipment(u.Id,"Storage","Zone Manager",(int)u.Services)))
            .OrderBy(e=>e.Id,StringComparer.Ordinal).ThenBy(e=>e.Owner,StringComparer.Ordinal).ToArray();
        var issues=new List<string>(projection.Issues);
        foreach(var group in equipment.Concat(accepted).GroupBy(e=>e.Id,StringComparer.Ordinal).Where(g=>g.Count()>1))
            issues.Add($"{group.Key}: equipment identity has multiple owners or kinds; no physical merge inferred.");
        var connections=new List<Connection>();
        void Link(string owner,string? target,string role,int services,params string[] kinds)
        {
            if(string.IsNullOrWhiteSpace(target))return;
            var matches=equipment.Concat(accepted).Where(e=>e.Id==target).ToArray();
            var resolved=matches.Length==1&&kinds.Contains(matches[0].Kind)&&(matches[0].Services&services)!=0;
            connections.Add(new(owner,target,role,services,resolved));
            if(!resolved)
                issues.Add($"{owner}: unresolved, ambiguous or service-incompatible link to {target}.");
        }
        foreach(var p in plants)foreach(var g in p.Plant.Generators)
        {
            foreach(var id in g.CircuitIds(GeneratorService.Heating))Link(g.Id,id,"Heating supply",1,"Draft circuit","Accepted circuit");
            foreach(var id in g.CircuitIds(GeneratorService.Cooling))Link(g.Id,id,"Cooling supply",2,"Draft circuit","Accepted circuit");
            Link(g.Id,g.DhwStorageId,"DHW supply",4,"Storage");
            Link(g.Id,g.SourceGeneratorId,"Booster source",1|4,"Generator");
        }
        foreach(var circuit in equipment.Concat(accepted).Where(x=>x.Kind is "Draft circuit" or "Accepted circuit"))
        foreach(var service in new[]{GeneratorService.Heating,GeneratorService.Cooling}.Where(x=>(circuit.Services&(int)x)!=0))
        {
            var connected=plants.SelectMany(p=>p.Plant.Generators.Where(g=>g.Enabled && g.CircuitIds(service).Contains(circuit.Id,StringComparer.Ordinal)).Select(g=>(p,g))).ToArray();
            if(connected.Length>1 && (connected.Select(x=>x.p.SetId).Distinct(StringComparer.Ordinal).Count()!=1 || connected[0].p.Plant.Arrangement==GeneratorArrangement.Independent))
                issues.Add($"R7H3: {circuit.Id} has several enabled {service} suppliers without a common coordinated plant policy.");
            foreach(var p in connected.Select(x=>x.p).Distinct().Where(p=>p.Plant.Arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel))
                if(!connected.Any(x=>x.p.SetId==p.SetId && x.g.Id==p.Plant.PrimaryGeneratorId) || !connected.Any(x=>x.p.SetId==p.SetId && x.g.Id!=p.Plant.PrimaryGeneratorId))
                    issues.Add($"R7H3: {circuit.Id} lacks an enabled primary or backup connection for bivalent plant {p.SetId}.");
        }
        foreach(var u in units)
        {
            foreach(var id in u.ChargingGeneratorIds??[])Link(u.Id,id,"Storage charging",(int)u.Services,"Generator");
            Link(u.Id,u.BoosterGeneratorId,"Storage booster",(int)u.Services,"Generator");
            Link(u.Id,u.ExchangePartnerStorageId,"Separate DHW inventory",4,"Storage");
            foreach(var id in u.DischargeCircuitIds??[])Link(u.Id,id,"Storage discharge",(int)u.Services,"Draft circuit","Accepted circuit");
        }
        foreach(var t in graph.Terminals)Link(t.Id,t.CircuitId,"Terminal supply",Mask(t.Service),"Draft circuit");
        foreach(var c in graph.Circuits)
            if(!plants.SelectMany(p=>p.Plant.Generators).Any(g=>g.Enabled&&g.CircuitIds(c.Service=="Heating"?GeneratorService.Heating:GeneratorService.Cooling).Contains(c.Id,StringComparer.Ordinal))&&
               !units.Any(u=>(u.DischargeCircuitIds??[]).Contains(c.Id,StringComparer.Ordinal)))
                issues.Add($"{c.Id}: no explicit upstream draft generator/storage connection; design temperature is not a heat source.");
        foreach(var u in units)
            if((u.ChargingGeneratorIds??[]).Length==0 && u.ExchangePartnerStorageId is null && !units.Any(x=>x.ExchangePartnerStorageId==u.Id) &&
               !plants.SelectMany(p=>p.Plant.Generators).Any(g=>g.DhwStorageId==u.Id))
                issues.Add($"{u.Id}: no explicit charging source in the draft registry.");
        var hasDraft=equipment.Length>0||curves.Length>0||settings.Length>0;
        var fingerprint=EawFingerprint.Of(new { Schema="R7H3", Graph=graph, Projection=projection, Plants=plants, Storage=storage, Curves=curves, Settings=settings, Accepted=accepted, AcceptedFingerprint=acceptedFingerprint });
        var snapshot=new Snapshot(equipment,issues.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),fingerprint,hasDraft,hasDraft&&fingerprint==acknowledgement,settings,plants,storage,curves,accepted,connections.OrderBy(x=>x.OwnerId,StringComparer.Ordinal).ThenBy(x=>x.Role,StringComparer.Ordinal).ThenBy(x=>x.TargetId,StringComparer.Ordinal).ToArray());
        var bound=snapshot with {AuthoredGraph=new(graph.Circuits.Select(c=>c with {SupplyCurve=c.SupplyCurve?.ToArray()}).ToArray(),graph.Terminals.ToArray()),AuthoredProjection=new(projection.Instances.ToArray(),projection.Issues.ToArray()),CanonicalDraft=hasDraft?CanonicalDraftReconciliation.Reconcile(graph,projection,snapshot):null};
        return bound with {PhysicalPayloadFingerprint=PhysicalFingerprint(bound)};
    }
    internal static string PhysicalFingerprint(Snapshot s)=>EawFingerprint.Of(new{s.Equipment,s.Plants,s.Storage,s.Curves,s.Connections,s.AuthoredGraph,s.AuthoredProjection,s.UnexecutedSettings,s.AcceptedCircuitReferences,s.Issues});
    /// <summary>Explicit research entry point. The canonical draft must exist and
    /// requested targets and supplier links must resolve in that same snapshot.
    /// Does not change Calculate admission or write an independent energy ledger.</summary>
    public static BuildingHour DispatchDraft(Snapshot snapshot,double durationHours,double outdoorCelsius,
        IReadOnlyList<CircuitDemand> demands)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var phase=CoupledHourlyPerformance.Measure("plant_dispatch_admission");
        ArgumentNullException.ThrowIfNull(demands);
        if(snapshot.CanonicalDraft?.Model is null || snapshot.Issues.Length!=0 || snapshot.CanonicalDraft.Issues.Length!=0)
            throw new InvalidOperationException("R7H3B-ADMISSION: unresolved canonical draft; inspect topology diagnostics.");
        foreach(var d in demands)
        {
            var kind=d.StorageSupplierIds is not null||d.Service==GeneratorService.Dhw?"Storage":"Draft circuit";
            if(!(snapshot.PreparedPlant?.Target(d,kind)??(snapshot.Equipment.Count(e=>e.Id==d.Id && e.Kind==kind && (e.Services&(int)d.Service)!=0)==1)))
                throw new InvalidOperationException($"R7H3B-ADMISSION: {d.Id} is not an unambiguous draft target for {d.Service}.");
            var suppliers=snapshot.PreparedPlant is {} prepared?prepared.Registry.Groups.SelectMany(p=>prepared.Groups[p.Id].Suppliers(d)):snapshot.Plants.SelectMany(p=>p.Plant.Generators).Where(g=>BuildingDispatcher.Connected(g,d));
            foreach(var g in suppliers)
                if(!(snapshot.PreparedPlant?.Resolved(g,d)??snapshot.Connections.Any(c=>c.Resolved&&(c.Services&(int)d.Service)!=0 &&
                    (c.OwnerId==g.Id&&c.TargetId==d.Id || d.StorageSupplierIds is not null&&c.OwnerId==d.Id&&c.TargetId==g.Id&&c.Role=="Storage charging"))))
                    throw new InvalidOperationException($"R7H3B-ADMISSION: {g.Id} -> {d.Id} is not resolved.");
        }
        return snapshot.PreparedPlant is {} contract?BuildingDispatcher.StepPrepared(contract,durationHours,outdoorCelsius,demands):
            BuildingDispatcher.Step(new(snapshot.Plants.Select(p=>new BuildingPlantGroup(p.SetId,p.Plant,[])).ToArray()),durationHours,outdoorCelsius,demands);
    }

    public static void RequireAcceptedCalculation(EawZoneAssignmentPlan plan)
    {
        if(plan.EquipmentAdmissionSnapshot is {CanUseAcceptedCalculation:false} draft)
            throw new InvalidOperationException("EAW-R7F3-ADMISSION: Active unqualified draft configuration: " +
                draft.DraftExplanation(10) +
                ". In Zone Manager > Systems > Calculation scope select Run accepted source only (draft excluded), or remove the listed draft items. New physical-system calculation is not qualified.");
        if(plan.EquipmentAdmissionSnapshot is null && plan.MultiEmitterGraph is { } legacy && (legacy.Circuits.Length>0||legacy.Terminals.Length>0))
            throw new InvalidOperationException("EAW-R7F3-ADMISSION: Assignment Plan contains older unqualified R7F2 circuits/emitters without a current admission snapshot. Recompute Zone Manager with the latest GHA and reconnect its Assignment Plan output. The draft cannot be executed by accepted Calculate.");
    }
}
