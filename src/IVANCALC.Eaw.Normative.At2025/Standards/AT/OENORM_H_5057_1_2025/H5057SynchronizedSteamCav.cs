using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Common CAV air treatment for the explicitly installed electric steam / tolerance
/// class. Independently evaluates the common physical process at total normative airflow.
/// Uses the existing Table 4 and Eq.76–103 kernels; never promotes a diagnostic candidate.
/// The common outlet must satisfy every branch's independently evaluated KVS temperature.
/// </summary>
public static class H5057SynchronizedSteamCav
{
    static void Need(bool b,string s){if(!b)throw new InvalidOperationException("EAW-H5057-COMMON-STEAM: "+s);}
    static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);

    // Independent operator entry point for actual RK/SK; caller supplies the same calculated
    // building demand and postbalance period state that enter the national calculator.
    // The catalog-only RK branch is retained solely as an existing qualified comparator.
    public static H5057CommonAirTreatmentSettlement.Candidate Evaluate(
        H5057SharedFanOwner owner,EawProject project,IReadOnlyList<H5057RltDefinition> definitions,
        H5057RltResult raw,MonthlyDemandResult demand,ClimateResult climate,IUsageProfileService profiles,bool allowableComparison=false)
    {
        Need(demand.ClimateBasis==climate.Basis&&demand.Zones.Count==project.UseZones.Count&&
            demand.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id)),
            "incomplete or different climate demand state");
        var quantities=H5057SynchronizedNormativeCav.Evaluate(owner,project,profiles,definitions);
        Need(quantities.TreatmentBlockers.Count==0&&string.Equals(quantities.HumidityRequirement,"withTolerance",StringComparison.OrdinalIgnoreCase),
            "OFFICE humidity and installed treatment must agree");
        var fan=H5057CommonFanSettlement.EvaluateSynchronizedCav(owner,project,definitions,raw);
        var first=definitions[0];
        Need(first.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
            SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true}&&
            first.AirHeating is {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true},
            "explicit typed electric steam and indirect outdoor-air heating required");
        first.Humidifier!.Validate();first.AirHeating!.Validate();
        Need(first.HeatRecoveryKind==H5057HeatRecoveryKind.Heat&&first.HeatRecoveryFraction is double phi&&
            double.IsFinite(phi)&&phi>=0&&phi<=.90&&first.MoistureRecoveryFraction==0&&
            first.HeatingSupplyTemperatureLimitCelsius is >=17 and <=50&&first.CoolingSupplyTemperatureLimitCelsius is >=14 and <=28,
            "sensible-only recovery and supported supply limits required");
        Need(definitions.All(d=>d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling&&d.Humidifier==first.Humidifier&&
            d.AirHeating==first.AirHeating&&d.HeatRecoveryKind==first.HeatRecoveryKind&&d.HeatRecoveryFraction==first.HeatRecoveryFraction&&
            d.MoistureRecoveryFraction==0&&d.HeatingSupplyTemperatureLimitCelsius==first.HeatingSupplyTemperatureLimitCelsius&&
            d.CoolingSupplyTemperatureLimitCelsius==first.CoolingSupplyTemperatureLimitCelsius&&d.FrostProtection is null&&
            d.GroundHeatExchangerHeatingEfficiency==0&&d.GroundHeatExchangerCoolingEfficiency==0&&
            d.DailyRltHoursOverride is null&&d.MonthlyNightVentilationDays is null&&!d.UseDeclaredNightBuildingTransfer&&
            !d.IsCoupledNightCalendar&&!d.IsComparativeNightCalendar&&!d.UseAnnualProcessCharacteristic&&
            d.MonthlyProcessCharacteristics is null&&d.ProcessCharacteristicVariantNumber is null&&
            d.UseLoadResolvedKvsCharacteristics==first.UseLoadResolvedKvsCharacteristics&&
            d.UseCatalogSiteClimateConversion==first.UseCatalogSiteClimateConversion),
            "incompatible common process topology or competing characteristic authority");
        var actual=first.UseLoadResolvedKvsCharacteristics&&first.UseCatalogSiteClimateConversion;
        var signedScope=actual&&definitions.All(H5057SignedCoolingClimate.Supports);
        var signedPeriods=signedScope?H5057SignedCoolingClimate.VerifyPeriods(project,demand,climate):null;
        Need(actual||(!first.UseLoadResolvedKvsCharacteristics&&!first.UseCatalogSiteClimateConversion&&climate.Basis==ClimateBasis.Reference),
            "actual RK/SK requires explicit load-resolved catalog conversion");
        var rows=definitions.OrderBy(d=>d.VentilationId.Value,StringComparer.Ordinal).Select(d=>
        {
            var z=raw.Zones.Single(x=>x.VentilationId==d.VentilationId);
            var zone=project.UseZones.Single(x=>x.Id==z.ZoneId);
            var v=project.VentilationDefinitions.Single(x=>x.Id==d.VentilationId);
            var profile=zone.ResolveUsageProfile(profiles);
            var period=raw.OperatingPeriods.Single(x=>x.ZoneId==z.ZoneId);
            Need(v.HeatRecoveryTemperatureEfficiency==d.HeatRecoveryFraction&&v.HeatRecoveryMoistureEfficiency==0&&
                v.HeatRecoveryDuctCorrectionFactor==1&&!v.SummerBypassAvailable&&v.GroundHeatExchangerEfficiencyHeating==0&&
                v.GroundHeatExchangerEfficiencyCooling==0&&profile.CoolingSetpointCelsius.HasValue,
                "physical recovery or profile mismatch");
            return (D:d,Z:z,P:period,Profile:profile,Demand:demand.Zones.Single(x=>x.ZoneId==z.ZoneId));
        }).ToArray();
        var profile0=rows[0].Profile;
        Need(rows.All(x=>x.Demand.ClimateBasis==climate.Basis&&x.Profile.HeatingSetpointCelsius==profile0.HeatingSetpointCelsius&&
            x.Profile.CoolingSetpointCelsius==profile0.CoolingSetpointCelsius&&
            x.Profile.HygienicAirChangePerHour==profile0.HygienicAirChangePerHour&&
            x.Profile.RltAirChangePerHour==profile0.RltAirChangePerHour),"different profiles or climate demand");
        // The native branch commits Eq.99–103 as a complete annual transformation.
        // Check that exact authority before comparing any month with the unconverted raw
        // vectors. A single undefined month must never create a partially converted owner.
        if(actual)
        {
            Need(rows.All(x=>x.Z.SiteCharacteristicCandidates.Count==12),"missing annual native climate transformation receipt");
            var unavailable=rows.SelectMany(x=>x.Z.SiteCharacteristicCandidates.Select((s,i)=>(Month:i+1,Site:s))
                .Where(x=>!x.Site.SiteHeatingEnergy.HasValue||!x.Site.SiteCoolingEnergy.HasValue))
                .Select(x=>$"month {x.Month}: Gh={x.Site.HeatingDegreeHours:R}, Gc={x.Site.CoolingDegreeHours:R}")
                .Distinct(StringComparer.Ordinal).ToArray();
            Need(unavailable.Length==0,$"{climate.Basis} annual Eq.99–103 transformation unsupported: "+string.Join("; ",unavailable));
        }
        var catalog=H5057RltCalculator.ResolveProcessCharacteristics(first);
        Need(catalog is {Count:12},"missing monthly steam characteristic");
        var ach=profile0.RltAirChangePerHour!.Value;var daily=profile0.DailyRltHours!.Value;
        var sensible=first.HeatRecoveryFraction!.Value;
        var months=new List<H5057CommonAirTreatmentSettlement.Month>();
        for(int m=0;m<12;m++)
        {
            var p=rows[0].P.Months[m];var days=p.CalendarDays;
            var h=p.UsageDaysHeating!.Value;var c=p.UsageDaysCooling!.Value;
            var qm=quantities.Months[m];
            var totalFlow=qm.Branches.Sum(b=>b.NormativeFlow);
            Need(rows.All(x=>Near(x.P.Months[m].UsageDaysHeating!.Value,h)&&Near(x.P.Months[m].UsageDaysCooling!.Value,c)&&
                Near(x.Z.MonthlyFanReceipts[m].IntegratedVolume,qm.Branches.Single(b=>b.VentilationId==x.D.VentilationId.Value).AirVolume)&&
                Near(x.Z.EffectiveAirVolumeCubicMetres,qm.Branches.Single(b=>b.VentilationId==x.D.VentilationId.Value).NormativeFlow/ach)),
                "period, normative volume or fan receipt differs within owner month "+(m+1));
            var outdoor=climate.MonthlyOutdoorTemperatureCelsius[m];var indoor=profile0.HeatingSetpointCelsius;
            var firstPeriod=signedPeriods?.Zones.SingleOrDefault(x=>x.ZoneId==rows[0].Z.ZoneId);
            bool signedMonth=signedScope&&outdoor>indoor&&rows.All(x=>H5057SignedCoolingClimate.IsInactive(m,days,outdoor,
                x.P,signedPeriods?.Zones.SingleOrDefault(y=>y.ZoneId==x.Z.ZoneId),x.Demand,climate.Basis));
            // Each branch must independently prove inactive heating before the owner can use it.
            Need(!actual||outdoor<=indoor||signedMonth,$"{climate.Basis} month {m+1}: signed Gh requires all branches to have canonical inactive heating");
            var th=first.HeatingSupplyTemperatureLimitCelsius;var tc=first.CoolingSupplyTemperatureLimitCelsius;
            if(actual)
            {
                // §8.2 LE quantities for the temperature boundary use the same actual climate
                // and normative reference volume as the branches, not nameplate process flow.
                var schedule=H5057NormativeDefaults.ResolveNearestDailySchedule(profile0.DailyUsageHours);
                H5057SiteCharacteristicReceipt Le(double flow)
                {
                    var v=flow/ach;
                    var factor=profile0.HygienicAirChangePerHour*v*p.UsageDays/days/1000;
                    var leH=H5057NormativeDefaults.AirRenewalHeatingWhPerCubicMetrePerHour(m,schedule)*(1-sensible)*factor;
                    var leC=H5057NormativeDefaults.AirRenewalCoolingWhPerCubicMetrePerHour(m,schedule)*(1-sensible)*factor;
                    return signedMonth
                        ? H5057SignedCoolingClimate.Evaluate(m,indoor,outdoor,days,p.UsageDays>0?leH*h/p.UsageDays:0,
                            leC,0,0,rows[0].P,firstPeriod,rows[0].Demand,climate.Basis)
                        : H5057EquationKernel.SiteCharacteristicCandidate(m,indoor,outdoor,days,leH,leC,0);
                }
                var le=Le(totalFlow);
                Need(le.SiteHeatingEnergy.HasValue&&(c==0||le.SiteCoolingEnergy.HasValue),
                    $"{climate.Basis} month {m+1}: unsupported Eq.99–103 LE degree-hours H={le.HeatingDegreeHours:R} C={le.CoolingDegreeHours:R}");
                var mean=totalFlow*daily*p.UsageDays/(24*days);
                var t=H5057ProcessBoundaryDiagnostic.KvsTemperature(rows.Sum(x=>x.Demand.HeatingDemand[m]),rows.Sum(x=>x.Demand.CoolingDemand[m]),
                    le.SiteHeatingEnergy!.Value,le.SiteCoolingEnergy??0,mean,mean,days,indoor,profile0.CoolingSetpointCelsius!.Value,
                    th,tc,rows.Sum(x=>x.Z.MonthlyFanReceipts[m].SupplyHeatingEnergy),rows.Sum(x=>x.Z.MonthlyFanReceipts[m].SupplyCoolingEnergy));
                th=t.HeatingAhuOutlet;tc=t.CoolingAhuOutlet;
                Need((h==0||(th>10&&th<=50))&&(c==0||(tc>10&&tc<=28)),
                    $"{climate.Basis} month {m+1}: common KVS outlet outside characteristic domain");
                foreach(var x in rows)
                {
                    var v=x.Z.KvsTemperatureReceipts.Count==12?x.Z.KvsTemperatureReceipts[m]:null;
                    Need(v is not null&&(h==0||Near(v.HeatingAhuOutlet,th))&&(c==0||Near(v.CoolingAhuOutlet,tc)),
                        $"{climate.Basis} month {m+1}: common KVS outlet cannot satisfy independently calculated branch {x.Z.ZoneId.Value}");
                }
            }
            var k=catalog![m];
            H5057CommonAirTreatmentSettlement.Branch Calculate(string id,double flow)
            {
                var heat=H5057EquationKernel.ApplyOperatingTime(H5057EquationKernel.ProcessHeatingAtSupplyTemperature(k,th),
                    daily,h,days,H5057OperatingTimeCorrectionKind.Heating)*flow/1000;
                var cooling=H5057EquationKernel.InspectCoolingCharacteristic(k,tc,daily,c,days,c>0?flow:0,H5057HumidityRequirement.WithTolerance);
                Need(!actual||cooling.SourceSupported||allowableComparison&&tc>10&&tc<=28&&
                    double.IsFinite(cooling.RawCharacteristic)&&cooling.RawCharacteristic<0&&cooling.CandidateEnergy==0,
                    $"{climate.Basis} month {m+1}: unsupported Eq.82–84 cooling characteristic {cooling.RawCharacteristic:R}");
                var steam=H5057EquationKernel.ApplyOperatingTime(k.SteamHumidificationWhPerCubicMetrePerHour,
                    daily,h,days,H5057OperatingTimeCorrectionKind.Humidification)*flow/1000;
                var cool=cooling.CandidateEnergy;
                var correction=h<=0?0:H5057EquationKernel.Eq104AirHeatingDemandCorrection(flow,profile0.HygienicAirChangePerHour*flow/ach,
                    0,0,days,daily,h,indoor,outdoor,sensible);
                if(actual)
                {
                    var site=signedMonth
                        ? H5057SignedCoolingClimate.Evaluate(m,indoor,outdoor,days,heat,cool,steam,correction,rows[0].P,firstPeriod,rows[0].Demand,climate.Basis)
                        : H5057EquationKernel.SiteCharacteristicCandidate(m,indoor,outdoor,days,heat,cool,steam);
                    Need(site.SiteHeatingEnergy.HasValue&&site.SiteCoolingEnergy.HasValue,
                        $"{climate.Basis} month {m+1}: unsupported Eq.99–103 process degree-hours H={site.HeatingDegreeHours:R} C={site.CoolingDegreeHours:R}");
                    heat=site.SiteHeatingEnergy!.Value;cool=site.SiteCoolingEnergy!.Value;
                    Need(Near(site.SiteSteamEnergy,steam),"Eq.101 steam must be invariant");
                }
                return new(id,heat,cool,steam,correction);
            }
            var common=Calculate(owner.OwnerKey,totalFlow);
            var branches=qm.Branches.Select(b=>Calculate(b.VentilationId,b.NormativeFlow)).ToArray();
            Need(Near(common.HeatingKwh,branches.Sum(b=>b.HeatingKwh))&&Near(common.CoolingKwh,branches.Sum(b=>b.CoolingKwh))&&
                Near(common.SteamUsefulKwh,branches.Sum(b=>b.SteamUsefulKwh))&&Near(common.HeatingCorrectionKwh,branches.Sum(b=>b.HeatingCorrectionKwh)),
                "common treatment does not conserve branches");
            foreach(var b in branches)
            {
                var z=rows.Single(x=>x.D.VentilationId.Value==b.VentilationId).Z;
                // CompletePostBalance still has the raw branch vectors at this point.
                // For an already completed candidate reconcile the retained owner rows instead.
                var old=raw.SharedTreatmentCandidates?.SingleOrDefault(x=>x.OwnerKey==owner.OwnerKey)?.Months[m].Branches.Single(x=>x.VentilationId==b.VentilationId);
                Need(Near(b.HeatingKwh,old?.HeatingKwh??z.UsefulHeatingConditioning[m])&&
                    Near(b.CoolingKwh,old?.CoolingKwh??z.UsefulCoolingConditioning[m])&&
                    Near(b.SteamUsefulKwh,old?.SteamUsefulKwh??z.UsefulHumidification[m])&&
                    Near(b.HeatingCorrectionKwh,old?.HeatingCorrectionKwh??z.AirHeatingDemandCorrection[m]),
                    $"{climate.Basis} month {m+1}: native branch characteristic mismatch {b.VentilationId}");
            }
            Need(fan.Months[m].Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.VentilationId)),
                "fan and treatment roster mismatch");
            months.Add(new(m,common.HeatingKwh,common.CoolingKwh,common.SteamUsefulKwh,common.HeatingCorrectionKwh,branches));
        }
        return new(owner.OwnerKey,months.AsReadOnly());
    }
}
