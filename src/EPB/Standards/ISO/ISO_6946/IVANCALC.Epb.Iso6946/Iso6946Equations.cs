using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso6946;

/// <summary>Auditable scalar equation kernel for EN ISO 6946:2017, corrected version 2021-12.</summary>
public static class Iso6946Equations
{
    // Main body Eq. (1) to Eq. (12)
    public static double Eq1UValue(double totalResistance)
    {
        RequirePositive(totalResistance, nameof(totalResistance));
        return 1.0 / totalResistance;
    }

    public static double Eq2ComponentResistance(double uValue, double rSi, double rSe)
    {
        RequirePositive(uValue, nameof(uValue));
        RequireNonNegative(rSi, nameof(rSi));
        RequireNonNegative(rSe, nameof(rSe));
        var result = 1.0 / uValue - rSi - rSe;
        if (result < -1e-12) throw new ArgumentOutOfRangeException(nameof(uValue), "Equation (2) gives a negative component resistance for the supplied U/Rsi/Rse combination.");
        return Math.Max(0.0, result);
    }

    public static double Eq3LayerResistance(double thicknessMetres, double designConductivity)
    {
        RequirePositive(thicknessMetres, nameof(thicknessMetres));
        RequirePositive(designConductivity, nameof(designConductivity));
        return thicknessMetres / designConductivity;
    }

    public static double Eq4TotalResistance(double rSi, IEnumerable<double> layerResistances, double rSe)
    {
        RequireNonNegative(rSi, nameof(rSi));
        RequireNonNegative(rSe, nameof(rSe));
        ArgumentNullException.ThrowIfNull(layerResistances);
        var layers = layerResistances.ToArray();
        if (layers.Length == 0) throw new ArgumentException("At least one layer resistance is required.", nameof(layerResistances));
        foreach (var r in layers) RequireNonNegative(r, nameof(layerResistances));
        var result = rSi + layers.Sum() + rSe;
        RequirePositive(result, nameof(result));
        return result;
    }

    public static double Eq5InhomogeneousMean(double upper, double lower)
    {
        RequirePositive(upper, nameof(upper));
        RequirePositive(lower, nameof(lower));
        if (upper + 1e-12 < lower) throw new ArgumentException("Rtot,upper must be >= Rtot,lower.");
        return (upper + lower) / 2.0;
    }

    public static double Eq6UpperLimit(IReadOnlyList<double> areaFractions, IReadOnlyList<double> sectionTotalResistances)
    {
        ValidateFractionsAndValues(areaFractions, sectionTotalResistances, requirePositiveValues: true);
        var reciprocal = 0.0;
        for (var i = 0; i < areaFractions.Count; i++) reciprocal += areaFractions[i] / sectionTotalResistances[i];
        RequirePositive(reciprocal, nameof(reciprocal));
        return 1.0 / reciprocal;
    }

    public static double Eq7EquivalentLayerResistance(IReadOnlyList<double> areaFractions, IReadOnlyList<double> pathResistances)
    {
        ValidateFractionsAndValues(areaFractions, pathResistances, requirePositiveValues: true);
        var reciprocal = 0.0;
        for (var i = 0; i < areaFractions.Count; i++) reciprocal += areaFractions[i] / pathResistances[i];
        RequirePositive(reciprocal, nameof(reciprocal));
        return 1.0 / reciprocal;
    }

    public static double Eq8EquivalentResistance(double thicknessMetres, double equivalentConductivity) =>
        Eq3LayerResistance(thicknessMetres, equivalentConductivity);

    public static double Eq9EquivalentConductivity(IReadOnlyList<double> areaFractions, IReadOnlyList<double> conductivities)
    {
        ValidateFractionsAndValues(areaFractions, conductivities, requirePositiveValues: true);
        var result = 0.0;
        for (var i = 0; i < areaFractions.Count; i++) result += areaFractions[i] * conductivities[i];
        RequirePositive(result, nameof(result));
        return result;
    }

    public static double Eq10MaximumRelativeErrorPercent(double upper, double lower, double total)
    {
        RequirePositive(upper, nameof(upper));
        RequirePositive(lower, nameof(lower));
        RequirePositive(total, nameof(total));
        if (upper + 1e-12 < lower) throw new ArgumentException("Rtot,upper must be >= Rtot,lower.");
        return (upper - lower) / (2.0 * total) * 100.0;
    }

    /// <summary>Corrected 2021-12 / Austrian 2023 issue: Ave is in mm².</summary>
    public static double Eq11SlightlyVentilated(double openingAreaSquareMillimetres, double rTotNonVentilated, double rTotVentilated)
    {
        RequireFinite(openingAreaSquareMillimetres, nameof(openingAreaSquareMillimetres));
        if (!(openingAreaSquareMillimetres > 500.0 && openingAreaSquareMillimetres < 1500.0))
            throw new ArgumentOutOfRangeException(nameof(openingAreaSquareMillimetres), openingAreaSquareMillimetres, "Equation (11) applies only for 500 < Ave < 1500 mm².");
        RequirePositive(rTotNonVentilated, nameof(rTotNonVentilated));
        RequirePositive(rTotVentilated, nameof(rTotVentilated));
        return ((1500.0 - openingAreaSquareMillimetres) / 1000.0) * rTotNonVentilated
             + ((openingAreaSquareMillimetres - 500.0) / 1000.0) * rTotVentilated;
    }

    public static double Eq12UnheatedSpaceResistance(
        double interiorAreaSquareMetres,
        IReadOnlyList<double> exteriorAreasSquareMetres,
        IReadOnlyList<double> exteriorUValues,
        double airChangeRatePerHour,
        double volumeCubicMetres)
    {
        RequirePositive(interiorAreaSquareMetres, nameof(interiorAreaSquareMetres));
        ArgumentNullException.ThrowIfNull(exteriorAreasSquareMetres);
        ArgumentNullException.ThrowIfNull(exteriorUValues);
        if (exteriorAreasSquareMetres.Count == 0 || exteriorAreasSquareMetres.Count != exteriorUValues.Count)
            throw new ArgumentException("Exterior area/U lists must be non-empty and have equal length.");
        RequireNonNegative(airChangeRatePerHour, nameof(airChangeRatePerHour));
        RequirePositive(volumeCubicMetres, nameof(volumeCubicMetres));
        var conductance = 0.0;
        for (var i = 0; i < exteriorAreasSquareMetres.Count; i++)
        {
            RequirePositive(exteriorAreasSquareMetres[i], nameof(exteriorAreasSquareMetres));
            RequirePositive(exteriorUValues[i], nameof(exteriorUValues));
            conductance += exteriorAreasSquareMetres[i] * exteriorUValues[i];
        }
        conductance += 0.33 * airChangeRatePerHour * volumeCubicMetres;
        RequirePositive(conductance, nameof(conductance));
        return interiorAreaSquareMetres / conductance;
    }

    // Annex C Eq. (C.1) to (C.7)
    public static double C1SurfaceResistance(double hC, double hR)
    {
        RequireNonNegative(hC, nameof(hC));
        RequireNonNegative(hR, nameof(hR));
        RequirePositive(hC + hR, "hC+hR");
        return 1.0 / (hC + hR);
    }

    public static double C2RadiativeCoefficient(double emissivity, double hR0)
    {
        RequireRange(emissivity, 0.0, 1.0, nameof(emissivity), lowerExclusive: true);
        RequirePositive(hR0, nameof(hR0));
        return emissivity * hR0;
    }

    public static double C3BlackBodyRadiativeCoefficient(double meanTemperatureKelvin, double sigma = Iso6946Tables.StefanBoltzmannConstant)
    {
        RequirePositive(meanTemperatureKelvin, nameof(meanTemperatureKelvin));
        RequirePositive(sigma, nameof(sigma));
        return 4.0 * sigma * Math.Pow(meanTemperatureKelvin, 3.0);
    }

    public static double C4InteriorConvectiveCoefficient(EpbHeatFlowDirection direction) => Iso6946Tables.InteriorConvectiveCoefficientTableC1(direction);
    public static double C5ExteriorConvectiveCoefficient() => 20.0;

    public static double C6ExteriorConvectiveCoefficientFromWind(double windSpeedMetresPerSecond)
    {
        RequireNonNegative(windSpeedMetresPerSecond, nameof(windSpeedMetresPerSecond));
        return 4.0 + 4.0 * windSpeedMetresPerSecond;
    }

    public static double C7ProjectedSurfaceResistance(double surfaceResistance, double projectedArea, double actualArea)
    {
        RequireNonNegative(surfaceResistance, nameof(surfaceResistance));
        RequireNonNegative(projectedArea, nameof(projectedArea));
        RequirePositive(actualArea, nameof(actualArea));
        if (projectedArea > actualArea + 1e-12) throw new ArgumentException("Projected area cannot exceed actual area.");
        return surfaceResistance * projectedArea / actualArea;
    }

    // Annex D Eq. (D.1) to (D.6)
    public static double D1AirspaceResistance(double hA, double hR) => C1SurfaceResistance(hA, hR);

    public static double D2InclinedAirspaceConvectiveCoefficient(double hA0, double hA90, double inclinationDegrees)
    {
        RequirePositive(hA0, nameof(hA0));
        RequirePositive(hA90, nameof(hA90));
        RequireRange(inclinationDegrees, 0.0, 90.0, nameof(inclinationDegrees));
        return hA90 + (hA90 - hA0) * ((inclinationDegrees - 90.0) / 90.0);
    }

    public static double D3AirspaceRadiativeCoefficient(double radiationExchangeFactor, double hR0)
    {
        RequireRange(radiationExchangeFactor, 0.0, 1.0, nameof(radiationExchangeFactor), lowerExclusive: true);
        RequirePositive(hR0, nameof(hR0));
        return radiationExchangeFactor * hR0;
    }

    public static double D4RadiationExchangeFactor(double emissivity1, double emissivity2)
    {
        RequireRange(emissivity1, 0.0, 1.0, nameof(emissivity1), lowerExclusive: true);
        RequireRange(emissivity2, 0.0, 1.0, nameof(emissivity2), lowerExclusive: true);
        return 1.0 / ((1.0 / emissivity1) + (1.0 / emissivity2) - 1.0);
    }

    public static double D5SmallAirVoidResistance(double hA, double hR) => D1AirspaceResistance(hA, hR);

    public static double D6SmallAirVoidRadiativeCoefficient(double hR0, double emissivity1, double emissivity2, double thicknessMetres, double widthMetres)
    {
        RequirePositive(hR0, nameof(hR0));
        RequireRange(emissivity1, 0.0, 1.0, nameof(emissivity1), lowerExclusive: true);
        RequireRange(emissivity2, 0.0, 1.0, nameof(emissivity2), lowerExclusive: true);
        RequirePositive(thicknessMetres, nameof(thicknessMetres));
        RequirePositive(widthMetres, nameof(widthMetres));
        var geometryDenominator = 1.0 + Math.Sqrt(1.0 + thicknessMetres * thicknessMetres / (widthMetres * widthMetres)) - thicknessMetres / widthMetres;
        var denominator = 1.0 / emissivity1 + 1.0 / emissivity2 - 2.0 + 2.0 / geometryDenominator;
        RequirePositive(denominator, nameof(denominator));
        return hR0 / denominator;
    }

    public static double TableD1ConvectiveCoefficient(double thicknessMetres, EpbHeatFlowDirection direction)
    {
        RequirePositive(thicknessMetres, nameof(thicknessMetres));
        var table = direction switch
        {
            EpbHeatFlowDirection.Horizontal => 1.25,
            EpbHeatFlowDirection.Upward => 1.95,
            EpbHeatFlowDirection.Downward => 0.12 * Math.Pow(thicknessMetres, -0.44),
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        return Math.Max(table, 0.025 / thicknessMetres);
    }

    public static double TableD2ConvectiveCoefficient(double thicknessMetres, double deltaTemperatureKelvin, EpbHeatFlowDirection direction)
    {
        RequirePositive(thicknessMetres, nameof(thicknessMetres));
        if (!(deltaTemperatureKelvin > 5.0) || !double.IsFinite(deltaTemperatureKelvin))
            throw new ArgumentOutOfRangeException(nameof(deltaTemperatureKelvin), deltaTemperatureKelvin, "Table D.2 applies only when ΔT > 5 K.");
        var table = direction switch
        {
            EpbHeatFlowDirection.Horizontal => 0.73 * Math.Pow(deltaTemperatureKelvin, 1.0 / 3.0),
            EpbHeatFlowDirection.Upward => 1.14 * Math.Pow(deltaTemperatureKelvin, 1.0 / 3.0),
            EpbHeatFlowDirection.Downward => 0.09 * Math.Pow(deltaTemperatureKelvin, 0.187) * Math.Pow(thicknessMetres, -0.44),
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        return Math.Max(table, 0.025 / thicknessMetres);
    }

    // Annex E Eq. (E.1) to (E.8)
    public static double E1TaperedRectangularU(double r0, double r2)
    {
        RequirePositive(r0, nameof(r0)); RequireNonNegative(r2, nameof(r2));
        return r2 == 0.0 ? 1.0 / r0 : Math.Log(1.0 + r2 / r0) / r2;
    }

    public static double E2TriangleThickestAtApexU(double r0, double r2)
    {
        RequirePositive(r0, nameof(r0)); RequireNonNegative(r2, nameof(r2));
        return r2 == 0.0 ? 1.0 / r0 : (2.0 / r2) * (((1.0 + r0 / r2) * Math.Log(1.0 + r2 / r0)) - 1.0);
    }

    public static double E3TriangleThinnestAtApexU(double r0, double r2)
    {
        RequirePositive(r0, nameof(r0)); RequireNonNegative(r2, nameof(r2));
        return r2 == 0.0 ? 1.0 / r0 : (2.0 / r2) * (1.0 - (r0 / r2) * Math.Log(1.0 + r2 / r0));
    }

    public static double E4TriangleThreeThicknessesU(double r0, double r1, double r2)
    {
        RequirePositive(r0, nameof(r0)); RequirePositive(r1, nameof(r1)); RequirePositive(r2, nameof(r2));
        if (!(r2 > r1)) throw new ArgumentException("Equation (E.4) requires R2 > R1.");
        var numerator = r0 * r1 * Math.Log(1.0 + r2 / r0)
                      - r0 * r2 * Math.Log(1.0 + r1 / r0)
                      + r1 * r2 * Math.Log((r0 + r2) / (r0 + r1));
        return 2.0 * numerator / (r1 * r2 * (r2 - r1));
    }

    public static double E5MeanTaperedLayerResistance(double meanThicknessMetres, double conductivity) => Eq3LayerResistanceAllowZero(meanThicknessMetres, conductivity);
    public static double E6MaximumTaperedLayerResistance(double maximumThicknessMetres, double conductivity) => Eq3LayerResistanceAllowZero(maximumThicknessMetres, conductivity);

    public static double E7AreaWeightedU(IReadOnlyList<double> uValues, IReadOnlyList<double> areas)
    {
        ArgumentNullException.ThrowIfNull(uValues); ArgumentNullException.ThrowIfNull(areas);
        if (uValues.Count == 0 || uValues.Count != areas.Count) throw new ArgumentException("U-value and area lists must be non-empty and equal length.");
        double weighted = 0, area = 0;
        for (var i = 0; i < uValues.Count; i++) { RequirePositive(uValues[i], nameof(uValues)); RequirePositive(areas[i], nameof(areas)); weighted += uValues[i] * areas[i]; area += areas[i]; }
        return weighted / area;
    }

    public static double E8TotalResistanceFromU(double uValue) => Eq1UValue(uValue); // algebraically 1/U

    // Annex F Eq. (F.1) to (F.6)
    public static double F1CorrectedU(double uValue, double deltaU)
    {
        RequireNonNegative(uValue, nameof(uValue)); RequireNonNegative(deltaU, nameof(deltaU));
        return uValue + deltaU;
    }

    public static double F2TotalCorrection(double deltaUG, double deltaUF, double deltaUR)
    {
        RequireNonNegative(deltaUG, nameof(deltaUG)); RequireNonNegative(deltaUF, nameof(deltaUF)); RequireNonNegative(deltaUR, nameof(deltaUR));
        return deltaUG + deltaUF + deltaUR;
    }

    public static double F3AirGapCorrection(double deltaUDoublePrime, double r1, double rTot)
    {
        RequireNonNegative(deltaUDoublePrime, nameof(deltaUDoublePrime)); RequireNonNegative(r1, nameof(r1)); RequirePositive(rTot, nameof(rTot));
        return deltaUDoublePrime * Math.Pow(r1 / rTot, 2.0);
    }

    public static double F4MechanicalFastenerDetailed(double fastenersPerSquareMetre, double pointThermalTransmittance)
    {
        RequireNonNegative(fastenersPerSquareMetre, nameof(fastenersPerSquareMetre)); RequireNonNegative(pointThermalTransmittance, nameof(pointThermalTransmittance));
        return fastenersPerSquareMetre * pointThermalTransmittance;
    }

    /// <summary>Corrected 2021-12 / Austrian 2023 issue: denominator is d0 (insulation thickness).</summary>
    public static double F5MechanicalFastenerApproximate(double alpha, double fastenerConductivity, double fastenerAreaSquareMetres, double fastenersPerSquareMetre, double d0InsulationThicknessMetres, double r1, double rTot)
    {
        RequireNonNegative(alpha, nameof(alpha)); RequirePositive(fastenerConductivity, nameof(fastenerConductivity)); RequireNonNegative(fastenerAreaSquareMetres, nameof(fastenerAreaSquareMetres));
        RequireNonNegative(fastenersPerSquareMetre, nameof(fastenersPerSquareMetre)); RequirePositive(d0InsulationThicknessMetres, nameof(d0InsulationThicknessMetres)); RequireNonNegative(r1, nameof(r1)); RequirePositive(rTot, nameof(rTot));
        return alpha * fastenerConductivity * fastenerAreaSquareMetres * fastenersPerSquareMetre / d0InsulationThicknessMetres * Math.Pow(r1 / rTot, 2.0);
    }

    public static double F6InvertedRoofRainwaterCorrection(double precipitationMillimetresPerDay, double drainageFactor, double rainHeatLossFactor, double r1, double rTot)
    {
        RequireNonNegative(precipitationMillimetresPerDay, nameof(precipitationMillimetresPerDay)); RequireNonNegative(drainageFactor, nameof(drainageFactor)); RequireNonNegative(rainHeatLossFactor, nameof(rainHeatLossFactor)); RequireNonNegative(r1, nameof(r1)); RequirePositive(rTot, nameof(rTot));
        return precipitationMillimetresPerDay * drainageFactor * rainHeatLossFactor * Math.Pow(r1 / rTot, 2.0);
    }

    /// <summary>ISO 6946 6.5.2/F.1 omission rule. Strictly less than 3%; exactly 3% is not below the threshold.</summary>
    public static bool CorrectionIsBelowThreePercent(double uValue, double deltaU)
    {
        RequirePositive(uValue, nameof(uValue)); RequireNonNegative(deltaU, nameof(deltaU));
        return deltaU < 0.03 * uValue;
    }

    public static double FullPenetrationFastenerAlpha() => 0.8;

    public static double RecessedFastenerAlpha(double d1PenetrationMetres, double d0InsulationThicknessMetres)
    {
        RequireNonNegative(d1PenetrationMetres, nameof(d1PenetrationMetres)); RequirePositive(d0InsulationThicknessMetres, nameof(d0InsulationThicknessMetres));
        if (d1PenetrationMetres > d0InsulationThicknessMetres + 1e-12) throw new ArgumentException("d1 cannot exceed d0 for recessed-fastener alpha.");
        return 0.8 * d1PenetrationMetres / d0InsulationThicknessMetres;
    }

    private static double Eq3LayerResistanceAllowZero(double thicknessMetres, double conductivity)
    {
        RequireNonNegative(thicknessMetres, nameof(thicknessMetres)); RequirePositive(conductivity, nameof(conductivity));
        return thicknessMetres / conductivity;
    }

    private static void ValidateFractionsAndValues(IReadOnlyList<double> fractions, IReadOnlyList<double> values, bool requirePositiveValues)
    {
        ArgumentNullException.ThrowIfNull(fractions); ArgumentNullException.ThrowIfNull(values);
        if (fractions.Count == 0 || fractions.Count != values.Count) throw new ArgumentException("Area fraction/value lists must be non-empty and equal length.");
        var sum = 0.0;
        for (var i = 0; i < fractions.Count; i++)
        {
            RequireNonNegative(fractions[i], nameof(fractions));
            if (requirePositiveValues) RequirePositive(values[i], nameof(values)); else RequireNonNegative(values[i], nameof(values));
            sum += fractions[i];
        }
        if (Math.Abs(sum - 1.0) > 1e-9) throw new ArgumentException($"Area fractions must sum to 1.0; received {sum:R}.");
    }

    internal static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
    }

    internal static void RequirePositive(double value, string name)
    {
        RequireFinite(value, name); if (!(value > 0.0)) throw new ArgumentOutOfRangeException(name, value, "Value must be > 0.");
    }

    internal static void RequireNonNegative(double value, string name)
    {
        RequireFinite(value, name); if (value < 0.0) throw new ArgumentOutOfRangeException(name, value, "Value must be >= 0.");
    }

    internal static void RequireRange(double value, double min, double max, string name, bool lowerExclusive = false)
    {
        RequireFinite(value, name);
        if ((lowerExclusive ? value <= min : value < min) || value > max) throw new ArgumentOutOfRangeException(name, value, $"Value must be {(lowerExclusive ? ">" : ">=")} {min} and <= {max}.");
    }
}
