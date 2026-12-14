using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Multi-AHU trial contract, not ordinary Calculate admission. The caller supplies the
/// available heating budget after other service reservations. Existing coil operators own physics.
/// No device transaction or thermal state is committed by this planner.</summary>
public static class AhuGroup
{
    public sealed record Branch(string AhuId,IReadOnlyList<string> ZoneIds,HeatingCoil.Binding Heating,CoolingCoil.Binding Cooling);
    public sealed record Plant(string HeatingId,string CoolingId,double HeatingAvailableKwh,double HeatingSupplyC,double CoolingNominalKw,double Eer);
    public sealed record Trial(string AhuId,double HeatingReservationKwh,double CoolingReservationKw,HeatingCoil.Receipt Heating,CoolingCoil.Receipt Cooling,J2.SupplyState State);
    public sealed record Hour(int Step,string HeatingId,string CoolingId,double HeatingAvailableKwh,double CoolingNominalKw,IReadOnlyList<Trial> Branches,double HeatingKwh,double CoolingKwh,double CompressorKwh,double RejectionKwh);
    static void Need(bool b,string why){if(!b)throw new InvalidOperationException("HF7HF4-AHU-GROUP-HOLD: "+why);}
    static bool NN(double v)=>double.IsFinite(v)&&v>=0;
    static bool Id(string s)=>!string.IsNullOrWhiteSpace(s);
    public static void Validate(IReadOnlyList<Branch> branches,Plant plant,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners)
    {
        Need(branches.Count>0&&Id(plant.HeatingId)&&Id(plant.CoolingId)&&plant.HeatingId!=plant.CoolingId&&NN(plant.HeatingAvailableKwh)&&double.IsFinite(plant.HeatingSupplyC)&&NN(plant.CoolingNominalKw)&&plant.CoolingNominalKw>0&&double.IsFinite(plant.Eer)&&plant.Eer>0,"valid distinct plant owners and budgets required");
        ValidateRoster(branches,plant.HeatingId,plant.CoolingId,zones,owners);
    }
    internal static void ValidateRoster(IReadOnlyList<Branch> branches,string heatingId,string coolingId,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners)
    {
        Need(branches.Count>0&&Id(heatingId)&&Id(coolingId)&&heatingId!=coolingId,"valid distinct plant owners required");
        Need(branches.All(b=>b.Heating.GeneratorId==heatingId&&b.Cooling.GeneratorId==coolingId),"the qualified hourly dispatcher requires one common heating/cooling pair");
        ValidateTopology(branches,zones,owners);
        Need(branches.All(b=>b.Heating.Humidifier is null),"humidifier not admitted in group hourly trial");
    }
    // Physical ownership is independent of the current paired execution admission.
    internal static void ValidateTopology(IReadOnlyList<Branch> branches,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners)
    {
        Need(branches.Count>0,"at least one declared branch required");
        var heating=branches.Select(b=>b.Heating.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        var cooling=branches.Select(b=>b.Cooling.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
        Need(heating.All(Id)&&cooling.All(Id)&&!heating.Intersect(cooling,StringComparer.Ordinal).Any(),"explicit source identities required; shared reversible identity requires separate service dispatch authority");
        var owned=branches.SelectMany(b=>b.ZoneIds).ToArray();
        Need(owned.All(Id)&&owned.Distinct(StringComparer.Ordinal).Count()==owned.Length&&zones.Count==owned.Length&&owned.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"exact disjoint zone ownership required");
        Need(branches.Select(b=>b.AhuId).Distinct(StringComparer.Ordinal).Count()==branches.Count,"duplicate AHU owner");
        Need(owners.Count==branches.Count&&owners.Select(o=>o.Plant.AhuId).Distinct(StringComparer.Ordinal).Count()==owners.Count&&branches.All(b=>owners.Count(o=>o.Plant.AhuId==b.AhuId&&o.Plant.ZoneIds.Count==b.ZoneIds.Count&&o.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(b.ZoneIds))==1),"branch scope differs from frozen AHU owner");
        var deviceIds=heating.Concat(cooling).ToList();
        foreach(var b in branches)
        {
            var h=b.Heating;var c=b.Cooling;
            Need(Id(b.AhuId)&&b.ZoneIds.Count>0&&h.AhuId==b.AhuId&&c.AhuId==b.AhuId&&NN(h.MaximumKw)&&NN(c.MaximumKw)&&Id(h.Provenance)&&Id(c.Provenance)&&h.TargetSupplyCelsius is >=0 and <=45&&c.TargetSupplyCelsius is >=0 and <=45&&c.WaterSupplyCelsius is >=0 and <=35&&double.IsFinite(c.MinimumApproachK)&&c.MinimumApproachK>0&&h.TargetSupplyCelsius<c.TargetSupplyCelsius&&double.IsFinite(h.MinimumApproachK)&&h.MinimumApproachK>0&&c.MoistCoil is {HeatingChangeover:true}&&h.Hydronic is null&&h.ReheatWaterSide is null,"exact paired wet changeover coils; heating hydraulics and reheat not admitted");
            MoistCoil.Validate(c);
            if(h.Humidifier is {} steam)
                Need(!steam.Evaporative&&steam.AfterHeating&&steam.AtomizationPump is null,"only declared downstream electric steam is supported in grouped physical authoring");
            deviceIds.Add(h.CoilId);deviceIds.Add(c.CoilId);
            if(c.Hydronic is {} d){HydronicCoil.Validate(d,c.MoistCoil!.WaterSide,true);deviceIds.Add(d.Distribution.Circulator.Id);deviceIds.Add(d.Distribution.Supply.Id);deviceIds.Add(d.Distribution.Return.Id);}
        }
        Need(deviceIds.All(Id)&&deviceIds.Distinct(StringComparer.Ordinal).Count()==deviceIds.Count,"duplicate physical equipment ID");
    }
    public sealed record HeatingAllocation(double AvailableKwh,double AhuDemandKwh,double AhuBudgetKwh,IReadOnlyDictionary<string,double> RoomDemandKwh,IReadOnlyDictionary<string,double> RoomBudgetKwh);
    public static HeatingAllocation AllocateHeating(double available,double ahuDemand,IReadOnlyDictionary<string,double> roomDemand)
    {
        Need(NN(available)&&NN(ahuDemand)&&roomDemand.Count>0&&roomDemand.All(x=>Id(x.Key)&&NN(x.Value)),"invalid shared heating demand");
        var total=ahuDemand+roomDemand.Values.Sum();Need(NN(total),"invalid total heating demand");
        var fraction=total>available?available/total:1d;
        return new(available,ahuDemand,ahuDemand*fraction,
            roomDemand.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal),
            roomDemand.ToDictionary(x=>x.Key,x=>x.Value*fraction,StringComparer.Ordinal));
    }
    public static Hour Plan(int step,IReadOnlyList<Branch> branches,Plant plant,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> owners,IReadOnlyDictionary<string,J2.DryCoilBoundary> boundaries)
    {
        Validate(branches,plant,zones,owners);
        Need(step>=0&&boundaries.Count==branches.Count&&boundaries.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.AhuId)),"exact complete same-hour AHU boundaries required");
        var ordered=branches.OrderBy(b=>b.AhuId,StringComparer.Ordinal).ToArray();
        var cold=ordered.Select(b=>MoistCoil.Plan(step,b.Cooling,boundaries[b.AhuId],1,plant.CoolingNominalKw)).ToArray();
        var hot=ordered.Select(b=>HeatingCoil.Plan(b.Heating,boundaries[b.AhuId],1,plant.HeatingAvailableKwh,0,plant.HeatingSupplyC,true)).ToArray();
        double[] Allocate(double[] demand,double available){var total=demand.Sum();Need(demand.All(NN)&&NN(total),"invalid trial demand");var scale=total>available?available/total:1;return demand.Select(q=>q*scale).ToArray();}
        var cooling=Allocate(cold.Select(t=>t.Receipt.GeneratorKwh).ToArray(),plant.CoolingNominalKw);
        var heating=Allocate(hot.Select((t,i)=>cold[i].Receipt.RequestedKwh>0?0:t.DeliveredKwh).ToArray(),plant.HeatingAvailableKwh);
        var results=new List<Trial>();
        for(int i=0;i<ordered.Length;i++)
        {
            var b=ordered[i];var boundary=boundaries[b.AhuId];
            var c=cooling[i]>0?MoistCoil.Plan(step,b.Cooling,boundary,1,cooling[i]):MoistCoil.Plan(step,b.Cooling with{MaximumKw=0},boundary,1,plant.CoolingNominalKw);
            // NominalGeneratorKw is the allocated branch view, not an installed second machine.
            var cr=c.Receipt with{RequestedKwh=cold[i].Receipt.RequestedKwh,NominalGeneratorKw=cooling[i],RemainingGeneratorKw=Math.Max(0,cooling[i]-c.Receipt.GeneratorKwh)};
            var h=HeatingCoil.Plan(b.Heating,boundary,1,heating[i],0,plant.HeatingSupplyC,true);
            var state=c.State;
            if(h.DeliveredKwh>0)state=state with{SupplyC=h.ActualSupplyCelsius,HeatingCoilKwh=h.DeliveredKwh};
            Need(cr.GeneratorKwh<=cooling[i]+1e-8&&h.GeneratorKwh<=heating[i]+1e-8&&!(h.DeliveredKwh>0&&cr.RequestedKwh>0)&&(!(state.CalendarOff||state.PhysicalNightPurge)||state==boundary.Passive),"invalid accepted branch trial");
            results.Add(new(b.AhuId,heating[i],cooling[i],h,cr,state));
        }
        var qh=results.Sum(t=>t.Heating.GeneratorKwh);var qc=results.Sum(t=>t.Cooling.GeneratorKwh);var e=qc/plant.Eer;
        Need(qh<=plant.HeatingAvailableKwh+1e-8&&qc<=plant.CoolingNominalKw+1e-8,"shared plant exceeded");
        return new(step,plant.HeatingId,plant.CoolingId,plant.HeatingAvailableKwh,plant.CoolingNominalKw,results,qh,qc,e,qc+e);
    }
}
