using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// R4: causal, physically executed EN 16798-7 / native Stage J source for
/// the same shared multizone thermal matrix. Owns exactly one pressure-network
/// dispatch per hour and exactly one post-convergence confirmation. No second
/// ventilation flow, fan electricity posting, or invented source temperature.
/// Same-hour ISO 7730 + dynamic human humidity is excluded pending the
/// independent global multi-zone fixed-point gate.
/// </summary>
public sealed class EawIso52016MultizoneTransaction : IIso52016MultizoneHourSource
{
    private readonly VentilationHourlyCouplingAdapter _stageJ;
    private readonly EawIso52016HourlyMaterialization _materialization;
    private readonly IReadOnlyDictionary<string,Iso52016HourlySolverInput> _inputs;
    private IReadOnlyDictionary<string,En16798Part7Iso52016Coupling.HourBoundary>? _pending;
    private int _next;
    private IReadOnlyDictionary<string,En16798Part7Method1Expanded.Input>? _pendingFrames;
    private IReadOnlyDictionary<string,double>? _pendingPredecessor;
    private Action<int,double,VentilationHourlyCouplingAdapter>? _beforeSupply;
    // One opt-in causal air-treatment owner. Must bind before the first hour.
    public void BindBeforeSupply(Action<int,double,VentilationHourlyCouplingAdapter> treatment)
    {
        ArgumentNullException.ThrowIfNull(treatment);
        if(_next!=0||_pending is not null||_beforeSupply is not null)
            throw new InvalidOperationException("Stage J: duplicate or late air-treatment owner");
        _beforeSupply=treatment;
    }
    private readonly Dictionary<string,List<En16798Part7Iso52016Coupling.HourBoundary>> _executed=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>> AcceptedAirflow =>
        _executed.ToDictionary(x=>x.Key,x=>(IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>)x.Value.AsReadOnly(),StringComparer.Ordinal);

    public EawIso52016MultizoneTransaction(VentilationHourlyCouplingAdapter stageJ,
        EawIso52016HourlyMaterialization materialization)
    {
        _stageJ=stageJ??throw new ArgumentNullException(nameof(stageJ));
        _materialization=materialization??throw new ArgumentNullException(nameof(materialization));
        _inputs=materialization.InputsByZoneId;
        if(_inputs.Count==0 || !_materialization.IsReady)
            throw new InvalidOperationException("WP05-R4-HOLD: not a ready global zone source");
    }

    public Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next || _pending is not null)
            throw new InvalidOperationException("WP05-R4-HOLD: noncausal or duplicate Stage J preview");
        var first=_inputs.Values.First();
        var duration=first.Boundary.DurationSeconds[hour]/3600d;
        Iso52016RuntimeObservation.Emit(hour,0,"stagej.resolve.previous_state","stagej",
            quantity:"zoneCount",value:previousAirCelsius.Count,
            evidence:"LAGGED_ACCEPTED_AIR_INPUT");
        var actual=_stageJ.ResolveHour(hour,previousAirCelsius,duration);
        _beforeSupply?.Invoke(hour,duration,_stageJ);
        _pendingFrames=actual;
        _pendingPredecessor=previousAirCelsius.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        return BuildPending(hour,previousAirCelsius,actual);
    }
    // Rebuild sensible boundaries after treatment, without a second pressure solve.
    public Iso52016MultizoneHourPreview RefreshPendingTreatment(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        Action<VentilationHourlyCouplingAdapter> treatment)
    {
        if(hour!=_next||_pending is null||_pendingFrames is null||_pendingPredecessor is null||
            previousAirCelsius.Count!=_pendingPredecessor.Count||_pendingPredecessor.Any(x=>!previousAirCelsius.TryGetValue(x.Key,out var v)||v!=x.Value)||_stageJ.HasZoneLatentSurfacePhysics)
            throw new InvalidOperationException("HF2C-HOLD: invalid pending treatment refresh");
        treatment(_stageJ);
        return BuildPending(hour,previousAirCelsius,_pendingFrames);
    }
    private Iso52016MultizoneHourPreview BuildPending(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,
        IReadOnlyDictionary<string,En16798Part7Method1Expanded.Input> actual)
    {
        var first=_inputs.Values.First();
        if(actual.Count!=_inputs.Count || _inputs.Keys.Any(z=>!actual.ContainsKey(z)))
            throw new InvalidOperationException("WP05-R4-HOLD: Stage J physical source coverage incomplete");
        var receipts=new Dictionary<string,En16798Part7Iso52016Coupling.HourBoundary>(StringComparer.Ordinal);
        var zones=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (zone,input) in _inputs)
        {
            var b=input.Boundary;
            var exterior=b.OutdoorAirTemperatureCelsius[hour];
            var supply=_stageJ.PhysicalSupplyTemperatureC(hour,zone) ?? exterior;
            // The native Stage J pressure solver reports actual mechanical mass,
            // while the untouched EN 16798-7 paths retain infiltration/wind.
            // A bare pressure-only network without a declared supply temperature
            // is NOT qualified as an AHU heating/cooling source.
            if(_stageJ.PhysicalSupplyTemperatureC(hour,zone) is null)
            {
                // The pressure-only Stage J bridge has no AHU conditioning owner.
                // Preserve the existing Zone Manager supply-control source, rather
                // than inventing a physical AHU coil or pretending outdoor supply.
                var system=_materialization.ResolvedModel.SystemOwnership.ByZoneId[zone];
                if(!system.MechanicalVentilationInstalled)
                    throw new NotSupportedException("WP05-R4-HOLD: Stage J mechanical flow lacks its equipment owner for "+zone);
                var prescribed=actual[zone].PrescribedPaths.Where(x=>
                    x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply).Sum(x=>x.SignedMassKgH);
                var outdoorDensity=En16798Part7Method1Expanded.AirDensity(exterior+273.15d,
                    actual[zone].ReferenceOutdoorTemperatureK,actual[zone].ReferenceDensityKgM3);
                var qv=prescribed/outdoorDensity/3600d;
                supply=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(system,exterior,
                    previousAirCelsius[zone],b.HeatingSetpointCelsius[hour],
                    b.CoolingSetpointCelsius[hour],qv).SupplyAirTemperatureCelsius;
            }
            var frame=actual[zone];
            var yearHour=(hour-first.InitializationHours+first.AnnualHours)%first.AnnualHours;
            var receipt=En16798Part7Iso52016Coupling.SolveHour(
                frame with {Hour=yearHour},previousAirCelsius[zone],exterior,supply);
            receipts.Add(zone,receipt);
            zones.Add(zone,new Iso52016MultizoneZoneSource(
                receipt.EquivalentHWattsPerKelvin,receipt.EquivalentSupplyTemperatureC,
                _stageJ.PhysicalLatentConvectiveWatts(hour,zone),
                _stageJ.PhysicalLatentRadiantWatts(hour,zone),
                "MODEL:STAGEJ:EN16798-7:ACTUAL_PRESSURE_FLOW:"+zone));
        }
        _pending=receipts;
        return new(hour,zones);
    }

    /// <summary>Pending executed EN16798-7 zone boundaries, from the ONE native
    /// Stage-J network operating point. Available to same-hour Stage-J2 humidity
    /// previews; this does not advance the accepted hour.</summary>
    public IReadOnlyDictionary<string,En16798Part7Iso52016Coupling.HourBoundary> PendingHourBoundaries(int hour)
    {
        if(hour!=_next || _pending is null)
            throw new InvalidOperationException("WP05-R6-HOLD: no current-hour source-exact Stage J airflow");
        return _pending;
    }

    public double PreviousFanCoilZoneHumidityRatio(string zone)=>_stageJ.PreviousFanCoilZoneHumidityRatio(zone);
    public double FanCoilPressurePa(int hour,string zone)=>_stageJ.AtmosphericPressurePa(hour,zone);
    public double PreviewFanCoilHumidityRatio(int hour,string zone,double condensateKg)
        =>_stageJ.PreviewFanCoilHumidityRatio(hour,zone,PendingHourBoundaries(hour)[zone],_inputs[zone].Boundary.DurationSeconds[hour]/3600d,condensateKg);

    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
        => CommitAcceptedHourWithMoisture(hour,previousAirCelsius,accepted,null);

    /// <summary>One commit of the same Stage J network, passing the REPLACED
    /// ISO7730 person + nonhuman moisture to native Stage J2. Never posts a
    /// second ventilation/plant/energy receipt.</summary>
    public void CommitAcceptedHourWithMoisture(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted,
        IReadOnlyDictionary<string,double>? replacementMoistureKgH)
        => CommitAcceptedHourWithMoisture(hour,previousAirCelsius,accepted,replacementMoistureKgH,null);

    public void CommitAcceptedHourWithMoisture(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted,
        IReadOnlyDictionary<string,double>? replacementMoistureKgH,
        IReadOnlyDictionary<string,double>? fanCoilCondensateKg)
    {
        if(hour!=_next || _pending is null)
            throw new InvalidOperationException("WP05-R4-HOLD: Stage J commit without exactly one preview");
        if(replacementMoistureKgH is not null &&
           (replacementMoistureKgH.Count!=_inputs.Count ||
            _inputs.Keys.Any(z=>!replacementMoistureKgH.ContainsKey(z)) ||
            replacementMoistureKgH.Values.Any(v=>!double.IsFinite(v)||v<0)))
            throw new InvalidOperationException("WP05-R6-HOLD: incomplete or invalid moisture replacement");
        var first=_inputs.Values.First();
        Iso52016RuntimeObservation.Emit(hour,0,"stagej.commit.begin","stagej");
        _stageJ.ConfirmHour(hour,_pending,previousAirCelsius,
            first.Boundary.DurationSeconds[hour]/3600d,accepted.AirTemperatureCelsius,
            replacementMoistureKgH,fanCoilCondensateKg);
        Iso52016RuntimeObservation.Emit(hour,0,"stagej.commit.end","stagej");
        foreach(var (z,r) in _pending)
        {
            if(!_executed.TryGetValue(z,out var list))_executed[z]=list=new();
            list.Add(r);
        }
        _pending=null;_pendingFrames=null;_pendingPredecessor=null;
        _next++;
    }
}
