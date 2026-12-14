using System;

namespace Ivancalc.Epb.Iso7730;

/// <summary>Informative Annex C clothing adjustment, directly ported from frozen Python implementation.</summary>
public static class DynamicClothing
{
    public static double EstimateWalkingSpeedFromMetabolicRate(double metabolicRateWM2)
    {
        Iso7730Calculator.Finite(nameof(metabolicRateWM2), metabolicRateWM2);
        Iso7730Calculator.Require(metabolicRateWM2 >= 0, nameof(metabolicRateWM2), "Non-negative rate required.");
        return Math.Min(Math.Max(0.0052 * (metabolicRateWM2 - 58.0), 0.0), 0.7);
    }
    private static double BoundedRelativeVelocity(double v)
    {
        Iso7730Calculator.Finite(nameof(v), v);
        Iso7730Calculator.Require(v >= 0, nameof(v), "Non-negative velocity required.");
        return Math.Min(v, 3.5);
    }
    private static double BoundedWalkingSpeed(double v)
    {
        Iso7730Calculator.Finite(nameof(v), v);
        Iso7730Calculator.Require(v >= 0, nameof(v), "Non-negative speed required.");
        return Math.Min(v, 1.2);
    }
    public static double ResultantTotalInsulationDressed(double totalStaticInsulationClo, double relativeAirVelocityMS,
        double walkingSpeedMS, bool checkApplicability = true)
    {
        Iso7730Calculator.Finite(nameof(totalStaticInsulationClo), totalStaticInsulationClo);
        Iso7730Calculator.Require(totalStaticInsulationClo >= 0, nameof(totalStaticInsulationClo), "Non-negative insulation required.");
        if (checkApplicability) Iso7730Calculator.Require(totalStaticInsulationClo > 1.2 && totalStaticInsulationClo < 2.0,
            nameof(totalStaticInsulationClo), "Annex C.1 applicability: 1.2 < I_T < 2.0 clo.");
        double v = BoundedRelativeVelocity(relativeAirVelocityMS), w = BoundedWalkingSpeed(walkingSpeedMS);
        double exponent = -0.281 * (v - 0.15) + 0.44 * Math.Pow(v - 0.15, 2)
            - 0.492 * w + 0.176 * Math.Pow(w, 2);
        return totalStaticInsulationClo * Math.Min(Math.Exp(exponent), 1.0);
    }
    public static double ResultantAirLayerInsulation(double staticAirLayerInsulationClo, double relativeAirVelocityMS,
        double walkingSpeedMS)
    {
        Iso7730Calculator.Finite(nameof(staticAirLayerInsulationClo), staticAirLayerInsulationClo);
        Iso7730Calculator.Require(staticAirLayerInsulationClo >= 0, nameof(staticAirLayerInsulationClo), "Non-negative insulation required.");
        double v = BoundedRelativeVelocity(relativeAirVelocityMS), w = BoundedWalkingSpeed(walkingSpeedMS);
        double exponent = -0.533 * (v - 0.15) + 0.069 * Math.Pow(v - 0.15, 2)
            - 0.462 * w + 0.201 * Math.Pow(w, 2);
        return staticAirLayerInsulationClo * Math.Min(Math.Exp(exponent), 1.0);
    }
    public static double ResultantDynamicClothingInsulation(double resultantTotalInsulationClo,
        double resultantAirLayerInsulationClo, double clothingAreaFactor)
    {
        Iso7730Calculator.Finite(nameof(resultantTotalInsulationClo), resultantTotalInsulationClo,
            resultantAirLayerInsulationClo, clothingAreaFactor);
        Iso7730Calculator.Require(resultantAirLayerInsulationClo >= 0, nameof(resultantAirLayerInsulationClo), "Non-negative insulation required.");
        Iso7730Calculator.Require(clothingAreaFactor > 0, nameof(clothingAreaFactor), "Positive area factor required.");
        return resultantTotalInsulationClo - resultantAirLayerInsulationClo / clothingAreaFactor;
    }
    public static double LowClothingInsulationInterpolationRatio(double clothingInsulationClo,
        double resultantTotalInsulationNudeClo, double resultantTotalInsulationDressedClo, bool checkApplicability = true)
    {
        Iso7730Calculator.Finite(nameof(clothingInsulationClo), clothingInsulationClo,
            resultantTotalInsulationNudeClo, resultantTotalInsulationDressedClo);
        Iso7730Calculator.Require(clothingInsulationClo >= 0, nameof(clothingInsulationClo), "Non-negative required.");
        Iso7730Calculator.Require(resultantTotalInsulationNudeClo >= 0 && resultantTotalInsulationDressedClo >= 0,
            nameof(resultantTotalInsulationNudeClo), "Non-negative branch values required.");
        if (checkApplicability) Iso7730Calculator.Require(clothingInsulationClo <= 0.6, nameof(clothingInsulationClo),
            "Annex C.4 applicability: 0–0.6 clo.");
        return ((0.6 - clothingInsulationClo) * resultantTotalInsulationNudeClo
            + clothingInsulationClo * resultantTotalInsulationDressedClo) / 0.6;
    }
    public static DynamicClothingCorrectionResult Calculate(double clothingInsulationClo,
        double totalStaticInsulationClo, double staticAirLayerInsulationClo, double clothingAreaFactor,
        double relativeAirVelocityMS, double walkingSpeedMS, bool checkApplicability = true)
    {
        Iso7730Calculator.Finite(nameof(clothingInsulationClo), clothingInsulationClo);
        Iso7730Calculator.Require(clothingInsulationClo >= 0, nameof(clothingInsulationClo), "Non-negative required.");
        double v = BoundedRelativeVelocity(relativeAirVelocityMS), w = BoundedWalkingSpeed(walkingSpeedMS);
        double dressed = ResultantTotalInsulationDressed(totalStaticInsulationClo, v, w,
            checkApplicability && clothingInsulationClo > 0.6);
        double airLayer = ResultantAirLayerInsulation(staticAirLayerInsulationClo, v, w);
        bool low = clothingInsulationClo <= 0.6;
        double total = low ? LowClothingInsulationInterpolationRatio(clothingInsulationClo, airLayer, dressed, checkApplicability) : dressed;
        double dynamic = ResultantDynamicClothingInsulation(total, airLayer, clothingAreaFactor);
        return new DynamicClothingCorrectionResult(v, w, dressed, airLayer, dynamic, low ? "low_clothing_interpolation" : "dressed");
    }
}
