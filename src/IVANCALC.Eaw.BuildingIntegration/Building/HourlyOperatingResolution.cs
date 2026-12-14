using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.En16798;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Single ISO 52016 capacity policy. One installed service owns at most one
/// zone-side rated power. An absent rating is a non-binding numerical ceiling;
/// an absent service is zero. This default is never generator nameplate evidence.</summary>
public static class EawHvacCapacityLimits
{
    public const double UnspecifiedInstalledWatts = 1_000_000d;
    public static double Resolve(bool installed, double? declaredWatts, string zoneId, string service)
    {
        if (!installed) return 0d;
        if (declaredWatts is not { } rated) return UnspecifiedInstalledWatts;
        if (!double.IsFinite(rated) || rated<0d || rated>1e9)
            throw new InvalidOperationException($"EAW-HVAC-RATED-POWER-INVALID: zone={zoneId}; service={service}; value={rated} W; rated power must be non-negative.");
        return rated;
    }
}

public enum EawHvacCapacityMode
{
    IdealLoadNeeds,
    InstalledCapacity,
}

public enum EawSystemPerformanceKind
{
    None,
    Efficiency,
    Cop,
    Eer,
    DeclaredRatio,
}

public enum EawVentilationSupplyControlMode
{
    OutdoorAir,
    HeatRecovery,
    FixedSupplyTemperature,
}

public enum EawHeatRecoveryControlMode
{
    Off,
    Always,
    AutoBypass,
}

/// <summary>
/// Interim hourly runtime controller for an installed mechanical ventilation system. The controller owns only
/// availability/modulation of the authored design outdoor-air flow; airflow physics will be replaced by the
/// dedicated EN 16798-7/-5 owner when that system module is integrated.
/// </summary>
public enum EawVentilationRuntimeControlMode
{
    Constant,
    OccupancySchedule,
    OccupancyWithMinimum,
    UseProfileSchedule,
}

/// <summary>Explicit EAW free-cooling night-ventilation policy. This is not presented as an EN 16798 rule.</summary>
public enum EawNightVentilationControlMode
{
    Off,
    FreeCooling,
}

/// <summary>
/// Resolved technical-system ownership required by the generic hourly EPB path. This contract is deliberately
/// independent from Grasshopper authoring objects: UI/system authoring layers adapt their richer objects into it.
/// Capacity/performance/carrier fields are physical system evidence; the zone heat-balance remains separate from
/// final-energy conversion.
/// </summary>
public sealed record EawHourlyZoneSystemOwnership(
    string ZoneId,
    bool HeatingSystemInstalled,
    bool CoolingSystemInstalled,
    bool LightingSystemAssigned,
    bool MechanicalVentilationInstalled,
    double? MechanicalOutdoorAirflowCubicMetresPerSecond,
    double? SensibleHeatRecoveryEfficiency,
    bool SummerBypassAvailable,
    string Source,
    IReadOnlyList<string> Diagnostics,
    double? LightingSpecificConnectedPowerWattsPerSquareMetre = null,
    EawHvacCapacityMode CapacityMode = EawHvacCapacityMode.InstalledCapacity,
    double? MaximumHeatingPowerWatts = null,
    double? MaximumCoolingPowerWatts = null,
    EawSystemPerformanceKind HeatingPerformanceKind = EawSystemPerformanceKind.None,
    double? HeatingPerformanceCoefficient = null,
    string? HeatingEnergyCarrierId = null,
    EawSystemPerformanceKind CoolingPerformanceKind = EawSystemPerformanceKind.None,
    double? CoolingPerformanceCoefficient = null,
    string? CoolingEnergyCarrierId = null,
    EawVentilationSupplyControlMode VentilationSupplyControl = EawVentilationSupplyControlMode.OutdoorAir,
    EawHeatRecoveryControlMode HeatRecoveryControl = EawHeatRecoveryControlMode.Off,
    double? FixedSupplyAirTemperatureCelsius = null,
    EawVentilationRuntimeControlMode VentilationRuntimeControl = EawVentilationRuntimeControlMode.OccupancyWithMinimum,
    double MinimumOccupiedMechanicalFlowFraction = 0d,
    double UnoccupiedMechanicalFlowFraction = 0d,
    string? VentilationOperatingProfileId = null,
    bool NightVentilationAvailable = false,
    double? NightVentilationAirflowCubicMetresPerSecond = null,
    double? NightVentilationHoursPerDay = null,
    EawNightVentilationControlMode NightVentilationControl = EawNightVentilationControlMode.Off)
{
    // Frozen technical-system capability; unrelated to H5059 constant-light correction factor.
    public bool? LightingDimmingAvailable { get; init; }
    public EpbLightingDaylightDeskModel? LightingDaylightDeskModel { get; init; }
    public double? LightingRatedArtificialIlluminanceLux { get; init; }
    public IReadOnlyList<EpbLightingDimmingPoint>? LightingDimmingCurve { get; init; }
    public IReadOnlyList<EpbLightingSwitchGroup>? LightingSwitchingGroups { get; init; }

    public bool IsValid
    {
        get
        {
            if(string.IsNullOrWhiteSpace(ZoneId)) return false;
            if(MechanicalVentilationInstalled && MechanicalOutdoorAirflowCubicMetresPerSecond is not > 0d) return false;
            if(SensibleHeatRecoveryEfficiency is not null and (<0d or >1d)) return false;
            if(LightingSpecificConnectedPowerWattsPerSquareMetre is { } lp && (!double.IsFinite(lp) || lp<=0d)) return false;
            if(MaximumHeatingPowerWatts is { } hp && (!double.IsFinite(hp) || hp<0d)) return false;
            if(MaximumCoolingPowerWatts is { } cp && (!double.IsFinite(cp) || cp<0d)) return false;
            if(HeatingPerformanceCoefficient is { } hpc && (!double.IsFinite(hpc) || hpc<=0d)) return false;
            if(CoolingPerformanceCoefficient is { } cpc && (!double.IsFinite(cpc) || cpc<=0d)) return false;
            if(VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery)
            {
                if(!MechanicalVentilationInstalled || SensibleHeatRecoveryEfficiency is not >0d) return false;
                if(HeatRecoveryControl==EawHeatRecoveryControlMode.Off) return false;
                if(HeatRecoveryControl==EawHeatRecoveryControlMode.AutoBypass && !SummerBypassAvailable) return false;
            }
            if(VentilationSupplyControl==EawVentilationSupplyControlMode.FixedSupplyTemperature &&
               (FixedSupplyAirTemperatureCelsius is null || !double.IsFinite(FixedSupplyAirTemperatureCelsius.Value))) return false;
            if(!double.IsFinite(MinimumOccupiedMechanicalFlowFraction) || MinimumOccupiedMechanicalFlowFraction is <0d or >1d) return false;
            if(!double.IsFinite(UnoccupiedMechanicalFlowFraction) || UnoccupiedMechanicalFlowFraction is <0d or >1d) return false;
            if(NightVentilationAirflowCubicMetresPerSecond is { } nq && (!double.IsFinite(nq) || nq<=0d)) return false;
            if(NightVentilationHoursPerDay is { } nh && (!double.IsFinite(nh) || nh<=0d || nh>24d)) return false;
            if(NightVentilationControl!=EawNightVentilationControlMode.Off)
            {
                if(!NightVentilationAvailable || NightVentilationAirflowCubicMetresPerSecond is not >0d || NightVentilationHoursPerDay is not >0d) return false;
            }
            // Missing installed rated capacity is valid and becomes the 1 MW
            // non-binding numerical ceiling at ISO 52016 materialization.
            // A declared zero is valid: an installed emitter may be disabled
            // without deleting its physical ownership. No useful output.
            return true;
        }
    }
}

public sealed record EawHourlySystemOwnershipSet(
    IReadOnlyDictionary<string,EawHourlyZoneSystemOwnership> ByZoneId,
    IReadOnlyList<string> Diagnostics)
{
    public bool Covers(IReadOnlySet<string> zoneIds) =>
        zoneIds.All(ByZoneId.ContainsKey) && ByZoneId.Keys.All(zoneIds.Contains) && ByZoneId.Values.All(x=>x.IsValid) && !Diagnostics.Any(x=>x.StartsWith("ERROR:",StringComparison.Ordinal));
}

/// <summary>
/// One stable-zone operating context after use-profile and system ownership have been resolved, but before the
/// climate time axis is materialized. It is therefore safe to keep in EawResolvedEpbModel.
/// </summary>
public sealed record EawResolvedZoneOperatingContext(
    string ZoneId,
    EawUseContextDefinition Use,
    EpbOccupancyOperatingProfile OperatingProfile,
    EawHourlyZoneSystemOwnership SystemOwnership,
    string TemperatureControlBasis,
    IReadOnlyList<string> Diagnostics);

/// <summary>
/// Transparent bridge from broad B 8110-5 building-use profiles to the currently available EN 16798-1 Annex-C
/// generic operating profiles. This is an EAW preprocessor mapping, not a normative equivalence table. Explicit
/// EpbOccupancyOperatingProfile input always wins over this mapping.
/// </summary>
public static class EawHourlyOperatingProfileResolver
{
    private static readonly IReadOnlyDictionary<string,string> DefaultMap =
        new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["WG_1_2"] = "residential_detached_house",
            ["WG_3_9"] = "residential_apartment",
            ["WG_10_PLUS"] = "residential_apartment",
            ["OFFICE"] = "office_landscaped",
            ["EDUCATION"] = "school_classroom",
            ["RESTAURANT"] = "restaurant",
            ["RETAIL"] = "department_store",
        };

    public static bool TryResolveDefault(string useProfileId, out EpbOccupancyOperatingProfile profile, out string source)
    {
        if(DefaultMap.TryGetValue(useProfileId.Trim(),out var id))
        {
            profile=En16798Schedules.Get(id);
            source=$"EAW_M1_6_BRIDGE_DEFAULT:{useProfileId.Trim().ToUpperInvariant()}->{id}";
            return true;
        }
        profile=null!;
        source=$"UNRESOLVED_NO_EN16798_ANNEX_C_BRIDGE:{useProfileId.Trim().ToUpperInvariant()}";
        return false;
    }

    public static EpbHourlyOperatingState MaterializeHour(
        EpbOccupancyOperatingProfile profile,
        EpbWeatherSample sample,
        EpbWeatherTimestampMeaning? timestampMeaning,
        IEpbOperationalCalendar? calendar=null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(sample);
        calendar ??= new EpbWeekdayWeekendCalendar();

        var intervalDate = timestampMeaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd
            ? sample.Timestamp.AddTicks(-1)
            : sample.Timestamp;
        var date=DateOnly.FromDateTime(intervalDate.DateTime);
        var sourceHour=ResolveSourceHour(sample,timestampMeaning);
        return MaterializeCalendarHour(profile,date,calendar.GetDayType(date),sourceHour);
    }

    /// <summary>Evaluate source SIA/EN operating schedules without an hourly WEATHER sample.
    /// Used by the R7G R2 stationary-week monthly integration; date supplies only the month
    /// to the published monthly schedule modifier, not an inferred climate chronology.</summary>
    public static EpbHourlyOperatingState MaterializeCalendarHour(
        EpbOccupancyOperatingProfile profile,DateOnly date,EpbOperationalDayType dayType,int sourceHour)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if(sourceHour is <1 or >24)throw new ArgumentOutOfRangeException(nameof(sourceHour));
        var day=profile.Select(dayType);
        var monthly=profile.MonthlyModifier(date.Month);
        var occ=day.Occupants[sourceHour-1]*monthly;
        var app=day.Appliances[sourceHour-1]*monthly;
        var light=day.Lighting[sourceHour-1]*monthly;
        var occupied=occ>0d;
        var ventilationRuntime=profile.VentilationRuntimeProfile is null
            ? (double?)null
            : Math.Clamp(profile.VentilationRuntimeProfile.Factor(dayType,sourceHour)*monthly,0d,1d);
        double? processElectrical=null;
        if(profile.ProcessLoadReference is { } process)
        {
            process.Validate();
            processElectrical=process.ScheduleKind switch
            {
                EpbProcessLoadScheduleKind.ApplianceSchedule => process.ConnectedElectricalPowerWm2*app,
                _ => throw new ArgumentOutOfRangeException(nameof(process.ScheduleKind),process.ScheduleKind,"Unsupported process-load schedule owner."),
            };
        }
        return new EpbHourlyOperatingState(
            date,sourceHour,dayType,occ,app,light,
            Multiply(profile.OccupantsDryGainWm2,occ),
            Multiply(profile.AppliancesGainWm2,app),
            Multiply(profile.LightingGainWm2,light),
            Multiply(profile.MoistureProductionGm2h,occ),
            Multiply(profile.Co2ProductionLm2h,occ),
            occupied?profile.MinOperativeTemperatureOccupiedC:profile.MinOperativeTemperatureUnoccupiedC,
            occupied?profile.MaxOperativeTemperatureOccupiedC:profile.MaxOperativeTemperatureUnoccupiedC,
            profile.MinimumVentilationRateLpsM2)
        {
            VentilationRuntimeFactor=ventilationRuntime,
            ProcessElectricalPowerWm2=processElectrical,
            VentilationRequirementReference=profile.VentilationRequirementReference,
        };
    }

    private static int ResolveSourceHour(EpbWeatherSample sample,EpbWeatherTimestampMeaning? meaning)
    {
        if(sample.ClockHour is { } clock && double.IsFinite(clock))
        {
            var hour=(int)Math.Round(clock,MidpointRounding.AwayFromZero);
            if(hour is >=1 and <=24)return hour;
        }
        return meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd
            ? sample.Timestamp.Hour==0?24:sample.Timestamp.Hour
            : sample.Timestamp.Hour+1;
    }

    private static double? Multiply(double? value,double factor)=>value.HasValue?value.Value*factor:null;
}
