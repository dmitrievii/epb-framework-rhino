using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One constant-EER chiller with independently pumped, hydraulically decoupled secondary branches.
/// Explicit non-transferable reservations bound instantaneous concurrent power. The ideal header/branch
/// temperature control is an explicit boundary; no pressure-network or primary pump is inferred.</summary>
public static class SharedCooling
{
    public sealed record Branch(string ZoneId,double ReservedGeneratorKw,HydronicCooling.Declaration Physical);
    public sealed record Declaration(IReadOnlyList<Branch> Branches,string DecoupledHeaderEvidence)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public bool? DemandDrivenCapacity {get;init;}
    }
    public sealed record Hour(int PreparedHour,string GeneratorId,double NominalKw,double DurationHours,double GeneratorCoolingKwh,double CompressorElectricityKwh,double RejectionKwh,IReadOnlyDictionary<string,double> BranchGeneratorKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public CoolingCapacityDispatch.Allocation? DynamicAllocation {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public CoolingCoil.Receipt? AhuCoolingCoil {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<CoolingCoil.Receipt>? AhuCoolingCoils {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public FanCoil.SharedReceipt? FanCoils {get;init;}
    }
    static InvalidOperationException Hold(string text)=>new("REF15B4-HF1D-HOLD: "+text);
    static void Require(bool ok,string text){if(!ok)throw Hold(text);}
    public static IReadOnlyList<DirectCooling.Unit> Bind(EawCoolingSystemData d)
    {
        var s=d.SharedHydronicCooling??throw Hold("missing shared declaration");var g=d.Generator;var c=d.CoreDefinition;
        Require(s.Branches is {Count:>=1}&&(s.Branches.Count>1||s.DemandDrivenCapacity==true)&&!string.IsNullOrWhiteSpace(s.DecoupledHeaderEvidence)&&d.HydronicCooling is null&&d.HydronicCompressorEer is null&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null,"explicit decoupled branch scope required; no competing declaration");
        var bs=s.Branches;var zones=bs.Select(b=>b.ZoneId).ToArray();
        Require(zones.All(z=>!string.IsNullOrWhiteSpace(z))&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&d.ZoneIds.Count==zones.Length&&c.ZoneIds.Count==zones.Length&&zones.ToHashSet(StringComparer.Ordinal).SetEquals(d.ZoneIds.Select(z=>z.Value))&&d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds),"exact unique served zone roster required");
        var kw=g.RatedCapacityKilowatts;
        Require(double.IsFinite(kw)&&kw>0&&kw==c.NominalCoolingCapacityKilowatts&&kw==g.Machine.NominalCoolingCapacityKilowatts&&bs.All(b=>double.IsFinite(b.ReservedGeneratorKw)&&b.ReservedGeneratorKw>0)&&bs.Sum(b=>b.ReservedGeneratorKw)<=kw,"branch reservations exceed one generator rating or rating mismatch");
        Require(bs.All(b=>b.Physical is not null&&b.Physical.ReversibleHeatingGeneratorId is null&&b.Physical.RecoveryZoneId is null),"dedicated chiller and external branch distribution required");
        foreach(var b in bs)HydronicCooling.Validate(b.Physical);
        var ids=bs.SelectMany(b=>new[]{b.Physical.CircuitId,b.Physical.TerminalId,b.Physical.Distribution.Supply.Id,b.Physical.Distribution.Return.Id,b.Physical.Distribution.Circulator.Id}).Append(g.Machine.Id).ToArray();
        Require(ids.All(id=>!string.IsNullOrWhiteSpace(id))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate physical equipment ID");
        // Each branch uses the existing R7H4 operator as a RESERVED CAPACITY VIEW of the
        // same generator, not a separately installed generator. No branch may use another's budget.
        return bs.Select(b=>{
            var z=d.ZoneIds.Where(x=>x.Value==b.ZoneId).ToArray();var cap=b.ReservedGeneratorKw;
            var slice=d with{ZoneIds=z,SharedHydronicCooling=null,HydronicCooling=b.Physical,CoreDefinition=c with{ZoneIds=z,NominalCoolingCapacityKilowatts=cap},Generator=g with{RatedCapacityKilowatts=cap,Machine=g.Machine with{NominalCoolingCapacityKilowatts=cap}}};
            var binding=HydronicCooling.Bind(slice);
            return new DirectCooling.Unit(b.ZoneId,g.Machine.Id,cap,g.DeclaredEerOrCop!.Value,binding.Snapshot.Plants.Single().Plant){Hydronic=binding,SharedGeneratorCapacityKw=kw,DemandDrivenCapacity=s.DemandDrivenCapacity==true};
        }).ToArray();
    }
    // A branch regulator may raise its water setpoint within its declared range to
    // respect its reserved instantaneous chiller power. Only the exact existing
    // R7H4 capacity rejection is recoverable; all other source failures propagate.
    public static HydronicCooling.Probe Preview(DirectCooling.Unit unit,double dt,double outside,double room,double ceilingWatts)
    {
        var b=unit.Hydronic??throw Hold("missing branch binding");var p=b.Physical;
        HydronicCooling.Probe? Try(double supply)
        {
            try
            {
                var t=HydronicCooling.Preview(b.Snapshot,p with{SupplyCelsius=supply},dt,outside,room,ceilingWatts);
                return t.Distribution is {OnHours:>0} r&&t.GeneratorKwh/r.OnHours>unit.CapacityKw+1e-8?null:t;
            }
            catch(InvalidOperationException e) when(e.Message=="R7H4: Instantaneous generator capacity exceeded: "+p.CircuitId){return null;}
        }
        var initial=Try(p.SupplyCelsius);if(initial is not null)return initial with{ReservationLimited=false};
        var lo=p.SupplyCelsius;var hi=p.MaximumSupplyCelsius;var safe=Try(hi);
        if(safe is null)return HydronicCooling.Preview(b.Snapshot,p with{SupplyCelsius=hi},dt,outside,room,0) with{ReservationLimited=true};
        // Conservative feasible-side search; no extrapolation below the original setpoint.
        for(int i=0;i<12;i++){var mid=(lo+hi)/2;var trial=Try(mid);if(trial is null)lo=mid;else{hi=mid;safe=trial;}}
        return safe with{ReservationLimited=true};
    }
    public static Hour Settle(int hour,IReadOnlyList<DirectCooling.Unit> units,IReadOnlyList<DirectCooling.Hour> rows,double dt)
    {
        Require(units.Count>=1&&(units.Count>1||units[0].DemandDrivenCapacity)&&rows.Count==units.Count&&double.IsFinite(dt)&&dt>0,"incomplete accepted shared hour");
        var id=units[0].ReceiptId;var cap=units[0].SharedGeneratorCapacityKw??throw Hold("missing common rating");
        Require(units.All(u=>u.ReceiptId==id&&u.SharedGeneratorCapacityKw==cap&&u.Eer==units[0].Eer)&&units.Sum(u=>u.CapacityKw)<=cap,"inconsistent common generator budget");
        var byZone=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var u in units)
        {
            var r=rows.Single(x=>x.ZoneId==u.ZoneId);var h=r.Hydronic??throw Hold("missing branch receipt");var q=h.GeneratorCoolingKwh;
            Require(r.PreparedHour==hour&&r.ReceiptId==id&&r.SharedGeneratorAllocation==true&&double.IsFinite(q)&&q>=0&&q<=u.CapacityKw*dt+1e-8&&Math.Abs(r.ElectricityKwh-q/u.Eer)<1e-8&&Math.Abs(r.HeatRejectionKwh-q-r.ElectricityKwh)<1e-8,"branch power or first law mismatch");
            if(h.Distribution is {OnHours:>0} p)Require(p.OnHours<=dt+1e-8&&q/p.OnHours<=u.CapacityKw+1e-7,"branch instantaneous power exceeds reservation");
            byZone.Add(u.ZoneId,q);
        }
        var total=byZone.Values.Sum();var electricity=rows.Sum(x=>x.ElectricityKwh);var rejection=rows.Sum(x=>x.HeatRejectionKwh);
        Require(total<=cap*dt+1e-8&&Math.Abs(electricity-total/units[0].Eer)<1e-8&&Math.Abs(rejection-total-electricity)<1e-8,"shared generator power or energy mismatch");
        return new(hour,id,cap,dt,total,electricity,rejection,byZone);
    }
}
