using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.Normative.At2025.UsageProfiles;

/// <summary>Read-only B 8110-5 Tables 4–9 usage-profile resolver.</summary>
public sealed class At2025UsageProfileService : IUsageProfileService
{
    private readonly At2025ClimateDataRepository _repository;

    public At2025UsageProfileService(At2025ClimateDataRepository repository) =>
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public IReadOnlyList<UsageProfileCatalogEntry> List() =>
        _repository.UsageProfiles.Profiles
            .Select(x => new UsageProfileCatalogEntry(
                new UsageProfileId(x.Id),
                x.Name,
                ParseGroup(x.BuildingUseGroup)))
            .ToArray();

    public ResolvedUsageProfile Resolve(UsageProfileId id)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
            throw new ArgumentException("Usage profile identity is required.", nameof(id));
        var source = _repository.GetUsageProfile(id.Value);
        ValidateSource(source);

        var monthlyDays = new MonthlyValues<DaysPerMonth>(source.MonthlyUsageDays.Select(x => (double)x));
        var monthlyHours = new MonthlyValues<DurationHours>(
            source.MonthlyUsageDays.Select(x => x * source.DailyUsageHours));

        return new ResolvedUsageProfile(
            new UsageProfileId(source.Id),
            source.Name,
            ParseGroup(source.BuildingUseGroup),
            monthlyDays,
            monthlyHours,
            source.DailyUsageHours,
            source.HumidityClass,
            source.MoistureExcessGramsPerCubicMetre,
            source.DailyRltHours,
            source.AnnualLightingHoursDay,
            source.AnnualLightingHoursNight,
            source.HeatingSetpointCelsius,
            source.CoolingSetpointCelsius,
            source.HumidityRequirement,
            source.RltAirChangePerHour,
            source.HygienicAirChangePerHour,
            source.NightAirChangePerHour,
            source.AnnualRltDays,
            source.DailyHeatingHours,
            source.AnnualHeatingDays,
            source.DailyCoolingHours,
            source.DailyNightVentilationHours,
            source.AnnualCoolingDays,
            source.MaintainedIlluminanceLux,
            source.InternalGainsHeatingWattsPerSquareMetre,
            source.InternalGainsCoolingWattsPerSquareMetre,
            source.PersonGainFraction,
            source.EquipmentGainFraction,
            source.DailyDhwHeatDemandWhPerSquareMetre,
            new DatasetId(_repository.UsageProfiles.DatasetId));
    }

    private static UsageProfileGroup ParseGroup(string value) =>
        Enum.TryParse<UsageProfileGroup>(value, false, out var result)
            ? result
            : throw new InvalidDataException($"Unknown usage-profile group '{value}'.");

    private static void ValidateSource(UsageProfileRecord source)
    {
        if (source.MonthlyUsageDays.Count != 12)
            throw new InvalidDataException($"Usage profile '{source.Id}' must contain twelve monthly day values.");
        if (source.MonthlyUsageDays.Any(x => x is < 0 or > 31))
            throw new InvalidDataException($"Usage profile '{source.Id}' contains an invalid monthly usage day count.");
        if (!double.IsFinite(source.DailyUsageHours) || source.DailyUsageHours is < 0.0 or > 24.0)
            throw new InvalidDataException($"Usage profile '{source.Id}' contains invalid daily usage hours.");
        var group = ParseGroup(source.BuildingUseGroup);
        if (group == UsageProfileGroup.Residential && source.InternalGainsCoolingWattsPerSquareMetre.HasValue)
            throw new InvalidDataException($"Residential usage profile '{source.Id}' must represent q_i,c as not applicable (null) per B 8110-5 Table 9.");
        if (group == UsageProfileGroup.NonResidential && !source.InternalGainsCoolingWattsPerSquareMetre.HasValue)
            throw new InvalidDataException($"Non-residential usage profile '{source.Id}' requires q_i,c per B 8110-5 Table 9.");
        if (Math.Abs(source.PersonGainFraction + source.EquipmentGainFraction - 1.0) > 1e-9)
            throw new InvalidDataException($"Usage profile '{source.Id}' gain fractions do not sum to one.");
    }
}
