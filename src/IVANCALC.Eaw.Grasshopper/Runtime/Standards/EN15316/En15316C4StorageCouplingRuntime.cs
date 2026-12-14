using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 3B.1: homogeneous energy-storage model with explicit thermostat mixer at
/// tank outlet. Only single heating-service homogeneous stores (with optional finite
/// charge HX) are supported. Temperature quality is proven against a conservative
/// min(before,after) withdrawal state. This does not claim a measured tap temperature,
/// stratification, pump electricity or a resolved transient mixing loop.</summary>
public static class En15316C4StorageCouplingRuntime
{
    public const string Boundary = "EN15316-1_STAGE3B1_HOMOGENEOUS_STORAGE_POST_SOLVE;"+
        " declared outlet mixer downstream of tank, upstream of independent external branches;"+
        " charge-before-discharge; ideal homogeneous tank and ideal mixing;"+
        " passive half-steps; ON discharge power bound; no stratification, hydraulics pressure/pumps, tank-in-tank/DHW or zone feedback";

    public sealed record StepResult(HourlyStorageProductionRuntime.Hour Storage,
        En15316C4HourlyCouplingRuntime.Hour Emission,
        double StoragePreDischargeTemperatureC,
        double StoragePostDischargeTemperatureC,
        double TankOutletLowerBoundC,
        double StorageEnergyResidualKwh);

    public static StepResult Step(EawUniversalGenerationPlant generation,EawResolvedHourlyStorage storage,
        PhysicalStorageRuntime.State previousTank,EawHourlyGenerationState? previousGenerator,
        EawFrozenEn15316C4Emission equipment,En15316C4HourlyCouplingRuntime.Plan plan,
        double durationHours,double outdoorC,double distributionAmbientC)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(plan);
        storage.Validate();equipment.Validate();
        if(!double.IsFinite(distributionAmbientC))
            throw new InvalidOperationException("EN15316-1-3B1-028: external pipe ambient temperature must be explicit.");
        // Thermostatic mixing uses a single common circulating water medium.
        // Distinct volumetric heat capacities require a separate heat-exchanger
        // interface rather than pretending that two loops mix directly.
        var tankVolumetricCp=1000*storage.Physical.WaterDensityKgPerL*
            storage.Physical.WaterSpecificHeatKwhPerKgKelvin;
        if(Math.Abs(tankVolumetricCp-equipment.WaterVolumetricHeatCapacityKwhPerM3K)>
            1e-8*Math.Max(1,tankVolumetricCp))
            throw new InvalidOperationException("EN15316-1-3B1-029: storage and emitter water volumetric heat capacities differ; direct mixing cannot be proved.");
        if(storage.TankInTank is not null)
            throw new InvalidOperationException("EN15316-1-3B1-020: tank-in-tank with C.4 requires combined DHW/space-heating priority controller.");
        if(equipment.Network?.StorageOutletControl!=EawFrozenC4HydraulicNetwork.OutletMixer)
            throw new InvalidOperationException("EN15316-1-3B1-021: C.4 storage delivery requires explicitly located thermostatic mixer at tank outlet.");
        if(plan.NonRecoverableDistributionLossKwh>0 &&
           equipment.Network?.DistributionPlacement!=EawFrozenC4HydraulicNetwork.ReturnOnly)
            throw new InvalidOperationException("EN15316-1-3B1-027: external pipe UA topology unresolved; tank-side mixer cannot guarantee emitter inlet temperature with supply-side losses.");
        if(equipment.MixingValvePresent)
            throw new InvalidOperationException("EN15316-1-3B1-022: extra emitter-side mixing valve topology is not resolved alongside tank outlet mixer.");
        if(plan.SourceFlowTemperatureC>equipment.MaximumEmitterFlowTemperatureC+1e-8)
            throw new InvalidOperationException("EN15316-1-3B1-023: mixer target exceeds declared maximum emitter supply.");
        if(storage.ChargeSourceTemperatureCelsius<plan.SourceFlowTemperatureC-1e-9)
            throw new InvalidOperationException("EN15316-1-3B1-024: storage charge source cannot reach circuit requested flow setpoint.");
        var requiredOnKw=plan.MaximumSimultaneousSourceOnPowerKw;
        // Energy over 1h is insufficient proof of emitter ON power. When tank outlet
        // power cannot meet conservative simultaneous ON peak, do not discharge
        // the unverified service; still perform one legitimate charge-controller step.
        var onPowerOk=storage.Physical.MaximumDischargePowerKilowatts+1e-9>=requiredOnKw;
        var hasService=plan.GeneratorThermalRequestKwh>1e-10;
        var requestForTank=onPowerOk?plan.GeneratorThermalRequestKwh:0;
        var hour=HourlyStorageProductionRuntime.Step(generation,storage,
            previousTank,previousGenerator,durationHours,outdoorC,requestForTank,
            plan.SourceFlowTemperatureC);
        var tank=hour.Tank;
        var d=storage.Physical;
        // Storage.Physical.Step order is exact passive half-step, charge, withdraw,
        // passive half-step. Pre-/post-withdrawal means are derivable from ledger,
        // without guessing a hot outlet temperature from generator energy alone.
        var tPre=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.PassiveTemperatureCelsius(d,
            previousTank.MeanWaterTemperatureCelsius,durationHours/2)+
            tank.AcceptedChargeKilowattHours/d.CapacityKwhPerKelvin;
        var tPost=tPre-tank.DeliveredUsefulKilowattHours/d.CapacityKwhPerKelvin;
        var tFloor=Math.Min(tPre,tPost);
        var tankFull= Math.Abs(tank.DeliveredUsefulKilowattHours-plan.GeneratorThermalRequestKwh)<=
            1e-8*Math.Max(1,plan.GeneratorThermalRequestKwh);
        var sufficientTemperature=!hasService || tFloor+1e-8>=plan.SourceFlowTemperatureC;
        var fractions=new List<double>();
        bool mixingPossible=true;
        foreach(var z in plan.ZoneEmissions)
        {
            var e=z.Emission;
            if(e.ActualOnHours<=0){fractions.Add(0);continue;}
            var returnC=e.EmitterReturnTemperatureC;
            // Return-only pipe loss reduces the temperature of water entering
            // the tank-side mixing junction, not the emitter supply temperature.
            var branchOnPowerLoss=plan.ZoneEmissions.Count==1?plan.DistributionLossOnPowerKw:
                (equipment.Network?.Branches.Single(x=>x.ZoneId==z.ZoneId).NonRecoverableUaWattsPerKelvin ?? 0)*
                    Math.Max(0,returnC-distributionAmbientC)/1000;
            var flowHeatCapacityKwPerK=e.EmissionOnPowerKw/(e.EmitterFlowTemperatureC-returnC);
            var tankReturnC=returnC-branchOnPowerLoss/flowHeatCapacityKwPerK;
            var den=tFloor-tankReturnC;
            var fraction=den>1e-9?(plan.SourceFlowTemperatureC-tankReturnC)/den:double.NaN;
            if(!double.IsFinite(fraction)||fraction<=0||fraction>1+1e-8)mixingPossible=false;
            fractions.Add(fraction);
        }
        var generated=hour.Generator.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
        var tankResidual=generated-tank.DeliveredUsefulKilowattHours-
            tank.AmbientExchangeKilowattHours-tank.DeltaStoredEnergyKilowattHours;
        if(Math.Abs(tankResidual)>1e-8*Math.Max(1,Math.Abs(generated)+Math.Abs(tank.DeliveredUsefulKilowattHours)))
            throw new InvalidOperationException("EN15316-1-3B1-025: generator-storage energy conservation failed.");
        // Distinguish physical tank conservation (always checked) from VERIFIED
        // room-side transfer (only when ON capacity, temperature & full service hold).
        var verified=onPowerOk && tankFull && sufficientTemperature && mixingPossible;
        var roomResidual=verified?generated-plan.PotentialDeliveredRoomHeatKwh-
            plan.NonRecoverableDistributionLossKwh-tank.AmbientExchangeKilowattHours-
            tank.DeltaStoredEnergyKilowattHours:(double?)null;
        if(roomResidual is not null && Math.Abs(roomResidual.Value)>1e-8*Math.Max(1,Math.Abs(generated)+plan.GeneratorThermalRequestKwh))
            throw new InvalidOperationException("EN15316-1-3B1-026: room/storage joint first law failed.");
        var status=verified?(hasService?(plan.PotentialUnmetRoomHeatKwh>1e-8?
            "C4_STORAGE_VERIFIED_WITH_EMITTER_UNMET":"C4_STORAGE_VERIFIED"):
            "C4_STORAGE_OFF_NO_DEMAND"):
            !onPowerOk?"C4_UNRESOLVED_STORAGE_ON_POWER":
            !tankFull?"C4_UNRESOLVED_STORAGE_SERVICE":
            !sufficientTemperature?"C4_UNRESOLVED_STORAGE_TEMPERATURE":
            "C4_UNRESOLVED_STORAGE_MIXING";
        var emission=new En15316C4HourlyCouplingRuntime.Hour(plan.ZoneEmissions,
            plan.RequestedRoomHeatKwh,plan.PotentialDeliveredRoomHeatKwh,
            verified?plan.PotentialDeliveredRoomHeatKwh:null,
            verified?plan.PotentialUnmetRoomHeatKwh:null,
            plan.NonRecoverableDistributionLossKwh,hour.Generator.HeatingDemandKilowattHours,
            generated,requiredOnKw,roomResidual,status,plan.Boundary+"; "+Boundary)
        {
            ThermalSource="HOMOGENEOUS_STORAGE",
            StorageOutletTemperatureFloorC=tFloor,
            StorageTemperatureBeforeDischargeC=tPre,
            StorageTemperatureAfterDischargeC=tPost,
            StorageAmbientExchangeKwh=tank.AmbientExchangeKilowattHours,
            StorageEnergyChangeKwh=tank.DeltaStoredEnergyKilowattHours,
            StorageCircuitThermalRequestKwh=plan.GeneratorThermalRequestKwh,
            StoragePhysicalBalanceResidualKwh=tankResidual,
            StorageHotMixingFractions=Array.AsReadOnly(fractions.ToArray())
        };
        return new StepResult(hour,emission,tPre,tPost,tFloor,tankResidual);
    }
}
