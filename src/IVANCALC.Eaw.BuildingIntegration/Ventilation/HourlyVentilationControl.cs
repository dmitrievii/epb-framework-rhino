using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Resolved airflow for one hourly zone step. The provenance intentionally distinguishes the temporary
/// EAW runtime controller from the future EN 16798-7 actual-airflow calculation.</summary>
public sealed record EawHourlyVentilationControlResult(
    double OutdoorAirflowCubicMetresPerSecond,
    double RuntimeFactor,
    bool MechanicalRuntimeActive,
    bool NightVentilationActive,
    string Source);


/// <summary>Resolved mechanical-ventilation supply state for one hourly thermal step.</summary>
public sealed record EawHourlyVentilationSupplyControlResult(
    double SupplyAirTemperatureCelsius,
    bool HeatRecoveryActive,
    bool HeatRecoveryBypassed,
    string Source);

public static class EawHourlyVentilationRuntimeController
{
    private const double Epsilon=1e-12;

    public static EawHourlyVentilationControlResult ResolveBase(
        EawHourlyZoneSystemOwnership system,
        EpbHourlyOperatingState state,
        double floorAreaSquareMetres)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(state);
        if(!double.IsFinite(floorAreaSquareMetres)||floorAreaSquareMetres<=0d)
            throw new ArgumentOutOfRangeException(nameof(floorAreaSquareMetres));

        if(system.MechanicalVentilationInstalled)
        {
            var design=system.MechanicalOutdoorAirflowCubicMetresPerSecond
                ?? throw new InvalidOperationException($"Zone {system.ZoneId} mechanical ventilation is installed but design airflow is unresolved.");
            var occupancy=Math.Clamp(state.OccupancyFactor,0d,1d);
            var factor=system.VentilationRuntimeControl switch
            {
                EawVentilationRuntimeControlMode.Constant => 1d,
                EawVentilationRuntimeControlMode.OccupancySchedule => occupancy>0d ? occupancy : system.UnoccupiedMechanicalFlowFraction,
                EawVentilationRuntimeControlMode.OccupancyWithMinimum => occupancy>0d
                    ? system.MinimumOccupiedMechanicalFlowFraction+(1d-system.MinimumOccupiedMechanicalFlowFraction)*occupancy
                    : system.UnoccupiedMechanicalFlowFraction,
                EawVentilationRuntimeControlMode.UseProfileSchedule => state.VentilationRuntimeFactor
                    ?? throw new InvalidOperationException($"Zone {system.ZoneId} selects UseProfileSchedule but the resolved hourly operating state has no ventilation runtime factor."),
                _ => throw new ArgumentOutOfRangeException(nameof(system.VentilationRuntimeControl),system.VentilationRuntimeControl,"Unsupported ventilation runtime controller."),
            };
            factor=Math.Clamp(factor,0d,1d);
            var flow=design*factor;
            return new(flow,factor,flow>Epsilon,false,$"EAW_MECHANICAL_RUNTIME:{system.VentilationRuntimeControl}");
        }

        if(state.MinimumVentilationRateLpsM2 is null && state.VentilationRequirementReference is { } requirementReference)
        {
            var naturalOwner=system.Diagnostics.Any(x=>x.StartsWith("NATURAL_REQUIREMENT_AIRFLOW_OWNER:",StringComparison.Ordinal));
            if(!naturalOwner)
                throw new InvalidOperationException($"Zone {system.ZoneId} has a use-profile ventilation requirement reference, but no actual airflow owner. Requirement evidence is not converted to actual airflow; assign a mechanical/natural/infiltration airflow model explicitly.");
            var naturalRequirementLpsM2=requirementReference.KnownComponentTotalLpsM2;
            if(!double.IsFinite(naturalRequirementLpsM2)||naturalRequirementLpsM2<0d)
                throw new InvalidOperationException($"Zone {system.ZoneId} NATURAL airflow owner received an invalid use-profile ventilation requirement ({naturalRequirementLpsM2} l/(s·m²)).");
            var factor=state.VentilationRuntimeFactor ?? Math.Clamp(state.OccupancyFactor,0d,1d);
            factor=Math.Clamp(factor,0d,1d);
            var naturalActual=naturalRequirementLpsM2*floorAreaSquareMetres*factor/1000d;
            return new(naturalActual,factor,false,false,"NATURAL_USE_PROFILE_REQUIREMENT_OWNER");
        }
        if(state.MinimumVentilationRateLpsM2 is null && state.VentilationRequirementReference is null &&
           system.Diagnostics.Any(x=>x.StartsWith("NONAT_VENTILATION_UNRESOLVED_ZERO:",StringComparison.Ordinal)))
            return new(0d,0d,false,false,"NONAT_VENTILATION_UNRESOLVED_ZERO_EXPLICIT");
        var requirement=state.MinimumVentilationRateLpsM2
            ?? throw new InvalidOperationException($"Zone {system.ZoneId} has neither an installed mechanical airflow owner nor an EN 16798 minimum ventilation requirement.");
        var actual=requirement*floorAreaSquareMetres*Math.Clamp(state.OccupancyFactor,0d,1d)/1000d;
        return new(actual,Math.Clamp(state.OccupancyFactor,0d,1d),false,false,"EN16798_REQUIREMENT_AS_ACTUAL_OCCUPANCY_GATED");
    }

    /// <summary>
    /// Applies the temporary EAW night free-cooling controller to the scheduled/base airflow. The source usage
    /// profile supplies only a daily night-ventilation duration, not an hour-by-hour chronology; therefore the
    /// duration is explicitly allocated to the last N hourly intervals ending at 06:00 local source time.
    /// </summary>
    public static EawHourlyVentilationControlResult ResolveDynamic(
        EawHourlyZoneSystemOwnership system,
        EpbHourlyOperatingState state,
        double floorAreaSquareMetres,
        double outdoorAirTemperatureCelsius,
        double previousReturnAirTemperatureCelsius,
        double heatingCriterionCelsius,
        double coolingCriterionCelsius)
    {
        var baseline=ResolveBase(system,state,floorAreaSquareMetres);
        if(system.NightVentilationControl!=EawNightVentilationControlMode.FreeCooling ||
           !system.NightVentilationAvailable ||
           system.NightVentilationAirflowCubicMetresPerSecond is not >0d ||
           system.NightVentilationHoursPerDay is not >0d ||
           state.OccupancyFactor>1e-9 ||
           !IsAllocatedNightWindow(state.SourceHour1To24,system.NightVentilationHoursPerDay.Value))
            return baseline;

        // Explicit EAW free-cooling guard, deliberately aligned with the existing heat-recovery bypass policy:
        // the previous-hour zone return air requests cooling, outdoor air can remove heat, and direct outdoor
        // supply will not cross below the active heating criterion.
        var freeCooling=FreeCoolingEligible(previousReturnAirTemperatureCelsius,outdoorAirTemperatureCelsius,heatingCriterionCelsius,coolingCriterionCelsius);
        if(!freeCooling) return baseline;

        var nightFlow=system.NightVentilationAirflowCubicMetresPerSecond.Value;
        var actual=Math.Max(baseline.OutdoorAirflowCubicMetresPerSecond,nightFlow);
        return baseline with
        {
            OutdoorAirflowCubicMetresPerSecond=actual,
            NightVentilationActive=actual>baseline.OutdoorAirflowCubicMetresPerSecond+Epsilon,
            Source=actual>baseline.OutdoorAirflowCubicMetresPerSecond+Epsilon
                ? baseline.Source+"+EAW_NIGHT_FREE_COOLING"
                : baseline.Source,
        };
    }

    /// <summary>
    /// Resolves the same-hour ventilation supply temperature from system ownership and the previous-hour return-air
    /// state. AUTO_BYPASS is an explicit EAW free-cooling rule and is shared by ISO 52016 and legacy ISO 13790 adapters.
    /// </summary>
    public static EawHourlyVentilationSupplyControlResult ResolveSupplyTemperature(
        EawHourlyZoneSystemOwnership system,
        double outdoorAirTemperatureCelsius,
        double previousReturnAirTemperatureCelsius,
        double heatingCriterionCelsius,
        double coolingCriterionCelsius,
        double actualOutdoorAirflowCubicMetresPerSecond)
    {
        ArgumentNullException.ThrowIfNull(system);
        foreach(var value in new[]{outdoorAirTemperatureCelsius,previousReturnAirTemperatureCelsius,heatingCriterionCelsius,coolingCriterionCelsius,actualOutdoorAirflowCubicMetresPerSecond})
            if(!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(outdoorAirTemperatureCelsius),"Ventilation supply-control inputs must be finite.");
        if(actualOutdoorAirflowCubicMetresPerSecond<0d) throw new ArgumentOutOfRangeException(nameof(actualOutdoorAirflowCubicMetresPerSecond));
        if(!system.MechanicalVentilationInstalled)
            return new(outdoorAirTemperatureCelsius,false,false,"OUTDOOR_AIR_NO_MECHANICAL_VENTILATION");
        if(actualOutdoorAirflowCubicMetresPerSecond<=Epsilon)
            return new(outdoorAirTemperatureCelsius,false,false,"MECHANICAL_VENTILATION_OFF");

        return system.VentilationSupplyControl switch
        {
            EawVentilationSupplyControlMode.OutdoorAir => new(outdoorAirTemperatureCelsius,false,false,"OUTDOOR_AIR"),
            EawVentilationSupplyControlMode.FixedSupplyTemperature => new(
                system.FixedSupplyAirTemperatureCelsius ?? throw new InvalidOperationException($"Zone {system.ZoneId} fixed-supply control has no supply temperature."),
                false,false,"FIXED_SUPPLY_TEMPERATURE"),
            EawVentilationSupplyControlMode.HeatRecovery => ResolveHeatRecoverySupply(
                system,outdoorAirTemperatureCelsius,previousReturnAirTemperatureCelsius,heatingCriterionCelsius,coolingCriterionCelsius),
            _ => throw new ArgumentOutOfRangeException(nameof(system.VentilationSupplyControl),system.VentilationSupplyControl,"Unsupported ventilation supply control."),
        };
    }

    private static EawHourlyVentilationSupplyControlResult ResolveHeatRecoverySupply(
        EawHourlyZoneSystemOwnership system,
        double outdoorAirTemperatureCelsius,
        double previousReturnAirTemperatureCelsius,
        double heatingCriterionCelsius,
        double coolingCriterionCelsius)
    {
        var eta=system.SensibleHeatRecoveryEfficiency
            ?? throw new InvalidOperationException($"Zone {system.ZoneId} heat-recovery control has no sensible efficiency.");
        if(system.HeatRecoveryControl==EawHeatRecoveryControlMode.AutoBypass)
        {
            var bypassed=previousReturnAirTemperatureCelsius>=coolingCriterionCelsius-1e-6 &&
                         outdoorAirTemperatureCelsius<previousReturnAirTemperatureCelsius &&
                         outdoorAirTemperatureCelsius>=heatingCriterionCelsius;
            if(bypassed) return new(outdoorAirTemperatureCelsius,false,true,"HEAT_RECOVERY_AUTO_BYPASS_FREE_COOLING");
        }
        else if(system.HeatRecoveryControl!=EawHeatRecoveryControlMode.Always)
            throw new InvalidOperationException($"Zone {system.ZoneId} heat-recovery supply requires ALWAYS or AUTO_BYPASS control.");

        var supply=outdoorAirTemperatureCelsius+eta*(previousReturnAirTemperatureCelsius-outdoorAirTemperatureCelsius);
        return new(supply,true,false,"HEAT_RECOVERY");
    }

    internal static bool FreeCoolingEligible(double zoneC,double outdoorC,double heatingC,double coolingC)
        => zoneC>=coolingC-1e-6 && outdoorC<zoneC && outdoorC>=heatingC;

    internal static bool IsAllocatedNightWindow(int sourceHour1To24,double durationHours)
    {
        if(sourceHour1To24 is <1 or >24 || !double.IsFinite(durationHours) || durationHours<=0d) return false;
        // Hourly engine: round a normative/profile daily duration to the nearest complete hourly interval.
        var count=Math.Clamp((int)Math.Round(durationHours,MidpointRounding.AwayFromZero),1,24);
        for(var k=0;k<count;k++)
        {
            var zeroBased=((6-count+k)%24+24)%24;
            var hour=zeroBased+1;
            if(sourceHour1To24==hour) return true;
        }
        return false;
    }
}
