namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// Optional solver-runtime validation trace. This is instrumentation only: it is populated only when
/// <see cref="Iso52016HourlySolverInput.CaptureValidationTrace"/> is true and is never required by the
/// normative ISO 52016-1 calculation itself.
/// </summary>
public sealed record Iso52016HourlySolverValidationTrace(
    IReadOnlyList<Iso52016HourlySolverValidationFrame> Frames);

/// <summary>One time-step snapshot of solver-owned quantities that cannot be reconstructed after the matrix solve.</summary>
public sealed record Iso52016HourlySolverValidationFrame(
    int StepIndex,
    double BaseInternalHeatGainsWatts,
    double ResolvedInternalHeatGainsWatts,
    double RequiredSignedIdealLoadWatts,
    double DeliveredSignedIdealLoadWatts,
    bool CapacityClippingActive,
    Iso52016HourlyAirNodeBalanceTrace AirNodeBalance,
    IReadOnlyDictionary<string,Iso52016HourlyElementValidationTrace> Elements,
    Iso52016HourlyDetailedConvergenceSummary? DetailedConvergence);

/// <summary>
/// Air-node balance terms using a positive-into-air sign convention. Their sum is the residual of the
/// solved air-node equation, so a correctly solved step is expected to be close to zero within numerical precision.
/// </summary>
public sealed record Iso52016HourlyAirNodeBalanceTrace(
    double ThermalBridgesWatts,
    double VentilationWatts,
    double SurfaceConvectionWatts,
    double InternalConvectiveGainsWatts,
    double SolarConvectiveGainsWatts,
    double InternalEnvironmentStorageWatts,
    double HvacConvectiveWatts,
    double AvfZoneConvectiveWatts,
    double ResidualWatts);

/// <summary>Per-element matrix/solar/state snapshot for one solver step.</summary>
public sealed record Iso52016HourlyElementValidationTrace(
    string ElementId,
    Iso52016ElementKind Kind,
    string SolarOrientationId,
    double IncidentSolarIrradianceWattsPerSquareMetre,
    double TransmittedSolarWatts,
    double AbsorbedSolarWatts,
    double InsideSurfaceTemperatureCelsius,
    IReadOnlyList<double> NodeTemperaturesCelsius,
    string PhysicalStateId,
    double? CurrentThermalTransmittanceWattsPerSquareMetreKelvin,
    double? CurrentTotalSolarEnergyTransmittance,
    double? CurrentDirectSolarTransmittance,
    double? CurrentDaylightTransmittance,
    Iso52016HourlyAvfValidationTrace? Avf);

/// <summary>Trace-only view of an AVF contribution already resolved by the external M2-8/property owner.</summary>
public sealed record Iso52016HourlyAvfValidationTrace(
    string AvfModeIdentifier,
    double VentilationAirFlowRateCubicMetresPerSecond,
    double AdditionalZoneConvectiveHeatWatts,
    double AuxiliaryElectricPowerWatts,
    double? CavityAirTemperatureCelsius,
    double? CavityAirVelocityMetresPerSecond,
    double? PressureDifferencePascals,
    string PhysicsProviderId);
