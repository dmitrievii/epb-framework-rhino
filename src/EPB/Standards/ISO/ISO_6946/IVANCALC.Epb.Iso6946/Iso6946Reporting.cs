using System.Globalization;

namespace IVANCALC.Epb.Iso6946;

public static class Iso6946Reporting
{
    /// <summary>ISO 6946 final U reporting: two significant figures. Calculation values remain unrounded doubles.</summary>
    public static double RoundUToTwoSignificantFigures(double value)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0.0) return 0.0;
        var digits = 2 - 1 - (int)Math.Floor(Math.Log10(Math.Abs(value)));
        return Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }

    /// <summary>ISO 6946 final Rc;op reporting: two decimal places.</summary>
    public static double RoundComponentResistanceToTwoDecimals(double value)
    {
        if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(nameof(value));
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    public static string FormatU(double rawValue) => RoundUToTwoSignificantFigures(rawValue).ToString("G", CultureInfo.InvariantCulture);
    public static string FormatComponentResistance(double rawValue) => RoundComponentResistanceToTwoDecimals(rawValue).ToString("0.00", CultureInfo.InvariantCulture);
}
