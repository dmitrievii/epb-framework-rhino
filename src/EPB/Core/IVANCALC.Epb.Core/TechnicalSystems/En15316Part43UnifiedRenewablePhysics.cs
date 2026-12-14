using System;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>
/// Stage 6C.3 common *physical-equation* boundary for Austrian H 5056-1:2025
/// and EN 15316-4-3:2017. The source selection determines the input coefficients;
/// physical calculations are not duplicated and no result is posted twice.
/// All irradiation arguments are time-step integrated kWh/m2 on the effective
/// collector/module plane. Shading is applied by the CLIMATE/SOLAR owner, once.
/// </summary>
public static class En15316Part43UnifiedRenewablePhysics
{
    private static double Nonnegative(double x, string name)
    {
        if (!double.IsFinite(x) || x < 0) throw new ArgumentOutOfRangeException(name);
        return x;
    }
    private static double Positive(double x, string name)
    {
        if (!double.IsFinite(x) || x <= 0) throw new ArgumentOutOfRangeException(name);
        return x;
    }
    private static double Fraction(double x, string name)
    {
        if (!double.IsFinite(x) || x < 0 || x > 1) throw new ArgumentOutOfRangeException(name);
        return x;
    }

    /// <summary>
    /// EN 15316-4-3 (62),(65),(68) = H 5056-1 (200), same units and output
    /// boundary: gross PV electrical production before Austrian own-use/export.
    /// </summary>
    public static double PvGrossElectricityKWh(double planeIrradiationKWhM2,
        double peakPowerKW, double systemPerformanceFactor, double referenceIrradianceKWPerM2) =>
        Nonnegative(planeIrradiationKWhM2, nameof(planeIrradiationKWhM2)) *
        Nonnegative(peakPowerKW, nameof(peakPowerKW)) *
        Fraction(systemPerformanceFactor, nameof(systemPerformanceFactor)) /
        Positive(referenceIrradianceKWPerM2, nameof(referenceIrradianceKWPerM2));

    /// <summary>
    /// H 5056-1 (176),(177) SIMPLIFIED monthly collector only.
    /// This is NOT EN 15316-4-3 Method 2 F-chart; x is the prescribed H 5056
    /// monthly operating point and cannot substitute for Method 2 X or Y.
    /// horizonFactor is valid only for *unshaded* plane irradiation.
    /// </summary>
    public static double H5056SimplifiedCollectorGrossKWh(double apertureAreaM2,
        double unshadedPlaneIrradiationKWhM2, double horizonFactor,
        double eta0, double firstOrderLossWm2K, double operatingPointM2KPerW)
    {
        Nonnegative(apertureAreaM2, nameof(apertureAreaM2));
        Nonnegative(unshadedPlaneIrradiationKWhM2, nameof(unshadedPlaneIrradiationKWhM2));
        Fraction(horizonFactor, nameof(horizonFactor));
        Fraction(eta0, nameof(eta0));
        Nonnegative(firstOrderLossWm2K, nameof(firstOrderLossWm2K));
        Nonnegative(operatingPointM2KPerW, nameof(operatingPointM2KPerW));
        return apertureAreaM2 * unshadedPlaneIrradiationKWhM2 * horizonFactor *
            Math.Max(0.0, eta0 - firstOrderLossWm2K * operatingPointM2KPerW);
    }

    /// <summary>
    /// Existing H5056 engineering collector route (non-Table51 special preset):
    /// gross plane optical heat less first-order collector thermal loss.
    /// This is an explicit operating-temperature/sun-hours approximation and
    /// MUST NOT be treated as EN Method2 F-chart or as a national fixed x.
    /// This physical equation preserves the previous H5056 core calculation.
    /// </summary>
    public static double H5056EngineeringCollectorGrossKWh(double apertureAreaM2,
        double planeIrradiationKWhM2, double opticalEfficiency, double firstOrderLossWm2K,
        double collectorMeanTemperatureC, double outdoorTemperatureC, double equivalentSunHours)
    {
        Nonnegative(apertureAreaM2,nameof(apertureAreaM2));
        Nonnegative(planeIrradiationKWhM2,nameof(planeIrradiationKWhM2));
        Fraction(opticalEfficiency,nameof(opticalEfficiency));
        Nonnegative(firstOrderLossWm2K,nameof(firstOrderLossWm2K));
        Positive(equivalentSunHours,nameof(equivalentSunHours));
        if(!double.IsFinite(collectorMeanTemperatureC)||!double.IsFinite(outdoorTemperatureC))
            throw new ArgumentOutOfRangeException(nameof(collectorMeanTemperatureC));
        var gross=apertureAreaM2*planeIrradiationKWhM2*opticalEfficiency;
        var loss=apertureAreaM2*firstOrderLossWm2K*
            Math.Max(0.0,collectorMeanTemperatureC-outdoorTemperatureC)*equivalentSunHours/1000.0;
        return Math.Max(0.0,gross-loss);
    }

    /// <summary>H 5056-1 (160). Collector pipe loss is its own device-owned energy,
    /// and the fixed control efficiency 0.95 applies only to this simplified route.
    /// EN Method 2 already models losses through its separate F-chart/storage terms.</summary>
    public static double H5056SimplifiedCollectorNetToStorageKWh(
        double grossKWh, double controlEfficiency, double collectorLoopPipeLossKWh) =>
        Math.Max(0.0, Nonnegative(grossKWh, nameof(grossKWh)) *
            Fraction(controlEfficiency, nameof(controlEfficiency)) -
            Nonnegative(collectorLoopPipeLossKWh, nameof(collectorLoopPipeLossKWh)));
}
