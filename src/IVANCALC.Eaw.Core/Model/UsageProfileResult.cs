using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

public enum UsageProfileGroup
{
    Residential,
    NonResidential,
}

/// <summary>Compact machine-readable entry for profile-selection interfaces.</summary>
public sealed record UsageProfileCatalogEntry(
    UsageProfileId Id,
    string Name,
    UsageProfileGroup Group);

/// <summary>
/// Resolved B 8110-5 usage profile. Monthly usage hours are the exact product of normative monthly
/// usage days and daily usage hours; no annual heating/cooling days are redistributed over months.
/// </summary>
public sealed record ResolvedUsageProfile
{
    public UsageProfileId Id { get; }
    public string Name { get; }
    public UsageProfileGroup Group { get; }
    public MonthlyValues<DaysPerMonth> MonthlyUsageDays { get; }
    public MonthlyValues<DurationHours> MonthlyUsageHours { get; }
    public double AnnualUsageDays { get; }
    public double AnnualUsageHours { get; }
    public double DailyUsageHours { get; }
    public int? HumidityClass { get; }
    public double? MoistureExcessGramsPerCubicMetre { get; }
    public double? DailyRltHours { get; }
    public double? AnnualLightingHoursDay { get; }
    public double? AnnualLightingHoursNight { get; }
    public double HeatingSetpointCelsius { get; }
    public double? CoolingSetpointCelsius { get; }
    public string? HumidityRequirement { get; }
    public double? RltAirChangePerHour { get; }
    public double HygienicAirChangePerHour { get; }
    public double? NightAirChangePerHour { get; }
    public double? AnnualRltDays { get; }
    public double DailyHeatingHours { get; }
    public double AnnualHeatingDays { get; }
    public double? DailyCoolingHours { get; }
    public double? DailyNightVentilationHours { get; }
    public double? AnnualCoolingDays { get; }
    public double? MaintainedIlluminanceLux { get; }
    public double InternalGainsHeatingWattsPerSquareMetre { get; }
    public double? InternalGainsCoolingWattsPerSquareMetre { get; }
    public double PersonGainFraction { get; }
    public double EquipmentGainFraction { get; }
    public double PersonInternalGainsHeatingWattsPerSquareMetre { get; }
    public double EquipmentInternalGainsHeatingWattsPerSquareMetre { get; }
    public double? PersonInternalGainsCoolingWattsPerSquareMetre { get; }
    public double? EquipmentInternalGainsCoolingWattsPerSquareMetre { get; }
    public double DailyDhwHeatDemandWhPerSquareMetre { get; }
    public DatasetId DatasetId { get; }

    public ResolvedUsageProfile(
        UsageProfileId id,
        string name,
        UsageProfileGroup group,
        MonthlyValues<DaysPerMonth> monthlyUsageDays,
        MonthlyValues<DurationHours> monthlyUsageHours,
        double dailyUsageHours,
        int? humidityClass,
        double? moistureExcessGramsPerCubicMetre,
        double? dailyRltHours,
        double? annualLightingHoursDay,
        double? annualLightingHoursNight,
        double heatingSetpointCelsius,
        double? coolingSetpointCelsius,
        string? humidityRequirement,
        double? rltAirChangePerHour,
        double hygienicAirChangePerHour,
        double? nightAirChangePerHour,
        double? annualRltDays,
        double dailyHeatingHours,
        double annualHeatingDays,
        double? dailyCoolingHours,
        double? dailyNightVentilationHours,
        double? annualCoolingDays,
        double? maintainedIlluminanceLux,
        double internalGainsHeatingWattsPerSquareMetre,
        double? internalGainsCoolingWattsPerSquareMetre,
        double personGainFraction,
        double equipmentGainFraction,
        double dailyDhwHeatDemandWhPerSquareMetre,
        DatasetId datasetId)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
            throw new ArgumentException("Usage profile identity is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Usage profile name is required.", nameof(name));
        ArgumentNullException.ThrowIfNull(monthlyUsageDays);
        ArgumentNullException.ThrowIfNull(monthlyUsageHours);
        EnsureFiniteNonNegative(dailyUsageHours, nameof(dailyUsageHours));
        EnsureFinite(heatingSetpointCelsius, nameof(heatingSetpointCelsius));
        EnsureFiniteNonNegative(hygienicAirChangePerHour, nameof(hygienicAirChangePerHour));
        EnsureFiniteNonNegative(dailyHeatingHours, nameof(dailyHeatingHours));
        EnsureFiniteNonNegative(annualHeatingDays, nameof(annualHeatingDays));
        EnsureFiniteNonNegative(internalGainsHeatingWattsPerSquareMetre, nameof(internalGainsHeatingWattsPerSquareMetre));
        if (internalGainsCoolingWattsPerSquareMetre.HasValue)
            EnsureFiniteNonNegative(internalGainsCoolingWattsPerSquareMetre.Value, nameof(internalGainsCoolingWattsPerSquareMetre));
        if (group == UsageProfileGroup.NonResidential && !internalGainsCoolingWattsPerSquareMetre.HasValue)
            throw new ArgumentException("Non-residential usage profiles require q_i,c from B 8110-5 Table 9.", nameof(internalGainsCoolingWattsPerSquareMetre));
        EnsureFraction(personGainFraction, nameof(personGainFraction));
        EnsureFraction(equipmentGainFraction, nameof(equipmentGainFraction));
        if (Math.Abs(personGainFraction + equipmentGainFraction - 1.0) > 1e-9)
            throw new ArgumentException("Person and equipment gain fractions must sum to one.");
        EnsureFiniteNonNegative(dailyDhwHeatDemandWhPerSquareMetre, nameof(dailyDhwHeatDemandWhPerSquareMetre));
        if (string.IsNullOrWhiteSpace(datasetId.Value))
            throw new ArgumentException("Usage-profile dataset identity is required.", nameof(datasetId));

        Id = id;
        Name = name;
        Group = group;
        MonthlyUsageDays = monthlyUsageDays;
        MonthlyUsageHours = monthlyUsageHours;
        AnnualUsageDays = monthlyUsageDays.AnnualSum;
        AnnualUsageHours = monthlyUsageHours.AnnualSum;
        DailyUsageHours = dailyUsageHours;
        HumidityClass = humidityClass;
        MoistureExcessGramsPerCubicMetre = moistureExcessGramsPerCubicMetre;
        DailyRltHours = dailyRltHours;
        AnnualLightingHoursDay = annualLightingHoursDay;
        AnnualLightingHoursNight = annualLightingHoursNight;
        HeatingSetpointCelsius = heatingSetpointCelsius;
        CoolingSetpointCelsius = coolingSetpointCelsius;
        HumidityRequirement = humidityRequirement;
        RltAirChangePerHour = rltAirChangePerHour;
        HygienicAirChangePerHour = hygienicAirChangePerHour;
        NightAirChangePerHour = nightAirChangePerHour;
        AnnualRltDays = annualRltDays;
        DailyHeatingHours = dailyHeatingHours;
        AnnualHeatingDays = annualHeatingDays;
        DailyCoolingHours = dailyCoolingHours;
        DailyNightVentilationHours = dailyNightVentilationHours;
        AnnualCoolingDays = annualCoolingDays;
        MaintainedIlluminanceLux = maintainedIlluminanceLux;
        InternalGainsHeatingWattsPerSquareMetre = internalGainsHeatingWattsPerSquareMetre;
        InternalGainsCoolingWattsPerSquareMetre = internalGainsCoolingWattsPerSquareMetre;
        PersonGainFraction = personGainFraction;
        EquipmentGainFraction = equipmentGainFraction;
        PersonInternalGainsHeatingWattsPerSquareMetre = internalGainsHeatingWattsPerSquareMetre * personGainFraction;
        EquipmentInternalGainsHeatingWattsPerSquareMetre = internalGainsHeatingWattsPerSquareMetre * equipmentGainFraction;
        PersonInternalGainsCoolingWattsPerSquareMetre = internalGainsCoolingWattsPerSquareMetre * personGainFraction;
        EquipmentInternalGainsCoolingWattsPerSquareMetre = internalGainsCoolingWattsPerSquareMetre * equipmentGainFraction;
        DailyDhwHeatDemandWhPerSquareMetre = dailyDhwHeatDemandWhPerSquareMetre;
        DatasetId = datasetId;
    }

    private static void EnsureFinite(double value, string name)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }

    private static void EnsureFiniteNonNegative(double value, string name)
    {
        EnsureFinite(value, name);
        if (value < 0.0)
            throw new ArgumentOutOfRangeException(name, value, "Value must be non-negative.");
    }

    private static void EnsureFraction(double value, string name)
    {
        EnsureFinite(value, name);
        if (value is < 0.0 or > 1.0)
            throw new ArgumentOutOfRangeException(name, value, "Fraction must be within 0..1.");
    }
}

public interface IUsageProfileService
{
    IReadOnlyList<UsageProfileCatalogEntry> List();
    ResolvedUsageProfile Resolve(UsageProfileId id);
}
