using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Stage-E production adaptive-control definition. It carries product/control intent only; hourly DAY/OCC/HC/RAD/GLARE/DAYL
/// values are intentionally not stored here. The EAW hourly executor materializes them from the resolved climate/use context
/// and completed ISO 52016-1 history.
/// </summary>
public sealed record EawAdaptiveControlDefinition(
    string ControlId,
    string ElementId,
    Iso52016Part3AdaptiveControlSettings Settings,
    Iso52016Part3AdaptiveStateCatalog? SimplifiedStateCatalog,
    Iso52016Part3DetailedAdaptiveStateCatalog? DetailedStateCatalog,
    Iso52016Part3HcAutomaticMethod HcMethod,
    string Source)
{
    public Iso52016Part3AdaptiveElementModel ElementModel => Settings.ElementModel;

    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ControlId) || string.IsNullOrWhiteSpace(ElementId) || string.IsNullOrWhiteSpace(Source))
            throw new ArgumentException("Stage-E Adaptive Control requires ControlId, ElementId and Source/provenance.");
        Settings.Validate();
        if(Settings.ControlType==Iso52016Part3ControlType.Integrated)
            throw new NotSupportedException("CNTRL_INTEGR remains fail-closed; no ISO 52016-3 reference predictive/MPC algorithm is available.");
        if(ElementModel==Iso52016Part3AdaptiveElementModel.Simplified)
        {
            if(SimplifiedStateCatalog is null || DetailedStateCatalog is not null)
                throw new ArgumentException("SIMPLIFIED Stage-E control requires exactly one simplified state catalog.");
            if(!SimplifiedStateCatalog.ElementIds.Contains(ElementId,StringComparer.Ordinal))
                throw new InvalidOperationException($"Simplified state catalog does not contain controlled element '{ElementId}'.");
        }
        else
        {
            if(DetailedStateCatalog is null || SimplifiedStateCatalog is not null)
                throw new ArgumentException("DETAILED Stage-E control requires exactly one detailed state catalog.");
            if(!DetailedStateCatalog.ElementIds.Contains(ElementId,StringComparer.Ordinal))
                throw new InvalidOperationException($"Detailed state catalog does not contain controlled element '{ElementId}'.");
        }
    }

    public EawAdaptiveControlDefinition RestrictToElement()
    {
        Validate();
        if(ElementModel==Iso52016Part3AdaptiveElementModel.Simplified)
        {
            var rows=SimplifiedStateCatalog!.Bindings.Where(x=>string.Equals(x.ElementId,ElementId,StringComparison.Ordinal)).ToArray();
            return this with{SimplifiedStateCatalog=new Iso52016Part3AdaptiveStateCatalog(rows)};
        }
        var detailed=DetailedStateCatalog!.Bindings.Where(x=>string.Equals(x.ElementId,ElementId,StringComparison.Ordinal)).ToArray();
        return this with{DetailedStateCatalog=new Iso52016Part3DetailedAdaptiveStateCatalog(detailed)};
    }
}

internal sealed record EawHistoryHour(
    double DurationHours,
    double HeatingNeedKilowattHours,
    double CoolingNeedKilowattHours,
    double OperativeTemperatureCelsius,
    double OutdoorTemperatureCelsius);

internal sealed class EawAdaptiveRuntimeState
{
    private readonly Queue<EawHistoryHour> _history=new();
    public EawAdaptiveRuntimeState(EawAdaptiveControlDefinition definition){Definition=definition.RestrictToElement();}
    public EawAdaptiveControlDefinition Definition { get; }
    public int? PreviousStateNumber { get; set; }
    public int PreviousStateExtensionNumber { get; set; }=1;
    public string? PreviousRadiationMode { get; set; }
    public int ControlledHours { get; set; }
    public int BootstrapHours { get; set; }
    public string? LastOccupancyMode { get; set; }
    public string? LastHcMode { get; set; }
    public Iso52016Part3HourlyControlTrace? LastControlTrace { get; set; }

    public bool HasCompleted24Hours
    {
        get
        {
            if(_history.Count==0)return false;
            return _history.Sum(x=>x.DurationHours)>=24d-1e-9;
        }
    }

    public void Commit(double durationSeconds,double signedLoadWatts,double operativeTemperatureCelsius,double outdoorTemperatureCelsius)
    {
        if(!(durationSeconds>0)||!double.IsFinite(durationSeconds))throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        if(!double.IsFinite(signedLoadWatts)||!double.IsFinite(operativeTemperatureCelsius)||!double.IsFinite(outdoorTemperatureCelsius))throw new ArgumentOutOfRangeException(nameof(signedLoadWatts));
        var hours=durationSeconds/3600d;
        var heat=signedLoadWatts>0?signedLoadWatts*hours/1000d:0d;
        var cool=signedLoadWatts<0?-signedLoadWatts*hours/1000d:0d;
        _history.Enqueue(new(hours,heat,cool,operativeTemperatureCelsius,outdoorTemperatureCelsius));
        var total=_history.Sum(x=>x.DurationHours);
        while(_history.Count>1 && total-_history.Peek().DurationHours>=24d-1e-9)
        {
            total-=_history.Dequeue().DurationHours;
        }
    }

    public Iso52016Part3Completed24hControlHistory Completed24h()
    {
        if(!HasCompleted24Hours)throw new InvalidOperationException("Stage-E automatic runtime control requires a completed previous 24 h ISO 52016-1 history before control activation.");
        var rows=_history.ToArray();
        var duration=rows.Sum(x=>x.DurationHours);
        if(duration<24d-1e-9)throw new InvalidOperationException("Rolling history is shorter than 24 h.");
        var heat=rows.Sum(x=>x.HeatingNeedKilowattHours);
        var cool=rows.Sum(x=>x.CoolingNeedKilowattHours);
        var top=rows.Sum(x=>x.OperativeTemperatureCelsius*x.DurationHours)/duration;
        var tout=rows.Sum(x=>x.OutdoorTemperatureCelsius*x.DurationHours)/duration;
        return new(heat,cool,top,tout);
    }

    public Iso52016Part3HourlyControlSignal MaterializeSignal(double? solarHeightDegrees,double incidentPlaneIrradianceWattsPerSquareMetre,double occupancyFactor,double? internalDeskIlluminanceLux=null)
    {
        if(occupancyFactor<0||!double.IsFinite(occupancyFactor))throw new ArgumentOutOfRangeException(nameof(occupancyFactor));
        var history=Completed24h();
        var row=new Iso52016Part3AutomaticControlSeriesRow(solarHeightDegrees,incidentPlaneIrradianceWattsPerSquareMetre,occupancyFactor,history,null,internalDeskIlluminanceLux);
        var signal=Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize(new[]{row},Definition.HcMethod)[0];
        LastOccupancyMode=signal.OccupancyMode;LastHcMode=signal.HcMode;
        return signal;
    }
}

internal sealed class EawSimplifiedCompositeController : IIso52016HourlyTransparentStateController
{
    private readonly IReadOnlyList<IIso52016HourlyTransparentStateController> _controllers;
    public EawSimplifiedCompositeController(IReadOnlyList<IIso52016HourlyTransparentStateController> controllers){_controllers=controllers;}
    public void BeginSimulation(Iso52016HourlySolverInput input){foreach(var c in _controllers)c.BeginSimulation(input);}
    public IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation observation)
    {
        var result=new Dictionary<string,Iso52016HourlyTransparentState>(StringComparer.Ordinal);
        foreach(var c in _controllers)foreach(var kv in c.ResolveStates(observation))if(!result.TryAdd(kv.Key,kv.Value))throw new InvalidOperationException($"Two Stage-E adaptive controls own element '{kv.Key}'.");
        return result;
    }
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts){foreach(var c in _controllers)c.CommitStep(finalObservation,signedLoadWatts);}
}

internal sealed class EawDetailedCompositeController : IIso52016HourlyDetailedTransparentStateController
{
    private readonly IReadOnlyList<Iso52016Part3DetailedInteractiveController> _controllers;
    public EawDetailedCompositeController(IReadOnlyList<Iso52016Part3DetailedInteractiveController> controllers){_controllers=controllers;}
    public double PropertyConvergenceToleranceSameUnit=>_controllers.Min(x=>x.PropertyConvergenceToleranceSameUnit);
    public int MaximumPropertyIterations=>_controllers.Max(x=>x.MaximumPropertyIterations);
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input)
    {
        var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);
        foreach(var c in _controllers)foreach(var kv in c.BeginSimulation(input))if(!result.TryAdd(kv.Key,kv.Value))throw new InvalidOperationException($"Two Stage-E detailed controls own element '{kv.Key}'.");return result;
    }
    public void SelectStates(Iso52016HourlyControlObservation provisionalObservation){foreach(var c in _controllers)c.SelectStates(provisionalObservation);}
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation observation)
    {
        var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);
        foreach(var c in _controllers)foreach(var kv in c.ResolveProperties(observation))if(!result.TryAdd(kv.Key,kv.Value))throw new InvalidOperationException($"Two Stage-E detailed controls own element '{kv.Key}'.");return result;
    }
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts,Iso52016HourlyDetailedConvergenceSummary convergence){foreach(var c in _controllers)c.CommitStep(finalObservation,signedLoadWatts,convergence);}
}

/// <summary>
/// Stage-E normal AVF control definition. Hourly DAY/HC/RAD/HFLOW values are not stored here.
/// Table-34 alternatives are derived once from the physical ISO 52016-1 cavity air-path ownership; RAD thresholds
/// remain explicit because ISO 52016-3 Table 33 states that they vary per situation.
/// </summary>
public sealed record EawAvfControlDefinition(
    string ControlId,
    string ElementId,
    Iso52016Part3AvfStateCatalog StateCatalog,
    bool SupplyAirViaCavity,
    bool ExtractAirViaCavity,
    double RadiationLowThresholdWattsPerSquareMetre,
    double RadiationHighThresholdWattsPerSquareMetre,
    string NeutralModeIdentifier,
    Iso52016Part3HcAutomaticMethod HcMethod,
    double PropertyConvergenceToleranceSameUnit,
    int MaximumPropertyIterations,
    string Source)
{
    public IReadOnlyDictionary<string,string> PreferredModeByTable34RuleId => Iso52016Part3AvfTable34PreferenceResolver.Resolve(SupplyAirViaCavity,ExtractAirViaCavity);

    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ControlId)||string.IsNullOrWhiteSpace(ElementId)||string.IsNullOrWhiteSpace(Source))
            throw new ArgumentException("Stage-E AVF Control requires ControlId, ElementId and threshold/control provenance.");
        if(StateCatalog is null)throw new ArgumentNullException(nameof(StateCatalog));
        if(StateCatalog.ElementIds.Count!=1||!string.Equals(StateCatalog.ElementIds[0],ElementId,StringComparison.Ordinal))
            throw new InvalidOperationException($"Stage-E AVF Control must own exactly one element '{ElementId}'.");
        if(RadiationLowThresholdWattsPerSquareMetre<0||!double.IsFinite(RadiationLowThresholdWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(RadiationLowThresholdWattsPerSquareMetre));
        if(RadiationHighThresholdWattsPerSquareMetre<=RadiationLowThresholdWattsPerSquareMetre||!double.IsFinite(RadiationHighThresholdWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(RadiationHighThresholdWattsPerSquareMetre),"RAD High must be finite and greater than RAD Low.");
        if(string.IsNullOrWhiteSpace(NeutralModeIdentifier))throw new ArgumentException("HC=NE is outside Table 34; an explicit neutral AVF mode is required.",nameof(NeutralModeIdentifier));
        var neutral=Iso52016Part3AvfControlPlan.CanonicalMode(NeutralModeIdentifier);
        _=StateCatalog.Resolve(ElementId,neutral);
        foreach(var (ruleId,mode) in PreferredModeByTable34RuleId)
        {
            try{_=StateCatalog.Resolve(ElementId,mode);}
            catch(KeyNotFoundException ex){throw new InvalidOperationException($"Automatic Table-34 control resolves {ruleId} to {mode}, but element {ElementId} has no physical Active Facade state for that mode.",ex);}
        }
        if(PropertyConvergenceToleranceSameUnit<0||!double.IsFinite(PropertyConvergenceToleranceSameUnit))throw new ArgumentOutOfRangeException(nameof(PropertyConvergenceToleranceSameUnit));
        if(MaximumPropertyIterations<1)throw new ArgumentOutOfRangeException(nameof(MaximumPropertyIterations));
        foreach(var binding in StateCatalog.Bindings)
        {
            binding.Validate();
            if(binding.PhysicsProvider is not Iso52016Part3Iso52022AvfPhysicsProvider && binding.PhysicsProvider is not Iso52016Part3BufferAvfPhysicsProvider)
                throw new NotSupportedException($"Normal Stage-E AVF automatic control accepts only E3 native physical Active Facade states; provider '{binding.PhysicsProvider.ProviderId}' is an Advanced/Validation external-physics route.");
        }
    }
}

internal sealed class EawAvfRuntimeState
{
    private readonly Queue<EawHistoryHour> _history=new();
    public EawAvfRuntimeState(EawAvfControlDefinition definition){Definition=definition;Definition.Validate();}
    public EawAvfControlDefinition Definition { get; }
    public string? PreviousRadiationMode { get; set; }
    public int ControlledHours { get; set; }
    public int BootstrapHours { get; set; }
    public string? LastHcMode { get; set; }
    public string? LastTable34RuleId { get; set; }
    public string? LastAvfMode { get; set; }
    public Iso52016Part3AvfHourlyTrace? LastAvfTrace { get; set; }
    public bool HasCompleted24Hours=>_history.Count>0&&_history.Sum(x=>x.DurationHours)>=24d-1e-9;

    public void Commit(double durationSeconds,double signedLoadWatts,double operativeTemperatureCelsius,double outdoorTemperatureCelsius)
    {
        if(!(durationSeconds>0)||!double.IsFinite(durationSeconds))throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        if(!double.IsFinite(signedLoadWatts)||!double.IsFinite(operativeTemperatureCelsius)||!double.IsFinite(outdoorTemperatureCelsius))throw new ArgumentOutOfRangeException(nameof(signedLoadWatts));
        var hours=durationSeconds/3600d;var heat=signedLoadWatts>0?signedLoadWatts*hours/1000d:0d;var cool=signedLoadWatts<0?-signedLoadWatts*hours/1000d:0d;
        _history.Enqueue(new(hours,heat,cool,operativeTemperatureCelsius,outdoorTemperatureCelsius));var total=_history.Sum(x=>x.DurationHours);
        while(_history.Count>1&&total-_history.Peek().DurationHours>=24d-1e-9)total-=_history.Dequeue().DurationHours;
    }

    private Iso52016Part3Completed24hControlHistory Completed24h()
    {
        if(!HasCompleted24Hours)throw new InvalidOperationException("Stage-E automatic AVF control requires a completed previous 24 h ISO 52016-1 history before Table-34 control activation.");
        var rows=_history.ToArray();var duration=rows.Sum(x=>x.DurationHours);return new(rows.Sum(x=>x.HeatingNeedKilowattHours),rows.Sum(x=>x.CoolingNeedKilowattHours),rows.Sum(x=>x.OperativeTemperatureCelsius*x.DurationHours)/duration,rows.Sum(x=>x.OutdoorTemperatureCelsius*x.DurationHours)/duration);
    }

    public Iso52016Part3HourlyControlSignal MaterializeSignal(double? solarHeightDegrees,double incidentPlaneIrradianceWattsPerSquareMetre,double occupancyFactor)
    {
        var history=Completed24h();
        var baseSignal=Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize(new[]{new Iso52016Part3AutomaticControlSeriesRow(solarHeightDegrees,incidentPlaneIrradianceWattsPerSquareMetre,occupancyFactor,history)},Definition.HcMethod)[0];
        var rad=Iso52016Part3ModeDerivation.Radiation(incidentPlaneIrradianceWattsPerSquareMetre,Definition.RadiationLowThresholdWattsPerSquareMetre,Definition.RadiationHighThresholdWattsPerSquareMetre,PreviousRadiationMode);
        if(rad=="NO_CHANGE")throw new InvalidOperationException("AVF RAD threshold deadband requires a previous RL/RH state; no initial radiation mode is invented.");
        LastHcMode=baseSignal.HcMode;
        return baseSignal with{RadMode=rad};
    }
}

internal sealed class EawAvfCompositeController : IIso52016HourlyDetailedTransparentStateController
{
    private readonly IReadOnlyList<Iso52016Part3AvfInteractiveController> _controllers;
    public EawAvfCompositeController(IReadOnlyList<Iso52016Part3AvfInteractiveController> controllers){_controllers=controllers;}
    public double PropertyConvergenceToleranceSameUnit=>_controllers.Min(x=>x.PropertyConvergenceToleranceSameUnit);
    public int MaximumPropertyIterations=>_controllers.Max(x=>x.MaximumPropertyIterations);
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input)
    {
        var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);foreach(var c in _controllers)foreach(var kv in c.BeginSimulation(input))if(!result.TryAdd(kv.Key,kv.Value))throw new InvalidOperationException($"Two Stage-E AVF controls own element '{kv.Key}'.");return result;
    }
    public void SelectStates(Iso52016HourlyControlObservation provisionalObservation){foreach(var c in _controllers)c.SelectStates(provisionalObservation);}
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation observation)
    {
        var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);foreach(var c in _controllers)foreach(var kv in c.ResolveProperties(observation))if(!result.TryAdd(kv.Key,kv.Value))throw new InvalidOperationException($"Two Stage-E AVF controls own element '{kv.Key}'.");return result;
    }
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts,Iso52016HourlyDetailedConvergenceSummary convergence){foreach(var c in _controllers)c.CommitStep(finalObservation,signedLoadWatts,convergence);}
}
