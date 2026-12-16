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
