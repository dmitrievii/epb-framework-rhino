namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Opt-in demand discovery for a constant-EER shared chiller with decoupled secondary
/// branches. First provisional thermal loads allocate an instantaneous capacity budget, frozen
/// for the remaining Picard iterations. No primary network or subhour redistribution is inferred.</summary>
public static class CoolingCapacityDispatch
{
    public sealed record Allocation(IReadOnlyDictionary<string,double> DiscoveryRoomRequestKw,
        IReadOnlyDictionary<string,double> DesiredOnCycleKw,IReadOnlyDictionary<string,double> BranchCapacityKw);
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("REF15B4-HF1E-HOLD: "+message);}

    public static DirectCooling.Unit WithCapacity(DirectCooling.Unit unit,double kw)
    {
        Require(unit.DemandDrivenCapacity&&unit.SharedGeneratorCapacityKw is double cap&&double.IsFinite(kw)&&kw>=0&&kw<=cap&&unit.Hydronic is not null,"invalid dynamic view");
        if(kw==0)return unit with{CapacityKw=0}; // zero ceiling is probed with the original valid snapshot
        var b=unit.Hydronic!;
        var plant=unit.Plant with{Generators=unit.Plant.Generators.Select(g=>g with{CoolingPerformance=g.CoolingPerformance! with{ConstantCapacityKw=kw}}).ToArray()};
        var old=b.Snapshot;
        Require(old.AuthoredGraph is not null&&old.AuthoredProjection is not null&&old.PreparedPlant is null,"unexpected prepared or unresolved branch view");
        var snap=EquipmentAdmission.Inspect(old.AuthoredGraph!,old.AuthoredProjection!,old.Plants.Select(p=>p with{Plant=plant}),old.Storage,old.Curves,old.AcceptedCircuitReferences,"REF15B4HF1E:CAPACITY_VIEW");
        Require(snap.Issues.Length==0,"unresolved allocated branch view");
        return unit with{CapacityKw=kw,Plant=plant,Hydronic=b with{Snapshot=snap}};
    }

    public static Allocation Allocate(IReadOnlyList<DirectCooling.Unit> units,
        IReadOnlyDictionary<string,HydronicCooling.Probe> discovery,IReadOnlyDictionary<string,double> signedDeliveredWatts,double? remainingCapacityKw=null)
    {
        Require(units.Count>=1&&units.All(u=>u.DemandDrivenCapacity&&u.SharedGeneratorCapacityKw==units[0].SharedGeneratorCapacityKw&&u.ReceiptId==units[0].ReceiptId),"one dynamic generator required");
        var rating=units[0].SharedGeneratorCapacityKw!.Value;
        var cap=remainingCapacityKw??rating;
        Require(double.IsFinite(cap)&&cap>=0&&cap<=rating,"invalid remaining shared budget");
        var ids=units.Select(u=>u.ZoneId).OrderBy(z=>z,StringComparer.Ordinal).ToArray();
        Require(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&double.IsFinite(rating)&&rating>0,"invalid common rating/roster");
        var requests=new Dictionary<string,double>(StringComparer.Ordinal);var targets=new Dictionary<string,double>(StringComparer.Ordinal);var weights=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var z in ids)
        {
            var d=discovery[z];var w=signedDeliveredWatts[z];
            Require(double.IsFinite(w)&&double.IsFinite(d.DurationHours)&&d.DurationHours>0&&double.IsFinite(d.AvailableRoomKwh)&&d.AvailableRoomKwh>=0&&double.IsFinite(d.GeneratorKwh)&&d.GeneratorKwh>=0,"invalid discovery receipt");
            var demand=Math.Max(0,-w)/1000d;requests.Add(z,demand);
            Require(demand*d.DurationHours<=d.AvailableRoomKwh+1e-8,"discovery demand exceeds trial capacity");
            var target=demand>1e-10&&d.Distribution is {OnHours:>0} p&&d.AvailableRoomKwh>0?Math.Min(cap,d.GeneratorKwh/p.OnHours):0;
            var weight=target>0?demand*d.GeneratorKwh/d.AvailableRoomKwh:0;
            Require(double.IsFinite(target)&&target>=0&&double.IsFinite(weight)&&weight>=0,"invalid allocation inputs");
            targets.Add(z,target);weights.Add(z,weight);
        }
        // Weighted capped proportional allocation (water filling). Demand is the mean
        // generator request; the cap is the instantaneous feasible on-cycle power.
        var allocated=ids.ToDictionary(z=>z,z=>0d,StringComparer.Ordinal);var remaining=cap;
        var active=ids.Where(z=>targets[z]>0&&weights[z]>0).ToList();
        while(active.Count>0&&remaining>0)
        {
            var sum=active.Sum(z=>weights[z]);Require(double.IsFinite(sum)&&sum>0,"invalid allocation weight sum");
            var saturated=active.Where(z=>targets[z]<=remaining*(weights[z]/sum)).ToArray();
            if(saturated.Length==0)
            {
                foreach(var z in active)allocated[z]=Math.Min(targets[z],remaining*(weights[z]/sum));
                break;
            }
            foreach(var z in saturated){allocated[z]=targets[z];remaining=Math.Max(0,remaining-targets[z]);active.Remove(z);}
        }
        // Round towards feasibility: HF1D's accepted common capacity check is exact.
        var total=allocated.Values.Sum();if(total>cap){var last=ids.Last(z=>allocated[z]>0);allocated[last]=Math.Max(0,allocated[last]-(total-cap)-Math.Abs(cap)*1e-15);}
        Require(allocated.Values.Sum()<=cap&&allocated.All(x=>x.Value>=0&&x.Value<=targets[x.Key]),"infeasible capacity assignment");
        return new(requests,targets,allocated);
    }
}
