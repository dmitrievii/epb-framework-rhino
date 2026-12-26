using IVANCALC.Epb.Iso52016;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Reusable physical operating points. Calendar, rating, temperature, coefficients
/// and cycling allocation are resolved by the service owner, not a validation configuration.</summary>
public static class H5056PhysicalThermalOperation
{
    public readonly record struct BoilerPrincipalLoss(double Operating,double Standby)
    {
        public double Total=>Operating+Standby;
    }
    /// <summary>Eq.77/78 or combined Eq.87/88 principal conversion loss. The modulating
    /// equation includes standby. Cycling and service allocation are separate physical terms.</summary>
    public static BoilerPrincipalLoss BoilerLoss(bool modulating,double nominalKw,double availableHours,
        double loadFactor,double runtimeHours,double standbyHours,double higherToLowerRatio,
        double eta100,double eta30,double standbyFraction)
    {
        var operating=modulating
            ?H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(nominalKw,availableHours,loadFactor,higherToLowerRatio,eta100,eta30,standbyFraction)
            :H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(nominalKw,higherToLowerRatio,eta100,runtimeHours);
        var standby=modulating?0:H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(nominalKw,standbyFraction,standbyHours);
        return new(operating,standby);
    }
    /// <summary>One coupled heating-service operating point. The base gains must not
    /// already contain the separately identified recovery. All service losses and
    /// recovery are assigned to their physical zone by the caller before this step.
    /// No pump heat, new calendar, generator or source admission is inferred.</summary>
    public sealed record HeatingInput(double Transfer,double BaseGains,double NumericalParameter,
        double EmissionLoss,double DistributionLoss,double StorageLoss,
        double HeatingRecovery,double DhwRecovery,double SolarRecovery=0,double AirRecovery=0,
        double AirLoss=0,double SolarYield=0,double EnvironmentalYield=0,
        double DirectElectricHeating=0,double DirectAirSupply=0);
    public readonly record struct WaterInput(double Useful,double Emission,double Distribution,double Storage,
        double SolarYield=0,double DistributionAuxiliary=0,double ExchangerAuxiliary=0)
    {
        public double RequiredHeat()=>K.Eq38RequiredDhwEnergy(Useful,Emission,Distribution,Storage,
            SolarYield,0,DistributionAuxiliary,ExchangerAuxiliary);
    }
    public readonly record struct ServiceBalance(HeatingBalance Heating,double RequiredWater);
    /// <summary>One zone and period, after allocation of common components.
    /// The recovery destination can differ from the zone paying the loss.
    /// The generator receives net heat. Solar already withdrawn from a physical
    /// store cannot disappear through clamping of either service.</summary>
    public static ServiceBalance ResolveServices(HeatingInput space,WaterInput water,bool settledSolar=false)
    {
        var heating=ResolveHeatingService(space);
        var dhw=water.RequiredHeat();
        if(settledSolar)
        {
            var grossHeat=ResolveHeatingService(space with {SolarYield=0}).RequiredHeat;
            var grossWater=(water with {SolarYield=0}).RequiredHeat();
            if(Math.Abs(heating.RequiredHeat+space.SolarYield-grossHeat)>1e-8||
               Math.Abs(dhw+water.SolarYield-grossWater)>1e-8)
                throw new InvalidOperationException("REF7Q: settled solar heat exceeds actual post-recovery service need; reconcile storage dispatch before H5056.");
        }
        return new(heating,dhw);
    }

    public readonly record struct HeatingBalance(double Gamma,double Utilization,double RequiredHeat);
    public static HeatingBalance ResolveHeatingService(HeatingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var gain=H5056NormativeEquationKernel.EvaluateSystemGainUtilization(input.Transfer,input.BaseGains,
            input.HeatingRecovery,input.DhwRecovery,input.SolarRecovery,input.AirRecovery,input.NumericalParameter);
        var heat=H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(input.Transfer,input.EmissionLoss,
            input.DistributionLoss,input.StorageLoss,input.SolarYield,input.EnvironmentalYield,gain.Eta,
            input.BaseGains,input.HeatingRecovery,input.DhwRecovery,input.SolarRecovery,input.AirRecovery,
            input.AirLoss,input.DirectElectricHeating,input.DirectAirSupply);
        return new(gain.Gamma,gain.Eta,heat);
    }

    /// <summary>Resolved pipe geometry for one physical section. The caller
    /// provides the actual section length and existing conductance/correction.
    /// No default geometry, topology, calendar or owner is selected here.</summary>
    public readonly record struct PipeTerm(double Length,double Conductance,double Correction);
    public readonly record struct HeatingPipeLoss(double ConditionedPower,double UnconditionedPower,
        double Conditioned,double Total);
    /// <summary>Eq.66–68, with Eq.69/70 temperature differences supplied by
    /// the owner. Preserve section slots and the established arithmetic order.
    /// Common pipes can be evaluated once and allocated outside this operator.</summary>
    public static HeatingPipeLoss ResolveHeatingPipeLoss(double conditionedDelta,double unconditionedDelta,
        PipeTerm conditionedMain,PipeTerm conditionedRiser,PipeTerm conditionedBranch,
        PipeTerm unconditionedMain,PipeTerm unconditionedRiser,double activeDays,double dailyHours)
    {
        var qBeh=K.Eq67ConditionedHeatingPipeEquivalentPower(conditionedDelta,
            conditionedMain.Length,conditionedMain.Conductance,conditionedMain.Correction,
            conditionedRiser.Length,conditionedRiser.Conductance,conditionedRiser.Correction,
            conditionedBranch.Length,conditionedBranch.Conductance,conditionedBranch.Correction);
        var qU=K.Eq68UnconditionedHeatingPipeEquivalentPower(unconditionedDelta,
            unconditionedMain.Length,unconditionedMain.Conductance,unconditionedMain.Correction,
            unconditionedRiser.Length,unconditionedRiser.Conductance,unconditionedRiser.Correction);
        return new(qBeh,qU,K.Eq66MonthlyHeatingDistributionLoss(qBeh,0,activeDays,dailyHours),
            K.Eq66MonthlyHeatingDistributionLoss(qBeh,qU,activeDays,dailyHours));
    }

    /// <summary>Generator-independent hydronic service balance. The thermal owner
    /// declares its active days and physical pipe loss/recovery. The result is a
    /// generator inlet, not purchased carrier energy or a source admission.</summary>
    public readonly record struct HydronicHeatingBalance(double Emission,double Recovery,double RequiredHeat);
    public static HydronicHeatingBalance ResolveHydronicHeatingService(double transfer,double baseGains,
        double numericalParameter,double dhwRecovery,double activeDays,double dailyHours,
        double referenceArea,double emissionSpecific,double distributionLoss,double conditionedDistributionLoss)
    {
        if(new[]{activeDays,dailyHours,distributionLoss,conditionedDistributionLoss}.Any(v=>!double.IsFinite(v)||v<0)||
           conditionedDistributionLoss>distributionLoss)
            throw new InvalidOperationException("Invalid hydronic operating period or conditioned pipe loss.");
        var emission=H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(emissionSpecific,activeDays,dailyHours,referenceArea);
        var recovery=H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(emission,conditionedDistributionLoss,0);
        var required=activeDays*dailyHours>0
            ?ResolveHeatingService(new(transfer,baseGains,numericalParameter,emission,distributionLoss,0,recovery,dhwRecovery)).RequiredHeat:0;
        return new(emission,recovery,required);
    }

    /// <summary>Physical generator inlet and independent direct-electric DHW service;
    /// no historical accounting subtotal, fuel assumption or auxiliary witness.</summary>
    public readonly record struct MonthlyServiceLoad(int MonthNumber,double HeatingHours,
        double RequiredHeating,double MeanCircuitCelsius,double DirectElectricDhw);

    /// <summary>One direct-resistance DHW conversion boundary, including the
    /// normative auxiliary heat credit but excluding separately billed auxiliaries.</summary>
    public readonly record struct DirectElectricDhwBalance(double Inlet,double GenerationLoss,double Electricity);
    public static DirectElectricDhwBalance ResolveDirectElectricDhw(double useful,double emission,double distribution,
        double storage,double distributionAuxiliary=0,double exchangerAuxiliary=0,double solarHeat=0)
    {
        // Eq.38 and Eq.16 must use the SAME upstream solar service credit.
        // This is a delivered-heat operand, not collector gross irradiation.
        var inlet=new WaterInput(useful,emission,distribution,storage,solarHeat,distributionAuxiliary,exchangerAuxiliary).RequiredHeat();
        var loss=K.Eq54DirectElectricDhwGenerationLoss(inlet);
        var electricity=K.Eq16MonthlyDhwHeatingEnergyDemand(useful,emission+distribution+storage+loss,solarHeat,0,distributionAuxiliary,exchangerAuxiliary);
        return new(inlet,loss,electricity);
    }

    /// <summary>Physical local conditioned branch and independent DHW equipment.
    /// All coefficients and operating conventions are explicitly supplied by
    /// the materializer, not selected by generator technology or case identity.</summary>
    public sealed record LocalHydronicDhwEquipment(double GrossArea,double ReferenceArea,
        double DailyDhwWhPerSquareMetre,double DailyHours,double RoomCelsius,
        double HeatingEmissionSpecific,double HeatingBranchLength,double HeatingBranchConductance,double HeatingBranchEquivalentFactor,
        double EmitterExponent,double FlowCelsius,double ReturnCelsius,
        double DhwFittingSpecific,double DhwAccountingSpecific,double DhwBranchLength,double DhwBranchSpecific,
        double DhwStorageStandbyKwhPerDay,double DhwStorageConnectionWK,double DhwStorageCelsius);
    public readonly record struct LocalHydronicMonth(MonthlyServiceLoad Load,double BuildingHeatingNeed,
        double Emission,double Distribution,double EquipmentFreeHeatingHours)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public double DhwInlet {get;init;}
    }
    /// <summary>Explicit full-day binary heating calendar, not a fractional
    /// normative period replacement. The caller must establish applicability.
    /// No CHP, AP accounting, carrier selection or fixture inputs are used.</summary>
    public static LocalHydronicMonth ResolveLocalHydronicDhwMonth(LocalHydronicDhwEquipment e,int month,
        double days,double transfer,double baseGains,double numericalParameter,double timeConstant,
        double outdoor,double design,double conductance)
    {
        var useful=K.Eq8MonthlyUsefulDhw(e.DailyDhwWhPerSquareMetre,e.GrossArea,days);
        var emTW=K.Eq28MonthlyDhwEmissionLoss(e.DhwFittingSpecific,e.DhwAccountingSpecific,e.ReferenceArea,days,e.DailyHours);
        var distTW=K.Eq34MonthlyDhwBranchTemperatureChangeLoss(e.DhwBranchLength,e.DhwBranchSpecific,days,e.DailyHours);
        var storage=H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.DomesticHotWater,
            e.DhwStorageStandbyKwhPerDay,e.DhwStorageConnectionWK,e.DhwStorageCelsius,e.RoomCelsius,days,true);
        var storeTW=storage.Total;
        var recTW=K.Eq21RecoverableDhwLosses(emTW,distTW,storage.Conditioned,0);
        var water=ResolveDirectElectricDhw(useful,emTW,distTW,storeTW);
        var hwb=transfer>0?Math.Max(0,Iso52016MonthlyBalanceKernel.CalculateHeating(transfer,baseGains+recTW,(baseGains+recTW)/transfer,numericalParameter).NeedKilowattHours):0;
        var baseHwb=transfer>0?Math.Max(0,Iso52016MonthlyBalanceKernel.CalculateHeating(transfer,baseGains,baseGains/transfer,numericalParameter).NeedKilowattHours):0;
        var activeDays=hwb>0?days:0;
        var circuit=ResolveSlidingCircuit(e.RoomCelsius,timeConstant,baseGains,recTW,conductance,days,outdoor,design,
            e.EmitterExponent,e.FlowCelsius,e.ReturnCelsius,e.RoomCelsius);
        var distribution=ResolveHeatingPipeLoss(K.Eq69HeatingTemperatureDifferenceConditioned(circuit.Mean,e.RoomCelsius),0,
            default,default,new(e.HeatingBranchLength,e.HeatingBranchConductance,e.HeatingBranchEquivalentFactor),
            default,default,activeDays,e.DailyHours).Total;
        var service=ResolveHydronicHeatingService(transfer,baseGains,numericalParameter,recTW,activeDays,e.DailyHours,
            e.ReferenceArea,e.HeatingEmissionSpecific,distribution,distribution);
        return new(new(month,activeDays*e.DailyHours,service.RequiredHeat,circuit.Mean,water.Electricity),
            hwb,service.Emission,distribution,baseHwb>0?days*e.DailyHours:0){DhwInlet=water.Inlet};
    }

    public readonly record struct SlidingCircuit(double HeatingLimitCelsius,double LoadFactor,double Flow,double Return,double Mean);
    /// <summary>Eq.2–6. Caller supplies the exact gain/recovery, design point and emitter
    /// exponent; different circuits are not averaged.</summary>
    public static SlidingCircuit ResolveSlidingCircuit(double roomCelsius,double timeConstantHours,
        double baseGains,double recoverableDhw,double conductance,double calendarDays,double outdoorCelsius,
        double designOutdoorCelsius,double exponent,double designFlow,double designReturn,double sinkRoomCelsius)
    {
        var limit=H5056NormativeEquationKernel.Eq6HeatingLimitTemperature(roomCelsius,timeConstantHours,baseGains,recoverableDhw,conductance,calendarDays);
        var load=H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(limit,outdoorCelsius,designOutdoorCelsius);
        var flow=H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load,exponent,designFlow,roomCelsius,sinkRoomCelsius);
        var ret=H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load,exponent,designReturn,roomCelsius,sinkRoomCelsius);
        return new(limit,load,flow,ret,H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(flow,ret));
    }
}
