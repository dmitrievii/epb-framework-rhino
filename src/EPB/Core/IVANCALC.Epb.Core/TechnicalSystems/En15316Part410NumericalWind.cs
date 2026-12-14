using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>One finite wind-speed class; all powers in W, durations in hours, energy in kWh.</summary>
public sealed record En15316Part410WindClassResult(
    double LowerMetresPerSecond, double UpperMetresPerSecond,
    double ProbabilityFraction, double OperatingHours, double ElectricalCapacityWatts,
    double ElectricalEnergyKilowattHours, double? AvailableWindPowerWatts = null);

/// <summary>Numerical generation receipt only; never an H5050 credit or bus import/export transaction.</summary>
public sealed record En15316Part410MonthlyGenerationReceipt(
    string TurbineId, string ElectricalBusId, string GenerationOwnerId, string ClimateScenarioId,
    string YearMonth, En15316Part410PowerRoute PowerRoute, double HubWindMetresPerSecond,
    double WeibullScaleMetresPerSecond, string WeibullScaleSource,
    double GrossGeneratedKilowattHours, IReadOnlyList<En15316Part410WindClassResult> Classes,
    string WeatherEvidence, string ParameterEvidence);

/// <summary>
/// EN 15316-4-10:2017 Clauses 5.5-5.8, Equations (1)-(8), as audited against supplied Python v1.0.
/// Continuous Weibull equation (2) is a DENSITY. Finite class probability integrates it
/// analytically over explicit class intervals, rather than treating 1/(m/s) as percent.
/// No rated-power clipping, curve interpolation, annual hourly reconstruction, electrical dispatch,
/// H5050 posting, or Annex C calibration is inferred.
/// </summary>
public static class En15316Part410NumericalWind
{
    private static double Nonnegative(double x, string name)
    {
        if (!double.IsFinite(x) || x < 0) throw new ArgumentOutOfRangeException(name, "Finite nonnegative value required");
        return x;
    }
    private static double Positive(double x, string name)
    {
        if (!double.IsFinite(x) || x <= 0) throw new ArgumentOutOfRangeException(name, "Finite positive value required");
        return x;
    }

    // Equation (1), hub height wind speed.
    public static double HubWindSpeed(double referenceWind, double referenceHeight, double hubHeight, double exponent)
    {
        Nonnegative(referenceWind, nameof(referenceWind)); Positive(referenceHeight, nameof(referenceHeight));
        Nonnegative(hubHeight, nameof(hubHeight)); Nonnegative(exponent, nameof(exponent));
        if (hubHeight > 50) throw new ArgumentOutOfRangeException(nameof(hubHeight), "Table 4: hub height <= 50 m");
        return referenceWind * Math.Pow(hubHeight / referenceHeight, exponent);
    }

    // Equation (2), continuous probability density (units s/m), NOT a class percentage.
    public static double WeibullDensity(double wind, double scale, double shape)
    {
        Nonnegative(wind, nameof(wind)); Positive(scale, nameof(scale)); Positive(shape, nameof(shape));
        if (wind == 0 && shape < 1) throw new ArgumentOutOfRangeException(nameof(wind), "Singular Weibull density at zero with k < 1");
        return shape / scale * Math.Pow(wind / scale, shape - 1) * Math.Exp(-Math.Pow(wind / scale, shape));
    }
    public static double WeibullCumulativeFraction(double wind, double scale, double shape)
    {
        Nonnegative(wind, nameof(wind)); Positive(scale, nameof(scale)); Positive(shape, nameof(shape));
        return 1.0 - Math.Exp(-Math.Pow(wind / scale, shape));
    }
    public static double WeibullClassFraction(double lower, double upper, double scale, double shape)
    {
        Nonnegative(lower, nameof(lower)); Positive(upper, nameof(upper));
        if (upper <= lower) throw new ArgumentException("Upper class boundary must exceed lower boundary");
        var fraction = WeibullCumulativeFraction(upper, scale, shape) - WeibullCumulativeFraction(lower, scale, shape);
        return fraction < 0 && Math.Abs(fraction) < 1e-15 ? 0 : fraction;
    }

    // Equation (3), available kinetic wind power in W.
    public static double WindPowerWatts(double density, double rotorArea, double windSpeed)
    {
        Nonnegative(density, nameof(density)); Nonnegative(rotorArea, nameof(rotorArea));
        Nonnegative(windSpeed, nameof(windSpeed));
        if (rotorArea > 200) throw new ArgumentOutOfRangeException(nameof(rotorArea), "Table 4: rotor area <= 200 m2");
        return 0.5 * density * rotorArea * Math.Pow(windSpeed, 3);
    }
    // Equation (4).
    public static double ElectricalCapacityWatts(double meanCoefficient, double availableWindPower)
        => Nonnegative(meanCoefficient, nameof(meanCoefficient)) * Nonnegative(availableWindPower, nameof(availableWindPower));
    // Equation (5).
    public static double MeanPowerCoefficient(double betz, double rotor, double gearing, double generator, double electronics)
    {
        var result = 1.0;
        foreach (var v in new[] { betz, rotor, gearing, generator, electronics }) result *= Nonnegative(v, "componentEfficiency");
        return result;
    }
    // Equation (6).
    public static double ClassOperatingHours(int days, double classFraction)
    {
        if (days < 0 || days > 31) throw new ArgumentOutOfRangeException(nameof(days));
        Nonnegative(classFraction, nameof(classFraction));
        if (classFraction > 1) throw new ArgumentOutOfRangeException(nameof(classFraction));
        return 24.0 * days * classFraction;
    }
    // Equation (7).
    public static double WeibullScale(double hubWind) => 2.0 * Nonnegative(hubWind, nameof(hubWind)) / Math.Sqrt(Math.PI);
    // Equation (8); explicit W.h -> kWh conversion.
    public static double MonthlyYieldKilowattHours(IReadOnlyList<double> powersW, IReadOnlyList<double> durationsH)
    {
        ArgumentNullException.ThrowIfNull(powersW); ArgumentNullException.ThrowIfNull(durationsH);
        if (powersW.Count == 0 || powersW.Count != durationsH.Count) throw new ArgumentException("Matching nonempty class arrays required");
        double sum = 0;
        for (var i = 0; i < powersW.Count; i++)
            sum += Nonnegative(powersW[i], "electricalWatts") * Nonnegative(durationsH[i], "hours");
        return sum / 1000.0;
    }

    /// <summary>Runs one month, using separate immutable plant and dynamic weather inputs.</summary>
    public static En15316Part410MonthlyGenerationReceipt Calculate(
        En15316Part410FrozenWindContract frozen,
        En15316Part410MonthlyWindReceipt weather,
        double? explicitlySuppliedWeibullScaleMetresPerSecond = null)
    {
        En15316Part410FrozenWindValidator.ValidateMonthlyWind(frozen, weather);
        var a = frozen.Authoring;
        double hub = HubWindSpeed(weather.MonthlyMeanReferenceWindSpeedMetresPerSecond,
            weather.ReferenceMeasurementHeightMetres, a.HubHeightMetres.Value, a.HeightExponent.Value);
        double scale = explicitlySuppliedWeibullScaleMetresPerSecond.HasValue
            ? Positive(explicitlySuppliedWeibullScaleMetresPerSecond.Value, nameof(explicitlySuppliedWeibullScaleMetresPerSecond))
            : WeibullScale(hub);
        if (scale <= 0) throw new InvalidOperationException("EN410-6G2-W01: zero wind mean requires an explicit positive Weibull scale for this method");
        var classes = new List<En15316Part410WindClassResult>();
        var powers = new List<double>();
        var hours = new List<double>();
        if (a.Route == En15316Part410PowerRoute.Clauses5_5To5_8Simplified)
        {
            var cutIn = a.CutInWindSpeedMetresPerSecond.Value;
            var cutOut = a.CutOutWindSpeedMetresPerSecond.Value;
            if (cutIn != Math.Truncate(cutIn) || cutOut != Math.Truncate(cutOut))
                throw new InvalidOperationException("EN410-6G2-CLASSES: fallback requires integer-aligned 1 m/s classes");
            for (double v = cutIn; v <= cutOut; v++)
            {
                var lower = Math.Max(0, v - 1);  // Python 1m/s row at v means [v-1, v]
                var p = WeibullClassFraction(lower, v, scale, a.WeibullFormFactor.Value);
                var time = ClassOperatingHours(weather.CalendarDays, p);
                var windPower = WindPowerWatts(weather.MeanAirDensityKilogramsPerCubicMetre, a.RotorAreaSquareMetres.Value, v);
                var electrical = ElectricalCapacityWatts(a.SimplifiedMeanPowerCoefficient!.Value, windPower);
                powers.Add(electrical); hours.Add(time);
                classes.Add(new(lower, v, p, time, electrical, electrical * time / 1000.0, windPower));
            }
        }
        else
        {
            foreach (var item in a.ProductPowerClasses)
            {
                var p = WeibullClassFraction(item.LowerWindSpeedMetresPerSecond,
                    item.UpperWindSpeedMetresPerSecond, scale, a.WeibullFormFactor.Value);
                var time = ClassOperatingHours(weather.CalendarDays, p);
                powers.Add(item.ElectricalPowerWatts); hours.Add(time);
                classes.Add(new(item.LowerWindSpeedMetresPerSecond, item.UpperWindSpeedMetresPerSecond,
                    p, time, item.ElectricalPowerWatts, item.ElectricalPowerWatts * time / 1000.0));
            }
        }
        return new(a.TurbineId, a.ElectricalBusId, a.GenerationOwnerId, weather.ClimateScenarioId,
            weather.YearMonth, a.Route, hub, scale,
            explicitlySuppliedWeibullScaleMetresPerSecond.HasValue ? "supplied_input" : "equation_7",
            MonthlyYieldKilowattHours(powers, hours), new ReadOnlyCollection<En15316Part410WindClassResult>(classes),
            weather.WindWeatherEvidenceReference, a.ZoneManagerSourceReference);
    }

    /// <summary>Twelve months, same exact scenario and turbine, no duplicate monthly receipt or invented missing month.</summary>
    public static IReadOnlyList<En15316Part410MonthlyGenerationReceipt> CalculateYear(
        En15316Part410FrozenWindContract frozen, IReadOnlyList<En15316Part410MonthlyWindReceipt> months)
    {
        ArgumentNullException.ThrowIfNull(months);
        if (months.Count != 12) throw new InvalidOperationException("EN410-6G2-Y01: twelve months required");
        if (months.Select(x => x.YearMonth).Distinct(StringComparer.Ordinal).Count() != 12 ||
            months.Select(x => x.ClimateScenarioId).Distinct(StringComparer.Ordinal).Count() != 1)
            throw new InvalidOperationException("EN410-6G2-Y02: unique months and single climate scenario required");
        var sorted = months.OrderBy(x => x.YearMonth, StringComparer.Ordinal).ToArray();
        var start = DateTime.ParseExact(sorted[0].YearMonth, "yyyy-MM", CultureInfo.InvariantCulture);
        for (var i = 0; i < 12; i++)
            if (sorted[i].YearMonth != start.AddMonths(i).ToString("yyyy-MM", CultureInfo.InvariantCulture))
                throw new InvalidOperationException("EN410-6G2-Y03: twelve consecutive months required");
        return new ReadOnlyCollection<En15316Part410MonthlyGenerationReceipt>(sorted.Select(m => Calculate(frozen, m)).ToArray());
    }
}
