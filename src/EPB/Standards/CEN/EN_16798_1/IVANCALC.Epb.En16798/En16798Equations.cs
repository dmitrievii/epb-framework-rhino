using IVANCALC.Epb.Core.Occupancy;

namespace IVANCALC.Epb.En16798;

public static class En16798Equations
{
    /// <summary>Formula (1), Clause 6.3.2.2: q_tot = n*q_p + A_R*q_B [l/s].</summary>
    public static double PerceivedAirQualityTotalVentilationLps(
        double numberOfPersons,
        double ventilationRatePerPersonLpsPerson,
        double floorAreaM2,
        double buildingEmissionRateLpsM2)
    {
        RequireNonNegative(numberOfPersons, nameof(numberOfPersons));
        RequireNonNegative(ventilationRatePerPersonLpsPerson, nameof(ventilationRatePerPersonLpsPerson));
        RequireNonNegative(floorAreaM2, nameof(floorAreaM2));
        RequireNonNegative(buildingEmissionRateLpsM2, nameof(buildingEmissionRateLpsM2));
        return numberOfPersons * ventilationRatePerPersonLpsPerson + floorAreaM2 * buildingEmissionRateLpsM2;
    }

    /// <summary>Formula (2), Clause 6.3.2.3: steady-state individual-substance dilution [m3/s].</summary>
    public static double SubstanceDilutionVentilationM3s(
        double generationRateUgS,
        double indoorGuidelineUgM3,
        double supplyConcentrationUgM3,
        double ventilationEffectiveness)
    {
        RequireNonNegative(generationRateUgS, nameof(generationRateUgS));
        RequireNonNegative(supplyConcentrationUgM3, nameof(supplyConcentrationUgM3));
        if (!double.IsFinite(indoorGuidelineUgM3))
            throw new ArgumentOutOfRangeException(nameof(indoorGuidelineUgM3));
        if (!double.IsFinite(ventilationEffectiveness) || ventilationEffectiveness <= 0d)
            throw new ArgumentOutOfRangeException(nameof(ventilationEffectiveness), "Ventilation effectiveness must be finite and > 0.");
        var delta = indoorGuidelineUgM3 - supplyConcentrationUgM3;
        if (delta <= 0d)
            throw new InvalidOperationException("Formula (2) requires indoor guideline concentration to be greater than supply concentration.");
        return generationRateUgS / (delta * ventilationEffectiveness);
    }

    /// <summary>Annex B Formula (B.1), equivalent generic form of Annex-A national-template Formula (A.1).</summary>
    public static double RunningMeanOutdoorTemperatureC(IReadOnlyList<double> PreviousDailyMeanTemperaturesC, double alpha = 0.8d)
    {
        if (PreviousDailyMeanTemperaturesC is null || PreviousDailyMeanTemperaturesC.Count == 0)
            throw new ArgumentException("At least one previous daily mean temperature is required.", nameof(PreviousDailyMeanTemperaturesC));
        if (!double.IsFinite(alpha) || alpha < 0d || alpha >= 1d)
            throw new ArgumentOutOfRangeException(nameof(alpha), "Alpha must satisfy 0 <= alpha < 1.");
        if (PreviousDailyMeanTemperaturesC.Any(x => !double.IsFinite(x)))
            throw new ArgumentOutOfRangeException(nameof(PreviousDailyMeanTemperaturesC), "Temperatures must be finite.");

        // General exponentially weighted form. With three previous days this is the printed Annex-B expression.
        var sum = 0d;
        var weight = 1d - alpha;
        for (var i = 0; i < PreviousDailyMeanTemperaturesC.Count; i++)
            sum += weight * Math.Pow(alpha, i) * PreviousDailyMeanTemperaturesC[i];
        return sum;
    }

    /// <summary>Annex B Formula (B.2), 7-day approximation.</summary>
    public static double ApproximateRunningMean7DayC(
        double thetaEd1C, double thetaEd2C, double thetaEd3C, double thetaEd4C,
        double thetaEd5C, double thetaEd6C, double thetaEd7C)
    {
        var values = new[] { thetaEd1C, thetaEd2C, thetaEd3C, thetaEd4C, thetaEd5C, thetaEd6C, thetaEd7C };
        if (values.Any(x => !double.IsFinite(x)))
            throw new ArgumentOutOfRangeException(nameof(thetaEd1C), "All temperatures must be finite.");
        return (thetaEd1C + 0.8d * thetaEd2C + 0.6d * thetaEd3C + 0.5d * thetaEd4C + 0.4d * thetaEd5C + 0.3d * thetaEd6C + 0.2d * thetaEd7C) / 3.8d;
    }

    /// <summary>Annex B Formula (B.3): optimal adaptive operative temperature.</summary>
    public static double OptimalOperativeTemperatureC(double runningMeanOutdoorTemperatureC)
    {
        if (!double.IsFinite(runningMeanOutdoorTemperatureC))
            throw new ArgumentOutOfRangeException(nameof(runningMeanOutdoorTemperatureC));
        return 0.33d * runningMeanOutdoorTemperatureC + 18.8d;
    }

    /// <summary>Figure B.1 default adaptive category bands. Limits apply only for 10 &lt; theta_rm &lt; 30 C.</summary>
    public static En16798AdaptiveTemperatureResult AdaptiveTemperatureLimits(
        double runningMeanOutdoorTemperatureC,
        EpbIndoorEnvironmentCategory category)
    {
        var optimal = OptimalOperativeTemperatureC(runningMeanOutdoorTemperatureC);
        if (!(runningMeanOutdoorTemperatureC > 10d && runningMeanOutdoorTemperatureC < 30d))
            return new(runningMeanOutdoorTemperatureC, optimal, category, null, null,
                En16798AdaptiveApplicabilityStatus.OutsideRunningMeanRange,
                En16798Standard.AnnexB("Figure B.1", "Default adaptive limits only apply for 10 < theta_rm < 30 C."));

        var offsets = category switch
        {
            EpbIndoorEnvironmentCategory.I => (Lower: -3d, Upper: 2d),
            EpbIndoorEnvironmentCategory.II => (Lower: -4d, Upper: 3d),
            EpbIndoorEnvironmentCategory.III => (Lower: -5d, Upper: 4d),
            EpbIndoorEnvironmentCategory.IV => throw new InvalidOperationException("Figure B.1 defines adaptive limits for Categories I-III only."),
            _ => throw new ArgumentOutOfRangeException(nameof(category)),
        };
        return new(runningMeanOutdoorTemperatureC, optimal, category, optimal + offsets.Lower, optimal + offsets.Upper,
            En16798AdaptiveApplicabilityStatus.Applicable,
            En16798Standard.AnnexB("Figure B.1"));
    }

    /// <summary>Annex B procedure: higher result of predefined per-person and per-area design rates.</summary>
    public static double PredefinedDesignVentilationLps(
        double numberOfPersons, double ratePerPersonLpsPerson, double floorAreaM2, double ratePerAreaLpsM2)
    {
        RequireNonNegative(numberOfPersons, nameof(numberOfPersons));
        RequireNonNegative(ratePerPersonLpsPerson, nameof(ratePerPersonLpsPerson));
        RequireNonNegative(floorAreaM2, nameof(floorAreaM2));
        RequireNonNegative(ratePerAreaLpsM2, nameof(ratePerAreaLpsM2));
        return Math.Max(numberOfPersons * ratePerPersonLpsPerson, floorAreaM2 * ratePerAreaLpsM2);
    }

    /// <summary>Annex B residential extract procedure: q = base room rate * category multiplier.</summary>
    public static double ResidentialExtractAirflowByCategoryLps(double baseExtractAirflowLps, double categoryMultiplier)
    {
        RequireNonNegative(baseExtractAirflowLps, nameof(baseExtractAirflowLps));
        RequireNonNegative(categoryMultiplier, nameof(categoryMultiplier));
        return baseExtractAirflowLps * categoryMultiplier;
    }

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0d)
            throw new ArgumentOutOfRangeException(name, value, "Value must be finite and non-negative.");
    }
}
