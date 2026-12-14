using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>EN 15316-4-1:2017 selected physically closed boiler route.
/// Generator-specific read-only physical ledger; no H505x carrier or room re-posting.
/// Eqs (37)-(39) interpolate explicit CORRECTED loss powers, (55)-(57) auxiliaries,
/// (34) fuel energy, (49)-(53) recoverability accounting. Firing cycles are unresolved
/// without measured or authored ON/OFF/standby schedules and therefore never inferred.</summary>
public static class En15316Part4BoilerPhysicalRuntime
{

    public sealed record Hour(string GeneratorId,int HourIndex,string Status,double OutputKilowattHours,
        double DurationHours,double LoadFraction,double? ThermalLossKilowattHours,
        double? AuxiliaryElectricityKilowattHours,double? AuxiliaryToMediumKilowattHours,
        double? RecoverableRoomHeatKilowattHours,double? FuelInputKilowattHours,
        double? FirstLawResidualKilowattHours,string Source)
    {
        public double BurnerOnHours { get; init; }
        public double BurnerOffHours { get; init; }
        public double BoilerInternalEnergyChangeKilowattHours { get; init; }
        public double? OffThermalLossKilowattHours { get; init; }
        public double? OffAuxiliaryElectricityKilowattHours { get; init; }
    }

    public sealed record Plant(string SystemId,string GeneratorId,string Status,IReadOnlyList<Hour> Hours,
        double CalculatedFuelKilowattHours,double CalculatedAuxiliaryKilowattHours,
        int HeldHours,string Source)
    {
        public double BoilerInternalEnergyChangeKilowattHours => Hours.Sum(h=>h.BoilerInternalEnergyChangeKilowattHours);
        public bool HasExplicitOffState => Hours.Any(h=>h.BurnerOffHours>0);
    }

    public sealed record Result(string Status,IReadOnlyList<Plant> Plants,int CalculatedHours,int HeldHours,string Boundary);

    public const string Boundary="EN15316_4_1_BOILER_FUEL_AND_AUXILIARY_PHYSICAL_AUDIT_ONLY_NO_NATIONAL_POSTING";

    public static double InterpolatedPower(double loadFraction,double intermediateFraction,
        double atZero,double atIntermediate,double atFull)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.InterpolatedPower(loadFraction,intermediateFraction,atZero,atIntermediate,atFull);

    public static Hour Step(EawEn15316Part4FrozenBoiler boiler,int index,double outputKwh,double durationHours,
        double? minimumContinuousModulationFraction)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.Step(boiler,index,outputKwh,durationHours,minimumContinuousModulationFraction);

    public static Hour StepExplicit(EawEn15316Part4FrozenBoiler boiler,int index,
        double outputKwh,double durationHours,double? minModulationFraction,
        EawEn15316Part4BoilerOperationHour op)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.StepExplicit(boiler,index,outputKwh,durationHours,minModulationFraction,op);

    public static Result Audit(EawBuildingSystems? systems,
        HourlyGenerationProductionRuntime.Projection projection,
        IReadOnlyList<HourlyGenerationProductionRuntime.WeatherStep> weather,
        int initializationHours)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316BoilerPhysicalCalculator.Audit(systems,projection,weather,initializationHours);
}
