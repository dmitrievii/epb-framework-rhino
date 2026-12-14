namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// Country-neutral EN ISO 52016-1 monthly heat-balance and utilization-factor kernel.
///
/// This type intentionally owns only the parent-method mathematics: heat-balance ratios,
/// numerical parameters, utilization factors and the unadjusted useful heating/cooling balance.
/// National climate, geometry, ventilation, gains, zoning and national calibration factors stay
/// outside this kernel. In particular, an Austrian B 8110-6-1 f_corr multiplier is NOT the ISO
/// intermittent-cooling reduction factor a_C,red and is therefore not represented here.
/// </summary>
public static class Iso52016MonthlyBalanceKernel
{
    public enum HeatingGammaZeroPolicy
    {
        RejectUndefined,
        ZeroDemandLimitAuditOnly,
    }

    public enum HeatingUtilizationBranch
    {
        General,
        GammaOne,
        NonPositiveGammaReciprocal,
        FallbackUnity,
        GammaZeroLimitAuditOnly,
    }

    public enum CoolingUtilizationBranch
    {
        General,
        GammaOne,
        FallbackUnity,
    }

    public sealed record HeatingBalanceResult(
        double Gamma,
        double NumericalParameter,
        double UtilizationFactor,
        double NeedKilowattHours,
        HeatingUtilizationBranch UtilizationBranch,
        bool IsZeroDemandBranch);

    public sealed record CoolingBalanceResult(
        double Gamma,
        double NumericalParameter,
        double UtilizationFactor,
        double UnadjustedNeedKilowattHours,
        CoolingUtilizationBranch UtilizationBranch,
        bool IsZeroDemandBranch);

    public static double NumericalParameter(double referenceParameter, double timeConstantHours, double referenceTimeConstantHours)
    {
        RequireFiniteNonNegative(referenceParameter, nameof(referenceParameter));
        RequireFiniteNonNegative(timeConstantHours, nameof(timeConstantHours));
        RequireFinitePositive(referenceTimeConstantHours, nameof(referenceTimeConstantHours));
        return referenceParameter + timeConstantHours / referenceTimeConstantHours;
    }

    /// <summary>ISO 52016-1 Eq. (131)/(136): gamma = Q_gn / Q_ht.</summary>
    public static double HeatBalanceRatio(double heatGainsKilowattHours, double heatTransferKilowattHours)
    {
        RequireFinite(heatGainsKilowattHours, nameof(heatGainsKilowattHours));
        RequireFinite(heatTransferKilowattHours, nameof(heatTransferKilowattHours));
        if (heatTransferKilowattHours == 0.0)
            throw new DivideByZeroException("ISO 52016 monthly heat-balance ratio is undefined when Q_ht is zero.");
        return heatGainsKilowattHours / heatTransferKilowattHours;
    }

    public static HeatingBalanceResult CalculateHeating(
        double heatTransferKilowattHours,
        double heatGainsKilowattHours,
        double gamma,
        double numericalParameter,
        HeatingGammaZeroPolicy gammaZeroPolicy = HeatingGammaZeroPolicy.RejectUndefined,
        double equalityTolerance = 1e-12)
    {
        RequireFinite(heatTransferKilowattHours, nameof(heatTransferKilowattHours));
        RequireFinite(heatGainsKilowattHours, nameof(heatGainsKilowattHours));
        RequireFinite(gamma, nameof(gamma));
        RequireFinitePositive(numericalParameter, nameof(numericalParameter));
        RequireFinitePositive(equalityTolerance, nameof(equalityTolerance));

        var (eta, branch) = HeatingGainUtilization(gamma, numericalParameter, heatGainsKilowattHours, gammaZeroPolicy, equalityTolerance);
        if (gamma <= 0.0 && heatGainsKilowattHours > 0.0)
            return new(gamma, numericalParameter, eta, 0.0, branch, true);
        if (gamma > 2.0)
            return new(gamma, numericalParameter, eta, 0.0, branch, true);

        return new(
            gamma,
            numericalParameter,
            eta,
            heatTransferKilowattHours - eta * heatGainsKilowattHours,
            branch,
            false);
    }

    /// <summary>
    /// EN ISO 52016-1 cooling balance before the method-specific a_C,red multiplier.
    /// The returned value is Q_C,gn - eta_C,ht * Q_C,ht when the Eq. (100) zero branch does not apply.
    /// </summary>
    public static CoolingBalanceResult CalculateCoolingUnadjusted(
        double heatTransferKilowattHours,
        double heatGainsKilowattHours,
        double gamma,
        double numericalParameter,
        double equalityTolerance = 1e-12)
    {
        RequireFinite(heatTransferKilowattHours, nameof(heatTransferKilowattHours));
        RequireFinite(heatGainsKilowattHours, nameof(heatGainsKilowattHours));
        RequireFinite(gamma, nameof(gamma));
        RequireFinitePositive(numericalParameter, nameof(numericalParameter));
        RequireFinitePositive(equalityTolerance, nameof(equalityTolerance));

        var (eta, branch) = CoolingHeatTransferUtilization(gamma, numericalParameter, equalityTolerance);
        if (Math.Abs(gamma) <= equalityTolerance || 1.0 / gamma > 2.0)
            return new(gamma, numericalParameter, eta, 0.0, branch, true);

        return new(
            gamma,
            numericalParameter,
            eta,
            heatGainsKilowattHours - eta * heatTransferKilowattHours,
            branch,
            false);
    }

    public static (double Value, HeatingUtilizationBranch Branch) HeatingGainUtilization(
        double gamma,
        double numericalParameter,
        double heatGainsKilowattHours,
        HeatingGammaZeroPolicy gammaZeroPolicy = HeatingGammaZeroPolicy.RejectUndefined,
        double equalityTolerance = 1e-12)
    {
        RequireFinite(gamma, nameof(gamma));
        RequireFinitePositive(numericalParameter, nameof(numericalParameter));
        RequireFinite(heatGainsKilowattHours, nameof(heatGainsKilowattHours));
        RequireFinitePositive(equalityTolerance, nameof(equalityTolerance));

        if (gamma > 0.0 && !Nearly(gamma, 1.0, equalityTolerance))
        {
            // Algebraically equivalent branches avoid overflow for very large/small gamma.
            double numerator;
            double denominator;
            if (gamma > 1.0)
            {
                var inversePower = Math.Pow(gamma, -numericalParameter);
                numerator = 1.0 - inversePower;
                denominator = gamma - inversePower;
            }
            else
            {
                numerator = 1.0 - Math.Pow(gamma, numericalParameter);
                denominator = 1.0 - Math.Pow(gamma, numericalParameter + 1.0);
            }
            if (!double.IsFinite(denominator) || Math.Abs(denominator) <= equalityTolerance)
                throw new InvalidOperationException("ISO 52016 heating utilization denominator is zero or non-finite.");
            return (numerator / denominator, HeatingUtilizationBranch.General);
        }

        if (Nearly(gamma, 1.0, equalityTolerance))
            return (numericalParameter / (1.0 + numericalParameter), HeatingUtilizationBranch.GammaOne);

        if (gamma <= 0.0 && heatGainsKilowattHours > 0.0)
        {
            if (Math.Abs(gamma) <= equalityTolerance)
            {
                if (gammaZeroPolicy == HeatingGammaZeroPolicy.ZeroDemandLimitAuditOnly)
                    return (0.0, HeatingUtilizationBranch.GammaZeroLimitAuditOnly);
                throw new InvalidOperationException("gamma_H=0 with positive gains is undefined in the ISO 52016 reciprocal branch.");
            }
            return (1.0 / gamma, HeatingUtilizationBranch.NonPositiveGammaReciprocal);
        }

        return (1.0, HeatingUtilizationBranch.FallbackUnity);
    }

    public static (double Value, CoolingUtilizationBranch Branch) CoolingHeatTransferUtilization(
        double gamma,
        double numericalParameter,
        double equalityTolerance = 1e-12)
    {
        RequireFinite(gamma, nameof(gamma));
        RequireFinitePositive(numericalParameter, nameof(numericalParameter));
        RequireFinitePositive(equalityTolerance, nameof(equalityTolerance));

        if (gamma > 0.0 && !Nearly(gamma, 1.0, equalityTolerance))
        {
            double numerator;
            double denominator;
            if (gamma < 1.0)
            {
                var power = Math.Pow(gamma, numericalParameter + 1.0);
                numerator = gamma - power;
                denominator = 1.0 - power;
            }
            else
            {
                numerator = 1.0 - Math.Pow(gamma, -numericalParameter);
                denominator = 1.0 - Math.Pow(gamma, -(numericalParameter + 1.0));
            }
            if (!double.IsFinite(denominator) || Math.Abs(denominator) <= equalityTolerance)
                throw new InvalidOperationException("ISO 52016 cooling utilization denominator is zero or non-finite.");
            return (numerator / denominator, CoolingUtilizationBranch.General);
        }

        if (Nearly(gamma, 1.0, equalityTolerance))
            return (numericalParameter / (1.0 + numericalParameter), CoolingUtilizationBranch.GammaOne);

        return (1.0, CoolingUtilizationBranch.FallbackUnity);
    }

    public static double TimeConstantHours(
        double internalEffectiveHeatCapacityJoulesPerKelvin,
        double transmissionCoefficientExcludingGroundWattsPerKelvin,
        double groundHeatTransferAdjustedWattsPerKelvin,
        double ventilationHeatTransferWattsPerKelvin)
    {
        RequireFiniteNonNegative(internalEffectiveHeatCapacityJoulesPerKelvin, nameof(internalEffectiveHeatCapacityJoulesPerKelvin));
        RequireFiniteNonNegative(transmissionCoefficientExcludingGroundWattsPerKelvin, nameof(transmissionCoefficientExcludingGroundWattsPerKelvin));
        RequireFiniteNonNegative(groundHeatTransferAdjustedWattsPerKelvin, nameof(groundHeatTransferAdjustedWattsPerKelvin));
        RequireFiniteNonNegative(ventilationHeatTransferWattsPerKelvin, nameof(ventilationHeatTransferWattsPerKelvin));
        var total = transmissionCoefficientExcludingGroundWattsPerKelvin + groundHeatTransferAdjustedWattsPerKelvin + ventilationHeatTransferWattsPerKelvin;
        if (!(total > 0.0))
            throw new ArgumentOutOfRangeException(nameof(total), "Total heat-transfer coefficient must be > 0.");
        return internalEffectiveHeatCapacityJoulesPerKelvin / (3600.0 * total);
    }

    private static bool Nearly(double left, double right, double tolerance) => Math.Abs(left - right) <= tolerance;
    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Value must be finite.");
    }
    private static void RequireFinitePositive(double value, string name)
    {
        if (!(value > 0.0) || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Value must be finite and > 0.");
    }
    private static void RequireFiniteNonNegative(double value, string name)
    {
        if (value < 0.0 || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Value must be finite and >= 0.");
    }
}
