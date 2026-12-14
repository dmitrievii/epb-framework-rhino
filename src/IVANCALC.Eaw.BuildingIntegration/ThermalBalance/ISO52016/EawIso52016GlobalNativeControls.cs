using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// One physically owned same-hour preview of EXISTING simple ISO 52016-3
/// shading and WP-01.4 R1 desk-lux electric lighting. Reuses the native
/// controllers and records separate dynamic solar gTot and visible tau-v;
/// gTot NEVER substitutes for tau-v. All provisional states are owned by
/// this hour and no controller commits during Picard trials.
/// This is not an Annex F.9 ray-traced daylight model and does not execute
/// the advanced Stage E adaptive controller family.
/// </summary>
public sealed class EawIso52016GlobalNativeControls : IIso52016IterativeMultizoneHourSource
{
    public sealed record LightingHour(double DeskLux,double ArtificialLux,
        double ElectricPowerFraction,double HeatWatts,bool On)
    {
        // Actual electrical rating used by the native controller. It may be
        // larger than the frozen connected-power specification if the latter
        // conflicts with a larger original SIA heat gain; R7 must retain this
        // discrepancy rather than silently certifying the H5059 energy.
        public double EffectiveRatedInputWatts {get;init;}
    }

    private readonly IIso52016IterativeMultizoneHourSource _inner;
    private readonly EawIso52016HourlyMaterialization _mat;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<EawSimpleSolarProtectionRuntimeState>> _shade;
    private readonly IReadOnlyDictionary<string,EpbLightingRuntimeControl> _lightDefinitions;
    private readonly Dictionary<string,bool> _previousOn=new(StringComparer.Ordinal);
    private readonly Dictionary<string,EawLuxClosedLoopLightingController> _lightThisHour=new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string,Iso52016MultizoneZoneSource>? _base;
    private IReadOnlyDictionary<string,LightingHour>? _lastLighting;
    private Iso52016MultizoneHourPreview? _preparedAcceptedControl;
    private int _next;
    public Iso52016CoupledHourSettings CoupledSettings=>_inner.CoupledSettings;
    public IReadOnlyCollection<string> ControlledLightingZoneIds=>_lightDefinitions.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    public List<IReadOnlyDictionary<string,LightingHour>> AcceptedLightingByHour {get;}=new();
    public List<IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>>> AcceptedSolarByHour {get;}=new();

    public EawIso52016GlobalNativeControls(IIso52016IterativeMultizoneHourSource inner,
        EawIso52016HourlyMaterialization materialization)
    {
        _inner=inner??throw new ArgumentNullException(nameof(inner));
        _mat=materialization??throw new ArgumentNullException(nameof(materialization));
        var model=_mat.ResolvedModel;
        var shading=new Dictionary<string,List<EawSimpleSolarProtectionRuntimeState>>(StringComparer.Ordinal);
        foreach(var opening in model.BuildingModel.Openings)
        {
            var ov=model.ConstructionContext.WindowOverride(opening.OpeningId);
            if(ov is null ||string.Equals(ov.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase))continue;
            var mode=EawSimpleSolarProtectionReferenceControl.Normalize(ov.SolarProtectionHourlyControl);
            if(mode==EawSimpleSolarProtectionReferenceControl.Off)continue;
            if(!_mat.InputsByZoneId.TryGetValue(opening.ZoneId,out var z))
                throw new InvalidOperationException("WP05-R6-HOLD: source window has no zone: "+opening.OpeningId);
            var element=z.Elements.SingleOrDefault(e=>e.ElementId=="WIN:"+opening.OpeningId &&
                e.Kind==Iso52016ElementKind.TransparentExterior)
                ??throw new InvalidOperationException("WP05-R6-HOLD: no genuine matched ISO window: "+opening.OpeningId);
            if(!shading.TryGetValue(opening.ZoneId,out var list))shading[opening.ZoneId]=list=new();
            list.Add(new EawSimpleSolarProtectionRuntimeState(opening.OpeningId,element,ov));
        }
        _shade=shading.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EawSimpleSolarProtectionRuntimeState>)x.Value,
            StringComparer.Ordinal);
        var lighting=new Dictionary<string,EpbLightingRuntimeControl>(StringComparer.Ordinal);
        foreach(var (zone,input) in _mat.InputsByZoneId)
        {
            var sys=model.SystemOwnership.ByZoneId[zone];
            var op=model.OperatingContextByZoneId[zone].OperatingProfile;
            var chosen=op.LightingRuntimeControl;
            var requested=chosen?.Kind is EpbLightingRuntimeControlKind.DaylightResponsive or
                EpbLightingRuntimeControlKind.IlluminanceClosedLoop ||sys.LightingDaylightDeskModel is not null;
            if(!requested)continue;
            if(!sys.LightingSystemAssigned || chosen is null ||
               (sys.LightingDaylightDeskModel??chosen.DeskIlluminanceModel) is null ||
               (sys.LightingRatedArtificialIlluminanceLux??chosen.RatedArtificialIlluminanceLux) is null)
                throw new InvalidOperationException("WP05-R6-HOLD: daylight control needs authored desk lux and actual installed lighting: "+zone);
            var full=chosen with{
                Kind=EpbLightingRuntimeControlKind.IlluminanceClosedLoop,
                DeskIlluminanceModel=sys.LightingDaylightDeskModel??chosen.DeskIlluminanceModel,
                RatedArtificialIlluminanceLux=sys.LightingRatedArtificialIlluminanceLux??chosen.RatedArtificialIlluminanceLux,
                DimmingCurve=sys.LightingDimmingCurve??chosen.DimmingCurve,
                SwitchingGroups=sys.LightingSwitchingGroups??chosen.SwitchingGroups};
            full.Validate();
            if(input.Elements.Count(e=>e.ElementId==full.DeskIlluminanceModel!.TransparentElementId &&
                e.Kind==Iso52016ElementKind.TransparentExterior)!=1)
                throw new InvalidOperationException("WP05-R6-HOLD: authored desk sensor refers to missing/ambiguous window: "+zone);
            if(!_mat.BaseLightingHeatGainWattsByZoneId.TryGetValue(zone,out var series)||
               series.Count!=input.Boundary.Count)
                throw new InvalidOperationException("WP05-R6-HOLD: source lighting baseline absent: "+zone);
            _previousOn.Add(zone,false);
            lighting.Add(zone,full);
        }
        _lightDefinitions=lighting;
        if(_shade.Count==0&&lighting.Count==0)
            throw new InvalidOperationException("WP05-R6-HOLD: no real controls to qualify");
    }
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next||_base is not null)
            throw new InvalidOperationException("WP05-R6-HOLD: duplicate/noncausal native controls preview");
        var basePreview=_inner.Preview(hour,previousAirCelsius);
        basePreview.Validate(hour,_mat.InputsByZoneId.Keys.ToArray());
        _base=basePreview.ByZone;
        _lightThisHour.Clear();
        foreach(var (zone,definition) in _lightDefinitions)
        {
            var input=_mat.InputsByZoneId[zone];var sys=_mat.ResolvedModel.SystemOwnership.ByZoneId[zone];
            var model=_mat.ResolvedModel;
            var physicalZone=model.BuildingModel.Zones.Single(z=>z.ZoneId==zone);
            var profile=model.OperatingContextByZoneId[zone].OperatingProfile;
            var oldW=_mat.BaseLightingHeatGainWattsByZoneId[zone][hour];
            // R7: Installed electrical capacity is exclusively authored in the
            // frozen system contract. A larger historical SIA heat-gain input
            // is removed and REPLACED; it cannot increase physical lamp rating.
            var connected=sys.LightingSpecificConnectedPowerWattsPerSquareMetre;
            if(connected is not >0 || !double.IsFinite(connected.Value) ||
               oldW<0 || !double.IsFinite(oldW) ||
               input.Boundary.InternalHeatGainsWatts[hour]+1e-7<oldW)
                throw new InvalidOperationException("WP05-R7-LIGHTING-RATING-HOLD: no source-exact installed rating or original gain: "+zone);
            var max=connected.Value*physicalZone.FloorAreaM2;
            var operating=_mat.OperatingStatesByZoneId[zone][hour];
            var available=definition.SourceAvailability24 is { Count:24 } a
                ?a[operating.SourceHour1To24-1]:operating.OccupancyFactor;
            if(!double.IsFinite(available)||available<0)
                throw new InvalidOperationException("WP05-R6-HOLD: invalid occupancy lighting-control signal");
            var controller=new EawLuxClosedLoopLightingController(definition,
                sys.LightingDimmingAvailable??false,oldW,max,available>1e-12,_previousOn[zone]);
            controller.BeginSimulation(input);
            _lightThisHour.Add(zone,controller);
        }
        return Overlay(hour,previousAirCelsius,previousAirCelsius,_base);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(hour!=_next||_base is null||iteration<1)
            throw new InvalidOperationException("WP05-R6-HOLD: uncontrolled trial in native controllers");
        var source=_inner.PreviewCandidate(hour,previousAcceptedAirCelsius,provisionalAirCelsius,
            provisionalMeanRadiantCelsius,iteration);
        return Overlay(hour,provisionalAirCelsius,provisionalMeanRadiantCelsius,source.ByZone);
    }
    private Iso52016MultizoneHourPreview Overlay(int hour,
        IReadOnlyDictionary<string,double> air,IReadOnlyDictionary<string,double> mrt,
        IReadOnlyDictionary<string,Iso52016MultizoneZoneSource> source)
    {
        Iso52016RuntimeObservation.Emit(hour,0,"controls.overlay.same_hour","solar_lighting",
            quantity:"zones",value:air.Count,evidence:"PROVISIONAL_TEMPERATURE_SHADING_DAYLIGHT");
        Iso52016RuntimeObservation.Emit(hour,0,"controls.activation","solar_lighting",
            quantity:"activeShadingZones",value:_shade.Count);
        Iso52016RuntimeObservation.Emit(hour,0,"controls.activation","solar_lighting",
            quantity:"activeLightingZones",value:_lightDefinitions.Count);
        var outZones=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        var lighting=new Dictionary<string,LightingHour>(StringComparer.Ordinal);
        foreach(var (zone,thermal) in source)
        {
            var input=_mat.InputsByZoneId[zone];
            var states=new Dictionary<string,Iso52016HourlyTransparentState>(StringComparer.Ordinal);
            var solar=new Dictionary<string,double>(StringComparer.Ordinal);
            if(_shade.TryGetValue(zone,out var shade))
            {
                foreach(var controller in shade)
                {
                    var elem=input.Elements.Single(e=>e.ElementId==controller.ElementId);
                    if(!input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(elem.SolarOrientationId,out var series) ||
                       !double.IsFinite(series[hour])||series[hour]<0)
                        throw new InvalidOperationException("WP05-R6-HOLD: no authentic window irradiance for blinds");
                    var closed=controller.Resolve(series[hour],.5*(air[zone]+mrt[zone]));
                    if(closed)
                    {
                        if(_lightDefinitions.TryGetValue(zone,out var l) &&
                           l.DeskIlluminanceModel!.TransparentElementId==elem.ElementId &&
                           controller.ActiveDaylightTransmittance is null)
                            throw new InvalidOperationException("WP05-R6-HOLD: blinds/lux require actual activated tau-v");
                        var active=controller.ActiveState();states.Add(elem.ElementId,active);
                        solar.Add(elem.ElementId,active.TotalSolarEnergyTransmittance);
                    }
                    else solar.Add(elem.ElementId,controller.OpenSolarEnergyTransmittance);
                }
            }
            var conv=thermal.AdditionalConvectiveHeatWatts;
            var rad=thermal.AdditionalRadiantHeatWatts;
            if(_lightThisHour.TryGetValue(zone,out var luminaire))
            {
                var obs=new Iso52016HourlyControlObservation(hour,
                    input.Boundary.OutdoorAirTemperatureCelsius[hour],.5*(air[zone]+mrt[zone]),air[zone],mrt[zone],0);
                var incident=input.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre
                    .ToDictionary(x=>x.Key,x=>x.Value[hour],StringComparer.Ordinal);
                var old=_mat.BaseLightingHeatGainWattsByZoneId[zone][hour];
                var newW=luminaire.ResolveInternalHeatGainsWatts(new Iso52016HourlyInternalGainsObservation(
                    hour,old,obs,states,null,incident));
                var delta=newW-old;
                conv+=input.Zone.InternalGainsConvectiveFraction*delta;
                rad+=(1-input.Zone.InternalGainsConvectiveFraction)*delta;
                lighting.Add(zone,new LightingHour(luminaire.LastDeskIlluminanceLux??double.NaN,
                    luminaire.LastArtificialIlluminanceLux??double.NaN,luminaire.LastResolvedFactor,
                    newW,luminaire.LastLightOn){EffectiveRatedInputWatts=luminaire.RatedElectricalInputWatts});
            }
            outZones.Add(zone,thermal with{
                AdditionalConvectiveHeatWatts=conv,
                AdditionalRadiantHeatWatts=rad,
                SolarTransmittanceByElementId=solar.Count>0?solar:null,
                Provenance=thermal.Provenance+";MODEL:ISO52016-3:SIMPLE_BLINDS;MODEL:WP014R1:DESK_LUX"
            });
        }
        _lastLighting=lighting;
        return new(hour,outZones);
    }
    /// <summary>Prepare exact final device-power observations without advancing
    /// the nested physical source or controller history. External device identity
    /// is provided separately by frozen Zone Manager lighting bindings.</summary>
    public IReadOnlyDictionary<string,LightingHour> PrepareAcceptedLighting(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next||_base is null||_lastLighting is null)
            throw new InvalidOperationException("WP23-R3.1-HOLD: no pending lighting control state");
        var final=_inner.PreviewCandidate(hour,previousAirCelsius,
            accepted.AirTemperatureCelsius,accepted.MeanRadiantTemperatureCelsius,1);
        var control=Overlay(hour,accepted.AirTemperatureCelsius,accepted.MeanRadiantTemperatureCelsius,
            final.ByZone);
        control.Validate(hour,_mat.InputsByZoneId.Keys.ToArray());
        _preparedAcceptedControl=control;
        foreach(var lum in _lightThisHour.Values)
            if(lum.CommitCount!=0 ||!double.IsFinite(lum.LastResolvedFactor))
                throw new InvalidOperationException("WP23-R3.1-HOLD: unsafe provisional luminaire commit");
        return new Dictionary<string,LightingHour>(_lastLighting!,StringComparer.Ordinal);
    }

    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next||_base is null||_lastLighting is null)
            throw new InvalidOperationException("WP05-R6-HOLD: no accepted real global controller state");
        PrepareAcceptedLighting(hour,previousAirCelsius,accepted);
        _inner.CommitAcceptedHour(hour,previousAirCelsius,accepted);
        foreach(var l in _lightThisHour.Values)l.CommitAcceptedHour();
        foreach(var state in _shade.Values.SelectMany(s=>s))state.Commit();
        foreach(var (id,l) in _lightThisHour)_previousOn[id]=l.LastLightOn;
        Iso52016RuntimeObservation.Emit(hour,0,"controls.commit.confirmed","solar_lighting",
            quantity:"lights",value:_lightThisHour.Count);
        AcceptedLightingByHour.Add(new Dictionary<string,LightingHour>(_lastLighting!,StringComparer.Ordinal));
        AcceptedSolarByHour.Add(_preparedAcceptedControl!.ByZone.ToDictionary(x=>x.Key,
            x=>(IReadOnlyDictionary<string,double>)(x.Value.SolarTransmittanceByElementId??
                new Dictionary<string,double>(StringComparer.Ordinal)),StringComparer.Ordinal));
        _next++;_base=null;_lastLighting=null;_preparedAcceptedControl=null;_lightThisHour.Clear();
    }
}
