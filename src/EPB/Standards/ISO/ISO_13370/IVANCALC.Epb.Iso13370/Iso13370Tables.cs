using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso13370;

public sealed record Iso13370GroundTableValue(string Description, double LambdaGround, double VolumetricHeatCapacity);
public sealed record Iso13370PhaseDifference(double AlphaMonths, double BetaMonths);

public static class Iso13370Tables
{
    public const double AirSpecificHeatJoulesPerKgKelvin = 1008.0;
    public const double AirSpecificHeatWattHoursPerKgKelvin = 0.28;
    public const double AirDensityKgPerCubicMetre = 1.23;
    public const double SecondsPerDay = 86400.0;
    public const double SecondsPerYearAnnexH = 3.15e7;
    public const double AnnexHVentilationEquivalentWhPerCubicMetreKelvin = 0.33;

    public static Iso13370GroundTableValue Ground(EpbGroundSoilCategory category) => category switch
    {
        EpbGroundSoilCategory.ClayOrSilt => new("clay or silt", 1.5, 3.0e6),
        EpbGroundSoilCategory.SandOrGravel => new("sand or gravel", 2.0, 2.0e6),
        EpbGroundSoilCategory.HomogeneousRock => new("homogeneous rock", 3.5, 2.0e6),
        _ => throw new ArgumentOutOfRangeException(nameof(category), "Custom ground properties must be supplied explicitly."),
    };

    public static double WindShieldingFactor(int category) => category switch
    {
        1 => 0.02,
        2 => 0.05,
        3 => 0.10,
        _ => throw new ArgumentOutOfRangeException(nameof(category), "Wind shielding category must be 1, 2 or 3."),
    };

    public static double PeriodicPenetrationDepthTableH1(EpbGroundSoilCategory category) => category switch
    {
        EpbGroundSoilCategory.ClayOrSilt => 2.2,
        EpbGroundSoilCategory.SandOrGravel => 3.2,
        EpbGroundSoilCategory.HomogeneousRock => 4.2,
        _ => throw new ArgumentOutOfRangeException(nameof(category), "Custom soil uses Formula H.1, not Table H.1."),
    };

    public static Iso13370PhaseDifference PhaseDifferenceTableH2(string type) => type switch
    {
        "slab_no_edge_insulation" => new(0, 1),
        "slab_internal_horizontal_edge_insulation" => new(0, 1),
        "slab_vertical_or_external_edge_insulation" => new(0, 2),
        "suspended_floor" => new(0, 0),
        "basement_heated_or_unheated" => new(0, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
