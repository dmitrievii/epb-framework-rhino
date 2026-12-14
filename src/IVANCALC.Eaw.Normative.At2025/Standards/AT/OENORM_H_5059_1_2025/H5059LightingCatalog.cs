using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5059_1;

/// <summary>Exact default tables used by the H 5059-1:2025-10 fast-track procedure.</summary>
public static class H5059LightingCatalog
{
    public const double DaylightPartialUseFactor = 0.67; // section 5.3.1.2
    public const double EmergencyLightingStandbyEnergyDensity = 1.0; // Table 6, Wpe
    public const double AutomaticControlStandbyEnergyDensity = 1.5; // Table 6, Wpc

    public static double LuminaireEfficiency(H5059LuminaireType type) => type switch
    {
        H5059LuminaireType.ClosedOpalBatten => 0.40,
        H5059LuminaireType.Indirect => 0.50,
        H5059LuminaireType.RasterPrismatic => 0.60,
        H5059LuminaireType.MirrorLouvreOrDirectFloor => 0.70,
        H5059LuminaireType.DirectIndirectPendant => 0.80,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double LampLuminousEfficacy(H5059LampType type) => type switch
    {
        H5059LampType.StandardIncandescent => 15.0,
        H5059LampType.HalogenIncandescent => 20.0,
        H5059LampType.LowVoltageHalogen => 25.0,
        H5059LampType.CompactFluorescentEvg => 60.0,
        H5059LampType.FluorescentT26Kvg => 65.0,
        H5059LampType.FluorescentT26Vvg => 70.0,
        H5059LampType.FluorescentT26Evg => 80.0,
        H5059LampType.FluorescentT16Evg => 85.0,
        H5059LampType.MetalHalideHighPressureKvg => 85.0,
        H5059LampType.SodiumHighPressureKvg => 110.0,
        H5059LampType.MercuryHighPressureKvg => 50.0,
        H5059LampType.EnergySavingUnspecified => 60.0,
        H5059LampType.LedUnspecified => 90.0,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double ConstantLightFactor(H5059ConstantLightSystem type) => type switch
    {
        H5059ConstantLightSystem.NonDimmable => 1.00,
        H5059ConstantLightSystem.TungstenHalogenDimmableRecessedClean => 0.95,
        H5059ConstantLightSystem.FluorescentOpenSuspendedHfDimmableVeryClean => 0.90,
        H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean => 0.85,
        H5059ConstantLightSystem.FluorescentCableDuctOpenHfDimmableDirty => 0.80,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double OccupancyFactor(UsageProfileId profileId, H5059OccupancyControl control)
    {
        var group = ProfileColumn(profileId);
        if (control == H5059OccupancyControl.ManualOnOff) return 1.00;
        if (group is H5059UsageColumn.Hospital or H5059UsageColumn.Home or H5059UsageColumn.Hotel or
            H5059UsageColumn.Restaurant or H5059UsageColumn.Event or H5059UsageColumn.Sports)
            return 1.00;

        return control switch
        {
            H5059OccupancyControl.ManualOnOffMotionAutoOff => 0.95,
            H5059OccupancyControl.AutoOnDimmed => 0.95,
            H5059OccupancyControl.AutoOnAutoOff => 0.90,
            H5059OccupancyControl.ManualOnDimmed => 0.90,
            H5059OccupancyControl.ManualOnAutoOff => 0.80,
            _ => throw new ArgumentOutOfRangeException(nameof(control), control, null),
        };
    }

    public static double BenchmarkBelEb(UsageProfileId profileId) => ProfileColumn(profileId) switch
    {
        H5059UsageColumn.Office => 25.76,
        H5059UsageColumn.Education => 19.84,
        H5059UsageColumn.Hospital => 65.84,
        H5059UsageColumn.Home => 40.56,
        H5059UsageColumn.Hotel => 52.08,
        H5059UsageColumn.Restaurant => 21.68,
        H5059UsageColumn.Event => 21.68,
        H5059UsageColumn.Sports => 30.32,
        H5059UsageColumn.Retail => 56.48,
        _ => throw new ArgumentOutOfRangeException(nameof(profileId), profileId, null),
    };

    private static H5059UsageColumn ProfileColumn(UsageProfileId id) => id.Value.ToUpperInvariant() switch
    {
        "OFFICE" => H5059UsageColumn.Office,
        "EDUCATION" => H5059UsageColumn.Education,
        "HOSPITAL" => H5059UsageColumn.Hospital,
        "HOME" => H5059UsageColumn.Home,
        "HOTEL" => H5059UsageColumn.Hotel,
        "RESTAURANT" => H5059UsageColumn.Restaurant,
        "EVENT" => H5059UsageColumn.Event,
        "SPORTS" => H5059UsageColumn.Sports,
        "RETAIL" => H5059UsageColumn.Retail,
        _ => throw new ArgumentException($"Usage profile '{id.Value}' is not a H 5059-1 non-residential lighting profile.", nameof(id)),
    };

    private enum H5059UsageColumn { Office, Education, Hospital, Home, Hotel, Restaurant, Event, Sports, Retail }
}
