using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One Table62/Eq259 purchase per physical electric steam AHU, with
/// branch accounting by the actual useful steam energy. No carrier relabelling.
/// The physical capacity/installed device handoff remains V/M responsibility.</summary>
public static class H5056SharedElectricSteam
{
    public sealed record Branch(H5057ZoneResult Result,H5057RltDefinition Definition);
    public sealed record ZoneShare(ZoneId ZoneId,MonthlyValues<EnergyKWh> Electricity,MonthlyValues<EnergyKWh> HeatingFan);
    public sealed record Owner(string OwnerKey,MonthlyValues<EnergyKWh> Useful,MonthlyValues<EnergyKWh> Electricity,
        MonthlyValues<EnergyKWh> HeatingFan,IReadOnlyList<ZoneShare> Shares,string Source,bool SourceInputsClosed);
    private static void Need(bool b,string detail){if(!b)throw new InvalidOperationException("MONTHLY-ELECTRIC-STEAM-HOLD: "+detail);}
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static bool Energy(MonthlyValues<EnergyKWh> x)=>x.ToArray().All(v=>double.IsFinite(v)&&v>=0);
    public static IReadOnlyList<Owner> Calculate(H5057RltResult rlt,IReadOnlyList<Branch> branches)
    {
        Need(rlt.SourceSurfaceClosed&&rlt.IsCalculated&&branches.Count>0&&rlt.Zones.Count==branches.Count&&
            branches.All(b=>b.Result.SourceInputsClosed&&b.Definition.SourceInputsClosed&&rlt.Zones.Contains(b.Result)&&
                rlt.OperatingPeriods.Count(p=>p.ZoneId==b.Result.ZoneId&&p.SourceInputsClosed)==1),
            "actual complete source-closed H5057 treatment and periods required");
        return Core(branches,true);
    }
    public static IReadOnlyList<Owner> CalculateOperator(IReadOnlyList<Branch> branches)
    {
        Need(branches.All(b=>!b.Result.SourceInputsClosed&&!b.Definition.SourceInputsClosed),"operator-only source-open fixture required");
        return Core(branches,false);
    }
    private static IReadOnlyList<Owner> Core(IReadOnlyList<Branch> branches,bool sourceClosed)
    {
        Need(branches.Count>0&&branches.Select(b=>b.Result.ZoneId).Distinct().Count()==branches.Count&&
            branches.Select(b=>b.Result.VentilationId).Distinct().Count()==branches.Count&&
            branches.All(b=>b.Result.VentilationId==b.Definition.VentilationId&&b.Definition.SharedFanOwner is not null&&
                b.Result.SystemKind==b.Definition.SystemKind&&b.Result.Conditioning==b.Definition.Conditioning&&
                Energy(b.Result.UsefulHumidification)&&Energy(b.Result.FanFinalEnergyHeating)),"exact unique AHU branch identities required");
        var row=H5056HumidificationCatalog.ResolveTable62(H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance);
        Need(row.Carrier==H5056HumidificationFinalEnergyCarrier.Electricity,"electric Table62 row required");
        var output=new List<Owner>();
        foreach(var g in branches.GroupBy(b=>b.Definition.SharedFanOwner!.OwnerKey,StringComparer.Ordinal))
        {
            var ids=g.Select(b=>b.Result.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
            Need(g.Key.StartsWith("RLT:AHU:",StringComparison.Ordinal)&&g.All(b=>
                b.Definition.SharedFanOwner!.ZoneIds.Count==ids.Count&&b.Definition.SharedFanOwner.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(ids)&&
                b.Definition.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                    SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true}),
                "one exact electric steam owner and complete branch roster required");
            foreach(var b in g)b.Definition.Humidifier!.Validate();
            var useful=V(m=>g.Sum(b=>b.Result.UsefulHumidification[m]));
            var final=V(m=>K.SteamHumidificationFinalEnergy(useful[m],row.EndEnergyFactor));
            var fan=V(m=>g.Sum(b=>b.Result.FanFinalEnergyHeating[m]));
            var shares=g.Select(b=>new ZoneShare(b.Result.ZoneId,V(m=>useful[m]>0?final[m]*b.Result.UsefulHumidification[m]/useful[m]:0),b.Result.FanFinalEnergyHeating)).ToArray();
            Need(Enumerable.Range(0,12).All(m=>Near(shares.Sum(s=>s.Electricity[m]),final[m])&&Near(shares.Sum(s=>s.HeatingFan[m]),fan[m])),"owner steam/fan allocation not conserved");
            output.Add(new(g.Key,useful,final,fan,shares,row.Source+"; Eq259; no cooling-period fan purchase",sourceClosed));
        }
        return output.AsReadOnly();
    }
}
