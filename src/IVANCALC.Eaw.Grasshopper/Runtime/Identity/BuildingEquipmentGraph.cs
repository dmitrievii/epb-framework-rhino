using System.Collections.ObjectModel;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
using Inputs=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Materializes the existing Zone Manager draft without inventing a second registry or hydraulic defaults.</summary>
public static class BuildingEquipmentGraph
{
    public sealed record Terminal(string Id,string ZoneId,string TemplateId,string Service,string CircuitId,double RatedWatts,double ConvectiveFraction,double Weight);
    public sealed record Graph(string Fingerprint,EawTechnicalSystemModel ResolvedModel,EawBuildingOwnershipView Ownership,IReadOnlyList<Terminal> Terminals,IReadOnlyDictionary<string,string> PlantByEquipment,IReadOnlyList<string> PendingSettings)
    {
        public IReadOnlyList<PlantCapacity.Receipt> PlantCapacity { get; init; } = Array.Empty<PlantCapacity.Receipt>();
    }
    public sealed record TerminalPhysics(string TemplateId,double AvailableFraction=1,double Duty=1,double? ExponentOverride=null,double? DewPointMargin=null);
    public sealed record StepPolicy(double Hours,IReadOnlyList<Inputs.CircuitBoundary> Circuits,IReadOnlyList<H5.Control> StorageControls,IReadOnlyList<H5.Ambient> StorageAmbient,H5.Execution Mode,IReadOnlyDictionary<string,double>? ZoneDewPoints=null,IReadOnlyList<StorageCoupler.DhwDraw>? Dhw=null);
    public sealed record Contracts(Graph Graph,IReadOnlyList<Iso52016HourlySolverInput> Zones,IReadOnlyList<IReadOnlyList<H5.Substep>> Schedules,IReadOnlyDictionary<string,double> Weights);
    private static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException("R7H6D3A-HOLD: "+msg);}
    private static string[] Sorted(IEnumerable<string> x)=>x.Distinct(StringComparer.Ordinal).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    private static IReadOnlyDictionary<string,T> Freeze<T>(IEnumerable<KeyValuePair<string,T>> x)=>new ReadOnlyDictionary<string,T>(x.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal));
    private static EquipmentAdmission.Snapshot Snapshot(EawZoneAssignmentPlan plan)
    {
        Require(!plan.IsPlaceholder&&!string.IsNullOrWhiteSpace(plan.ModelId),"Resolved model-bound Assignment Plan required");
        var s=plan.EquipmentAdmissionSnapshot??throw new InvalidOperationException("R7H6D3A-HOLD: missing admission");
        Require(s.HasDraft&&s.CanonicalDraft?.Model is not null&&s.Issues.Length==0&&s.CanonicalDraft.Issues.All(AllocationWarning)&&s.CanonicalDraft.BoundaryOrUnmappedLinks.Length==0&&s.AuthoredGraph is not null&&s.AuthoredProjection is not null,"Unresolved canonical draft");
        Require(s.PhysicalPayloadFingerprint is not null&&s.PhysicalPayloadFingerprint==EquipmentAdmission.PhysicalFingerprint(s),"Authoring payload changed; resolve Zone Manager again");
        var rebuilt=CanonicalDraftReconciliation.Reconcile(s.AuthoredGraph!,s.AuthoredProjection!,s);
        Require(rebuilt.Fingerprint==s.CanonicalDraft!.Fingerprint&&rebuilt.Issues.All(AllocationWarning)&&EawFingerprint.Of(rebuilt.Model)==EawFingerprint.Of(s.CanonicalDraft.Model),"Stale canonical reconciliation");return s;
    }
    private static bool AllocationWarning(string issue)=>issue.StartsWith("EAW-TS-041: ",StringComparison.Ordinal);
    internal static EquipmentAdmission.Snapshot Bind(EquipmentAdmission.Snapshot s,Graph g)=>s with {Fingerprint=g.Fingerprint,CanonicalDraft=s.CanonicalDraft! with {Model=g.ResolvedModel,Issues=[],Fingerprint=g.Fingerprint}};
    public static Graph Resolve(EawZoneAssignmentPlan plan,string modelId,bool ratedPowerAllocation=false,IReadOnlyDictionary<string,double>? explicitWeights=null,IReadOnlySet<string>? exclusiveCoilCircuits=null)
    {
        var s=Snapshot(plan);var m=s.CanonicalDraft!.Model!;var instances=s.AuthoredProjection!.Instances;
        Require(modelId==plan.ModelId,"Foreign building model");var zones=plan.Rows.Select(r=>r.ZoneId).ToArray();
        Require(zones.Length>0&&zones.All(z=>!string.IsNullOrWhiteSpace(z))&&Sorted(zones).Length==zones.Length&&instances.All(i=>zones.Contains(i.ZoneId)),"Invalid zone roster or foreign terminal");
        Require(plan.ZoneHvacLimits.Count==zones.Length&&zones.All(z=>plan.ZoneHvacLimits.TryGetValue(z,out var l)&&l.ZoneId==z),"Explicit zone service ownership required");
        foreach(var z in zones)foreach(var service in new[]{"Heating","Cooling"}){var l=plan.ZoneHvacLimits[z];var installed=service=="Heating"?l.HeatingInstalled:l.CoolingInstalled;Require(installed.HasValue&&installed.Value==instances.Any(i=>i.ZoneId==z&&i.Definition.Service==service),$"{z}/{service}: installed service and terminal coverage disagree");}
        var ports=m.Emissions.SelectMany(x=>x.Ports).Concat(m.Circuits.SelectMany(x=>x.Ports)).Concat(m.GeneratorUnits.SelectMany(x=>x.Ports)).Concat(m.StorageUnits.SelectMany(x=>x.Ports)).ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var edges=m.Connections.Select(c=>(From:ports[c.FromPortId].OwnerId,To:ports[c.ToPortId].OwnerId)).Distinct().ToArray();
        var owners=m.Plants.SelectMany(p=>p.GeneratorUnitIds.Select(g=>(g,p.Id))).ToDictionary(x=>x.g,x=>x.Id,StringComparer.Ordinal);
        var enabled=s.Plants.SelectMany(p=>p.Plant.Generators).Where(g=>g.Enabled).Select(g=>g.Id).ToHashSet(StringComparer.Ordinal);
        var membership=new Dictionary<string,string>(owners,StringComparer.Ordinal);
        foreach(var id in m.Circuits.Select(c=>c.Id).Concat(m.StorageUnits.Select(t=>t.Id)))
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);var queue=new Queue<string>();queue.Enqueue(id);
            while(queue.TryDequeue(out var node)){if(!seen.Add(node))continue;foreach(var e in edges.Where(e=>e.To==node))queue.Enqueue(e.From);}
            var upstream=seen.Where(owners.ContainsKey).ToArray();var groups=Sorted(upstream.Select(g=>owners[g]));
            Require(groups.Length==1&&upstream.Any(enabled.Contains),$"{id}: no unique enabled upstream plant");membership.Add(id,groups[0]);
        }
        var resolved=m with {Plants=m.Plants.Select(p=>p with {CircuitIds=Sorted(m.Circuits.Where(c=>membership[c.Id]==p.Id).Select(c=>c.Id)),StorageUnitIds=Sorted(m.StorageUnits.Where(t=>membership[t.Id]==p.Id).Select(t=>t.Id))}).ToArray()};
        _=InstalledEquipmentContracts.Bind(s,resolved);
        var topology=EawTechnicalSystemTopologyResolver.Resolve(resolved);var ownership=EawBuildingOwnershipProjection.Resolve(topology,plan.Rows.ToDictionary(r=>r.ZoneId,r=>r.BuildingId,StringComparer.Ordinal));
        Require(topology.IsTopologicallyResolved&&!ownership.HasOwnershipConflicts,"Incomplete canonical physical topology: "+string.Join("; ",topology.Findings.Select(f=>f.Message).Concat(ownership.Findings.Where(f=>f.IsError).Select(f=>f.Message))));
        var coils=exclusiveCoilCircuits??new HashSet<string>();Require(coils.All(id=>m.Circuits.Any(c=>c.Id==id)&&!instances.Any(i=>i.Definition.CircuitId==id)),"Nonexclusive coil circuit");Require(m.Circuits.All(c=>coils.Contains(c.Id)||instances.Any(i=>i.Definition.CircuitId==c.Id)),"Unconsumed circuit");
        var terminals=new List<Terminal>();if(explicitWeights is not null)Require(explicitWeights.Count==instances.Length&&instances.All(i=>explicitWeights.ContainsKey(i.Id)),"Exact allocation coverage required");
        foreach(var group in instances.GroupBy(i=>(i.ZoneId,i.Definition.Service)))
        {
            var items=group.OrderBy(i=>i.Id,StringComparer.Ordinal).ToArray();Require(items.All(i=>MultiEmitterAuthoring.Hydronic(i.Definition.Technology)&&i.Definition.CircuitId is not null&&i.Definition.RatedWattsPerZone is >0&&double.IsFinite(i.Definition.RatedWattsPerZone.Value)&&i.Definition.ConvectiveFraction is >=0 and <=1),"Incomplete hydronic terminal rating");
            Require(items.All(i=>i.Definition.ConvectiveFraction==items[0].Definition.ConvectiveFraction),"Different heat partitions in same zone/service unsupported");Require(items.Length==1||explicitWeights is not null||ratedPowerAllocation,"Multiple terminals require selected allocation policy");
            var total=items.Sum(i=>i.Definition.RatedWattsPerZone!.Value);Require(double.IsFinite(total),"Invalid total rating");double sum=0;
            foreach(var i in items){double w=explicitWeights is not null?explicitWeights[i.Id]:i.Definition.RatedWattsPerZone!.Value/total;Require(double.IsFinite(w)&&w>0,"Invalid terminal weight");sum+=w;terminals.Add(new(i.Id,i.ZoneId,i.Definition.Id,i.Definition.Service,i.Definition.CircuitId!,i.Definition.RatedWattsPerZone!.Value,i.Definition.ConvectiveFraction!.Value,w));}Require(Math.Abs(sum-1)<1e-10,"Weights must sum to one per zone/service");
        }
        resolved=resolved with {ZoneEmissionAssignments=resolved.ZoneEmissionAssignments.Select(a=>a with {AllocationMode=EawEmissionAllocationMode.Fraction,LoadFraction=terminals.Single(t=>t.Id==a.EmissionId).Weight}).ToArray()};
        Require(EawTechnicalSystemValidator.Validate(resolved).Findings.Count==0,"Resolved allocation failed canonical validation");
        var pending=s.UnexecutedSettings.Select(x=>x.SetId+":"+x.Key).ToArray();var fingerprint=EawFingerprint.Of(new{modelId,s.Fingerprint,s.Plants,s.Storage,s.AuthoredGraph,s.AuthoredProjection,Resolved=resolved,terminals,BuildingRoster=plan.Rows.OrderBy(r=>r.ZoneId,StringComparer.Ordinal).Select(r=>new{r.ZoneId,r.BuildingId}).ToArray(),Limits=zones.OrderBy(z=>z,StringComparer.Ordinal).Select(z=>plan.ZoneHvacLimits[z]).ToArray(),Coils=Sorted(coils),pending});
        return new(fingerprint,resolved,ownership,terminals.AsReadOnly(),Freeze(membership),Array.AsReadOnly(pending)) { PlantCapacity=PlantCapacity.Evaluate(s,terminals,membership) };
    }
    public static Contracts Materialize(EawZoneAssignmentPlan plan,string modelId,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<IReadOnlyList<StepPolicy>> calendar,double waterCapacity,IReadOnlyList<TerminalPhysics> physics,bool ratedPowerAllocation=false,IReadOnlyDictionary<string,double>? explicitWeights=null)
    {
        return MaterializeResolved(plan,Resolve(plan,modelId,ratedPowerAllocation,explicitWeights),zones,calendar,waterCapacity,physics);
    }
    internal static Contracts MaterializeResolved(EawZoneAssignmentPlan plan,Graph graph,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<IReadOnlyList<StepPolicy>> calendar,double waterCapacity,IReadOnlyList<TerminalPhysics> physics,IReadOnlySet<string>? exclusiveCoilCircuits=null)
    {
        var s=Bind(Snapshot(plan),graph);Require(graph.PendingSettings.Count==0,"Active unmaterialized settings: "+string.Join(", ",graph.PendingSettings));Require(double.IsFinite(waterCapacity)&&waterCapacity>0,"Explicit fluid heat capacity required");
        Require(zones.Count==plan.Rows.Count&&Sorted(zones.Select(z=>z.Zone.ZoneId)).SequenceEqual(Sorted(plan.Rows.Select(r=>r.ZoneId)))&&calendar.Count>0&&zones.All(z=>z.Boundary.Count==calendar.Count),"Thermal zone roster/calendar mismatch");
        var templates=Sorted(graph.Terminals.Select(t=>t.TemplateId));Require(physics.Count==templates.Length&&Sorted(physics.Select(t=>t.TemplateId)).SequenceEqual(templates)&&physics.All(t=>double.IsFinite(t.AvailableFraction)&&t.AvailableFraction>=0&&t.AvailableFraction<=1&&double.IsFinite(t.Duty)&&t.Duty>0&&t.Duty<=1),"Exactly one operating policy per template");
        var mz=zones.Select(z=>{var h=graph.Terminals.Where(t=>t.ZoneId==z.Zone.ZoneId&&t.Service=="Heating").ToArray();var c=graph.Terminals.Where(t=>t.ZoneId==z.Zone.ZoneId&&t.Service=="Cooling").ToArray();var l=plan.ZoneHvacLimits[z.Zone.ZoneId];double Cap(Terminal[] a,double existing,double? authored){Require(double.IsFinite(existing)&&existing>=0&&(authored is null||double.IsFinite(authored.Value)&&authored.Value>=0),"Invalid thermostat ceiling");return a.Length==0?0:Math.Min(existing,authored??existing);}return z with {Zone=z.Zone with {MaximumHeatingPowerWatts=Cap(h,z.Zone.MaximumHeatingPowerWatts,l.HeatingEmitterCapWatts),MaximumCoolingPowerWatts=Cap(c,z.Zone.MaximumCoolingPowerWatts,l.CoolingEmitterCapWatts),HeatingEmissionConvectiveFraction=h.FirstOrDefault()?.ConvectiveFraction??z.Zone.HeatingEmissionConvectiveFraction,CoolingEmissionConvectiveFraction=c.FirstOrDefault()?.ConvectiveFraction??z.Zone.CoolingEmissionConvectiveFraction}};}).ToArray();
        var initial=Freeze(mz.Select(z=>new KeyValuePair<string,double>(z.Zone.ZoneId,z.InitialStateTemperatureCelsius)));var schedules=new List<IReadOnlyList<H5.Substep>>();
        for(int hour=0;hour<calendar.Count;hour++)
        {
            var steps=calendar[hour];Require(steps.Count>0&&steps.All(p=>double.IsFinite(p.Hours)&&p.Hours>0)&&Math.Abs(steps.Sum(p=>p.Hours)-1)<1e-10,"Substeps must cover one hour");var outdoor=zones[0].Boundary.OutdoorAirTemperatureCelsius[hour];Require(double.IsFinite(outdoor)&&zones.All(z=>Math.Abs(z.Boundary.OutdoorAirTemperatureCelsius[hour]-outdoor)<1e-9),"Weather mismatch");var list=new List<H5.Substep>();
            foreach(var p in steps){var terminals=graph.Terminals.Select(t=>{var policy=physics.Single(x=>x.TemplateId==t.TemplateId);double? dew=p.ZoneDewPoints is not null&&p.ZoneDewPoints.TryGetValue(t.ZoneId,out var x)?x:null;return new Inputs.TerminalBoundary(t.Id,0,initial[t.ZoneId],p.Hours*policy.AvailableFraction,waterCapacity,policy.ExponentOverride,dew,policy.DewPointMargin,policy.Duty);}).ToArray();var tanks=s.Storage?.Units??[];Require(p.StorageControls.Count==tanks.Count&&Sorted(p.StorageControls.Select(x=>x.StorageId)).SequenceEqual(Sorted(tanks.Select(t=>t.Id)))&&p.StorageAmbient.Count==tanks.Count&&Sorted(p.StorageAmbient.Select(x=>x.StorageId)).SequenceEqual(Sorted(tanks.Select(t=>t.Id))),"Storage boundary coverage mismatch");_=Inputs.Materialize(s,p.Hours,outdoor,terminals,p.Circuits,exclusiveCoilCircuits);list.Add(new(p.Hours,outdoor,Array.AsReadOnly(terminals),p.Circuits.ToArray(),p.StorageControls.ToArray(),initial,p.StorageAmbient.ToArray(),p.Mode,p.Dhw));}schedules.Add(list.AsReadOnly());
        }
        return new(graph,Array.AsReadOnly(mz),schedules.AsReadOnly(),Freeze(graph.Terminals.Select(t=>new KeyValuePair<string,double>(t.Id,t.Weight))));
    }
    public static CoupledHourlySolver.Result Calculate(EawZoneAssignmentPlan plan,string modelId,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls,IReadOnlyList<IReadOnlyList<StepPolicy>> calendar,double waterCapacity,IReadOnlyList<TerminalPhysics> physics,IReadOnlyDictionary<string,double> storageFractions,bool ratedPowerAllocation=false,IReadOnlyDictionary<string,double>? explicitWeights=null)
    {var c=Materialize(plan,modelId,zones,calendar,waterCapacity,physics,ratedPowerAllocation,explicitWeights);var s=Bind(Snapshot(plan),c.Graph);return CoupledHourlySolver.Calculate(s,H5.Initialize(s),c.Zones,walls,c.Schedules,c.Weights,storageFractions);}
}
