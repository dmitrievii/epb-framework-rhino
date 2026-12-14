using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Hour-by-hour generator-only thermal boundary. Heating distribution,
/// storage and emitter dynamics must be added upstream; this is NOT H5056 monthly
/// dispatch and cannot replace the current H5056 certification route.</summary>
public sealed record EawHourlyGenerationRequest(
    double DurationHours,
    double OutdoorTemperatureCelsius,
    double HeatingDemandKilowatts,
    double HeatingSinkTemperatureCelsius,
    double DhwDemandKilowatts = 0,
    double DhwSinkTemperatureCelsius = 55,
    double? ExplicitHeatPumpSourceTemperatureCelsius = null);

public sealed record EawHourlyGeneratorEnergy(
    string GeneratorId, H5056EnergyCarrier Carrier,
    double HeatingHeatKilowattHours, double DhwHeatKilowattHours,
    double CarrierInputKilowattHours, double EnvironmentalHeatKilowattHours,
    double InputOrConversionLossKilowattHours,
    double? HeatingFullLoadCop, double? DhwFullLoadCop,
    double? AvailableHeatingKilowatts,
    string MethodAndBoundary);

public sealed record EawHourlyGenerationState(bool PrimaryEnabled, double HoursSincePrimaryTransition);

public sealed record EawHourlyGenerationResult(
    IReadOnlyList<EawHourlyGeneratorEnergy> ByGenerator,
    double HeatingDemandKilowattHours, double DhwDemandKilowattHours,
    double UnmetHeatingKilowattHours, double UnmetDhwKilowattHours,
    EawHourlyGenerationState NextState, string ControlMode,
    string ModelStatus)
{
    public double DeliveredHeatKilowattHours => ByGenerator.Sum(x=>x.HeatingHeatKilowattHours+x.DhwHeatKilowattHours);
}

/// <summary>Binary-compatible generation facade. The domain dispatcher is the sole computation authority.</summary>
public static class HourlyGenerationRuntime
{
    /// <summary>R7C explicitly opt-in RESEARCH calculation. This is not the accepted
    /// WP-21 coupled-hour energy owner. Generation-only H/C/DHW capacity accounting,
    /// provided to enable controlled numerical qualification without changing R7B.</summary>
    public static Generation.Physical.GeneratorHourResult StepGeneratorResearch(
        Generation.Physical.PhysicalGenerationPlant plant,Generation.Physical.GeneratorHourRequest request)
        => Generation.Physical.GeneratorHourlyDispatcher.Step(plant,request);

    /// <summary>Research-only terminal-to-distribution-to-generator hour;
    /// deliberately never posted to the accepted WP-21 energy ledger.</summary>
    public static Generation.Physical.GeneratorCoordinatedResearchResult StepCoordinatedGeneratorResearch(
        Generation.Physical.PhysicalGenerationPlant plant,Generation.Physical.GeneratorCoordinatedResearchRequest request)
        => Generation.Physical.CoordinatedGeneratorResearchHour.Step(plant,request);

    public static IReadOnlyList<Generation.Physical.GeneratorHourResult> ExecuteGeneratorResearchSeries(
        Generation.Physical.PhysicalGenerationPlant plant,IReadOnlyList<Generation.Physical.GeneratorHourRequest> hours)
        => Generation.Physical.GeneratorHourlyDispatcher.ExecuteSeries(plant,hours);

    public static IReadOnlyList<EawHourlyGenerationResult> ExecuteSeries(
        EawUniversalGenerationPlant plant,IReadOnlyList<EawHourlyGenerationRequest> steps,
        EawHourlyGenerationState? initialState=null)
        => Generation.HourlyHeatGenerationDispatcher.ExecuteSeries(plant,steps,initialState);

    public static EawHourlyGenerationResult Step(
        EawUniversalGenerationPlant plant,EawHourlyGenerationRequest input,
        EawHourlyGenerationState? previousState=null)
        => Generation.HourlyHeatGenerationDispatcher.Step(plant,input,previousState);
}
