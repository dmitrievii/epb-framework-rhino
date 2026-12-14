namespace IVANCALC.Epb.Iso10077;

public static class Iso10077Reporting
{
    public static double RoundToTwoSignificantFigures(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0.0) return 0.0;
        var digits = 1 - (int)Math.Floor(Math.Log10(Math.Abs(value)));
        return Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }
}
