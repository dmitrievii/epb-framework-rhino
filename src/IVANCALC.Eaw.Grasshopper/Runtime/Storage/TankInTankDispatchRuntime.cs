using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Research-only combined Heating/DHW dispatcher. A caller MUST supply explicit
/// potable-water withdrawal and inlet temperature at each step. The outer buffer alone
/// receives generator heat; potable energy can only arrive through the inner-tank wall.
/// The generation result is owned once; never execute a duplicate carrier model.
/// No DHW demand is inferred from H5056 monthly energy, zone occupancy or arbitrary profiles.</summary>
public static class TankInTankDispatchRuntime
{
    public sealed record DemandStep(double DurationHours,double OutdoorTemperatureCelsius,
        double HeatingDemandKwh,double MinimumHeatingSupplyCelsius,
        double DhwTankDrawLitres,double PotableColdInletCelsius,double MinimumDhwServiceCelsius);
    public sealed record Hour(EawHourlyGenerationResult Generator,TankInTankRuntime.StepResult Tank,
        double GeneratorRequestKwh,double HeatingDemandKwh,double DhwRequiredKwh,
        double CoupledEnergyResidualKwh)
    {
        public double GeneratedHeatKwh=>Generator.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
        public double CarrierInputKwh=>Generator.ByGenerator.Sum(x=>x.CarrierInputKilowattHours);
    }
    public sealed record Series(IReadOnlyList<Hour> Hours,string Boundary)
    {
        public double GeneratedHeatKwh=>Hours.Sum(x=>x.GeneratedHeatKwh);
        public double DeliveredHeatingKwh=>Hours.Sum(x=>x.Tank.DeliveredHeatingKwh);
        public double DeliveredUsefulDhwKwh=>Hours.Sum(x=>x.Tank.DhwUsefulAtRequiredTemperatureKwh);
        public double UnmetHeatingKwh=>Hours.Sum(x=>x.Tank.UnmetHeatingKwh);
        public double UnmetDhwKwh=>Hours.Sum(x=>x.Tank.DhwUnmetRequiredEnergyKwh);
        public double PhysicalDhwWithdrawalKwh=>Hours.Sum(x=>x.Tank.DhwDrawEnergyKwh);
        public double AmbientExchangeKwh=>Hours.Sum(x=>x.Tank.OuterAmbientExchangeKwh);
        public double DeltaStoredKwh=>Hours.Sum(x=>x.Tank.DeltaStoredKwh);
        public double CarrierInputKwh=>Hours.Sum(x=>x.CarrierInputKwh);
        public double ResidualKwh=>Hours.Sum(x=>x.CoupledEnergyResidualKwh);
    }
    public const string Boundary="RESEARCH_COMBINED_TANK_IN_TANK; one GENERATOR charge to outer water; " +
        "intertank wall heat moves internally (never another generator source); explicit per-step " +
        "potable water withdrawal passed by upstream authored/B8110-5 priority resolver; " +
        "dispatch never invents DHW demand; NOT MONTHLY H5056 / H5050";

    public static Hour Step(EawUniversalGenerationPlant plant,EawResolvedHourlyStorage configuration,
        TankInTankRuntime.State tankState,EawHourlyGenerationState? generatorState,DemandStep demand)
    {
        ArgumentNullException.ThrowIfNull(demand);
        configuration.Validate();
        var inner=configuration.TankInTank ?? throw new InvalidOperationException("REPAIR94-DISPATCH-001: explicit inner tank configuration required.");
        if(configuration.Topology!=EawResolvedHourlyStorage.TankInTankDirect &&
           configuration.Topology!=EawResolvedHourlyStorage.TankInTankIndirect)
            throw new InvalidOperationException("REPAIR94-DISPATCH-002: non tank-in-tank topology.");
        var d=new TankInTankRuntime.Definition(configuration.Physical,inner,
            configuration.InitialTemperatureCelsius,configuration.ChargeTargetTemperatureCelsius,
            configuration.ChargeSourceTemperatureCelsius,configuration.Provenance);
        d.Validate();
        if(!double.IsFinite(demand.DurationHours)||demand.DurationHours<=0||
           !double.IsFinite(demand.OutdoorTemperatureCelsius)||
           !double.IsFinite(demand.HeatingDemandKwh)||demand.HeatingDemandKwh<0||
           !double.IsFinite(demand.MinimumHeatingSupplyCelsius)||
           !double.IsFinite(demand.DhwTankDrawLitres)||demand.DhwTankDrawLitres<0||
           !double.IsFinite(demand.PotableColdInletCelsius)||
           !double.IsFinite(demand.MinimumDhwServiceCelsius)||
           demand.MinimumDhwServiceCelsius<=demand.PotableColdInletCelsius)
            throw new ArgumentException("REPAIR94-DISPATCH-003: invalid explicit demand series step.");
        var envelope=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.TankInTankPhysicalModel.PreCharge(d,tankState,demand.DurationHours);
        var allowed=envelope.ChargeCapacityKwh;
        if(configuration.Topology==EawResolvedHourlyStorage.TankInTankIndirect)
        {
            var evaluation=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.FiniteUaHeatExchangerPhysicalModel.Evaluate(configuration.ChargeExchanger!,
                d.Outer.CapacityKwhPerKelvin,envelope.PreChargeOuterCelsius,
                configuration.ChargeSourceTemperatureCelsius,demand.DurationHours);
            allowed=Math.Min(allowed,evaluation.MaximumEnergyKilowattHours);
        }
        var generation=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(plant,new EawHourlyGenerationRequest(
            demand.DurationHours,demand.OutdoorTemperatureCelsius,allowed/demand.DurationHours,
            configuration.ChargeSourceTemperatureCelsius),generatorState);
        var produced=generation.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
        if(generation.ByGenerator.Any(x=>x.DhwHeatKilowattHours>1e-9))
            throw new InvalidOperationException("REPAIR94-DISPATCH-004: direct DHW generation would double-count potable heat.");
        var tank=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.TankInTankPhysicalModel.Step(d,tankState,new TankInTankRuntime.Request(
            demand.DurationHours,produced,demand.HeatingDemandKwh,demand.MinimumHeatingSupplyCelsius,
            demand.DhwTankDrawLitres,demand.PotableColdInletCelsius,demand.MinimumDhwServiceCelsius));
        var residual=produced-tank.DeliveredHeatingKwh-tank.DhwDrawEnergyKwh-
            tank.OuterAmbientExchangeKwh-tank.DeltaStoredKwh;
        var tolerance=1e-8*Math.Max(1,Math.Abs(produced)+Math.Abs(tank.DhwDrawEnergyKwh)+
                                          Math.Abs(demand.HeatingDemandKwh));
        if(Math.Abs(tank.RejectedGeneratorChargeKwh)>tolerance||Math.Abs(residual)>tolerance||
           Math.Abs(generation.HeatingDemandKilowattHours-produced-generation.UnmetHeatingKilowattHours)>tolerance)
            throw new InvalidOperationException("REPAIR94-DISPATCH-005: duplicate, rejected or unbalanced generator heat.");
        var dhwRequired=demand.DhwTankDrawLitres*inner.DensityKgPerL*inner.SpecificHeatKwhPerKgKelvin*
                        (demand.MinimumDhwServiceCelsius-demand.PotableColdInletCelsius);
        return new Hour(generation,tank,allowed,demand.HeatingDemandKwh,dhwRequired,residual);
    }

    public static Series ExecuteSeries(EawUniversalGenerationPlant plant,EawResolvedHourlyStorage configuration,
        IReadOnlyList<DemandStep> demand)
    {
        ArgumentNullException.ThrowIfNull(demand);
        if(demand.Count==0)throw new ArgumentException("REPAIR94-DISPATCH-006: nonempty authored hourly DHW demand required.");
        configuration.Validate();
        var inner=configuration.TankInTank ?? throw new InvalidOperationException("REPAIR94-DISPATCH-001: missing inner tank.");
        var state=new TankInTankRuntime.State(configuration.InitialTemperatureCelsius,
            inner.InitialTemperatureCelsius);
        EawHourlyGenerationState? generatorState=null;
        var rows=new Hour[demand.Count];
        for(var i=0;i<demand.Count;i++)
        {
            rows[i]=Step(plant,configuration,state,generatorState,demand[i]);
            state=rows[i].Tank.EndState;
            generatorState=rows[i].Generator.NextState;
        }
        var result=new Series(Array.AsReadOnly(rows),Boundary);
        var error=result.GeneratedHeatKwh-result.DeliveredHeatingKwh-result.PhysicalDhwWithdrawalKwh-
            result.AmbientExchangeKwh-result.DeltaStoredKwh;
        if(Math.Abs(error)>1e-8*Math.Max(1,result.GeneratedHeatKwh+Math.Abs(result.PhysicalDhwWithdrawalKwh)))
            throw new InvalidOperationException("REPAIR94-DISPATCH-007: annual generator/two-tank heat residual.");
        return result;
    }
}
