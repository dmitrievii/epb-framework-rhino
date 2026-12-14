using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52016;

/// <summary>One state-dependent conductance edge of a detailed adaptive transparent element. Node indices are one-based and stable between states.</summary>
public sealed record Iso52016DetailedNodeConnection(int FromNode,int ToNode,double ConductanceWattsPerSquareMetreKelvin)
{
    public void Validate(int nodeCount)
    {
        if(FromNode<1||FromNode>nodeCount||ToNode<1||ToNode>nodeCount||FromNode==ToNode)throw new ArgumentOutOfRangeException(nameof(FromNode));
        if(!(ConductanceWattsPerSquareMetreKelvin>0)||!double.IsFinite(ConductanceWattsPerSquareMetreKelvin))throw new ArgumentOutOfRangeException(nameof(ConductanceWattsPerSquareMetreKelvin));
    }
}


/// <summary>
/// Matrix-ready contribution from an actively ventilated facade state. ISO 52016-1 consumes the already-resolved
/// heat/airflow terms but does not own the M2-8 airflow, pressure, buoyancy or cavity-property calculation.
/// Node and zone heat fluxes are positive into the corresponding Part 1 energy balance.
/// </summary>
public sealed record Iso52016HourlyAvfContribution(
    string AvfModeIdentifier,
    double VentilationAirFlowRateCubicMetresPerSecond,
    IReadOnlyList<double> AdditionalNodeHeatFluxWattsPerSquareMetre,
    double AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre,
    double AuxiliaryElectricPowerWatts,
    double? CavityAirTemperatureCelsius,
    double? CavityAirVelocityMetresPerSecond,
    double? PressureDifferencePascals,
    bool BuoyancyResolved,
    bool WindPressureResolved,
    bool MechanicalFlowResolved,
    string PhysicsProviderId,
    EpbSourceReference Source)
{
    public void Validate(int numberOfNodes)
    {
        if(!new[]{"AVF_BUF","AVF_IE","AVF_EI","AVF_II","AVF_EE"}.Contains(AvfModeIdentifier,StringComparer.Ordinal))throw new ArgumentOutOfRangeException(nameof(AvfModeIdentifier));
        if(VentilationAirFlowRateCubicMetresPerSecond<0||!double.IsFinite(VentilationAirFlowRateCubicMetresPerSecond))throw new ArgumentOutOfRangeException(nameof(VentilationAirFlowRateCubicMetresPerSecond));
        if(AdditionalNodeHeatFluxWattsPerSquareMetre is null||AdditionalNodeHeatFluxWattsPerSquareMetre.Count!=numberOfNodes)throw new ArgumentException($"AVF contribution requires one node heat-flux term per detailed node ({numberOfNodes}).",nameof(AdditionalNodeHeatFluxWattsPerSquareMetre));
        foreach(var q in AdditionalNodeHeatFluxWattsPerSquareMetre)if(!double.IsFinite(q))throw new ArgumentOutOfRangeException(nameof(AdditionalNodeHeatFluxWattsPerSquareMetre));
        if(!double.IsFinite(AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre));
        if(AuxiliaryElectricPowerWatts<0||!double.IsFinite(AuxiliaryElectricPowerWatts))throw new ArgumentOutOfRangeException(nameof(AuxiliaryElectricPowerWatts));
        foreach(var (v,n) in new[]{(CavityAirTemperatureCelsius,nameof(CavityAirTemperatureCelsius)),(CavityAirVelocityMetresPerSecond,nameof(CavityAirVelocityMetresPerSecond)),(PressureDifferencePascals,nameof(PressureDifferencePascals))})if(v is { } x&&!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);
        if(CavityAirVelocityMetresPerSecond is { } vel&&vel<0)throw new ArgumentOutOfRangeException(nameof(CavityAirVelocityMetresPerSecond));
        if(string.IsNullOrWhiteSpace(PhysicsProviderId))throw new ArgumentException("AVF physics provider id is required.",nameof(PhysicsProviderId));
        if(AvfModeIdentifier=="AVF_BUF"&&VentilationAirFlowRateCubicMetresPerSecond>1e-12)throw new InvalidOperationException("AVF_BUF is the no-cavity-ventilation state and cannot carry a non-zero qV.");
    }
}

/// <summary>
/// Matrix-ready detailed transparent-element state supplied by an adaptive-envelope/property owner.
/// ISO 52016-1 consumes these values but does not derive the external M2-8 thermo-optical properties.
/// </summary>
public sealed record Iso52016HourlyDetailedTransparentState(
    string StateId,
    int NumberOfNodes,
    IReadOnlyList<double> NodeHeatCapacitiesJoulesPerSquareMetreKelvin,
    IReadOnlyList<Iso52016DetailedNodeConnection> NodeConductances,
    double InternalConvectiveCoefficientWattsPerSquareMetreKelvin,
    double InternalRadiativeCoefficientWattsPerSquareMetreKelvin,
    double ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,
    double ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,
    IReadOnlyList<double> EffectiveSolarAbsorptanceByNode,
    double DirectSolarTransmittance,
    double DaylightTransmittance,
    bool RequiresPropertyIteration,
    IReadOnlyDictionary<string,double>? ConvergencePropertyValuesByIdSameUnit,
    EpbSourceReference Source,
    Iso52016HourlyAvfContribution? AvfContribution = null)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(StateId))throw new ArgumentException("StateId is required.",nameof(StateId));
        if(NumberOfNodes<2||NumberOfNodes>10)throw new ArgumentOutOfRangeException(nameof(NumberOfNodes));
        if(NodeHeatCapacitiesJoulesPerSquareMetreKelvin is null||NodeHeatCapacitiesJoulesPerSquareMetreKelvin.Count!=NumberOfNodes)throw new ArgumentException("Detailed state requires one node heat capacity per node.",nameof(NodeHeatCapacitiesJoulesPerSquareMetreKelvin));
        foreach(var c in NodeHeatCapacitiesJoulesPerSquareMetreKelvin)if(c<0||!double.IsFinite(c))throw new ArgumentOutOfRangeException(nameof(NodeHeatCapacitiesJoulesPerSquareMetreKelvin));
        if(NodeConductances is null||NodeConductances.Count==0)throw new ArgumentException("Detailed state requires at least one node conductance.",nameof(NodeConductances));
        foreach(var c in NodeConductances)c.Validate(NumberOfNodes);
        if(EffectiveSolarAbsorptanceByNode is null||EffectiveSolarAbsorptanceByNode.Count!=NumberOfNodes)throw new ArgumentException("Detailed state requires one effective solar absorptance per node.",nameof(EffectiveSolarAbsorptanceByNode));
        foreach(var a in EffectiveSolarAbsorptanceByNode)Fraction(a,nameof(EffectiveSolarAbsorptanceByNode));
        NonNegative(InternalConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(InternalConvectiveCoefficientWattsPerSquareMetreKelvin));
        NonNegative(InternalRadiativeCoefficientWattsPerSquareMetreKelvin,nameof(InternalRadiativeCoefficientWattsPerSquareMetreKelvin));
        NonNegative(ExternalConvectiveCoefficientWattsPerSquareMetreKelvin,nameof(ExternalConvectiveCoefficientWattsPerSquareMetreKelvin));
        NonNegative(ExternalRadiativeCoefficientWattsPerSquareMetreKelvin,nameof(ExternalRadiativeCoefficientWattsPerSquareMetreKelvin));
        Fraction(DirectSolarTransmittance,nameof(DirectSolarTransmittance)); Fraction(DaylightTransmittance,nameof(DaylightTransmittance));
        AvfContribution?.Validate(NumberOfNodes);
        if(RequiresPropertyIteration)
        {
            if(ConvergencePropertyValuesByIdSameUnit is null||ConvergencePropertyValuesByIdSameUnit.Count==0)throw new ArgumentException("Iterative detailed state requires explicit convergence properties.",nameof(ConvergencePropertyValuesByIdSameUnit));
            foreach(var (id,value) in ConvergencePropertyValuesByIdSameUnit){if(string.IsNullOrWhiteSpace(id)||!double.IsFinite(value))throw new ArgumentException("Convergence property identifiers and values must be non-empty/finite.",nameof(ConvergencePropertyValuesByIdSameUnit));}
        }
    }
    private static void NonNegative(double x,string n){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
    private static void Fraction(double x,string n){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}

/// <summary>Detailed-element thermal observation passed back to an external property owner during Clause 6.5.2 iteration.</summary>
public sealed record Iso52016HourlyDetailedPropertyObservation(
    int StepIndex,
    int PropertyIterationIndex,
    double AppliedLoadWatts,
    Iso52016HourlyControlObservation ZoneObservation,
    IReadOnlyDictionary<string,IReadOnlyList<double>> NodeTemperaturesCelsiusByElementId);

public sealed record Iso52016HourlyDetailedConvergenceAttempt(
    string Purpose,double AppliedLoadWatts,int PropertyIterations,bool Converged,double MaxAbsolutePropertyChangeSameUnit);

public sealed record Iso52016HourlyDetailedConvergenceSummary(
    int StepIndex,IReadOnlyList<Iso52016HourlyDetailedConvergenceAttempt> Attempts);

/// <summary>
/// Interactive detailed adaptive state seam. State selection/property derivation remains outside ISO 52016-1;
/// ISO 52016-1 owns the node matrix and repeatedly requests state-dependent properties until the controller's
/// convergence settings are satisfied.
/// </summary>
public interface IIso52016HourlyDetailedTransparentStateController
{
    double PropertyConvergenceToleranceSameUnit { get; }
    int MaximumPropertyIterations { get; }
    IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> BeginSimulation(Iso52016HourlySolverInput input);
    void SelectStates(Iso52016HourlyControlObservation provisionalObservation);
    IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState> ResolveProperties(Iso52016HourlyDetailedPropertyObservation observation);
    void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts,Iso52016HourlyDetailedConvergenceSummary convergence);
}
