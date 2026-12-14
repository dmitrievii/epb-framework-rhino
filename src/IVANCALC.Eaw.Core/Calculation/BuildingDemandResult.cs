using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation;

/// <summary>Stable B 8110-6-1 output contract. Numerical kernels are introduced after alpha.1.</summary>
public sealed record BuildingDemandResult(
    BuildingDemandScenario Scenario,
    MonthlyValues<EnergyKWh> TransmissionHeatLosses,
    MonthlyValues<EnergyKWh> VentilationHeatLosses,
    MonthlyValues<EnergyKWh> InternalHeatGains,
    MonthlyValues<EnergyKWh> SolarHeatGains,
    MonthlyValues<EnergyKWh> HeatingDemand,
    MonthlyValues<EnergyKWh> CoolingDemand,
    double AnnualHeatingDemandKilowattHours,
    double AnnualCoolingDemandKilowattHours,
    double SpecificAnnualHeatingDemandKilowattHoursPerSquareMetre,
    double SpecificAnnualCoolingDemandKilowattHoursPerSquareMetre,
    double SpecificExternalCoolingDemandKilowattHoursPerCubicMetre,
    CalculationTrace Trace,
    IReadOnlyList<Diagnostic> Diagnostics);
