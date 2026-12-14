using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Canonical DRAFT topology in the existing core contract; no replacement of accepted inputs.
/// Equipment payloads remain in the admission snapshot. No hydraulic/dispatch inference.</summary>
public static class CanonicalDraftReconciliation
{
    public const string Source="WP23/R7F3B/DRAFT";
    public sealed record GeneratorSource(string Id,string OwnerSetId,bool Enabled,string[] ReachableHeatingZones,
        string[] ReachableCoolingZones,bool HasDhwStoragePath,GeneratorInstalledBoilerSource? Installed,
        H5056Section18ResolvedDefaults? Section18);
    public sealed record Result(EawTechnicalSystemModel? Model,GeneratorSource[] GeneratorSources,
        EquipmentAdmission.Connection[] BoundaryOrUnmappedLinks,string[] Issues,string Fingerprint)
    {
        public bool CalculationAdmitted=>false;
    }
    public static H5056Section18ResolvedDefaults? ResolveBoiler(PhysicalGenerator g)
    {
        if(g.InstalledBoilerSource is not { } s)return null;
        if(g.Technology!=GeneratorTechnology.Boiler || !Enum.TryParse<H5056Section18FuelClass>(s.FuelClass,false,out var fuel)||
            !Enum.IsDefined(fuel)||!Enum.TryParse<H5056Section18BoilerFamily>(s.BoilerFamily,false,out var family)||
            !Enum.IsDefined(family)||fuel.ToString()!=s.FuelClass||family.ToString()!=s.BoilerFamily||string.IsNullOrWhiteSpace(s.Evidence))
            throw new ArgumentException("Installed boiler metadata requires exact fuel/family and source evidence.");
        if(family!=H5056Section18BoilerFamily.CombinationInstantaneous&&s.CombinationHasSmallStorage.HasValue)
            throw new ArgumentException("Small-storage selector applies only to a combination boiler.");
        return H5056Section18BoilerDefaultCatalog.Resolve(new(fuel,family,s.ConstructionYear,s.NominalPowerKilowatts,s.CombinationHasSmallStorage));
    }
    public static Result Reconcile(MultiEmitterAuthoring.Graph graph,MultiEmitterAuthoring.Projection projection,
        EquipmentAdmission.Snapshot input)
    {
        var issues=new List<string>(input.Issues);
        var boundary=new List<EquipmentAdmission.Connection>();
        var generators=input.Plants.SelectMany(p=>p.Plant.Generators.Select(g=>(p.SetId,g))).OrderBy(x=>x.g.Id,StringComparer.Ordinal).ToArray();
        var stores=input.Storage?.Units??[];
        var ids=input.Equipment.Concat(input.AcceptedCircuitReferences).Select(e=>e.Id).Concat(projection.Instances.Select(i=>i.Id))
            .Concat(input.Plants.Select(p=>"draft-plant/"+Uri.EscapeDataString(p.SetId))).ToArray();
        var duplicate=ids.GroupBy(x=>x,StringComparer.Ordinal).Where(x=>x.Count()>1).Select(x=>x.Key).ToArray();
        if(duplicate.Length>0)
        {
            issues.Add("Canonical draft withheld: ambiguous identities: "+string.Join(", ",duplicate));
            return Finish(null,[],input.Connections,issues);
        }
        var emissions=new List<EawEmissionSystem>();var assignments=new List<EawZoneEmissionAssignment>();
        var circuits=new List<EawDistributionCircuit>();var units=new List<EawGeneratorUnit>();var storage=new List<EawStorageUnit>();
        var plants=new List<EawPlant>();var connections=new List<EawSystemConnection>();
        var edges=new HashSet<(string From,string To,EawTechnicalService Service)>();
        var portLists=new Dictionary<string,List<EawEnergyPort>>(StringComparer.Ordinal);
        static EawTechnicalService Service(string s)=>s=="Heating"?EawTechnicalService.SpaceHeating:EawTechnicalService.SpaceCooling;
        static EawTechnicalService Mask(int s)=>(EawTechnicalService)s;
        static IEnumerable<EawTechnicalService> Bits(EawTechnicalService s)=>new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.SpaceCooling,EawTechnicalService.DomesticHotWater}.Where(b=>(s&b)!=0);
        static string PortId(string id,EawEnergyPortDirection dir,EawTechnicalService s)=>"port/"+Uri.EscapeDataString(id)+"/"+dir+"/"+(int)s;
        EawEnergyPort Port(string id,EawEnergyPortDirection dir,EawTechnicalService s,EawTransferMedium medium,EawEnergyPortRole role)
        {
            var p=new EawEnergyPort(PortId(id,dir,s),id,dir,EawEnergyDomain.Thermal,role,s,medium,SourceId:Source);
            if(!portLists.TryGetValue(id,out var list))portLists[id]=list=[];
            if(!list.Any(x=>x.Id==p.Id))list.Add(p);
            return p;
        }
        EawEnergyPort[] Ports(string id)=>portLists.TryGetValue(id,out var list)?list.ToArray():[];
        void Edge(string from,string to,EawTechnicalService s,EawTransferMedium medium)
        {
            if(!edges.Add((from,to,s)))return;
            // Only project explicit useful-service transfers. Unspecified medium at equipment boundaries is intentional.
            var fp=Port(from,EawEnergyPortDirection.Output,s,graph.Circuits.Any(c=>c.Id==from)?EawTransferMedium.Water:EawTransferMedium.Unspecified,EawEnergyPortRole.UsefulService);
            var tp=Port(to,EawEnergyPortDirection.Input,s,medium,EawEnergyPortRole.UsefulService);
            connections.Add(new("edge/"+Uri.EscapeDataString(from)+"/"+Uri.EscapeDataString(to)+"/"+(int)s,fp.Id,tp.Id,s,Source));
        }
        foreach(var c in graph.Circuits)
        {
            Port(c.Id,EawEnergyPortDirection.Input,Service(c.Service),EawTransferMedium.Water,EawEnergyPortRole.UsefulService);
            Port(c.Id,EawEnergyPortDirection.Output,Service(c.Service),EawTransferMedium.Water,EawEnergyPortRole.UsefulService);
        }
        foreach(var (_,g) in generators)foreach(var s in Bits(Mask((int)g.Services)))
            Port(g.Id,EawEnergyPortDirection.Output,s,EawTransferMedium.Unspecified,EawEnergyPortRole.UsefulService);
        foreach(var t in stores)foreach(var s in Bits(Mask((int)t.Services)))
        {
            Port(t.Id,EawEnergyPortDirection.Input,s,EawTransferMedium.Unspecified,EawEnergyPortRole.StorageCharge);
            Port(t.Id,EawEnergyPortDirection.Output,s,EawTransferMedium.Unspecified,EawEnergyPortRole.StorageDischarge);
        }
        var equipment=input.Equipment.ToDictionary(e=>e.Id,StringComparer.Ordinal);
        foreach(var l in input.Connections)
        {
            if(!l.Resolved || !equipment.TryGetValue(l.OwnerId,out var owner)||!equipment.TryGetValue(l.TargetId,out var target))
            {boundary.Add(l);continue;}
            var mask=Mask(l.Services&owner.Services&target.Services);
            if(mask==EawTechnicalService.None)
            {boundary.Add(l);issues.Add($"{l.OwnerId}: {l.Role} has no shared declared service with {l.TargetId}.");continue;}
            if(l.Role=="Terminal supply")
            {
                foreach(var i in projection.Instances.Where(i=>i.Definition.Id==l.OwnerId))
                    Edge(l.TargetId,i.Id,Service(i.Definition.Service),EawTransferMedium.Water);
                continue;
            }
            if(l.Role is "Booster source" or "Storage booster" or "Separate DHW inventory")
            {boundary.Add(l);issues.Add($"{l.OwnerId}: {l.Role} retained as unresolved physical interface; no exchange topology inferred.");continue;}
            var reverse=l.Role=="Storage charging";
            var from=reverse?target:owner;var to=reverse?owner:target;
            if(from.Kind=="Generator"&&generators.Any(x=>x.g.Id==from.Id&&x.g.Technology==GeneratorTechnology.DirectElectric))
            {boundary.Add(l);issues.Add($"{from.Id}: direct-electric water/storage interface is not specified.");continue;}
            if(l.Role is not ("Heating supply" or "Cooling supply" or "DHW supply" or "Storage charging" or "Storage discharge"))
            {boundary.Add(l);continue;}
            foreach(var s in Bits(mask))Edge(from.Id,to.Id,s,to.Kind=="Draft circuit"?EawTransferMedium.Water:EawTransferMedium.Unspecified);
        }
        foreach(var i in projection.Instances.OrderBy(i=>i.Id,StringComparer.Ordinal))
        {
            var t=i.Definition;var s=Service(t.Service);var hydronic=MultiEmitterAuthoring.Hydronic(t.Technology);
            if(hydronic)Port(i.Id,EawEnergyPortDirection.Input,s,EawTransferMedium.Water,EawEnergyPortRole.UsefulService);
            emissions.Add(new(i.Id,t.Technology,s,hydronic?EawEmissionSupplyMode.Circuit:t.Technology=="DIRECT_EXPANSION"?EawEmissionSupplyMode.RefrigerantCircuit:EawEmissionSupplyMode.DirectLocal,Ports(i.Id),Source,t.Id));
            // No allocation fractions or priorities inferred from setpoints or enable thresholds.
            assignments.Add(new(new ZoneId(i.ZoneId),i.Id,s,EawEmissionAllocationMode.Unspecified,null,null,Source));
        }
        foreach(var c in graph.Circuits)circuits.Add(new(c.Id,"Hydronic",Service(c.Service),EawTransferMedium.Water,Ports(c.Id),c.Supply,c.Return,EawThermalQualityClass.Unspecified,c.Id,null,Source));
        foreach(var t in stores)storage.Add(new(t.Id,t.Kind.ToString(),Mask((int)t.Services),Ports(t.Id),t.VolumeLitres,Source,t.Evidence));
        var sources=new List<GeneratorSource>();
        foreach(var (setId,g) in generators)
        {
            H5056Section18ResolvedDefaults? defaults=null;
            try{defaults=ResolveBoiler(g);}catch(Exception e) when(e is ArgumentException or InvalidOperationException){issues.Add(g.Id+": "+e.Message);}
            if(g.Technology==GeneratorTechnology.Boiler&&defaults is null)issues.Add(g.Id+": installed boiler §18 source unresolved.");
            var services=Mask((int)g.Services);
            // One installed nameplate, not replicated on service capabilities or zone assignments.
            var caps=Bits(services).Select(s=>new EawGeneratorCapability(s,PortId(g.Id,EawEnergyPortDirection.Output,s))).ToArray();
            units.Add(new(g.Id,g.Technology.ToString(),services,Ports(g.Id),caps,Source,"Installed nameplate and operating performance are separate payloads."));
            HashSet<string> Reach(EawTechnicalService s)
            {
                var seen=new HashSet<string>(StringComparer.Ordinal);if(!g.Enabled)return seen;
                var pending=new Queue<string>();pending.Enqueue(g.Id);
                while(pending.TryDequeue(out var id)){if(!seen.Add(id))continue;foreach(var e in edges.Where(e=>e.From==id&&e.Service==s))pending.Enqueue(e.To);}
                return seen;
            }
            string[] Zones(EawTechnicalService s){var seen=Reach(s);return assignments.Where(a=>a.Service==s&&seen.Contains(a.EmissionId)).Select(a=>a.ZoneId.Value).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();}
            var dhw=Reach(EawTechnicalService.DomesticHotWater);
            sources.Add(new(g.Id,setId,g.Enabled,Zones(EawTechnicalService.SpaceHeating),Zones(EawTechnicalService.SpaceCooling),stores.Any(t=>dhw.Contains(t.Id)&&(t.Services&IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageService.Dhw)!=0),g.InstalledBoilerSource,defaults));
        }
        foreach(var p in input.Plants)
        {
            var own=p.Plant.Generators.Select(g=>g.Id).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            // Shared equipment is not claimed independently by every plant. Physical links remain in Connections.
            plants.Add(new("draft-plant/"+Uri.EscapeDataString(p.SetId),p.Plant.Arrangement.ToString(),Mask(p.Plant.Generators.Aggregate(0,(m,g)=>m|(int)g.Services)),own,[],[],null,Source,p.Plant.Evidence));
        }
        var model=new EawTechnicalSystemModel("R7F3B-draft-1",emissions,assignments,circuits,units,storage,plants,connections,[],Source);
        var validation=EawTechnicalSystemValidator.Validate(model);
        issues.AddRange(validation.Findings.Select(x=>x.Code+": "+x.Message));
        if(boundary.Count>0)issues.Add("Some links are external accepted boundaries or unmapped declarations; see retained link list.");
        return Finish(validation.IsValid?model:null,sources.ToArray(),boundary.ToArray(),issues);
        Result Finish(EawTechnicalSystemModel? m,GeneratorSource[] src,EquipmentAdmission.Connection[] links,List<string> findings)
        {
            var sorted=findings.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            return new(m,src,links,sorted,EawFingerprint.Of(new{Source,input.Fingerprint,Model=m,Sources=src,Links=links,Issues=sorted}));
        }
    }
}
