using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EAW runtime interpretation of the daylight intent in the user-supplied SIA2024 profile generator.
/// It is deliberately relative: the source-derived SIA artificial-light schedule remains the baseline,
/// and a reduction of current visible transmittance below the source reference can only add lighting.
/// Solar irradiance is used only as a daylight-availability gate; no W/m²-to-lux conversion is invented.
/// </summary>
public sealed class EawSiaDaylightResponsiveLightingController : IEawHourlyLightingController
{
    private readonly double _baseLightingHeatGainWatts;
    private readonly double _maximumLightingHeatGainWatts;
    private readonly EpbLightingRuntimeControl _control;
    private readonly double _availabilityFactor;
    private IReadOnlyList<Iso52016ElementInput> _transparent=Array.Empty<Iso52016ElementInput>();

    public EawSiaDaylightResponsiveLightingController(
        double baseLightingHeatGainWatts,
        double maximumLightingHeatGainWatts,
        EpbLightingRuntimeControl control,
        double availabilityFactor = 1d)
    {
        if(!double.IsFinite(baseLightingHeatGainWatts)||baseLightingHeatGainWatts<0d) throw new ArgumentOutOfRangeException(nameof(baseLightingHeatGainWatts));
        if(!double.IsFinite(maximumLightingHeatGainWatts)||maximumLightingHeatGainWatts<0d) throw new ArgumentOutOfRangeException(nameof(maximumLightingHeatGainWatts));
        control.Validate();
        if(!double.IsFinite(availabilityFactor)||availabilityFactor is <0d or >1d) throw new ArgumentOutOfRangeException(nameof(availabilityFactor));
        _availabilityFactor=availabilityFactor;
        _baseLightingHeatGainWatts=baseLightingHeatGainWatts;
        _maximumLightingHeatGainWatts=maximumLightingHeatGainWatts;
        _control=control;
    }

    public double LastBaselineFactor { get; private set; }
    public double LastResolvedFactor { get; private set; }
    public double? LastCurrentVisibleTransmittance { get; private set; }
    public bool LastDaylightAvailable { get; private set; }
    public double? LastDeskIlluminanceLux => null;
    public double? LastArtificialIlluminanceLux => null;
    public bool LastLightOn => LastResolvedFactor>1e-12;
    public bool LastAdjusted => LastResolvedFactor>LastBaselineFactor+1e-12;

    public void BeginSimulation(Iso52016HourlySolverInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _transparent=input.Elements.Where(x=>x.Kind==Iso52016ElementKind.TransparentExterior).ToArray();
    }

    public double ResolveInternalHeatGainsWatts(Iso52016HourlyInternalGainsObservation observation)
    {
        var baseTotal=observation.BaseInternalHeatGainsWatts;
        if(_maximumLightingHeatGainWatts<=1e-12 || _availabilityFactor<=1e-12 || _transparent.Count==0)
        {
            LastBaselineFactor=_maximumLightingHeatGainWatts>0d?Math.Clamp(_baseLightingHeatGainWatts/_maximumLightingHeatGainWatts,0d,1d):0d;
            LastResolvedFactor=LastBaselineFactor;
            LastCurrentVisibleTransmittance=null;
            LastDaylightAvailable=false;
            return baseTotal;
        }

        LastBaselineFactor=Math.Clamp(_baseLightingHeatGainWatts/_maximumLightingHeatGainWatts,0d,1d);
        LastDaylightAvailable=_transparent.Any(e=>observation.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(e.SolarOrientationId,out var irr)&&irr>1e-9);
        LastCurrentVisibleTransmittance=AreaWeightedVisibleTransmittance(observation);
        var reference=_control.ReferenceVisibleTransmittance;
        if(!LastDaylightAvailable || reference is not >0d || LastCurrentVisibleTransmittance is null)
        {
            LastResolvedFactor=LastBaselineFactor;
            return baseTotal;
        }

        // The source SIA schedule already represents artificial-light need for its reference façade/daylight assumptions.
        // Therefore only a loss of visible transmittance is corrected here; improved transmittance never reduces the baseline.
        var relative=Math.Clamp(LastCurrentVisibleTransmittance.Value/reference.Value,0d,1d);
        var daylightLoss=1d-relative;
        var upper=Math.Clamp(Math.Max(LastBaselineFactor,_availabilityFactor),LastBaselineFactor,1d);
        var requested=LastBaselineFactor+(upper-LastBaselineFactor)*daylightLoss;
        LastResolvedFactor=Math.Clamp(requested,Math.Max(LastBaselineFactor,Math.Min(_control.MinimumPowerFraction,upper)),upper);
        var resolvedLighting=_maximumLightingHeatGainWatts*LastResolvedFactor;
        var nonLighting=Math.Max(0d,baseTotal-_baseLightingHeatGainWatts);
        return nonLighting+resolvedLighting;
    }

    public void CommitStep(Iso52016HourlyInternalGainsObservation finalObservation,double signedLoadWatts) { }
    public void CommitAcceptedHour() { }

    private double? AreaWeightedVisibleTransmittance(Iso52016HourlyInternalGainsObservation observation)
    {
        double weighted=0d,area=0d;
        foreach(var element in _transparent)
        {
            double? tv=null;
            if(observation.DetailedTransparentStates is not null && observation.DetailedTransparentStates.TryGetValue(element.ElementId,out var detailed)) tv=detailed.DaylightTransmittance;
            else if(observation.SimplifiedTransparentStates is not null && observation.SimplifiedTransparentStates.TryGetValue(element.ElementId,out var simple)) tv=simple.DaylightTransmittance;
            else tv=element.DaylightTransmittance;
            if(tv is null || !double.IsFinite(tv.Value)) continue;
            weighted+=element.AreaSquareMetres*tv.Value;
            area+=element.AreaSquareMetres;
        }
        return area>1e-12?weighted/area:null;
    }
}
