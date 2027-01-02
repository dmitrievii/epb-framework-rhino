using IVANCALC.Eaw.Core.Primitives;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// A projection and transactional edit of the existing plant contract, not another registry.
public static class ZoneServiceAuthoring
{
    public static bool HasPlant(EawZoneAssignmentPlan? p)=>p is not null&&(p.SharedMonthlyPlan is not null||p.IndependentMonthlyPlantGroups is not null||p.InstalledPhysicalSelection is not null||p.InstalledT59ApSelection is not null);
    private static IEnumerable<H5056SharedMonthlyPlan.ZoneEmission> IndependentEmissions(H5056IndependentMonthlyPlantGroups p)=>
        p.Groups.SelectMany(g=>g.Emissions).Concat((p.HeatPumps??Array.Empty<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>()).SelectMany(h=>h.Emissions));
    public static H5056HeatingEmissionInput? Emission(EawZoneAssignmentPlan p,string zone)
    {
        if(p.InstalledPhysicalSelection is {} local && local.ZoneId.Value==zone && local.Equipment.Services.HasFlag(H5056SystemFeature.SpaceHeating))return local.Equipment.Emission;
        if(p.IndependentMonthlyPlantGroups is {} independent)return IndependentEmissions(independent).SingleOrDefault(e=>e.Id.Value==zone)?.Emission;
        return p.SharedMonthlyPlan?.Emissions.SingleOrDefault(e=>e.Id.Value==zone)?.Emission;
    }
    public static IReadOnlyList<PhysicalGraphExecution.ServiceLink> Connections(EawZoneAssignmentPlan p,string zone,string service)=>PhysicalGraphExecution.Describe(p).Links.Where(l=>l.ZoneId==zone&&l.Service==service).ToArray();
    public static string Edit(string text,string zone,string property,string value)
    {
        if(property is "ZoneDhwFitting" or "ZoneDhwAccounting")return EditOutlet(text,zone,property,value);
        H5056HeatingEmissionInput Change(H5056HeatingEmissionInput e)
        {
            var next=property switch {
                "Control" when Enum.TryParse<H5056RoomControlType>(value,out var c)&&Enum.IsDefined(c)&&c!=H5056RoomControlType.NotApplicable&&e.RoomControlType!=H5056RoomControlType.NotApplicable=>e with{RoomControlType=c},
                "Accounting" when Enum.TryParse<H5056HeatingCostAccountingType>(value,out var a)&&Enum.IsDefined(a)&&a!=H5056HeatingCostAccountingType.NotApplicable&&e.HeatingCostAccountingType!=H5056HeatingCostAccountingType.NotApplicable=>e with{HeatingCostAccountingType=a},
                _=>throw new ArgumentException("Unsupported zone emission property or value.")};
            return next==e?e:next with{SourceTranscribed=false,Source="REF14C project-declared zone emission"};
        }
        IReadOnlyList<H5056SharedMonthlyPlan.ZoneEmission> UpdateEmissions(IReadOnlyList<H5056SharedMonthlyPlan.ZoneEmission> emissions)=>emissions.Select(e=>e.Id.Value==zone?e with{Emission=Change(e.Emission)}:e).ToArray();
        H5056SharedMonthlyPlan Group(H5056SharedMonthlyPlan g)=>g with{Emissions=UpdateEmissions(g.Emissions)};
        if(IndependentPlantAuthoring.IsContract(text))
        {
            var p=IndependentPlantAuthoring.Parse(text);if(IndependentEmissions(p).Count(e=>e.Id.Value==zone)!=1)throw new ArgumentException("Zone must have exactly one installed heating emitter.");
            return IndependentPlantAuthoring.Serialize(p with{Groups=p.Groups.Select(Group).ToArray(),HeatPumps=p.HeatPumps?.Select(h=>h with{Emissions=UpdateEmissions(h.Emissions)}).ToArray()});
        }
        if(MonthlyEquipmentAuthoring.IsShared(text))
        {
            var p=MonthlyEquipmentAuthoring.ParseShared(text);if(p.Emissions.Count(e=>e.Id.Value==zone)!=1)throw new ArgumentException("Zone must have exactly one installed heating emitter.");
            var next=Group(p);BuildingEquipmentAuthoring.ValidateShared(next);return MonthlyEquipmentAuthoring.SerializeShared(next);
        }
        if(T59AuthoringRuntime.IsContract(text))throw new InvalidOperationException("T59 compatibility equipment is inspection-only here.");
        var local=InstalledEquipmentAuthoring.Parse(text);
        if(local.ZoneId.Value!=zone||!local.Equipment.Services.HasFlag(H5056SystemFeature.SpaceHeating))throw new ArgumentException("No matching heating emitter.");
        var updated=local with{Equipment=local.Equipment with{Emission=Change(local.Equipment.Emission)}};
        H5056PhysicalOperatorResolution.ValidateBoundRows(updated.Materialize());return InstalledEquipmentAuthoring.Serialize(updated);
    }
    // Two supported local normative inputs, committed together by the ordinary owner setter.
    // No circuit-wide emitter technology change is hidden in this operation.
    internal static string EditLocalEmission(string text,string zone,H5056RoomControlType control,H5056HeatingCostAccountingType accounting)
    {
        if(!Enum.IsDefined(control)||!Enum.IsDefined(accounting))throw new ArgumentException("Unknown local emission input.");
        H5056HeatingEmissionInput current;
        if(IndependentPlantAuthoring.IsContract(text))current=IndependentEmissions(IndependentPlantAuthoring.Parse(text)).Single(e=>e.Id.Value==zone).Emission;
        else if(MonthlyEquipmentAuthoring.IsShared(text))current=MonthlyEquipmentAuthoring.ParseShared(text).Emissions.Single(e=>e.Id.Value==zone).Emission;
        else {
            if(T59AuthoringRuntime.IsContract(text))throw new InvalidOperationException("Compatibility equipment is inspection-only.");
            var local=InstalledEquipmentAuthoring.Parse(text);
            if(local.ZoneId.Value!=zone||!local.Equipment.Services.HasFlag(H5056SystemFeature.SpaceHeating))throw new ArgumentException("No matching heating emitter.");
            current=local.Equipment.Emission;
        }
        var next=text;
        if(current.RoomControlType!=control)next=Edit(next,zone,"Control",control.ToString());
        if(current.HeatingCostAccountingType!=accounting)next=Edit(next,zone,"Accounting",accounting.ToString());
        return next;
    }
    public static H5056SharedMonthlyPlan? SharedOwner(EawZoneAssignmentPlan p,string zone)=>
        (p.IndependentMonthlyPlantGroups?.Groups??(p.SharedMonthlyPlan is {} s?new[]{s}:Array.Empty<H5056SharedMonthlyPlan>())).SingleOrDefault(g=>g.Emissions.Any(e=>e.Id.Value==zone));
    public static string OutletValue(H5056SharedMonthlyPlan group,string zone,string property)
    {
        var outlet=group.Emissions.Single(e=>e.Id.Value==zone).DhwOutlet;
        return property switch{"ZoneDhwFitting"=>outlet?.Fitting?.ToString()??"Inherit", "ZoneDhwAccounting"=>outlet?.Accounting?.ToString()??"Inherit",_=>throw new ArgumentException("Unknown outlet property.")};
    }
    private static string EditOutlet(string text,string zone,string property,string value)
    {
        if(!Choices(property).Contains(value,StringComparer.Ordinal))throw new ArgumentException("Unsupported outlet value.");
        H5056SharedMonthlyPlan Update(H5056SharedMonthlyPlan group)
        {
            var next=group with{Emissions=group.Emissions.Select(e=>{
                if(e.Id.Value!=zone)return e;
                var outlet=e.DhwOutlet??new H5056SharedMonthlyDhwPreBalance.Outlet(null,null);
                outlet=property=="ZoneDhwFitting"?outlet with{Fitting=value=="Inherit"?null:Enum.Parse<H5056DhwFittingType>(value)}:outlet with{Accounting=value=="Inherit"?null:Enum.Parse<H5056DhwAccountingType>(value)};
                return e with{DhwOutlet=outlet.Fitting is null&&outlet.Accounting is null?null:outlet};
            }).ToArray()};
            BuildingEquipmentAuthoring.ValidateShared(next);return next;
        }
        if(IndependentPlantAuthoring.IsContract(text)){
            var p=IndependentPlantAuthoring.Parse(text);
            if(p.Groups.Count(g=>g.Emissions.Any(e=>e.Id.Value==zone))!=1)throw new ArgumentException("Unknown or ambiguous outlet owner.");
            return IndependentPlantAuthoring.Serialize(p with{Groups=p.Groups.Select(g=>g.Emissions.Any(e=>e.Id.Value==zone)?Update(g):g).ToArray()});
        }
        if(MonthlyEquipmentAuthoring.IsShared(text)){
            var p=MonthlyEquipmentAuthoring.ParseShared(text);
            if(!p.Emissions.Any(e=>e.Id.Value==zone))throw new ArgumentException("Unknown outlet owner.");
            return MonthlyEquipmentAuthoring.SerializeShared(Update(p));
        }
        throw new InvalidOperationException("Independent outlet editing requires an admitted shared monthly circuit.");
    }
    public static string[] Choices(string property)=>property switch {
        "ZoneDhwFitting"=>new[]{"Inherit"}.Concat(Enum.GetNames<H5056DhwFittingType>()).ToArray(),
        "ZoneDhwAccounting"=>new[]{"Inherit"}.Concat(Enum.GetNames<H5056DhwAccountingType>()).ToArray(),
        "GroupEmitterType"=>new[]{nameof(H5056EmitterType.RadiatorOrIndividualHeater),nameof(H5056EmitterType.SurfaceHeating)},
        "GroupDhwFitting"=>Enum.GetNames<H5056DhwFittingType>(),"GroupDhwAccounting"=>Enum.GetNames<H5056DhwAccountingType>(),_=>Array.Empty<string>()};
    public static string EditGroup(string text,string zone,string property,string value)
    {
        if(!Choices(property).Contains(value,StringComparer.Ordinal))throw new ArgumentException("Unsupported common circuit property.");
        H5056SharedMonthlyPlan Update(H5056SharedMonthlyPlan g)
        {
            if(!g.Emissions.Any(e=>e.Id.Value==zone))return g;
            const string source="REF14C2 project-declared common circuit property";
            H5056SharedMonthlyPlan next;
            if(property=="GroupEmitterType")
            {
                var type=Enum.Parse<H5056EmitterType>(value);
                if(g.Physical.HeatingNetwork.EmitterType==type)return g;
                next=g with{Emissions=g.Emissions.Select(e=>e with{Emission=e.Emission with{EmitterType=type,SourceTranscribed=false,Source=source}}).ToArray(),Physical=g.Physical with{HeatingNetwork=g.Physical.HeatingNetwork with{EmitterType=type,SourceTranscribed=false,Source=source}}};
            }
            else
            {
                var d=g.Physical.DhwNetwork;
                var changed=property=="GroupDhwFitting"?d with{FittingType=Enum.Parse<H5056DhwFittingType>(value)}:d with{AccountingType=Enum.Parse<H5056DhwAccountingType>(value)};
                if(changed==d)return g;
                next=g with{Physical=g.Physical with{DhwNetwork=changed with{SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=source}}};
            }
            BuildingEquipmentAuthoring.ValidateShared(next);return next;
        }
        if(IndependentPlantAuthoring.IsContract(text))
        {
            var p=IndependentPlantAuthoring.Parse(text);if(p.Groups.Count(g=>g.Emissions.Any(e=>e.Id.Value==zone))!=1)throw new ArgumentException("Unknown or ambiguous group owner.");
            return IndependentPlantAuthoring.Serialize(p with{Groups=p.Groups.Select(Update).ToArray()});
        }
        if(MonthlyEquipmentAuthoring.IsShared(text))
        {
            var p=MonthlyEquipmentAuthoring.ParseShared(text);if(!p.Emissions.Any(e=>e.Id.Value==zone))throw new ArgumentException("Unknown group owner.");
            return MonthlyEquipmentAuthoring.SerializeShared(Update(p));
        }
        throw new InvalidOperationException("No admitted shared circuit owner.");
    }
    // Exchange both connections; the existing component loss shares stay with the
    // circuit slots. Thermal hosts never move. No new topology or energy split is inferred.
    public static string SwapConnections(string text,string first,string second)
    {
        if(first==second||!IndependentPlantAuthoring.IsContract(text))throw new ArgumentException("Two zones in distinct independent groups required.");
        var p=IndependentPlantAuthoring.Parse(text);
        var a=p.Groups.SingleOrDefault(g=>g.Emissions.Any(e=>e.Id.Value==first))??throw new ArgumentException("Unknown first zone.");
        var b=p.Groups.SingleOrDefault(g=>g.Emissions.Any(e=>e.Id.Value==second))??throw new ArgumentException("Unknown second zone.");
        if(ReferenceEquals(a,b)||a.Physical.HeatingNetwork.EmitterType!=b.Physical.HeatingNetwork.EmitterType)throw new ArgumentException("Distinct compatible emitter groups required.");
        H5056SharedMonthlyPlan Reconnect(H5056SharedMonthlyPlan target,H5056SharedMonthlyPlan origin,string outgoing,string incoming)
        {
            string Replace(string id)=>id==outgoing?incoming:id;
            B.ComponentBoundary Boundary(B.ComponentBoundary x)
            {
                if(x.HeatRecipient?.Value==outgoing)throw new InvalidOperationException("Cannot move a component's conditioned thermal host; reauthor the boundary first.");
                return x with{Shares=x.Shares.Select(s=>s.ZoneId.Value==outgoing?s with{ZoneId=new ZoneId(incoming)}:s).ToArray()};
            }
            var o=target.Owner;
            var paths=o.ZoneEmitters.Select(e=>e.ZoneId!=outgoing?e:e with{ZoneId=incoming,EmissionId=origin.Owner.ZoneEmitters.Single(x=>x.ZoneId==incoming&&x.Service==e.Service).EmissionId}).ToArray();
            var owner=o with{ZoneEmitters=paths,BuildingEquipment=o.BuildingEquipment.Select(e=>e with{ServedZoneIds=e.ServedZoneIds.Select(Replace).ToArray()}).ToArray(),Circuits=o.Circuits.Select(c=>c with{ServedZoneIds=c.ServedZoneIds.Select(Replace).ToArray()}).ToArray()};
            var updated=target with{Owner=owner,Emissions=target.Emissions.Select(e=>e.Id.Value==outgoing?origin.Emissions.Single(x=>x.Id.Value==incoming):e).ToArray(),Physical=target.Physical with{HeatingCircuit=Boundary(target.Physical.HeatingCircuit),DhwCircuit=Boundary(target.Physical.DhwCircuit),DhwStorage=Boundary(target.Physical.DhwStorage)}};
            BuildingEquipmentAuthoring.ValidateShared(updated);return updated;
        }
        var next=p with{Groups=p.Groups.Select(g=>ReferenceEquals(g,a)?Reconnect(a,b,first,second):ReferenceEquals(g,b)?Reconnect(b,a,second,first):g).ToArray()};
        next.ValidateTopology(p.ServedZones());return IndependentPlantAuthoring.Serialize(next);
    }
    public static IReadOnlySet<string> SwapChoices(EawZoneAssignmentPlan plan,string zone)
    {
        var groups=plan.IndependentMonthlyPlantGroups?.Groups;
        if(groups is null)return new HashSet<string>(StringComparer.Ordinal);
        var owner=groups.SingleOrDefault(g=>g.Emissions.Any(e=>e.Id.Value==zone));
        static bool Hosted(H5056SharedMonthlyPlan g,string z)=>new[]{g.Physical.HeatingCircuit,g.Physical.DhwCircuit,g.Physical.DhwStorage}.Any(b=>b.HeatRecipient?.Value==z);
        if(owner is null||Hosted(owner,zone))return new HashSet<string>(StringComparer.Ordinal);
        return groups.Where(g=>!ReferenceEquals(g,owner)&&g.Physical.HeatingNetwork.EmitterType==owner.Physical.HeatingNetwork.EmitterType).SelectMany(g=>g.Emissions.Where(e=>!Hosted(g,e.Id.Value)).Select(e=>e.Id.Value)).ToHashSet(StringComparer.Ordinal);
    }
    public static bool CanSwap(string text,string first,string second){try{_=SwapConnections(text,first,second);return true;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}}
    public static bool CanEdit(string text,string zone,string property,string value){try{_=property.StartsWith("Group",StringComparison.Ordinal)?EditGroup(text,zone,property,value):Edit(text,zone,property,value);return true;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}}
}
