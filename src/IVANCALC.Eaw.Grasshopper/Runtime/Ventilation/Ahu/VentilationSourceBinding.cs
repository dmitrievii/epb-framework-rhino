using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Source routing only: no new fan, pressure network, or normative equation.</summary>
public static class VentilationSourceBinding
{
    public sealed record Branch(VentilationDefinition Ventilation, double? DesignFlow);
    private static bool Positive(double? x)=>x is double q && double.IsFinite(q) && q>0;
    private static bool Close(double a,double b)=>Math.Abs(a-b)<=Math.Max(1e-8,Math.Abs(b)*1e-10);
    private static InvalidOperationException Hold(string message)=>new("REF14C8-RLT-OWNERSHIP-HOLD: "+message);
    private static bool PureLe(EawRltSystemData d)=>d.SystemKind==H5057SystemKind.AirRenewal && d.Conditioning==H5057ConditioningKind.None &&
        (d.Humidifier is null || d.Humidifier.Kind==H5057HumidifierKind.None) && d.AirHeating is null && d.FrostProtection is null;

    // A user-specified System Set flow is a total, not a separate rating for each
    // exact usage-profile partition. Preserve the resolved automatic flow proportions.
    public static IReadOnlyDictionary<string,double> PartitionCustomFlow(IReadOnlyList<EawVentilation> ventilation,
        IReadOnlyList<EawRltSystem> rlt,double total) => PartitionCustomFlow(ventilation,rlt,total,false);

    internal static IReadOnlyDictionary<string,double> PartitionCustomFlow(IReadOnlyList<EawVentilation> ventilation,
        IReadOnlyList<EawRltSystem> rlt,double total,bool canonicalProcessProjection)
    {
        if(!Positive(total))throw Hold("invalid common design flow");
        var rows=ventilation.Select(v=>v.CoreVentilation??throw Hold("missing ventilation source")).ToArray();
        if(rows.Length<2||rows.Any(v=>v.Mode==VentilationMode.Natural || !Positive(v.MechanicalAirFlowCubicMetresPerHour)||v.NightVentilationAvailable) ||
            rows.SelectMany(v=>v.ZoneIds).Distinct().Count()!=rows.Sum(v=>v.ZoneIds.Count) || rows.Select(v=>v.Id).Distinct().Count()!=rows.Length || rlt.Count!=rows.Length ||
            rlt.Any(r=>r.Data is not {} d || (!canonicalProcessProjection && !PureLe(d)) || rows.Count(v=>v.ZoneIds.ToHashSet().SetEquals(d.ZoneIds))!=1) ||
            rows.Any(v=>rlt.Count(r=>r.Data is {} d && v.ZoneIds.ToHashSet().SetEquals(d.ZoneIds))!=1))
            throw Hold("multiple usage partitions require disjoint pure air-renewal sources and positive resolved default flow proportions");
        if(canonicalProcessProjection && rows.Any(v=>v.ZoneIds.Count!=1))
            throw Hold("canonical shared process projection currently requires one zone per use branch; no full design flow per zone");
        var sum=rows.Sum(v=>v.MechanicalAirFlowCubicMetresPerHour!.Value);
        if(!double.IsFinite(sum)||sum<=0)throw Hold("invalid automatic flow sum");
        var result=rows.ToDictionary(v=>v.Id.Value,v=>total*(v.MechanicalAirFlowCubicMetresPerHour!.Value/sum),StringComparer.Ordinal);
        if(result.Values.Any(x=>!Positive(x))||!Close(result.Values.Sum(),total))throw Hold("nonconservative flow partition");
        return result;
    }

    // The same declared physical design flow is expressed in m³/h by
    // H5057 and in m³/s by the hourly zone solver. Keep independently
    // declared branches. Do not divide their common owner a second time.
    public static IReadOnlyDictionary<string,double> SharedDesignFlows(EawBuildingSystems systems)
    {
        var result=new Dictionary<string,double>(StringComparer.Ordinal);
        var ventilation=systems.Ventilation.Where(x=>!x.IsPlaceholder&&x.CoreVentilation is not null)
            .Select(x=>x.CoreVentilation!).ToArray();
        foreach(var unit in systems.Rlt)
        {
            if(unit.IsPlaceholder||unit.Data is not {CanonicalSharedProcessProjection:true} data)continue;
            foreach(var branch in Bind(data,ventilation))
            {
                var id=branch.Ventilation.ZoneIds.Single().Value;
                if(!result.TryAdd(id,branch.DesignFlow!.Value/3600.0))
                    throw Hold("multiple physical air owners for "+id);
            }
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(result);
    }

    // The RLT source may cover several independently authored ventilation branches.
    // Never replicate its total maximum in every H5057 row. Only the linear LE
    // branch can use explicitly declared branch flows for settlement. Shared process
    // projections may preserve the branch contract but remain source-open.
    public static IReadOnlyList<Branch> Bind(EawRltSystemData data,IReadOnlyList<VentilationDefinition> ventilation)
    {
        var zones=data.ZoneIds.ToHashSet();
        var matches=ventilation.Where(v=>v.ZoneIds.Any(zones.Contains)).ToArray();
        if(zones.Count==0||zones.Count!=data.ZoneIds.Count||matches.Length==0||matches.Any(v=>v.Mode==VentilationMode.Natural)||
            matches.Select(v=>v.Id).Distinct().Count()!=matches.Length||matches.SelectMany(v=>v.ZoneIds).Distinct().Count()!=matches.Sum(v=>v.ZoneIds.Count)||
            !zones.SetEquals(matches.SelectMany(v=>v.ZoneIds)))throw Hold("RLT must cover exactly the disjoint mechanical ventilation roster");
        if(data.CanonicalSharedProcessProjection && (matches.Length<2||data.SourceInputsClosed||data.SystemKind is not (H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess)))
            throw Hold("shared process projection must remain source-open and cover multiple use branches");
        if(matches.Length==1)return new[]{new Branch(matches[0],data.DesignAirFlowCubicMetresPerHour)};
        if((!PureLe(data)&&!data.CanonicalSharedProcessProjection)||matches.Any(v=>v.NightVentilationAvailable||v.ZoneIds.Count!=1||!Positive(v.MechanicalAirFlowCubicMetresPerHour))||!Positive(data.DesignAirFlowCubicMetresPerHour))
            throw Hold("shared RLT requires explicit single-zone branch ratings and a common pure LE maximum");
        var total=matches.Sum(v=>v.MechanicalAirFlowCubicMetresPerHour!.Value);
        if(!Close(total,data.DesignAirFlowCubicMetresPerHour!.Value))throw Hold("branch design flows do not reconcile to the common RLT maximum");
        return matches.Select(v=>new Branch(v,v.MechanicalAirFlowCubicMetresPerHour)).ToArray();
    }
}
