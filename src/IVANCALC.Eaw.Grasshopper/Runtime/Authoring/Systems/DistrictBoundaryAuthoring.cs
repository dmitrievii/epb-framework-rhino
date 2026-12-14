using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One building-owner input; does not allocate gains by area or by billing shares.</summary>
internal static class DistrictBoundaryAuthoring
{
    internal static string? Owner(EawZoneAssignmentPlan p)
    {
        if(p.IsPlaceholder||p.Rows.Count<2||p.Rows.Select(z=>z.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1||p.SharedMonthlyPlan is not null||p.InstalledPhysicalSelection is not null||p.InstalledT59ApSelection is not null||p.IndependentMonthlyPlantGroups is not null||p.InstalledCatalogInputs is not null||p.HebStudy is not null||p.EquipmentAdmissionSnapshot?.HasDraft==true||p.Systems is not {Heating.Count:1,Dhw.Count:1} s)return null;
        var h=s.Heating[0].Data;var w=s.Dhw[0].Data;var id=h?.Generator.PhysicalOwnerId;
        var zones=p.Rows.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(string.IsNullOrWhiteSpace(id)||!id.StartsWith("ZONE_MANAGER:DISTRICT:DEFAULT:",StringComparison.Ordinal)||w?.Generator.PhysicalOwnerId!=id||h is null||!h.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones)||!w.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones))return null;
        return id;
    }
    internal static void Validate(EawZoneAssignmentPlan p,H5050OrdinaryDistrictProduction.Evidence e)
    {
        var id=Owner(p);var x=e.Physical;
        if(x is null||x.Destinations is null||x.Destinations.Any(z=>z is null))throw new InvalidOperationException("Missing common district physical evidence or heat destinations.");
        var d=x.Destinations;
        bool F(double v)=>double.IsFinite(v)&&v>=0&&v<=1;
        if(id is null||x.GeneratorId!=id||string.IsNullOrWhiteSpace(x.SourceId)||!double.IsFinite(x.HeatingExchangerRatingKw)||x.HeatingExchangerRatingKw<=0||e.Carrier!=H5050EnergyCarrier.DistrictHeatNonRenewable||d.Count!=p.Rows.Count||d.Select(z=>z.ZoneId.Value).Distinct(StringComparer.Ordinal).Count()!=d.Count||!d.Select(z=>z.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(p.Rows.Select(z=>z.ZoneId))||!d.All(z=>F(z.DhwFraction)&&F(z.HeatingMainFraction)&&F(z.HeatingRiserFraction))||new[]{d.Sum(z=>z.DhwFraction),d.Sum(z=>z.HeatingMainFraction),d.Sum(z=>z.HeatingRiserFraction)}.Any(v=>Math.Abs(v-1)>1e-8))
            throw new InvalidOperationException("Common district physical evidence: matching generator and zone roster, positive exchanger rating, supported district carrier, source and three independently conservative heat-destination columns required.");
    }
}
