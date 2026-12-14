using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52022;

namespace IVANCALC.Epb.Iso52016Part3;

/// <summary>Context passed from ISO 52016-3 AVF orchestration to the externally owned M2-8 airflow/cavity physics provider.</summary>
public sealed record Iso52016Part3AvfPhysicsContext(
    string ElementId,
    string AvfModeIdentifier,
    string VentilationTypeIdentifier,
    Iso52016Part3Table9VentilationStateInput VentilationInput,
    Iso52016Part3Table17ClimateInput? ClimateInput,
    double? IncidentSolarIrradianceWattsPerSquareMetre,
    Iso52016Part3DetailedPropertySnapshot DetailedPropertySnapshot,
    Iso52016HourlyDetailedPropertyObservation Part1Observation);

/// <summary>
/// Matrix-ready AVF physics result. Positive node/zone heat-flux terms add heat to the corresponding ISO 52016-1 balance.
/// Pressure/buoyancy/wind are evidence flags only; their correlations remain owned by the provider.
/// </summary>
public sealed record Iso52016Part3AvfPhysicsResult(
    double VentilationAirFlowRateCubicMetresPerSecond,
    IReadOnlyList<double> AdditionalNodeHeatFluxWattsPerSquareMetre,
    double AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre,
    double AuxiliaryElectricPowerWatts,
    double? CavityAirTemperatureCelsius=null,
    double? CavityAirVelocityMetresPerSecond=null,
    double? PressureDifferencePascals=null,
    bool BuoyancyResolved=false,
    bool WindPressureResolved=false,
    bool MechanicalFlowResolved=false,
    string? ProvenanceNote=null)
{
    public void Validate(int numberOfNodes,string mode)
    {
        if(VentilationAirFlowRateCubicMetresPerSecond<0||!double.IsFinite(VentilationAirFlowRateCubicMetresPerSecond))throw new ArgumentOutOfRangeException(nameof(VentilationAirFlowRateCubicMetresPerSecond));
        if(AdditionalNodeHeatFluxWattsPerSquareMetre is null||AdditionalNodeHeatFluxWattsPerSquareMetre.Count!=numberOfNodes)throw new ArgumentException($"AVF physics must return {numberOfNodes} signed node heat-flux terms.",nameof(AdditionalNodeHeatFluxWattsPerSquareMetre));
        foreach(var q in AdditionalNodeHeatFluxWattsPerSquareMetre)if(!double.IsFinite(q))throw new ArgumentOutOfRangeException(nameof(AdditionalNodeHeatFluxWattsPerSquareMetre));
        if(!double.IsFinite(AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre));
        if(AuxiliaryElectricPowerWatts<0||!double.IsFinite(AuxiliaryElectricPowerWatts))throw new ArgumentOutOfRangeException(nameof(AuxiliaryElectricPowerWatts));
        foreach(var (v,n) in new[]{(CavityAirTemperatureCelsius,nameof(CavityAirTemperatureCelsius)),(CavityAirVelocityMetresPerSecond,nameof(CavityAirVelocityMetresPerSecond)),(PressureDifferencePascals,nameof(PressureDifferencePascals))})if(v is { } x&&!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);
        if(CavityAirVelocityMetresPerSecond is { } vel&&vel<0)throw new ArgumentOutOfRangeException(nameof(CavityAirVelocityMetresPerSecond));
        if(mode=="AVF_BUF"&&VentilationAirFlowRateCubicMetresPerSecond>1e-12)throw new InvalidOperationException("AVF_BUF must resolve to qV=0.");
    }
}

/// <summary>External M2-8 AVF physics owner. ISO 52016-3 selects the state and consumes the returned matrix-ready terms.</summary>
public interface IIso52016Part3AvfPhysicsProvider
{
    string ProviderId { get; }
    Iso52016Part3AvfPhysicsResult Resolve(Iso52016Part3AvfPhysicsContext context);
}

public enum Iso52016Part3AvfNativeCapabilityStatus { Supported, Unsupported }

/// <summary>Stage-E capability decision for the native ISO 52022-3 AVF bridge. It is intentionally narrower than the full ISO 52016-3 AVF state space.</summary>
public sealed record Iso52016Part3AvfNativeCapabilityResult(
    Iso52016Part3AvfNativeCapabilityStatus Status,
    string Code,
    string Description,
    bool RequiresIso52022System,
    bool ResolvesWindPressure)
{
    public bool IsSupported=>Status==Iso52016Part3AvfNativeCapabilityStatus.Supported;
}

public static class Iso52016Part3AvfNativeCapability
{
    public static Iso52016Part3AvfNativeCapabilityResult Evaluate(string avfModeIdentifier,string ventilationTypeIdentifier,Iso52022SystemDefinition? system)
    {
        var mode=Iso52016Part3AvfControlPlan.CanonicalMode(avfModeIdentifier);
        var vent=ventilationTypeIdentifier.Trim().ToUpperInvariant();
        if(!Iso52016Part3Tables7To18.VentilationModes.Any(x=>x.Identifier==mode))throw new ArgumentOutOfRangeException(nameof(avfModeIdentifier),$"Unknown AVF mode '{avfModeIdentifier}'.");
        if(!Iso52016Part3Tables7To18.VentilationTypes.Any(x=>x.Identifier==vent))throw new ArgumentOutOfRangeException(nameof(ventilationTypeIdentifier),$"Unknown AVF ventilation type '{ventilationTypeIdentifier}'.");
        if(mode=="AVF_BUF")return new(Iso52016Part3AvfNativeCapabilityStatus.Supported,"AVF_NATIVE_BUF","Buffer mode has no cavity ventilation; detailed thermo-optical properties remain owned by the detailed state provider and no extra airflow heat term is added.",false,false);
        if(vent=="AVF_HYB")return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_HYB_UNSUPPORTED","The native ISO 52022-3 bridge does not solve hybrid natural+mechanical pressure/flow fusion.",true,false);
        if(mode is "AVF_IE" or "AVF_EI")return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_THROUGHFLOW_UNSUPPORTED","The native single-gap ISO 52022-3 bridge cannot model IE/EI through-flow between indoor and outdoor environments.",true,false);
        if(mode is not("AVF_II" or "AVF_EE"))return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_MODE_UNSUPPORTED",$"Native AVF mode {mode} is not supported.",true,false);
        if(system is null)return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_M2_8_SYSTEM_REQUIRED","II/EE native AVF execution requires a physical ISO 52022-3 single-gap system definition.",true,false);
        try{system.ValidateDetailed();}
        catch(Exception ex){return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_M2_8_SYSTEM_INVALID",$"ISO 52022-3 physical system is outside the native AVF bridge applicability: {ex.Message}",true,false);}
        if(system.GapsOutsideToInside.Count!=1)return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_SINGLE_GAP_REQUIRED","Native AVF execution requires exactly one ventilated cavity gap; multi-gap systems require an external M2-8 owner.",true,false);
        if(vent=="AVF_NAT")return new(Iso52016Part3AvfNativeCapabilityStatus.Supported,"AVF_NATIVE_NAT_STACK_ONLY","Native II/EE natural ventilation uses ISO 52022-3 Annex-E opening/stack physics. Wind pressure is not resolved by this bridge.",true,false);
        if(vent=="AVF_MECH")return new(Iso52016Part3AvfNativeCapabilityStatus.Supported,"AVF_NATIVE_MECH","Native II/EE mechanical ventilation uses the declared mechanical air-flow rate and physical single-gap geometry.",true,false);
        return new(Iso52016Part3AvfNativeCapabilityStatus.Unsupported,"AVF_NATIVE_UNSUPPORTED","Unsupported native AVF configuration.",true,false);
    }
}

/// <summary>Native zero-flow owner for Table-10 AVF buffer mode. It adds no airflow heat or auxiliary-electric contribution.</summary>
public sealed class Iso52016Part3BufferAvfPhysicsProvider : IIso52016Part3AvfPhysicsProvider
{
    public string ProviderId=>"ISO52016-3_AVF_BUF_ZERO_FLOW";
    public Iso52016Part3AvfPhysicsResult Resolve(Iso52016Part3AvfPhysicsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if(Iso52016Part3AvfControlPlan.CanonicalMode(context.AvfModeIdentifier)!="AVF_BUF")throw new InvalidOperationException("Buffer AVF physics provider can only resolve AVF_BUF.");
        return new(0,new double[context.DetailedPropertySnapshot.Table8.NumberOfNodes],0,0,ProvenanceNote:"ISO 52016-3 Table-10 AVF_BUF: no cavity ventilation; no added airflow heat term.");
    }
}

/// <summary>Fixed provider for already resolved AVF physics. Useful when an upstream façade/airflow calculation owns the physics.</summary>
public sealed class Iso52016Part3FixedAvfPhysicsProvider : IIso52016Part3AvfPhysicsProvider
{
    private readonly Iso52016Part3AvfPhysicsResult _result;
    public Iso52016Part3FixedAvfPhysicsProvider(string providerId,Iso52016Part3AvfPhysicsResult result){ProviderId=string.IsNullOrWhiteSpace(providerId)?throw new ArgumentException("Provider id required.",nameof(providerId)):providerId;_result=result??throw new ArgumentNullException(nameof(result));}
    public string ProviderId { get; }
    public Iso52016Part3AvfPhysicsResult Resolve(Iso52016Part3AvfPhysicsContext context)=>_result;
}

/// <summary>
/// Native bridge to the already integrated ISO 52022-3 M2-8 owner. It covers a single ventilated gap connected to one environment:
/// BUF, II and EE. IE/EI through-flow and HYB are deliberately fail-closed because this ISO 52022-3 owner does not model them.
/// Annex E natural ventilation resolves stack/buoyancy only; wind pressure remains outside this bridge.
/// </summary>
public sealed class Iso52016Part3Iso52022AvfPhysicsProvider : IIso52016Part3AvfPhysicsProvider
{
    private readonly Iso52022SystemDefinition _system;
    private readonly EpbSolarProtectionPosition _position;
    private readonly double _fanSpecificPowerWattsPerCubicMetrePerSecond;
    public Iso52016Part3Iso52022AvfPhysicsProvider(Iso52022SystemDefinition singleGapSystem,EpbSolarProtectionPosition position,double fanSpecificPowerWattsPerCubicMetrePerSecond=0)
    {
        _system=singleGapSystem??throw new ArgumentNullException(nameof(singleGapSystem));_system.ValidateDetailed();
        if(_system.GapsOutsideToInside.Count!=1)throw new ArgumentException("Native Phase 7.19 ISO 52022 bridge requires exactly one cavity gap; multi-gap AVF remains an external M2-8 provider route.",nameof(singleGapSystem));
        if(fanSpecificPowerWattsPerCubicMetrePerSecond<0||!double.IsFinite(fanSpecificPowerWattsPerCubicMetrePerSecond))throw new ArgumentOutOfRangeException(nameof(fanSpecificPowerWattsPerCubicMetrePerSecond));
        _position=position;_fanSpecificPowerWattsPerCubicMetrePerSecond=fanSpecificPowerWattsPerCubicMetrePerSecond;
    }
    public string ProviderId=>"ISO52022-3_M2-8_Phase7.19_AVF_bridge";

    public Iso52016Part3AvfPhysicsResult Resolve(Iso52016Part3AvfPhysicsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);var nodes=context.DetailedPropertySnapshot.Table8.NumberOfNodes;
        if(context.VentilationTypeIdentifier=="AVF_HYB")throw new NotSupportedException("Native ISO 52022-3 bridge does not invent HYB natural+mechanical pressure/flow fusion; supply an external M2-8 AVF provider.");
        if(context.AvfModeIdentifier is "AVF_IE" or "AVF_EI")throw new NotSupportedException("Native ISO 52022-3 bridge represents a cavity connected to one environment and cannot model IE/EI through-flow; supply an external M2-8 AVF provider.");
        if(context.AvfModeIdentifier=="AVF_BUF")return new(0,new double[nodes],0,0,ProvenanceNote:"ISO 52022 bridge BUF: no cavity ventilation; no added airflow heat term.");
        if(context.AvfModeIdentifier is not("AVF_II" or "AVF_EE"))throw new ArgumentOutOfRangeException(nameof(context.AvfModeIdentifier));
        var toInterior=context.AvfModeIdentifier=="AVF_II";
        var gap0=_system.GapsOutsideToInside[0];Iso52022GasGap gap;
        if(context.VentilationTypeIdentifier=="AVF_NAT")
        {
            var openings=ToIso52022Openings(context.VentilationInput.NaturalVentOpenings??throw new InvalidOperationException("AVF_NAT requires Table 9 natural openings."));
            gap=gap0 with{Ventilation=toInterior?Iso52022GapVentilationKind.NaturalToInterior:Iso52022GapVentilationKind.NaturalToExterior,Openings=openings,PrescribedMeanVelocityMetresPerSecond=null};
        }
        else if(context.VentilationTypeIdentifier=="AVF_MECH")
        {
            var q=context.VentilationInput.MechanicalAirFlowRateCubicMetresPerSecond??throw new InvalidOperationException("AVF_MECH requires Table 9 mechanical qV.");if(!(q>0))throw new InvalidOperationException("Native ISO 52022 mechanical bridge requires qV>0 for II/EE; use AVF_BUF for zero-flow state.");
            var area=gap0.WidthMetres*gap0.ElementWidthMetres;var velocity=q/area;
            gap=gap0 with{Ventilation=toInterior?Iso52022GapVentilationKind.MechanicalToInterior:Iso52022GapVentilationKind.MechanicalToExterior,Openings=null,PrescribedMeanVelocityMetresPerSecond=velocity};
        }
        else throw new ArgumentOutOfRangeException(nameof(context.VentilationTypeIdentifier));
        var system=_system with{GapsOutsideToInside=new[]{gap}};
        var zone=context.Part1Observation.ZoneObservation;var incident=context.IncidentSolarIrradianceWattsPerSquareMetre??throw new InvalidOperationException("Native ISO 52022 AVF bridge requires incident solar irradiance on the adaptive element from the upstream climate/solar owner.");if(incident<0||!double.IsFinite(incident))throw new ArgumentOutOfRangeException(nameof(context.IncidentSolarIrradianceWattsPerSquareMetre));
        var table8=context.DetailedPropertySnapshot.Table8;var computationalSolar=incident>0?incident:1e-6;
        var bc=new Iso52022BoundaryConditions(Iso52022BoundaryConditionKind.Custom,zone.OutdoorAirTemperatureCelsius+273.15,zone.OutdoorAirTemperatureCelsius+273.15,Math.Max(table8.ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,1e-6),zone.AirTemperatureCelsius+273.15,zone.MeanRadiantTemperatureCelsius+273.15,Math.Max(table8.InternalConvectiveCoefficientWattsPerSquareMetreKelvin,1e-6),computationalSolar);
        var result=Iso52022Part3Calculator.CalculateDetailed(system,_position,bc);var thermal=incident>0?result.SolarOn:result.SolarOff;var velocityResolved=thermal.VentilatedGapVelocitiesMetresPerSecond.Single();var qv=velocityResolved*gap.WidthMetres*gap.ElementWidthMetres;var zoneFlux=toInterior?thermal.InwardVentilationWattsPerSquareMetre:0d;var mech=context.VentilationTypeIdentifier=="AVF_MECH";var aux=mech?qv*_fanSpecificPowerWattsPerCubicMetrePerSecond:0d;
        return new(qv,new double[nodes],zoneFlux,aux,null,velocityResolved,null,context.VentilationTypeIdentifier=="AVF_NAT",false,mech,$"{ProviderId}; mode={context.AvfModeIdentifier}; ISO 52022-3 Annex E natural route excludes wind pressure.");
    }

    private static Iso52022VentilationOpenings ToIso52022Openings(IReadOnlyList<Iso52016Part3NaturalVentOpening> rows)
    {
        if(rows.Count==0)throw new ArgumentException("At least one natural opening is required.",nameof(rows));double bottom=0,top=0,left=0,right=0,hole=0;
        foreach(var row in rows){row.Validate();var l=row.Location.Trim().ToLowerInvariant();if(l.Contains("bottom")||l.Contains("lower"))bottom+=row.AreaSquareMetres;else if(l.Contains("top")||l.Contains("upper"))top+=row.AreaSquareMetres;else if(l.Contains("left"))left+=row.AreaSquareMetres;else if(l.Contains("right"))right+=row.AreaSquareMetres;else if(l.Contains("hole")||l.Contains("perfor"))hole+=row.AreaSquareMetres;else throw new ArgumentException($"Unsupported Table 9 natural-opening location '{row.Location}' for the ISO 52022 Annex-E bridge. Use bottom/top/left/right/hole semantics or an external M2-8 provider.");}
        var o=new Iso52022VentilationOpenings(bottom,top,left,right,hole);o.Validate();return o;
    }
}

public sealed record Iso52016Part3AvfStateBinding(
    string ElementId,
    string AvfModeIdentifier,
    string VentilationTypeIdentifier,
    Iso52016Part3Table9VentilationStateInput VentilationInput,
    Iso52016Part3DetailedAdaptiveStateBinding DetailedStateBinding,
    IIso52016Part3AvfPhysicsProvider PhysicsProvider)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ElementId)||DetailedStateBinding is null||PhysicsProvider is null)throw new ArgumentException("AVF binding requires element id, detailed state and physics provider.");
        if(ElementId!=DetailedStateBinding.ElementId)throw new ArgumentException("AVF element id must equal detailed-state element id.");DetailedStateBinding.Validate();VentilationInput.Validate();
        if(!Iso52016Part3Tables7To18.VentilationModes.Any(x=>x.Identifier==AvfModeIdentifier))throw new ArgumentOutOfRangeException(nameof(AvfModeIdentifier));
        if(!Iso52016Part3Tables7To18.VentilationTypes.Any(x=>x.Identifier==VentilationTypeIdentifier))throw new ArgumentOutOfRangeException(nameof(VentilationTypeIdentifier));
        var hasNat=VentilationInput.NaturalVentOpenings is {Count:>0};var hasMech=VentilationInput.MechanicalAirFlowRateCubicMetresPerSecond is not null;
        if(VentilationTypeIdentifier=="AVF_NAT"&&!hasNat)throw new InvalidOperationException("AVF_NAT requires Table 9 natural openings.");
        if(VentilationTypeIdentifier=="AVF_MECH"&&!hasMech)throw new InvalidOperationException("AVF_MECH requires Table 9 mechanical qV.");
        if(VentilationTypeIdentifier=="AVF_HYB"&&(!hasNat||!hasMech))throw new InvalidOperationException("AVF_HYB requires both Table 9 natural openings and mechanical qV.");
    }
}

public sealed class Iso52016Part3AvfStateCatalog
{
    private readonly Dictionary<(string element,string mode),Iso52016Part3AvfStateBinding> _bindings;
    public Iso52016Part3AvfStateCatalog(IEnumerable<Iso52016Part3AvfStateBinding> bindings)
    {
        Bindings=(bindings??throw new ArgumentNullException(nameof(bindings))).ToArray();if(Bindings.Count==0)throw new ArgumentException("At least one AVF state binding is required.");foreach(var x in Bindings)x.Validate();_bindings=new();foreach(var x in Bindings)if(!_bindings.TryAdd((x.ElementId,x.AvfModeIdentifier),x))throw new ArgumentException($"Duplicate AVF binding {x.ElementId}/{x.AvfModeIdentifier}.");
        ElementIds=Bindings.Select(x=>x.ElementId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        foreach(var id in ElementIds){var counts=Bindings.Where(x=>x.ElementId==id).Select(x=>x.DetailedStateBinding.PropertyProvider.NumberOfNodes).Distinct().ToArray();if(counts.Length!=1)throw new InvalidOperationException($"AVF element '{id}' changes Table 8 node count across modes; node identity must remain stable.");}
    }
    public IReadOnlyList<Iso52016Part3AvfStateBinding> Bindings { get; }
    public IReadOnlyList<string> ElementIds { get; }
    public Iso52016Part3AvfStateBinding Resolve(string elementId,string mode)=>_bindings.TryGetValue((elementId,mode),out var b)?b:throw new KeyNotFoundException($"No physical AVF binding for element={elementId}, mode={mode}.");
    public Iso52016Part3AvfStateBinding InitialBinding(string elementId)=>_bindings.TryGetValue((elementId,"AVF_BUF"),out var b)?b:Bindings.Where(x=>x.ElementId==elementId).OrderBy(x=>x.AvfModeIdentifier,StringComparer.Ordinal).First();
}

public sealed record Iso52016Part3AvfControlPlan(
    Iso52016Part3AvfStateCatalog StateCatalog,
    IReadOnlyList<Iso52016Part3HourlyControlSignal> ControlSignals,
    IReadOnlyDictionary<string,string> PreferredModeByTable34RuleId,
    IReadOnlyList<Iso52016Part3Table17ClimateInput>? ClimateInputs=null,
    double PropertyConvergenceToleranceSameUnit=Iso52016Part3DetailedPropertyConvergence.NormativeDefaultToleranceSameUnit,
    int MaximumPropertyIterations=50,
    string? NeutralModeIdentifier=null,
    bool RequireTable17ClimateForNaturalVentilation=true)
{
    public void ValidateFor(Iso52016HourlySolverInput input)
    {
        input.Validate();if(ControlSignals is null||ControlSignals.Count!=input.Boundary.Count)throw new InvalidOperationException($"AVF ControlSignals must contain exactly {input.Boundary.Count} hourly rows.");foreach(var s in ControlSignals)s.Validate();
        if(PreferredModeByTable34RuleId is null)throw new ArgumentNullException(nameof(PreferredModeByTable34RuleId));foreach(var rule in Iso52016Part3AdaptiveReferenceData.AvfRules){if(!PreferredModeByTable34RuleId.TryGetValue(rule.RuleId,out var mode))throw new InvalidOperationException($"AVF control must explicitly select one candidate mode for Table 34 rule {rule.RuleId}.");mode=CanonicalMode(mode);if(!rule.CandidateAvfModes.Select(CanonicalMode).Contains(mode,StringComparer.Ordinal))throw new InvalidOperationException($"Preferred mode {mode} is not a Table 34 candidate for {rule.RuleId}.");foreach(var id in StateCatalog.ElementIds){try{_=StateCatalog.Resolve(id,mode);}catch(KeyNotFoundException ex){throw new InvalidOperationException($"AVF control selects mode {mode} for Table 34 rule {rule.RuleId}, but element {id} has no physical binding for that mode.",ex);}}}
        foreach(var id in StateCatalog.ElementIds){var e=input.Elements.SingleOrDefault(x=>x.ElementId==id)??throw new InvalidOperationException($"AVF state catalog references unknown ISO 52016-1 element '{id}'.");if(e.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"AVF state catalog element '{id}' must be TransparentExterior.");}
        if(!string.IsNullOrWhiteSpace(NeutralModeIdentifier)){var neutral=CanonicalMode(NeutralModeIdentifier);foreach(var id in StateCatalog.ElementIds){try{_=StateCatalog.Resolve(id,neutral);}catch(KeyNotFoundException ex){throw new InvalidOperationException($"AVF neutral mode {neutral} has no physical binding for element {id}.",ex);}}}
        var requiresClimate=RequireTable17ClimateForNaturalVentilation&&StateCatalog.Bindings.Any(x=>x.VentilationTypeIdentifier is "AVF_NAT" or "AVF_HYB");if(requiresClimate){if(ClimateInputs is null||ClimateInputs.Count!=input.Boundary.Count)throw new InvalidOperationException("NAT/HYB AVF requires one Table 17 climate row per hourly input row.");foreach(var c in ClimateInputs)c.Validate();}
        if(PropertyConvergenceToleranceSameUnit<0||!double.IsFinite(PropertyConvergenceToleranceSameUnit))throw new ArgumentOutOfRangeException(nameof(PropertyConvergenceToleranceSameUnit));if(MaximumPropertyIterations<1)throw new ArgumentOutOfRangeException(nameof(MaximumPropertyIterations));
    }
    public static string CanonicalMode(string mode)=>mode.Replace('-', '_').ToUpperInvariant();
}

/// <summary>Resolves the Table-34 footnote-a alternative from the ISO 52016-1 ventilation-air path ownership.</summary>
public static class Iso52016Part3AvfTable34PreferenceResolver
{
    public static IReadOnlyDictionary<string,string> Resolve(bool supplyAirViaCavity,bool extractAirViaCavity)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var rule in Iso52016Part3AdaptiveReferenceData.AvfRules)
        {
            var candidates=rule.CandidateAvfModes.Select(Iso52016Part3AvfControlPlan.CanonicalMode).ToArray();
            string selected;
            if(candidates.Contains("AVF_EI",StringComparer.Ordinal)) selected=supplyAirViaCavity?"AVF_EI":candidates.Single(x=>x!="AVF_EI");
            else if(candidates.Contains("AVF_IE",StringComparer.Ordinal)) selected=extractAirViaCavity?"AVF_IE":candidates.Single(x=>x!="AVF_IE");
            else throw new InvalidOperationException($"Table 34 rule {rule.RuleId} does not expose the expected supply/extract alternative.");
            if(!candidates.Contains(selected,StringComparer.Ordinal))throw new InvalidOperationException($"Resolved mode {selected} is not a Table 34 candidate for {rule.RuleId}.");
            result.Add(rule.RuleId,selected);
        }
        return result;
    }
}

public sealed record Iso52016Part3AvfHourlyTrace(
    int StepIndex,string Table34RuleId,string MainFunction,string AvfModeIdentifier,
    IReadOnlyDictionary<string,double> AirFlowRateCubicMetresPerSecondByElement,
    IReadOnlyDictionary<string,string> PhysicsProviderByElement,
    double ProvisionalOperativeTemperatureCelsius,
    double? FinalOperativeTemperatureCelsius=null,double? SignedLoadWatts=null,double AuxiliaryElectricPowerWatts=0,
    Iso52016HourlyDetailedConvergenceSummary? DetailedPropertyConvergence=null);

public sealed class Iso52016Part3AvfInteractiveController : IIso52016HourlyDetailedTransparentStateController
{
    private readonly Iso52016Part3AvfControlPlan _plan;private Iso52016HourlySolverInput? _input;private string? _selectedMode;private Iso52016Part3AvfRule? _selectedRule;private readonly List<Iso52016Part3AvfHourlyTrace> _trace=new();
    public Iso52016Part3AvfInteractiveController(Iso52016Part3AvfControlPlan plan){_plan=plan??throw new ArgumentNullException(nameof(plan));}
    public double PropertyConvergenceToleranceSameUnit=>_plan.PropertyConvergenceToleranceSameUnit;public int MaximumPropertyIterations=>_plan.MaximumPropertyIterations;public IReadOnlyList<Iso52016Part3AvfHourlyTrace> Trace=>_trace;
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input)
    {
        _plan.ValidateFor(input);_input=input;_trace.Clear();var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);
        foreach(var id in _plan.StateCatalog.ElementIds){var b=_plan.StateCatalog.InitialBinding(id);var nodeTemps=Enumerable.Repeat(input.InitialStateTemperatureCelsius,b.DetailedStateBinding.PropertyProvider.NumberOfNodes).ToArray();var obs=new Iso52016HourlyDetailedPropertyObservation(0,0,0,new(0,input.Boundary.OutdoorAirTemperatureCelsius[0],input.InitialStateTemperatureCelsius,input.InitialStateTemperatureCelsius,input.InitialStateTemperatureCelsius,0),new Dictionary<string,IReadOnlyList<double>>{{id,nodeTemps}});var snapshot=b.DetailedStateBinding.PropertyProvider.Resolve(new(id,b.DetailedStateBinding.StateNumber,b.DetailedStateBinding.StateExtensionNumber,obs));snapshot.Validate();result[id]=snapshot.ToPart1State($"initial AVF detailed state; mode={b.AvfModeIdentifier}; provider={b.DetailedStateBinding.PropertyProvider.ProviderId}");}
        return result;
    }
    public void SelectStates(Iso52016HourlyControlObservation observation)
    {
        if(_input is null)throw new InvalidOperationException("AVF controller was not initialized.");var signal=_plan.ControlSignals[observation.StepIndex];var day=signal.DayMode=="AUTO"?(signal.SolarHeightDegrees is { } sh?Iso52016Part3ModeDerivation.DayFromSolarHeight(sh):Iso52016Part3ModeDerivation.DayFromIrradiance(signal.IncidentSolarIrradianceWattsPerSquareMetre!.Value)):signal.DayMode;if(signal.HcMode=="AUTO")throw new InvalidOperationException("HC=AUTO must be materialized from completed previous-24h data before AVF solve.");if(signal.RadMode=="AUTO")throw new InvalidOperationException("RAD=AUTO must be resolved before Table 34 AVF selection; no AVF-specific radiation threshold is invented.");if(signal.HcMode=="NE"){if(string.IsNullOrWhiteSpace(_plan.NeutralModeIdentifier))throw new InvalidOperationException("HC=NE is outside ISO 52016-3 Table 34. An explicit physical NeutralModeIdentifier is required; no heating/cooling Table-34 row is invented.");_selectedRule=null;_selectedMode=Iso52016Part3AvfControlPlan.CanonicalMode(_plan.NeutralModeIdentifier);_trace.Add(new(observation.StepIndex,"T34-NE-OUTSIDE-TABLE34","explicit_neutral_state",_selectedMode,new Dictionary<string,double>(),new Dictionary<string,string>(),observation.OperativeTemperatureCelsius));return;}var hflow=Iso52016Part3ModeDerivation.HeatFlow(observation.OperativeTemperatureCelsius,observation.OutdoorAirTemperatureCelsius);_selectedRule=Iso52016Part3AdaptiveReferenceData.LookupAvfRule(day,signal.HcMode,signal.RadMode,hflow);_selectedMode=Iso52016Part3AvfControlPlan.CanonicalMode(_plan.PreferredModeByTable34RuleId[_selectedRule.RuleId]);_trace.Add(new(observation.StepIndex,_selectedRule.RuleId,_selectedRule.MainFunction,_selectedMode,new Dictionary<string,double>(),new Dictionary<string,string>(),observation.OperativeTemperatureCelsius));
    }
    public IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation observation)
    {
        if(_selectedMode is null||_input is null)throw new InvalidOperationException("AVF state must be selected before properties are resolved.");var result=new Dictionary<string,Iso52016HourlyDetailedTransparentState>(StringComparer.Ordinal);var qv=new Dictionary<string,double>(StringComparer.Ordinal);var providers=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var id in _plan.StateCatalog.ElementIds){var b=_plan.StateCatalog.Resolve(id,_selectedMode);var ds=b.DetailedStateBinding;var snapshot=ds.PropertyProvider.Resolve(new(id,ds.StateNumber,ds.StateExtensionNumber,observation));snapshot.Validate();var climate=_plan.ClimateInputs is null?null:_plan.ClimateInputs[observation.StepIndex];var signal=_plan.ControlSignals[observation.StepIndex];var physics=b.PhysicsProvider.Resolve(new(id,b.AvfModeIdentifier,b.VentilationTypeIdentifier,b.VentilationInput,climate,signal.IncidentSolarIrradianceWattsPerSquareMetre,snapshot,observation));physics.Validate(snapshot.Table8.NumberOfNodes,b.AvfModeIdentifier);var contribution=new Iso52016HourlyAvfContribution(b.AvfModeIdentifier,physics.VentilationAirFlowRateCubicMetresPerSecond,physics.AdditionalNodeHeatFluxWattsPerSquareMetre,physics.AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre,physics.AuxiliaryElectricPowerWatts,physics.CavityAirTemperatureCelsius,physics.CavityAirVelocityMetresPerSecond,physics.PressureDifferencePascals,physics.BuoyancyResolved,physics.WindPressureResolved,physics.MechanicalFlowResolved,b.PhysicsProvider.ProviderId,Iso52016Part3Standard.Source("6.5 / AVF",table:"Tables 9-11, 34",note:physics.ProvenanceNote));var state=snapshot.ToPart1State($"AVF mode={b.AvfModeIdentifier}; ventilation={b.VentilationTypeIdentifier}; detailed_provider={ds.PropertyProvider.ProviderId}; avf_provider={b.PhysicsProvider.ProviderId}") with{AvfContribution=contribution};result[id]=state;qv[id]=contribution.VentilationAirFlowRateCubicMetresPerSecond;providers[id]=b.PhysicsProvider.ProviderId;}
        if(_trace.Count>0&&_trace[^1].StepIndex==observation.StepIndex)_trace[^1]=_trace[^1] with{AirFlowRateCubicMetresPerSecondByElement=qv,PhysicsProviderByElement=providers};return result;
    }
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts,Iso52016HourlyDetailedConvergenceSummary convergence)
    {
        if(_trace.Count==0||_trace[^1].StepIndex!=finalObservation.StepIndex)throw new InvalidOperationException("AVF trace commit is out of sequence.");var aux=0d;if(_input is not null&&_trace[^1].AirFlowRateCubicMetresPerSecondByElement.Count>0){/* Auxiliary is reported by Part1; trace keeps a step summary below. */} _trace[^1]=_trace[^1] with{FinalOperativeTemperatureCelsius=finalObservation.OperativeTemperatureCelsius,SignedLoadWatts=signedLoadWatts,DetailedPropertyConvergence=convergence,AuxiliaryElectricPowerWatts=aux};
    }
}

public sealed record Iso52016Part3AvfInteractiveIntegrationResult(EpbThermalBalanceResult ThermalBalance,Iso52016HourlySolverResult HourlySolverResult,IReadOnlyList<Iso52016Part3AvfHourlyTrace> ControlTrace);
public static class Iso52016Part3AvfInteractiveIntegration
{
    public static Iso52016Part3AvfInteractiveIntegrationResult Calculate(Iso52016HourlySolverInput input,Iso52016Part3AvfControlPlan plan,string profileId="ISO52016")
    {
        if(input.DynamicTransparentStatesByElementId is not null||input.InteractiveTransparentStateController is not null||input.DynamicDetailedTransparentStatesByElementId is not null||input.InteractiveDetailedTransparentStateController is not null)throw new InvalidOperationException("AVF Part3 integration requires an ISO 52016-1 input without a competing adaptive-state owner.");var controller=new Iso52016Part3AvfInteractiveController(plan);var controlled=input with{InteractiveDetailedTransparentStateController=controller};var calculated=Iso52016HourlySolver.Calculate(controlled);var balance=Iso52016ThermalBalanceFacade.ToThermalBalanceResult(controlled,calculated,profileId);var trace=controller.Trace.ToArray();if(calculated.AdaptiveEnvelopeAuxiliaryPowerWatts is { } powers){for(var i=0;i<trace.Length&&i<powers.Count;i++)trace[i]=trace[i] with{AuxiliaryElectricPowerWatts=powers[i]};}return new(balance,calculated,trace);
    }
}
