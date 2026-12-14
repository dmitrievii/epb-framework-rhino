namespace IVANCALC.Epb.Iso13789;

public static class Iso13789Equations
{
    private static double NonNegative(double v, string name)
    {
        if (!double.IsFinite(v) || v < 0.0) throw new ArgumentOutOfRangeException(name, v, "Value must be finite and >= 0.");
        return v;
    }

    /// <summary>Formula (1): Htr = Hd + Hg + Hu + Ha.</summary>
    public static double Eq1TransmissionHeatTransferCoefficient(double hd, double hg, double hu, double ha)
        => NonNegative(hd, nameof(hd)) + NonNegative(hg, nameof(hg)) + NonNegative(hu, nameof(hu)) + (double.IsFinite(ha) ? ha : throw new ArgumentOutOfRangeException(nameof(ha)));

    /// <summary>Formula (2): Umn = Htr / ΣAi; Htr here excludes Ha.</summary>
    public static double Eq2MeanThermalTransmittance(double htrExcludingAdjacent, IEnumerable<double> envelopeAreas)
    {
        NonNegative(htrExcludingAdjacent, nameof(htrExcludingAdjacent));
        ArgumentNullException.ThrowIfNull(envelopeAreas);
        var area = envelopeAreas.Sum(x => NonNegative(x, nameof(envelopeAreas)));
        if (!(area > 0.0)) throw new ArgumentOutOfRangeException(nameof(envelopeAreas), "Thermal-envelope area must be > 0 m².");
        return htrExcludingAdjacent / area;
    }

    /// <summary>Formula (3): Hd = Σ(AU) + Σ(lΨ) + Σχ.</summary>
    public static double Eq3DirectTransmissionHeatTransferCoefficient(
        IEnumerable<(double AreaSquareMetres, double UValueWattsPerSquareMetreKelvin)> elements,
        IEnumerable<(double LengthMetres, double PsiWattsPerMetreKelvin)> linearBridges,
        IEnumerable<double>? pointTransmittancesWattsPerKelvin = null)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(linearBridges);
        var h = elements.Sum(x => NonNegative(x.AreaSquareMetres, nameof(elements)) * NonNegative(x.UValueWattsPerSquareMetreKelvin, nameof(elements)));
        h += linearBridges.Sum(x => NonNegative(x.LengthMetres, nameof(linearBridges)) * NonNegative(x.PsiWattsPerMetreKelvin, nameof(linearBridges)));
        if (pointTransmittancesWattsPerKelvin is not null) h += pointTransmittancesWattsPerKelvin.Sum(x => NonNegative(x, nameof(pointTransmittancesWattsPerKelvin)));
        return h;
    }

    /// <summary>Formula (4): bm = Hg;an;m / Hg.</summary>
    public static double Eq4MonthlyGroundAdjustmentFactor(double monthlyGroundCoefficient, double annualAverageGroundCoefficient)
    {
        NonNegative(monthlyGroundCoefficient, nameof(monthlyGroundCoefficient));
        if (!(annualAverageGroundCoefficient > 0.0) || !double.IsFinite(annualAverageGroundCoefficient)) throw new ArgumentOutOfRangeException(nameof(annualAverageGroundCoefficient));
        return monthlyGroundCoefficient / annualAverageGroundCoefficient;
    }

    /// <summary>Formula (5): Hu = Hiu*b, b = Hue/(Hiu+Hue).</summary>
    public static (double Hu, double B) Eq5UnconditionedSpaceHeatTransferCoefficient(double hiu, double hue)
    {
        NonNegative(hiu, nameof(hiu)); NonNegative(hue, nameof(hue));
        var sum = hiu + hue;
        if (!(sum > 0.0)) throw new InvalidOperationException("Formula (5) requires Hiu + Hue > 0.");
        var b = hue / sum;
        return (hiu * b, b);
    }

    /// <summary>Formula (6): Hiu = Htr;iu + Hve;iu and Hue = Htr;ue + Hve;ue.</summary>
    public static (double Hiu, double Hue) Eq6SpaceCouplingCoefficients(double htrIu, double hveIu, double htrUe, double hveUe)
        => (NonNegative(htrIu, nameof(htrIu)) + NonNegative(hveIu, nameof(hveIu)), NonNegative(htrUe, nameof(htrUe)) + NonNegative(hveUe, nameof(hveUe)));

    /// <summary>Formula (7): ventilation components for unconditioned-space paths. q is in m³/h and volumetric heat capacity in Wh/(m³·K).</summary>
    public static (double HveIu, double HveUe) Eq7UnconditionedVentilationCoefficients(double volumetricHeatCapacityWhPerCubicMetreKelvin, double qIuCubicMetresPerHour, double qUeCubicMetresPerHour)
    {
        if (!(volumetricHeatCapacityWhPerCubicMetreKelvin > 0.0) || !double.IsFinite(volumetricHeatCapacityWhPerCubicMetreKelvin)) throw new ArgumentOutOfRangeException(nameof(volumetricHeatCapacityWhPerCubicMetreKelvin));
        return (volumetricHeatCapacityWhPerCubicMetreKelvin * NonNegative(qIuCubicMetresPerHour, nameof(qIuCubicMetresPerHour)), volumetricHeatCapacityWhPerCubicMetreKelvin * NonNegative(qUeCubicMetresPerHour, nameof(qUeCubicMetresPerHour)));
    }

    /// <summary>Formula (8): Ha = b*Hia.</summary>
    public static double Eq8AdjacentBuildingHeatTransferCoefficient(double adjustmentFactor, double directCoefficient)
    {
        if (!double.IsFinite(adjustmentFactor)) throw new ArgumentOutOfRangeException(nameof(adjustmentFactor));
        return adjustmentFactor * NonNegative(directCoefficient, nameof(directCoefficient));
    }

    /// <summary>Formula (9): b = (θint - θa)/(θint - θe).</summary>
    public static double Eq9AdjacentBuildingAdjustmentFactor(double thetaInternal, double thetaAdjacent, double thetaExternal)
    {
        foreach (var x in new[] { thetaInternal, thetaAdjacent, thetaExternal }) if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(thetaInternal));
        var den = thetaInternal - thetaExternal;
        if (Math.Abs(den) < 1e-12) throw new InvalidOperationException("Formula (9) is undefined when θint = θe.");
        return (thetaInternal - thetaAdjacent) / den;
    }

    /// <summary>Formula (10), q in m³/h branch: Hve = ρcp*q, using volumetric heat capacity in Wh/(m³·K).</summary>
    public static double Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour(double qvCubicMetresPerHour, double volumetricHeatCapacityWhPerCubicMetreKelvin = 0.33)
    {
        if (!(volumetricHeatCapacityWhPerCubicMetreKelvin > 0.0) || !double.IsFinite(volumetricHeatCapacityWhPerCubicMetreKelvin)) throw new ArgumentOutOfRangeException(nameof(volumetricHeatCapacityWhPerCubicMetreKelvin));
        return NonNegative(qvCubicMetresPerHour, nameof(qvCubicMetresPerHour)) * volumetricHeatCapacityWhPerCubicMetreKelvin;
    }

    /// <summary>Formula (10), q in m³/s branch: Hve = ρcp*q, using volumetric heat capacity in J/(m³·K).</summary>
    public static double Eq10VentilationHeatTransferCoefficientFromCubicMetresPerSecond(double qvCubicMetresPerSecond, double volumetricHeatCapacityJoulesPerCubicMetreKelvin = 1200.0)
    {
        if (!(volumetricHeatCapacityJoulesPerCubicMetreKelvin > 0.0) || !double.IsFinite(volumetricHeatCapacityJoulesPerCubicMetreKelvin)) throw new ArgumentOutOfRangeException(nameof(volumetricHeatCapacityJoulesPerCubicMetreKelvin));
        return NonNegative(qvCubicMetresPerSecond, nameof(qvCubicMetresPerSecond)) * volumetricHeatCapacityJoulesPerCubicMetreKelvin;
    }

    /// <summary>Formula (11): conventional qiu = 0.</summary>
    public static double Eq11ConventionalConditionedToUnconditionedAirflow() => 0.0;

    /// <summary>Formula (12): que = Vu*nue.</summary>
    public static double Eq12UnconditionedToExteriorAirflow(double volumeCubicMetres, double airChangeRatePerHour)
        => NonNegative(volumeCubicMetres, nameof(volumeCubicMetres)) * NonNegative(airChangeRatePerHour, nameof(airChangeRatePerHour));

    /// <summary>Formula (13), n50 branch: n = n50/20.</summary>
    public static double Eq13EstimatedAirChangeRateFromN50(double n50PerHour) => NonNegative(n50PerHour, nameof(n50PerHour)) / 20.0;

    /// <summary>Formula (13), equivalent-leakage-area branch: n = Al/(10*Vu), with Al in cm² and Vu in m³.</summary>
    public static double Eq13EstimatedAirChangeRateFromLeakageArea(double leakageAreaSquareCentimetres, double volumeCubicMetres)
    {
        NonNegative(leakageAreaSquareCentimetres, nameof(leakageAreaSquareCentimetres));
        if (!(volumeCubicMetres > 0.0) || !double.IsFinite(volumeCubicMetres)) throw new ArgumentOutOfRangeException(nameof(volumeCubicMetres));
        return leakageAreaSquareCentimetres / (10.0 * volumeCubicMetres);
    }

    /// <summary>Annex C Formula (C.1): steady-state unconditioned-space temperature.</summary>
    public static double C1UnconditionedSpaceTemperature(double generatedHeatFlowWatts, double thetaInternal, double hiu, double thetaExternal, double hue)
    {
        NonNegative(generatedHeatFlowWatts, nameof(generatedHeatFlowWatts)); NonNegative(hiu, nameof(hiu)); NonNegative(hue, nameof(hue));
        if (!double.IsFinite(thetaInternal) || !double.IsFinite(thetaExternal)) throw new ArgumentOutOfRangeException(nameof(thetaInternal));
        var den = hiu + hue;
        if (!(den > 0.0)) throw new InvalidOperationException("Annex C Formula (C.1) requires Hiu + Hue > 0.");
        return (generatedHeatFlowWatts + hiu * thetaInternal + hue * thetaExternal) / den;
    }

    /// <summary>Annex B Table B.6 informative default allowance: Htb = 0.1 W/(m²·K) × exposed envelope area.</summary>
    public static double AnnexB6DefaultThermalBridgeAllowance(double totalExposedEnvelopeAreaSquareMetres, double allowanceWattsPerSquareMetreKelvin = 0.1)
        => NonNegative(totalExposedEnvelopeAreaSquareMetres, nameof(totalExposedEnvelopeAreaSquareMetres)) * NonNegative(allowanceWattsPerSquareMetreKelvin, nameof(allowanceWattsPerSquareMetreKelvin));
}
