using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.En16798;
using IVANCALC.Epb.Iso13789;
using IVANCALC.Epb.Iso52010;

namespace IVANCALC.Epb.Iso52016;

/// <summary>ISO 52016-owned element inputs not derivable from the ISO 13789 transmission handoff alone.</summary>
public sealed record Iso52016ElementSupplement(
    string ElementId,
    Iso52016ElementKind Kind,
    double ArealHeatCapacityJoulesPerSquareMetreKelvin,
    Iso52016MassDistributionClass MassDistributionClass,
    double SolarAbsorptance,
    double TotalSolarEnergyTransmittance,
    string SolarOrientationId,
    double SkyViewFactor,
    double? InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin = null,
    double? InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin = null,
    double? ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin = null,
    double? ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin = null);

public sealed record Iso52016UseProfileVectors(
    IReadOnlyList<double> HeatingSetpointCelsius,
    IReadOnlyList<double> CoolingSetpointCelsius,
    IReadOnlyList<double> InternalHeatGainsWatts,
    IReadOnlyList<string> Diagnostics);

public static class Iso52016PreprocessorAdapters
{
    /// <summary>
    /// Binds ISO 13789 M2-5/M2-6 per-element transmission data to the ISO 52016 hourly element contract.
    /// Dynamic mass class, heat capacity and solar properties remain explicit because they are not owned by ISO 13789.
    /// </summary>
    public static IReadOnlyList<Iso52016ElementInput> FromIso13789M22Handoff(
        Iso13789M22Handoff handoff,
        IReadOnlyDictionary<string,Iso52016ElementSupplement> supplements)
    {
        if(handoff is null) throw new ArgumentNullException(nameof(handoff));
        var result=new List<Iso52016ElementInput>();
        foreach(var e in handoff.DirectExteriorElements)
        {
            if(!supplements.TryGetValue(e.ElementId,out var s)) throw new InvalidOperationException($"ISO 52016 element supplement is missing for '{e.ElementId}'. Heat capacity/mass class/solar properties must not be inferred from ISO 13789.");
            if(!string.Equals(s.ElementId,e.ElementId,StringComparison.Ordinal)) throw new InvalidOperationException($"ISO 52016 supplement key/element mismatch: handoff '{e.ElementId}', supplement '{s.ElementId}'.");
            if(s.Kind==Iso52016ElementKind.StrictGround) throw new InvalidOperationException($"Direct ISO 13789 exterior element '{e.ElementId}' cannot be mapped as StrictGround. Ground must use the explicit ISO 13370 -> ISO 52016 strict-ground contract.");
            var coeff=handoff.SurfaceCoefficients;
            var hci=s.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin ?? coeff.InternalConvectiveWattsPerSquareMetreKelvin;
            var hri=s.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin ?? coeff.InternalRadiativeWattsPerSquareMetreKelvin;
            var hce=s.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin ?? coeff.ExternalConvectiveWattsPerSquareMetreKelvin;
            var hre=s.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin ?? coeff.ExternalRadiativeWattsPerSquareMetreKelvin;
            result.Add(new Iso52016ElementInput(
                e.ElementId,s.Kind,e.AreaSquareMetres,e.ThermalResistanceSquareMetreKelvinPerWatt,e.ThermalTransmittanceWattsPerSquareMetreKelvin,
                s.ArealHeatCapacityJoulesPerSquareMetreKelvin,s.MassDistributionClass,s.SolarAbsorptance,s.TotalSolarEnergyTransmittance,
                hci,hri,hce,hre,s.SkyViewFactor,s.SolarOrientationId,Source:e.Source));
        }
        return result;
    }

    /// <summary>
    /// Creates one strict ground element from already-preprocessed ISO 13370/Annex-F quantities.
    /// ISO 52016-1 Clause 6.5.8.2 requires the virtual ground temperature for every month, therefore
    /// the contract intentionally carries 12 monthly values instead of one annual-equivalent scalar.
    /// </summary>
    public static Iso52016ElementInput StrictGround(
        string elementId,double areaSquareMetres,double effectiveThermalResistanceSquareMetreKelvinPerWatt,
        double groundLayerThermalResistanceSquareMetreKelvinPerWatt,double virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt,
        double arealHeatCapacityJoulesPerSquareMetreKelvin,double groundArealHeatCapacityJoulesPerSquareMetreKelvin,
        Iso52016MassDistributionClass massClass,IReadOnlyList<double> virtualGroundTemperaturesCelsiusByMonth,double hci,double hri)
        => new(elementId,Iso52016ElementKind.StrictGround,areaSquareMetres,effectiveThermalResistanceSquareMetreKelvinPerWatt,null,
            arealHeatCapacityJoulesPerSquareMetreKelvin,massClass,0,0,hci,hri,0,0,0,$"GROUND:{elementId}",
            virtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt,groundLayerThermalResistanceSquareMetreKelvinPerWatt,
            groundArealHeatCapacityJoulesPerSquareMetreKelvin,virtualGroundTemperaturesCelsiusByMonth,Iso52016Standard.Source("6.5.7.3 / 6.5.8.2",note:"Strict ground-node input supplied by ISO 13370 integration adapter"));

    /// <summary>
    /// Binds a completed generic ISO 13370 ground-performance payload to the ISO 52016 strict node route.
    /// The adapter fails closed unless the ISO 13370 payload contains effective floor resistance, virtual-layer
    /// resistance and all 12 virtual-ground temperatures. The fixed 0.5 m ground-layer R and capacity are
    /// derived from the typed ISO 13370 ground properties, not re-authored as ISO 52016 constants.
    /// </summary>
    public static Iso52016ElementInput StrictGroundFromIso13370(
        string elementId,EpbGroundThermalPerformance performance,EpbGroundProperties groundProperties,
        double arealHeatCapacityJoulesPerSquareMetreKelvin,Iso52016MassDistributionClass massClass,double hci,double hri)
    {
        ArgumentNullException.ThrowIfNull(performance);
        ArgumentNullException.ThrowIfNull(groundProperties);
        var rEff=performance.EffectiveFloorResistanceSquareMetreKelvinPerWatt
            ?? throw new InvalidOperationException("ISO 13370 -> ISO 52016 strict-ground binding requires EffectiveFloorResistanceSquareMetreKelvinPerWatt.");
        var rVi=performance.VirtualLayerResistanceSquareMetreKelvinPerWatt
            ?? throw new InvalidOperationException("ISO 13370 -> ISO 52016 strict-ground binding requires Annex-F VirtualLayerResistanceSquareMetreKelvinPerWatt.");
        var thetaVi=performance.VirtualGroundTemperaturesCelsius
            ?? throw new InvalidOperationException("ISO 13370 -> ISO 52016 strict-ground binding requires 12 Annex-F VirtualGroundTemperaturesCelsius.");
        if(thetaVi.Count!=12) throw new InvalidOperationException($"ISO 13370 virtual-ground temperature vector must contain 12 months, got {thetaVi.Count}.");
        if(!(groundProperties.ThermalConductivityWattsPerMetreKelvin>0) || !(groundProperties.VolumetricHeatCapacityJoulesPerCubicMetreKelvin>0))
            throw new InvalidOperationException("ISO 13370 ground properties must contain positive thermal conductivity and volumetric heat capacity.");
        var rGr=0.5/groundProperties.ThermalConductivityWattsPerMetreKelvin;
        var kGr=0.5*groundProperties.VolumetricHeatCapacityJoulesPerCubicMetreKelvin;
        return StrictGround(elementId,performance.AreaSquareMetres,rEff,rGr,rVi,arealHeatCapacityJoulesPerSquareMetreKelvin,kGr,massClass,thetaVi,hci,hri);
    }

    /// <summary>
    /// Materializes EN 16798-1 Annex-C/project profile temperature and sensible-gain vectors only.
    /// Ventilation remains deliberately excluded: EN 16798 requirement airflow is not actual airflow and must not be converted to ISO 52016 Hve here.
    /// </summary>
    public static Iso52016UseProfileVectors FromEn16798Profile(
        string profileId, DateTimeOffset firstHour, int totalHours, double zoneFloorAreaSquareMetres, IEpbOperationalCalendar? calendar=null)
    {
        if(totalHours<=0)throw new ArgumentOutOfRangeException(nameof(totalHours));
        if(!(zoneFloorAreaSquareMetres>0))throw new ArgumentOutOfRangeException(nameof(zoneFloorAreaSquareMetres));
        var heat=new double[totalHours];var cool=new double[totalHours];var gains=new double[totalHours];
        for(var i=0;i<totalHours;i++)
        {
            var t=firstHour.AddHours(i);var state=En16798Schedules.MaterializeHour(profileId,DateOnly.FromDateTime(t.DateTime),t.Hour+1,calendar);
            heat[i]=state.MinOperativeTemperatureC ?? throw new InvalidOperationException($"EN 16798 profile '{profileId}' has no minimum operative temperature at {t}.");
            cool[i]=state.MaxOperativeTemperatureC ?? throw new InvalidOperationException($"EN 16798 profile '{profileId}' has no maximum operative temperature at {t}.");
            gains[i]=zoneFloorAreaSquareMetres*((state.OccupantsDryGainWm2??0)+(state.AppliancesGainWm2??0)+(state.LightingGainWm2??0));
        }
        return new(heat,cool,gains,new[]{"EN 16798 ventilation requirement intentionally not mapped to actual ISO 52016 ventilation heat transfer. Supply actual Hve from ISO 13789/airflow-system preprocessing."});
    }

    /// <summary>Combines orientation-specific ISO 52010-1 results with explicit actual ventilation and EN 16798/project use vectors.</summary>
    public static Iso52016HourlyBoundaryInput FromIso52010AndUseProfile(
        IReadOnlyDictionary<string,Iso52010ClimateResult> climateByOrientation,
        Iso52016UseProfileVectors use,
        IReadOnlyList<double> ventilationHeatTransferCoefficientWattsPerKelvin,
        IReadOnlyList<double>? supplyAirTemperatureCelsius=null)
    {
        if(climateByOrientation is null||climateByOrientation.Count==0)throw new ArgumentException("At least one ISO 52010 orientation result is required.",nameof(climateByOrientation));
        var first=climateByOrientation.First().Value;var n=first.Hourly.Count;
        if(n==0)throw new InvalidOperationException("ISO 52010 hourly result is empty.");
        foreach(var pair in climateByOrientation)
        {
            if(pair.Value.Hourly.Count!=n)throw new InvalidOperationException("All ISO 52010 orientation results must use the same time axis.");
            for(var i=0;i<n;i++)if(pair.Value.Hourly[i].Timestamp!=first.Hourly[i].Timestamp)throw new InvalidOperationException($"ISO 52010 orientation time-axis mismatch at index {i}.");
        }
        if(use.HeatingSetpointCelsius.Count!=n||use.CoolingSetpointCelsius.Count!=n||use.InternalHeatGainsWatts.Count!=n)throw new InvalidOperationException("EN 16798/project use-profile vectors must match the ISO 52010 hourly time axis.");
        if(ventilationHeatTransferCoefficientWattsPerKelvin.Count!=n)throw new InvalidOperationException("Actual ventilation Hve vector must match the ISO 52010 hourly time axis.");
        var outdoor=first.Hourly.Select(x=>x.DryBulbTemperatureC).ToArray();
        var supply=supplyAirTemperatureCelsius?.ToArray()??outdoor.ToArray();
        if(supply.Length!=n)throw new InvalidOperationException("Supply-air temperature vector must match climate time axis.");
        var solar=climateByOrientation.ToDictionary(k=>k.Key,v=>(IReadOnlyList<double>)v.Value.Hourly.Select(x=>x.ShadedTotalIrradianceWm2).ToArray(),StringComparer.Ordinal);
        var duration=Enumerable.Repeat(3600d,n).ToArray();
        var months=first.Hourly.Select(x=>x.Timestamp.Month).ToArray();
        return new(duration,outdoor,supply,ventilationHeatTransferCoefficientWattsPerKelvin.ToArray(),use.InternalHeatGainsWatts,use.HeatingSetpointCelsius,use.CoolingSetpointCelsius,solar,months);
    }

    public static Iso52016ZoneInput ZoneFromIso13789(
        string zoneId,double usefulFloorAreaSquareMetres,double internalEnvironmentHeatCapacityJoulesPerKelvin,
        Iso13789M22Handoff handoff,double internalGainsConvectiveFraction=0.4,double solarGainsConvectiveFraction=0.1,
        double heatingEmissionConvectiveFraction=1,double coolingEmissionConvectiveFraction=1,double maximumHeatingPowerWatts=100000,double maximumCoolingPowerWatts=100000)
        => new(zoneId,usefulFloorAreaSquareMetres,internalEnvironmentHeatCapacityJoulesPerKelvin,handoff.Aggregate.ThermalBridgeContributionWattsPerKelvin,
            internalGainsConvectiveFraction,solarGainsConvectiveFraction,heatingEmissionConvectiveFraction,coolingEmissionConvectiveFraction,maximumHeatingPowerWatts,maximumCoolingPowerWatts);

    public static IReadOnlyList<double> ConstantActualVentilationFromIso13789(Iso13789M22Handoff handoff,int hours)
    {
        if(hours<=0)throw new ArgumentOutOfRangeException(nameof(hours));
        return Enumerable.Repeat(handoff.Aggregate.VentilationWattsPerKelvin,hours).ToArray();
    }
}
