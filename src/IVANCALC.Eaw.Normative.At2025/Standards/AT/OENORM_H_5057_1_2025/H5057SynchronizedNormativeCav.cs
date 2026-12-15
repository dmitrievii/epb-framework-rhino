using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Monthly, synchronized, fully mechanical CAV operating quantity authority.
/// A normative profile supplies duration; the owner explicitly declares coincidence and a
/// representative daily start. The interval placement is a monthly equivalent, not a measured
/// schedule or evidence of particular weekdays. No dHeiz or humidity treatment is inferred.</summary>
public static class H5057SynchronizedNormativeCav
{
    static readonly int[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    static void Need(bool b,string s){if(!b)throw new InvalidOperationException("EAW-H5057-NORMATIVE-CAV: "+s);}
    static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    public sealed record Branch(string ZoneId,string VentilationId,double RatedFlow,double NormativeFlow,
        double RuntimeHours,double AirVolume,double SupplyKwh,double ExtractKwh);
    public sealed record Month(int Index,double RuntimeHours,double AirVolume,double SupplyKwh,double ExtractKwh,IReadOnlyList<Branch> Branches);
    public sealed record Quantities(string OwnerKey,string CalendarSource,string ProfileId,string DatasetId,string HumidityRequirement,
        IReadOnlyList<Month> Months,IReadOnlyList<string> TreatmentBlockers)
    {
        public double AnnualHours=>Months.Sum(m=>m.RuntimeHours);
        public double AnnualAirVolume=>Months.Sum(m=>m.AirVolume);
        public double AnnualFanKwh=>Months.Sum(m=>m.SupplyKwh+m.ExtractKwh);
        // Total fan electricity is independent of dHeiz; this is not a service-split or live H5050 receipt.
    }

    public static H5057CommonCavCalendar BuildDeclaredSynchronizedCalendar(EawProject project,IUsageProfileService profiles,
        IReadOnlyList<string> zoneIds,string synchronizationDeclaration,double representativeDailyStartHour)
    {
        Need(zoneIds.Count>=2&&zoneIds.Distinct(StringComparer.Ordinal).Count()==zoneIds.Count&&
            !string.IsNullOrWhiteSpace(synchronizationDeclaration),"exact roster and explicit synchronization declaration required");
        var rows=zoneIds.OrderBy(x=>x,StringComparer.Ordinal).Select(id=>
        {
            var zone=project.UseZones.Single(z=>z.Id.Value==id);
            Need(zone.ProfileOverrides is null||!zone.ProfileOverrides.HasAny,"profile override requires separate calendar authority");
            return zone.ResolveUsageProfile(profiles);
        }).ToArray();
        var p=rows[0];var daily=p.DailyRltHours;
        Need(daily is >0 and <=24&&double.IsFinite(representativeDailyStartHour)&&representativeDailyStartHour>=0&&
            representativeDailyStartHour+daily.GetValueOrDefault()<=24,"invalid declared representative daily interval");
        Need(rows.All(x=>x.Id==p.Id&&x.DatasetId==p.DatasetId&&x.DailyRltHours==daily&&
            x.MonthlyUsageDays.ToArray().SequenceEqual(p.MonthlyUsageDays.ToArray())),"nonidentical normative profiles require separate timing authority");
        var usage=p.MonthlyUsageDays.ToArray();
        Need(usage.Length==12,"12 normative usage months required");
        var months=Enumerable.Range(0,12).Select(m=>
        {
            var count=usage[m];
            Need(double.IsFinite(count)&&count>=0&&count<=Days[m]&&count==Math.Truncate(count),"whole normative usage days required for representative daily interval rows");
            return (IReadOnlyList<H5057CavOperatingInterval>)Array.AsReadOnly(Enumerable.Range(0,(int)count)
                .Select(d=>new H5057CavOperatingInterval(d*24+representativeDailyStartHour,d*24+representativeDailyStartHour+daily!.Value)).ToArray());
        }).ToArray();
        var calendar=new H5057CommonCavCalendar("NORMATIVE_MONTHLY_EQUIVALENT:"+p.DatasetId.Value+":"+p.Id.Value+":"+synchronizationDeclaration,
            Array.AsReadOnly(zoneIds.OrderBy(x=>x,StringComparer.Ordinal).Select(z=>new H5057CavBranchCalendar(z,Array.AsReadOnly(months))).ToArray()));
        calendar.ValidateStructure(zoneIds);
        return calendar;
    }

    public static Quantities Evaluate(H5057SharedFanOwner owner,EawProject project,IUsageProfileService profiles,
        IReadOnlyList<H5057RltDefinition> definitions)
    {
        Need(owner.ZoneIds.Count>=2&&owner.ZoneIds.Distinct(StringComparer.Ordinal).Count()==owner.ZoneIds.Count&&
            definitions.Count==owner.ZoneIds.Count&&definitions.Select(d=>d.VentilationId).Distinct().Count()==definitions.Count&&
            owner.CommonCavCalendar is not null&&owner.CommonCavHours is null,"exact common CAV roster and declared interval rows required");
        var calendar=owner.CommonCavCalendar!;
        var rows=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>
        {
            var v=project.VentilationDefinitions.Single(x=>x.Id==d.VentilationId);
            Need(v.ZoneIds.Count==1&&v.Mode==VentilationMode.Mechanical&&v.MechanicalVentilatedVolumeFraction==1&&
                !v.NightVentilationAvailable&&d.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
                d.SharedFanOwner is not null&&d.SharedFanOwner.OwnerKey==owner.OwnerKey&&Close(d.SharedFanOwner.DesignFlow,owner.DesignFlow)&&
                d.SharedFanOwner.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds)&&
                d.SharedFanOwner.CommonCavHours is null&&calendar.SameSource(d.SharedFanOwner.CommonCavCalendar)&&
                !string.IsNullOrWhiteSpace(d.SourceId)&&d.DailyRltHoursOverride is null,
                "physical owner/branch/calendar mismatch");
            var zone=project.UseZones.Single(z=>z.Id==v.ZoneIds[0]);
            Need(zone.ProfileOverrides is null||!zone.ProfileOverrides.HasAny,"profile override requires separate authority");
            var p=zone.ResolveUsageProfile(profiles);
            Need(p.RltAirChangePerHour is >0&&p.DailyRltHours is >0 and <=24,"missing normative operating inputs");
            var flow=p.RltAirChangePerHour!.Value*B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project,zone);
            var rated=d.MaximumVolumeFlowCubicMetresPerHour;
            Need(rated is >0&&v.MechanicalAirFlowCubicMetresPerHour is double q&&Close(q,rated.GetValueOrDefault())&&
                double.IsFinite(flow)&&flow>0&&rated.GetValueOrDefault()+1e-8>=flow,"normative process flow exceeds or differs from physical branch rating");
            var ss=H5057RltCalculator.ResolveFanSfp(d,false);var se=H5057RltCalculator.ResolveFanSfp(d,true);
            Need(ss is >0&&se is >0&&double.IsFinite(ss.GetValueOrDefault())&&double.IsFinite(se.GetValueOrDefault()),"missing positive fan SFP");
            return (Definition:d,Zone:zone,Profile:p,Flow:flow,Rated:rated!.Value,Supply: ss!.Value,Extract:se!.Value);
        }).ToArray();
        var first=rows[0];var profile=first.Profile;
        Need(rows.Select(x=>x.Zone.Id.Value).ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds)&&
            Close(rows.Sum(x=>x.Rated),owner.DesignFlow)&&rows.All(x=>x.Profile.Id==profile.Id&&x.Profile.DatasetId==profile.DatasetId&&
            x.Profile.DailyRltHours==profile.DailyRltHours&&x.Profile.MonthlyUsageDays.ToArray().SequenceEqual(profile.MonthlyUsageDays.ToArray())&&
            Close(x.Supply,first.Supply)&&Close(x.Extract,first.Extract)),"incompatible common physical/profile sources");
        var humidity=Convert.ToString(profile.HumidityRequirement,System.Globalization.CultureInfo.InvariantCulture)??"";
        var blockers=new List<string>();
        // Do not confuse installed humidifier type with the normative usage requirement.
        if(string.Equals(humidity,"withTolerance",StringComparison.OrdinalIgnoreCase)&&
            rows.Any(x=>x.Definition.HumidifierKind==H5057HumidifierKind.None))
            blockers.Add("OFFICE_WITH_TOLERANCE_NO_INSTALLED_HUMIDIFIER_TABLE4_UNSUPPORTED");
        if(string.Equals(humidity,"withTolerance",StringComparison.OrdinalIgnoreCase)&&
            rows.Any(x=>x.Definition.HumidityRequirement!=H5057HumidityRequirement.WithTolerance))
            blockers.Add("NORMATIVE_PROFILE_HUMIDITY_DIFFERS_FROM_TYPED_TREATMENT");
        var months=Enumerable.Range(0,12).Select(m=>
        {
            var h=profile.DailyRltHours!.Value*profile.MonthlyUsageDays[m];
            var expected=owner.ZoneIds.ToDictionary(z=>z,z=>h,StringComparer.Ordinal);
            var duration=calendar.ResolveMonth(m,Days[m],expected);
            var slots=calendar.Branches[0].Months[m].OrderBy(x=>x.StartHour);
            Need(Close(duration,h)&&calendar.Branches.All(b=>b.Months[m].OrderBy(x=>x.StartHour).SequenceEqual(slots)),
                "noncoincident intervals are not synchronized CAV");
            var branches=rows.Select(x=>new Branch(x.Zone.Id.Value,x.Definition.VentilationId.Value,x.Rated,x.Flow,duration,
                x.Flow*duration,H5057EquationKernel.Eq36To37FanPowerKilowatts(x.Rated,x.Supply)*duration,
                H5057EquationKernel.Eq36To37FanPowerKilowatts(x.Rated,x.Extract)*duration)).ToArray();
            var volume=rows.Sum(x=>x.Flow)*duration;
            var supply=H5057EquationKernel.Eq36To37FanPowerKilowatts(owner.DesignFlow,first.Supply)*duration;
            var extract=H5057EquationKernel.Eq36To37FanPowerKilowatts(owner.DesignFlow,first.Extract)*duration;
            Need(Close(volume,branches.Sum(x=>x.AirVolume))&&Close(supply,branches.Sum(x=>x.SupplyKwh))&&
                Close(extract,branches.Sum(x=>x.ExtractKwh)),"owner/branch volume or fan electricity imbalance");
            return new Month(m,duration,volume,supply,extract,Array.AsReadOnly(branches));
        }).ToArray();
        return new(owner.OwnerKey,calendar.SourceId,profile.Id.Value,profile.DatasetId.Value,humidity,
            Array.AsReadOnly(months),blockers.AsReadOnly());
    }
}
