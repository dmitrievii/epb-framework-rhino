using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Declared site input, not a normative admission or a validation-only override.
/// Reference climate and monthly weather are immutable. Provenance is retained and is
/// a declaration by the caller, not proof of independent approval.</summary>
public sealed record EawSiteDesignTemperature(double Celsius, int CadastralCommunityNumber,
    double ElevationMetres, string SourceId)
{
    public void Validate()
    {
        if (!double.IsFinite(Celsius) || Celsius < -80 || Celsius > 20 ||
            CadastralCommunityNumber <= 0 || !double.IsFinite(ElevationMetres) || string.IsNullOrWhiteSpace(SourceId))
            throw new ArgumentException("EAW-SITE-NAT: invalid declared design temperature, location or source.");
    }

    public void ValidateForLocation(ClimateLocation location)
    {
        Validate();
        if(location.CadastralCommunityNumber!=CadastralCommunityNumber ||
            !double.IsFinite(location.ElevationMetres) || Math.Abs(location.ElevationMetres-ElevationMetres)>1e-8)
            throw new InvalidOperationException("EAW-SITE-NAT: declared design temperature belongs to a different project site.");
    }

    public ClimateResult Apply(ClimateResult climate)
    {
        Validate();
        ArgumentNullException.ThrowIfNull(climate);
        if (climate.Basis != ClimateBasis.Site) return climate;
        if (climate.Location.CadastralCommunityNumber != CadastralCommunityNumber ||
            climate.Location.ElevationMetres is not double elevation || Math.Abs(elevation-ElevationMetres)>1e-8)
            throw new InvalidOperationException("EAW-SITE-NAT: declared design temperature belongs to a different site.");
        var p=climate.Provenance;
        return new ClimateResult(climate.Basis,climate.MonthlyOutdoorTemperatureCelsius,climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,
            climate.MonthlyDailyTemperatureAmplitudeKelvin,climate.MonthlyTemperatureAmplitudeKelvin,Celsius,
            climate.NormalSummerOutdoorTemperatureCelsius,climate.ClimateRegionCode,climate.Location,climate.SurfaceIrradiation,
            new ClimateDatasetProvenance(p.NormativeProfileId,p.PackageRelease+"; declared site NAT: "+SourceId,p.DatasetIds));
    }
}
