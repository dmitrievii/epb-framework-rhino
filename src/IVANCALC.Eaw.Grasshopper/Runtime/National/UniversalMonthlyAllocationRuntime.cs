using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Monthly HGT allocation only; not a second H5056 generation calculator.
/// The existing H5056 monthly generator-specific losses, running time, DHW coupling
/// and H5050 final-energy methods remain the authoritative production engine.</summary>
public sealed record EawMonthlyGenerationAllocation(
    string Mode, double TotalHeatingKilowattHours,
    double PrimaryHeatingKilowattHours, double SecondaryHeatingKilowattHours,
    bool NormativeSourceClosed, string NormativeSource);


/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.
/// The domain implementation is the single calculation authority.
/// Keep this name and signature for saved projects and external callers.</summary>
public static class UniversalMonthlyAllocationRuntime
{
    public static EawMonthlyGenerationAllocation AllocateH5056HeatingOnly(
        EawUniversalGenerationPlant plant,double requiredHeatingKilowattHours,
        IReadOnlyDictionary<int,double> heatingDayCounts,double indoorTemperatureCelsius)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.National.H5056HeatingEnergyAllocator.AllocateH5056HeatingOnly(plant, requiredHeatingKilowattHours, heatingDayCounts, indoorTemperatureCelsius);
}
