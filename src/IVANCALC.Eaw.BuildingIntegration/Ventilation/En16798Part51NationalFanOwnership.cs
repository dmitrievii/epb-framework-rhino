using IVANCALC.Eaw.Normative.At2025.H5057_1;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// NON-POSTING cross-standard ownership audit. H 5057 produces zonal fan
/// totals; EN 16798-5-1 owns one physical shared AHU. The two are comparable
/// only with an independently identified ventilation system and original
/// monthly H 5050 component receipts, not by proportional zone allocation.
/// </summary>
public static class En16798Part51NationalFanOwnership
{
    public sealed record NativeLink(string AhuId,string H5057VentilationId,
        string H5057SourceId,string H5050FanComponentId,string IndependentSource);
    public sealed record Result(int Plants,int VerifiedMonths,double PhysicalKwh,
        double H5057Kwh,double H5050Kwh,string Status);
    private static void Hold(bool condition,string reason)
    { if(!condition)throw new InvalidOperationException("EN16798-5-1-STAGE-H H5057/H5050 HOLD: "+reason); }
    private static void Match(double a,double b,string label,double tol)
    { Hold(double.IsFinite(a)&&double.IsFinite(b)&&a>=0&&b>=0&&Math.Abs(a-b)<=tol*Math.Max(1,Math.Max(a,b)),label); }

    public static Result Audit(
        IReadOnlyList<En16798Part51NativeAhuAuthoring.FrozenAhu> frozen,
        H5057RltResult originalH5057,
        IReadOnlyList<NativeLink> independentLinks,
        IReadOnlyDictionary<string,IReadOnlyList<G.Receipt>> executedPlantHoursByAhu,
        IReadOnlyList<int> actualMonthByHour,
        IReadOnlyList<E.NationalFanMonth> originalH5057H5050Months,
        double tolerance=1e-6)
    {
        ArgumentNullException.ThrowIfNull(frozen);
        ArgumentNullException.ThrowIfNull(originalH5057);
        ArgumentNullException.ThrowIfNull(independentLinks);
        ArgumentNullException.ThrowIfNull(executedPlantHoursByAhu);
        ArgumentNullException.ThrowIfNull(actualMonthByHour);
        ArgumentNullException.ThrowIfNull(originalH5057H5050Months);
        Hold(double.IsFinite(tolerance)&&tolerance>=0,"invalid numerical tolerance");
        En16798Part51NativeAhuAuthoring.ValidateFrozen(frozen);
        Hold(frozen.Count>0&&independentLinks.Count==frozen.Count&&
             executedPlantHoursByAhu.Count==frozen.Count,"physical/national plant set incomplete");
        Hold(originalH5057.SourceSurfaceClosed&&originalH5057.IsCalculated&&
             originalH5057.H5057_2NumericallyAccepted,
             "H5057 original result not fully qualified");
        Hold(actualMonthByHour.Count is 8760 or 8784,"full actual climate calendar required");
        var ahus=frozen.ToDictionary(x=>x.Plant.AhuId,StringComparer.Ordinal);
        var mapped=new HashSet<string>(StringComparer.Ordinal);
        var nationalIds=new HashSet<string>(StringComparer.Ordinal);
        var originalZoneKeys=originalH5057.Zones.Select(x=>x.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
        Hold(originalZoneKeys.Count==originalH5057.Zones.Count,"duplicate H5057 zone sources");
        var coveredZoneKeys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var link in independentLinks)
        {
            Hold(!string.IsNullOrWhiteSpace(link.IndependentSource)&&
                 (link.IndependentSource.StartsWith("MODEL:",StringComparison.Ordinal)||
                  link.IndependentSource.StartsWith("MEASURED:",StringComparison.Ordinal)),
                 "native fan owner has no independent physical provenance");
            Hold(ahus.TryGetValue(link.AhuId,out var f)&&mapped.Add(link.AhuId)&&
                 nationalIds.Add(link.H5057VentilationId),"national link missing or duplicated");
            Hold(executedPlantHoursByAhu.TryGetValue(link.AhuId,out var phys)&&
                 phys is not null&&phys.Count==actualMonthByHour.Count,
                 "actual independently executed AHU hours missing");
            var ownerZones=originalH5057.Zones.Where(z=>z.VentilationId.Value==link.H5057VentilationId).ToArray();
            Hold(ownerZones.Length==f!.Plant.ZoneIds.Count&&
                 ownerZones.Select(z=>z.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(f.Plant.ZoneIds)&&
                 ownerZones.All(z=>z.SourceInputsClosed),
                 "H5057 zone service not the exact physical AHU zone set");
            foreach(var zone in f.Plant.ZoneIds)
                Hold(coveredZoneKeys.Add(zone),"one H5057 zone served by multiple AHUs");
            for(var month=1;month<=12;month++)
            {
                var nationalFan=originalH5057H5050Months.Where(x=>x.AhuId==link.AhuId&&x.MonthOneBased==month).ToArray();
                Hold(nationalFan.Length==1,"missing/duplicated H5057-H5050 native fan component month");
                var row=nationalFan[0];
                Hold(row.H5057SourceId==link.H5057SourceId&&
                     row.H5050ComponentId==link.H5050FanComponentId,
                     "original national device component not identical to frozen link");
                var h5057=ownerZones.Sum(z=>z.FanFinalEnergyHeating[month-1]+z.FanFinalEnergyCooling[month-1]);
                Match(row.H5057FanKwh,h5057,"original H5057 zone fan sum differs from national device receipt",tolerance);
            }
        }
        Hold(coveredZoneKeys.SetEquals(originalZoneKeys),
             "unowned H5057 ventilation zone or undocumented extra national fan service");
        var checkedMonths=G.ReconcileNationalFanMonths(
            executedPlantHoursByAhu,actualMonthByHour,originalH5057H5050Months,tolerance);
        return new Result(frozen.Count,checkedMonths.MatchedDeviceMonths,
            checkedMonths.PhysicalFanKwh,checkedMonths.H5057FanKwh,
            checkedMonths.H5050FanKwh,
            "MATCHED_READ_ONLY: AHU<->H5057 zone owner<->H5050 fan component; " +
            "HOLD: other AHU auxiliaries and cross-service ledger ownership not established");
    }
}
