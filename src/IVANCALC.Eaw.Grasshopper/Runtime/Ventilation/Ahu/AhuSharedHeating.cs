using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using System.Text.Json;
using GH_IO.Serialization;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Ordinary shared hourly boiler authoring. Existing zone roster owns connections;
/// explicit relative controller weights are normalized once. No national per-zone rating changes.</summary>
public static class AhuSharedHeating
{
    const string Source="MODEL:ZONE_MANAGER:SHARED_HOURLY_HEATING";
    public static bool IsApplicable(EawBuildingSystems s)=>IsPhysicalRatingApplicable(s) && s.Heating[0].Data!.ZoneIds.Count>1;
    // The single-zone district import needs an explicit physical nameplate, not the
    // multi-zone statutory upstream-installation adapter. Keep those gates separate.
    internal static bool IsPhysicalRatingApplicable(EawBuildingSystems s)=>(s.PassiveAhuCoupling || AhuProfileSources.IsGroupAirOnly(s)) && s.Heating.Count==1 &&
        s.Heating[0].Data is {ZoneIds.Count:>0,ResolvedGenerationPlant:{Control.Mode:"Single",Generators.Count:1}} d &&
        d.ResolvedGenerationPlant.Generators[0] is {ServesHeating:true,En15316Part4Boiler:null} g && HeatingCoil.SupportsSource(g) &&
        (d.ZoneIds.Count>1 || HeatingCoil.IsDistrictImport(g));
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan p,double? nominal,IReadOnlyDictionary<string,double> weights)
    {
        if(p.Systems is not {} s||!IsPhysicalRatingApplicable(s)||p.IsPlaceholder)throw new InvalidOperationException("Shared hourly nameplate requires one resolved standard gas boiler or district building-import source with a valid connected zone roster.");
        if(nominal is double n&&(!double.IsFinite(n)||n<=0)||weights.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<=0))throw new ArgumentException("Invalid shared heating declaration.");
        if(s.HourlySourceCouplingLinks.Count>0)throw new InvalidOperationException("Competing shared heating allocation authority.");
        if(nominal is null && weights.Count==0)return p;
        var entry=s.Heating.Single();var d=entry.Data!;var plant=d.ResolvedGenerationPlant!;var g=plant.Generators.Single();
        if(nominal is double rating)
        {
            if(g.RatedThermalPowerKilowatts is double existing && existing!=rating)throw new InvalidOperationException("Competing generator nameplate.");
            var frozen=plant with{Generators=new[]{g with{RatedThermalPowerKilowatts=rating,Provenance=Source+"; "+g.Provenance}}};
            UniversalGenerationRuntime.Validate(frozen);
            d=d with{Generator=d.Generator with{RatedPowerKilowatts=rating},ResolvedGenerationPlant=frozen};
        }
        var links=Array.Empty<EawSourceLink>();
        if(d.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(weights.Keys))
        {
            var scale=weights.Values.Max();var total=weights.Values.Sum(w=>w/scale);
            var link=new EawSourceLink(0,weights.OrderBy(x=>x.Key,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>(x.Value/scale)/total,StringComparer.Ordinal),Source);
            link.Validate();links=new[]{link};
        }
        var dhw=s.Dhw;
        if(g.ServesDhw && HeatingCoil.IsDistrictImport(g))
        {
            // Validate every normative recipient against the original physical owner before rebinding its nameplate reference.
            SharedDhw.ValidateRows(s,entry.Data!);
            dhw=dhw.Select(row=>{var data=row.Data! with{Generator=d.Generator};return row with{Data=data,ValueFingerprint=EawFingerprint.Of(data)};}).ToArray();
        }
        var next=s with{Dhw=dhw,Heating=new[]{entry with{Data=d,ValueFingerprint=EawFingerprint.Of(d)}},HourlySourceCouplingLinks=links,
            ValueFingerprint=EawFingerprint.Of(new{Base=s.ValueFingerprint,nominal,Weights=weights.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray()})};
        return p with{Systems=next,ValueFingerprint=EawFingerprint.Of(new{Base=p.ValueFingerprint,Systems=next.ValueFingerprint})};
    }
    public static void WriteDeclaration(GH_IWriter w,int i,double? nominal,IReadOnlyDictionary<string,double> weights)
    {
        if(nominal.HasValue)w.SetString($"StageGSystemSet{i}SharedHourlyHeatingNominal",JsonSerializer.Serialize(nominal.Value));
        if(weights.Count>0)w.SetString($"StageGSystemSet{i}SharedHourlyHeatingWeights",JsonSerializer.Serialize(weights));
    }
    public static (double?,Dictionary<string,double>) ReadDeclaration(GH_IReader r,int i)
    {
        var nk=$"StageGSystemSet{i}SharedHourlyHeatingNominal";var wk=$"StageGSystemSet{i}SharedHourlyHeatingWeights";
        double? n=r.ItemExists(nk)?JsonSerializer.Deserialize<double>(r.GetString(nk)):null;
        var w=r.ItemExists(wk)?JsonSerializer.Deserialize<Dictionary<string,double>>(r.GetString(wk))??throw new InvalidOperationException("Missing shared weights."):new(StringComparer.Ordinal);
        if(n is double v&&(!double.IsFinite(v)||v<=0)||w.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<=0))throw new InvalidOperationException("Invalid saved shared heating declaration.");
        return(n,w);
    }
}
