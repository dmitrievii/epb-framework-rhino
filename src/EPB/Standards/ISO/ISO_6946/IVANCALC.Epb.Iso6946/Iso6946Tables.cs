using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso6946;

public readonly record struct Iso6946SurfaceResistances(double Internal, double External);

public static class Iso6946Tables
{
    public const double StefanBoltzmannConstant = 5.67e-8;

    public static Iso6946SurfaceResistances SurfaceResistancesTable7(EpbHeatFlowDirection direction) => direction switch
    {
        EpbHeatFlowDirection.Upward => new(0.10, 0.04),
        EpbHeatFlowDirection.Horizontal => new(0.13, 0.04),
        EpbHeatFlowDirection.Downward => new(0.17, 0.04),
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };

    public static double InteriorConvectiveCoefficientTableC1(EpbHeatFlowDirection direction) => direction switch
    {
        EpbHeatFlowDirection.Upward => 5.0,
        EpbHeatFlowDirection.Horizontal => 2.5,
        EpbHeatFlowDirection.Downward => 0.7,
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };

    private static readonly (double Mm, double Up, double Horizontal, double Down)[] StillAirTable8 =
    {
        (0, 0, 0, 0),
        (5, .11, .11, .11),
        (7, .13, .13, .13),
        (10, .15, .15, .15),
        (15, .16, .17, .17),
        (25, .16, .18, .19),
        (50, .16, .18, .21),
        (100, .16, .18, .22),
        (300, .16, .18, .23),
    };

    public static double StillAirLayerResistanceTable8(double thicknessMillimetres, EpbHeatFlowDirection direction)
    {
        RequireFinite(thicknessMillimetres, nameof(thicknessMillimetres));
        if (thicknessMillimetres < 0.0 || thicknessMillimetres > 300.0)
            throw new ArgumentOutOfRangeException(nameof(thicknessMillimetres), thicknessMillimetres, "Table 8 applies from 0 to 300 mm.");
        double Value((double Mm, double Up, double Horizontal, double Down) row) => direction switch
        {
            EpbHeatFlowDirection.Upward => row.Up,
            EpbHeatFlowDirection.Horizontal => row.Horizontal,
            EpbHeatFlowDirection.Downward => row.Down,
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        foreach (var row in StillAirTable8)
            if (Math.Abs(row.Mm - thicknessMillimetres) < 1e-12) return Value(row);
        for (var i = 0; i < StillAirTable8.Length - 1; i++)
        {
            var lo = StillAirTable8[i];
            var hi = StillAirTable8[i + 1];
            if (thicknessMillimetres > lo.Mm && thicknessMillimetres < hi.Mm)
            {
                var f = (thicknessMillimetres - lo.Mm) / (hi.Mm - lo.Mm);
                return Value(lo) + f * (Value(hi) - Value(lo));
            }
        }
        throw new InvalidOperationException("Table 8 interpolation failed.");
    }

    public static double RoofSpaceResistanceTable9(int roofSpaceType) => roofSpaceType switch
    {
        1 => 0.06,
        2 => 0.20,
        3 => 0.30,
        4 => 0.30,
        _ => throw new ArgumentOutOfRangeException(nameof(roofSpaceType), roofSpaceType, "Table 9 roof-space type must be 1..4."),
    };

    public static double AirGapCorrectionLevelTableF1(int correctionLevel) => correctionLevel switch
    {
        0 => 0.00,
        1 => 0.01,
        2 => 0.04,
        _ => throw new ArgumentOutOfRangeException(nameof(correctionLevel), correctionLevel, "Table F.1 correction level must be 0, 1 or 2."),
    };

    public static double InformativeAverageRainfallTableB7() => 3.0;

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }
}
