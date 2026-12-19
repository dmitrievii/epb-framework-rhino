using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Declared site input, not a normative admission or a validation-only override.
/// Reference climate and monthly weather are immutable. Provenance is retained and is
/// a declaration by the caller, not proof of independent approval.</summary>
public sealed record EawSiteDesignTemperature(double Celsius, int CadastralCommunityNumber,
    double ElevationMetres, string SourceId)
{
    // An equipment declaration supplies the installed circuits only. An
    // explicit project declaration still applies to every site calculation.
    internal bool InstalledOnly {get;private init;}

    /// <summary>Import the declared site design point into the common physical
    /// request. An explicit project declaration may corroborate it, but never
    /// silently override it. The RK design and monthly weather remain untouched.</summary>
    public static EawCalculationRequest BindImported(EawCalculationRequest request,double? celsius,string? sourceId)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(celsius is null)return request;
        if(request.ClimateOverride is not null)
            throw new InvalidOperationException("EAW-SITE-NAT: imported site design point requires independent national climate authority.");
        var location=request.Project.Location;
        if(location.CadastralCommunityNumber is not int number||string.IsNullOrWhiteSpace(sourceId))
            throw new InvalidOperationException("EAW-SITE-NAT: imported design point requires project location and provenance.");
        var imported=new EawSiteDesignTemperature(celsius.Value,number,location.ElevationMetres,sourceId){InstalledOnly=true};
        imported.ValidateForLocation(location);
        if(request.SiteDesignTemperature is {} existing)
        {
            existing.ValidateForLocation(location);
            if(existing.Celsius!=imported.Celsius)
                throw new InvalidOperationException("EAW-SITE-NAT: conflicting site design temperature owners.");
            return request;
        }
        return request with {SiteDesignTemperature=imported};
    }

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
