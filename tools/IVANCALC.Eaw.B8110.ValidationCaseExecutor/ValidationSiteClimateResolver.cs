using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.B8110.ValidationCaseExecutor;

internal static class ValidationSiteClimateResolver
{
    public static ClimateResult Resolve(At2025ClimateDataRepository repo, double elevation, string regionCode, double normalOutdoorTemperatureCelsius, IReadOnlyList<SurfaceOrientation> surfaces)
    {
        var temperatures = new MonthlyValues<TemperatureCelsius>(Enumerable.Range(1,12).Select(m => B8110_5ClimateCalculator.MonthlyMeanOutdoorTemperatureCelsius(repo.TemperatureRegression, regionCode, elevation, (Month)m)));
        var horizontal = new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Range(1,12).Select(m => B8110_5ClimateCalculator.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre(repo.IrradiationRegression, regionCode, elevation, (Month)m)));
        var daily = new MonthlyValues<TemperatureDifferenceKelvin>(Enumerable.Range(1,12).Select(m => B8110_5ClimateCalculator.DailyTemperatureAmplitudeKelvin(repo.ClimateAmplitudes, regionCode, (Month)m)));
        var monthly = new MonthlyValues<TemperatureDifferenceKelvin>(Enumerable.Range(1,12).Select(m => B8110_5ClimateCalculator.MonthlyTemperatureAmplitudeKelvin(repo.ClimateAmplitudes, regionCode, (Month)m)));
        var surfaceResults = surfaces.Select(x => At2025SurfaceIrradiationCalculator.CalculateSite(x, elevation, horizontal, repo.TranspositionFactors)).ToArray();
        var manifest=At2025NormativeProfile.LoadManifest();
        return new ClimateResult(ClimateBasis.Site,temperatures,horizontal,daily,monthly,normalOutdoorTemperatureCelsius,null,regionCode,new ResolvedClimateLocation(null,"Schladming","ST",elevation,null,null),surfaceResults,new ClimateDatasetProvenance(At2025NormativeProfile.Id,manifest.Release,new[]{new DatasetId(repo.TemperatureRegression.DatasetId),new DatasetId(repo.IrradiationRegression.DatasetId),new DatasetId(repo.ClimateAmplitudes.DatasetId),new DatasetId(repo.TranspositionFactors.DatasetId)}));
    }
}
