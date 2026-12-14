using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Research-only explicit hydraulic topology: direct series OR finite-HX charge/direct discharge.
/// Generator heat is charged exactly once. All useful heating comes only from discharge,
/// so there is no direct-generator bypass and no second/implicit supply path.
/// The optional finite exchanger is an epsilon-NTU counterflow model with authored stream rates.
/// No potable DHW separation, stratification, auxiliaries or zone-temperature feedback is inferred.
/// </summary>
public static class HourlyStorageProductionRuntime
{
    public sealed record Hour(
        double GeneratorChargeRequestKilowattHours,
        EawHourlyGenerationResult Generator,
        PhysicalStorageRuntime.StepResult Tank,
        double HeatingCircuitRequestKilowattHours,
        double SourceTemperatureCelsius,
        double UsefulDeliveryMinimumCelsius,
        double CoupledEnergyResidualKilowattHours)
    {
        public double GeneratorHeatKilowattHours=>Generator.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours);
        public double CarrierInputKilowattHours=>Generator.ByGenerator.Sum(g=>g.CarrierInputKilowattHours);
        public double UnmetCircuitKilowattHours=>Tank.UnmetUsefulKilowattHours;
        public double ExchangerMaximumChargeKilowattHours { get; init; }
        public string Topology { get; init; } = EawResolvedHourlyStorage.IdealDirectSeries;
        public double ExchangerEffectiveness { get; init; }
    }
    public sealed record PlantLedger(string SystemId,IReadOnlyList<Hour> Hours)
    {
        public double GeneratorHeatKilowattHours=>Hours.Sum(x=>x.GeneratorHeatKilowattHours);
        public double StoredEnergyChangeKilowattHours=>Hours.Sum(x=>x.Tank.DeltaStoredEnergyKilowattHours);
        public double DeliveredCircuitKilowattHours=>Hours.Sum(x=>x.Tank.DeliveredUsefulKilowattHours);
        public double AmbientExchangeKilowattHours=>Hours.Sum(x=>x.Tank.AmbientExchangeKilowattHours);
        public double UnmetCircuitKilowattHours=>Hours.Sum(x=>x.UnmetCircuitKilowattHours);
        public double CarrierInputKilowattHours=>Hours.Sum(x=>x.CarrierInputKilowattHours);
        public double ResidualKilowattHours=>Hours.Sum(x=>x.CoupledEnergyResidualKilowattHours);
    }
    public sealed record Projection(string Status,IReadOnlyList<PlantLedger> Plants,string Boundary)
    {
        public double GeneratorHeatKilowattHours=>Plants.Sum(x=>x.GeneratorHeatKilowattHours);
        public double UsefulCircuitKilowattHours=>Plants.Sum(x=>x.DeliveredCircuitKilowattHours);
        public double StorageDeltaKilowattHours=>Plants.Sum(x=>x.StoredEnergyChangeKilowattHours);
        public double AmbientExchangeKilowattHours=>Plants.Sum(x=>x.AmbientExchangeKilowattHours);
        public double UnmetCircuitKilowattHours=>Plants.Sum(x=>x.UnmetCircuitKilowattHours);
        public double CarrierInputKilowattHours=>Plants.Sum(x=>x.CarrierInputKilowattHours);
    }
    public const string Boundary="RESEARCH_EXPLICIT_HYDRAULICS; GENERATOR->(OPTIONAL FINITE HX)->TANK->HEATING_CIRCUIT; " +
        "one generator energy ledger; no bypass or hourly DHW, no stratification/pump auxiliaries; " +
        "post-solve no zone-temperature feedback; not H5056 Monthly or H5050 final energy";

    /// <summary>The Zone Manager owns target/source and capacity. Demand for generator is the maximum
    /// energy the tank can PHYSICALLY accept before the service withdraw, not the circuit request.
    /// A nonzero tank temperature at a target may imply delayed recharge next hour; this is the
    /// documented sequential charge-before-discharge controller, not simultaneous hydraulic operation.</summary>
    public static Hour Step(EawUniversalGenerationPlant generation,EawResolvedHourlyStorage storage,
        PhysicalStorageRuntime.State previousStorage,
        EawHourlyGenerationState? previousGeneration,
        double durationHours,double outdoorCelsius,double circuitRequestKwh,double usefulDeliveryMinimumCelsius)
    {
        storage.Validate();
        if(storage.TankInTank is not null)
            throw new InvalidOperationException("REPAIR94-DISPATCH-008: tank-in-tank requires explicit hourly potable draw; use StageHTankInTankDispatchRuntime, never synthesize zero DHW.");
        if(!double.IsFinite(durationHours)||durationHours<=0||!double.IsFinite(outdoorCelsius)||
           !double.IsFinite(circuitRequestKwh)||circuitRequestKwh<0||
           !double.IsFinite(usefulDeliveryMinimumCelsius))
            throw new ArgumentException("REPAIR92-DISPATCH-001: invalid hourly inputs.");
        if(storage.ChargeSourceTemperatureCelsius+1e-10<usefulDeliveryMinimumCelsius)
            throw new InvalidOperationException("REPAIR92-DISPATCH-002: declared charge source is colder than required circuit supply; incompatible series topology.");
        var d=storage.Physical;
        var passiveHalf=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.PassiveTemperatureCelsius(d,previousStorage.MeanWaterTemperatureCelsius,durationHours/2);
        var desired=Math.Min(storage.ChargeTargetTemperatureCelsius,storage.ChargeSourceTemperatureCelsius);
        var allowedChargeKwh=Math.Min(d.MaximumChargePowerKilowatts*durationHours,
            Math.Max(0,d.CapacityKwhPerKelvin*(desired-passiveHalf)));
        double exchangerLimit=0;
        double exchangerEffectiveness=0;
        if(storage.Topology==EawResolvedHourlyStorage.IndirectChargeDirectDischarge)
        {
            var hx=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.FiniteUaHeatExchangerPhysicalModel.Evaluate(storage.ChargeExchanger!,
                d.CapacityKwhPerKelvin,passiveHalf,storage.ChargeSourceTemperatureCelsius,durationHours);
            exchangerLimit=hx.MaximumEnergyKilowattHours;
            exchangerEffectiveness=hx.Effectiveness;
            // No heat can be generated for this HX if it cannot transfer it.
            allowedChargeKwh=Math.Min(allowedChargeKwh,exchangerLimit);
        }
        var generationInput=new EawHourlyGenerationRequest(durationHours,outdoorCelsius,
            allowedChargeKwh/durationHours,storage.ChargeSourceTemperatureCelsius);
        var generator=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(generation,generationInput,previousGeneration);
        var produced=generator.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
        if(generator.ByGenerator.Any(x=>x.DhwHeatKilowattHours>1e-9))
            throw new InvalidOperationException("REPAIR92-DISPATCH-003: unexpected DHW thermal output in heating-only storage topology.");
        var tank=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.Step(d,previousStorage,new PhysicalStorageRuntime.Request(
            durationHours,produced,circuitRequestKwh,storage.ChargeSourceTemperatureCelsius,usefulDeliveryMinimumCelsius));
        // Generator production is ALWAYS its accepted storage charge; no orphan energy or hidden dump term.
        if(Math.Abs(tank.UnacceptedChargeKilowattHours)>1e-8*Math.Max(1,produced))
            throw new InvalidOperationException("REPAIR92-DISPATCH-004: generator heat rejected by tank; invalid output/carrier ledger (no dump model).");
        if(Math.Abs(generator.HeatingDemandKilowattHours - produced - generator.UnmetHeatingKilowattHours)>
           1e-8*Math.Max(1,generator.HeatingDemandKilowattHours))
            throw new InvalidOperationException("REPAIR92-DISPATCH-005: generator request conservation failed.");
        if(Math.Abs(circuitRequestKwh-tank.DeliveredUsefulKilowattHours-tank.UnmetUsefulKilowattHours)>
            1e-8*Math.Max(1,circuitRequestKwh))
            throw new InvalidOperationException("REPAIR92-DISPATCH-006: circuit service conservation failed.");
        var residual=produced-tank.DeliveredUsefulKilowattHours-tank.AmbientExchangeKilowattHours-tank.DeltaStoredEnergyKilowattHours;
        if(Math.Abs(residual)>1e-8*Math.Max(1,Math.Abs(produced)+Math.Abs(circuitRequestKwh)))
            throw new InvalidOperationException("REPAIR92-DISPATCH-007: coupled generator-storage-circuit energy balance failed.");
        return new Hour(allowedChargeKwh,generator,tank,circuitRequestKwh,storage.ChargeSourceTemperatureCelsius,
            usefulDeliveryMinimumCelsius,residual)
        {
            Topology=storage.Topology,
            ExchangerMaximumChargeKilowattHours=exchangerLimit,
            ExchangerEffectiveness=exchangerEffectiveness
        };
    }

    /// <summary>Pure projection from one already executed generator research result. Does NOT run a second
    /// generator or a second tank; consequently cannot introduce duplicated carrier energy.</summary>
    public static Projection FromGenerationProjection(HourlyGenerationProductionRuntime.Projection generator)
    {
        var rows=generator.Plants.Where(p=>p.StorageHours is { Count: > 0 })
            .Select(p=>new PlantLedger(p.SystemId,p.StorageHours!)).ToArray();
        return new Projection(rows.Length==0?"NotConfigured":"StoragePostSolveResearch",Array.AsReadOnly(rows),Boundary);
    }
}
