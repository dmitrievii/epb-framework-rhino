using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One physical district import and one building-level potable draw group.
/// H5056 per-zone loss rows are retained; they are not physical generators.
/// Explicit litres are group totals; AUTO uses existing per-zone profile sum.
/// No storage, pipe, recirculation, recovered heat or normative admission.</summary>
public static class SharedDhw
{
    public sealed record Group(string GeneratorId,IReadOnlyList<string> ZoneIds,DhwTankSource.DirectDemand Direct);
    static InvalidOperationException Hold(string why)=>new("HF7HF1B-DHW-HOLD: "+why);
    internal static void ValidateRows(EawBuildingSystems s,EawHeatingSystemData h)
    {
        var ids=h.ZoneIds.Select(z=>z.Value).ToArray();var seen=new HashSet<string>(StringComparer.Ordinal);
        if(ids.Length==0||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||s.Heating.Count!=1||s.Heating[0].IsPlaceholder||s.Dhw.Count==0||h.Storage is not null||h.ResolvedHourlyStorage is not null||h.Dhw is not null||h.ResolvedGenerationPlant is not {Control.Mode:"Single",Generators.Count:1} p||!p.Generators[0].ServesDhw||!HeatingCoil.IsDistrictImport(p.Generators[0]))throw Hold("one resolved shared district import without storage required");
        foreach(var row in s.Dhw)
        {
            if(row.IsPlaceholder||row.Data is not {} d||d.ZoneIds.Count==0||d.Circulation||d.Storage is not null||d.Distribution is not null||d.ResolvedHourlyDirectDhw is not null||EawFingerprint.Of(d.Generator)!=EawFingerprint.Of(h.Generator)||d.ZoneIds.Any(z=>!ids.Contains(z.Value,StringComparer.Ordinal)||!seen.Add(z.Value)))throw Hold("conflicting, duplicate or unbound normative recipient");
        }
        if(!seen.SetEquals(ids))throw Hold("incomplete shared district DHW roster");
    }
    public static DhwTankSource.DirectDemand Resolve(EawBuildingSystems s,EawHeatingSystemData h)
    {
        ValidateRows(s,h);
        var group=s.PhysicalAhuDhwConnections??throw Hold("missing group");
        var ids=h.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal);
        if(!(s.PassiveAhuCoupling||AhuProfileSources.IsGroupAirOnly(s))||group.ZoneIds.Count!=ids.Count||!ids.SetEquals(group.ZoneIds)||h.ResolvedGenerationPlant!.Generators[0].Id!=group.GeneratorId||group.Direct.IndependentGenerator is not null||group.Direct.Pipe is not null||group.Direct.Circulation is not null||group.Direct.Recovery is not null)throw Hold("unqualified group or generator identity");
        group.Direct.Validate();return group.Direct;
    }
    internal static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,DhwTankSource.DirectDemand direct)
    {
        if(plan.IsPlaceholder||plan.DefaultDhwServiceMode!="SHARED_HEATING_GENERATOR"||plan.Systems is not {} s||!(s.PassiveAhuCoupling||AhuProfileSources.IsGroupAirOnly(s))||s.PhysicalAhuDhwConnections is not null||s.Heating.Count!=1||s.Heating[0].Data is not {} h||PhysicalGraphExecution.Select(plan)!=PhysicalGraphExecution.Route.None||plan.HebStudy is not null)throw Hold("ordinary shared district group required");
        DhwServiceScope.Validate(plan,h);ValidateRows(s,h);
        var group=new Group(h.ResolvedGenerationPlant!.Generators[0].Id,h.ZoneIds.Select(z=>z.Value).OrderBy(z=>z,StringComparer.Ordinal).ToArray(),direct);
        var next=s with{PhysicalAhuDhwConnections=group};_=Resolve(next,h);
        return plan with{Systems=next,ValueFingerprint=EawFingerprint.Of(new{Base=plan.ValueFingerprint,Group=group})};
    }
}
