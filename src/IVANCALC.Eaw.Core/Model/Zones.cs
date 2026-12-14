using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>
/// Explicit project-level overrides layered on top of a source usage profile.
/// Null means "use the source-profile value". The source profile identity never changes.
/// </summary>
public sealed record UsageProfileOverrides(
    double? HeatingSetpointCelsius = null,
    double? CoolingSetpointCelsius = null,
    double? HygienicAirChangePerHour = null,
    double? RltAirChangePerHour = null,
    double? NightAirChangePerHour = null,
    double? InternalGainsHeatingWattsPerSquareMetre = null,
    double? InternalGainsCoolingWattsPerSquareMetre = null,
    double? DailyDhwHeatDemandWhPerSquareMetre = null,
    double? DailyUsageHours = null,
    double? DailyRltHours = null,
    double? AnnualLightingHoursDay = null,
    double? AnnualLightingHoursNight = null,
    double? AnnualRltDays = null,
    double? DailyHeatingHours = null,
    double? AnnualHeatingDays = null,
    double? DailyCoolingHours = null,
    double? DailyNightVentilationHours = null,
    double? AnnualCoolingDays = null,
    double? MaintainedIlluminanceLux = null,
    double? PersonGainFraction = null,
    double? EquipmentGainFraction = null,
    double? OccupancyAreaSquareMetresPerPerson = null,
    double? EquipmentPowerWattsPerSquareMetre = null,
    double? ProcessPowerWattsPerSquareMetre = null,
    double? LightingReferencePowerWattsPerSquareMetre = null,
    double? LightingTargetLux = null,
    IReadOnlyList<double>? MonthlyUsageDays = null,
    IReadOnlyList<double>? Occupancy24 = null,
    IReadOnlyList<double>? Equipment24 = null,
    IReadOnlyList<double>? Lighting24 = null,
    IReadOnlyList<double>? Ventilation24 = null,
    IReadOnlyList<double>? MonthlyScheduleModifiers = null)
{
    public bool HasAny => HeatingSetpointCelsius.HasValue || CoolingSetpointCelsius.HasValue
        || HygienicAirChangePerHour.HasValue || RltAirChangePerHour.HasValue
        || NightAirChangePerHour.HasValue || InternalGainsHeatingWattsPerSquareMetre.HasValue
        || InternalGainsCoolingWattsPerSquareMetre.HasValue || DailyDhwHeatDemandWhPerSquareMetre.HasValue
        || DailyUsageHours.HasValue || DailyRltHours.HasValue || AnnualLightingHoursDay.HasValue || AnnualLightingHoursNight.HasValue
        || AnnualRltDays.HasValue || DailyHeatingHours.HasValue || AnnualHeatingDays.HasValue || DailyCoolingHours.HasValue
        || DailyNightVentilationHours.HasValue || AnnualCoolingDays.HasValue || MaintainedIlluminanceLux.HasValue
        || PersonGainFraction.HasValue || EquipmentGainFraction.HasValue || OccupancyAreaSquareMetresPerPerson.HasValue
        || EquipmentPowerWattsPerSquareMetre.HasValue || ProcessPowerWattsPerSquareMetre.HasValue
        || LightingReferencePowerWattsPerSquareMetre.HasValue || LightingTargetLux.HasValue
        || MonthlyUsageDays is not null || Occupancy24 is not null || Equipment24 is not null || Lighting24 is not null
        || Ventilation24 is not null || MonthlyScheduleModifiers is not null;

    private static string ListSignature(IReadOnlyList<double>? values) => values is null ? "PROFILE" : string.Join(",", values.Select(x => x.ToString("R")));
    public string Signature => string.Join("|", new[]
    {
        $"H={HeatingSetpointCelsius?.ToString("R") ?? "PROFILE"}",
        $"C={CoolingSetpointCelsius?.ToString("R") ?? "PROFILE"}",
        $"nHyg={HygienicAirChangePerHour?.ToString("R") ?? "PROFILE"}",
        $"nRlt={RltAirChangePerHour?.ToString("R") ?? "PROFILE"}",
        $"nNight={NightAirChangePerHour?.ToString("R") ?? "PROFILE"}",
        $"qiH={InternalGainsHeatingWattsPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"qiC={InternalGainsCoolingWattsPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"DHW={DailyDhwHeatDemandWhPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"hUse={DailyUsageHours?.ToString("R") ?? "PROFILE"}",
        $"hRlt={DailyRltHours?.ToString("R") ?? "PROFILE"}",
        $"tLightDay={AnnualLightingHoursDay?.ToString("R") ?? "PROFILE"}",
        $"tLightNight={AnnualLightingHoursNight?.ToString("R") ?? "PROFILE"}",
        $"dRlt={AnnualRltDays?.ToString("R") ?? "PROFILE"}",
        $"hHeat={DailyHeatingHours?.ToString("R") ?? "PROFILE"}",
        $"dHeat={AnnualHeatingDays?.ToString("R") ?? "PROFILE"}",
        $"hCool={DailyCoolingHours?.ToString("R") ?? "PROFILE"}",
        $"hNight={DailyNightVentilationHours?.ToString("R") ?? "PROFILE"}",
        $"dCool={AnnualCoolingDays?.ToString("R") ?? "PROFILE"}",
        $"lux={MaintainedIlluminanceLux?.ToString("R") ?? "PROFILE"}",
        $"fPeople={PersonGainFraction?.ToString("R") ?? "PROFILE"}",
        $"fEquip={EquipmentGainFraction?.ToString("R") ?? "PROFILE"}",
        $"AperPerson={OccupancyAreaSquareMetresPerPerson?.ToString("R") ?? "PROFILE"}",
        $"EquipWm2={EquipmentPowerWattsPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"ProcessWm2={ProcessPowerWattsPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"LightRefWm2={LightingReferencePowerWattsPerSquareMetre?.ToString("R") ?? "PROFILE"}",
        $"LightLux={LightingTargetLux?.ToString("R") ?? "PROFILE"}",
        $"monthDays={ListSignature(MonthlyUsageDays)}",
        $"occ24={ListSignature(Occupancy24)}",
        $"eq24={ListSignature(Equipment24)}",
        $"light24={ListSignature(Lighting24)}",
        $"vent24={ListSignature(Ventilation24)}",
        $"monthMods={ListSignature(MonthlyScheduleModifiers)}"
    });
}

/// <summary>
/// Single canonical application point for project usage-profile overrides.
/// The returned profile is a transient calculation value and always retains source.Id.
/// </summary>
public static class UsageProfileOverrideResolution
{
    public static ResolvedUsageProfile Apply(ResolvedUsageProfile source, UsageProfileOverrides? overrides)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (overrides is null || !overrides.HasAny) return source;

        static void Finite(double? value, string name)
        {
            if (value.HasValue && !double.IsFinite(value.Value))
                throw new ArgumentOutOfRangeException(name, value, "Override must be finite.");
        }
        static void NonNegative(double? value, string name)
        {
            Finite(value, name);
            if (value is < 0d)
                throw new ArgumentOutOfRangeException(name, value, "Override must be >= 0.");
        }
        static void Fraction(double? value,string name)
        {
            Finite(value,name);
            if(value is <0d or >1d) throw new ArgumentOutOfRangeException(name,value,"Override must be within 0..1.");
        }
        static void Vector(IReadOnlyList<double>? values,int count,string name,bool fraction=false)
        {
            if(values is null)return;
            if(values.Count!=count)throw new ArgumentException($"{name} must contain exactly {count} values.",name);
            if(values.Any(x=>!double.IsFinite(x)||x<0d||(fraction&&x>1d)))throw new ArgumentOutOfRangeException(name,$"{name} contains an invalid value.");
        }

        Finite(overrides.HeatingSetpointCelsius, nameof(overrides.HeatingSetpointCelsius));
        Finite(overrides.CoolingSetpointCelsius, nameof(overrides.CoolingSetpointCelsius));
        foreach(var item in new (double? Value,string Name)[]{
            (overrides.HygienicAirChangePerHour,nameof(overrides.HygienicAirChangePerHour)),(overrides.RltAirChangePerHour,nameof(overrides.RltAirChangePerHour)),(overrides.NightAirChangePerHour,nameof(overrides.NightAirChangePerHour)),
            (overrides.InternalGainsHeatingWattsPerSquareMetre,nameof(overrides.InternalGainsHeatingWattsPerSquareMetre)),(overrides.InternalGainsCoolingWattsPerSquareMetre,nameof(overrides.InternalGainsCoolingWattsPerSquareMetre)),(overrides.DailyDhwHeatDemandWhPerSquareMetre,nameof(overrides.DailyDhwHeatDemandWhPerSquareMetre)),
            (overrides.DailyUsageHours,nameof(overrides.DailyUsageHours)),(overrides.DailyRltHours,nameof(overrides.DailyRltHours)),(overrides.AnnualLightingHoursDay,nameof(overrides.AnnualLightingHoursDay)),(overrides.AnnualLightingHoursNight,nameof(overrides.AnnualLightingHoursNight)),
            (overrides.AnnualRltDays,nameof(overrides.AnnualRltDays)),(overrides.DailyHeatingHours,nameof(overrides.DailyHeatingHours)),(overrides.AnnualHeatingDays,nameof(overrides.AnnualHeatingDays)),(overrides.DailyCoolingHours,nameof(overrides.DailyCoolingHours)),
            (overrides.DailyNightVentilationHours,nameof(overrides.DailyNightVentilationHours)),(overrides.AnnualCoolingDays,nameof(overrides.AnnualCoolingDays)),(overrides.MaintainedIlluminanceLux,nameof(overrides.MaintainedIlluminanceLux)),
            (overrides.OccupancyAreaSquareMetresPerPerson,nameof(overrides.OccupancyAreaSquareMetresPerPerson)),(overrides.EquipmentPowerWattsPerSquareMetre,nameof(overrides.EquipmentPowerWattsPerSquareMetre)),(overrides.ProcessPowerWattsPerSquareMetre,nameof(overrides.ProcessPowerWattsPerSquareMetre)),
            (overrides.LightingReferencePowerWattsPerSquareMetre,nameof(overrides.LightingReferencePowerWattsPerSquareMetre)),(overrides.LightingTargetLux,nameof(overrides.LightingTargetLux))}) NonNegative(item.Value,item.Name);
        Fraction(overrides.PersonGainFraction,nameof(overrides.PersonGainFraction));
        Fraction(overrides.EquipmentGainFraction,nameof(overrides.EquipmentGainFraction));
        Vector(overrides.MonthlyUsageDays,12,nameof(overrides.MonthlyUsageDays));
        Vector(overrides.Occupancy24,24,nameof(overrides.Occupancy24),true);Vector(overrides.Equipment24,24,nameof(overrides.Equipment24),true);Vector(overrides.Lighting24,24,nameof(overrides.Lighting24),true);Vector(overrides.Ventilation24,24,nameof(overrides.Ventilation24),true);Vector(overrides.MonthlyScheduleModifiers,12,nameof(overrides.MonthlyScheduleModifiers),true);

        var heating = overrides.HeatingSetpointCelsius ?? source.HeatingSetpointCelsius;
        var cooling = overrides.CoolingSetpointCelsius ?? source.CoolingSetpointCelsius;
        if (cooling.HasValue && cooling.Value <= heating)
            throw new ArgumentException($"Cooling setpoint {cooling.Value:0.###} °C must be above heating setpoint {heating:0.###} °C.");
        var dailyUsage=overrides.DailyUsageHours??source.DailyUsageHours;
        var monthlyDays=overrides.MonthlyUsageDays is null?source.MonthlyUsageDays:new MonthlyValues<DaysPerMonth>(overrides.MonthlyUsageDays);
        var monthlyHours=overrides.MonthlyUsageDays is null && !overrides.DailyUsageHours.HasValue
            ? source.MonthlyUsageHours
            : new MonthlyValues<DurationHours>(monthlyDays.ToArray().Select(x=>x*dailyUsage));
        var fPeople=overrides.PersonGainFraction??source.PersonGainFraction;
        var fEquipment=overrides.EquipmentGainFraction??source.EquipmentGainFraction;
        if(Math.Abs(fPeople+fEquipment-1d)>1e-9)throw new ArgumentException("Person and equipment gain fractions must sum to one.");

        return new ResolvedUsageProfile(
            source.Id, source.Name, source.Group, monthlyDays, monthlyHours, dailyUsage,
            source.HumidityClass, source.MoistureExcessGramsPerCubicMetre,
            overrides.DailyRltHours??source.DailyRltHours,
            overrides.AnnualLightingHoursDay??source.AnnualLightingHoursDay,
            overrides.AnnualLightingHoursNight??source.AnnualLightingHoursNight,
            heating, cooling, source.HumidityRequirement,
            overrides.RltAirChangePerHour ?? source.RltAirChangePerHour,
            overrides.HygienicAirChangePerHour ?? source.HygienicAirChangePerHour,
            overrides.NightAirChangePerHour ?? source.NightAirChangePerHour,
            overrides.AnnualRltDays??source.AnnualRltDays,
            overrides.DailyHeatingHours??source.DailyHeatingHours,
            overrides.AnnualHeatingDays??source.AnnualHeatingDays,
            overrides.DailyCoolingHours??source.DailyCoolingHours,
            overrides.DailyNightVentilationHours??source.DailyNightVentilationHours,
            overrides.AnnualCoolingDays??source.AnnualCoolingDays,
            overrides.MaintainedIlluminanceLux??source.MaintainedIlluminanceLux,
            overrides.InternalGainsHeatingWattsPerSquareMetre ?? source.InternalGainsHeatingWattsPerSquareMetre,
            overrides.InternalGainsCoolingWattsPerSquareMetre ?? source.InternalGainsCoolingWattsPerSquareMetre,
            fPeople,fEquipment,
            overrides.DailyDhwHeatDemandWhPerSquareMetre ?? source.DailyDhwHeatDemandWhPerSquareMetre,
            source.DatasetId);
    }
}

/// <summary>
/// Nutzungszone for B 8110 calculations. This is deliberately distinct from future technical-system
/// coverage areas. Floor area and volume are gross conditioned quantities in SI units.
/// </summary>
public sealed record EawUseZone(
    ZoneId Id,
    string Name,
    UsageProfileId UsageProfileId,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    ConstructionMassClass ConstructionMassClass,
    double? EffectiveHeatCapacityKiloJoulesPerKelvin,
    bool IsHeated,
    bool IsCooled,
    ValueProvenance? Provenance = null,
    double? ConditionedNetFloorAreaSquareMetres = null)
{
    [JsonIgnore] public bool IsConditioned => IsHeated || IsCooled;

    /// <summary>
    /// Explicit project-only residential cooling internal-gain density [W/m²]. Null preserves the
    /// normative B 8110-5/B 8110-6-1 profile without inventing a residential q_i,c value.
    /// </summary>
    public double? ResidentialCoolingInternalGainsWattsPerSquareMetre { get; init; }

    /// <summary>
    /// Optional project overrides layered on top of UsageProfileId. This stores only user changes;
    /// it never stores a second usage-profile identity or a materialized resolved profile.
    /// </summary>
    public UsageProfileOverrides? ProfileOverrides { get; init; }
}

/// <summary>
/// Single canonical usage-profile resolution seam for project zones.
/// Always resolve the source identity first, then apply the optional project overrides.
/// </summary>
public static class EawUseZoneUsageProfileResolution
{
    public static ResolvedUsageProfile ResolveUsageProfile(this EawUseZone zone, IUsageProfileService sourceProfiles)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(sourceProfiles);
        var source = sourceProfiles.Resolve(zone.UsageProfileId);
        return UsageProfileOverrideResolution.Apply(source, zone.ProfileOverrides);
    }
}
