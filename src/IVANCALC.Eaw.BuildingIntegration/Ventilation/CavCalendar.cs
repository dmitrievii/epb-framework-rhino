using IVANCALC.Eaw.Normative.At2025.H5057_1;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
namespace IVANCALC.Eaw.BuildingIntegration;
/// <summary>Isolated calendar/pressure-network execution; not ordinary Calculate admission.</summary>
public static class CavCalendar
{
    public sealed record Branch(string ZoneId,bool Enabled,double SupplyM3H,double ExtractM3H);
    public sealed record Hour(string AhuId,int YearHour,bool Enabled,IReadOnlyList<Branch> Branches,J.Result? ActiveNetwork)
    {
        public double SupplyM3H=>Branches.Sum(b=>b.SupplyM3H);
        public double ExtractM3H=>Branches.Sum(b=>b.ExtractM3H);
        public double FanElectricKwh=>ActiveNetwork?.TotalFanElectricKwh??0;
    }
    private static void Need(bool condition,string detail)
    {if(!condition)throw new InvalidOperationException("HF7HF1C-CAV-HOLD: "+detail);}
    public static bool[][] Compile(H5057CommonCavCalendar calendar,IReadOnlyList<string> zoneIds,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        Need(annualHours==8760,"explicit mapping required for leap or nonstandard year");
        calendar.ValidateStructure(zoneIds);
        var result=Enumerable.Range(0,8760).Select(_=>new bool[zoneIds.Count]).ToArray();
        int offset=0;
        for(int month=0;month<12;month++)
        {
            for(int z=0;z<zoneIds.Count;z++)
            foreach(var interval in calendar.Branches.Single(b=>b.ZoneId==zoneIds[z]).Months[month])
            {
                Need(interval.StartHour==Math.Truncate(interval.StartHour)&&interval.EndHour==Math.Truncate(interval.EndHour),"fractional-hour intervals require subhour execution");
                for(int h=(int)interval.StartHour;h<(int)interval.EndHour;h++)result[offset+h][z]=true;
            }
            offset+=DateTime.DaysInMonth(2001,month+1)*24;
        }
        return result;
    }
    /// <summary>Ideal shut-off of paired terminal and return paths; no invented pressure on isolated nodes.
    /// Existing J pressure/energy operator is the sole active solver. Exact CAV targets must be attained.</summary>
    public static IReadOnlyList<Hour> Execute(J.FrozenNetwork network,H5057CommonCavCalendar calendar,
        IReadOnlyDictionary<string,double> fixedSupplyM3H,double minimumOutdoorFraction,int annualHours=8760)
    {
        J.Validate(network);
        var zones=network.Nodes.Where(n=>n.Kind==J.NodeKind.Zone).ToArray();
        var ids=zones.Select(z=>z.ZoneId!).ToArray();
        Need(ids.ToHashSet(StringComparer.Ordinal).SetEquals(fixedSupplyM3H.Keys)&&fixedSupplyM3H.Values.All(x=>double.IsFinite(x)&&x>0),"positive fixed design flow for exact zone roster required");
        Need(double.IsFinite(minimumOutdoorFraction)&&minimumOutdoorFraction>0&&minimumOutdoorFraction<=1,"positive outdoor fraction required");
        foreach(var z in zones)
        {
            var edges=network.Ducts.Where(d=>d.From==z.Id||d.To==z.Id).ToArray();
            Need(edges.Length==2&&edges.Count(d=>d.To==z.Id&&d.Kind==J.PathKind.TerminalVav&&d.DesignOpening>0)==1&&edges.Count(d=>d.From==z.Id&&d.Kind==J.PathKind.Return&&d.DesignOpening>0)==1&&!network.Fans.Any(f=>f.From==z.Id||f.To==z.Id),"only directly paired supply and return isolation qualified: "+z.ZoneId);
        }
        var mask=Compile(calendar,ids,annualHours);
        var cache=new Dictionary<string,J.Result>(StringComparer.Ordinal);
        var output=new Hour[annualHours];
        for(int h=0;h<annualHours;h++)
        {
            var on=mask[h];var active=zones.Where((_,i)=>on[i]).ToArray();
            if(active.Length==0){output[h]=new(network.AhuId,h,false,ids.Select(id=>new Branch(id,false,0,0)).ToArray(),null);continue;}
            var excluded=zones.Where((_,i)=>!on[i]).Select(z=>z.Id).ToHashSet(StringComparer.Ordinal);
            var key=string.Concat(on.Select(v=>v?'1':'0'));
            var reduced=network with {Nodes=network.Nodes.Where(n=>!excluded.Contains(n.Id)).ToArray(),Ducts=network.Ducts.Where(d=>!excluded.Contains(d.From)&&!excluded.Contains(d.To)).ToArray()};
            if(!cache.TryGetValue(key,out var result))
            {
                var targets=active.ToDictionary(z=>z.ZoneId!,z=>fixedSupplyM3H[z.ZoneId!],StringComparer.Ordinal);
                result=J.Dispatch(reduced,new J.Demand("SITE",h,1,targets.Values.Sum(),minimumOutdoorFraction,targets,null,"MODEL:HF7HF1C:"+calendar.SourceId));
                cache.Add(key,result);
            }
            result=result with{Hour=h};
            var branches=zones.Select((z,i)=>
            {
                if(!on[i])return new Branch(z.ZoneId!,false,0,0);
                var supply=result.Flow(reduced.Ducts.Single(d=>d.To==z.Id&&d.Kind==J.PathKind.TerminalVav).Id);
                var extract=result.Flow(reduced.Ducts.Single(d=>d.From==z.Id&&d.Kind==J.PathKind.Return).Id);
                var target=fixedSupplyM3H[z.ZoneId!];
                Need(Math.Abs(supply-target)<=1e-3&&Math.Abs(extract-target)<=1e-3,"fixed CAV setpoint not attained: "+z.ZoneId);
                return new Branch(z.ZoneId!,true,supply,extract);
            }).ToArray();
            Need(Math.Abs(branches.Sum(b=>b.SupplyM3H)-result.SupplyM3H)<=1e-3&&Math.Abs(branches.Sum(b=>b.ExtractM3H)-result.ExtractM3H)<=1e-3,"branch/plant conservation failed");
            output[h]=new(network.AhuId,h,true,branches,result);
        }
        return output;
    }
    /// <summary>Adapt the qualified paired-branch calendar to the coupled Stage J receipt.
    /// A closed path has zero flow but no solved pressure. An off plant has no pressure solution.</summary>
    public static J.Result ResolveOperatingPoint(J.FrozenNetwork network,J.Demand demand)
    {
        J.Validate(network);
        var zones=network.Nodes.Where(n=>n.Kind==J.NodeKind.Zone).ToArray();
        var targets=demand.ZoneMinimumSupplyM3H;
        Need(demand.FixedCavCalendar&&demand.Scenario=="SITE"&&demand.DurationHours==1&&demand.RequiredOutdoorFraction==1&&demand.OpeningOverrides is null,"only explicit hourly full-outdoor fixed CAV qualified");
        Need(zones.Select(z=>z.ZoneId!).ToHashSet(StringComparer.Ordinal).SetEquals(targets.Keys)&&targets.Values.All(x=>double.IsFinite(x)&&x>=0)&&Math.Abs(targets.Values.Sum()-demand.RequiredTotalSupplyM3H)<1e-8,"inconsistent fixed CAV targets");
        foreach(var z in zones)
        {
            var edges=network.Ducts.Where(d=>d.From==z.Id||d.To==z.Id).ToArray();
            Need(edges.Length==2&&edges.Count(d=>d.To==z.Id&&d.Kind==J.PathKind.TerminalVav&&d.DesignOpening>0)==1&&edges.Count(d=>d.From==z.Id&&d.Kind==J.PathKind.Return&&d.DesignOpening>0)==1&&!network.Fans.Any(f=>f.From==z.Id||f.To==z.Id),"only paired supply/return isolation qualified: "+z.ZoneId);
        }
        var excluded=zones.Where(z=>targets[z.ZoneId!]==0).Select(z=>z.Id).ToHashSet(StringComparer.Ordinal);
        if(excluded.Count==zones.Length)return new J.Result(network.AhuId,demand.Scenario,demand.Hour,0,0,0,0,0,0,0,0,0,new Dictionary<string,double>(),Array.Empty<J.PathReceipt>(),0,"CAV_CALENDAR_OFF") {CalendarOff=true,CalendarIsolatedDuctIds=network.Ducts.Select(d=>d.Id).ToArray()};
        var reduced=network with{Nodes=network.Nodes.Where(n=>!excluded.Contains(n.Id)).ToArray(),Ducts=network.Ducts.Where(d=>!excluded.Contains(d.From)&&!excluded.Contains(d.To)).ToArray()};
        var active=targets.Where(x=>x.Value>0).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        var result=J.Dispatch(reduced,demand with{ZoneMinimumSupplyM3H=active});
        foreach(var z in zones.Where(z=>!excluded.Contains(z.Id)))
        {
            var supply=result.Flow(reduced.Ducts.Single(d=>d.To==z.Id&&d.Kind==J.PathKind.TerminalVav).Id);
            var extract=result.Flow(reduced.Ducts.Single(d=>d.From==z.Id&&d.Kind==J.PathKind.Return).Id);
            Need(Math.Abs(supply-targets[z.ZoneId!])<=1e-3&&Math.Abs(extract-targets[z.ZoneId!])<=1e-3,"fixed CAV setpoint not attained: "+z.ZoneId);
        }
        return result with{CalendarIsolatedDuctIds=network.Ducts.Where(d=>excluded.Contains(d.From)||excluded.Contains(d.To)).Select(d=>d.Id).ToArray()};
    }
    /// <summary>Map the accepted network receipt onto the independent exterior pressure frame.
    /// Natural paths survive fan-off; no parallel mechanical source is admitted.
    /// Source-year hour is explicit, including an initialization replay supplied by the caller.</summary>
    public static V.Input MechanicalBoundary(Hour hour,V.Input exterior,string ahuId)
    {
        Need(exterior.Hour==hour.YearHour&&exterior.Scenario=="SITE"&&hour.AhuId==ahuId&&(!hour.Enabled||hour.ActiveNetwork?.AhuId==ahuId),"mismatched year hour, scenario or plant identity");
        Need(double.IsFinite(exterior.ReferenceDensityKgM3)&&exterior.ReferenceDensityKgM3>0,"invalid exterior reference density");
        Need(exterior.PrescribedPaths is not null&&exterior.PrescribedPaths.All(p=>p.Category is not (V.PathCategory.MechanicalSupply or V.PathCategory.MechanicalExtract)||p.SignedMassKgH==0),"competing mechanical flow owner");
        var b=hour.Branches.Single(x=>x.ZoneId==exterior.ZoneId);
        var prefix="HF7HF1C:"+ahuId+":"+b.ZoneId;
        var paths=exterior.PrescribedPaths!.Where(p=>p.Category is not (V.PathCategory.MechanicalSupply or V.PathCategory.MechanicalExtract));
        return exterior with {PrescribedPaths=paths.Concat(new[]{new V.MechanicalPath(prefix+":SUPPLY",V.PathCategory.MechanicalSupply,b.SupplyM3H*exterior.ReferenceDensityKgM3,"MODEL:"+prefix),new V.MechanicalPath(prefix+":EXTRACT",V.PathCategory.MechanicalExtract,-b.ExtractM3H*exterior.ReferenceDensityKgM3,"MODEL:"+prefix)}).ToArray()};
    }

}
