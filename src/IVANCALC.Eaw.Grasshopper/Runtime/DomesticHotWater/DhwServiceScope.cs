using IVANCALC.Eaw.Grasshopper.Goo;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One building, one heating plant and one potable service group. A group
/// draw is total volume, not a per-zone volume; AUTO is summed by the existing
/// profile resolver. Existing authored allocation is required, never inferred.</summary>
public static class DhwServiceScope
{
    public static void Validate(EawZoneAssignmentPlan plan, EawHeatingSystemData heating)
    {
        var rows=plan.Rows;
        var ids=heating.ZoneIds.Select(z=>z.Value).ToArray();
        if(rows.Count==0||rows.Any(r=>string.IsNullOrWhiteSpace(r.ZoneId)||string.IsNullOrWhiteSpace(r.BuildingId))||
           rows.Select(r=>r.ZoneId).Distinct(StringComparer.Ordinal).Count()!=rows.Count||
           rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1||
           ids.Length!=rows.Count||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||
           !ids.ToHashSet(StringComparer.Ordinal).SetEquals(rows.Select(r=>r.ZoneId)))
            throw DhwTankSource.Hold("HF6 potable service requires one building and exact unique heating-zone roster");
        var links=plan.Systems!.HourlySourceCouplingLinks;
        if(ids.Length>1||links.Count>0)
        {
            if(links.Count!=1||links[0].HeatingSystemIndex!=0||!ids.ToHashSet(StringComparer.Ordinal).SetEquals(links[0].AllocationWeights.Keys)||
               links[0].SharedHydraulicNetwork is not null||links[0].EnableThermalFeedback||links[0].ThermalPipeSections.Count>0)
                throw DhwTankSource.Hold("HF6 exact explicit shared heating allocation required");
            links[0].Validate();
        }
    }
}
