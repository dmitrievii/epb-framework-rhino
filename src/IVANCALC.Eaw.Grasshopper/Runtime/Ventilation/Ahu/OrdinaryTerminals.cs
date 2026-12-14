using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Only existing typed ordinary airflow owners. A group key is a roster binding,
// not a newly invented physical AHU ID. All flow is conserved at the owner.
public static class OrdinaryTerminals
{
    public sealed record AirGroup(string Key,string[] Zones,double DesignM3h);
    public sealed record AirAllocation(string OwnerKey,double DesignM3h,Dictionary<string,double> FlowM3h);
    public sealed record CapacityReceipt(string Service,string[] Zones,double? EmitterWatts,double? GeneratorWatts,string Status);
    public static bool Eligible(EawZoneAssignmentPlan p)=>!ZoneServiceAuthoring.HasPlant(p)&&p.EquipmentAdmissionSnapshot?.HasDraft!=true&&p.HebStudy is null&&p.InstalledCatalogInputs is null&&p.Systems is {} s&&s.NativeAhus.Count==0&&s.NativeAirNetworks.Count==0&&s.StaticEnvironmentalEquipment is null&&s.StaticHydronicEquipment is null&&s.PhysicalProfileSources is null;
    private static string[] Roster(IEnumerable<string> z)=>z.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<AirGroup> Groups(EawBuildingSystems s)
    {
        var allVent=s.Ventilation.Where(x=>!x.IsPlaceholder&&x.CoreVentilation is not null).Select(x=>x.CoreVentilation!).ToArray();
        var v=allVent.Where(x=>x.Mode==VentilationMode.Mechanical).ToArray();
        var r=s.Rlt.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        var all=new List<AirGroup>();
        void Add(string kind,string[] z,double? q){if(z.Length>0&&q is {} f&&double.IsFinite(f)&&f>0)all.Add(new(kind+":"+string.Join("/",z.Select(Uri.EscapeDataString)),z,f));}
        foreach(var x in v)Add("Ventilation",Roster(x.ZoneIds.Select(z=>z.Value)),x.MechanicalAirFlowCubicMetresPerHour);
        foreach(var x in r){var z=Roster(x.ZoneIds.Select(z=>z.Value));if(!v.Any(a=>a.ZoneIds.Any(i=>z.Contains(i.Value))))Add("RLT",z,x.DesignAirFlowCubicMetresPerHour);}
        // Do not admit ambiguous typed coverage, even if a competing definition has no rating.
        return all.Where(g=>g.Zones.All(z=>allVent.Count(x=>x.ZoneIds.Any(i=>i.Value==z))<=1&& !allVent.Any(x=>x.Mode!=VentilationMode.Mechanical&&x.ZoneIds.Any(i=>i.Value==z))&&r.Count(x=>x.ZoneIds.Any(i=>i.Value==z))<=1&&all.Count(x=>x.Zones.Contains(z))==1)&&
            !r.Any(x=>x.ZoneIds.Any(i=>g.Zones.Contains(i.Value))&&(!Roster(x.ZoneIds.Select(i=>i.Value)).SequenceEqual(g.Zones)||(x.DesignAirFlowCubicMetresPerHour is {} q&&Math.Abs(q-g.DesignM3h)>Math.Max(1e-8,g.DesignM3h*1e-10))))).ToArray();
    }
    public static Dictionary<string,double> Baseline(AirGroup g,BuildingModelSnapshot b)
    {
        var vols=g.Zones.ToDictionary(z=>z,z=>b.Zones.Single(x=>x.ZoneId==z).VolumeM3,StringComparer.Ordinal);
        if(vols.Values.Any(x=>!double.IsFinite(x)||x<=0)||!double.IsFinite(vols.Values.Sum()))throw new InvalidOperationException("Invalid terminal allocation volume.");
        return vols.ToDictionary(x=>x.Key,x=>g.DesignM3h*x.Value/vols.Values.Sum(),StringComparer.Ordinal);
    }
    public static AirAllocation Edit(AirGroup g,BuildingModelSnapshot b,AirAllocation? prior,string zone,double flow)
    {
        if(!g.Zones.Contains(zone)||g.Zones.Length<2||!double.IsFinite(flow)||flow<=0||flow>=g.DesignM3h)throw new ArgumentException("Require positive terminal airflow below the common design flow, with at least two served zones.");
        if(prior is not null)Validate(g,prior);
        var old=prior?.FlowM3h??Baseline(g,b);var others=old.Where(x=>x.Key!=zone).Sum(x=>x.Value);
        var next=g.Zones.ToDictionary(z=>z,z=>z==zone?flow:(g.DesignM3h-flow)*old[z]/others,StringComparer.Ordinal);
        var a=new AirAllocation(g.Key,g.DesignM3h,next);Validate(g,a);return a;
    }
    private static void Validate(AirGroup g,AirAllocation a)
    {
        if(a.OwnerKey!=g.Key||a.DesignM3h!=g.DesignM3h||a.FlowM3h is null||!Roster(a.FlowM3h.Keys).SequenceEqual(g.Zones)||a.FlowM3h.Values.Any(x=>!double.IsFinite(x)||x<=0)||Math.Abs(a.FlowM3h.Values.Sum()-g.DesignM3h)>Math.Max(1e-8,g.DesignM3h*1e-10))throw new InvalidOperationException("REF14C4 terminal allocation stale or nonconservative; reset and reauthor against the connected AHU.");
    }
    public static IReadOnlyDictionary<string,double> Resolve(EawBuildingSystems s,BuildingModelSnapshot b,IReadOnlyList<AirAllocation> allocations)
    {
        var groups=Groups(s);var result=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var a in allocations){var g=groups.SingleOrDefault(x=>x.Key==a.OwnerKey)??throw new InvalidOperationException("REF14C4 terminal owner no longer resolves; reset allocation.");Validate(g,a);_=Baseline(g,b);foreach(var x in a.FlowM3h)if(!result.TryAdd(x.Key,x.Value/3600d))throw new InvalidOperationException("Duplicate terminal airflow ownership.");}
        return result;
    }
    // Typed group only, not a physical-ID claim. Do not sum unknown or bivalent ratings.
    public static IReadOnlyList<CapacityReceipt> Capacity(EawBuildingSystems s,EawZoneAssignmentPlan p)
    {
        var result=new List<CapacityReceipt>();
        var heat=s.Heating.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        var cool=s.Cooling.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!).ToArray();
        void Add(string service,string[] z,double? kw,bool ambiguous){
            var caps=z.Select(id=>p.ZoneHvacLimits.TryGetValue(id,out var l)?(service=="Heating"?l.HeatingInstalled==false?0:l.HeatingEmitterCapWatts:l.CoolingInstalled==false?0:l.CoolingEmitterCapWatts):null).ToArray();
            double? em=!ambiguous&&caps.Length>0&&caps.All(x=>x is {} v&&double.IsFinite(v)&&v>=0)?caps.Sum(x=>x!.Value):null;
            double? gen=!ambiguous&&kw is {} k&&double.IsFinite(k)&&k>=0&&double.IsFinite(k*1000)?k*1000:null;
            result.Add(new(service,z,em,gen,em is null||gen is null?"UNRESOLVED":gen.Value+1e-8>=em.Value?"SUFFICIENT":"UNDERSIZED"));
        }
        foreach(var h in heat){var z=Roster(h.ZoneIds.Select(i=>i.Value));var g=h.Generator;var plant=h.ResolvedGenerationPlant;var complex=g.Primary is not null||g.Secondary is not null||g.GeneratorKind==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.BivalentHeatPump||plant is not null&&(plant.Generators.Count!=1||!plant.Generators[0].ServesHeating||heat.Count(x=>x.ResolvedGenerationPlant?.Generators.Any(y=>y.Id==plant.Generators[0].Id)==true)!=1);var unit=plant?.Generators.Count==1?plant.Generators[0]:null;Add("Heating",z,complex?null:unit?.DeclaredAvailablePowerAtDesignPointKilowatts??unit?.RatedThermalPowerKilowatts??g.MaximumAvailableThermalPowerKilowatts??g.RatedPowerKilowatts??g.Overrides.NominalHeatingPowerKilowatts,z.Any(id=>heat.Count(x=>x.ZoneIds.Any(i=>i.Value==id))!=1));}
        foreach(var c in cool){var z=Roster(c.ZoneIds.Select(i=>i.Value));Add("Cooling",z,c.Generator.RatedCapacityKilowatts,z.Any(id=>cool.Count(x=>x.ZoneIds.Any(i=>i.Value==id))!=1));}
        return result;
    }
}
