namespace IVANCALC.Eaw.Grasshopper.Components;

internal static class AtUsageProfileFields
{
    // The source dataset identifies Tables 4–9 as a group. Keep the exact
    // dataset member for each parameter, and cite narrower authority where verified.
    internal static string Source(string key)
    {
        var member = key switch
        {
            "HeatingSetpoint" => "heatingSetpointCelsius",
            "CoolingSetpoint" => "coolingSetpointCelsius",
            "DailyUsageHours" => "dailyUsageHours",
            "DailyHeatingHours" => "dailyHeatingHours",
            "AnnualHeatingDays" => "annualHeatingDays",
            "DailyCoolingHours" => "dailyCoolingHours",
            "HumidityClass" => "humidityClass",
            "MoistureExcess" => "moistureExcessGramsPerCubicMetre",
            "HumidityRequirement" => "humidityRequirement",
            "HygienicAch" => "hygienicAirChangePerHour",
            "RltAch" => "rltAirChangePerHour",
            "DailyRltHours" => "dailyRltHours",
            "AnnualRltDays" => "annualRltDays",
            "NightAch" => "nightAirChangePerHour",
            "DailyNightVentHours" => "dailyNightVentilationHours",
            "AnnualCoolingDays" => "annualCoolingDays",
            "InternalGainsH" => "internalGainsHeatingWattsPerSquareMetre",
            "InternalGainsC" => "internalGainsCoolingWattsPerSquareMetre",
            "PersonGainFraction" => "personGainFraction",
            "EquipmentGainFraction" => "equipmentGainFraction",
            "MaintainedIlluminance" => "maintainedIlluminanceLux",
            "AnnualLightingDay" => "annualLightingHoursDay",
            "AnnualLightingNight" => "annualLightingHoursNight",
            "DhwDemand" => "dailyDhwHeatDemandWhPerSquareMetre",
            "MonthlyUsageDays" => "monthlyUsageDays",
            _ => null
        };
        if (member is null)
            return "EPB resolved profile view · no direct normative dataset member";
        var table = key == "InternalGainsC" ? "Table 9" : "Tables 4–9";
        return $"ÖNORM B 8110-5:2025-10 {table} · {member}";
    }

    internal static string Admissibility(bool editable, bool overridden) =>
        overridden ? "Engineering override · no statutory authority established"
        : editable ? "Source default · edits require separate statutory authority"
        : "Read-only · see source and applicability";
}
