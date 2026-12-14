using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso13789;

public sealed record Iso13789AirChangeRateRow(int Type, double AirChangeRatePerHour, string Description);

public static class Iso13789Tables
{
    public const double AirDensityTable6KilogramsPerCubicMetre = 1.205;
    public const double AirSpecificHeatTable6LiteralWattHoursPerKilogramKelvin = 1.008;
    public const double Clause8VolumetricHeatCapacityWattHoursPerCubicMetreKelvin = 0.33;
    public const double Clause8VolumetricHeatCapacityJoulesPerCubicMetreKelvin = 1200.0;

    public static double Table6LiteralVolumetricHeatCapacityWattHoursPerCubicMetreKelvin => AirDensityTable6KilogramsPerCubicMetre * AirSpecificHeatTable6LiteralWattHoursPerKilogramKelvin;

    public static IReadOnlyList<Iso13789AirChangeRateRow> ConventionalUnconditionedSpaceAirChangeRates { get; } = new[]
    {
        new Iso13789AirChangeRateRow(1, 0.1, "No doors/windows; sealed joints; no ventilation openings."),
        new Iso13789AirChangeRateRow(2, 0.5, "Sealed joints; no ventilation openings."),
        new Iso13789AirChangeRateRow(3, 1.0, "Sealed joints; small ventilation openings."),
        new Iso13789AirChangeRateRow(4, 3.0, "Some localized open joints or permanent ventilation openings."),
        new Iso13789AirChangeRateRow(5, 10.0, "Numerous open joints or large/numerous permanent ventilation openings."),
    };

    public static double ConventionalAirChangeRate(int type) => ConventionalUnconditionedSpaceAirChangeRates.Single(x => x.Type == type).AirChangeRatePerHour;

    public static double ClosestConventionalAirChangeRate(double estimatedPerHour)
    {
        if (!double.IsFinite(estimatedPerHour) || estimatedPerHour < 0.0) throw new ArgumentOutOfRangeException(nameof(estimatedPerHour));
        return ConventionalUnconditionedSpaceAirChangeRates.OrderBy(x => Math.Abs(x.AirChangeRatePerHour - estimatedPerHour)).ThenBy(x => x.Type).First().AirChangeRatePerHour;
    }

    public static Iso13789SurfaceCoefficientSet SurfaceCoefficients(EpbHeatFlowDirection direction) => direction switch
    {
        EpbHeatFlowDirection.Upward => new(direction, 5.0, 5.13, 20.0, 4.14),
        EpbHeatFlowDirection.Horizontal => new(direction, 2.5, 5.13, 20.0, 4.14),
        EpbHeatFlowDirection.Downward => new(direction, 0.7, 5.13, 20.0, 4.14),
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };
}
