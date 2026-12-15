using System.Text.Json;
using System.Globalization;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One saved contract for independent plants, reusing the existing shared equipment
/// field editors. All groups are validated together before committing to the Zone Manager.</summary>
public static class IndependentPlantAuthoring
{
    private sealed record Contract(H5056IndependentMonthlyPlantGroups IndependentMonthlyGroups);
    private static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}};
    public static bool IsContract(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return false;
        using var doc=JsonDocument.Parse(text);
        return doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("independentMonthlyGroups",out _);
    }
    public static H5056IndependentMonthlyPlantGroups Parse(string text)
    {
        using var doc=JsonDocument.Parse(text);
        void Check(JsonElement e){if(e.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var p in e.EnumerateObject()){if(!names.Add(p.Name))throw new ArgumentException("Duplicate equipment field: "+p.Name);Check(p.Value);}}else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Check(x);}
        Check(doc.RootElement);
        var source=JsonSerializer.Deserialize<Contract>(text,Options)?.IndependentMonthlyGroups??throw new ArgumentException("Independent plant groups required.");
        foreach(var group in source.Groups)BuildingEquipmentAuthoring.ValidateShared(group);
        source.ValidateTopology(source.ServedZones());
        return source.Freeze();
    }
    public static string Serialize(H5056IndependentMonthlyPlantGroups source)
    {
        var text=JsonSerializer.Serialize(new Contract(source.Freeze()),Options);
        if(EawFingerprint.Of(Parse(text))!=EawFingerprint.Of(source.Freeze()))throw new InvalidOperationException("Independent group serialization changed physical input.");return text;
    }
    public static string Create(EawZoneAssignmentPlan plan,IEnumerable<string> sharedContracts,bool useServiceOwnedReferenceAllocation=false)
    {
        var boilers=new List<H5056SharedMonthlyPlan>();
        var heatPumps=new List<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>();
        void AddBoiler(H5056SharedMonthlyPlan g)=>boilers.Add(g with{CalculateBothActualClimates=false,IncludeReferenceVentilation=false,IncludeAllowableDesign=false,UseZoneBasedReferenceTopology=false,ReferencePipeAllocation=null});
        foreach(var contract in sharedContracts)
        {
            if(IsContract(contract))
            {
                var group=Parse(contract);foreach(var boiler in group.Groups)AddBoiler(boiler);
                heatPumps.AddRange(group.HeatPumps??Array.Empty<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>());
            }
            else AddBoiler(MonthlyEquipmentAuthoring.ParseShared(contract));
        }
        var source=new H5056IndependentMonthlyPlantGroups(boilers.ToArray()){
            HeatPumps=heatPumps.Count==0?null:heatPumps.ToArray(),UseServiceOwnedReferenceAllocation=useServiceOwnedReferenceAllocation};
        source.ValidateTopology(plan.Rows.Select(r=>new ZoneId(r.ZoneId)));
        if(plan.Rows.Any(r=>r.BuildingId!=source.ResolveBuildingId()))throw new ArgumentException("Plant set must belong to the active building.");
        return Serialize(source);
    }
    // Split a declared group into two disjoint physical plants. Keep every retained asset ID,
    // preserve zone emitter IDs, and require explicit new loss allocations (never rescale shares).
    public static IReadOnlyList<H5056SharedMonthlyPlan> DeclaredGroups(string text)
        => string.IsNullOrWhiteSpace(text)?Array.Empty<H5056SharedMonthlyPlan>():IsContract(text)?RequireBoilerEditor(Parse(text)).Groups:
            MonthlyEquipmentAuthoring.IsShared(text)?new[]{MonthlyEquipmentAuthoring.ParseShared(text)}:Array.Empty<H5056SharedMonthlyPlan>();
    // Read-only UI availability query: never invoke the boiler-only mutation projection to decide whether it is available.
    public static bool CanUseBoilerTopologyEditor(string text)=>!IsContract(text)||Parse(text).HeatPumps is not {Count:>0};
    // Legacy boiler-only operations cannot remove a graph-owned HP group by
    // reconstructing the saved contract from its boiler list.
    private static H5056IndependentMonthlyPlantGroups RequireBoilerEditor(H5056IndependentMonthlyPlantGroups source)
    {
        if(source.HeatPumps is {Count:>0})throw new InvalidOperationException("This legacy boiler editor cannot change HP plant topology; preserve the complete physical plant-set contract.");
        return source;
    }
    public static bool CanSplit(H5056SharedMonthlyPlan group)
        =>group.Emissions.Count>=2 && group.ReferencePipeAllocation is null && group.HeatingPumpRating is not null;
    public static string Split(EawZoneAssignmentPlan plan,string text,int groupIndex,string addedContract,
        H5056SharedMonthlyBuildingBalance.ComponentBoundary heating,H5056SharedMonthlyBuildingBalance.ComponentBoundary dhw,H5056SharedMonthlyBuildingBalance.ComponentBoundary storage)
    {
        var groups=DeclaredGroups(text);
        if(groupIndex<0||groupIndex>=groups.Count||!CanSplit(groups[groupIndex]))throw new ArgumentException("Select a supported group with at least two zones and no manual reference allocation.");
        var donor=groups[groupIndex];var added=MonthlyEquipmentAuthoring.ParseShared(addedContract);
        var oldIds=donor.Emissions.Select(e=>e.Id.Value).ToHashSet(StringComparer.Ordinal);
        var newIds=added.Emissions.Select(e=>e.Id.Value).ToHashSet(StringComparer.Ordinal);
        var retained=oldIds.Except(newIds,StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if(newIds.Count==0||retained.Count==0||!newIds.IsSubsetOf(oldIds)||donor.BuildingId!=added.BuildingId)throw new ArgumentException("Both plants must retain nonempty disjoint zone rosters of the same original group.");
        var retainedIds=donor.Owner.ZoneEmitters.Where(e=>retained.Contains(e.ZoneId)).Select(e=>e.ZoneId).Distinct(StringComparer.Ordinal).ToArray();
        var owner=donor.Owner with{ZoneEmitters=donor.Owner.ZoneEmitters.Where(e=>retained.Contains(e.ZoneId)).ToArray(),BuildingEquipment=donor.Owner.BuildingEquipment.Select(e=>e with{ServedZoneIds=retainedIds}).ToArray(),Circuits=donor.Owner.Circuits.Select(c=>c with{ServedZoneIds=retainedIds}).ToArray()};
        var remain=donor with{Owner=owner,Emissions=donor.Emissions.Where(e=>retained.Contains(e.Id.Value)).ToArray(),Physical=donor.Physical with{HeatingCircuit=heating,DhwCircuit=dhw,DhwStorage=storage}};
        // Zone emitters remain zone-owned even when a new distribution circuit is created.
        // Moving does not silently replace the existing terminal properties.
        if(added.Physical.HeatingNetwork.EmitterType!=donor.Physical.HeatingNetwork.EmitterType)throw new ArgumentException("New circuit must be compatible with the existing zone emitter type.");
        added=added with{Emissions=donor.Emissions.Where(e=>newIds.Contains(e.Id.Value)).ToArray(),Owner=added.Owner with{ZoneEmitters=added.Owner.ZoneEmitters.Select(e=>e with{EmissionId=donor.Owner.ZoneEmitters.Single(x=>x.ZoneId==e.ZoneId&&x.Service==e.Service).EmissionId}).ToArray()}};
        H5056SharedMonthlyPlan Normalize(H5056SharedMonthlyPlan g)=>g with{CalculateBothActualClimates=false,IncludeReferenceVentilation=false,IncludeAllowableDesign=false,UseZoneBasedReferenceTopology=false,ReferencePipeAllocation=null};
        BuildingEquipmentAuthoring.ValidateShared(remain);BuildingEquipmentAuthoring.ValidateShared(added);
        var result=new H5056IndependentMonthlyPlantGroups(groups.Select((g,i)=>i==groupIndex?Normalize(remain):g).Append(Normalize(added)).ToArray());
        result.ValidateTopology(plan.Rows.Select(r=>new ZoneId(r.ZoneId)));
        var next=Serialize(result);_=PhysicalGraphExecution.DescribeSaved(plan,next);return next;
    }
    public sealed record LossAllocation(H5056SharedMonthlyBuildingBalance.ComponentBoundary Heating,
        H5056SharedMonthlyBuildingBalance.ComponentBoundary Dhw,H5056SharedMonthlyBuildingBalance.ComponentBoundary Storage);
    // Whole service path reassignment; no inferred loss shares or new dispatch model.
    public static string Reassign(EawZoneAssignmentPlan plan,string text,IReadOnlyDictionary<string,int> assignments,IReadOnlyDictionary<int,LossAllocation> allocations)
    {
        var source=RequireBoilerEditor(Parse(text));var groups=source.Groups;
        var roster=plan.Rows.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        source.ValidateTopology(plan.Rows.Select(z=>new ZoneId(z.ZoneId)));
        if(assignments.Count!=roster.Count||!roster.SetEquals(assignments.Keys)||assignments.Values.Any(i=>i<0||i>=groups.Count))throw new ArgumentException("Assign every zone to one existing complete plant.");
        var used=assignments.Values.Distinct().ToHashSet();
        if(used.Count<2)throw new ArgumentException("At least two remaining nonempty independent plants are required.");
        var changed=used.Where(i=>!groups[i].Emissions.Select(e=>e.Id.Value).ToHashSet(StringComparer.Ordinal).SetEquals(assignments.Where(x=>x.Value==i).Select(x=>x.Key))).ToHashSet();
        if(!changed.SetEquals(allocations.Keys))throw new ArgumentException("Explicit loss allocations required for exactly the changed retained plants.");
        if(changed.Count==0&&used.Count==groups.Count)return text;
        var allEmissions=groups.SelectMany(g=>g.Emissions).ToDictionary(e=>e.Id.Value,StringComparer.Ordinal);
        var allPaths=groups.SelectMany(g=>g.Owner.ZoneEmitters).ToLookup(e=>e.ZoneId,StringComparer.Ordinal);
        var result=new List<H5056SharedMonthlyPlan>();
        for(int i=0;i<groups.Count;i++){
            if(!used.Contains(i))continue;
            var g=groups[i];if(!changed.Contains(i)){result.Add(g);continue;}
            var ids=plan.Rows.Where(z=>assignments[z.ZoneId]==i).Select(z=>z.ZoneId).ToArray();var emissions=ids.Select(z=>allEmissions[z]).ToArray();
            if(emissions.Any(e=>e.Emission.EmitterType!=g.Physical.HeatingNetwork.EmitterType))throw new ArgumentException("Zone emitter is incompatible with the receiving circuit.");
            var top=H5056SharedMonthlyBuildingBalance.ResolveTopology(g.Owner,g.BuildingId,g.Emissions.Select(e=>e.Id).ToArray());
            var paths=ids.SelectMany(z=>allPaths[z].Select(e=>e with{CircuitIds=new[]{e.Service==EawTechnicalService.SpaceHeating?top.HeatingCircuit.Id:top.DhwCircuit.Id},GeneratorIds=new[]{top.Generator.Id},StorageIds=e.Service==EawTechnicalService.SpaceHeating?Array.Empty<string>():new[]{top.Storage.Id},PlantIds=new[]{top.Plant.Id}})).ToArray();
            var owner=g.Owner with{ZoneEmitters=paths,BuildingEquipment=g.Owner.BuildingEquipment.Select(e=>e with{ServedZoneIds=ids}).ToArray(),Circuits=g.Owner.Circuits.Select(c=>c with{ServedZoneIds=ids}).ToArray()};
            var b=allocations[i];var next=g with{Owner=owner,Emissions=emissions,Physical=g.Physical with{HeatingCircuit=b.Heating,DhwCircuit=b.Dhw,DhwStorage=b.Storage}};
            BuildingEquipmentAuthoring.ValidateShared(next);result.Add(next);
        }
        var newSource=new H5056IndependentMonthlyPlantGroups(result.ToArray());newSource.ValidateTopology(plan.Rows.Select(r=>new ZoneId(r.ZoneId)));
        var serialized=Serialize(newSource);_=PhysicalGraphExecution.DescribeSaved(plan,serialized);return serialized;
    }
    // One existing indirect cylinder; replacement changes its identity and every canonical link.
    public static string ConfigureCylinder(EawZoneAssignmentPlan plan,string text,string storageId,double litres,H5056PipeLocation location,H5056SharedMonthlyBuildingBalance.ComponentBoundary boundary,bool replace)
    {
        var groups=DeclaredGroups(text);var selected=groups.Where(g=>g.Owner.BuildingEquipment.Any(e=>e.Kind=="Storage"&&e.Id==storageId)).ToArray();
        if(selected.Length!=1)throw new ArgumentException("Select one existing indirect DHW cylinder.");
        if(location is not (H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned)||(location==H5056PipeLocation.Conditioned)!=boundary.HeatRecipient.HasValue)throw new ArgumentException("Declare a served heat recipient only for a conditioned cylinder.");
        var g=selected[0];var top=H5056SharedMonthlyBuildingBalance.ResolveTopology(g.Owner,g.BuildingId,g.Emissions.Select(e=>e.Id).ToArray());
        if(top.Storage.Id!=storageId)throw new ArgumentException("Storage owner mismatch.");
        var id=replace?"ZM-"+Guid.NewGuid().ToString("N")+"-TANK":storageId;
        string[] Links(IEnumerable<string> ids)=>ids.Select(x=>x==storageId?id:x).ToArray();
        var owner=replace?g.Owner with{BuildingEquipment=g.Owner.BuildingEquipment.Select(e=>e.Id==storageId?e with{Id=id}:e).ToArray(),ZoneEmitters=g.Owner.ZoneEmitters.Select(e=>e with{StorageIds=Links(e.StorageIds)}).ToArray(),Circuits=g.Owner.Circuits.Select(c=>c with{StorageIds=Links(c.StorageIds)}).ToArray()}:g.Owner;
        var updated=g with{Owner=owner,Physical=g.Physical with{DhwNetwork=g.Physical.DhwNetwork with{StorageVolumeLitres=litres,StorageLocation=location},DhwStorage=boundary}};
        BuildingEquipmentAuthoring.ValidateShared(updated);
        string next;
        if(IsContract(text)){var source=new H5056IndependentMonthlyPlantGroups(groups.Select(x=>ReferenceEquals(x,g)?updated:x).ToArray());source.ValidateTopology(plan.Rows.Select(r=>new ZoneId(r.ZoneId)));next=Serialize(source);}
        else next=MonthlyEquipmentAuthoring.SerializeShared(updated);
        _=PhysicalGraphExecution.DescribeSaved(plan,next);return next;
    }
    public static EawBuildingOwnershipView Owner(H5056IndependentMonthlyPlantGroups source)=>source.ResolveOwnership();
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,H5056IndependentMonthlyPlantGroups source)
    {
        if(plan.IsPlaceholder||plan.HebStudy is not null||plan.InstalledCatalogInputs is not null||plan.InstalledPhysicalSelection is not null||plan.SharedMonthlyPlan is not null||plan.InstalledT59ApSelection is not null||plan.IndependentMonthlyPlantGroups is not null)throw new InvalidOperationException("REF14B5: competing equipment authority.");
        var frozen=source.Freeze();frozen.ValidateTopology(plan.Rows.Select(r=>new ZoneId(r.ZoneId)));
        if(plan.Rows.Any(r=>r.BuildingId!=frozen.ResolveBuildingId()))throw new InvalidOperationException("REF14B5: building identity mismatch.");
        var owner=Owner(frozen);
        if(plan.EquipmentAdmissionSnapshot?.HasDraft==true||plan.BuildingOwnershipView is {} o&&(o.BuildingEquipment.Count+o.ZoneEmitters.Count+o.Circuits.Count+o.Findings.Count!=0)&&EawFingerprint.Of(o)!=EawFingerprint.Of(owner))throw new InvalidOperationException("REF14B5: competing equipment graph.");
        return plan with{IndependentMonthlyPlantGroups=frozen,BuildingOwnershipView=owner,ValueFingerprint=EawFingerprint.Of(new{plan.ValueFingerprint,Independent=frozen})};
    }
    public static void RequireModel(EawModel model,H5056IndependentMonthlyPlantGroups source)
    {
        if(model.SharedMonthlyPlan is not null||model.InstalledPhysicalSelection is not null||model.InstalledT59ApSelection is not null)throw new InvalidOperationException("REF14B5: competing model owner.");
        SharedAuthoringRuntime.RequireExclusiveModel(model,source.ServedZones().ToArray());
        source.ValidateTopology(model.CoreProject!.UseZones.Select(z=>z.Id));
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan plan)
    {
        var source=plan.IndependentMonthlyPlantGroups??throw new InvalidOperationException("Independent plant groups required.");
        if(model.IndependentMonthlyPlantGroups is not null)throw new InvalidOperationException("REF14B5: competing independent owner.");
        RequireModel(model,source);var frozen=source.Freeze();return model with{IndependentMonthlyPlantGroups=frozen,ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,Independent=frozen})};
    }
    public static IReadOnlyList<BuildingEquipmentAuthoring.Field> Fields(string text)
    {
        var source=Parse(text);var fields=source.Groups.SelectMany((g,i)=>BuildingEquipmentAuthoring.Fields(MonthlyEquipmentAuthoring.SerializeShared(g))
            .Select(f=>f with{Path=$"/groups/{i}"+f.Path,Name=$"Plant {i+1} · "+f.Name})).ToList();
        foreach(var pair in (source.HeatPumps??Array.Empty<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>()).Select((h,i)=>(h,i)))
        {
            var h=pair.h;var prefix=$"/heatPumps/{pair.i}";
            void Add(string section,string path,string name,string unit,double value)=>fields.Add(new(section,prefix+path,name,unit,
                value.ToString("R",CultureInfo.InvariantCulture),true,"Graph-owned physical property"));
            Add("Generation","/classification/nominalPowerKilowatts","HP nominal rating","kW",h.Classification.NominalPowerKilowatts!.Value);
            Add("Storage","/physical/dhwNetwork/storageVolumeLitres","DHW cylinder volume","L",h.Physical.DhwNetwork.StorageVolumeLitres!.Value);
            if(h.Buffer is {} b)Add("Storage","/buffer/storage/explicitVolumeLitres","Heating buffer volume","L",b.Storage.ExplicitVolumeLitres!.Value);
            void Circuit(string path,string id,H5056HeatingDistributionInput input,double main,double riser)
            {
                Add("Distribution",path+"/designFlowTemperatureCelsius",id+" supply","°C",input.DesignFlowTemperatureCelsius);
                Add("Distribution",path+"/designReturnTemperatureCelsius",id+" return","°C",input.DesignReturnTemperatureCelsius);
                Add("Distribution",path+"/mainLengthMetres",id+" main length","m",main);
                Add("Distribution",path+"/riserLengthMetres",id+" riser length","m",riser);
            }
            var primary=h.PrimaryHeatingCircuitId??h.Graph.Circuits.Single(c=>c.Services==EawTechnicalService.SpaceHeating).Id;
            Circuit("/physical/heatingNetwork",primary,h.Physical.HeatingNetwork,h.Physical.MainLengthMetres,h.Physical.RiserLengthMetres);
            foreach(var c in (h.AdditionalHeatingCircuits??Array.Empty<H5056MultiCircuitNetwork.HeatingCircuit>()).Select((x,i)=>(x,i)))
                Circuit($"/additionalHeatingCircuits/{c.i}",c.x.Id,c.x.Distribution,c.x.MainLengthMetres,c.x.RiserLengthMetres);
        }
        return fields;
    }
    public static string Apply(string text,IReadOnlyDictionary<string,string> edits)
    {
        var fields=Fields(text).ToDictionary(f=>f.Path,StringComparer.Ordinal);
        foreach(var (path,value) in edits)if(!fields.TryGetValue(path,out var f)||(!f.Editable&&f.Value!=value))throw new ArgumentException("Unsupported independent group property: "+path);
        var source=Parse(text);
        var boilers=source.Groups.Select((g,i)=>{
            var prefix=$"/groups/{i}";var local=edits.Where(kv=>kv.Key.StartsWith(prefix+"/",StringComparison.Ordinal)).ToDictionary(kv=>kv.Key[prefix.Length..],kv=>kv.Value,StringComparer.Ordinal);
            return local.Count==0?g:MonthlyEquipmentAuthoring.ParseShared(BuildingEquipmentAuthoring.Apply(MonthlyEquipmentAuthoring.SerializeShared(g),local));
        }).ToArray();
        var heatPumps=source.HeatPumps?.Select((h,i)=>{
            var prefix=$"/heatPumps/{i}";var local=edits.Where(kv=>kv.Key.StartsWith(prefix+"/",StringComparison.Ordinal)).ToDictionary(kv=>kv.Key[prefix.Length..],kv=>kv.Value,StringComparer.Ordinal);
            double Read(string path,double prior,bool allowZero=false)
            {
                if(!local.TryGetValue(path,out var value))return prior;
                if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number)||(allowZero?number<0:number<=0))
                    throw new ArgumentException("Invalid physical value: "+prefix+path);
                return number;
            }
            var rating=Read("/classification/nominalPowerKilowatts",h.Classification.NominalPowerKilowatts!.Value);
            var cylinder=Read("/physical/dhwNetwork/storageVolumeLitres",h.Physical.DhwNetwork.StorageVolumeLitres!.Value);
            var buffer=h.Buffer is {} b?b with{Storage=b.Storage with{ExplicitVolumeLitres=Read("/buffer/storage/explicitVolumeLitres",b.Storage.ExplicitVolumeLitres!.Value)}}:null;
            var temperatures=new Dictionary<string,(double Supply,double Return)>(StringComparer.Ordinal);
            H5056HeatingDistributionInput Circuit(string path,string id,H5056HeatingDistributionInput input)
            {
                var supply=Read(path+"/designFlowTemperatureCelsius",input.DesignFlowTemperatureCelsius);
                var ret=Read(path+"/designReturnTemperatureCelsius",input.DesignReturnTemperatureCelsius);
                if(supply<=ret)throw new ArgumentException("Supply must exceed return: "+id);
                temperatures.Add(id,(supply,ret));
                return input with{DesignFlowTemperatureCelsius=supply,DesignReturnTemperatureCelsius=ret};
            }
            const string primaryPath="/physical/heatingNetwork";
            var primary=h.PrimaryHeatingCircuitId??h.Graph.Circuits.Single(c=>c.Services==EawTechnicalService.SpaceHeating).Id;
            var distribution=Circuit(primaryPath,primary,h.Physical.HeatingNetwork);
            var additional=h.AdditionalHeatingCircuits?.Select((c,j)=>{
                var path=$"/additionalHeatingCircuits/{j}";
                return c with{Distribution=Circuit(path,c.Id,c.Distribution),MainLengthMetres=Read(path+"/mainLengthMetres",c.MainLengthMetres,true),
                    RiserLengthMetres=Read(path+"/riserLengthMetres",c.RiserLengthMetres,true)};
            }).ToArray();
            var graph=h.Graph with{
                GeneratorUnits=h.Graph.GeneratorUnits.Select(u=>u.Id!=h.GeneratorId?u:u with{Capabilities=u.Capabilities.Select(c=>c with{NominalOutputKilowatts=rating}).ToArray()}).ToArray(),
                Circuits=h.Graph.Circuits.Select(c=>temperatures.TryGetValue(c.Id,out var temp)?c with{DesignSupplyTemperatureCelsius=temp.Supply,DesignReturnTemperatureCelsius=temp.Return}:c).ToArray(),
                StorageUnits=h.Graph.StorageUnits.Select(s=>s.Services==EawTechnicalService.DomesticHotWater?s with{VolumeLitres=cylinder}:
                    s.Id==buffer?.Boundary.Id?s with{VolumeLitres=buffer.Storage.ExplicitVolumeLitres}:s).ToArray()};
            return h with{Graph=graph,Classification=h.Classification with{NominalPowerKilowatts=rating},Buffer=buffer,AdditionalHeatingCircuits=additional,
                Physical=h.Physical with{HeatingNetwork=distribution,MainLengthMetres=Read(primaryPath+"/mainLengthMetres",h.Physical.MainLengthMetres,true),
                    RiserLengthMetres=Read(primaryPath+"/riserLengthMetres",h.Physical.RiserLengthMetres,true),
                    DhwNetwork=h.Physical.DhwNetwork with{StorageVolumeLitres=cylinder}}};
        }).ToArray();
        return Serialize(source with{Groups=boilers,HeatPumps=heatPumps});
    }
}
