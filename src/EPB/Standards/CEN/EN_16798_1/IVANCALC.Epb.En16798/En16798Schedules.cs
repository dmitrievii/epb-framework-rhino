using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Epb.En16798;

/// <summary>EN 16798-1 Annex-C informative occupant/operation profiles. Missing source cells remain null.</summary>
public static class En16798Schedules
{
    public static IReadOnlyDictionary<string, EpbOccupancyOperatingProfile> Profiles { get; } = Build();

    public static IReadOnlyList<string> ProfileIds => Profiles.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();

    public static EpbOccupancyOperatingProfile Get(string profileId) =>
        Profiles.TryGetValue(profileId, out var profile) ? profile : throw new KeyNotFoundException($"Unknown EN 16798-1 Annex-C profile '{profileId}'.");

    public static double Factor(string profileId, EpbOperationalDayType dayType, string load, int sourceHour1To24) =>
        Get(profileId).Select(dayType).Factor(load, sourceHour1To24);

    public static double AnnualOperationHoursFromDaysPerWeek(double hoursPerDay, double daysPerWeek)
    {
        if (!double.IsFinite(hoursPerDay) || hoursPerDay < 0d) throw new ArgumentOutOfRangeException(nameof(hoursPerDay));
        if (!double.IsFinite(daysPerWeek) || daysPerWeek < 0d || daysPerWeek > 7d) throw new ArgumentOutOfRangeException(nameof(daysPerWeek));
        return hoursPerDay * daysPerWeek * 365d / 7d;
    }

    public static EpbHourlyOperatingState MaterializeHour(
        string profileId, DateOnly date, int sourceHour1To24, IEpbOperationalCalendar? calendar = null)
    {
        if (sourceHour1To24 is < 1 or > 24) throw new ArgumentOutOfRangeException(nameof(sourceHour1To24));
        var profile = Get(profileId);
        calendar ??= new EpbWeekdayWeekendCalendar();
        var dayType = calendar.GetDayType(date);
        var day = profile.Select(dayType);
        var occ = day.Occupants[sourceHour1To24 - 1];
        var app = day.Appliances[sourceHour1To24 - 1];
        var light = day.Lighting[sourceHour1To24 - 1];
        var occupied = occ > 0d;
        return new EpbHourlyOperatingState(
            date, sourceHour1To24, dayType, occ, app, light,
            Multiply(profile.OccupantsDryGainWm2, occ),
            Multiply(profile.AppliancesGainWm2, app),
            Multiply(profile.LightingGainWm2, light),
            Multiply(profile.MoistureProductionGm2h, occ),
            Multiply(profile.Co2ProductionLm2h, occ),
            occupied ? profile.MinOperativeTemperatureOccupiedC : profile.MinOperativeTemperatureUnoccupiedC,
            occupied ? profile.MaxOperativeTemperatureOccupiedC : profile.MaxOperativeTemperatureUnoccupiedC,
            profile.MinimumVentilationRateLpsM2);
    }

    private static double? Multiply(double? value, double factor) => value.HasValue ? value.Value * factor : null;

    private static IReadOnlyDictionary<string, EpbOccupancyOperatingProfile> Build()
    {
        var d = new Dictionary<string, EpbOccupancyOperatingProfile>(StringComparer.Ordinal);
        d["school_classroom"] = new EpbOccupancyOperatingProfile(
            "school_classroom", "School classroom",
            8.0d, // operation_start_hour
            17.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            5.0d, // days_per_week
            9.0d, // hours_per_day
            2346.0d, // hours_per_year
            5.4d, // occupancy_area_m2_per_person
            21.7d, // occupants_total_gain_w_m2
            13.8d, // occupants_dry_gain_w_m2
            8.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            11.11d, // moisture_production_g_m2_h
            3.46d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            3.8d, // ventilation_rate_min_l_s_m2
            1.84d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.6d, 0.7d, 0.6d, 0.4d, 0.3d, 0.7d, 0.6d, 0.4d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.6d, 0.7d, 0.6d, 0.4d, 0.3d, 0.7d, 0.6d, 0.4d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.6d, 0.7d, 0.6d, 0.4d, 0.3d, 0.7d, 0.6d, 0.4d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C01; informative default occupant schedule profile"));
        d["day_care_kindergarten"] = new EpbOccupancyOperatingProfile(
            "day_care_kindergarten", "Day-care kindergarten",
            7.0d, // operation_start_hour
            19.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            5.0d, // days_per_week
            12.0d, // hours_per_day
            3129.0d, // hours_per_year
            3.8d, // occupancy_area_m2_per_person
            33.3d, // occupants_total_gain_w_m2
            20.0d, // occupants_dry_gain_w_m2
            4.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            15.79d, // moisture_production_g_m2_h
            4.92d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            17.5d, // min_t_op_c
            25.5d, // max_t_op_c
            4.5d, // ventilation_rate_min_l_s_m2
            1.64d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.4d, 0.8d, 0.8d, 0.3d, 0.3d, 0.8d, 0.1d, 0.1d, 0.4d, 0.3d, 0.3d, 0.3d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.4d, 0.8d, 0.8d, 0.3d, 0.3d, 0.8d, 0.1d, 0.1d, 0.4d, 0.3d, 0.3d, 0.3d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.4d, 0.8d, 0.8d, 0.3d, 0.3d, 0.8d, 0.1d, 0.1d, 0.4d, 0.3d, 0.3d, 0.3d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C02; informative default occupant schedule profile"));
        d["department_store"] = new EpbOccupancyOperatingProfile(
            "department_store", "Department store",
            8.0d, // operation_start_hour
            21.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            7.0d, // days_per_week
            13.0d, // hours_per_day
            4745.0d, // hours_per_year
            17.0d, // occupancy_area_m2_per_person
            9.3d, // occupants_total_gain_w_m2
            4.5d, // occupants_dry_gain_w_m2
            1.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            3.53d, // moisture_production_g_m2_h
            1.1d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            16.0d, // min_t_op_c
            25.0d, // max_t_op_c
            2.2d, // ventilation_rate_min_l_s_m2
            0.53d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.1d, 0.3d, 0.3d, 0.7d, 0.6d, 0.5d, 0.6d, 0.6d, 0.9d, 0.9d, 1.0d, 0.9d, 0.7d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.1d, 0.3d, 0.6d, 0.9d, 1.0d, 0.9d, 0.7d, 0.5d, 0.3d, 0.3d, 0.45d, 0.45d, 0.45d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C03; informative default occupant schedule profile"));
        d["meeting_room"] = new EpbOccupancyOperatingProfile(
            "meeting_room", "Meeting room",
            7.0d, // operation_start_hour
            18.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            5.0d, // days_per_week
            11.0d, // hours_per_day
            2868.0d, // hours_per_year
            2.0d, // occupancy_area_m2_per_person
            59.2d, // occupants_total_gain_w_m2
            40.1d, // occupants_dry_gain_w_m2
            12.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            30.0d, // moisture_production_g_m2_h
            9.35d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            3.8d, // ventilation_rate_min_l_s_m2
            5.11d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.5d, 0.8d, 0.9d, 0.8d, 0.0d, 0.7d, 0.8d, 0.8d, 0.7d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.5d, 0.8d, 0.9d, 0.8d, 0.0d, 0.7d, 0.8d, 0.8d, 0.7d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.5d, 0.8d, 0.9d, 0.8d, 0.0d, 0.7d, 0.8d, 0.8d, 0.7d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C04; informative default occupant schedule profile"));
        d["office_landscaped"] = new EpbOccupancyOperatingProfile(
            "office_landscaped", "Office landscaped",
            7.0d, // operation_start_hour
            18.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            5.0d, // days_per_week
            11.0d, // hours_per_day
            2868.0d, // hours_per_year
            17.0d, // occupancy_area_m2_per_person
            7.0d, // occupants_total_gain_w_m2
            4.7d, // occupants_dry_gain_w_m2
            12.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            3.53d, // moisture_production_g_m2_h
            1.1d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            0.8d, // ventilation_rate_min_l_s_m2
            0.53d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.2d, 0.6d, 0.6d, 0.7d, 0.7d, 0.4d, 0.6d, 0.7d, 0.7d, 0.6d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.2d, 0.6d, 0.6d, 0.7d, 0.7d, 0.4d, 0.6d, 0.7d, 0.7d, 0.6d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.2d, 0.6d, 0.6d, 0.7d, 0.7d, 0.4d, 0.6d, 0.7d, 0.7d, 0.6d, 0.2d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C05; informative default occupant schedule profile"));
        d["office_single"] = new EpbOccupancyOperatingProfile(
            "office_single", "Office single",
            7.0d, // operation_start_hour
            18.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            5.0d, // days_per_week
            11.0d, // hours_per_day
            2868.0d, // hours_per_year
            10.0d, // occupancy_area_m2_per_person
            11.8d, // occupants_total_gain_w_m2
            8.0d, // occupants_dry_gain_w_m2
            12.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            6.0d, // moisture_production_g_m2_h
            1.87d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            1.0d, // ventilation_rate_min_l_s_m2
            0.96d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            500.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 1.0d, 1.0d, 1.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d }),
            En16798Standard.AnnexC("EN16798_TBL_C06; informative default occupant schedule profile"));
        d["restaurant"] = new EpbOccupancyOperatingProfile(
            "restaurant", "Restaurant",
            6.0d, // operation_start_hour
            24.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            7.0d, // days_per_week
            18.0d, // hours_per_day
            6570.0d, // hours_per_year
            6.1d, // occupancy_area_m2_per_person
            19.4d, // occupants_total_gain_w_m2
            13.2d, // occupants_dry_gain_w_m2
            4.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            9.84d, // moisture_production_g_m2_h
            3.07d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            16.0d, // min_t_op_c
            25.0d, // max_t_op_c
            5.2d, // ventilation_rate_min_l_s_m2
            1.62d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            300.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.1d, 0.4d, 0.4d, 0.4d, 0.2d, 0.5d, 0.8d, 0.7d, 0.4d, 0.2d, 0.25d, 0.5d, 0.8d, 0.8d, 0.8d, 0.5d, 0.35d, 0.2d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.13d, 0.15d, 0.18d, 0.21d, 0.26d, 0.29d, 0.27d, 0.25d, 0.23d, 0.23d, 0.26d, 0.26d, 0.24d, 0.22d, 0.2d, 0.18d, 0.09d, 0.03d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.3d, 0.3d, 0.55d, 0.55d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.7d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.5d, 0.3d }),
            new EpbHourlyDiversityProfile(new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.1d, 0.4d, 0.4d, 0.4d, 0.2d, 0.5d, 0.8d, 0.7d, 0.4d, 0.2d, 0.25d, 0.5d, 0.8d, 0.8d, 0.8d, 0.5d, 0.35d, 0.2d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.13d, 0.15d, 0.18d, 0.21d, 0.26d, 0.29d, 0.27d, 0.25d, 0.23d, 0.23d, 0.26d, 0.26d, 0.24d, 0.22d, 0.2d, 0.18d, 0.09d, 0.03d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.3d, 0.3d, 0.55d, 0.55d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.7d, 0.75d, 0.75d, 0.75d, 0.75d, 0.75d, 0.5d, 0.3d }),
            En16798Standard.AnnexC("EN16798_TBL_C07; informative default occupant schedule profile"));
        d["residential_apartment_retired"] = new EpbOccupancyOperatingProfile(
            "residential_apartment_retired", "Residential apartment retired",
            0.0d, // operation_start_hour
            24.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            7.0d, // days_per_week
            24.0d, // hours_per_day
            8760.0d, // hours_per_year
            28.3d, // occupancy_area_m2_per_person
            4.2d, // occupants_total_gain_w_m2
            2.8d, // occupants_dry_gain_w_m2
            3.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            2.12d, // moisture_production_g_m2_h
            0.66d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            0.5d, // ventilation_rate_min_l_s_m2
            0.28d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            0.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            En16798Standard.AnnexC("EN16798_TBL_C08; informative default occupant schedule profile"));
        d["residential_apartment"] = new EpbOccupancyOperatingProfile(
            "residential_apartment", "Residential apartment",
            0.0d, // operation_start_hour
            24.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            7.0d, // days_per_week
            24.0d, // hours_per_day
            8760.0d, // hours_per_year
            28.3d, // occupancy_area_m2_per_person
            4.2d, // occupants_total_gain_w_m2
            2.8d, // occupants_dry_gain_w_m2
            3.0d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            2.12d, // moisture_production_g_m2_h
            0.66d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            0.5d, // ventilation_rate_min_l_s_m2
            0.28d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            0.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.5d, 0.5d, 0.5d, 0.1d, 0.1d, 0.1d, 0.1d, 0.2d, 0.2d, 0.2d, 0.5d, 0.5d, 0.5d, 0.8d, 0.8d, 0.8d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            En16798Standard.AnnexC("EN16798_TBL_C09; informative default occupant schedule profile"));
        d["residential_detached_house"] = new EpbOccupancyOperatingProfile(
            "residential_detached_house", "Residential detached house",
            0.0d, // operation_start_hour
            24.0d, // operation_end_hour
            0.0d, // breaks_inside_range_h
            7.0d, // days_per_week
            24.0d, // hours_per_day
            8760.0d, // hours_per_year
            42.5d, // occupancy_area_m2_per_person
            2.8d, // occupants_total_gain_w_m2
            1.9d, // occupants_dry_gain_w_m2
            2.4d, // appliances_gain_w_m2
            null, // lighting_gain_w_m2
            1.41d, // moisture_production_g_m2_h
            0.44d, // co2_production_l_m2_h
            16.0d, // min_t_op_unoccupied_c
            32.0d, // max_t_op_unoccupied_c
            20.0d, // min_t_op_c
            26.0d, // max_t_op_c
            0.5d, // ventilation_rate_min_l_s_m2
            0.16d, // ventilation_rate_for_co2_emission_l_s_m2
            500.0d, // max_co2_concentration_above_outdoor_ppm
            25.0d, // min_relative_humidity_percent
            60.0d, // max_relative_humidity_percent
            0.0d, // lighting_illuminance_lx
            100.0d, // domestic_hot_water_l_m2_year
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.5d, 0.5d, 0.5d, 0.1d, 0.1d, 0.1d, 0.1d, 0.2d, 0.2d, 0.2d, 0.5d, 0.5d, 0.5d, 0.8d, 0.8d, 0.8d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            new EpbHourlyDiversityProfile(new double[] { 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 1.0d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 0.8d, 1.0d, 1.0d }, new double[] { 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.7d, 0.7d, 0.5d, 0.5d, 0.6d, 0.6d, 0.6d, 0.6d, 0.5d, 0.5d, 0.7d, 0.7d, 0.8d, 0.8d, 0.8d, 0.6d, 0.6d }, new double[] { 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.0d, 0.15d, 0.15d, 0.15d, 0.15d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.05d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.2d, 0.15d, 0.15d }),
            En16798Standard.AnnexC("EN16798_TBL_C10; informative default occupant schedule profile"));
        return d;
    }
}
