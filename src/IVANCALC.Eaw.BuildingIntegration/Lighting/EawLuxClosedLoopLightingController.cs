using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Output contract shared with the pre-existing relative SIA controller.
/// Solver preview calls may repeat; only CommitStep can update persistent state.</summary>
public interface IEawHourlyLightingController : IIso52016HourlyInternalGainsController
{
    double LastBaselineFactor { get; }
    double LastResolvedFactor { get; }
    double? LastCurrentVisibleTransmittance { get; }
    bool LastAdjusted { get; }
    double? LastDeskIlluminanceLux { get; }
    double? LastArtificialIlluminanceLux { get; }
    bool LastLightOn { get; }
    void CommitAcceptedHour();
}

/// <summary>
/// WP-01.4 R1: one sourced task-plane illuminance signal after the accepted solar-protection
/// state; binary 0/100 switching by default, optional calibrated dimming or independent
/// 0/100 switching groups. No gTot-to-tauV substitution, no implicit occupancy fractional dimming,
/// no power-to-lux linearity unless a supplied photometric power curve explicitly supports it.
/// The ISO 52016-3 Eq.(2)/(4) route is simplified task-plane illuminance for a SINGLE
/// representative transparent element, not detailed Rhino ray-traced daylight/EN15193 Annex F.9.
/// </summary>
public sealed class EawLuxClosedLoopLightingController : IEawHourlyLightingController
{
    private readonly EpbLightingRuntimeControl _control;
    private readonly bool _dimmingAvailable;
    private readonly double _maximumLightingHeatGainW;
    private readonly double _previousLightingHeatGainW;
    private readonly bool _occupied;
    private readonly bool _previousOn;
    private Iso52016ElementInput? _window;
    private bool _previewOn;

    public EawLuxClosedLoopLightingController(EpbLightingRuntimeControl control,
        bool dimmingAvailable,double previousLightingHeatGainW,double maximumLightingHeatGainW,
        bool occupied,bool previousOn=false)
    {
        ArgumentNullException.ThrowIfNull(control);control.Validate();
        if(control.Kind!=EpbLightingRuntimeControlKind.IlluminanceClosedLoop)
            throw new InvalidOperationException("WP014-R1-HOLD: requires ILLUMINANCE_CLOSED_LOOP rather than source-relative tau-v.");
        if(!double.IsFinite(previousLightingHeatGainW)||previousLightingHeatGainW<0||
           !double.IsFinite(maximumLightingHeatGainW)||maximumLightingHeatGainW<=0)
            throw new ArgumentOutOfRangeException(nameof(maximumLightingHeatGainW));
        if(dimmingAvailable && control.DimmingCurve is null)
            throw new InvalidOperationException("WP014-R1-HOLD: dimming YES needs measured/manufacturer output-to-power curve.");
        if(dimmingAvailable && control.SwitchingGroups is not null)
            throw new InvalidOperationException("WP014-R1-HOLD: simultaneous dimming plus stepped switch groups not qualified.");
        if(!dimmingAvailable && control.DimmingCurve is not null)
            throw new InvalidOperationException("WP014-R1-HOLD: dimming curve provided although installed dimming=NO.");
        _control=control;_dimmingAvailable=dimmingAvailable;
        _maximumLightingHeatGainW=maximumLightingHeatGainW;
        _previousLightingHeatGainW=previousLightingHeatGainW;
        _occupied=occupied;_previousOn=previousOn;
    }

    /// <summary>Electrical-equivalent full-on input used by this controller.
    /// This is the EFFECTIVE rated input chosen by the caller; independent
    /// agreement with Zone Manager connected-power data is a separate gate.</summary>
    public double RatedElectricalInputWatts => _maximumLightingHeatGainW;
    // Legacy/SIA baseline heat may exceed the independently authored installed
    // electrical rating; replacing that source is valid and must NEVER inflate
    // actual luminaire capacity. Keep the diagnostic fraction bounded.
    public double LastBaselineFactor => Math.Clamp(_previousLightingHeatGainW/_maximumLightingHeatGainW,0,1);
    public double LastResolvedFactor { get; private set; }
    public double? LastCurrentVisibleTransmittance { get; private set; }
    public bool LastAdjusted => Math.Abs(LastResolvedFactor-LastBaselineFactor)>1e-12;
    public double? LastDeskIlluminanceLux { get; private set; }
    public double? LastArtificialIlluminanceLux { get; private set; }
    public bool LastLightOn => _previewOn;
    public bool? CommittedOn { get; private set; }
    public int CommitCount { get; private set; }

    public void BeginSimulation(Iso52016HourlySolverInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var id=_control.DeskIlluminanceModel!.TransparentElementId;
        var matching=input.Elements.Where(x=>string.Equals(x.ElementId,id,StringComparison.Ordinal)).ToArray();
        if(matching.Length!=1 || matching[0].Kind!=Iso52016ElementKind.TransparentExterior)
            throw new InvalidOperationException("WP014-R1-HOLD: modeled desk window must resolve to one transparent exterior element: "+id);
        _window=matching[0];
    }

    public double ResolveInternalHeatGainsWatts(Iso52016HourlyInternalGainsObservation observation)
    {
        var window=_window??throw new InvalidOperationException("WP014-R1-HOLD: controller BeginSimulation missing.");
        double tau=window.DaylightTransmittance??throw new InvalidOperationException("WP014-R1-HOLD: source window has no tau-v.");
        if(observation.DetailedTransparentStates?.TryGetValue(window.ElementId,out var detailed)==true)
            tau=detailed.DaylightTransmittance;
        else if(observation.SimplifiedTransparentStates?.TryGetValue(window.ElementId,out var simple)==true)
            tau=simple.DaylightTransmittance;
        if(!double.IsFinite(tau)||tau is <0 or >1)
            throw new InvalidOperationException("WP014-R1-HOLD: actual optical state lacks valid tau-v.");
        LastCurrentVisibleTransmittance=tau;
        if(!observation.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(window.SolarOrientationId,out var irradiance) ||
            !double.IsFinite(irradiance) || irradiance<0)
            throw new InvalidOperationException("WP014-R1-HOLD: no sourced current-hour irradiance for window orientation.");
        var cal=_control.DeskIlluminanceModel!;
        var external=Iso52016Part3Equations.Formula2ExternalIlluminance(irradiance,cal.LuminousEfficacyLumensPerWatt);
        var daylight=Iso52016Part3Equations.Formula4InternalDeskIlluminance(external,tau,
            cal.HeightAboveOneMetre,cal.DaylightCoefficientPerMetre,cal.DaylightOffsetLux);
        LastDeskIlluminanceLux=daylight;
        var (fraction,delivered)=ResolvePower(_control,_dimmingAvailable,_occupied,_previousOn,daylight);
        LastResolvedFactor=fraction;
        LastArtificialIlluminanceLux=delivered;
        _previewOn=fraction>1e-12;
        // Existing solver uses 40%/60% intrinsic convective/radiant split for gains
        // managed through this controller. Standby remains in system-owned extra heat.
        var nonLighting=observation.BaseInternalHeatGainsWatts-_previousLightingHeatGainW;
        if(nonLighting<-1e-8)throw new InvalidOperationException("WP014-R1-HOLD: lighting owner exceeds base gain.");
        return Math.Max(0,nonLighting)+_maximumLightingHeatGainW*fraction;
    }

    // The thermal solver can be called repeatedly during the human/moisture Picard loop.
    // This callback MUST NOT update the external controller's persistent state.
    public void CommitStep(Iso52016HourlyInternalGainsObservation finalObservation,double signedLoadWatts) { }

    public void CommitAcceptedHour()
    {
        if(CommitCount!=0)throw new InvalidOperationException("WP014-R1-HOLD: accepted lighting state committed twice.");
        CommittedOn=_previewOn;CommitCount++;
    }

    /// <summary>Shared pure actuator policy for sourced work-plane daylight, with no thermal ownership.</summary>
    public static (double PowerFraction,double ArtificialLux) ResolvePower(EpbLightingRuntimeControl control,
        bool dimmingAvailable,bool occupied,bool previousOn,double daylight)
    {
        if(!double.IsFinite(daylight)||daylight<0)throw new ArgumentOutOfRangeException(nameof(daylight));
        // Occupancy is a Boolean demand signal here, NOT a fractional power multiplier.
        var deficit=control.TargetIlluminanceLux-daylight;
        var needed=occupied?Math.Max(0,deficit):0;
        var shouldOn=occupied && (deficit>control.SwitchOnDeficitLux ||
            (previousOn && deficit> -control.SwitchOffSurplusLux));
        if(!shouldOn)needed=0;
        double fraction,delivered;
        if(needed<=0){fraction=0;delivered=0;}
        else if(dimmingAvailable)
        {
            var lightFraction=Math.Clamp(needed/control.RatedArtificialIlluminanceLux!.Value,0,1);
            fraction=MapElectricalPower(control.DimmingCurve!,lightFraction);
            fraction=Math.Clamp(Math.Max(fraction,control.MinimumPowerFraction),0,1);
            delivered=control.RatedArtificialIlluminanceLux.Value*LightOutputAtPower(control.DimmingCurve!,fraction);
        }
        else if(control.SwitchingGroups is { Count:>0 } groups)
        {
            double actualLux=0,actualPower=0;
            foreach(var group in groups)
            {
                if(actualLux>=needed-1e-9)break;
                actualLux+=group.LuxContribution;
                actualPower+=group.ElectricalCapacityFraction;
            }
            fraction=Math.Clamp(actualPower,0,1);delivered=actualLux;
        }
        else
        {
            fraction=1;delivered=control.RatedArtificialIlluminanceLux!.Value;
        }
        return (fraction,delivered);
    }

    private static double MapElectricalPower(IReadOnlyList<EpbLightingDimmingPoint> c,double output)
    {
        for(var i=1;i<c.Count;i++) if(output<=c[i].LightOutputFraction)
        {
            var a=c[i-1];var b=c[i];
            return a.ElectricalPowerFraction+(output-a.LightOutputFraction)*
                (b.ElectricalPowerFraction-a.ElectricalPowerFraction)/(b.LightOutputFraction-a.LightOutputFraction);
        }
        return 1;
    }
    private static double LightOutputAtPower(IReadOnlyList<EpbLightingDimmingPoint> c,double power)
    {
        for(var i=1;i<c.Count;i++) if(power<=c[i].ElectricalPowerFraction)
        {
            var a=c[i-1];var b=c[i];
            if(b.ElectricalPowerFraction-a.ElectricalPowerFraction<1e-12)return b.LightOutputFraction;
            return a.LightOutputFraction+(power-a.ElectricalPowerFraction)*
                (b.LightOutputFraction-a.LightOutputFraction)/(b.ElectricalPowerFraction-a.ElectricalPowerFraction);
        }
        return 1;
    }
}
