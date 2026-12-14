namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage-D source-registered public preset semantics.  This class owns only authoring identity,
/// installation mode and technology-owned carrier semantics; equation-level subsystem materialization
/// remains in the H 5056/H 5057/H 5058 owners.
/// </summary>
public static class SystemPresetCatalog
{
    public static readonly IReadOnlySet<string> HeatingIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "DISTRICT_HEATING", "DIRECT_ELECTRIC", "AIR_WATER_HEAT_PUMP", "GROUNDWATER_HEAT_PUMP", "GAS_HEAT_PUMP",
        "GAS_CONDENSING_BOILER", "GAS_STANDARD_BOILER", "GAS_LOW_TEMPERATURE_BOILER", "GAS_COMBINATION_BOILER",
        "OIL_CONDENSING_BOILER", "OIL_STANDARD_BOILER", "OIL_LOW_TEMPERATURE_BOILER",
        "LOG_WOOD_BOILER", "PELLET_BOILER", "PELLET_CONDENSING_BOILER", "WOOD_CHIP_BOILER",
    };

    /// <summary>Real project cooling-system presets exposed by Systems and Zone Overrides.</summary>
    public static readonly IReadOnlySet<string> CoolingIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "AIR_COOLED_ROOM_COMPRESSION", "WATER_COOLED_CENTRAL_COMPRESSION", "RLT_PLUS_FANCOIL_COMPRESSION",
        "ABSORPTION_ACTIVATED_SLAB", "DISTRICT_COOLING",
    };

    /// <summary>Internal H 5058-2 validation identities. They are deliberately not exposed by normal project menus.</summary>
    public static readonly IReadOnlySet<string> ValidationCoolingIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "H5058_VALIDATION_VARIANT_1", "H5058_VALIDATION_VARIANT_2", "H5058_VALIDATION_VARIANT_3", "H5058_VALIDATION_VARIANT_4",
    };

    public static readonly IReadOnlySet<string> VentilationIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "NATURAL", "MECHANICAL_AIR_RENEWAL", "MECHANICAL_AIR_RENEWAL_NO_HR",
    };

    public static readonly IReadOnlySet<string> DhwIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "SHARED_HEATING_GENERATOR",
    };

    public static bool IsMechanicalVentilation(string? preset) =>
        preset is "MECHANICAL_AIR_RENEWAL" or "MECHANICAL_AIR_RENEWAL_NO_HR";

    /// <summary>Single user-facing display-name registry for Stage-D/Stage-G system preset identities.</summary>
    public static string DisplayName(string? preset)
    {
        var id = Normalize(preset ?? string.Empty);
        return id switch
        {
            "" => "—",
            "INHERIT" => "Inherit",
            "NOT_INSTALLED" or "NONE" or "OFF" or "UNAVAILABLE" => "Not installed",
            "DISTRICT_HEATING" => "District heating",
            "DIRECT_ELECTRIC" => "Direct electric heating",
            "AIR_WATER_HEAT_PUMP" => "Air-to-water heat pump",
            "GROUNDWATER_HEAT_PUMP" => "Groundwater heat pump",
            "GAS_HEAT_PUMP" => "Gas heat pump",
            "GAS_CONDENSING_BOILER" => "Gas condensing boiler",
            "GAS_STANDARD_BOILER" => "Gas standard boiler",
            "GAS_LOW_TEMPERATURE_BOILER" => "Gas low-temperature boiler",
            "GAS_COMBINATION_BOILER" => "Gas combination boiler",
            "OIL_CONDENSING_BOILER" => "Oil condensing boiler",
            "OIL_STANDARD_BOILER" => "Oil standard boiler",
            "OIL_LOW_TEMPERATURE_BOILER" => "Oil low-temperature boiler",
            "LOG_WOOD_BOILER" => "Log-wood boiler",
            "PELLET_BOILER" => "Pellet boiler",
            "PELLET_CONDENSING_BOILER" => "Pellet condensing boiler",
            "WOOD_CHIP_BOILER" => "Wood-chip boiler",
            "AIR_COOLED_ROOM_COMPRESSION" => "Air-cooled room compression",
            "WATER_COOLED_CENTRAL_COMPRESSION" => "Water-cooled central compression",
            "RLT_PLUS_FANCOIL_COMPRESSION" => "AHU + fan-coil compression",
            "ABSORPTION_ACTIVATED_SLAB" => "Absorption + activated slab",
            "DISTRICT_COOLING" => "District cooling",
            "NATURAL" => "Natural ventilation",
            "MECHANICAL_AIR_RENEWAL" => "Mechanical ventilation with heat recovery",
            "MECHANICAL_AIR_RENEWAL_NO_HR" => "Mechanical ventilation without heat recovery",
            "SHARED_HEATING_GENERATOR" or "SAME_AS_HEATING" => "Same as heating",
            _ => id.Replace('_', ' ').ToLowerInvariant() is var lower && lower.Length > 0
                ? char.ToUpperInvariant(lower[0]) + lower[1..]
                : id,
        };
    }

    public static string? HeatingCarrier(string? preset) => preset switch
    {
        null => null,
        "DISTRICT_HEATING" => "DISTRICT_HEAT",
        "DIRECT_ELECTRIC" or "AIR_WATER_HEAT_PUMP" or "GROUNDWATER_HEAT_PUMP" => "ELECTRICITY",
        "GAS_HEAT_PUMP" or "GAS_CONDENSING_BOILER" or "GAS_STANDARD_BOILER" or "GAS_LOW_TEMPERATURE_BOILER" or "GAS_COMBINATION_BOILER" => "NATURAL_GAS",
        "OIL_CONDENSING_BOILER" or "OIL_STANDARD_BOILER" or "OIL_LOW_TEMPERATURE_BOILER" => "HEATING_OIL",
        "LOG_WOOD_BOILER" => "LOG_WOOD",
        "PELLET_BOILER" or "PELLET_CONDENSING_BOILER" => "BIOMASS",
        "WOOD_CHIP_BOILER" => "WOOD_CHIPS",
        _ => null,
    };

    public static string? CoolingCarrier(string? preset) => preset switch
    {
        null => null,
        "AIR_COOLED_ROOM_COMPRESSION" or "WATER_COOLED_CENTRAL_COMPRESSION" or "RLT_PLUS_FANCOIL_COMPRESSION"
            or "H5058_VALIDATION_VARIANT_1" or "H5058_VALIDATION_VARIANT_2" or "H5058_VALIDATION_VARIANT_3" => "ELECTRICITY",
        // The certified AT2025 H 5058 variant-4 equipment definition owns this thermal carrier.
        // Stage D intentionally exposes no independent carrier selector.
        "ABSORPTION_ACTIVATED_SLAB" or "H5058_VALIDATION_VARIANT_4" => "DISTRICT_HEAT_RENEWABLE",
        "DISTRICT_COOLING" => "DISTRICT_COOLING",
        _ => null,
    };

    public static bool IsNotInstalled(string token) => token is "NOT_INSTALLED" or "NONE" or "OFF" or "UNAVAILABLE";

    public static string Normalize(string text)
    {
        var chars=text.Trim().ToUpperInvariant().Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray();
        var token=new string(chars);
        while(token.Contains("__",StringComparison.Ordinal)) token=token.Replace("__","_",StringComparison.Ordinal);
        return token.Trim('_');
    }
}
