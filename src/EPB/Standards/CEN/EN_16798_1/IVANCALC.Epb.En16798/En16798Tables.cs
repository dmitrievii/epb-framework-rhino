using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Epb.En16798;

/// <summary>Traceable transcription of EN 16798-1 Annex-B informative default criteria. Annex A national templates are intentionally not populated here.</summary>
public static class En16798Tables
{
    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, string> ExpectationLevel { get; } = new Dictionary<EpbIndoorEnvironmentCategory, string>
    {
        [EpbIndoorEnvironmentCategory.I] = "High",
        [EpbIndoorEnvironmentCategory.II] = "Medium",
        [EpbIndoorEnvironmentCategory.III] = "Moderate",
        [EpbIndoorEnvironmentCategory.IV] = "Low",
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798IeqCategoryCriterion> IeqCategories { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798IeqCategoryCriterion>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, "High", 6.0d, -0.2d, 0.2d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, "Medium", 10.0d, -0.5d, 0.5d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, "Moderate", 15.0d, -0.7d, 0.7d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, "Low", 25.0d, -1.0d, 1.0d),
    };

    public static IReadOnlyDictionary<(En16798BuildingSpaceType, EpbIndoorEnvironmentCategory), En16798DesignTemperatureCriterion> DesignTemperatures { get; } = new Dictionary<(En16798BuildingSpaceType, EpbIndoorEnvironmentCategory), En16798DesignTemperatureCriterion>
    {
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.I, 1.2d, 21.0d, 25.5d),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.II, 1.2d, 20.0d, 26.0d),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.III, 1.2d, 18.0d, 27.0d),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.IV)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.IV, 1.2d, 16.0d, 28.0d),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.I, 1.5d, 18.0d, null),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.II, 1.5d, 16.0d, null),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.III, 1.5d, 14.0d, null),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.I, 1.2d, 21.0d, 25.5d),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.II, 1.2d, 20.0d, 26.0d),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.III, 1.2d, 19.0d, 27.0d),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.IV)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.IV, 1.2d, 18.0d, 28.0d),
    };

    public const double DesignTemperatureReferenceRelativeHumidityPercent = 50.0d;
    public const double DesignTemperatureReferenceAirVelocityMaxMs = 0.1d;
    public const double DesignTemperatureReferenceWinterClothingClo = 1.0d;
    public const double DesignTemperatureReferenceSummerClothingClo = 0.5d;

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798LocalDiscomfortCriterion> LocalDiscomfort { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798LocalDiscomfortCriterion>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 10.0d, 0.1d, 0.12d, 2.0d, 19.0d, 29.0d, 5.0d, 10.0d, 14.0d, 23.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 20.0d, 0.16d, 0.19d, 3.0d, 19.0d, 29.0d, 5.0d, 10.0d, 14.0d, 23.0d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 30.0d, 0.21d, 0.24d, 4.0d, 17.0d, 31.0d, 7.0d, 13.0d, 18.0d, 35.0d),
    };

    public static IReadOnlyDictionary<double, double> IncreasedAirSpeedTemperatureCorrectionC { get; } = new Dictionary<double, double>
    {
        [0.6d] = 1.2d,
        [0.9d] = 1.8d,
        [1.2d] = 2.2d,
    };

    public static IReadOnlyDictionary<(En16798BuildingSpaceType, EpbIndoorEnvironmentCategory), En16798HourlyTemperatureCriterion> HourlyTemperatureRanges { get; } = new Dictionary<(En16798BuildingSpaceType, EpbIndoorEnvironmentCategory), En16798HourlyTemperatureCriterion>
    {
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.I, 1.2d, new EpbTemperatureRangeC(21.0d, 25.0d), new EpbTemperatureRangeC(23.5d, 25.5d)),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.II, 1.2d, new EpbTemperatureRangeC(20.0d, 25.0d), new EpbTemperatureRangeC(23.0d, 26.0d)),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.III, 1.2d, new EpbTemperatureRangeC(18.0d, 25.0d), new EpbTemperatureRangeC(22.0d, 27.0d)),
        [(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.IV)] = new(En16798BuildingSpaceType.ResidentialLiving, EpbIndoorEnvironmentCategory.IV, 1.2d, new EpbTemperatureRangeC(17.0d, 25.0d), new EpbTemperatureRangeC(21.0d, 28.0d)),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.I, 1.5d, new EpbTemperatureRangeC(18.0d, 25.0d), null),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.II, 1.5d, new EpbTemperatureRangeC(16.0d, 25.0d), null),
        [(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.ResidentialOther, EpbIndoorEnvironmentCategory.III, 1.5d, new EpbTemperatureRangeC(14.0d, 25.0d), null),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.I)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.I, 1.2d, new EpbTemperatureRangeC(21.0d, 23.0d), new EpbTemperatureRangeC(23.5d, 25.5d)),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.II)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.II, 1.2d, new EpbTemperatureRangeC(20.0d, 24.0d), new EpbTemperatureRangeC(23.0d, 26.0d)),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.III)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.III, 1.2d, new EpbTemperatureRangeC(19.0d, 25.0d), new EpbTemperatureRangeC(22.0d, 27.0d)),
        [(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.IV)] = new(En16798BuildingSpaceType.OfficeOrSimilar, EpbIndoorEnvironmentCategory.IV, 1.2d, new EpbTemperatureRangeC(17.0d, 25.0d), new EpbTemperatureRangeC(21.0d, 28.0d)),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798PersonVentilationDefault> PersonVentilation { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798PersonVentilationDefault>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 15.0d, 10.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 20.0d, 7.0d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 30.0d, 4.0d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, 40.0d, 2.5d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798BuildingEmissionVentilationDefault> BuildingEmissionVentilation { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798BuildingEmissionVentilationDefault>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 0.5d, 1.0d, 2.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 0.35d, 0.7d, 1.4d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 0.2d, 0.4d, 0.8d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, 0.15d, 0.3d, 0.6d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, (double BuildingLpsM2, double PersonLps, double TotalLps, double TotalLpsPerson, double TotalLpsM2)> SingleOfficeExample { get; } = new Dictionary<EpbIndoorEnvironmentCategory, (double, double, double, double, double)>
    {
        [EpbIndoorEnvironmentCategory.I] = (1.0d, 10.0d, 20.0d, 20.0d, 2.0d),
        [EpbIndoorEnvironmentCategory.II] = (0.7d, 7.0d, 14.0d, 14.0d, 1.4d),
        [EpbIndoorEnvironmentCategory.III] = (0.4d, 4.0d, 8.0d, 8.0d, 0.8d),
        [EpbIndoorEnvironmentCategory.IV] = (0.3d, 2.5d, 5.5d, 5.5d, 0.55d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798Co2Criterion> NonResidentialCo2 { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798Co2Criterion>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 550.0d, 10.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 800.0d, 7.0d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 1350.0d, 4.0d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, 1350.0d, 4.0d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, (double LpsPerson, double LpsM2)> PredefinedOfficeVentilation { get; } = new Dictionary<EpbIndoorEnvironmentCategory, (double, double)>
    {
        [EpbIndoorEnvironmentCategory.I] = (20.0d, 2.0d),
        [EpbIndoorEnvironmentCategory.II] = (14.0d, 1.4d),
        [EpbIndoorEnvironmentCategory.III] = (8.0d, 0.8d),
        [EpbIndoorEnvironmentCategory.IV] = (5.5d, 0.55d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798ResidentialSupplyVentilationDefault> ResidentialSupplyVentilation { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798ResidentialSupplyVentilationDefault>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 0.49d, 0.7d, 10.0d, 3.5d, 0.25d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 0.42d, 0.6d, 7.0d, 2.5d, 0.15d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 0.35d, 0.5d, 4.0d, 1.5d, 0.1d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, 0.23d, 0.4d, null, null, null),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798Co2Criterion> ResidentialCo2 { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798Co2Criterion>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 550.0d, null, 380.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 800.0d, null, 550.0d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 1350.0d, null, 950.0d),
        [EpbIndoorEnvironmentCategory.IV] = new(EpbIndoorEnvironmentCategory.IV, 1350.0d, null, 950.0d),
    };

    public static IReadOnlyList<En16798ResidentialExtractBase> ResidentialExtractBaseRates { get; } = new[]
    {
        new En16798ResidentialExtractBase(1, 20.0d, 10.0d, 10.0d, 10.0d, 10.0d),
        new En16798ResidentialExtractBase(2, 25.0d, 10.0d, 10.0d, 10.0d, 10.0d),
        new En16798ResidentialExtractBase(3, 30.0d, 15.0d, 10.0d, 10.0d, 10.0d),
        new En16798ResidentialExtractBase(4, 35.0d, 15.0d, 10.0d, 15.0d, 10.0d),
        new En16798ResidentialExtractBase(5, 40.0d, 15.0d, 10.0d, 15.0d, 10.0d),
    };

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, double> ResidentialExtractCategoryMultiplier { get; } = new Dictionary<EpbIndoorEnvironmentCategory, double>
    {
        [EpbIndoorEnvironmentCategory.I] = 1.4d,
        [EpbIndoorEnvironmentCategory.II] = 1.0d,
        [EpbIndoorEnvironmentCategory.III] = 0.7d,
        [EpbIndoorEnvironmentCategory.IV] = 0.5d,
    };

    public const double ResidentialExtractOpeningAreaCm2PerRoom = 100.0d;
    public const double ResidentialSupplyOpeningAreaCm2PerRoom = 60.0d;

    public static IReadOnlyDictionary<EpbIndoorEnvironmentCategory, En16798HumidityCriterion> Humidity { get; } = new Dictionary<EpbIndoorEnvironmentCategory, En16798HumidityCriterion>
    {
        [EpbIndoorEnvironmentCategory.I] = new(EpbIndoorEnvironmentCategory.I, 50.0d, 30.0d, 12.0d),
        [EpbIndoorEnvironmentCategory.II] = new(EpbIndoorEnvironmentCategory.II, 60.0d, 25.0d, 12.0d),
        [EpbIndoorEnvironmentCategory.III] = new(EpbIndoorEnvironmentCategory.III, 70.0d, 20.0d, 12.0d),
    };

    public static IReadOnlyDictionary<string, En16798LowEmissionCriterion> LowEmissionCriteria { get; } = new Dictionary<string, En16798LowEmissionCriterion>(StringComparer.Ordinal)
    {
        ["total_vocs_tvoc"] = new("total_vocs_tvoc", 1000.0d, 300.0d, null, null),
        ["formaldehyde"] = new("formaldehyde", 100.0d, 30.0d, null, null),
        ["c1a_or_c1b_carcinogenic_voc"] = new("c1a_or_c1b_carcinogenic_voc", 5.0d, 5.0d, null, null),
        ["r_value"] = new("r_value", null, null, 1.0d, 1.0d),
    };

    public static IReadOnlyDictionary<string, En16798LightingCriterion> Lighting { get; } = new Dictionary<string, En16798LightingCriterion>(StringComparer.Ordinal)
    {
        ["offices_data_processing_conference"] = new("offices_data_processing_conference", "EN 12464-1 5.26.2; 5.26.5", 500.0d),
        ["educational_classrooms"] = new("educational_classrooms", "EN 12464-1 5.36.1-5.36.3", 500.0d),
        ["educational_sports_halls"] = new("educational_sports_halls", "EN 12464-1 5.36.24", 300.0d),
    };

    public static IReadOnlyList<En16798DaylightThreshold> DaylightAvailabilityThresholds { get; } = new[]
    {
        new En16798DaylightThreshold("row_1", 6.0d, null, 7.0d, false, null),
        new En16798DaylightThreshold("row_2", 4.0d, 6.0d, 4.0d, true, 7.0d),
        new En16798DaylightThreshold("row_3", 2.0d, 4.0d, 2.0d, true, 4.0d),
        new En16798DaylightThreshold("row_4", 0.0d, 2.0d, 0.0d, true, 2.0d),
    };

    public static IReadOnlyDictionary<string, En16798NoiseCriterion> IndoorSystemNoise { get; } = new Dictionary<string, En16798NoiseCriterion>(StringComparer.Ordinal)
    {
        ["residential|living_room"] = new("residential|living_room", 30.0d, 35.0d, 40.0d),
        ["residential|bedrooms"] = new("residential|bedrooms", 25.0d, 30.0d, 35.0d),
        ["places_of_assembly|auditoriums"] = new("places_of_assembly|auditoriums", 24.0d, 28.0d, 32.0d),
        ["places_of_assembly|libraries"] = new("places_of_assembly|libraries", 25.0d, 30.0d, 35.0d),
        ["places_of_assembly|cinemas"] = new("places_of_assembly|cinemas", 24.0d, 28.0d, 32.0d),
        ["places_of_assembly|museums"] = new("places_of_assembly|museums", 28.0d, 32.0d, 36.0d),
        ["commercial|retail_stores"] = new("commercial|retail_stores", 35.0d, 40.0d, 45.0d),
        ["commercial|department_stores_supermarkets"] = new("commercial|department_stores_supermarkets", 40.0d, 45.0d, 50.0d),
        ["hospitals|bedrooms"] = new("hospitals|bedrooms", 25.0d, 30.0d, 35.0d),
        ["hospitals|wards"] = new("hospitals|wards", 32.0d, 36.0d, 40.0d),
        ["hospitals|operating_theatres"] = new("hospitals|operating_theatres", 35.0d, 40.0d, 45.0d),
        ["hotels|hotel_rooms"] = new("hotels|hotel_rooms", 25.0d, 30.0d, 35.0d),
        ["hotels|reception_lobbies"] = new("hotels|reception_lobbies", 30.0d, 35.0d, 40.0d),
        ["offices|small_offices"] = new("offices|small_offices", 30.0d, 35.0d, 40.0d),
        ["offices|landscaped_offices"] = new("offices|landscaped_offices", 35.0d, 40.0d, 45.0d),
        ["offices|conference_rooms"] = new("offices|conference_rooms", 30.0d, 35.0d, 40.0d),
        ["restaurants|cafeterias"] = new("restaurants|cafeterias", 35.0d, 40.0d, 45.0d),
        ["restaurants|bars_dining_rooms"] = new("restaurants|bars_dining_rooms", 32.0d, 36.0d, 40.0d),
        ["restaurants|kitchens"] = new("restaurants|kitchens", 45.0d, 50.0d, 55.0d),
        ["schools|classrooms"] = new("schools|classrooms", 30.0d, 34.0d, 38.0d),
        ["schools|gymnasiums"] = new("schools|gymnasiums", 35.0d, 40.0d, 45.0d),
        ["sport|covered_sport_facilities"] = new("sport|covered_sport_facilities", 35.0d, 40.0d, 45.0d),
        ["general|service_rooms_corridors"] = new("general|service_rooms_corridors", 35.0d, 40.0d, 45.0d),
        ["general|toilets"] = new("general|toilets", 35.0d, 45.0d, 55.0d),
    };

    public static IReadOnlyDictionary<string, En16798PollutantGuideline> PollutantGuidelines { get; } = BuildPollutantGuidelines();

    private static IReadOnlyDictionary<string, En16798PollutantGuideline> BuildPollutantGuidelines()
    {
        var d = new Dictionary<string, En16798PollutantGuideline>(StringComparer.Ordinal);
        d["benzene"] = new("benzene", true, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["carbon_monoxide"] = new("carbon_monoxide", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["15_min_mean_mg_m3"] = 100.0d, ["1_h_mean_mg_m3"] = 35.0d, ["8_h_mean_mg_m3"] = 10.0d, ["24_h_mean_mg_m3"] = 7.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["formaldehyde"] = new("formaldehyde", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["30_min_mean_ug_m3"] = 100.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["naphthalene"] = new("naphthalene", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["annual_mean_ug_m3"] = 10.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["nitrogen_dioxide"] = new("nitrogen_dioxide", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["1_h_mean_ug_m3"] = 200.0d, ["annual_mean_ug_m3"] = 20.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["polyaromatic_hydrocarbons"] = new("polyaromatic_hydrocarbons", true, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["radon"] = new("radon", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["reference_bq_m3"] = 100.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, "country-specific alternative value is mentioned in the source table");
        d["trichlorethylene"] = new("trichlorethylene", true, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["tetrachloroethylene"] = new("tetrachloroethylene", false, new Dictionary<string, double>(StringComparer.Ordinal) { ["annual_mean_ug_m3"] = 250.0d }, new Dictionary<string, double>(StringComparer.Ordinal) {  }, null);
        d["sulfur_dioxide"] = new("sulfur_dioxide", false, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) { ["10_min_mean_ug_m3"] = 500.0d, ["24_h_mean_ug_m3"] = 20.0d }, null);
        d["ozone"] = new("ozone", false, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) { ["8_h_mean_ug_m3"] = 100.0d }, null);
        d["pm_2_5"] = new("pm_2_5", false, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) { ["24_h_mean_ug_m3"] = 25.0d, ["annual_mean_ug_m3"] = 10.0d }, null);
        d["pm_10"] = new("pm_10", false, new Dictionary<string, double>(StringComparer.Ordinal) {  }, new Dictionary<string, double>(StringComparer.Ordinal) { ["24_h_mean_ug_m3"] = 50.0d, ["annual_mean_ug_m3"] = 20.0d }, null);
        return d;
    }

    public static En16798DesignTemperatureCriterion GetDesignTemperature(En16798BuildingSpaceType space, EpbIndoorEnvironmentCategory category) =>
        DesignTemperatures.TryGetValue((space, category), out var value) ? value : throw new InvalidOperationException($"No Annex-B design-temperature row exists for {space} / Category {category}.");

    public static En16798HourlyTemperatureCriterion GetHourlyTemperatureRange(En16798BuildingSpaceType space, EpbIndoorEnvironmentCategory category) =>
        HourlyTemperatureRanges.TryGetValue((space, category), out var value) ? value : throw new InvalidOperationException($"No Annex-B hourly-temperature row exists for {space} / Category {category}.");

    public static double GetBuildingEmissionVentilation(EpbIndoorEnvironmentCategory category, EpbBuildingPollutionClass pollutionClass) => BuildingEmissionVentilation[category].For(pollutionClass);

    public static double GetResidentialExtractBaseRate(int mainRooms, En16798ResidentialExtractRoomType roomType)
    {
        if (mainRooms < 1) throw new ArgumentOutOfRangeException(nameof(mainRooms));
        var row = ResidentialExtractBaseRates.Last(x => mainRooms >= x.MinimumMainRooms);
        return roomType switch
        {
            En16798ResidentialExtractRoomType.Kitchen => row.KitchenLps,
            En16798ResidentialExtractRoomType.BathroomOrShower => row.BathroomOrShowerLps,
            En16798ResidentialExtractRoomType.OtherWetRoom => row.OtherWetRoomLps,
            En16798ResidentialExtractRoomType.ToiletSingleInDwelling => row.ToiletSingleLps,
            En16798ResidentialExtractRoomType.ToiletMultipleInDwelling => row.ToiletMultipleLps,
            _ => throw new ArgumentOutOfRangeException(nameof(roomType)),
        };
    }
}
