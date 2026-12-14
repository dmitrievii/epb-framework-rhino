namespace IVANCALC.Epb.Core.Modules;

/// <summary>The twelve top-level EPB modules of the ISO 52000 modular structure.</summary>
public enum EpbModule
{
    M1Overarching = 1,
    M2Building = 2,
    M3Heating = 3,
    M4Cooling = 4,
    M5Ventilation = 5,
    M6Humidification = 6,
    M7Dehumidification = 7,
    M8DomesticHotWater = 8,
    M9Lighting = 9,
    M10BuildingAutomationAndControls = 10,
    M11OnSiteGeneration = 11,
    M12OtherSystemsAndAppliances = 12,
}
