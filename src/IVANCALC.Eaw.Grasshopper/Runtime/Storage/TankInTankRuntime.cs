using System;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Research tank-in-tank: an outer HEATING-water buffer and a distinct inner POTABLE-water tank.
/// No mass crosses their wall.  Thermal coupling uses exact two-capacitance conductance solution.
/// The drinking-water replacement is an explicitly selected perfectly mixed CSTR model:
/// T_out=T_cold+(T_in-T_cold)*exp(-V_draw/V_inner). This is NOT a stratified DHW claim.
/// All equipment properties and each hourly potable draw must be supplied; no normative defaults.
/// </summary>
public static class TankInTankRuntime
{

    public sealed record InnerTank(double VolumeLitres, double DensityKgPerL,
        double SpecificHeatKwhPerKgKelvin, double WallUaWattsPerKelvin,
        double InitialTemperatureCelsius, string Provenance)
    {
        public double CapacityKwhPerKelvin => VolumeLitres*DensityKgPerL*SpecificHeatKwhPerKgKelvin;
        public void Validate()
        {
            var values=new[]{VolumeLitres,DensityKgPerL,SpecificHeatKwhPerKgKelvin,WallUaWattsPerKelvin,InitialTemperatureCelsius};
            if(values.Any(x=>!double.IsFinite(x))||VolumeLitres<=0||DensityKgPerL<=0||
               SpecificHeatKwhPerKgKelvin<=0||WallUaWattsPerKelvin<=0||
               string.IsNullOrWhiteSpace(Provenance))
                throw new ArgumentException("REPAIR94-TIT-001: inner potable volume, density, cp, wall UA and initial temperature must be specified.");
        }
    }

    public sealed record Definition(PhysicalStorageRuntime.Definition Outer,InnerTank Inner,
        double InitialOuterCelsius,double ChargeTargetCelsius,double GeneratorSupplyCelsius,string Provenance)
    {
        public void Validate()
        {
            Outer.Validate();Inner.Validate();
            if(!double.IsFinite(InitialOuterCelsius)||!double.IsFinite(ChargeTargetCelsius)||
               !double.IsFinite(GeneratorSupplyCelsius)||
               InitialOuterCelsius<Outer.MinimumTemperatureCelsius||InitialOuterCelsius>Outer.MaximumTemperatureCelsius||
               ChargeTargetCelsius<Outer.MinimumTemperatureCelsius||ChargeTargetCelsius>Outer.MaximumTemperatureCelsius||
               GeneratorSupplyCelsius<ChargeTargetCelsius||string.IsNullOrWhiteSpace(Provenance))
                throw new ArgumentException("REPAIR94-TIT-002: invalid outer storage or generator temperature specification.");
        }
    }

    public sealed record State(double OuterCelsius,double PotableCelsius);

    public sealed record Request(double DurationHours,double AvailableGeneratorHeatKwh,
        double HeatingCircuitHeatRequestKwh,double HeatingMinimumSupplyCelsius,
        double PotableWithdrawnLitres,double ColdInletCelsius,double MinimumDhwOutletCelsius);

    public sealed record StepResult(State EndState,
        double AcceptedGeneratorChargeKwh,double RejectedGeneratorChargeKwh,
        double DeliveredHeatingKwh,double UnmetHeatingKwh,
        double DhwDrawEnergyKwh,double DhwUsefulAtRequiredTemperatureKwh,
        double DhwOvertemperatureEnergyKwh,double DhwLowGradeEnergyKwh,
        double DhwUsefulLitres,double DhwUnmetRequiredEnergyKwh,
        double OuterAmbientExchangeKwh,double DeltaStoredKwh,
        double WallHeatTransferToPotableKwh,double EnergyResidualKwh,string Boundary);

    public const string Boundary="REPAIR94_RESEARCH_TANK_IN_TANK; TWO_SEPARATE WATER MASSES; " +
        "EXACT TWO-BODY WALL TRANSFER; HOMOGENEOUS_DHW_CONTINUOUS_MIXING; " +
        "EXPLICIT_DHW_LITRES_AND_COLD_T; NO STRATIFICATION, THERMOSTATIC MIXER, EXTERNAL DHW DISTRIBUTION, " +
        "LEGIONELLA_CONTROL OR ZONE_THERMAL_FEEDBACK; NOT CERTIFIED EN15316-5 OR H5056";

    public static (double PreChargeOuterCelsius,double ChargeCapacityKwh) PreCharge(Definition d,State previous,double hours)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.TankInTankPhysicalModel.PreCharge(d,previous,hours);

    public static StepResult Step(Definition d,State previous,Request request)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.TankInTankPhysicalModel.Step(d,previous,request);
}
