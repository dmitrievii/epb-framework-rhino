using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime.National;

using IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Monthly HGT allocation only; not a second H5056 generation calculator.
/// The existing H5056 monthly generator-specific losses, running time, DHW coupling
/// and H5050 final-energy methods remain the authoritative production engine.</summary>
public static class H5056HeatingEnergyAllocator
{
    public static EawMonthlyGenerationAllocation AllocateH5056HeatingOnly(
        EawUniversalGenerationPlant plant,double requiredHeatingKilowattHours,
        IReadOnlyDictionary<int,double> heatingDayCounts,double indoorTemperatureCelsius)
    {
        UniversalGenerationRuntime.Validate(plant);
        if(!double.IsFinite(requiredHeatingKilowattHours)||requiredHeatingKilowattHours<0)
            throw new ArgumentOutOfRangeException(nameof(requiredHeatingKilowattHours));
        if(!double.IsFinite(indoorTemperatureCelsius))
            throw new ArgumentOutOfRangeException(nameof(indoorTemperatureCelsius));
        ArgumentNullException.ThrowIfNull(heatingDayCounts);
        if(heatingDayCounts.Any(x=>!double.IsFinite(x.Value)||x.Value<0))
            throw new ArgumentOutOfRangeException(nameof(heatingDayCounts));
        var mode=plant.Control.Mode;
        if(mode=="PartParallel")
            throw new InvalidOperationException("REPAIR5-MONTHLY-001: H5056-1:2025 §9.1 explicitly excludes bivalent-part-parallel. Use native Hourly or change the physical configuration.");
        if(mode=="Single")
            return new(mode,requiredHeatingKilowattHours,requiredHeatingKilowattHours,0,
                true,"H5056 monovalent topology; energy only, generator-specific monthly calculation not included in this allocation");
        var primary=plant.Generators.Single(x=>x.Id==plant.Control.PrimaryGeneratorId);
        if(primary.Kind is not (H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump))
            throw new InvalidOperationException("REPAIR5-MONTHLY-002: H5056 §9.4 is a HEAT PUMP bivalent method. Not applicable to arbitrary pairs of boilers.");
        var bp=plant.Control.BivalenceOutdoorTemperatureCelsius!.Value;
        if(mode=="Alternative")
        {
            var a=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(
                heatingDayCounts,indoorTemperatureCelsius,bp);
            return new(mode,requiredHeatingKilowattHours,
                requiredHeatingKilowattHours*a.HeatPumpShare,
                requiredHeatingKilowattHours*a.AdditionalGeneratorShare,
                a.SourceClosed,"H5056-1 §9.4.1 Eq.146-151; exact-Bp boundary named reconciliation; generator-specific energy NOT computed");
        }
        var b=H5056BivalentParallelHeatAllocationCalculator.Calculate(
            requiredHeatingKilowattHours,heatingDayCounts,indoorTemperatureCelsius,bp);
        return new(mode,requiredHeatingKilowattHours,b.HeatPumpRequiredHeatKilowattHours,
            b.AdditionalGeneratorRequiredHeatKilowattHours,b.SourceClosed,b.Source);
    }
}
