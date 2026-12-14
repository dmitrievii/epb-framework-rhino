using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>
/// Immutable B 8110-5 climate package consumed by B 8110-6-1. Values remain unrounded.
/// Site climate includes NAT, NAT-T13 and regional amplitudes. Reference climate has no normative
/// NAT-T13 or Annex-C regional amplitudes and therefore exposes null for those fields.
/// </summary>
public sealed record ClimateResult
{
    public ClimateBasis Basis { get; }
    public MonthlyValues<TemperatureCelsius> MonthlyOutdoorTemperatureCelsius { get; }
    public MonthlyValues<IrradiationKWhPerSquareMetre> MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre { get; }
    public MonthlyValues<TemperatureDifferenceKelvin>? MonthlyDailyTemperatureAmplitudeKelvin { get; }
    public MonthlyValues<TemperatureDifferenceKelvin>? MonthlyTemperatureAmplitudeKelvin { get; }
    public double NormalOutdoorTemperatureCelsius { get; }
    public double? NormalSummerOutdoorTemperatureCelsius { get; }
    public string ClimateRegionCode { get; }
    public ResolvedClimateLocation Location { get; }
    public IReadOnlyList<SurfaceIrradiationResult> SurfaceIrradiation { get; }
    public ClimateDatasetProvenance Provenance { get; }

    public ClimateResult(
        ClimateBasis basis,
        MonthlyValues<TemperatureCelsius> monthlyOutdoorTemperatureCelsius,
        MonthlyValues<IrradiationKWhPerSquareMetre> monthlyHorizontalGlobalIrradiationKWhPerSquareMetre,
        MonthlyValues<TemperatureDifferenceKelvin>? monthlyDailyTemperatureAmplitudeKelvin,
        MonthlyValues<TemperatureDifferenceKelvin>? monthlyTemperatureAmplitudeKelvin,
        double normalOutdoorTemperatureCelsius,
        double? normalSummerOutdoorTemperatureCelsius,
        string climateRegionCode,
        ResolvedClimateLocation location,
        IReadOnlyList<SurfaceIrradiationResult> surfaceIrradiation,
        ClimateDatasetProvenance provenance)
    {
        MonthlyOutdoorTemperatureCelsius = monthlyOutdoorTemperatureCelsius
            ?? throw new ArgumentNullException(nameof(monthlyOutdoorTemperatureCelsius));
        MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre = monthlyHorizontalGlobalIrradiationKWhPerSquareMetre
            ?? throw new ArgumentNullException(nameof(monthlyHorizontalGlobalIrradiationKWhPerSquareMetre));
        if (!double.IsFinite(normalOutdoorTemperatureCelsius))
            throw new ArgumentOutOfRangeException(nameof(normalOutdoorTemperatureCelsius));
        if (normalSummerOutdoorTemperatureCelsius.HasValue &&
            !double.IsFinite(normalSummerOutdoorTemperatureCelsius.Value))
            throw new ArgumentOutOfRangeException(nameof(normalSummerOutdoorTemperatureCelsius));
        if (string.IsNullOrWhiteSpace(climateRegionCode))
            throw new ArgumentException("Climate region code is required.", nameof(climateRegionCode));

        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(surfaceIrradiation);
        ArgumentNullException.ThrowIfNull(provenance);

        var surfaces = surfaceIrradiation.ToArray();
        var duplicate = surfaces
            .GroupBy(x => x.Orientation.SurfaceId)
            .FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException(
                $"Surface result '{duplicate.Key}' occurs more than once.",
                nameof(surfaceIrradiation));

        Basis = basis;
        MonthlyDailyTemperatureAmplitudeKelvin = monthlyDailyTemperatureAmplitudeKelvin;
        MonthlyTemperatureAmplitudeKelvin = monthlyTemperatureAmplitudeKelvin;
        NormalOutdoorTemperatureCelsius = normalOutdoorTemperatureCelsius;
        NormalSummerOutdoorTemperatureCelsius = normalSummerOutdoorTemperatureCelsius;
        ClimateRegionCode = climateRegionCode;
        Location = location;
        SurfaceIrradiation = surfaces;
        Provenance = provenance;
    }

    public SurfaceIrradiationResult GetSurface(ElementId surfaceId) =>
        SurfaceIrradiation.SingleOrDefault(x => x.Orientation.SurfaceId == surfaceId)
        ?? throw new KeyNotFoundException($"No climate irradiation result exists for surface '{surfaceId}'.");
}
