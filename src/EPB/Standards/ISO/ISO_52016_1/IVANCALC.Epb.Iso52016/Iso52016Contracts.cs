using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso52016;

public enum Iso52016ElementKind { OpaqueExterior, TransparentExterior, OpaqueInterzone, StrictGround }
public enum Iso52016MassDistributionClass { I, E, IE, D, M }

/// <summary>Optional per-hour transparent-element state supplied by adaptive-envelope standards such as ISO 52016-3.</summary>
public sealed record Iso52016HourlyTransparentState(
    string StateId,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double TotalSolarEnergyTransmittance,
    double DaylightTransmittance,
    EpbSourceReference Source)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(StateId)) throw new ArgumentException("StateId is required.",nameof(StateId));
        if(!(ThermalTransmittanceWattsPerSquareMetreKelvin>0)||!double.IsFinite(ThermalTransmittanceWattsPerSquareMetreKelvin)) throw new ArgumentOutOfRangeException(nameof(ThermalTransmittanceWattsPerSquareMetreKelvin));
        if(TotalSolarEnergyTransmittance<0||TotalSolarEnergyTransmittance>1||!double.IsFinite(TotalSolarEnergyTransmittance)) throw new ArgumentOutOfRangeException(nameof(TotalSolarEnergyTransmittance));
        if(DaylightTransmittance<0||DaylightTransmittance>1||!double.IsFinite(DaylightTransmittance)) throw new ArgumentOutOfRangeException(nameof(DaylightTransmittance));
    }
}

public sealed record Iso52016ZoneInput(
    string ZoneId,
    double UsefulFloorAreaSquareMetres,
    double InternalEnvironmentHeatCapacityJoulesPerKelvin,
    double ThermalBridgeHeatTransferCoefficientWattsPerKelvin,
    double InternalGainsConvectiveFraction,
    double SolarGainsConvectiveFraction,
    double HeatingEmissionConvectiveFraction,
    double CoolingEmissionConvectiveFraction,
    double MaximumHeatingPowerWatts,
    double MaximumCoolingPowerWatts,
    double ExternalSkyTemperatureDifferenceKelvin = 11.0)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ZoneId)) throw new ArgumentException("Zone id is required.", nameof(ZoneId));
        Positive(UsefulFloorAreaSquareMetres, nameof(UsefulFloorAreaSquareMetres));
        Positive(InternalEnvironmentHeatCapacityJoulesPerKelvin, nameof(InternalEnvironmentHeatCapacityJoulesPerKelvin));
        NonNegative(ThermalBridgeHeatTransferCoefficientWattsPerKelvin, nameof(ThermalBridgeHeatTransferCoefficientWattsPerKelvin));
        Fraction(InternalGainsConvectiveFraction, nameof(InternalGainsConvectiveFraction));
        Fraction(SolarGainsConvectiveFraction, nameof(SolarGainsConvectiveFraction));
        Fraction(HeatingEmissionConvectiveFraction, nameof(HeatingEmissionConvectiveFraction));
        Fraction(CoolingEmissionConvectiveFraction, nameof(CoolingEmissionConvectiveFraction));
        NonNegative(MaximumHeatingPowerWatts, nameof(MaximumHeatingPowerWatts));
        NonNegative(MaximumCoolingPowerWatts, nameof(MaximumCoolingPowerWatts));
        NonNegative(ExternalSkyTemperatureDifferenceKelvin, nameof(ExternalSkyTemperatureDifferenceKelvin));
    }
    private static void Positive(double v,string n){if(!(v>0)||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be finite and > 0.");}
    private static void NonNegative(double v,string n){if(v<0||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be finite and >= 0.");}
    private static void Fraction(double v,string n){if(v<0||v>1||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be in 0..1.");}
}

public sealed record Iso52016ElementInput(
    string ElementId,
    Iso52016ElementKind Kind,
    double AreaSquareMetres,
    double? ComponentThermalResistanceSquareMetreKelvinPerWatt,
    double? ThermalTransmittanceWattsPerSquareMetreKelvin,
    double ArealHeatCapacityJoulesPerSquareMetreKelvin,
    Iso52016MassDistributionClass MassDistributionClass,
    double SolarAbsorptance,
    double TotalSolarEnergyTransmittance,
    double InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
    double SkyViewFactor,
    string SolarOrientationId,
    double? VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt = null,
    double? GroundLayerThermalResistanceSquareMetreKelvinPerWatt = null,
    double? GroundArealHeatCapacityJoulesPerSquareMetreKelvin = null,
    IReadOnlyList<double>? VirtualGroundTemperaturesCelsiusByMonth = null,
    EpbSourceReference? Source = null)
{
    /// <summary>Optional visible/daylight transmittance for transparent elements. Thermal ISO 52016-1 does not consume it directly; same-hour lighting/daylight controllers may.</summary>
    public double? DaylightTransmittance { get; init; }

    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ElementId)) throw new ArgumentException("Element id is required.", nameof(ElementId));
        if(DaylightTransmittance is { } tv && (tv<0d||tv>1d||!double.IsFinite(tv))) throw new ArgumentOutOfRangeException(nameof(DaylightTransmittance),tv,"Must be in 0..1 when supplied.");
        if(string.IsNullOrWhiteSpace(SolarOrientationId)) throw new ArgumentException("Solar orientation id is required.", nameof(SolarOrientationId));
        Pos(AreaSquareMetres,nameof(AreaSquareMetres));
        NonNeg(ArealHeatCapacityJoulesPerSquareMetreKelvin,nameof(ArealHeatCapacityJoulesPerSquareMetreKelvin));
        Frac(SolarAbsorptance,nameof(SolarAbsorptance)); Frac(TotalSolarEnergyTransmittance,nameof(TotalSolarEnergyTransmittance)); Frac(SkyViewFactor,nameof(SkyViewFactor));
        Pos(InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,nameof(InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin));
        Pos(InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,nameof(InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin));
        if(Kind==Iso52016ElementKind.StrictGround)
        {
            Pos(ComponentThermalResistanceSquareMetreKelvinPerWatt ?? double.NaN,nameof(ComponentThermalResistanceSquareMetreKelvinPerWatt));
            Pos(GroundLayerThermalResistanceSquareMetreKelvinPerWatt ?? double.NaN,nameof(GroundLayerThermalResistanceSquareMetreKelvinPerWatt));
            Pos(VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt ?? double.NaN,nameof(VirtualGroundLayerThermalResistanceSquareMetreKelvinPerWatt));
            NonNeg(GroundArealHeatCapacityJoulesPerSquareMetreKelvin ?? double.NaN,nameof(GroundArealHeatCapacityJoulesPerSquareMetreKelvin));
            if(VirtualGroundTemperaturesCelsiusByMonth is null || VirtualGroundTemperaturesCelsiusByMonth.Count!=12)
                throw new ArgumentException("Strict-ground element requires exactly 12 monthly virtual-ground temperatures from the ISO 13370 preprocessing route.",nameof(VirtualGroundTemperaturesCelsiusByMonth));
            for(var m=0;m<12;m++) Finite(VirtualGroundTemperaturesCelsiusByMonth[m],$"{nameof(VirtualGroundTemperaturesCelsiusByMonth)}[{m}]");
        }
        else
        {
            Pos(ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,nameof(ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin));
            NonNeg(ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,nameof(ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin));
            if(Kind==Iso52016ElementKind.TransparentExterior) Pos(ThermalTransmittanceWattsPerSquareMetreKelvin ?? double.NaN,nameof(ThermalTransmittanceWattsPerSquareMetreKelvin));
            else Pos(ComponentThermalResistanceSquareMetreKelvinPerWatt ?? double.NaN,nameof(ComponentThermalResistanceSquareMetreKelvinPerWatt));
        }
    }
    private static void Pos(double v,string n){if(!(v>0)||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be finite and > 0.");}
    private static void NonNeg(double v,string n){if(v<0||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be finite and >= 0.");}
    private static void Frac(double v,string n){if(v<0||v>1||!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be in 0..1.");}
    private static void Finite(double v,string n){if(!double.IsFinite(v))throw new ArgumentOutOfRangeException(n,v,"Must be finite.");}
}

public sealed record Iso52016HourlyBoundaryInput(
    IReadOnlyList<double> DurationSeconds,
    IReadOnlyList<double> OutdoorAirTemperatureCelsius,
    IReadOnlyList<double> SupplyAirTemperatureCelsius,
    IReadOnlyList<double> VentilationHeatTransferCoefficientWattsPerKelvin,
    IReadOnlyList<double> InternalHeatGainsWatts,
    IReadOnlyList<double> HeatingSetpointCelsius,
    IReadOnlyList<double> CoolingSetpointCelsius,
    IReadOnlyDictionary<string,IReadOnlyList<double>> IncidentSolarIrradianceByOrientationWattsPerSquareMetre,
    IReadOnlyList<int>? MonthIndexOneBased = null,
    IReadOnlyDictionary<string,IReadOnlyList<double>>? AdjacentSurfaceTemperatureCelsiusByElementId = null)
{
    /// <summary>Source-owned distribution/pump heat applied directly to zone air.
    /// These flows are NOT occupancy/internal gains and do not inherit the
    /// occupancy convective split. Values are signed W for each solver hour.</summary>
    public IReadOnlyList<double>? AdditionalSystemConvectiveHeatWatts { get; init; }
    /// <summary>Source-owned radiant heat applied to inside surfaces, signed W.
    /// The originating device must supply a sourced convective/radiant split.</summary>
    public IReadOnlyList<double>? AdditionalSystemRadiantHeatWatts { get; init; }
    public int Count => DurationSeconds.Count;
}

/// <summary>Provisional or final same-hour zone state exposed to a country-neutral adaptive-envelope controller. The controller may select transparent-element properties for the current hour without owning the ISO 52016-1 zone matrix.</summary>
public sealed record Iso52016HourlyControlObservation(
    int StepIndex,
    double OutdoorAirTemperatureCelsius,
    double OperativeTemperatureCelsius,
    double AirTemperatureCelsius,
    double MeanRadiantTemperatureCelsius,
    double SolarGainWatts);

/// <summary>Optional interactive state-selection seam. Implementations live in adaptive-envelope standards such as ISO 52016-3; ISO 52016-1 remains the thermal-balance owner.</summary>
public interface IIso52016HourlyTransparentStateController
{
    void BeginSimulation(Iso52016HourlySolverInput input);
    IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation provisionalObservation);
    void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts);
}

/// <summary>Observation exposed after current-hour transparent-state selection and before the final ISO 52016-1 load solve. This seam lets a country-neutral use/system controller adjust internal gains without taking ownership of the thermal matrix.</summary>
public sealed record Iso52016HourlyInternalGainsObservation(
    int StepIndex,
    double BaseInternalHeatGainsWatts,
    Iso52016HourlyControlObservation ZoneObservation,
    IReadOnlyDictionary<string,Iso52016HourlyTransparentState>? SimplifiedTransparentStates,
    IReadOnlyDictionary<string,Iso52016HourlyDetailedTransparentState>? DetailedTransparentStates,
    IReadOnlyDictionary<string,double> IncidentSolarIrradianceByOrientationWattsPerSquareMetre);

/// <summary>Optional same-hour internal-gain control seam. Implementations may represent lighting or other operational controls; they may not change envelope/system physical ownership.</summary>
public interface IIso52016HourlyInternalGainsController
{
    void BeginSimulation(Iso52016HourlySolverInput input);
    double ResolveInternalHeatGainsWatts(Iso52016HourlyInternalGainsObservation observation);
    void CommitStep(Iso52016HourlyInternalGainsObservation finalObservation,double signedLoadWatts);
}

public sealed record Iso52016HourlySolverInput(
    Iso52016ZoneInput Zone,
    IReadOnlyList<Iso52016ElementInput> Elements,
    Iso52016HourlyBoundaryInput Boundary,
    int InitializationHours,
    int AnnualHours,
    double InitialStateTemperatureCelsius,
    EpbSourceReference Source,
    IReadOnlyDictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>>? DynamicTransparentStatesByElementId = null,
    IIso52016HourlyTransparentStateController? InteractiveTransparentStateController = null,
    IReadOnlyDictionary<string,IReadOnlyList<Iso52016HourlyDetailedTransparentState>>? DynamicDetailedTransparentStatesByElementId = null,
    IIso52016HourlyDetailedTransparentStateController? InteractiveDetailedTransparentStateController = null,
    IReadOnlyList<double>? InitialStateSnapshot = null,
    IIso52016HourlyInternalGainsController? InteractiveInternalGainsController = null)
{
    /// <summary>Optional P4 per-zone LU workspace shared by consecutive one-hour
    /// calls in the multi-zone coordinator. Null retains invocation-local ownership.</summary>
    public Iso52016HourlySolver.MatrixWorkspace? MatrixWorkspace { get; init; }
    /// <summary>Enable solver-runtime validation instrumentation. False preserves the normal low-memory execution path.</summary>
    public bool CaptureValidationTrace { get; init; }

    public void Validate()
    {
        Zone.Validate();
        if(Elements is null || Elements.Count==0) throw new ArgumentException("At least one ISO 52016 element is required.",nameof(Elements));
        foreach(var e in Elements)e.Validate();
        if(InitializationHours<0) throw new ArgumentOutOfRangeException(nameof(InitializationHours));
        if(AnnualHours<=0) throw new ArgumentOutOfRangeException(nameof(AnnualHours));
        if(!double.IsFinite(InitialStateTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(InitialStateTemperatureCelsius));
        var n=Boundary.Count;
        if(n!=InitializationHours+AnnualHours) throw new InvalidOperationException($"Hourly vector count {n} does not equal initialization + annual hours ({InitializationHours}+{AnnualHours}).");
        void Same<T>(IReadOnlyList<T> x,string name){if(x.Count!=n)throw new InvalidOperationException($"{name} must contain {n} values.");}
        Same(Boundary.OutdoorAirTemperatureCelsius,nameof(Boundary.OutdoorAirTemperatureCelsius)); Same(Boundary.SupplyAirTemperatureCelsius,nameof(Boundary.SupplyAirTemperatureCelsius));
        Same(Boundary.VentilationHeatTransferCoefficientWattsPerKelvin,nameof(Boundary.VentilationHeatTransferCoefficientWattsPerKelvin)); Same(Boundary.InternalHeatGainsWatts,nameof(Boundary.InternalHeatGainsWatts));
        Same(Boundary.HeatingSetpointCelsius,nameof(Boundary.HeatingSetpointCelsius)); Same(Boundary.CoolingSetpointCelsius,nameof(Boundary.CoolingSetpointCelsius));
        foreach(var (values,name) in new [] {
            (Boundary.AdditionalSystemConvectiveHeatWatts,"system-convective"),
            (Boundary.AdditionalSystemRadiantHeatWatts,"system-radiant")})
            if(values is not null) {
                Same(values,name);
                if(values.Any(x=>!double.IsFinite(x)))
                    throw new InvalidOperationException($"EN3-5B-ISO-001: {name} contains nonfinite source heat.");
            }
        if(Boundary.MonthIndexOneBased is { } months)
        {
            Same(months,nameof(Boundary.MonthIndexOneBased));
            for(var i=0;i<n;i++) if(months[i]<1||months[i]>12) throw new InvalidOperationException($"MonthIndexOneBased[{i}] must be in 1..12.");
        }
        if(Elements.Any(e=>e.Kind==Iso52016ElementKind.StrictGround) && Boundary.MonthIndexOneBased is null)
            throw new InvalidOperationException("Strict ISO 52016 ground nodes require MonthIndexOneBased so the monthly ISO 13370 virtual-ground temperature can be applied at every hourly time step.");
        foreach(var e in Elements)
        {
            if(e.Kind is Iso52016ElementKind.StrictGround or Iso52016ElementKind.OpaqueInterzone) continue;
            if(!Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(e.SolarOrientationId,out var s)) throw new InvalidOperationException($"No solar series for orientation '{e.SolarOrientationId}' used by element '{e.ElementId}'.");
            Same(s,$"solar[{e.SolarOrientationId}]");
        }
        var interzoneElements=Elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone).ToArray();
        if(interzoneElements.Length>0)
        {
            if(Boundary.AdjacentSurfaceTemperatureCelsiusByElementId is null)
                throw new InvalidOperationException("OpaqueInterzone elements require AdjacentSurfaceTemperatureCelsiusByElementId from Annex-D orchestration.");
            foreach(var e in interzoneElements)
            {
                if(!Boundary.AdjacentSurfaceTemperatureCelsiusByElementId.TryGetValue(e.ElementId,out var adjacent))
                    throw new InvalidOperationException($"No adjacent-surface temperature series for interzone element '{e.ElementId}'.");
                Same(adjacent,$"adjacentSurface[{e.ElementId}]");
                if(adjacent.Any(x=>!double.IsFinite(x))) throw new InvalidOperationException($"adjacentSurface[{e.ElementId}] contains a non-finite value.");
            }
        }
        if(InitialStateSnapshot is { } initial)
        {
            if(initial.Count==0 || initial.Any(x=>!double.IsFinite(x))) throw new InvalidOperationException("InitialStateSnapshot must contain finite values when supplied.");
        }
        var adaptiveOwnerCount=(DynamicTransparentStatesByElementId is null?0:1)+(InteractiveTransparentStateController is null?0:1)+(DynamicDetailedTransparentStatesByElementId is null?0:1)+(InteractiveDetailedTransparentStateController is null?0:1);
        if(adaptiveOwnerCount>1)
            throw new InvalidOperationException("Simplified/detailed scheduled and interactive transparent-state owners are mutually exclusive to keep hourly state ownership deterministic.");
        if(DynamicTransparentStatesByElementId is { } dynamicStates)
        {
            foreach(var (elementId,series) in dynamicStates)
            {
                var element=Elements.SingleOrDefault(e=>string.Equals(e.ElementId,elementId,StringComparison.Ordinal));
                if(element is null) throw new InvalidOperationException($"Dynamic transparent state references unknown element '{elementId}'.");
                if(element.Kind!=Iso52016ElementKind.TransparentExterior) throw new InvalidOperationException($"Dynamic state element '{elementId}' is not transparent.");
                Same(series,$"dynamicTransparent[{elementId}]");
                foreach(var state in series) state.Validate();
            }
        }
        if(DynamicDetailedTransparentStatesByElementId is { } detailedStates)
        {
            foreach(var (elementId,series) in detailedStates)
            {
                var element=Elements.SingleOrDefault(e=>string.Equals(e.ElementId,elementId,StringComparison.Ordinal));
                if(element is null) throw new InvalidOperationException($"Detailed dynamic transparent state references unknown element '{elementId}'.");
                if(element.Kind!=Iso52016ElementKind.TransparentExterior) throw new InvalidOperationException($"Detailed dynamic state element '{elementId}' is not transparent.");
                Same(series,$"dynamicDetailedTransparent[{elementId}]");
                foreach(var state in series) state.Validate();
                var nodeCount=series[0].NumberOfNodes;
                if(series.Any(x=>x.NumberOfNodes!=nodeCount))throw new InvalidOperationException($"Detailed element '{elementId}' must keep a stable node count across time.");
            }
        }
        for(var i=0;i<n;i++)
        {
            if(!(Boundary.DurationSeconds[i]>0)||!double.IsFinite(Boundary.DurationSeconds[i]))throw new InvalidOperationException($"DurationSeconds[{i}] must be finite and >0.");
            if(Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[i]<0||!double.IsFinite(Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[i]))throw new InvalidOperationException($"Ventilation H[{i}] must be finite and >=0.");
            if(Boundary.CoolingSetpointCelsius[i]<Boundary.HeatingSetpointCelsius[i])throw new InvalidOperationException($"Cooling setpoint must be >= heating setpoint at hour {i}.");
        }
    }
}

public sealed record Iso52016MonthlyEnergyResult(IReadOnlyList<double> HeatingKilowattHours,IReadOnlyList<double> CoolingKilowattHours);

public sealed record Iso52016HourlySolverResult(
    IReadOnlyList<double> SignedLoadWatts,
    IReadOnlyList<double> OperativeTemperatureCelsius,
    IReadOnlyList<double> AirTemperatureCelsius,
    IReadOnlyList<double> MeanRadiantTemperatureCelsius,
    IReadOnlyList<double> SolarGainWatts,
    double AnnualHeatingNeedKilowattHours,
    double AnnualCoolingNeedKilowattHours,
    double PeakHeatingLoadWatts,
    double PeakCoolingLoadWatts,
    Iso52016MonthlyEnergyResult? Monthly,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<Iso52016HourlyDetailedConvergenceSummary>? DetailedConvergence = null,
    IReadOnlyList<double>? AdaptiveEnvelopeAuxiliaryPowerWatts = null,
    double AnnualAdaptiveEnvelopeAuxiliaryElectricityKilowattHours = 0)
{
    /// <summary>Free-floating operative temperature at each time step before useful heating/cooling load is imposed.</summary>
    public IReadOnlyList<double>? UnconstrainedRequiredLoadWatts { get; init; }
    public IReadOnlyList<double>? FreeFloatingOperativeTemperatureCelsius { get; init; }
    /// <summary>Inside-surface temperature per element and time step, used by Annex-D previous-hour coupling.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<double>>? InsideSurfaceTemperatureCelsiusByElementId { get; init; }
    /// <summary>Complete final state vector for deterministic one-step continuation by a multi-zone coordinator.</summary>
    public IReadOnlyList<double>? FinalStateSnapshot { get; init; }
    /// <summary>Optional solver-runtime validation instrumentation; null unless explicitly requested.</summary>
    public Iso52016HourlySolverValidationTrace? ValidationTrace { get; init; }
}
