namespace IVANCALC.Epb.Iso52010;

public static class Iso52010Tables
{
    public const double Pi = 3.14159265359;
    public const double SolarConstantWm2 = 1370.0;
    public const double PerezClearnessKRadNeg3 = 1.014;
    public const double DemoSpreadsheetPerezKRadNeg3 = 1.104;
    public const double GlobalLuminousEfficacyLmW = 115.0;

    public static IReadOnlyList<Iso52010PerezCoefficients> Table8 { get; } = new[]
    {
        new Iso52010PerezCoefficients(1, -0.008,  0.588, -0.062, -0.060,  0.072, -0.022),
        new Iso52010PerezCoefficients(2,  0.130,  0.683, -0.151, -0.019,  0.066, -0.029),
        new Iso52010PerezCoefficients(3,  0.330,  0.487, -0.221,  0.055, -0.064, -0.026),
        new Iso52010PerezCoefficients(4,  0.568,  0.187, -0.295,  0.109, -0.152, -0.014),
        new Iso52010PerezCoefficients(5,  0.873, -0.392, -0.362,  0.226, -0.462,  0.001),
        new Iso52010PerezCoefficients(6,  1.132, -1.237, -0.412,  0.288, -0.823,  0.056),
        new Iso52010PerezCoefficients(7,  1.060, -1.600, -0.359,  0.264, -1.127,  0.131),
        new Iso52010PerezCoefficients(8,  0.678, -0.327, -0.250,  0.156, -1.377,  0.251),
    };

    public static Iso52010PerezCoefficients PerezCoefficients(double epsilon)
    {
        if (!double.IsFinite(epsilon) || epsilon < 0d) throw new ArgumentOutOfRangeException(nameof(epsilon));
        if (epsilon < 1.065) return Table8[0];
        if (epsilon < 1.230) return Table8[1];
        if (epsilon < 1.500) return Table8[2];
        if (epsilon < 1.950) return Table8[3];
        if (epsilon < 2.800) return Table8[4];
        if (epsilon < 4.500) return Table8[5];
        if (epsilon < 6.200) return Table8[6];
        return Table8[7];
    }
}
