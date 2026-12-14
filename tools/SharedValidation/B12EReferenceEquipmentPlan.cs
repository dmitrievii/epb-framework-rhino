using IVANCALC.Eaw.Normative.At2025.H5056_1;
/// <summary>Validation-only OIB RL6 September 2025 §8 classification. No oracle values enter this plan. Scaffold presets are not installed equipment.</summary>
internal static class B12EReferenceEquipmentPlan
{
    internal sealed record Plan(string Clause, string ReferenceFamily, H5056HeatingDhwPreset Scaffold, int ScaffoldTable, string OpenInheritance);
    internal static Plan? Resolve(int table, H5056HeatingDhwPreset actual) => (table, actual) switch
    {
        (25,H5056HeatingDhwPreset.MfhDistrictHeatingTertiary) => new("8.1/8.2.5", "Central insulated exchanger", H5056HeatingDhwPreset.MfhDistrictHeating,22,"Exchanger rating, circulation and non-overridden actual parameters"),
        (30,H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) => new("8.1/8.2.5", "Four-pipe central insulated exchanger", H5056HeatingDhwPreset.MfhDistrictHeating,28,"Exchanger rating, circulation and non-overridden actual parameters"),
        (36,H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) => new("8.1/8.2.5", "Four-pipe central insulated exchanger", H5056HeatingDhwPreset.MfhDistrictHeating,34,"Exchanger rating, circulation and non-overridden actual parameters"),
        (50,H5056HeatingDhwPreset.EfhSolarThermalWoodChip) => new("8.1/8.2.4", "Central modulating pellet boiler", H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,9,"Solar contribution and inherited equipment parameters; no solar credit assumed in scaffold"),
        (46,H5056HeatingDhwPreset.EfhGroundwaterHeatPump) => HeatPump("8.1/8.2.9","Inherited rating and DHW circulation"),
        (48,H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler) => HeatPump("8.1/8.2.6","Mixed-system reference selection, inherited rating and circulation"),
        (54,H5056HeatingDhwPreset.EfhPvDirectElectric) or (55,H5056HeatingDhwPreset.EfhPvDirectElectricBattery) or (56,H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate) or (57,H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion) => HeatPump("8.3/Leitfaden 2.1","No installed HP rating; service AWZ denominator, PV boundary and inherited parameters"),
        _ => null
    };
    private static Plan HeatPump(string clause,string gate) => new(clause,"Central non-modulating outdoor-air/water HP, f0=0.36",H5056HeatingDhwPreset.EfhGroundwaterHeatPump,46,gate);
}
