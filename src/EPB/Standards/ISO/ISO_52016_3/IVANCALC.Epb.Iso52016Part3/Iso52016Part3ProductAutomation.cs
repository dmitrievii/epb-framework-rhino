using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Epb.Iso52016Part3;

public enum Iso52016Part3ProductStateAxis { Primary, SecondaryOption1, SecondaryOption2 }

public sealed record Iso52016Part3ProductStateOption(
    Iso52016Part3ProductStateAxis Axis,
    string OptionId,
    string Label,
    string Description,
    string Provenance)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(OptionId)||string.IsNullOrWhiteSpace(Label)||string.IsNullOrWhiteSpace(Provenance))
            throw new ArgumentException("Table 18 product-state option requires id, label and provenance.");
    }
}

/// <summary>Explicit product-compatible Table 18 combination. Missing axes mean the product does not expose that dimension.</summary>
public sealed record Iso52016Part3ProductStateCombination(
    string PhysicalStateId,
    string PrimaryOptionId,
    string? SecondaryOption1Id=null,
    string? SecondaryOption2Id=null,
    string? Provenance=null)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(PhysicalStateId)||string.IsNullOrWhiteSpace(PrimaryOptionId))
            throw new ArgumentException("Physical state id and primary option are required.");
    }
}

public sealed record Iso52016Part3AdaptiveProductDefinition(
    string ProductId,
    string ElementId,
    IReadOnlyList<Iso52016Part3ProductStateOption> Options,
    IReadOnlyList<Iso52016Part3ProductStateCombination>? AllowedCombinations,
    string ProductProvenance)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ProductId)||string.IsNullOrWhiteSpace(ElementId)||string.IsNullOrWhiteSpace(ProductProvenance))
            throw new ArgumentException("Adaptive product requires product id, element id and provenance.");
        if(Options is null||Options.Count==0)throw new ArgumentException("Adaptive product requires Table 18 state options.");
        foreach(var x in Options)x.Validate();
        var duplicate=Options.GroupBy(x=>(x.Axis,x.OptionId),new AxisOptionComparer()).FirstOrDefault(g=>g.Count()>1);
        if(duplicate is not null)throw new ArgumentException($"Duplicate Table 18 option {duplicate.Key.Axis}/{duplicate.Key.OptionId}.");
        if(!Options.Any(x=>x.Axis==Iso52016Part3ProductStateAxis.Primary))throw new ArgumentException("Table 18 product requires at least one primary state.");
    }
    private sealed class AxisOptionComparer:IEqualityComparer<(Iso52016Part3ProductStateAxis Axis,string OptionId)>
    { public bool Equals((Iso52016Part3ProductStateAxis Axis,string OptionId) x,(Iso52016Part3ProductStateAxis Axis,string OptionId) y)=>x.Axis==y.Axis&&StringComparer.Ordinal.Equals(x.OptionId,y.OptionId);public int GetHashCode((Iso52016Part3ProductStateAxis Axis,string OptionId) x)=>HashCode.Combine(x.Axis,StringComparer.Ordinal.GetHashCode(x.OptionId)); }
}

public sealed record Iso52016Part3PhysicalProductState(
    string ProductId,
    string ElementId,
    string PhysicalStateId,
    IReadOnlyDictionary<Iso52016Part3ProductStateAxis,string> OptionByAxis,
    string Provenance)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ProductId)||string.IsNullOrWhiteSpace(ElementId)||string.IsNullOrWhiteSpace(PhysicalStateId)||string.IsNullOrWhiteSpace(Provenance))throw new ArgumentException("Physical product state is incomplete.");
        if(!OptionByAxis.ContainsKey(Iso52016Part3ProductStateAxis.Primary))throw new ArgumentException("Physical product state requires primary option.");
    }
}

/// <summary>Materializes only explicitly product-compatible Table 18 states. It deliberately does not assume a Cartesian product across dimensions.</summary>
public static class Iso52016Part3Table18ProductStateMaterializer
{
    public static IReadOnlyList<Iso52016Part3PhysicalProductState> Materialize(Iso52016Part3AdaptiveProductDefinition product)
    {
        product.Validate();
        var axes=product.Options.Select(x=>x.Axis).Distinct().OrderBy(x=>x).ToArray();
        var multidimensional=axes.Length>1;
        var combinations=product.AllowedCombinations;
        if(multidimensional&&(combinations is null||combinations.Count==0))
            throw new InvalidOperationException("A multi-dimensional Table 18 product requires an explicit product compatibility matrix; ISO 52016-3 does not imply a Cartesian product of all state dimensions.");
        var rows=new List<Iso52016Part3PhysicalProductState>();
        if(combinations is null||combinations.Count==0)
        {
            var primary=product.Options.Where(x=>x.Axis==Iso52016Part3ProductStateAxis.Primary).OrderBy(x=>x.OptionId,StringComparer.Ordinal);
            foreach(var p in primary)rows.Add(new(product.ProductId,product.ElementId,$"{product.ProductId}:{p.OptionId}",new Dictionary<Iso52016Part3ProductStateAxis,string>{{Iso52016Part3ProductStateAxis.Primary,p.OptionId}},$"{product.ProductProvenance}; Table18 primary={p.OptionId}"));
        }
        else
        {
            foreach(var c in combinations.OrderBy(x=>x.PhysicalStateId,StringComparer.Ordinal))
            {
                c.Validate();var map=new Dictionary<Iso52016Part3ProductStateAxis,string>{{Iso52016Part3ProductStateAxis.Primary,c.PrimaryOptionId}};
                if(c.SecondaryOption1Id is not null)map[Iso52016Part3ProductStateAxis.SecondaryOption1]=c.SecondaryOption1Id;
                if(c.SecondaryOption2Id is not null)map[Iso52016Part3ProductStateAxis.SecondaryOption2]=c.SecondaryOption2Id;
                foreach(var axis in axes)
                {
                    if(!map.TryGetValue(axis,out var option))throw new InvalidOperationException($"Allowed combination '{c.PhysicalStateId}' omits declared Table 18 axis {axis}.");
                    if(!product.Options.Any(x=>x.Axis==axis&&x.OptionId==option))throw new KeyNotFoundException($"Allowed combination '{c.PhysicalStateId}' references unknown Table 18 option {axis}/{option}.");
                }
                if(map.Keys.Any(x=>!axes.Contains(x)))throw new InvalidOperationException($"Allowed combination '{c.PhysicalStateId}' supplies an undeclared Table 18 dimension.");
                rows.Add(new(product.ProductId,product.ElementId,c.PhysicalStateId,map,$"{product.ProductProvenance}; {c.Provenance??"explicit Table18 product compatibility matrix"}"));
            }
        }
        if(rows.Select(x=>x.PhysicalStateId).Distinct(StringComparer.Ordinal).Count()!=rows.Count)throw new ArgumentException("Physical Table 18 state ids must be unique.");
        foreach(var x in rows)x.Validate();return rows;
    }
}

/// <summary>Explicit bridge between Annex-C/control state identities and one physical Table-18 product state.</summary>
public sealed record Iso52016Part3ReferenceToPhysicalStateMap(int StateNumber,int StateExtensionNumber,string PhysicalStateId,string Provenance)
{
    public void Validate(){if(StateNumber<1||StateNumber>23||StateExtensionNumber<1)throw new ArgumentOutOfRangeException(nameof(StateNumber));if(string.IsNullOrWhiteSpace(PhysicalStateId)||string.IsNullOrWhiteSpace(Provenance))throw new ArgumentException("Reference-to-physical mapping requires physical state id and provenance.");}
}

public sealed record Iso52016Part3SimplifiedProductPropertyResult(
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TotalSolarEnergyTransmittance,
    double DaylightTransmittance,
    string ThermalPropertyOwner,
    string SolarPropertyOwner,
    string DaylightPropertyOwner,
    string Provenance)
{
    public void Validate(){if(!(ThermalTransmittanceWattsPerSquareMetreKelvin>0)||!double.IsFinite(ThermalTransmittanceWattsPerSquareMetreKelvin))throw new ArgumentOutOfRangeException(nameof(ThermalTransmittanceWattsPerSquareMetreKelvin));F(TotalSolarEnergyTransmittance,nameof(TotalSolarEnergyTransmittance));F(DaylightTransmittance,nameof(DaylightTransmittance));if(new[]{ThermalPropertyOwner,SolarPropertyOwner,DaylightPropertyOwner,Provenance}.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("Every product property requires owner provenance.");}private static void F(double x,string n){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}

public interface IIso52016Part3SimplifiedProductPropertyProvider
{
    string ProviderId { get; }
    Iso52016Part3SimplifiedProductPropertyResult Resolve(Iso52016Part3PhysicalProductState state);
}

public sealed class Iso52016Part3DeclaredSimplifiedProductPropertyProvider:IIso52016Part3SimplifiedProductPropertyProvider
{
    private readonly IReadOnlyDictionary<string,Iso52016Part3SimplifiedProductPropertyResult> _byState;
    public Iso52016Part3DeclaredSimplifiedProductPropertyProvider(string providerId,IReadOnlyDictionary<string,Iso52016Part3SimplifiedProductPropertyResult> byState){ProviderId=string.IsNullOrWhiteSpace(providerId)?throw new ArgumentException("Provider id required."):providerId;_byState=byState??throw new ArgumentNullException(nameof(byState));if(_byState.Count==0)throw new ArgumentException("At least one declared product property row is required.");foreach(var x in _byState.Values)x.Validate();}
    public string ProviderId { get; }
    public Iso52016Part3SimplifiedProductPropertyResult Resolve(Iso52016Part3PhysicalProductState state)=>_byState.TryGetValue(state.PhysicalStateId,out var x)?x:throw new KeyNotFoundException($"No declared physical properties for Table 18 state '{state.PhysicalStateId}'.");
}

public interface IIso52016Part3ProductDetailedPropertyProvider
{
    string ProviderId { get; }
    IIso52016Part3DetailedPropertyProvider Resolve(Iso52016Part3PhysicalProductState state);
}

public sealed record Iso52016Part3AutomatedProductStateCatalogResult(
    IReadOnlyList<Iso52016Part3PhysicalProductState> PhysicalStates,
    Iso52016Part3AdaptiveStateCatalog? SimplifiedCatalog,
    Iso52016Part3DetailedAdaptiveStateCatalog? DetailedCatalog,
    IReadOnlyList<Iso52016Part3ReferenceToPhysicalStateMap> ReferenceMap,
    string Provenance);

public static class Iso52016Part3ProductStateCatalogMaterializer
{
    public static Iso52016Part3AutomatedProductStateCatalogResult MaterializeSimplified(
        Iso52016Part3AdaptiveProductDefinition product,
        IReadOnlyList<Iso52016Part3ReferenceToPhysicalStateMap> referenceMap,
        IIso52016Part3SimplifiedProductPropertyProvider provider)
    {
        var states=Iso52016Part3Table18ProductStateMaterializer.Materialize(product);ValidateMap(states,referenceMap);var byId=states.ToDictionary(x=>x.PhysicalStateId,StringComparer.Ordinal);var bindings=new List<Iso52016Part3AdaptiveStateBinding>();
        foreach(var m in referenceMap){var ps=byId[m.PhysicalStateId];var p=provider.Resolve(ps);p.Validate();var state=new Iso52016Part3State(ps.PhysicalStateId,p.ThermalTransmittanceWattsPerSquareMetreKelvin,p.TotalSolarEnergyTransmittance,p.DaylightTransmittance,$"Table18 product={product.ProductId}; property_provider={provider.ProviderId}; U_owner={p.ThermalPropertyOwner}; g_owner={p.SolarPropertyOwner}; tauv_owner={p.DaylightPropertyOwner}; {p.Provenance}; map={m.Provenance}");bindings.Add(new(product.ElementId,m.StateNumber,m.StateExtensionNumber,state));}
        return new(states,new(bindings),null,referenceMap.ToArray(),$"ISO52016-3 Table18 automation; product={product.ProductId}; provider={provider.ProviderId}");
    }

    public static Iso52016Part3AutomatedProductStateCatalogResult MaterializeDetailed(
        Iso52016Part3AdaptiveProductDefinition product,
        IReadOnlyList<Iso52016Part3ReferenceToPhysicalStateMap> referenceMap,
        IIso52016Part3ProductDetailedPropertyProvider provider)
    {
        var states=Iso52016Part3Table18ProductStateMaterializer.Materialize(product);ValidateMap(states,referenceMap);var byId=states.ToDictionary(x=>x.PhysicalStateId,StringComparer.Ordinal);var bindings=new List<Iso52016Part3DetailedAdaptiveStateBinding>();
        foreach(var m in referenceMap){var ps=byId[m.PhysicalStateId];var p=provider.Resolve(ps)??throw new InvalidOperationException("Detailed product property provider returned null.");bindings.Add(new(product.ElementId,m.StateNumber,m.StateExtensionNumber,p));}
        return new(states,null,new(bindings),referenceMap.ToArray(),$"ISO52016-3 Table18 detailed automation; product={product.ProductId}; provider={provider.ProviderId}");
    }

    private static void ValidateMap(IReadOnlyList<Iso52016Part3PhysicalProductState> states,IReadOnlyList<Iso52016Part3ReferenceToPhysicalStateMap> map)
    {
        if(map is null||map.Count==0)throw new ArgumentException("Explicit Annex-C/control-state to physical Table 18 mapping is required.");foreach(var x in map)x.Validate();if(map.GroupBy(x=>(x.StateNumber,x.StateExtensionNumber)).Any(g=>g.Count()>1))throw new ArgumentException("Reference state mapping keys must be unique.");var ids=states.Select(x=>x.PhysicalStateId).ToHashSet(StringComparer.Ordinal);foreach(var x in map)if(!ids.Contains(x.PhysicalStateId))throw new KeyNotFoundException($"Reference mapping points to unknown physical Table 18 state '{x.PhysicalStateId}'.");
    }
}

public sealed record Iso52016Part3DiscreteEnvironmentalThreshold(int FromStateNumber,int ToStateNumber,double EnvironmentalConditionThreshold,string Provenance)
{
    public void Validate(){if(FromStateNumber<1||ToStateNumber<1||FromStateNumber==ToStateNumber||!double.IsFinite(EnvironmentalConditionThreshold)||string.IsNullOrWhiteSpace(Provenance))throw new ArgumentException("Discrete environmental transition is invalid.");}
}

/// <summary>Clause 6.7 discrete-state transition with product/manufacturer thresholds supplied explicitly. No generic threshold or hysteresis is invented.</summary>
public static class Iso52016Part3DiscreteEnvironmentalStateSelector
{
    public static int Select(int currentStateNumber,double previousCondition,double currentCondition,IReadOnlyList<Iso52016Part3DiscreteEnvironmentalThreshold> transitions)
    {
        if(currentStateNumber<1||!double.IsFinite(previousCondition)||!double.IsFinite(currentCondition))throw new ArgumentOutOfRangeException(nameof(currentStateNumber));if(transitions is null||transitions.Count==0)throw new ArgumentException("Discrete environmental control requires explicit state-transition thresholds.");foreach(var t in transitions)t.Validate();
        var outgoing=transitions.Where(x=>x.FromStateNumber==currentStateNumber).OrderBy(x=>x.ToStateNumber).ToArray();if(outgoing.Length==0)return currentStateNumber;
        var increasing=currentCondition>previousCondition;var decreasing=currentCondition<previousCondition;if(!increasing&&!decreasing)return currentStateNumber;
        var crossed=outgoing.Where(t=>increasing?previousCondition<t.EnvironmentalConditionThreshold&&currentCondition>=t.EnvironmentalConditionThreshold:previousCondition>t.EnvironmentalConditionThreshold&&currentCondition<=t.EnvironmentalConditionThreshold).ToArray();
        if(crossed.Length>1)throw new InvalidOperationException("Multiple discrete environmental transitions were crossed in one interval; a project/product transition order must be resolved explicitly.");return crossed.Length==1?crossed[0].ToStateNumber:currentStateNumber;
    }
}

public enum Iso52016Part3UserBehaviourApproach { Approach1Reference, Approach2ExternalDeviationSchedule, Approach3WeightedSeparateCalculations }

/// <summary>Approach 2 is intentionally an external reproducible schedule because ISO 52016-3 states that the approach is not worked out.</summary>
public sealed record Iso52016Part3Approach2DeviationSchedule(IReadOnlyList<double> DeviationFractionByStep,string AlgorithmId,string Version,string Provenance)
{
    public void Validate(){if(DeviationFractionByStep is null||DeviationFractionByStep.Count==0)throw new ArgumentException("Approach 2 requires an explicit deviation schedule.");foreach(var x in DeviationFractionByStep)if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(DeviationFractionByStep));if(new[]{AlgorithmId,Version,Provenance}.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("Approach 2 external schedule requires algorithm id, version and provenance.");}
}

public sealed record Iso52016Part3WeightedCalculationResult(string CalculationId,double Weight,double Value,string Provenance)
{
    public void Validate(){if(string.IsNullOrWhiteSpace(CalculationId)||string.IsNullOrWhiteSpace(Provenance)||Weight<0||!double.IsFinite(Weight)||!double.IsFinite(Value))throw new ArgumentException("Approach 3 weighted calculation row is invalid.");}
}

public static class Iso52016Part3UserBehaviour
{
    public static double Approach2RealizedDeviation(Iso52016Part3Approach2DeviationSchedule schedule,int step){schedule.Validate();if(step<0||step>=schedule.DeviationFractionByStep.Count)throw new ArgumentOutOfRangeException(nameof(step));return schedule.DeviationFractionByStep[step];}
    public static double Approach3WeightedResult(IReadOnlyList<Iso52016Part3WeightedCalculationResult> calculations)
    {
        if(calculations is null||calculations.Count<2)throw new ArgumentException("Approach 3 requires at least two separate calculations.");foreach(var x in calculations)x.Validate();var sum=calculations.Sum(x=>x.Weight);if(Math.Abs(sum-1)>1e-9)throw new InvalidOperationException($"Approach 3 weights must sum to 1; got {sum:R}.");return calculations.Sum(x=>x.Weight*x.Value);
    }
}

public sealed record Iso52016Part3IntegratedControlContext(int StepIndex,Iso52016HourlyControlObservation Observation,Iso52016Part3HourlyControlSignal Signal,int? PreviousStateNumber,int PreviousStateExtensionNumber);
public sealed record Iso52016Part3IntegratedControlDecision(int StateNumber,int StateExtensionNumber,string DecisionId,string AlgorithmId,string AlgorithmVersion,string Provenance)
{
    public void Validate(){if(StateNumber<1||StateNumber>23||StateExtensionNumber<1||new[]{DecisionId,AlgorithmId,AlgorithmVersion,Provenance}.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("External integrated-control decision is invalid.");}
}
public interface IIso52016Part3IntegratedController { string ControllerId { get; } Iso52016Part3IntegratedControlDecision Decide(Iso52016Part3IntegratedControlContext context); }

public sealed record Iso52016Part3IntegratedControlPlan(IIso52016Part3IntegratedController Controller,Iso52016Part3AdaptiveStateCatalog StateCatalog,IReadOnlyList<Iso52016Part3HourlyControlSignal> ControlSignals,int? InitialStateNumber=null,int InitialStateExtensionNumber=1)
{
    public void ValidateFor(Iso52016HourlySolverInput input){if(Controller is null||string.IsNullOrWhiteSpace(Controller.ControllerId))throw new InvalidOperationException("CNTRL_INTEGR requires an explicit external controller with provenance.");if(ControlSignals is null||ControlSignals.Count!=input.Boundary.Count)throw new InvalidOperationException("Integrated control signal count must match hourly boundary rows.");foreach(var s in ControlSignals)s.Validate();foreach(var id in StateCatalog.ElementIds){var e=input.Elements.SingleOrDefault(x=>x.ElementId==id)??throw new InvalidOperationException($"Integrated state catalog references unknown element '{id}'.");if(e.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException("Integrated adaptive states require transparent exterior elements.");}}
}

public sealed class Iso52016Part3IntegratedTransparentController:IIso52016HourlyTransparentStateController
{
    private readonly Iso52016Part3IntegratedControlPlan _plan;private int? _previous;private int _extension;private Iso52016HourlySolverInput? _input;private readonly List<Iso52016Part3IntegratedControlDecision> _trace=new();
    public Iso52016Part3IntegratedTransparentController(Iso52016Part3IntegratedControlPlan plan){_plan=plan??throw new ArgumentNullException(nameof(plan));_previous=plan.InitialStateNumber;_extension=plan.InitialStateExtensionNumber;}
    public IReadOnlyList<Iso52016Part3IntegratedControlDecision> Trace=>_trace;
    public void BeginSimulation(Iso52016HourlySolverInput input){_plan.ValidateFor(input);_input=input;_trace.Clear();_previous=_plan.InitialStateNumber;_extension=_plan.InitialStateExtensionNumber;}
    public IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation observation){if(_input is null)throw new InvalidOperationException("Controller was not initialized.");var d=_plan.Controller.Decide(new(observation.StepIndex,observation,_plan.ControlSignals[observation.StepIndex],_previous,_extension));d.Validate();var result=new Dictionary<string,Iso52016HourlyTransparentState>(StringComparer.Ordinal);foreach(var id in _plan.StateCatalog.ElementIds){var s=_plan.StateCatalog.Resolve(id,d.StateNumber,d.StateExtensionNumber);result[id]=new(s.StateId,s.ThermalTransmittanceWattsPerSquareMetreKelvin,s.TotalSolarEnergyTransmittance,s.DaylightTransmittance,Iso52016Part3Standard.Source("6.8",note:$"CNTRL_INTEGR external controller={_plan.Controller.ControllerId}; algorithm={d.AlgorithmId}/{d.AlgorithmVersion}; {d.Provenance}"));}_previous=d.StateNumber;_extension=d.StateExtensionNumber;_trace.Add(d);return result;}
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts){}
}

public static class Iso52016Part3IntegratedExternalIntegration
{
    public static Iso52016Part3InteractiveIntegrationResult Calculate(Iso52016HourlySolverInput input,Iso52016Part3IntegratedControlPlan plan,string profileId="ISO52016")
    {
        if(input.DynamicTransparentStatesByElementId is not null||input.InteractiveTransparentStateController is not null||input.DynamicDetailedTransparentStatesByElementId is not null||input.InteractiveDetailedTransparentStateController is not null)throw new InvalidOperationException("Integrated Part3 route requires no competing adaptive-state owner.");var controller=new Iso52016Part3IntegratedTransparentController(plan);var controlled=input with{InteractiveTransparentStateController=controller};var calculated=Iso52016HourlySolver.Calculate(controlled);var balance=Iso52016ThermalBalanceFacade.ToThermalBalanceResult(controlled,calculated,profileId);var traces=controller.Trace.Select((d,i)=>new Iso52016Part3HourlyControlTrace(i,$"CNTRL_INTEGR:{d.DecisionId}",null,new("DA","NE","TN","RX","UNOCC","GX","LX","HFLIN"),new Dictionary<string,string>(),0,0)).ToArray();return new(balance,calculated,traces);
    }
}

public sealed record Iso52016Part3Completed24hControlHistory(double HeatingNeedKilowattHours,double CoolingNeedKilowattHours,double MeanOperativeTemperatureCelsius,double MeanOutdoorTemperatureCelsius);
public sealed record Iso52016Part3AutomaticControlSeriesRow(double? SolarHeightDegrees,double IncidentPlaneIrradianceWattsPerSquareMetre,double OccupancyFactor,Iso52016Part3Completed24hControlHistory History,string? OccupancyModeOverride=null,double? InternalDeskIlluminanceLux=null);

public static class Iso52016Part3AutomaticControlSignalSeriesMaterializer
{
    public static IReadOnlyList<Iso52016Part3HourlyControlSignal> Materialize(IReadOnlyList<Iso52016Part3AutomaticControlSeriesRow> rows,Iso52016Part3HcAutomaticMethod method=Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1)
    {
        if(rows is null||rows.Count==0)throw new ArgumentException("Automatic control series requires hourly rows.");var result=new List<Iso52016Part3HourlyControlSignal>(rows.Count);foreach(var r in rows){if(r.OccupancyFactor<0||!double.IsFinite(r.OccupancyFactor))throw new ArgumentOutOfRangeException(nameof(rows));var occ=(r.OccupancyModeOverride??(r.OccupancyFactor>0?"OCC-AW":"UNOCC")).Trim().ToUpperInvariant();if(occ is not ("OCC-AW" or "OCC-SLP" or "UNOCC"))throw new ArgumentOutOfRangeException(nameof(r.OccupancyModeOverride));var h=r.History;var input=new Iso52016Part3AutomaticControlSignalInput(r.SolarHeightDegrees,r.IncidentPlaneIrradianceWattsPerSquareMetre,occ=="OCC-AW",occ=="OCC-SLP",occ=="UNOCC",method,h.HeatingNeedKilowattHours,h.CoolingNeedKilowattHours,h.MeanOperativeTemperatureCelsius,h.MeanOutdoorTemperatureCelsius,r.InternalDeskIlluminanceLux);result.Add(Iso52016Part3AutomaticControlSignalMaterializer.Materialize(input));}return result;
    }
}
