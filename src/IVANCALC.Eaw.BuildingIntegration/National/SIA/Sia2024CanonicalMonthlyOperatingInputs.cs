using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.En16798;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// A twelve-month, country-neutral M1-6 operating schedule. All amounts are integrated from
/// source SIA/EN 16798 operating schedules on the supplied weather calendar; no thermal simulation
/// or hourly-to-monthly energy-result aggregation is involved. Process electricity is NOT a heat gain.
/// </summary>
public sealed record Sia2024CanonicalMonthlyOperatingInputs(
    string ZoneId, string ProfileId, IReadOnlyList<Sia2024CanonicalOperatingMonth> Months,
    string Provenance);

public sealed record Sia2024CanonicalOperatingMonth(
    int Month, double DurationHours, double OccupiedEquivalentHours,
    double MeanHeatingCriterionC, double MeanCoolingCriterionC,
    double OccupantSensibleGainKWh, double ApplianceSensibleGainKWh,
    double LightingSensibleGainKWh, double ProcessElectricityKWh,
    double MoistureProductionKg, double Co2ProductionLitres,
    double MeanVentilationHeatTransferCoefficientWPerK, double VentilatedVolumeCubicMetres)
{
    public double SensibleGainsKWh => OccupantSensibleGainKWh + ApplianceSensibleGainKWh + LightingSensibleGainKWh;
}

/// <summary>
/// P3: SIA2024 -> canonical MONTHLY operating inputs. Uses the exact existing hourly *schedule*
/// resolver to integrate source vectors (not the hourly ISO 52016 thermal solver). The climate
/// timestamp interpretation, installed lighting ownership and ventilation runtime owner are retained.
/// This adapter does not claim that monthly means reproduce hourly dynamic controls.
/// </summary>
public static class Sia2024CanonicalMonthlyOperatingAdapter
{
    public static IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> Materialize(
        EawResolvedEpbModel resolved, IReadOnlyList<int> monthBySample,
        IReadOnlyList<double> durationsHours)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        ArgumentNullException.ThrowIfNull(monthBySample);
        ArgumentNullException.ThrowIfNull(durationsHours);
        var samples=resolved.Climate.Samples;
        if(samples.Count is not (8760 or 8784) || monthBySample.Count!=samples.Count || durationsHours.Count!=samples.Count)
            throw new InvalidOperationException("P3-MONTHLY-HOLD: complete non-leap/leap hourly weather calendar and aligned month/duration rows are required.");
        var results=new List<Sia2024CanonicalMonthlyOperatingInputs>();
        foreach(var zone in resolved.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal))
        {
            if(!resolved.OperatingContextByZoneId.TryGetValue(zone.ZoneId,out var context) ||
               !resolved.UseByZoneId.TryGetValue(zone.ZoneId,out var use) ||
               use.OperatingProfile is null || use.Profile is not null)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: zone '{zone.ZoneId}' has no exclusively non-AT operating-profile ownership.");
            var system=context.SystemOwnership;
            var profile=context.OperatingProfile;
            // The frozen SIA source schedule is already a reference-lighting demand.
            // MONTHLY deliberately uses its calendar integral, not a simulated hourly daylight controller.
            // Dynamic modifications of the actual facade still require a separate monthly owner.
            if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.FixedSupplyTemperature ||
               system.HeatRecoveryControl==EawHeatRecoveryControlMode.AutoBypass ||
               system.NightVentilationControl!=EawNightVentilationControlMode.Off)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: zone '{zone.ZoneId}' uses dynamic ventilation supply, bypass or night cooling unavailable to the static monthly heat-transfer method.");
            if(system.LightingSystemAssigned && system.LightingSpecificConnectedPowerWattsPerSquareMetre is null &&
               profile.LightingGainWm2 is null)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: lighting heat-gain power is unowned in zone '{zone.ZoneId}'.");
            EpbOccupancyOperatingProfile? ventProfile=null;
            if(!string.IsNullOrWhiteSpace(system.VentilationOperatingProfileId))
                ventProfile=En16798Schedules.Get(system.VentilationOperatingProfileId);
            var buckets=Enumerable.Range(0,12).Select(_=>new double[12]).ToArray();
            var unoccupiedHours=0d;
            for(var i=0;i<samples.Count;i++)
            {
                var month=monthBySample[i];var dt=durationsHours[i];
                if(month is <1 or >12 || !(dt>0d) || !double.IsFinite(dt))
                    throw new InvalidOperationException("P3-MONTHLY-HOLD: weather chronology has an invalid month or duration.");
                var state=EawHourlyOperatingProfileResolver.MaterializeHour(profile,samples[i],resolved.Climate.Metadata?.TimestampMeaning);
                unoccupiedHours=state.OccupancyFactor>1e-9?0d:unoccupiedHours+dt;
                if(unoccupiedHours>=14d*24d)
                    throw new InvalidOperationException($"P3-MONTHLY-HOLD: zone '{zone.ZoneId}' has a long unoccupied period; ISO 52016 monthly Clause 6.6.11.5 requires a separately verified branch.");
                var ventState=ventProfile is null?state:EawHourlyOperatingProfileResolver.MaterializeHour(ventProfile,samples[i],resolved.Climate.Metadata?.TimestampMeaning);
                var actualFlow=EawHourlyVentilationRuntimeController.ResolveBase(system,ventState,zone.FloorAreaM2).OutdoorAirflowCubicMetresPerSecond;
                var hve=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(actualFlow,resolved.Climate.ElevationM);
                if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery)
                    hve*=1d-(system.SensibleHeatRecoveryEfficiency??throw new InvalidOperationException("P3-MONTHLY-HOLD: unowned heat-recovery effectiveness."));
                var h=use.HeatingSetpointIsOverride?use.HeatingSetpointCelsius:state.MinOperativeTemperatureC??use.HeatingSetpointCelsius;
                var c=use.CoolingSetpointIsOverride?use.CoolingSetpointCelsius??100d:state.MaxOperativeTemperatureC??use.CoolingSetpointCelsius??100d;
                if(!double.IsFinite(h)||!double.IsFinite(c)||c<h)
                    throw new InvalidOperationException($"P3-MONTHLY-HOLD: invalid heating/cooling criteria for '{zone.ZoneId}', month {month}.");
                var light=system.LightingSystemAssigned
                    ? system.LightingSpecificConnectedPowerWattsPerSquareMetre is { } p
                        ? p*Math.Clamp(state.LightingFactor,0d,1d)
                        : state.LightingGainWm2??0d
                    : 0d;
                var b=buckets[month-1];var area=zone.FloorAreaM2;
                b[0]+=dt;b[1]+=Math.Clamp(state.OccupancyFactor,0d,1d)*dt;
                b[2]+=dt*h;b[3]+=dt*c;
                b[4]+=(state.OccupantsDryGainWm2??0d)*area*dt/1000d;
                b[5]+=(state.AppliancesGainWm2??0d)*area*dt/1000d;
                b[6]+=light*area*dt/1000d;
                b[7]+=(state.ProcessElectricalPowerWm2??0d)*area*dt/1000d;
                b[8]+=(state.MoistureProductionGm2h??0d)*area*dt/1000d;
                b[9]+=(state.Co2ProductionLm2h??0d)*area*dt;
                b[10]+=dt*hve;b[11]+=dt*actualFlow*3600d;
            }
            var monthly=new List<Sia2024CanonicalOperatingMonth>(12);
            for(var m=0;m<12;m++)
            {
                var b=buckets[m];
                if(!(b[0]>0d)||b.Any(x=>!double.IsFinite(x)))
                    throw new InvalidOperationException($"P3-MONTHLY-HOLD: incomplete or invalid source schedule in zone '{zone.ZoneId}', month {m+1}.");
                monthly.Add(new(m+1,b[0],b[1],b[2]/b[0],b[3]/b[0],b[4],b[5],b[6],b[7],b[8],b[9],b[10]/b[0],b[11]));
            }
            results.Add(new(zone.ZoneId,profile.Id,monthly,
                $"{profile.Provenance.StandardId}: calendar- and source-schedule-integrated; actual airflow from {system.Source}; process electricity is not zone heat."));
        }
        return results;
    }

    /// <summary>Calendar-free 365-day stationary-week reference convention; this is a
    /// declared research assumption, not a source-specific holiday or real-year calendar.</summary>
    public static (double WeekdayDays,double WeekendDays) StationaryWeekDays(int month,double operatingDaysPerWeek=5d)
    {
        if(month is <1 or >12)throw new ArgumentOutOfRangeException(nameof(month));
        if(!double.IsFinite(operatingDaysPerWeek) || operatingDaysPerWeek<0d || operatingDaysPerWeek>7d)
            throw new ArgumentOutOfRangeException(nameof(operatingDaysPerWeek));
        var days=DateTime.DaysInMonth(2025,month);
        return (days*operatingDaysPerWeek/7d,days*(7d-operatingDaysPerWeek)/7d);
    }

    public static IReadOnlyList<Sia2024CanonicalMonthlyOperatingInputs> MaterializeFromAtNormative(
        Sia2024AtNormativeMonthlyContext resolved)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        if(!resolved.MonthlyAtBridgeReady)
            throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: monthly SIA/AT model inputs are not fully resolved.");
        var results=new List<Sia2024CanonicalMonthlyOperatingInputs>();
        foreach(var zone in resolved.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal))
        {
            if(!resolved.OperatingContextByZoneId.TryGetValue(zone.ZoneId,out var context) ||
               !resolved.UseByZoneId.TryGetValue(zone.ZoneId,out var use) ||
               use.OperatingProfile is null || use.Profile is not null)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: zone '{zone.ZoneId}' has no exclusively non-AT operating-profile ownership.");
            var system=context.SystemOwnership;
            var profile=context.OperatingProfile;
            // The frozen SIA source schedule is already a reference-lighting demand.
            // MONTHLY deliberately uses its calendar integral, not a simulated hourly daylight controller.
            // Dynamic modifications of the actual facade still require a separate monthly owner.
            if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.FixedSupplyTemperature ||
               system.HeatRecoveryControl==EawHeatRecoveryControlMode.AutoBypass ||
               system.NightVentilationControl!=EawNightVentilationControlMode.Off)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: zone '{zone.ZoneId}' uses dynamic ventilation supply, bypass or night cooling unavailable to the static monthly heat-transfer method.");
            if(system.LightingSystemAssigned && system.LightingSpecificConnectedPowerWattsPerSquareMetre is null &&
               profile.LightingGainWm2 is null)
                throw new InvalidOperationException($"P3-MONTHLY-HOLD: lighting heat-gain power is unowned in zone '{zone.ZoneId}'.");
            EpbOccupancyOperatingProfile? ventProfile=null;
            if(!string.IsNullOrWhiteSpace(system.VentilationOperatingProfileId))
                ventProfile=En16798Schedules.Get(system.VentilationOperatingProfileId);
            var buckets=Enumerable.Range(0,12).Select(_=>new double[12]).ToArray();
            // A climate-free stationary reference week: source profile.DaysPerWeek operating days
            // and (7 - DaysPerWeek) non-operating days, weighted by each month's day count. No specific year,
            // holidays, hourly weather or temperature chronology is inferred. Leap days require
            // a separate calendar owner and are intentionally not assumed for AT monthly climate.
            for(var month=1;month<=12;month++)
            for(var group=0;group<2;group++)
            for(var hour=1;hour<=24;hour++)
            {
                var dayType=group==0?EpbOperationalDayType.Weekday:EpbOperationalDayType.Weekend;
                var weekly=StationaryWeekDays(month,profile.DaysPerWeek);
                var dt=group==0?weekly.WeekdayDays:weekly.WeekendDays;
                var nominalDate=new DateOnly(2025,month,1); // Month key only; no calendar weekday interpretation.
                var state=EawHourlyOperatingProfileResolver.MaterializeCalendarHour(profile,nominalDate,dayType,hour);
                var ventState=ventProfile is null?state:EawHourlyOperatingProfileResolver.MaterializeCalendarHour(ventProfile,nominalDate,dayType,hour);
                var actualFlow=EawHourlyVentilationRuntimeController.ResolveBase(system,ventState,zone.FloorAreaM2).OutdoorAirflowCubicMetresPerSecond;
                var hve=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(actualFlow,resolved.ClimateContext.ElevationMetres ?? throw new InvalidOperationException("R7G-R2-MONTHLY-HOLD: site elevation missing"));
                if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery)
                    hve*=1d-(system.SensibleHeatRecoveryEfficiency??throw new InvalidOperationException("P3-MONTHLY-HOLD: unowned heat-recovery effectiveness."));
                var h=use.HeatingSetpointIsOverride?use.HeatingSetpointCelsius:state.MinOperativeTemperatureC??use.HeatingSetpointCelsius;
                var c=use.CoolingSetpointIsOverride?use.CoolingSetpointCelsius??100d:state.MaxOperativeTemperatureC??use.CoolingSetpointCelsius??100d;
                if(!double.IsFinite(h)||!double.IsFinite(c)||c<h)
                    throw new InvalidOperationException($"P3-MONTHLY-HOLD: invalid heating/cooling criteria for '{zone.ZoneId}', month {month}.");
                var light=system.LightingSystemAssigned
                    ? system.LightingSpecificConnectedPowerWattsPerSquareMetre is { } p
                        ? p*Math.Clamp(state.LightingFactor,0d,1d)
                        : state.LightingGainWm2??0d
                    : 0d;
                var b=buckets[month-1];var area=zone.FloorAreaM2;
                b[0]+=dt;b[1]+=Math.Clamp(state.OccupancyFactor,0d,1d)*dt;
                b[2]+=dt*h;b[3]+=dt*c;
                b[4]+=(state.OccupantsDryGainWm2??0d)*area*dt/1000d;
                b[5]+=(state.AppliancesGainWm2??0d)*area*dt/1000d;
                b[6]+=light*area*dt/1000d;
                b[7]+=(state.ProcessElectricalPowerWm2??0d)*area*dt/1000d;
                b[8]+=(state.MoistureProductionGm2h??0d)*area*dt/1000d;
                b[9]+=(state.Co2ProductionLm2h??0d)*area*dt;
                b[10]+=dt*hve;b[11]+=dt*actualFlow*3600d;
            }
            var monthly=new List<Sia2024CanonicalOperatingMonth>(12);
            for(var m=0;m<12;m++)
            {
                var b=buckets[m];
                if(!(b[0]>0d)||b.Any(x=>!double.IsFinite(x)))
                    throw new InvalidOperationException($"P3-MONTHLY-HOLD: incomplete or invalid source schedule in zone '{zone.ZoneId}', month {m+1}.");
                if(b[1]<1e-9 && DateTime.DaysInMonth(2025,m+1)>=14)
                    throw new InvalidOperationException($"R7G-R2-MONTHLY-HOLD: zone '{zone.ZoneId}' has a whole unoccupied month {m+1}; ISO 52016 long-absence branch is unqualified.");
                monthly.Add(new(m+1,b[0],b[1],b[2]/b[0],b[3]/b[0],b[4],b[5],b[6],b[7],b[8],b[9],b[10]/b[0],b[11]));
            }
            results.Add(new(zone.ZoneId,profile.Id,monthly,
                $"{profile.Provenance.StandardId}: AT_NORMATIVE site climate; stationary SIA reference week with {profile.DaysPerWeek:G3}/7 operating days and {7d-profile.DaysPerWeek:G3}/7 non-operating days; 365-day month lengths; actual airflow from {system.Source}; process electricity is not zone heat."));
        }
        return results;
    }
}
