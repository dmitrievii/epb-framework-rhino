using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>
/// Pure equation kernels for ÖNORM B 8110-5:2025. No interpolation, binning, or user-interface policy is hidden here.
/// </summary>
public static class B8110_5ClimateCalculator
{
    public static double MonthlyMeanOutdoorTemperatureCelsius(
        TemperatureRegressionDataset dataset,
        string climateRegionCode,
        double elevationMetres,
        Month month)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(climateRegionCode);
        EnsureFinite(elevationMetres, nameof(elevationMetres));
        var region = dataset.Regions.SingleOrDefault(x => x.Code == climateRegionCode)
            ?? throw new ArgumentOutOfRangeException(nameof(climateRegionCode), climateRegionCode, "Unknown climate region.");
        var band = region.ElevationBands.Single(x =>
            (!x.MinimumExclusiveMetres.HasValue || elevationMetres > x.MinimumExclusiveMetres.Value) &&
            (!x.MaximumInclusiveMetres.HasValue || elevationMetres <= x.MaximumInclusiveMetres.Value));
        var index = MonthIndex(month);
        return band.A[index] + band.B[index] * elevationMetres / 100.0;
    }

    public static double MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre(
        IrradiationRegressionDataset dataset,
        string climateRegionCode,
        double elevationMetres,
        Month month)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(climateRegionCode);
        EnsureFinite(elevationMetres, nameof(elevationMetres));
        var region = dataset.Regions.SingleOrDefault(x => x.Code == climateRegionCode)
            ?? throw new ArgumentOutOfRangeException(nameof(climateRegionCode), climateRegionCode, "Unknown climate region.");
        var index = MonthIndex(month);
        return region.A2[index] * elevationMetres * elevationMetres
            + region.A1[index] * elevationMetres
            + region.A0[index];
    }

    public static double DailyTemperatureAmplitudeKelvin(
        ClimateAmplitudeDataset dataset,
        string climateRegionCode,
        Month month)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(climateRegionCode);
        var region = dataset.Regions.SingleOrDefault(x => x.Code == climateRegionCode)
            ?? throw new ArgumentOutOfRangeException(nameof(climateRegionCode), climateRegionCode, "Unknown climate region.");
        return region.DailyAmplitudeKelvin[MonthIndex(month)];
    }

    public static double MonthlyTemperatureAmplitudeKelvin(
        ClimateAmplitudeDataset dataset,
        string climateRegionCode,
        Month month)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(climateRegionCode);
        var region = dataset.Regions.SingleOrDefault(x => x.Code == climateRegionCode)
            ?? throw new ArgumentOutOfRangeException(nameof(climateRegionCode), climateRegionCode, "Unknown climate region.");
        return region.MonthlyAmplitudeKelvin[MonthIndex(month)];
    }

    public static double NormalOutdoorTemperatureCelsius(LocationClimateRecord location, double elevationMetres)
    {
        ArgumentNullException.ThrowIfNull(location);
        EnsureElevationInLocation(location, elevationMetres);
        var baseValue = location.NormalOutdoorTemperatureAtMinimumElevationCelsius;
        var minimum = location.ElevationMinimumMetres;
        if (elevationMetres > 1500.0 && minimum > 1500.0)
            return baseValue - 0.5 * (elevationMetres - minimum) / 100.0;
        if (elevationMetres > 1500.0)
            return baseValue
                - 0.2 * (1500.0 - minimum) / 100.0
                - 0.5 * (elevationMetres - 1500.0) / 100.0;
        return baseValue - 0.2 * (elevationMetres - minimum) / 100.0;
    }

    /// <summary>
    /// Implements equations (7) and (8) exactly as printed. Equation (8)'s registered discontinuity is intentionally retained.
    /// </summary>
    public static double SummerOutdoorTemperatureCelsius(LocationClimateRecord location, double elevationMetres)
    {
        ArgumentNullException.ThrowIfNull(location);
        EnsureElevationInLocation(location, elevationMetres);
        var baseValue = location.SummerOutdoorTemperatureAtMinimumElevationCelsius;
        if (elevationMetres <= 1500.0)
            return baseValue - 0.5 * (elevationMetres - location.ElevationMinimumMetres) / 100.0;
        return baseValue - 0.5 * (elevationMetres - 1500.0) / 100.0;
    }

    public static int SelectTranspositionNominalElevationMetres(
        TranspositionFactorDataset dataset,
        double elevationMetres)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        EnsureFinite(elevationMetres, nameof(elevationMetres));
        return dataset.Bands.Single(x =>
            (!x.MinimumExclusiveMetres.HasValue || elevationMetres > x.MinimumExclusiveMetres.Value) &&
            (!x.MaximumInclusiveMetres.HasValue || elevationMetres <= x.MaximumInclusiveMetres.Value))
            .NominalElevationMetres;
    }

    public static double ExactTranspositionFactor(
        TranspositionFactorDataset dataset,
        double elevationMetres,
        Month month,
        double tiltDegrees,
        double absoluteAzimuthDegrees)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        EnsureFinite(tiltDegrees, nameof(tiltDegrees));
        EnsureFinite(absoluteAzimuthDegrees, nameof(absoluteAzimuthDegrees));
        _ = MonthIndex(month);

        var nominalElevation = SelectTranspositionNominalElevationMetres(dataset, elevationMetres);
        var band = dataset.Bands.Single(x => x.NominalElevationMetres == nominalElevation);
        var monthRecord = band.Months.Single(x => x.Month == (int)month);
        var tilt = monthRecord.Tilts.SingleOrDefault(x => NearlyEqual(x.TiltDegrees, tiltDegrees))
            ?? throw new ArgumentOutOfRangeException(
                nameof(tiltDegrees), tiltDegrees,
                "The alpha.1 contract accepts only exact Annex E tilt grid points.");

        var azimuthIndex = -1;
        for (var index = 0; index < dataset.AbsoluteAzimuthDegrees.Count; index++)
        {
            if (!NearlyEqual(dataset.AbsoluteAzimuthDegrees[index], absoluteAzimuthDegrees))
                continue;
            azimuthIndex = index;
            break;
        }
        if (azimuthIndex < 0)
            throw new ArgumentOutOfRangeException(
                nameof(absoluteAzimuthDegrees), absoluteAzimuthDegrees,
                "The alpha.1 contract accepts only exact Annex E absolute-azimuth grid points.");
        return tilt.FactorsByAbsoluteAzimuth[azimuthIndex];
    }

    public static double MonthlySiteSurfaceIrradiationKWhPerSquareMetre(
        double horizontalIrradiationKWhPerSquareMetre,
        TranspositionFactorDataset dataset,
        double elevationMetres,
        Month month,
        double tiltDegrees,
        double absoluteAzimuthDegrees)
    {
        var factor = ExactTranspositionFactor(
            dataset, elevationMetres, month, tiltDegrees, absoluteAzimuthDegrees);
        return MonthlySurfaceIrradiationKWhPerSquareMetre(
            horizontalIrradiationKWhPerSquareMetre, factor);
    }

    public static double ExactReferenceSurfaceIrradiationKWhPerSquareMetre(
        ReferenceClimateDataset dataset,
        Month month,
        double tiltDegrees,
        string orientationGroup)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(orientationGroup);
        var monthIndex = MonthIndex(month);
        if (NearlyEqual(tiltDegrees, 0.0))
            return dataset.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[monthIndex];
        var surface = dataset.SurfaceIrradiation.SingleOrDefault(x => NearlyEqual(x.TiltDegrees, tiltDegrees))
            ?? throw new ArgumentOutOfRangeException(
                nameof(tiltDegrees), tiltDegrees,
                "The alpha.1 reference-climate contract accepts only exact Annex A tilt grid points.");
        var orientation = surface.Orientations.SingleOrDefault(
            x => string.Equals(x.OrientationGroup, orientationGroup, StringComparison.Ordinal))
            ?? throw new ArgumentOutOfRangeException(
                nameof(orientationGroup), orientationGroup,
                "Unknown Annex A orientation group.");
        return orientation.MonthlyIrradiationKWhPerSquareMetre[monthIndex];
    }

    public static double MonthlySurfaceIrradiationKWhPerSquareMetre(
        double horizontalIrradiationKWhPerSquareMetre,
        double transpositionFactor)
    {
        EnsureFinite(horizontalIrradiationKWhPerSquareMetre, nameof(horizontalIrradiationKWhPerSquareMetre));
        EnsureFinite(transpositionFactor, nameof(transpositionFactor));
        return horizontalIrradiationKWhPerSquareMetre * transpositionFactor;
    }

    private static int MonthIndex(Month month)
    {
        var index = (int)month - 1;
        if (index is < 0 or >= 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be January through December.");
        return index;
    }

    private static void EnsureElevationInLocation(LocationClimateRecord location, double elevationMetres)
    {
        EnsureFinite(elevationMetres, nameof(elevationMetres));
        if (elevationMetres < location.ElevationMinimumMetres || elevationMetres > location.ElevationMaximumMetres)
            throw new ArgumentOutOfRangeException(
                nameof(elevationMetres), elevationMetres,
                $"Elevation must lie in the cadastral range {location.ElevationMinimumMetres}..{location.ElevationMaximumMetres} m.");
    }

    private static bool NearlyEqual(double a, double b) => Math.Abs(a - b) <= 1e-10;

    private static void EnsureFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameterName, value, "Value must be finite.");
    }
}
