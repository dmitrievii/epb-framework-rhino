using System;

namespace Ivancalc.Epb.Iso7730;

/// <summary>Direct transliteration of standard_core/equations.py from frozen Python v1.0.
/// Python's Annex D algorithm uses 273.0 in the PMV clothing-temperature iterations:
/// preserve this constant for numerical parity; it is intentionally not shared with MRT Kelvin conversion.</summary>
public static class Iso7730Calculator
{
    public const string StandardEdition = "ISO 7730:2025";
    public const double MetToWM2 = 58.15;
    public const double CloToM2KW = 0.155;

    internal static void Finite(string parameter, params double[] values)
    {
        foreach (var v in values)
            if (!double.IsFinite(v)) throw new ArgumentOutOfRangeException(parameter, "Input must be finite.");
    }
    internal static void Require(bool predicate, string argument, string description)
    {
        if (!predicate) throw new ArgumentOutOfRangeException(argument, description);
    }

    public static double MetabolicMetToWM2(double met)
    {
        Finite(nameof(met), met);
        Require(met >= 0, nameof(met), "Metabolic rate must be non-negative.");
        return met * MetToWM2;
    }
    public static double ClothingCloToM2KW(double clo)
    {
        Finite(nameof(clo), clo);
        Require(clo >= 0, nameof(clo), "Clothing insulation must be non-negative.");
        return clo * CloToM2KW;
    }
    public static double SaturatedVapourPressureKPa(double airTemperatureC)
    {
        Finite(nameof(airTemperatureC), airTemperatureC);
        Require(airTemperatureC > -235.0, nameof(airTemperatureC), "Outside numerical domain.");
        return Math.Exp(16.6536 - 4030.183 / (airTemperatureC + 235.0));
    }
    public static double WaterVapourPressureFromRelativeHumidity(double airTemperatureC, double rhPercent)
    {
        Finite(nameof(rhPercent), rhPercent);
        Require(rhPercent >= 0 && rhPercent <= 100, nameof(rhPercent), "Relative humidity outside 0–100 %.");
        return rhPercent * 10.0 * SaturatedVapourPressureKPa(airTemperatureC);
    }
    public static double ClothingAreaFactor(double insulationM2KW)
    {
        Finite(nameof(insulationM2KW), insulationM2KW);
        Require(insulationM2KW >= 0, nameof(insulationM2KW), "Insulation must be non-negative.");
        return insulationM2KW <= 0.078 ? 1.0 + 1.29 * insulationM2KW : 1.05 + 0.645 * insulationM2KW;
    }
    public static double ConvectiveHeatTransferCoefficient(double clothingTemperatureC, double airTemperatureC, double relativeAirVelocityMS)
    {
        Finite(nameof(relativeAirVelocityMS), clothingTemperatureC, airTemperatureC, relativeAirVelocityMS);
        Require(relativeAirVelocityMS >= 0, nameof(relativeAirVelocityMS), "Relative air velocity must be non-negative.");
        return Math.Max(2.38 * Math.Pow(Math.Abs(clothingTemperatureC - airTemperatureC), 0.25), 12.1 * Math.Sqrt(relativeAirVelocityMS));
    }
    public static ClothingSurfaceTemperatureResult SolveClothingSurfaceTemperature(
        double metabolicRateWM2, double externalWorkWM2, double clothingInsulationM2KW,
        double airTemperatureC, double meanRadiantTemperatureC, double relativeAirVelocityMS,
        int maxIterations = 150, double tolerance = 0.00015)
    {
        Finite(nameof(metabolicRateWM2), metabolicRateWM2, externalWorkWM2, clothingInsulationM2KW,
            airTemperatureC, meanRadiantTemperatureC, relativeAirVelocityMS, tolerance);
        Require(metabolicRateWM2 >= 0, nameof(metabolicRateWM2), "Non-negative required.");
        Require(externalWorkWM2 >= 0 && externalWorkWM2 <= metabolicRateWM2, nameof(externalWorkWM2), "Work outside valid range.");
        Require(clothingInsulationM2KW >= 0, nameof(clothingInsulationM2KW), "Non-negative required.");
        Require(relativeAirVelocityMS >= 0, nameof(relativeAirVelocityMS), "Non-negative required.");
        Require(maxIterations > 0, nameof(maxIterations), "Positive iteration limit required.");
        Require(tolerance > 0, nameof(tolerance), "Positive tolerance required.");

        double h = metabolicRateWM2 - externalWorkWM2;
        double fcl = ClothingAreaFactor(clothingInsulationM2KW);
        double forcedHc = 12.1 * Math.Sqrt(relativeAirVelocityMS);
        double taK = airTemperatureC + 273.0;
        double trK = meanRadiantTemperatureC + 273.0;
        double firstK = taK + (35.5 - airTemperatureC) / (3.5 * (6.45 * clothingInsulationM2KW + 0.1));
        double p1 = clothingInsulationM2KW * fcl;
        double p2 = p1 * 3.96;
        double p3 = p1 * 100.0;
        double p4 = p1 * taK;
        double p5 = 308.7 - 0.028 * h + p2 * Math.Pow(trK / 100.0, 4);
        double xn = firstK / 100.0;
        double xf = xn;
        for (int i = 1; i <= maxIterations; ++i)
        {
            xf = (xf + xn) / 2.0;
            double naturalHc = 2.38 * Math.Pow(Math.Abs(100.0 * xf - taK), 0.25);
            double hc = Math.Max(forcedHc, naturalHc);
            xn = (p5 + p4 * hc - p2 * Math.Pow(xf, 4)) / (100.0 + p3 * hc);
            if (Math.Abs(xn - xf) <= tolerance)
                return new ClothingSurfaceTemperatureResult(100.0 * xn - 273.0, hc, i, xn);
        }
        throw new InvalidOperationException("Clothing surface-temperature iteration did not converge.");
    }
    public static double PredictedPercentageDissatisfied(double pmv)
    {
        Finite(nameof(pmv), pmv);
        return 100.0 - 95.0 * Math.Exp(-0.03353 * Math.Pow(pmv, 4) - 0.2179 * Math.Pow(pmv, 2));
    }
    public static PmvResult CalculatePmv(double metabolicRateWM2, double externalWorkWM2, double clothingInsulationM2KW,
        double airTemperatureC, double meanRadiantTemperatureC, double relativeAirVelocityMS, double vapourPressurePa)
    {
        Finite(nameof(metabolicRateWM2), metabolicRateWM2, externalWorkWM2, clothingInsulationM2KW,
            airTemperatureC, meanRadiantTemperatureC, relativeAirVelocityMS, vapourPressurePa);
        Require(vapourPressurePa >= 0, nameof(vapourPressurePa), "Vapour pressure must be non-negative.");
        var surface = SolveClothingSurfaceTemperature(metabolicRateWM2, externalWorkWM2, clothingInsulationM2KW,
            airTemperatureC, meanRadiantTemperatureC, relativeAirVelocityMS);
        double fcl = ClothingAreaFactor(clothingInsulationM2KW);
        double internalHeat = metabolicRateWM2 - externalWorkWM2;
        double radiantK = meanRadiantTemperatureC + 273.0;
        double skinDiffusion = 3.05e-3 * (5733.0 - 6.99 * internalHeat - vapourPressurePa);
        double sweat = internalHeat > 58.15 ? 0.42 * (internalHeat - 58.15) : 0.0;
        double latentRespiration = 1.7e-5 * metabolicRateWM2 * (5867.0 - vapourPressurePa);
        double dryRespiration = 0.0014 * metabolicRateWM2 * (34.0 - airTemperatureC);
        double radiation = 3.96 * fcl * (Math.Pow(surface.Xn, 4) - Math.Pow(radiantK / 100.0, 4));
        double convection = fcl * surface.ConvectiveHeatTransferCoefficientWM2K * (surface.ClothingSurfaceTemperatureC - airTemperatureC);
        double sensation = 0.303 * Math.Exp(-0.036 * metabolicRateWM2) + 0.028;
        double pmv = sensation * (internalHeat - skinDiffusion - sweat - latentRespiration - dryRespiration - radiation - convection);
        return new PmvResult(pmv, PredictedPercentageDissatisfied(pmv), surface.ClothingSurfaceTemperatureC,
            surface.ConvectiveHeatTransferCoefficientWM2K, fcl, vapourPressurePa, surface.IterationCount);
    }
    public static PmvResult Calculate(PmvInput input, bool checkApplicability = true)
    {
        ArgumentNullException.ThrowIfNull(input);
        bool hasRh = input.RelativeHumidityPercent.HasValue, hasPa = input.WaterVapourPressurePa.HasValue;
        if (hasRh == hasPa) throw new ArgumentException("Provide exactly one of RH (%) or vapour pressure (Pa).", nameof(input));
        Finite(nameof(input), input.AirTemperatureC, input.MeanRadiantTemperatureC, input.RelativeAirVelocityMS,
            input.MetabolicRateMet, input.ClothingInsulationClo, input.ExternalWorkMet);
        if (hasRh) Finite(nameof(input.RelativeHumidityPercent), input.RelativeHumidityPercent!.Value);
        if (hasPa) Finite(nameof(input.WaterVapourPressurePa), input.WaterVapourPressurePa!.Value);
        double pressure = hasPa ? input.WaterVapourPressurePa!.Value :
            WaterVapourPressureFromRelativeHumidity(input.AirTemperatureC, input.RelativeHumidityPercent!.Value);
        if (checkApplicability) ValidateApplicability(input, pressure);
        return CalculatePmv(MetabolicMetToWM2(input.MetabolicRateMet), MetabolicMetToWM2(input.ExternalWorkMet),
            ClothingCloToM2KW(input.ClothingInsulationClo), input.AirTemperatureC,
            input.MeanRadiantTemperatureC, input.RelativeAirVelocityMS, pressure);
    }
    private static void ValidateApplicability(PmvInput input, double pressure)
    {
        Require(input.MetabolicRateMet >= 0.8 && input.MetabolicRateMet <= 4.0,
            nameof(input.MetabolicRateMet), "ISO 7730 PMV range 0.8–4 met.");
        Require(input.ClothingInsulationClo >= 0 && input.ClothingInsulationClo <= 2.0,
            nameof(input.ClothingInsulationClo), "ISO 7730 PMV range 0–2 clo.");
        Require(input.AirTemperatureC >= 10 && input.AirTemperatureC <= 30,
            nameof(input.AirTemperatureC), "ISO 7730 PMV air temperature range 10–30 C.");
        Require(input.MeanRadiantTemperatureC >= 10 && input.MeanRadiantTemperatureC <= 40,
            nameof(input.MeanRadiantTemperatureC), "ISO 7730 PMV MRT range 10–40 C.");
        Require(input.RelativeAirVelocityMS >= 0 && input.RelativeAirVelocityMS <= 1,
            nameof(input.RelativeAirVelocityMS), "ISO 7730 PMV relative air velocity range 0–1 m/s.");
        Require(pressure >= 0 && pressure <= 2700, nameof(input.WaterVapourPressurePa),
            "ISO 7730 PMV vapour pressure range 0–2700 Pa.");
        Require(input.ExternalWorkMet >= 0 && input.ExternalWorkMet <= input.MetabolicRateMet,
            nameof(input.ExternalWorkMet), "External work outside valid range.");
    }
    public static double DraughtRatePercent(double localAirTemperatureC, double localMeanAirVelocityMS,
        double localTurbulenceIntensityPercent, bool checkApplicability = true)
    {
        Finite(nameof(localAirTemperatureC), localAirTemperatureC, localMeanAirVelocityMS, localTurbulenceIntensityPercent);
        Require(localMeanAirVelocityMS >= 0, nameof(localMeanAirVelocityMS), "Non-negative velocity required.");
        Require(localTurbulenceIntensityPercent >= 0, nameof(localTurbulenceIntensityPercent), "Non-negative turbulence required.");
        if (checkApplicability)
        {
            Require(localAirTemperatureC >= 20 && localAirTemperatureC <= 26, nameof(localAirTemperatureC), "Clause 6.2: 20–26 C.");
            Require(localMeanAirVelocityMS < 0.5, nameof(localMeanAirVelocityMS), "Clause 6.2: velocity less than 0.5 m/s.");
            Require(localTurbulenceIntensityPercent >= 10 && localTurbulenceIntensityPercent <= 60,
                nameof(localTurbulenceIntensityPercent), "Clause 6.2: turbulence 10–60 %.");
        }
        double v = Math.Max(localMeanAirVelocityMS, 0.05);
        return Math.Min(100.0, (34.0 - localAirTemperatureC) * Math.Pow(v - 0.05, 0.62) * (0.37 * v * localTurbulenceIntensityPercent + 3.14));
    }
    public static double VerticalTemperatureDifferenceDissatisfiedPercent(double differenceC, bool checkApplicability = true)
    {
        Finite(nameof(differenceC), differenceC);
        Require(differenceC >= 0, nameof(differenceC), "Non-negative temperature difference required.");
        if (checkApplicability) Require(differenceC < 8.0, nameof(differenceC), "Clause 6.3: below 8 K.");
        return 100.0 / (1.0 + Math.Exp(5.76 - 0.856 * differenceC));
    }
    public static double FloorTemperatureDissatisfiedPercent(double floorTemperatureC)
    {
        Finite(nameof(floorTemperatureC), floorTemperatureC);
        return 100.0 - 94.0 * Math.Exp(-1.387 + 0.118 * floorTemperatureC - 0.0025 * floorTemperatureC * floorTemperatureC);
    }
    public static double RadiantAsymmetryDissatisfiedPercent(double radiantAsymmetryK, string asymmetryType, bool checkApplicability = true)
    {
        Finite(nameof(radiantAsymmetryK), radiantAsymmetryK);
        Require(radiantAsymmetryK >= 0, nameof(radiantAsymmetryK), "Non-negative radiant asymmetry required.");
        var row = Iso7730Tables.Get("radiant_asymmetry_table_3", asymmetryType);
        double maxDelta = row.GetProperty("maximum_delta_t_pr_k").GetDouble();
        if (checkApplicability) Require(radiantAsymmetryK < maxDelta, nameof(radiantAsymmetryK), $"Table 3 {asymmetryType}: below {maxDelta:g} K.");
        double k1 = row.GetProperty("k1").GetDouble(), k2 = row.GetProperty("k2").GetDouble(), k3 = row.GetProperty("k3").GetDouble();
        return 100.0 / (1.0 + Math.Exp(k1 - k2 * radiantAsymmetryK)) - k3;
    }
}
