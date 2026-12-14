using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Epb.Iso52016Part3;

/// <summary>Native mirror of the ISO 52016-3 Clause 6.5.2 property-convergence check. Property identifiers and units remain externally owned.</summary>
public static class Iso52016Part3DetailedPropertyConvergence
{
    public const double NormativeDefaultToleranceSameUnit=0.03;
    public static (bool Converged,double MaxAbsoluteChangeSameUnit,IReadOnlyDictionary<string,double> AbsoluteChangesById) Check(
        IReadOnlyDictionary<string,double> previous,IReadOnlyDictionary<string,double> current,double toleranceSameUnit=NormativeDefaultToleranceSameUnit)
    {
        if(previous is null||current is null||previous.Count==0||current.Count==0)throw new ArgumentException("Detailed convergence property collections must be non-empty.");
        if(toleranceSameUnit<0||!double.IsFinite(toleranceSameUnit))throw new ArgumentOutOfRangeException(nameof(toleranceSameUnit));
        var a=previous.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();var b=current.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(!a.SequenceEqual(b,StringComparer.Ordinal))throw new ArgumentException("Previous and current detailed property identifiers must match.");
        var changes=new Dictionary<string,double>(StringComparer.Ordinal);var max=0d;
        foreach(var id in a){if(!double.IsFinite(previous[id])||!double.IsFinite(current[id]))throw new ArgumentOutOfRangeException(nameof(previous));var d=Math.Abs(current[id]-previous[id]);changes[id]=d;max=Math.Max(max,d);}
        return(max<=toleranceSameUnit+1e-12,max,changes);
    }
}

/// <summary>Property-owner output for one selected detailed adaptive state. Table 8 values are separated from exceptional node capacities and convergence evidence.</summary>
public sealed record Iso52016Part3DetailedPropertySnapshot(
    Iso52016Part3Table8DetailedStateInput Table8,
    IReadOnlyList<double> NodeHeatCapacitiesJoulesPerSquareMetreKelvin,
    string ExternalPropertyMethod,
    bool RequiresPropertyIteration=false,
    IReadOnlyDictionary<string,double>? ConvergencePropertyValuesByIdSameUnit=null)
{
    public void Validate()
    {
        Table8.Validate();
        if(NodeHeatCapacitiesJoulesPerSquareMetreKelvin is null||NodeHeatCapacitiesJoulesPerSquareMetreKelvin.Count!=Table8.NumberOfNodes)throw new ArgumentException("Executable detailed coupling requires one externally supplied node heat capacity per Table 8 node.",nameof(NodeHeatCapacitiesJoulesPerSquareMetreKelvin));
        foreach(var x in NodeHeatCapacitiesJoulesPerSquareMetreKelvin)if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(NodeHeatCapacitiesJoulesPerSquareMetreKelvin));
        if(string.IsNullOrWhiteSpace(ExternalPropertyMethod))throw new ArgumentException("The external M2-8/property method must be identified.",nameof(ExternalPropertyMethod));
        if(RequiresPropertyIteration&&(ConvergencePropertyValuesByIdSameUnit is null||ConvergencePropertyValuesByIdSameUnit.Count==0))throw new ArgumentException("Iterative detailed properties require explicit convergence property values.",nameof(ConvergencePropertyValuesByIdSameUnit));
        if(ConvergencePropertyValuesByIdSameUnit is not null)foreach(var (id,v) in ConvergencePropertyValuesByIdSameUnit){if(string.IsNullOrWhiteSpace(id)||!double.IsFinite(v))throw new ArgumentException("Convergence property ids/values must be non-empty and finite.");}
    }
    public Iso52016HourlyDetailedTransparentState ToPart1State(string provenance)
    {
        Validate();return new(Table8.StateId,Table8.NumberOfNodes,NodeHeatCapacitiesJoulesPerSquareMetreKelvin,
            Table8.NodeConductances.Select(x=>new Iso52016DetailedNodeConnection(x.FromNode,x.ToNode,x.ConductanceWattsPerSquareMetreKelvin)).ToArray(),
            Table8.InternalConvectiveCoefficientWattsPerSquareMetreKelvin,Table8.InternalRadiativeCoefficientWattsPerSquareMetreKelvin,
            Table8.ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,Table8.ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,
            Table8.EffectiveSolarAbsorptanceByNode,Table8.DirectSolarTransmittance,Table8.DaylightTransmittance,RequiresPropertyIteration,
            ConvergencePropertyValuesByIdSameUnit,Iso52016Part3Standard.Source("6.3.3,6.5.2",table:"Table 8",note:$"{provenance}; external_property_method={ExternalPropertyMethod}"));
    }
}

public sealed record Iso52016Part3DetailedPropertyContext(
    string ElementId,int StateNumber,int StateExtensionNumber,Iso52016HourlyDetailedPropertyObservation Part1Observation);

/// <summary>External detailed thermo-optical/property owner. ISO 52016-3 orchestrates it; the provider can wrap ISO 52022-3, ISO 15099 or another documented M2-8 implementation.</summary>
public interface IIso52016Part3DetailedPropertyProvider
{
    string ProviderId { get; }
    int NumberOfNodes { get; }
    Iso52016Part3DetailedPropertySnapshot Resolve(Iso52016Part3DetailedPropertyContext context);
}

/// <summary>Fixed matrix-ready Table 8 provider for properties already calculated by the external owner.</summary>
public sealed class Iso52016Part3FixedDetailedPropertyProvider : IIso52016Part3DetailedPropertyProvider
{
    private readonly Iso52016Part3DetailedPropertySnapshot _snapshot;
    public Iso52016Part3FixedDetailedPropertyProvider(Iso52016Part3DetailedPropertySnapshot snapshot){_snapshot=snapshot??throw new ArgumentNullException(nameof(snapshot));_snapshot.Validate();}
    public string ProviderId=>_snapshot.ExternalPropertyMethod;
    public int NumberOfNodes=>_snapshot.Table8.NumberOfNodes;
    public Iso52016Part3DetailedPropertySnapshot Resolve(Iso52016Part3DetailedPropertyContext context)=>_snapshot;
}

public sealed record Iso52016Part3DetailedAdaptiveStateBinding(string ElementId,int StateNumber,int StateExtensionNumber,IIso52016Part3DetailedPropertyProvider PropertyProvider)
{
    public void Validate(){if(string.IsNullOrWhiteSpace(ElementId))throw new ArgumentException("ElementId required.");if(StateNumber<1||StateNumber>23)throw new ArgumentOutOfRangeException(nameof(StateNumber));if(StateExtensionNumber<1)throw new ArgumentOutOfRangeException(nameof(StateExtensionNumber));if(PropertyProvider is null||PropertyProvider.NumberOfNodes<2||PropertyProvider.NumberOfNodes>10)throw new ArgumentException("Detailed property provider/node count invalid.");}
}

/// <summary>Physical detailed-state catalog. Node identity/count is non-varying per element, matching Table 8 Nw;pt semantics.</summary>
public sealed class Iso52016Part3DetailedAdaptiveStateCatalog
{
    private readonly Dictionary<(string elementId,int stateNumber,int extension),Iso52016Part3DetailedAdaptiveStateBinding> _bindings;
    public Iso52016Part3DetailedAdaptiveStateCatalog(IEnumerable<Iso52016Part3DetailedAdaptiveStateBinding> bindings)
    {
        Bindings=(bindings??throw new ArgumentNullException(nameof(bindings))).ToArray();if(Bindings.Count==0)throw new ArgumentException("At least one detailed adaptive state binding is required.");foreach(var x in Bindings)x.Validate();
        _bindings=new();foreach(var x in Bindings)if(!_bindings.TryAdd((x.ElementId,x.StateNumber,x.StateExtensionNumber),x))throw new ArgumentException($"Duplicate detailed adaptive state binding {x.ElementId}/{x.StateNumber}/{x.StateExtensionNumber}.");
        ElementIds=Bindings.Select(x=>x.ElementId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        foreach(var id in ElementIds){var counts=Bindings.Where(x=>x.ElementId==id).Select(x=>x.PropertyProvider.NumberOfNodes).Distinct().ToArray();if(counts.Length!=1)throw new InvalidOperationException($"Detailed element '{id}' changes Table 8 node count across states; Nw;pt is non-varying.");}
    }
    public IReadOnlyList<Iso52016Part3DetailedAdaptiveStateBinding> Bindings { get; }
    public IReadOnlyList<string> ElementIds { get; }
    public Iso52016Part3DetailedAdaptiveStateBinding Resolve(string elementId,int stateNumber,int extension)
    {
        if(_bindings.TryGetValue((elementId,stateNumber,extension),out var exact))return exact;
        if(extension!=1&&_bindings.TryGetValue((elementId,stateNumber,1),out var primary))return primary;
        throw new KeyNotFoundException($"No detailed physical state for element={elementId}, normative state={stateNumber}, extension={extension}.");
    }
    public Iso52016Part3DetailedAdaptiveStateBinding InitialBinding(string elementId,int preferredStateNumber=1,int preferredExtension=1)
    {
        if(_bindings.TryGetValue((elementId,preferredStateNumber,preferredExtension),out var preferred))return preferred;
        return Bindings.Where(x=>x.ElementId==elementId).OrderBy(x=>x.StateNumber).ThenBy(x=>x.StateExtensionNumber).First();
    }
}

public sealed record Iso52016Part3DetailedAdaptiveControlPlan(
    Iso52016Part3AdaptiveControlSettings Settings,
    Iso52016Part3DetailedAdaptiveStateCatalog StateCatalog,
    IReadOnlyList<Iso52016Part3HourlyControlSignal> ControlSignals,
    int? InitialPreviousStateNumber=null,
    string? InitialPreviousRadiationMode=null,
    int InitialPhysicalStateNumber=1,
    int InitialPhysicalStateExtensionNumber=1,
    double PropertyConvergenceToleranceSameUnit=Iso52016Part3DetailedPropertyConvergence.NormativeDefaultToleranceSameUnit,
    int MaximumPropertyIterations=50)
{
    public void ValidateFor(Iso52016HourlySolverInput input)
    {
        Settings.Validate();if(Settings.ElementModel!=Iso52016Part3AdaptiveElementModel.Detailed)throw new InvalidOperationException("Detailed adaptive plan requires ElementModel=Detailed.");input.Validate();
        if(ControlSignals is null||ControlSignals.Count!=input.Boundary.Count)throw new InvalidOperationException($"Detailed Adaptive ControlSignals must contain exactly {input.Boundary.Count} hourly rows.");foreach(var s in ControlSignals)s.Validate();
        if(InitialPreviousStateNumber is <1 or >23)throw new ArgumentOutOfRangeException(nameof(InitialPreviousStateNumber));if(InitialPreviousRadiationMode is not null&&InitialPreviousRadiationMode is not("RL" or "RH"))throw new ArgumentOutOfRangeException(nameof(InitialPreviousRadiationMode));
        if(InitialPhysicalStateNumber<1||InitialPhysicalStateNumber>23||InitialPhysicalStateExtensionNumber<1)throw new ArgumentOutOfRangeException(nameof(InitialPhysicalStateNumber));
        if(PropertyConvergenceToleranceSameUnit<0||!double.IsFinite(PropertyConvergenceToleranceSameUnit))throw new ArgumentOutOfRangeException(nameof(PropertyConvergenceToleranceSameUnit));if(MaximumPropertyIterations<1)throw new ArgumentOutOfRangeException(nameof(MaximumPropertyIterations));
        foreach(var id in StateCatalog.ElementIds){var e=input.Elements.SingleOrDefault(x=>x.ElementId==id)??throw new InvalidOperationException($"Detailed state catalog references unknown ISO 52016-1 element '{id}'.");if(e.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Detailed state catalog element '{id}' must be TransparentExterior.");}
    }
}

public sealed class Iso52016Part3DetailedInteractiveController : IIso52016HourlyDetailedTransparentStateController
{
    private readonly Iso52016Part3DetailedAdaptiveControlPlan _plan;
    private Iso52016HourlySolverInput? _input;private int? _previousState;private double _previousOperativeTemperatureCelsius;private string? _previousRadiationMode;
    private int? _selectedState;private int _selectedExtension;private Iso52016Part3ReferenceStateDecision? _selectedDecision;private Iso52016Part3ControlModes? _selectedModes;private string? _selectedRule;private double? _selectedTintInput;private string? _selectedTintSemantics;
    private readonly List<Iso52016Part3HourlyControlTrace> _trace=new();
    public Iso52016Part3DetailedInteractiveController(Iso52016Part3DetailedAdaptiveControlPlan plan){_plan=plan??throw new ArgumentNullException(nameof(plan));}
    public double PropertyConvergenceToleranceSameUnit=>_plan.PropertyConvergenceToleranceSameUnit;public int MaximumPropertyIterations=>_plan.MaximumPropertyIterations;public IReadOnlyList<Iso52016Part3HourlyControlTrace> Trace=>_trace;

    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input)
    {
        _plan.ValidateFor(input);_input=input;_previousState=_plan.InitialPreviousStateNumber;_previousOperativeTemperatureCelsius=input.InitialStateTemperatureCelsius;_previousRadiationMode=_plan.InitialPreviousRadiationMode;_trace.Clear();
        var initial=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);
        foreach(var elementId in _plan.StateCatalog.ElementIds)
        {
            var binding=_plan.StateCatalog.InitialBinding(elementId,_plan.InitialPhysicalStateNumber,_plan.InitialPhysicalStateExtensionNumber);
            var nodeTemps=Enumerable.Repeat(input.InitialStateTemperatureCelsius,binding.PropertyProvider.NumberOfNodes).ToArray();
            var part1Obs=new Iso52016HourlyDetailedPropertyObservation(0,0,0,new(0,input.Boundary.OutdoorAirTemperatureCelsius[0],input.InitialStateTemperatureCelsius,input.InitialStateTemperatureCelsius,input.InitialStateTemperatureCelsius,0),new Dictionary<string,IReadOnlyList<double>>{{elementId,nodeTemps}});
            var snapshot=binding.PropertyProvider.Resolve(new(elementId,binding.StateNumber,binding.StateExtensionNumber,part1Obs));snapshot.Validate();initial[elementId]=snapshot.ToPart1State($"initial detailed state {binding.StateNumber}/{binding.StateExtensionNumber}; provider={binding.PropertyProvider.ProviderId}");
        }
        return initial;
    }

    public void SelectStates(Iso52016HourlyControlObservation observation)
    {
        if(_input is null)throw new InvalidOperationException("Detailed controller was not initialized.");if(observation.StepIndex<0||observation.StepIndex>=_plan.ControlSignals.Count)throw new ArgumentOutOfRangeException(nameof(observation.StepIndex));
        var signal=_plan.ControlSignals[observation.StepIndex];var mm1=_plan.Settings.ControlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized;var tintInput=mm1?_previousOperativeTemperatureCelsius:observation.OperativeTemperatureCelsius;var tintSemantics=mm1?"A1_Table26_MM1_previous_time_interval":"Table26_AM1_current_calculated_observation";
        var tint=Iso52016Part3ModeDerivation.Tint(tintInput,_plan.Settings.TintFineToHighCelsius,_plan.Settings.TintHighToVeryHighCelsius);var hflow=Iso52016Part3ModeDerivation.HeatFlow(observation.OperativeTemperatureCelsius,observation.OutdoorAirTemperatureCelsius);
        var day=signal.DayMode=="AUTO"?(signal.SolarHeightDegrees is { } sh?Iso52016Part3ModeDerivation.DayFromSolarHeight(sh):Iso52016Part3ModeDerivation.DayFromIrradiance(signal.IncidentSolarIrradianceWattsPerSquareMetre!.Value)):signal.DayMode;if(signal.HcMode=="AUTO")throw new InvalidOperationException("HC=AUTO must be materialized from completed previous-24h data before detailed solve.");var hc=signal.HcMode;
        var externalIlluminance=signal.ExternalIlluminanceLux??(signal.IncidentSolarIrradianceWattsPerSquareMetre is { } irr?Iso52016Part3Equations.Formula2ExternalIlluminance(irr):null);string rad;
        if(signal.RadMode=="AUTO"){if(string.IsNullOrWhiteSpace(_plan.Settings.ScenarioId))throw new InvalidOperationException("RAD=AUTO requires ScenarioId.");rad=Iso52016Part3ModeDerivation.RadiationFromAnnexC(_plan.Settings.ScenarioId,hc,tint,externalIlluminance!.Value,_previousRadiationMode);if(rad=="NO_CHANGE")throw new InvalidOperationException("RAD deadband requires a previous RL/RH state.");}else rad=signal.RadMode;
        var glare=signal.GlareMode=="AUTO"?Iso52016Part3ModeDerivation.Glare(externalIlluminance!.Value):signal.GlareMode;var dayl=signal.DaylightMode=="AUTO"?Iso52016Part3ModeDerivation.DaylightFromInternalDeskIlluminance(signal.InternalDeskIlluminanceLux!.Value):signal.DaylightMode;var modes=new Iso52016Part3ControlModes(day,hc,tint,rad,signal.OccupancyMode,glare,dayl,hflow);modes.Validate();
        Iso52016Part3ReferenceStateDecision? decision=null;int stateNumber;int extension;string rule;if(_plan.Settings.ControlType==Iso52016Part3ControlType.Passive){stateNumber=_plan.Settings.PassiveStateNumber;extension=_plan.Settings.PassiveStateExtensionNumber;rule="passive_explicit_environmental_state";}else{decision=Iso52016Part3ReferenceStateSelector.Select(_plan.Settings.ElementFamily,_plan.Settings.SpaceCategory,_plan.Settings.ControlType,modes,_previousState,_plan.Settings.ApplyOccupantCorrection);stateNumber=decision.StateNumber;extension=decision.StateExtensionNumber;rule=decision.SelectionRule;if((_plan.Settings.ControlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized)&&signal.OccupancyMode=="OCC-AW")_previousState=stateNumber;}
        _selectedState=stateNumber;_selectedExtension=extension;_selectedDecision=decision;_selectedModes=modes;_selectedRule=rule;_selectedTintInput=tintInput;_selectedTintSemantics=tintSemantics;
        var decisionId=$"DAY={modes.DayMode};HC={modes.HcMode};TINT={modes.TintMode};RAD={modes.RadMode};OCC={modes.OccupancyMode};GLARE={modes.GlareMode};DAYL={modes.DaylightMode};HFLOW={modes.HeatFlowMode};STATE={stateNumber};RULE={rule};MODEL=DETAILED";
        _trace.Add(new(observation.StepIndex,decisionId,decision,modes,new Dictionary<string,string>(),observation.OperativeTemperatureCelsius,observation.OutdoorAirTemperatureCelsius,TintInputOperativeTemperatureCelsius:tintInput,TintInputSemantics:tintSemantics));
    }

    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation observation)
    {
        if(_selectedState is null||_selectedModes is null)throw new InvalidOperationException("Detailed state must be selected before resolving properties.");var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);var ids=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var elementId in _plan.StateCatalog.ElementIds){var binding=_plan.StateCatalog.Resolve(elementId,_selectedState.Value,_selectedExtension);var snapshot=binding.PropertyProvider.Resolve(new(elementId,_selectedState.Value,_selectedExtension,observation));snapshot.Validate();if(snapshot.Table8.NumberOfNodes!=binding.PropertyProvider.NumberOfNodes)throw new InvalidOperationException($"Detailed property provider '{binding.PropertyProvider.ProviderId}' changed node count for '{elementId}'.");var row=snapshot.ToPart1State($"normative state {_selectedState}/{_selectedExtension}; provider={binding.PropertyProvider.ProviderId}");result[elementId]=row;ids[elementId]=row.StateId;}
        if(_trace.Count>0&&_trace[^1].StepIndex==observation.StepIndex)_trace[^1]=_trace[^1] with{PhysicalStateIdByElement=ids};return result;
    }

    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts,Iso52016HourlyDetailedConvergenceSummary convergence)
    {
        if(_trace.Count==0||_trace[^1].StepIndex!=finalObservation.StepIndex)throw new InvalidOperationException("Detailed Part3 trace commit is out of sequence.");_trace[^1]=_trace[^1] with{FinalOperativeTemperatureCelsius=finalObservation.OperativeTemperatureCelsius,SignedLoadWatts=signedLoadWatts,DetailedPropertyConvergence=convergence};_previousOperativeTemperatureCelsius=finalObservation.OperativeTemperatureCelsius;if(_trace[^1].Modes.RadMode is "RL" or "RH")_previousRadiationMode=_trace[^1].Modes.RadMode;
    }
}

public sealed record Iso52016Part3DetailedInteractiveIntegrationResult(EpbThermalBalanceResult ThermalBalance,Iso52016HourlySolverResult HourlySolverResult,IReadOnlyList<Iso52016Part3HourlyControlTrace> ControlTrace);

public static class Iso52016Part3DetailedInteractiveIntegration
{
    public static Iso52016Part3DetailedInteractiveIntegrationResult Calculate(Iso52016HourlySolverInput input,Iso52016Part3DetailedAdaptiveControlPlan plan,string profileId="ISO52016")
    {
        if(input.DynamicTransparentStatesByElementId is not null||input.InteractiveTransparentStateController is not null||input.DynamicDetailedTransparentStatesByElementId is not null||input.InteractiveDetailedTransparentStateController is not null)throw new InvalidOperationException("Detailed Part3 integration requires an ISO 52016-1 input without a competing adaptive-state owner.");
        var controller=new Iso52016Part3DetailedInteractiveController(plan);var controlled=input with{InteractiveDetailedTransparentStateController=controller};var calculated=Iso52016HourlySolver.Calculate(controlled);var balance=Iso52016ThermalBalanceFacade.ToThermalBalanceResult(controlled,calculated,profileId);return new(balance,calculated,controller.Trace.ToArray());
    }
}
