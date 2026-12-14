namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Pure scalar H 5056-1:2025 Eq.(60)-(63) helper used by production and compiled contracts.</summary>
public static class H5056HeatingPeriodEquations
{
    private const double Epsilon = 1e-12;

    public static double Equation60GammaLimit(double numericalParameterA)
    {
        if (!double.IsFinite(numericalParameterA) || numericalParameterA <= Epsilon)
            throw new ArgumentOutOfRangeException(nameof(numericalParameterA), numericalParameterA, "H 5056 Eq.(60) requires a finite positive numerical parameter a.");
        return (numericalParameterA + 1.0) / numericalParameterA;
    }

    public static H5056HeatingFractionEvaluation Equations62And63(
        double previousGamma,
        double currentGamma,
        double nextGamma,
        double numericalParameterA)
    {
        RequireFinite(previousGamma, nameof(previousGamma));
        RequireFinite(currentGamma, nameof(currentGamma));
        RequireFinite(nextGamma, nameof(nextGamma));
        var gammaLimit = Equation60GammaLimit(numericalParameterA);
        var begin = 0.5 * (previousGamma + currentGamma);
        var end = 0.5 * (currentGamma + nextGamma);
        var gamma1 = Math.Min(begin, end);
        var gamma2 = Math.Max(begin, end);

        if (gamma2 < gammaLimit)
            return new(gammaLimit, begin, end, gamma1, gamma2, 1.0, "FULL_MONTH_EQ60_CONDITION_C");
        if (gamma1 > gammaLimit)
            return new(gammaLimit, begin, end, gamma1, gamma2, 0.0, "OUTSIDE_HEATING_PERIOD_EQ60_CONDITION_D");

        double fraction;
        string branch;
        if (currentGamma > gammaLimit)
        {
            var denominator = currentGamma - gamma1;
            if (Math.Abs(denominator) <= Epsilon)
                throw new InvalidOperationException("AT25-H56-002: H 5056 Eq.(62) interpolation denominator is zero.");
            fraction = 0.5 * (gammaLimit - gamma1) / denominator;
            branch = "EQ62";
        }
        else
        {
            var denominator = gamma2 - currentGamma;
            if (Math.Abs(denominator) <= Epsilon)
                throw new InvalidOperationException("AT25-H56-002: H 5056 Eq.(63) interpolation denominator is zero.");
            fraction = 0.5 + 0.5 * (gammaLimit - currentGamma) / denominator;
            branch = "EQ63";
        }

        if (!double.IsFinite(fraction) || fraction < -1e-9 || fraction > 1.0 + 1e-9)
            throw new InvalidOperationException($"AT25-H56-002: H 5056 Eq.(62)/(63) produced fH={fraction:R} outside 0..1.");
        return new(gammaLimit, begin, end, gamma1, gamma2, Math.Clamp(fraction, 0.0, 1.0), branch);
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }
}

public sealed record H5056HeatingFractionEvaluation(
    double GammaLimit,
    double GammaAtMonthBeginning,
    double GammaAtMonthEnd,
    double Gamma1,
    double Gamma2,
    double HeatingFraction,
    string Branch);
