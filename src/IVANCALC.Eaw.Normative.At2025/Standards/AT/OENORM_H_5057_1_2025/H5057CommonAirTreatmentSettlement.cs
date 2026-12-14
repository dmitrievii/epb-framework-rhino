using IVANCALC.Eaw.Core.Model;
namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting aggregation of existing characteristic-based process receipts.
/// No common mixed-air solution, capacity inference or carrier settlement is asserted.</summary>
public static class H5057CommonAirTreatmentSettlement
{
    public sealed record Branch(string VentilationId,double HeatingKwh,double CoolingKwh,double SteamUsefulKwh,double HeatingCorrectionKwh);
    public sealed record Month(int Index,double HeatingKwh,double CoolingKwh,double SteamUsefulKwh,double HeatingCorrectionKwh,IReadOnlyList<Branch> Branches);
    public sealed record Candidate(string OwnerKey,IReadOnlyList<Month> Months)
    {
        public bool SourceInputsClosed => false;
        public double AnnualHeatingKwh=>Months.Sum(m=>m.HeatingKwh);
        public double AnnualCoolingKwh=>Months.Sum(m=>m.CoolingKwh);
        public double AnnualSteamUsefulKwh=>Months.Sum(m=>m.SteamUsefulKwh);
        public double AnnualHeatingCorrectionKwh=>Months.Sum(m=>m.HeatingCorrectionKwh);
    }
    private static void Require(bool c,string message)
    { if(!c)throw new InvalidOperationException("HF2A-HF2 common treatment HOLD: "+message); }
    public static Candidate Evaluate(H5057CommonFanSettlement.Candidate fan,IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult raw,ClimateBasis basis)
    {
        Require(basis==ClimateBasis.Reference,"site climate transformation not admitted for common treatment");
        Require(definitions.Count>=2&&fan.Months.Count==12,"exact shared roster and common fan candidate required");
        var first=definitions[0];
        var dry=first.Humidifier is {Kind:H5057HumidifierKind.None,Requirement:H5057HumidityRequirement.None};
        Require(definitions.Select(d=>d.VentilationId).Distinct().Count()==definitions.Count&&
            (dry||first.HumidifierKind==H5057HumidifierKind.Steam),"explicit dry or steam process and unique branch roster required");
        Require(definitions.All(d=>d.SharedFanOwner?.OwnerKey==fan.OwnerKey&&d.SystemKind==first.SystemKind&&d.Conditioning==first.Conditioning&&(d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling||(dry&&d.Conditioning==H5057ConditioningKind.Heating))&&d.HumidifierKind==first.HumidifierKind&&d.Humidifier==first.Humidifier&&d.HeatRecoveryKind==first.HeatRecoveryKind&&d.HeatRecoveryFraction==first.HeatRecoveryFraction&&d.MoistureRecoveryFraction==first.MoistureRecoveryFraction&&d.HeatingSupplyTemperatureLimitCelsius==first.HeatingSupplyTemperatureLimitCelsius&&d.CoolingSupplyTemperatureLimitCelsius==first.CoolingSupplyTemperatureLimitCelsius&&d.AirHeating==first.AirHeating&&d.FrostProtection is null&&d.GroundHeatExchangerHeatingEfficiency==0&&d.GroundHeatExchangerCoolingEfficiency==0&&!d.UseLoadResolvedKvsCharacteristics&&!d.UseCatalogSiteClimateConversion&&!d.UseAnnualProcessCharacteristic&&d.MonthlyProcessCharacteristics is null&&d.ProcessCharacteristicVariantNumber is null),"incompatible or unsupported common process characteristics");
        Require((dry||first.Humidifier is {SourceInputsClosed:true})&&first.AirHeating is {SourceInputsClosed:true},"missing typed treatment topology");
        var catalog=H5057RltCalculator.ResolveProcessCharacteristics(first);
        Require(catalog is {Count:12},"missing supported monthly process characteristic rows; no fallback or extrapolation");
        var zones=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>raw.Zones.Single(z=>z.VentilationId==d.VentilationId)).ToArray();
        Require(zones.All(z=>!z.SourceInputsClosed&&raw.OperatingPeriods.Single(p=>p.ZoneId==z.ZoneId).SourceInputsClosed),"missing typed periods or unexpected source status");
        var months=new List<Month>();
        for(int m=0;m<12;m++)
        {
            var branches=zones.Select(z=>new Branch(z.VentilationId.Value,z.UsefulHeatingConditioning[m],z.UsefulCoolingConditioning[m],z.UsefulHumidification[m],z.AirHeatingDemandCorrection[m])).ToArray();
            Require(branches.All(b=>double.IsFinite(b.HeatingKwh)&&b.HeatingKwh>=0&&double.IsFinite(b.CoolingKwh)&&b.CoolingKwh>=0&&double.IsFinite(b.SteamUsefulKwh)&&b.SteamUsefulKwh>=0&&double.IsFinite(b.HeatingCorrectionKwh)),"invalid process receipt");
            Require(!dry||branches.All(b=>b.SteamUsefulKwh==0),"dry process cannot carry humidification energy");
            Require(fan.Months[m].Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.VentilationId)),"fan and process rosters differ");
            months.Add(new(m,branches.Sum(b=>b.HeatingKwh),branches.Sum(b=>b.CoolingKwh),branches.Sum(b=>b.SteamUsefulKwh),branches.Sum(b=>b.HeatingCorrectionKwh),branches));
        }
        return new(fan.OwnerKey,months);
    }

    /// <summary>
    /// Synchronized, dry, fixed-supply-temperature CAV reference-climate owner operator.
    /// Reuse the existing §8.3.2 catalog/temperature/time kernels at the total normative
    /// reference volume, not the installed fan rating. Reconcile all branch characteristic
    /// and Eq.104 receipts independently against the common owner calculation.
    /// This is a bounded air-side quantity operator; the existing Candidate remains
    /// nonposting until shared treatment/period/statutory authority is approved.
    /// </summary>
    public static Candidate EvaluateSynchronizedDryCav(H5057SharedFanOwner owner,EawProject project,
        IReadOnlyList<H5057RltDefinition> definitions,H5057RltResult result,
        ClimateResult climate,IUsageProfileService profiles)
    {
        Require(climate.Basis==ClimateBasis.Reference,"site common treatment Eq.99–103 authority not closed");
        var fan=H5057CommonFanSettlement.EvaluateSynchronizedCav(owner,project,definitions,result);
        var first=definitions[0];
        Require(first.HeatRecoveryKind==H5057HeatRecoveryKind.Heat&&first.HeatRecoveryFraction is double phi&&
            double.IsFinite(phi)&&phi>=0&&phi<=.90&&first.MoistureRecoveryFraction==0,
            "explicit sensible-only recovery and zero moisture recovery required");
        Require(first.HeatingSupplyTemperatureLimitCelsius is >10 and <=50&&
            first.CoolingSupplyTemperatureLimitCelsius is >10 and <=28&&
            first.AirHeating is {SourceInputsClosed:true,Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect},
            "fixed supported supply temperatures and typed indirect outdoor-air heating required");
        first.AirHeating!.Validate();
        var rows=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>
        {
            Require(d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling&&
                d.Humidifier is {Kind:H5057HumidifierKind.None,Requirement:H5057HumidityRequirement.None}&&
                d.HeatRecoveryKind==first.HeatRecoveryKind&&d.HeatRecoveryFraction==first.HeatRecoveryFraction&&
                d.MoistureRecoveryFraction==0&&d.AirHeating==first.AirHeating&&
                d.HeatingSupplyTemperatureLimitCelsius==first.HeatingSupplyTemperatureLimitCelsius&&
                d.CoolingSupplyTemperatureLimitCelsius==first.CoolingSupplyTemperatureLimitCelsius&&
                d.FrostProtection is null&&d.GroundHeatExchangerHeatingEfficiency==0&&d.GroundHeatExchangerCoolingEfficiency==0&&
                d.DailyRltHoursOverride is null&&d.MonthlyNightVentilationDays is null&&!d.UseDeclaredNightBuildingTransfer&&
                !d.IsCoupledNightCalendar&&!d.IsComparativeNightCalendar&&!d.UseAnnualProcessCharacteristic&&
                !d.UseLoadResolvedKvsCharacteristics&&!d.UseCatalogSiteClimateConversion&&
                d.MonthlyProcessCharacteristics is null&&d.ProcessCharacteristicVariantNumber is null,
                "incompatible dry common treatment or competing characteristic authority");
            var z=result.Zones.Single(x=>x.VentilationId==d.VentilationId);
            var p=result.OperatingPeriods.Single(x=>x.ZoneId==z.ZoneId);
            var v=project.VentilationDefinitions.Single(x=>x.Id==d.VentilationId);
            var zone=project.UseZones.Single(x=>x.Id==z.ZoneId);
            Require(v.HeatRecoveryTemperatureEfficiency==d.HeatRecoveryFraction&&v.HeatRecoveryMoistureEfficiency==0&&
                v.HeatRecoveryDuctCorrectionFactor==1&&!v.SummerBypassAvailable&&
                v.GroundHeatExchangerEfficiencyHeating==0&&v.GroundHeatExchangerEfficiencyCooling==0,
                "physical and normative recovery/conditioning sources differ");
            Require(zone.ProfileOverrides is null||!zone.ProfileOverrides.HasAny,"profile override is outside this fixed source domain");
            var profile=zone.ResolveUsageProfile(profiles);
            Require(profile.RltAirChangePerHour is >0&&profile.DailyRltHours is >0 and <=24,
                "missing normative process airflow or daily operation");
            var volume=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions
                .ResolveZoneVentilationReferenceVolumeCubicMetres(project,zone);
            var flow=profile.RltAirChangePerHour!.Value*volume;
            Require(Close(z.EffectiveAirVolumeCubicMetres,volume)&&double.IsFinite(flow)&&flow>0,
                "invalid effective reference volume/flow: "+z.ZoneId.Value);
            Require(flow<=d.MaximumVolumeFlowCubicMetresPerHour!.Value+1e-8,
                "normative process flow exceeds physical branch rating: "+z.ZoneId.Value+
                " required="+flow.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+
                " rated="+d.MaximumVolumeFlowCubicMetresPerHour.Value.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            return (Definition:d,Zone:z,Period:p,Profile:profile,Volume:volume,Flow:flow);
        }).ToArray();
        var profile0=rows[0].Profile;
        Require(rows.All(r=>r.Profile.Id==profile0.Id&&r.Profile.DatasetId==profile0.DatasetId&&
            r.Profile.RltAirChangePerHour==profile0.RltAirChangePerHour&&r.Profile.HygienicAirChangePerHour==profile0.HygienicAirChangePerHour&&
            r.Profile.DailyRltHours==profile0.DailyRltHours&&r.Profile.HeatingSetpointCelsius==profile0.HeatingSetpointCelsius&&
            r.Profile.CoolingSetpointCelsius==profile0.CoolingSetpointCelsius),
            "different profiles require a separate common process authority");
        var catalog=H5057RltCalculator.ResolveProcessCharacteristics(first);
        Require(catalog is {Count:12},"missing source characteristic rows");
        var prior=result.SharedTreatmentCandidates?.SingleOrDefault(c=>c.OwnerKey==owner.OwnerKey);
        Require(prior is not null&&prior.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12)),
            "missing actual common branch characteristic receipt");
        var totalVolume=rows.Sum(r=>r.Volume);
        var ach=profile0.RltAirChangePerHour!.Value;var daily=profile0.DailyRltHours!.Value;
        var sensible=first.HeatRecoveryFraction!.Value;
        var months=new List<Month>();
        for(int m=0;m<12;m++)
        {
            var period=rows[0].Period.Months[m];var days=period.CalendarDays;
            var h=period.UsageDaysHeating!.Value;var c=period.UsageDaysCooling!.Value;
            Require(rows.All(r=>Close(r.Zone.DailyRltRuntimeHours[m],daily)&&
                Close(r.Zone.MonthlyUsageDays[m],r.Profile.MonthlyUsageDays[m])&&
                Close(r.Period.Months[m].UsageDays,r.Profile.MonthlyUsageDays[m])&&
                Close(r.Period.Months[m].UsageDaysHeating!.Value,h)&&Close(r.Period.Months[m].UsageDaysCooling!.Value,c)&&
                Close(r.Zone.MonthlyFanReceipts[m].IntegratedVolume,r.Flow*daily*(h+c))&&
                Close(r.Zone.HeatingOperatingVolumeFlowCubicMetresPerHour[m],h>0?r.Flow:0)),
                "profile process flow/period receipt mismatch; no clipped-flow treatment");
            var k=catalog![m];
            var hk=H5057EquationKernel.ApplyOperatingTime(
                H5057EquationKernel.ProcessHeatingAtSupplyTemperature(k,first.HeatingSupplyTemperatureLimitCelsius),
                daily,h,days,H5057OperatingTimeCorrectionKind.Heating);
            var ck=H5057EquationKernel.ApplyOperatingTime(
                H5057EquationKernel.ProcessCoolingAtSupplyTemperature(k,first.CoolingSupplyTemperatureLimitCelsius),
                daily,c,days,H5057OperatingTimeCorrectionKind.CoolingWithHumidityTolerance);
            double H(double volume)=>H5057EquationKernel.DenormalizeCharacteristicKilowattHours(hk,ach,volume);
            double C(double volume)=>H5057EquationKernel.DenormalizeCharacteristicKilowattHours(ck,ach,volume);
            double Corr(double volume)=>h<=0?0:H5057EquationKernel.Eq104AirHeatingDemandCorrection(
                ach*volume,profile0.HygienicAirChangePerHour*volume,0,0,days,daily,h,
                profile0.HeatingSetpointCelsius,climate.MonthlyOutdoorTemperatureCelsius[m],sensible);
            var branches=rows.Select(r=>new Branch(r.Definition.VentilationId.Value,H(r.Volume),C(r.Volume),0,Corr(r.Volume))).ToArray();
            var ownerMonth=new Month(m,H(totalVolume),C(totalVolume),0,Corr(totalVolume),branches);
            var old=prior!.Months[m];
            Require(fan.Months[m].Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(branches.Select(b=>b.VentilationId))&&old.Branches.Count==branches.Length&&
                old.Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.VentilationId)),
                "common treatment and fan branch roster mismatch");
            foreach(var b in branches)
            {
                var oldBranch=old.Branches.Single(x=>x.VentilationId==b.VentilationId);
                Require(Close(b.HeatingKwh,oldBranch.HeatingKwh)&&Close(b.CoolingKwh,oldBranch.CoolingKwh)&&
                    Close(b.HeatingCorrectionKwh,oldBranch.HeatingCorrectionKwh)&&oldBranch.SteamUsefulKwh==0,
                    "independent owner characteristic disagrees with branch receipt: "+b.VentilationId);
            }
            Require(Close(ownerMonth.HeatingKwh,branches.Sum(b=>b.HeatingKwh))&&Close(ownerMonth.CoolingKwh,branches.Sum(b=>b.CoolingKwh))&&
                Close(ownerMonth.HeatingCorrectionKwh,branches.Sum(b=>b.HeatingCorrectionKwh))&&
                Close(ownerMonth.HeatingKwh,old.HeatingKwh)&&Close(ownerMonth.CoolingKwh,old.CoolingKwh)&&
                Close(ownerMonth.HeatingCorrectionKwh,old.HeatingCorrectionKwh)&&old.SteamUsefulKwh==0,
                "independently evaluated common owner energy does not conserve branches");
            months.Add(ownerMonth);
        }
        return new(owner.OwnerKey,months);
    }
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
}
