namespace IVANCALC.Epb.Iso13370;

public static class Iso13370Reporting
{
    public static double ThermalTransmittanceTwoSignificantFigures(double value) => RoundSignificant(value, 2);
    public static double RoundSignificant(double value, int significantDigits)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (significantDigits < 1) throw new ArgumentOutOfRangeException(nameof(significantDigits));
        if (value == 0) return 0;
        var scale = Math.Pow(10, significantDigits - 1 - Math.Floor(Math.Log10(Math.Abs(value))));
        return Math.Round(value * scale, MidpointRounding.AwayFromZero) / scale;
    }
}
