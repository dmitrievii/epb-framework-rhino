namespace IVANCALC.Eaw.Normative.At2025;

/// <summary>
/// Small independently testable equation-level oracles. These functions are not the production B 8110 pipeline;
/// they pin unambiguous scalar equations and numerical branches before the calculation kernels are introduced.
/// </summary>
public static class B8110EquationOracles
{
    public static double MonthlyMeanOutdoorTemperature(double aCelsius, double bKelvinPer100Metres, double elevationMetres)
    {
        RequireFinite(aCelsius, bKelvinPer100Metres, elevationMetres);
        return aCelsius + bKelvinPer100Metres * elevationMetres / 100.0;
    }

    public static double HorizontalGlobalIrradiation(double a2, double a1, double a0, double elevationMetres)
    {
        RequireFinite(a2, a1, a0, elevationMetres);
        return a2 * elevationMetres * elevationMetres + a1 * elevationMetres + a0;
    }

    public static double TransposedIrradiation(double horizontal, double transpositionFactor)
    {
        RequireFinite(horizontal, transpositionFactor);
        return horizontal * transpositionFactor;
    }

    public static double NormalOutdoorTemperature(double baseTemperatureCelsius, double elevationMetres, double minimumElevationMetres)
    {
        RequireFinite(baseTemperatureCelsius, elevationMetres, minimumElevationMetres);
        if (elevationMetres <= 1500.0)
            return baseTemperatureCelsius - 0.2 * (elevationMetres - minimumElevationMetres) / 100.0;
        if (minimumElevationMetres > 1500.0)
            return baseTemperatureCelsius - 0.5 * (elevationMetres - minimumElevationMetres) / 100.0;
        return baseTemperatureCelsius
            - 0.2 * (1500.0 - minimumElevationMetres) / 100.0
            - 0.5 * (elevationMetres - 1500.0) / 100.0;
    }

    /// <summary>Exact transcription of B 8110-5 equations (7) and (8), including their printed branch form.</summary>
    public static double NormalSummerOutdoorTemperature(double baseTemperatureCelsius, double elevationMetres, double minimumElevationMetres)
    {
        RequireFinite(baseTemperatureCelsius, elevationMetres, minimumElevationMetres);
        return elevationMetres <= 1500.0
            ? baseTemperatureCelsius - 0.5 * (elevationMetres - minimumElevationMetres) / 100.0
            : baseTemperatureCelsius - 0.5 * (elevationMetres - 1500.0) / 100.0;
    }

    public static double CharacteristicLength(double volumeCubicMetres, double envelopeAreaSquareMetres)
    {
        RequirePositive(volumeCubicMetres, nameof(volumeCubicMetres));
        RequirePositive(envelopeAreaSquareMetres, nameof(envelopeAreaSquareMetres));
        return volumeCubicMetres / envelopeAreaSquareMetres;
    }

    public static double TotalTransmissionCoefficient(double le, double lu, double lg, double lPsi, double lChi)
    {
        RequireFinite(le, lu, lg, lPsi, lChi);
        return le + lu + lg + lPsi + lChi;
    }

    public static double UnconditionedSpaceConductance(double liu, double lue, double lVue)
    {
        RequireFinite(liu, lue, lVue);
        var denominator = liu + lue + lVue;
        if (denominator <= 0.0) throw new ArgumentOutOfRangeException(nameof(denominator), "Conductance denominator must be positive.");
        return liu * (lue + lVue) / denominator;
    }

    public static double InfiltrationRate(double n50PerHour)
    {
        RequireFinite(n50PerHour);
        if (n50PerHour < 0.0) throw new ArgumentOutOfRangeException(nameof(n50PerHour));
        if (n50PerHour > 1.50) return 0.11;
        if (n50PerHour >= 0.60) return 0.07 * n50PerHour;
        return 0.04;
    }

    public static double CombinedHeatRecoveryEfficiency(double effectiveHeatRecovery, double earthHeatExchanger)
    {
        RequireFinite(effectiveHeatRecovery, earthHeatExchanger);
        return 1.0 - (1.0 - effectiveHeatRecovery) * (1.0 - earthHeatExchanger);
    }

    public static double MoistureCorrectedHeatRecovery(double eta5, double etaX)
    {
        RequireFinite(eta5, etaX);
        return Math.Min(1.0, eta5 + 0.16 * etaX);
    }

    public static double RoundDuctResistance(double outerDiameterMetres, double innerDiameterMetres, double conductivityWattsPerMetreKelvin)
    {
        RequirePositive(outerDiameterMetres, nameof(outerDiameterMetres));
        RequirePositive(innerDiameterMetres, nameof(innerDiameterMetres));
        RequirePositive(conductivityWattsPerMetreKelvin, nameof(conductivityWattsPerMetreKelvin));
        if (outerDiameterMetres <= innerDiameterMetres) throw new ArgumentOutOfRangeException(nameof(outerDiameterMetres));
        return Math.Log(outerDiameterMetres / innerDiameterMetres) / (2.0 * Math.PI * conductivityWattsPerMetreKelvin);
    }

    public static double RectangularDuctResistance(double insulationThicknessMetres, double conductivityWattsPerMetreKelvin, double heightMetres, double widthMetres)
    {
        if (insulationThicknessMetres < 0.0 || !double.IsFinite(insulationThicknessMetres)) throw new ArgumentOutOfRangeException(nameof(insulationThicknessMetres));
        RequirePositive(conductivityWattsPerMetreKelvin, nameof(conductivityWattsPerMetreKelvin));
        RequirePositive(heightMetres, nameof(heightMetres));
        RequirePositive(widthMetres, nameof(widthMetres));
        return insulationThicknessMetres / (conductivityWattsPerMetreKelvin * (2.0 * heightMetres + 2.0 * widthMetres + 8.0 * insulationThicknessMetres));
    }

    public static double CoolingCorrectionFactor(double timeConstantHours)
    {
        RequireFinite(timeConstantHours);
        if (timeConstantHours <= 90.0) return 1.4;
        if (timeConstantHours <= 130.0) return -0.01 * timeConstantHours + 2.3;
        return 1.0;
    }

    public static double HeatingUtilizationFactor(double gamma, double a, double heatingGains)
    {
        RequireFinite(gamma, a, heatingGains);
        if (gamma > 0.0 && Math.Abs(gamma - 1.0) > 1e-12)
            return (1.0 - Math.Pow(gamma, a)) / (1.0 - Math.Pow(gamma, a + 1.0));
        if (Math.Abs(gamma - 1.0) <= 1e-12)
            return a / (1.0 + a);
        if (gamma < 0.0 && heatingGains > 0.0)
            return 1.0 / gamma;
        if (gamma == 0.0 && heatingGains > 0.0)
            throw new InvalidOperationException("B 8110-6-1 equation (95) is undefined at gamma=0; see ANOM-005.");
        return 1.0;
    }

    public static double CoolingUtilizationFactor(double gamma, double a)
    {
        RequireFinite(gamma, a);
        if (gamma > 0.0 && Math.Abs(gamma - 1.0) > 1e-12)
            return (1.0 - Math.Pow(gamma, -a)) / (1.0 - Math.Pow(gamma, -(a + 1.0)));
        if (Math.Abs(gamma - 1.0) <= 1e-12)
            return a / (1.0 + a);
        return 1.0;
    }

    public static double SpecificPerArea(double annualKilowattHours, double areaSquareMetres)
    {
        RequireFinite(annualKilowattHours);
        RequirePositive(areaSquareMetres, nameof(areaSquareMetres));
        return annualKilowattHours / areaSquareMetres;
    }

    public static double SpecificNonResidentialHeating(double annualKilowattHours, double volumeCubicMetres)
    {
        RequireFinite(annualKilowattHours);
        RequirePositive(volumeCubicMetres, nameof(volumeCubicMetres));
        return annualKilowattHours / (volumeCubicMetres / 3.0);
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0) throw new ArgumentOutOfRangeException(name);
    }

    private static void RequireFinite(params double[] values)
    {
        if (values.Any(x => !double.IsFinite(x))) throw new ArgumentOutOfRangeException(nameof(values), "All values must be finite.");
    }
}
