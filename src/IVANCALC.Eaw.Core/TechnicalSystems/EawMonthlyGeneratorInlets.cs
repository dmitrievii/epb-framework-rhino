using IVANCALC.Eaw.Core.Primitives;
namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>One arithmetic boundary for already calculated, post-loss monthly
/// generator-inlet contributions. Callers must resolve physical ownership,
/// operating periods, scenario and climate before entering this method.
/// No capacity allocation, loss formula, dispatch or statutory admission.
/// Combined heating/cooling is non-additive with its individual services.</summary>
public static class EawMonthlyGeneratorInlets
{
    public const EawTechnicalService CombinedHeating=EawTechnicalService.SpaceHeating|EawTechnicalService.AirHeating;
    public const EawTechnicalService CombinedCooling=EawTechnicalService.SpaceCooling|EawTechnicalService.AirCooling;
    public sealed record Contribution(string GeneratorId,EawTechnicalService Service,string SourceRowId,
        MonthlyValues<EnergyKWh> Inlet,string Partition="local");
    public sealed record Group(string GeneratorId,IReadOnlyDictionary<EawTechnicalService,MonthlyValues<EnergyKWh>> ByService)
    {
        public MonthlyValues<EnergyKWh> For(EawTechnicalService service)=>ByService.TryGetValue(service,out var value)?value:
            throw new InvalidOperationException("Generator inlet service was not supplied: "+GeneratorId+"/"+service);
    }
    private static void Need(bool condition,string detail)
    {if(!condition)throw new InvalidOperationException("Monthly generator inlet: "+detail);}
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Energy(MonthlyValues<EnergyKWh> x)=>x is not null&&x.ToArray().All(v=>double.IsFinite(v)&&v>=0);
    private static bool ValidService(EawTechnicalService s)=>s is EawTechnicalService.SpaceHeating or EawTechnicalService.AirHeating or
        EawTechnicalService.DomesticHotWater or EawTechnicalService.SpaceCooling or EawTechnicalService.AirCooling or CombinedHeating or CombinedCooling;
    public static IReadOnlyList<Group> Aggregate(IEnumerable<string> generatorRoster,IEnumerable<Contribution> contributions)
    {
        ArgumentNullException.ThrowIfNull(generatorRoster);ArgumentNullException.ThrowIfNull(contributions);
        var ids=generatorRoster.ToArray();var rows=contributions.ToArray();
        Need(ids.Length>0&&ids.All(Text)&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"invalid generator roster");
        var owners=ids.ToHashSet(StringComparer.Ordinal);
        Need(rows.Length>0&&rows.All(r=>r is not null&&owners.Contains(r.GeneratorId)&&Text(r.SourceRowId)&&Text(r.Partition)&&ValidService(r.Service)&&Energy(r.Inlet)),
            "invalid, unresolved or missing source contribution");
        Need(rows.Select(r=>r.SourceRowId).Distinct(StringComparer.Ordinal).Count()==rows.Length,"duplicate calculated contribution");
        var result=new List<Group>();
        foreach(var generator in rows.GroupBy(r=>r.GeneratorId,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal))
        {
            var services=generator.Select(r=>r.Service).ToHashSet();
            Need(!services.Contains(CombinedHeating)||!services.Contains(EawTechnicalService.SpaceHeating)&&!services.Contains(EawTechnicalService.AirHeating),
                "combined heating must not be added to separate room or air heat");
            Need(!services.Contains(CombinedCooling)||!services.Contains(EawTechnicalService.SpaceCooling)&&!services.Contains(EawTechnicalService.AirCooling),
                "combined cooling must not be added to separate static or air cooling");
            var totals=new Dictionary<EawTechnicalService,MonthlyValues<EnergyKWh>>();
            foreach(var service in generator.GroupBy(r=>r.Service).OrderBy(g=>g.Key))
            {
                // Preserve upstream source arithmetic: sum original rows within
                // each physical accounting partition, then sum those partitions.
                // A common-loss partition is not an additional zone allocation.
                var partitions=service.GroupBy(r=>r.Partition,StringComparer.Ordinal).Select(p=>p.ToArray()).ToArray();
                var total=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>partitions.Sum(p=>p.Sum(r=>r.Inlet[m]))));
                Need(Energy(total),"nonfinite aggregate inlet");
                totals.Add(service.Key,total);
            }
            result.Add(new(generator.Key,new System.Collections.ObjectModel.ReadOnlyDictionary<EawTechnicalService,MonthlyValues<EnergyKWh>>(totals)));
        }
        return result.AsReadOnly();
    }

    /// <summary>Verify an upstream combined total without posting it as an
    /// additional contribution. Return the original combined vector, preserving
    /// the source equation's numerical accumulation order.</summary>
    public static MonthlyValues<EnergyKWh> VerifyCombined(MonthlyValues<EnergyKWh> combined,params MonthlyValues<EnergyKWh>[] parts)
    {
        Need(Energy(combined)&&parts.Length>0&&parts.All(Energy),"invalid combined receipt");
        for(int m=0;m<12;m++)
        {
            var sum=parts.Sum(p=>p[m]);
            Need(double.IsFinite(sum)&&Math.Abs(combined[m]-sum)<=1e-8+1e-12*Math.Max(combined[m],sum),
                "combined receipt does not conserve its service components");
        }
        return combined;
    }
}
