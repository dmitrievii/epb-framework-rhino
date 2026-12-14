using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Pure H 5050-1 equations and aggregation helpers. No validation targets are stored here.</summary>
public static class H5050EquationKernel
{
    /// <summary>User-approved numerical residual in kWh/(m²·a), not a prescribed normative tolerance.</summary>
    public const double ApprovedSpecificHwbAbsoluteTolerance = 0.01;

    /// <summary>Eq.(10)/(11) for a specific HWB evaluator. Relative stopping is disabled.</summary>
    public static H5050TransmissionIterationResult SolveMaximumTransmissionConductanceForSpecificHwb(
        double initialTransmissionConductance, double referenceVentilationConductance,
        double targetSpecificHwb, Func<double, double> specificHwbAtTransmission, int maxIterations = 500) =>
        SolveMaximumTransmissionConductance(initialTransmissionConductance, referenceVentilationConductance,
            targetSpecificHwb, specificHwbAtTransmission, maxIterations, 0.0, ApprovedSpecificHwbAbsoluteTolerance);

    public static double EnergyEffortHeating(double heatingEnergy, double referenceHeatingDemand, double usefulDhwDemand)
    {
        var denominator = referenceHeatingDemand + usefulDhwDemand;
        return denominator <= 0.0 ? 0.0 : heatingEnergy / denominator;
    }

    public static double EnergyEffortCooling(double coolingEnergy, double coolingDemand) =>
        coolingDemand <= 0.0 ? 0.0 : coolingEnergy / coolingDemand;

    public static double ReferenceVentilationConductance(double referenceAirChangeRatePerHour, double grossFloorAreaSquareMetres) =>
        0.34 * referenceAirChangeRatePerHour * grossFloorAreaSquareMetres * 2.6 * 0.8;

    /// <summary>
    /// H 5050-1 Eq.(10) fixed-point iteration with explicit digital convergence evidence.
    /// The standard requires iteration until HWB_i,RK = HWB_zul,RK but does not define a software
    /// tolerance or non-convergence behaviour. AT2025 Phase 2 therefore uses an explicit residual
    /// tolerance and fails visibly instead of returning the last iterate as if it were accepted.
    /// </summary>
    public static H5050TransmissionIterationResult SolveMaximumTransmissionConductance(
        double initialTransmissionConductance,
        double referenceVentilationConductance,
        double targetAnnualHeatingDemand,
        Func<double, double> annualHeatingDemandAtTransmission,
        int maxIterations = 100,
        double relativeDemandTolerance = 1e-9,
        double absoluteDemandTolerance = 1e-8)
    {
        if (!double.IsFinite(initialTransmissionConductance) || initialTransmissionConductance <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(initialTransmissionConductance));
        if (!double.IsFinite(referenceVentilationConductance) || referenceVentilationConductance < 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceVentilationConductance));
        if (!double.IsFinite(targetAnnualHeatingDemand) || targetAnnualHeatingDemand <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(targetAnnualHeatingDemand));
        ArgumentNullException.ThrowIfNull(annualHeatingDemandAtTransmission);
        if (maxIterations <= 0) throw new ArgumentOutOfRangeException(nameof(maxIterations));
        if (!double.IsFinite(relativeDemandTolerance) || relativeDemandTolerance < 0.0)
            throw new ArgumentOutOfRangeException(nameof(relativeDemandTolerance));
        if (!double.IsFinite(absoluteDemandTolerance) || absoluteDemandTolerance <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(absoluteDemandTolerance));

        var lt = initialTransmissionConductance;
        var achieved = double.NaN;
        for (var iteration = 1; iteration <= maxIterations; iteration++)
        {
            achieved = annualHeatingDemandAtTransmission(lt);
            if (!double.IsFinite(achieved) || achieved <= 0.0)
                return H5050TransmissionIterationResult.Failed(
                    lt, targetAnnualHeatingDemand, achieved, iteration,
                    "The Eq.(10) demand evaluator returned a non-finite or non-positive HWB value.");

            var absoluteResidual = Math.Abs(achieved - targetAnnualHeatingDemand);
            var relativeResidual = absoluteResidual / Math.Max(Math.Abs(targetAnnualHeatingDemand), 1e-12);
            if (absoluteResidual <= absoluteDemandTolerance || (relativeDemandTolerance > 0.0 && relativeResidual <= relativeDemandTolerance))
                return H5050TransmissionIterationResult.Success(
                    lt, targetAnnualHeatingDemand, achieved, iteration, absoluteResidual, relativeResidual);

            // Printed Eq.(10): LT_i+1 = LT_i * [ (HWB_zul/HWB_i - 1) * LT_i/(LT_i+LV_ref) + 1 ].
            var denominator = lt + referenceVentilationConductance;
            if (!double.IsFinite(denominator) || denominator <= 0.0)
                return H5050TransmissionIterationResult.Failed(
                    lt, targetAnnualHeatingDemand, achieved, iteration,
                    "The Eq.(10) denominator LT+LV_ref is non-positive or non-finite.");

            var next = lt * (((targetAnnualHeatingDemand / achieved - 1.0) * lt / denominator) + 1.0);
            if (!double.IsFinite(next) || next <= 0.0)
                return H5050TransmissionIterationResult.Failed(
                    lt, targetAnnualHeatingDemand, achieved, iteration,
                    $"Eq.(10) produced an invalid next transmission conductance ({next:G17} W/K). No clamp is applied silently.");

            lt = next;
        }

        achieved = annualHeatingDemandAtTransmission(lt);
        var finalAbsoluteResidual = double.IsFinite(achieved) ? Math.Abs(achieved - targetAnnualHeatingDemand) : double.PositiveInfinity;
        var finalRelativeResidual = finalAbsoluteResidual / Math.Max(Math.Abs(targetAnnualHeatingDemand), 1e-12);
        return new H5050TransmissionIterationResult(
            false, lt, targetAnnualHeatingDemand, achieved, maxIterations,
            finalAbsoluteResidual, finalRelativeResidual,
            "Maximum Eq.(10) iteration count reached without satisfying the AT2025 digital convergence tolerance.");
    }

    /// <summary>
    /// Compatibility API. Unlike the pre-Phase-2 implementation it never returns a non-converged
    /// last iterate. Callers that require evidence should use SolveMaximumTransmissionConductance.
    /// </summary>
    public static double IterateMaximumTransmissionConductance(
        double initialTransmissionConductance,
        double referenceVentilationConductance,
        double targetAnnualHeatingDemand,
        Func<double, double> annualHeatingDemandAtTransmission,
        int maxIterations = 100,
        double relativeTolerance = 1e-9)
    {
        var result = SolveMaximumTransmissionConductance(
            initialTransmissionConductance,
            referenceVentilationConductance,
            targetAnnualHeatingDemand,
            annualHeatingDemandAtTransmission,
            maxIterations,
            relativeTolerance,
            Math.Max(1e-10, relativeTolerance * Math.Max(1.0, Math.Abs(targetAnnualHeatingDemand))));
        if (!result.Converged)
            throw new InvalidOperationException("H 5050 Eq.(10) maximum-transmission iteration did not converge: " + result.FailureReason);
        return result.TransmissionConductanceWattsPerKelvin;
    }

    public static double NumericalParameter(double heatCapacityKilowattHoursPerKelvin, double conductanceWattsPerKelvin) =>
        1.0 + (conductanceWattsPerKelvin <= 0.0 ? 0.0 :
            (heatCapacityKilowattHoursPerKelvin * 1000.0 / conductanceWattsPerKelvin) / 15.0);

    /// <summary>H 5050 utilization-factor branch used in the reference/allowable monthly balance.</summary>
    public static double UtilizationFactor(double gamma, double a)
    {
        if (gamma <= 0.0) return 1.0;
        if (Math.Abs(gamma - 1.0) <= 1e-12) return a / (a + 1.0);
        var numerator = 1.0 - Math.Pow(gamma, a);
        var denominator = 1.0 - Math.Pow(gamma, a + 1.0);
        return Math.Abs(denominator) <= 1e-12 ? a / (a + 1.0) : numerator / denominator;
    }

    public static double AllowableMonthlyUsefulHeating(double losses, double gainsIncludingRecoverable, double numericalParameter)
    {
        if (losses <= 0.0) return 0.0;
        if (gainsIncludingRecoverable <= 0.0) return losses;
        var gamma = gainsIncludingRecoverable / losses;
        if (gamma > 2.0) return 0.0;
        var eta = UtilizationFactor(gamma, numericalParameter);
        return Math.Max(0.0, losses - eta * gainsIncludingRecoverable);
    }

    public static H5050ConvertedMonthly Convert(
        MonthlyValues<EnergyKWh> energy,
        H5050ConversionFactorProfile profile)
    {
        var p = new double[12];
        var n = new double[12];
        var r = new double[12];
        var c = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var factors = profile[i];
            p[i] = energy[i] * factors.PrimaryTotal;
            n[i] = energy[i] * factors.PrimaryNonRenewable;
            r[i] = energy[i] * factors.PrimaryRenewable;
            c[i] = energy[i] * factors.CarbonDioxideEquivalentGramsPerKilowattHour / 1000.0;
        }
        return new(new(p), new(n), new(r), new(c));
    }

    public static H5050ConvertedMonthly Convert(MonthlyValues<EnergyKWh> energy, H5050ConversionFactors factors) =>
        Convert(energy, H5050ConversionFactorProfile.Constant(H5050EnergyCarrier.Electricity, factors));

    public static MonthlyValues<EnergyKWh> Sum(params MonthlyValues<EnergyKWh>[] vectors) =>
        new(Enumerable.Range(0, 12).Select(i => vectors.Sum(x => x[i])));
}

public sealed record H5050TransmissionIterationResult(
    bool Converged,
    double TransmissionConductanceWattsPerKelvin,
    double TargetAnnualHeatingDemand,
    double AchievedAnnualHeatingDemand,
    int Iterations,
    double AbsoluteDemandResidual,
    double RelativeDemandResidual,
    string? FailureReason)
{
    public static H5050TransmissionIterationResult Success(
        double lt, double target, double achieved, int iterations, double absoluteResidual, double relativeResidual) =>
        new(true, lt, target, achieved, iterations, absoluteResidual, relativeResidual, null);

    public static H5050TransmissionIterationResult Failed(
        double lt, double target, double achieved, int iterations, string reason)
    {
        var abs = double.IsFinite(achieved) ? Math.Abs(achieved - target) : double.PositiveInfinity;
        var rel = abs / Math.Max(Math.Abs(target), 1e-12);
        return new(false, lt, target, achieved, iterations, abs, rel, reason);
    }
}

public sealed record H5050ConvertedMonthly(
    MonthlyValues<EnergyKWh> PrimaryTotal,
    MonthlyValues<EnergyKWh> PrimaryNonRenewable,
    MonthlyValues<EnergyKWh> PrimaryRenewable,
    MonthlyValues<EnergyKWh> CarbonDioxideEquivalentKilograms);
