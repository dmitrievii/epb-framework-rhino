using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>
/// Implements the B 8110-6-1 clause 10.1 permission to linearly interpolate intermediate azimuths
/// and inclinations. Elevation is not interpolated: the discrete Annex-E elevation range is selected.
/// </summary>
public static class At2025SurfaceIrradiationCalculator
{
    private static readonly IReadOnlyDictionary<double, string> ReferenceOrientationGroups =
        new Dictionary<double, string>
        {
            [0.0] = "S",
            [22.5] = "SSW+SSO",
            [45.0] = "SW+SO",
            [67.5] = "WSW+OSO",
            [90.0] = "W+O",
            [112.5] = "WNW+ONO",
            [135.0] = "NW+NO",
            [157.5] = "NNW+NNO",
            [180.0] = "N",
        };

    public static SurfaceIrradiationResult CalculateSite(
        SurfaceOrientation orientation,
        double elevationMetres,
        MonthlyValues<IrradiationKWhPerSquareMetre> horizontalIrradiation,
        TranspositionFactorDataset dataset)
    {
        ArgumentNullException.ThrowIfNull(orientation);
        ArgumentNullException.ThrowIfNull(horizontalIrradiation);
        ArgumentNullException.ThrowIfNull(dataset);

        var trace = CreateTrace(orientation, dataset.AbsoluteAzimuthDegrees, SiteTiltNodes(dataset),
            B8110_5ClimateCalculator.SelectTranspositionNominalElevationMetres(dataset, elevationMetres));
        var values = Enumerable.Range(1, 12).Select(month =>
        {
            if (orientation.TiltFromHorizontalDegrees <= 1e-10)
                return horizontalIrradiation[month - 1];
            var factor = InterpolatedSiteFactor(
                dataset,
                elevationMetres,
                (Month)month,
                orientation.TiltFromHorizontalDegrees,
                orientation.AbsoluteAzimuthFromSouthDegrees);
            return horizontalIrradiation[month - 1] * factor;
        });

        return new SurfaceIrradiationResult(
            orientation,
            new MonthlyValues<IrradiationKWhPerSquareMetre>(values),
            trace);
    }

    public static SurfaceIrradiationResult CalculateReference(
        SurfaceOrientation orientation,
        ReferenceClimateDataset dataset)
    {
        ArgumentNullException.ThrowIfNull(orientation);
        ArgumentNullException.ThrowIfNull(dataset);

        var azimuthNodes = ReferenceOrientationGroups.Keys.OrderBy(x => x).ToArray();
        var tiltNodes = dataset.SurfaceIrradiation.Select(x => x.TiltDegrees).Append(0.0).Distinct().OrderBy(x => x).ToArray();
        var trace = CreateTrace(orientation, azimuthNodes, tiltNodes, null);
        var values = Enumerable.Range(1, 12).Select(month =>
            InterpolatedReferenceIrradiation(
                dataset,
                (Month)month,
                orientation.TiltFromHorizontalDegrees,
                orientation.AbsoluteAzimuthFromSouthDegrees));

        return new SurfaceIrradiationResult(
            orientation,
            new MonthlyValues<IrradiationKWhPerSquareMetre>(values),
            trace);
    }

    public static double InterpolatedSiteFactor(
        TranspositionFactorDataset dataset,
        double elevationMetres,
        Month month,
        double tiltDegrees,
        double absoluteAzimuthFromSouthDegrees)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        var azimuth = InterpolationBracket.Resolve(
            dataset.AbsoluteAzimuthDegrees,
            absoluteAzimuthFromSouthDegrees,
            nameof(absoluteAzimuthFromSouthDegrees));
        var tilt = InterpolationBracket.Resolve(
            SiteTiltNodes(dataset),
            tiltDegrees,
            nameof(tiltDegrees));

        var lowerTiltValue = InterpolateSiteAzimuth(
            dataset, elevationMetres, month, tilt.Lower, azimuth);
        if (tilt.Lower == tilt.Upper)
            return lowerTiltValue;
        var upperTiltValue = InterpolateSiteAzimuth(
            dataset, elevationMetres, month, tilt.Upper, azimuth);
        return tilt.Interpolate(lowerTiltValue, upperTiltValue);
    }

    public static double InterpolatedReferenceIrradiation(
        ReferenceClimateDataset dataset,
        Month month,
        double tiltDegrees,
        double absoluteAzimuthFromSouthDegrees)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        var azimuthNodes = ReferenceOrientationGroups.Keys.OrderBy(x => x).ToArray();
        var tiltNodes = dataset.SurfaceIrradiation.Select(x => x.TiltDegrees).Append(0.0).Distinct().OrderBy(x => x).ToArray();
        var azimuth = InterpolationBracket.Resolve(
            azimuthNodes,
            absoluteAzimuthFromSouthDegrees,
            nameof(absoluteAzimuthFromSouthDegrees));
        var tilt = InterpolationBracket.Resolve(tiltNodes, tiltDegrees, nameof(tiltDegrees));

        var lowerTiltValue = InterpolateReferenceAzimuth(dataset, month, tilt.Lower, azimuth);
        if (tilt.Lower == tilt.Upper)
            return lowerTiltValue;
        var upperTiltValue = InterpolateReferenceAzimuth(dataset, month, tilt.Upper, azimuth);
        return tilt.Interpolate(lowerTiltValue, upperTiltValue);
    }

    private static double InterpolateSiteAzimuth(
        TranspositionFactorDataset dataset,
        double elevationMetres,
        Month month,
        double tiltDegrees,
        InterpolationBracket azimuth)
    {
        var lower = B8110_5ClimateCalculator.ExactTranspositionFactor(
            dataset, elevationMetres, month, tiltDegrees, azimuth.Lower);
        if (azimuth.Lower == azimuth.Upper)
            return lower;
        var upper = B8110_5ClimateCalculator.ExactTranspositionFactor(
            dataset, elevationMetres, month, tiltDegrees, azimuth.Upper);
        return azimuth.Interpolate(lower, upper);
    }

    private static double InterpolateReferenceAzimuth(
        ReferenceClimateDataset dataset,
        Month month,
        double tiltDegrees,
        InterpolationBracket azimuth)
    {
        if (tiltDegrees <= 1e-10)
            return dataset.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[(int)month - 1];

        var lower = B8110_5ClimateCalculator.ExactReferenceSurfaceIrradiationKWhPerSquareMetre(
            dataset, month, tiltDegrees, ReferenceOrientationGroups[azimuth.Lower]);
        if (azimuth.Lower == azimuth.Upper)
            return lower;
        var upper = B8110_5ClimateCalculator.ExactReferenceSurfaceIrradiationKWhPerSquareMetre(
            dataset, month, tiltDegrees, ReferenceOrientationGroups[azimuth.Upper]);
        return azimuth.Interpolate(lower, upper);
    }

    private static SurfaceInterpolationTrace CreateTrace(
        SurfaceOrientation orientation,
        IReadOnlyList<double> azimuthNodes,
        IReadOnlyList<double> tiltNodes,
        int? nominalElevationMetres)
    {
        if (orientation.TiltFromHorizontalDegrees <= 1e-10)
        {
            return new SurfaceInterpolationTrace(
                "HorizontalSurfaceNoAzimuthInterpolation",
                orientation.AbsoluteAzimuthFromSouthDegrees,
                0.0,
                0.0,
                0.0,
                0.0,
                0.0,
                0.0,
                nominalElevationMetres);
        }

        var azimuth = InterpolationBracket.Resolve(
            azimuthNodes,
            orientation.AbsoluteAzimuthFromSouthDegrees,
            nameof(orientation.AbsoluteAzimuthFromSouthDegrees));
        var tilt = InterpolationBracket.Resolve(
            tiltNodes,
            orientation.TiltFromHorizontalDegrees,
            nameof(orientation.TiltFromHorizontalDegrees));
        return new SurfaceInterpolationTrace(
            "BilinearLinearInterpolationAzimuthThenTilt",
            orientation.AbsoluteAzimuthFromSouthDegrees,
            azimuth.Lower,
            azimuth.Upper,
            azimuth.UpperWeight,
            tilt.Lower,
            tilt.Upper,
            tilt.UpperWeight,
            nominalElevationMetres);
    }

    private static IReadOnlyList<double> SiteTiltNodes(TranspositionFactorDataset dataset) =>
        dataset.Bands[0].Months[0].Tilts.Select(x => x.TiltDegrees).Distinct().OrderBy(x => x).ToArray();
}
