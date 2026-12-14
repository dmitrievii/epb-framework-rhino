using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.Climate;

/// <summary>Production-facing, stateless B 8110-5 reference/site climate service.</summary>
public sealed class At2025ClimateService : IClimateService
{
    private readonly At2025ClimateDataRepository _repository;
    private readonly NormativePackageManifest _manifest;

    public At2025ClimateService(At2025ClimateDataRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _manifest = At2025NormativeProfile.LoadManifest();
    }

    public ClimateResult Resolve(ClimateServiceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Basis switch
        {
            ClimateBasis.Reference => ResolveReference(request),
            ClimateBasis.Site => ResolveSite(request),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Basis, "Unknown climate basis."),
        };
    }

    private ClimateResult ResolveReference(ClimateServiceRequest request)
    {
        var climate = _repository.ReferenceClimate;
        var surfaces = request.Surfaces
            .Select(x => At2025SurfaceIrradiationCalculator.CalculateReference(x, climate))
            .ToArray();

        return new ClimateResult(
            ClimateBasis.Reference,
            new MonthlyValues<TemperatureCelsius>(climate.MonthlyTemperatureCelsius),
            new MonthlyValues<IrradiationKWhPerSquareMetre>(climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre),
            null,
            null,
            climate.NormalOutdoorTemperatureCelsius,
            null,
            "REFERENCE",
            new ResolvedClimateLocation(null, null, null, null, null, null),
            surfaces,
            CreateProvenance(climate.DatasetId));
    }

    private ClimateResult ResolveSite(ClimateServiceRequest request)
    {
        if (!request.CadastralCommunityNumber.HasValue)
            throw new ArgumentException("Site climate requires a cadastral-community number.", nameof(request));
        if (!request.ElevationMetres.HasValue)
            throw new ArgumentException("Site climate requires an elevation.", nameof(request));

        var elevation = request.ElevationMetres.Value;
        var location = _repository.GetLocationByCadastralCommunityNumber(request.CadastralCommunityNumber.Value);
        if (elevation < location.ElevationMinimumMetres || elevation > location.ElevationMaximumMetres)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                elevation,
                $"Elevation must lie in cadastral range {location.ElevationMinimumMetres}..{location.ElevationMaximumMetres} m.");
        }

        var temperatures = new MonthlyValues<TemperatureCelsius>(
            Enumerable.Range(1, 12).Select(month =>
                B8110_5ClimateCalculator.MonthlyMeanOutdoorTemperatureCelsius(
                    _repository.TemperatureRegression,
                    location.ClimateRegionCode,
                    elevation,
                    (Month)month)));
        var horizontal = new MonthlyValues<IrradiationKWhPerSquareMetre>(
            Enumerable.Range(1, 12).Select(month =>
                B8110_5ClimateCalculator.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre(
                    _repository.IrradiationRegression,
                    location.ClimateRegionCode,
                    elevation,
                    (Month)month)));
        var dailyAmplitude = new MonthlyValues<TemperatureDifferenceKelvin>(
            Enumerable.Range(1, 12).Select(month =>
                B8110_5ClimateCalculator.DailyTemperatureAmplitudeKelvin(
                    _repository.ClimateAmplitudes,
                    location.ClimateRegionCode,
                    (Month)month)));
        var monthlyAmplitude = new MonthlyValues<TemperatureDifferenceKelvin>(
            Enumerable.Range(1, 12).Select(month =>
                B8110_5ClimateCalculator.MonthlyTemperatureAmplitudeKelvin(
                    _repository.ClimateAmplitudes,
                    location.ClimateRegionCode,
                    (Month)month)));
        var surfaces = request.Surfaces
            .Select(x => At2025SurfaceIrradiationCalculator.CalculateSite(
                x,
                elevation,
                horizontal,
                _repository.TranspositionFactors))
            .ToArray();

        return new ClimateResult(
            ClimateBasis.Site,
            temperatures,
            horizontal,
            dailyAmplitude,
            monthlyAmplitude,
            B8110_5ClimateCalculator.NormalOutdoorTemperatureCelsius(location, elevation),
            B8110_5ClimateCalculator.SummerOutdoorTemperatureCelsius(location, elevation),
            location.ClimateRegionCode,
            new ResolvedClimateLocation(
                location.CadastralCommunityNumber,
                location.Name,
                location.FederalStateCode,
                elevation,
                location.ElevationMinimumMetres,
                location.ElevationMaximumMetres),
            surfaces,
            CreateProvenance(
                _repository.Locations.DatasetId,
                _repository.TemperatureRegression.DatasetId,
                _repository.IrradiationRegression.DatasetId,
                _repository.ClimateAmplitudes.DatasetId,
                _repository.TranspositionFactors.DatasetId));
    }

    private ClimateDatasetProvenance CreateProvenance(params string[] datasetIds) =>
        new(
            At2025NormativeProfile.Id,
            _manifest.Release,
            datasetIds.Select(x => new DatasetId(x)).ToArray());
}
