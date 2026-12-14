using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Epb.Iso52016Part3;

public sealed record Iso52016Part3AdaptiveStateBinding(string ElementId,int StateNumber,int StateExtensionNumber,Iso52016Part3State State)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ElementId))throw new ArgumentException("ElementId required.");
        if(StateNumber<1||StateNumber>23)throw new ArgumentOutOfRangeException(nameof(StateNumber));
        if(StateExtensionNumber<1)throw new ArgumentOutOfRangeException(nameof(StateExtensionNumber));
        State.Validate();
    }
}

/// <summary>Explicit physical-property catalog. Annex C selects a normative state number/extension; this catalog separately resolves that decision to U, g and tau-v.</summary>
public sealed class Iso52016Part3AdaptiveStateCatalog
{
    private readonly Dictionary<(string elementId,int stateNumber,int extension),Iso52016Part3State> _states;
    public Iso52016Part3AdaptiveStateCatalog(IEnumerable<Iso52016Part3AdaptiveStateBinding> bindings)
    {
        var rows=(bindings??throw new ArgumentNullException(nameof(bindings))).ToArray(); if(rows.Length==0)throw new ArgumentException("At least one adaptive state binding is required.");
        foreach(var row in rows)row.Validate();
        _states=new(); foreach(var row in rows){var key=(row.ElementId,row.StateNumber,row.StateExtensionNumber);if(!_states.TryAdd(key,row.State))throw new ArgumentException($"Duplicate adaptive state binding {key}.");}
        ElementIds=_states.Keys.Select(x=>x.elementId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Bindings=rows;
    }
    public IReadOnlyList<Iso52016Part3AdaptiveStateBinding> Bindings { get; }
    public IReadOnlyList<string> ElementIds { get; }
    public Iso52016Part3State Resolve(string elementId,int stateNumber,int stateExtensionNumber)
    {
        if(_states.TryGetValue((elementId,stateNumber,stateExtensionNumber),out var exact))return exact;
        if(stateExtensionNumber!=1&&_states.TryGetValue((elementId,stateNumber,1),out var primary))return primary;
        throw new KeyNotFoundException($"No physical adaptive state for element={elementId}, normative state={stateNumber}, extension={stateExtensionNumber}. Annex C statistical fractions are intentionally not converted to physical properties implicitly.");
    }
}

public sealed record Iso52016Part3AdaptiveControlSettings(
    Iso52016Part3ControlType ControlType,
    string ElementFamily,
    string SpaceCategory,
    string? ScenarioId,
    Iso52016Part3AdaptiveElementModel ElementModel=Iso52016Part3AdaptiveElementModel.Simplified,
    bool ApplyOccupantCorrection=true,
    int PassiveStateNumber=1,
    int PassiveStateExtensionNumber=1,
    double TintFineToHighCelsius=22,
    double TintHighToVeryHighCelsius=24)
{
    public void Validate()
    {
        Iso52016Part3HourlyBridge.RequireDetailedModelCouplingAvailable(ElementModel);
        if(string.IsNullOrWhiteSpace(ElementFamily)||string.IsNullOrWhiteSpace(SpaceCategory))throw new ArgumentException("Element family and space category are required.");
        if(TintFineToHighCelsius>=TintHighToVeryHighCelsius||!double.IsFinite(TintFineToHighCelsius)||!double.IsFinite(TintHighToVeryHighCelsius))throw new ArgumentException("TINT thresholds must be finite and increasing.");
        if(PassiveStateNumber<1||PassiveStateNumber>23||PassiveStateExtensionNumber<1)throw new ArgumentOutOfRangeException(nameof(PassiveStateNumber));
        if(ControlType==Iso52016Part3ControlType.Integrated)throw new NotSupportedException("CNTRL_INTEGR is intentionally fail-closed as an ISO-reference route: ISO 52016-3 defines the control level but does not provide a reference predictive/MPC algorithm.");
        if(ControlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized or Iso52016Part3ControlType.Automatic)
        {
            if(string.IsNullOrWhiteSpace(ScenarioId))throw new ArgumentException("Annex C reference control requires ScenarioId.");
            var row=Iso52016Part3AdaptiveReferenceData.MaterializeRadiationScenario(ScenarioId);
            if(row.ElementFamily!=ElementFamily||Iso52016Part3AdaptiveReferenceData.CanonicalSpaceCategory(row.SpaceCategory)!=SpaceCategory)throw new InvalidOperationException("ScenarioId does not match ElementFamily/SpaceCategory.");
            var expected=ControlType switch{Iso52016Part3ControlType.Manual=>"MAN",Iso52016Part3ControlType.Motorized=>"MOT",_=>"AUT"};
            if(row.ControlAbbreviation!=expected)throw new InvalidOperationException($"ScenarioId control abbreviation {row.ControlAbbreviation} does not match {ControlType}.");
        }
    }
}

public sealed record Iso52016Part3AdaptiveControlPlan(
    Iso52016Part3AdaptiveControlSettings Settings,
    Iso52016Part3AdaptiveStateCatalog StateCatalog,
    IReadOnlyList<Iso52016Part3HourlyControlSignal> ControlSignals,
    int? InitialPreviousStateNumber=null,
    string? InitialPreviousRadiationMode=null)
{
    public void ValidateFor(Iso52016HourlySolverInput input)
    {
        Settings.Validate(); input.Validate();
        if(ControlSignals is null||ControlSignals.Count!=input.Boundary.Count)throw new InvalidOperationException($"Adaptive ControlSignals must contain exactly {input.Boundary.Count} hourly rows.");
        foreach(var s in ControlSignals)s.Validate();
        if(InitialPreviousStateNumber is <1 or >23)throw new ArgumentOutOfRangeException(nameof(InitialPreviousStateNumber));
        if(InitialPreviousRadiationMode is not null && InitialPreviousRadiationMode is not ("RL" or "RH"))throw new ArgumentOutOfRangeException(nameof(InitialPreviousRadiationMode));
        foreach(var elementId in StateCatalog.ElementIds)
        {
            var e=input.Elements.SingleOrDefault(x=>x.ElementId==elementId)??throw new InvalidOperationException($"Adaptive state catalog references unknown ISO 52016-1 element '{elementId}'.");
            if(e.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Adaptive state catalog element '{elementId}' must be TransparentExterior.");
        }
    }
}

public sealed record Iso52016Part3HourlyControlTrace(
    int StepIndex,string DecisionId,Iso52016Part3ReferenceStateDecision? ReferenceDecision,Iso52016Part3ControlModes Modes,
    IReadOnlyDictionary<string,string> PhysicalStateIdByElement,double ProvisionalOperativeTemperatureCelsius,double OutdoorAirTemperatureCelsius,
    double? FinalOperativeTemperatureCelsius=null,double? SignedLoadWatts=null,double? TintInputOperativeTemperatureCelsius=null,string? TintInputSemantics=null,Iso52016HourlyDetailedConvergenceSummary? DetailedPropertyConvergence=null);

public sealed class Iso52016Part3InteractiveController : IIso52016HourlyTransparentStateController
{
    private readonly Iso52016Part3AdaptiveControlPlan _plan;
    private Iso52016HourlySolverInput? _input;
    private int? _previousState;
    private double _previousOperativeTemperatureCelsius;
    private string? _previousRadiationMode;
    private readonly List<Iso52016Part3HourlyControlTrace> _trace=new();
    public Iso52016Part3InteractiveController(Iso52016Part3AdaptiveControlPlan plan){_plan=plan??throw new ArgumentNullException(nameof(plan));}
    public IReadOnlyList<Iso52016Part3HourlyControlTrace> Trace=>_trace;
    public void BeginSimulation(Iso52016HourlySolverInput input)
    {
        _plan.ValidateFor(input);_input=input;_previousState=_plan.InitialPreviousStateNumber;_previousOperativeTemperatureCelsius=input.InitialStateTemperatureCelsius;_previousRadiationMode=_plan.InitialPreviousRadiationMode;_trace.Clear();
    }
    public IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation observation)
    {
        if(_input is null)throw new InvalidOperationException("Controller was not initialized.");
        if(observation.StepIndex<0||observation.StepIndex>=_plan.ControlSignals.Count)throw new ArgumentOutOfRangeException(nameof(observation.StepIndex));
        var signal=_plan.ControlSignals[observation.StepIndex];

        // A1:2025 Table 26 correction applies specifically to Method MM1 (manual/motorized modelling): use the calculated operative temperature from the previous time interval. Automated AM1 remains based on the calculated current observation.
        var mm1PreviousInterval=_plan.Settings.ControlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized;
        var tintInput=mm1PreviousInterval?_previousOperativeTemperatureCelsius:observation.OperativeTemperatureCelsius;
        var tintSemantics=mm1PreviousInterval?"A1_Table26_MM1_previous_time_interval":"Table26_AM1_current_calculated_observation";
        var tint=Iso52016Part3ModeDerivation.Tint(tintInput,_plan.Settings.TintFineToHighCelsius,_plan.Settings.TintHighToVeryHighCelsius);
        var hflow=Iso52016Part3ModeDerivation.HeatFlow(observation.OperativeTemperatureCelsius,observation.OutdoorAirTemperatureCelsius);
        var day=signal.DayMode=="AUTO"?(signal.SolarHeightDegrees is { } sh?Iso52016Part3ModeDerivation.DayFromSolarHeight(sh):Iso52016Part3ModeDerivation.DayFromIrradiance(signal.IncidentSolarIrradianceWattsPerSquareMetre!.Value)):signal.DayMode;
        if(signal.HcMode=="AUTO")throw new InvalidOperationException("HC=AUTO must be materialized from a completed previous-24h period before the hourly solve; use Iso52016Part3AutomaticControlSignalMaterializer.");
        var hc=signal.HcMode;
        var externalIlluminance=signal.ExternalIlluminanceLux??(signal.IncidentSolarIrradianceWattsPerSquareMetre is { } irr?Iso52016Part3Equations.Formula2ExternalIlluminance(irr):null);
        string rad;
        if(signal.RadMode=="AUTO")
        {
            if(string.IsNullOrWhiteSpace(_plan.Settings.ScenarioId))throw new InvalidOperationException("RAD=AUTO requires an Annex C ScenarioId.");
            rad=Iso52016Part3ModeDerivation.RadiationFromAnnexC(_plan.Settings.ScenarioId,hc,tint,externalIlluminance!.Value,_previousRadiationMode);
            if(rad=="NO_CHANGE")throw new InvalidOperationException("RAD threshold deadband was entered without a previous RL/RH state. Supply InitialPreviousRadiationMode or an initial condition outside the deadband.");
        }
        else rad=signal.RadMode;
        var glare=signal.GlareMode=="AUTO"?Iso52016Part3ModeDerivation.Glare(externalIlluminance!.Value):signal.GlareMode;
        var dayl=signal.DaylightMode=="AUTO"?Iso52016Part3ModeDerivation.DaylightFromInternalDeskIlluminance(signal.InternalDeskIlluminanceLux!.Value):signal.DaylightMode;
        var modes=new Iso52016Part3ControlModes(day,hc,tint,rad,signal.OccupancyMode,glare,dayl,hflow);modes.Validate();
        Iso52016Part3ReferenceStateDecision? decision=null;int stateNumber;int extension;string rule;
        if(_plan.Settings.ControlType==Iso52016Part3ControlType.Passive){stateNumber=_plan.Settings.PassiveStateNumber;extension=_plan.Settings.PassiveStateExtensionNumber;rule="passive_explicit_environmental_state";}
        else
        {
            decision=Iso52016Part3ReferenceStateSelector.Select(_plan.Settings.ElementFamily,_plan.Settings.SpaceCategory,_plan.Settings.ControlType,modes,_previousState,_plan.Settings.ApplyOccupantCorrection);
            stateNumber=decision.StateNumber;extension=decision.StateExtensionNumber;rule=decision.SelectionRule;
            if((_plan.Settings.ControlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized)&&signal.OccupancyMode=="OCC-AW")_previousState=stateNumber;
        }
        var resolved=new Dictionary<string,Iso52016HourlyTransparentState>(StringComparer.Ordinal);var ids=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var elementId in _plan.StateCatalog.ElementIds)
        {
            var state=_plan.StateCatalog.Resolve(elementId,stateNumber,extension);state.Validate();resolved[elementId]=new(state.StateId,state.ThermalTransmittanceWattsPerSquareMetreKelvin,state.TotalSolarEnergyTransmittance,state.DaylightTransmittance,Iso52016Part3Standard.Source("6.5-6.9",note:state.ControlProvenance));ids[elementId]=state.StateId;
        }
        var decisionId=$"DAY={modes.DayMode};HC={modes.HcMode};TINT={modes.TintMode};RAD={modes.RadMode};OCC={modes.OccupancyMode};GLARE={modes.GlareMode};DAYL={modes.DaylightMode};HFLOW={modes.HeatFlowMode};STATE={stateNumber};RULE={rule}";
        _trace.Add(new(observation.StepIndex,decisionId,decision,modes,ids,observation.OperativeTemperatureCelsius,observation.OutdoorAirTemperatureCelsius,TintInputOperativeTemperatureCelsius:tintInput,TintInputSemantics:tintSemantics));
        return resolved;
    }
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts)
    {
        if(_trace.Count==0||_trace[^1].StepIndex!=finalObservation.StepIndex)throw new InvalidOperationException("Part3 control trace commit is out of sequence.");
        _trace[^1]=_trace[^1] with{FinalOperativeTemperatureCelsius=finalObservation.OperativeTemperatureCelsius,SignedLoadWatts=signedLoadWatts};
        _previousOperativeTemperatureCelsius=finalObservation.OperativeTemperatureCelsius;
        if(_trace[^1].Modes.RadMode is "RL" or "RH")_previousRadiationMode=_trace[^1].Modes.RadMode;
    }
}

public sealed record Iso52016Part3InteractiveIntegrationResult(
    EpbThermalBalanceResult ThermalBalance,Iso52016HourlySolverResult HourlySolverResult,IReadOnlyList<Iso52016Part3HourlyControlTrace> ControlTrace);

public static class Iso52016Part3InteractiveIntegration
{
    /// <summary>Execute one ISO 52016-1 hourly solver invocation with ISO 52016-3 same-hour state feedback, then transform that already calculated result to the unified EPB contract without recalculation.</summary>
    public static Iso52016Part3InteractiveIntegrationResult Calculate(Iso52016HourlySolverInput input,Iso52016Part3AdaptiveControlPlan plan,string profileId="ISO52016")
    {
        if(input.DynamicTransparentStatesByElementId is not null||input.InteractiveTransparentStateController is not null||input.DynamicDetailedTransparentStatesByElementId is not null||input.InteractiveDetailedTransparentStateController is not null)throw new InvalidOperationException("Interactive Part3 integration requires an ISO 52016-1 input without a competing adaptive-state owner.");
        var controller=new Iso52016Part3InteractiveController(plan); var controlled=input with{InteractiveTransparentStateController=controller};
        var calculated=Iso52016HourlySolver.Calculate(controlled); var balance=Iso52016ThermalBalanceFacade.ToThermalBalanceResult(controlled,calculated,profileId);
        return new(balance,calculated,controller.Trace.ToArray());
    }
}
