using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>Explicit, independently sourced numerical inputs for EN 15316-4-8:2017 §6.
/// Units: kWh, kW, h, Celsius, percent (0..100); no Annex B or national defaults.</summary>
public sealed record En48OnOffInput(
    double RequiredHeatOutputKwh, double FullLoadThermalInputKw, double GeneratorOperationTimeH,
    double ChimneyLossOnPct, double GeneratorAirTemperatureC, double TestAirTemperatureC,
    double TemperatureCorrectionFactorPctPerK, double LoadFactorExponent,
    double VentilationLossOnPct, double VentilationLossOffPct, double EnvelopeLossPct,
    double EnvelopeLossCorrectionFactor, double CombustionEfficiencyNetPct, double PilotLossPct,
    double BurnerAuxPowerKw, double BlowerAuxPowerKw, double StandbyAuxPowerKw,
    double AuxiliaryEnergyRecoveryFactor, int MaxIterationCount);

public sealed record En48ModulatingInput(
    string ControlType, double RequiredHeatOutputKwh, double FullLoadThermalInputKw,
    double MinimumThermalInputKw, double GeneratorOperationTimeH,
    double ChimneyLossOnFullPct, double ChimneyLossOnMinPct,
    double GeneratorAirTemperatureC, double TestAirTemperatureC,
    double TemperatureCorrectionFactorPctPerK, double LoadFactorExponent,
    double VentilationLossOnPct, double VentilationLossOffPct, double EnvelopeLossPct,
    double EnvelopeLossCorrectionFactor, double CombustionEfficiencyFullNetPct,
    double CombustionEfficiencyMinNetPct, double PilotLossPct,
    double BurnerAuxPowerFullKw, double BlowerAuxPowerFullKw,
    double BurnerAuxPowerMinKw, double BlowerAuxPowerMinKw,
    double StandbyAuxPowerKw, double AuxiliaryEnergyRecoveryFactor, int MaxIterationCount);

public sealed record En48WaterStoveInput(
    double RequiredAirHeatOutputKwh, double RatedAirOutputKw, double RatedWaterOutputKw,
    double CombustionEfficiencyNetPct, double GeneratorOperationTimeH,
    double GeneratorAirTemperatureC, double TestAirTemperatureC,
    double TemperatureCorrectionFactorPctPerK, double LoadFactorExponent,
    double VentilationLossOnPct, double VentilationLossOffPct, double PilotLossPct,
    double BurnerAuxPowerKw, double BlowerAuxPowerKw, double StandbyAuxPowerKw,
    double AuxiliaryEnergyRecoveryFactor, bool AutomaticFeedControl, int MaxIterationCount);

public sealed record En48OnOffResult(
    double MaximumHeatOutputKwh, double ActualHeatOutputKwh, double LoadFactor,
    double GenerationInputKwh, double AuxiliaryEnergyKwh, double RecoverableGenerationLossesKwh,
    int IterationCount, double BurnerOnTimeH, double BurnerOffTimeH, bool CapacityLimited);

public sealed record En48ModulatingResult(
    double MaximumHeatOutputKwh, double ActualHeatOutputKwh, string OperatingMode,
    string ControlType, double? MinimumPowerLoadFactor, double? ModulationFactor,
    double? AverageThermalInputKw, double GenerationInputKwh, double AuxiliaryEnergyKwh,
    double RecoverableGenerationLossesKwh, int IterationCount, bool CapacityLimited);

public sealed record En48WaterStoveResult(
    double FullLoadThermalInputKw, double AirSideEfficiencyPct, double ChimneyLossOnPct,
    double MaximumAirHeatOutputKwh, double ActualAirHeatOutputKwh,
    double ActualWaterHeatOutputKwh, double LoadFactor, double GenerationInputKwh,
    double AuxiliaryEnergyKwh, double RecoverableGenerationLossesKwh,
    int IterationCount, bool CapacityLimited, double? AutomaticFeedMaxLoadFactor);

/// <summary>
/// Native numerical implementation of 2017 §6 (11–40), §7 (41–73), §8.3 (77–81).
/// Formula parity reference: user-supplied EN15316_4_8_2017 Python v1.1.
/// These results are not H5056/H5050 postings and cannot bypass the frozen static contract.
/// </summary>
public sealed record En48RoomAllocation(string HeaterId, string RoomId, double AllocatedHeatKwh, double RatedRoomHeatKw);

public static class En15316Part48NumericalHeatingPhysics
{
    private const double Tolerance = 0.001; // per Python v1.1 / 2017 numerical load-factor convergence
    private static InvalidOperationException Err(string code) => new("EN48-6F2-" + code);
    private static void Guard(bool ok, string code) { if (!ok) throw Err(code); }
    private static void Nonnegative(double x, string name) => Guard(double.IsFinite(x) && x >= 0, name);
    private static void Positive(double x, string name) => Guard(double.IsFinite(x) && x > 0, name);
    private static void Between(double x, double lo, double hi, string name) => Guard(double.IsFinite(x) && x >= lo && x <= hi, name);
    private static void Finite(double x, string name) => Guard(double.IsFinite(x), name);
    private static void Count(int n) => Guard(n >= 1, "ITERATION_LIMIT");
    private static double Recover(double powerKw, double timeH, double recovery) => powerKw * timeH * recovery;
    private static double MaxOutput(double fullKw, double time, double lossPct, double recoveredBurner, double recoveredBlower)
        => fullKw * time * (1 - lossPct / 100) + recoveredBurner + recoveredBlower;
    private static double ChimneyOn(double chimney, double operatingC, double testC, double tempFactor, double beta, double exponent)
        => chimney + (operatingC - testC) * tempFactor * Math.Pow(beta, exponent);
    private static double OnLoss(double chimney, double vent, double envelopeCorrected, double efficiency)
        => chimney + vent + envelopeCorrected - Math.Max(efficiency - 100, 0);

    private static void Validate(En48OnOffInput d)
    {
        ArgumentNullException.ThrowIfNull(d);
        Nonnegative(d.RequiredHeatOutputKwh, "Q_REQUIRED"); Positive(d.FullLoadThermalInputKw, "P_FULL");
        Nonnegative(d.GeneratorOperationTimeH, "TIME");
        foreach (double q in new[]{d.ChimneyLossOnPct,d.TemperatureCorrectionFactorPctPerK,d.VentilationLossOnPct,
            d.VentilationLossOffPct,d.EnvelopeLossPct,d.CombustionEfficiencyNetPct,d.PilotLossPct,
            d.BurnerAuxPowerKw,d.BlowerAuxPowerKw,d.StandbyAuxPowerKw}) Nonnegative(q, "NEGATIVE_INPUT");
        Finite(d.GeneratorAirTemperatureC,"AIR_T"); Finite(d.TestAirTemperatureC,"TEST_T");
        Between(d.LoadFactorExponent,0,1,"EXPONENT"); Between(d.EnvelopeLossCorrectionFactor,0,1,"ENV_FACTOR");
        Between(d.AuxiliaryEnergyRecoveryFactor,0,1,"RECOVERY_FACTOR"); Count(d.MaxIterationCount);
        Guard((d.RequiredHeatOutputKwh == 0) == (d.GeneratorOperationTimeH == 0), "ZERO_OPERATION_BOUNDARY");
    }

    public static En48OnOffResult CalculateOnOff(En48OnOffInput d)
    {
        Validate(d);
        if (d.GeneratorOperationTimeH == 0) return new(0,0,0,0,0,0,0,0,0,false);
        double t=d.GeneratorOperationTimeH;
        double Loss(double b) => OnLoss(ChimneyOn(d.ChimneyLossOnPct,d.GeneratorAirTemperatureC,d.TestAirTemperatureC,
            d.TemperatureCorrectionFactorPctPerK,b,d.LoadFactorExponent),d.VentilationLossOnPct,
            d.EnvelopeLossPct*d.EnvelopeLossCorrectionFactor,d.CombustionEfficiencyNetPct);
        double offLoss=d.PilotLossPct + d.VentilationLossOffPct;
        double max=MaxOutput(d.FullLoadThermalInputKw,t,Loss(1),Recover(d.BurnerAuxPowerKw,t,d.AuxiliaryEnergyRecoveryFactor),
            Recover(d.BlowerAuxPowerKw,t,d.AuxiliaryEnergyRecoveryFactor));
        Nonnegative(max,"MAX_OUTPUT");
        bool limited=d.RequiredHeatOutputKwh>max;
        double actual=Math.Min(d.RequiredHeatOutputKwh,max);
        Positive(actual,"ACTUAL_OUTPUT");
        double b=actual/(d.FullLoadThermalInputKw*t);
        Between(b,0,1,"INITIAL_LOAD_FACTOR");
        for(int iteration=1;iteration<=d.MaxIterationCount;iteration++)
        {
            double on=t*b, off=t-on;
            double qbr=Recover(d.BurnerAuxPowerKw,on,d.AuxiliaryEnergyRecoveryFactor);
            double qbl=Recover(d.BlowerAuxPowerKw,t,d.AuxiliaryEnergyRecoveryFactor);
            double qsby=Recover(d.StandbyAuxPowerKw,off,d.AuxiliaryEnergyRecoveryFactor);
            double numerator=100*(actual-qbl-qsby)/(d.FullLoadThermalInputKw*t)+offLoss;
            double denominator=100*(1+qbr/actual)-Loss(b)+offLoss;
            Guard(denominator!=0 && double.IsFinite(denominator),"ONOFF_DENOMINATOR");
            double next=numerator/denominator;
            Between(next,0,1,"ONOFF_LOAD_FACTOR");
            if(Math.Abs(next-b)<Tolerance)
            {
                on=t*next;off=t-on;
                return new(max,actual,next,on*d.FullLoadThermalInputKw,
                    d.BurnerAuxPowerKw*on+d.BlowerAuxPowerKw*t+d.StandbyAuxPowerKw*off,
                    0,iteration,on,off,limited);
            }
            b=next;
        }
        throw Err("ONOFF_NO_CONVERGENCE");
    }

    private static void Validate(En48ModulatingInput d)
    {
        ArgumentNullException.ThrowIfNull(d);
        Guard(d.ControlType is "modulating" or "high_low", "CONTROL_TYPE");
        Nonnegative(d.RequiredHeatOutputKwh,"Q_REQUIRED");Positive(d.FullLoadThermalInputKw,"P_FULL");
        Positive(d.MinimumThermalInputKw,"P_MIN");Guard(d.MinimumThermalInputKw<d.FullLoadThermalInputKw,"MIN_LT_MAX");
        Nonnegative(d.GeneratorOperationTimeH,"TIME");
        foreach (double q in new[]{d.ChimneyLossOnFullPct,d.ChimneyLossOnMinPct,d.TemperatureCorrectionFactorPctPerK,
            d.VentilationLossOnPct,d.VentilationLossOffPct,d.EnvelopeLossPct,d.CombustionEfficiencyFullNetPct,
            d.CombustionEfficiencyMinNetPct,d.PilotLossPct,d.BurnerAuxPowerFullKw,d.BlowerAuxPowerFullKw,
            d.BurnerAuxPowerMinKw,d.BlowerAuxPowerMinKw,d.StandbyAuxPowerKw}) Nonnegative(q,"NEGATIVE_INPUT");
        Finite(d.GeneratorAirTemperatureC,"AIR_T");Finite(d.TestAirTemperatureC,"TEST_T");
        Between(d.LoadFactorExponent,0,1,"EXPONENT"); Between(d.EnvelopeLossCorrectionFactor,0,1,"ENV_FACTOR");
        Between(d.AuxiliaryEnergyRecoveryFactor,0,1,"RECOVERY_FACTOR");Count(d.MaxIterationCount);
        Guard((d.RequiredHeatOutputKwh==0)==(d.GeneratorOperationTimeH==0),"ZERO_OPERATION_BOUNDARY");
    }

    private static (double Full,double Min,double OffMin) ModulationLosses(En48ModulatingInput d,double beta)
    {
        double k=d.MinimumThermalInputKw/d.FullLoadThermalInputKw;
        double env=d.EnvelopeLossPct*d.EnvelopeLossCorrectionFactor;
        double chimneyFull=ChimneyOn(d.ChimneyLossOnFullPct,d.GeneratorAirTemperatureC,d.TestAirTemperatureC,
            d.TemperatureCorrectionFactorPctPerK,1,d.LoadFactorExponent);
        // §7 Eq. (49): temperature correction precedes the minimum-power exponent.
        double chimneyMin=(d.ChimneyLossOnMinPct+(d.GeneratorAirTemperatureC-d.TestAirTemperatureC)*
            d.TemperatureCorrectionFactorPctPerK)*Math.Pow(beta,d.LoadFactorExponent);
        double full=OnLoss(chimneyFull,d.VentilationLossOnPct,env,d.CombustionEfficiencyFullNetPct);
        double min=chimneyMin+(d.VentilationLossOnPct+env)/k-Math.Max(d.CombustionEfficiencyMinNetPct-100,0);
        double off=(d.PilotLossPct+d.VentilationLossOffPct)/k;
        return (full,min,off);
    }

    public static En48ModulatingResult CalculateModulating(En48ModulatingInput d)
    {
        Validate(d);
        if(d.GeneratorOperationTimeH==0)
            return new(0,0,"off",d.ControlType,0,null,null,0,0,0,0,false);
        double t=d.GeneratorOperationTimeH, k=d.AuxiliaryEnergyRecoveryFactor;
        var full=ModulationLosses(d,1);
        double max=MaxOutput(d.FullLoadThermalInputKw,t,full.Full,
            Recover(d.BurnerAuxPowerFullKw,t,k),Recover(d.BlowerAuxPowerFullKw,t,k));
        Nonnegative(max,"MAX_OUTPUT");
        bool limited=d.RequiredHeatOutputKwh>max;
        double actual=Math.Min(d.RequiredHeatOutputKwh,max);Positive(actual,"ACTUAL_OUTPUT");
        double beta=actual/(d.MinimumThermalInputKw*t);
        int it=0;
        double on=0, off=0, onMin=0, offMin=0;
        // §7 (60)/(61): when the min-power load-factor exceeds unity,
        // skip the cycling iteration and solve the continuous intermediate-power branch.
        if(beta<=1)
        {
            for(int n=1;n<=d.MaxIterationCount;n++)
            {
                on=t*beta;off=t-on;
                (_,onMin,offMin)=ModulationLosses(d,beta);
                double qbr=Recover(d.BurnerAuxPowerMinKw,on,k);
                double qbl=Recover(d.BlowerAuxPowerMinKw,t,k);
                double qsby=Recover(d.StandbyAuxPowerKw,off,k);
                double numerator=100*(actual-qbl-qsby)/(d.MinimumThermalInputKw*t)+offMin;
                double denominator=100*(1+qbr/actual)-onMin+offMin;
                Guard(denominator!=0 && double.IsFinite(denominator),"MIN_POWER_DENOMINATOR");
                double next=numerator/denominator;
                Guard(double.IsFinite(next)&&next>=0,"MIN_POWER_NEGATIVE_FACTOR");
                it=n;
                if(next>1) {beta=next; break;}
                if(Math.Abs(next-beta)<Tolerance) { beta=next; break; }
                beta=next;
                if(n==d.MaxIterationCount)throw Err("MIN_POWER_NO_CONVERGENCE");
            }
        }
        if(beta<=1)
        {
            on=t*beta;off=t-on;
            double aux=d.BurnerAuxPowerMinKw*on+d.BlowerAuxPowerMinKw*t+d.StandbyAuxPowerKw*off;
            return new(max,actual,"minimum_power_onoff",d.ControlType,beta,null,null,
                on*d.MinimumThermalInputKw,aux,0,it,limited);
        }
        // §7 (65)–(72): all t_on=t; intermediate power is iteratively solved.
        double wbrFull=d.BurnerAuxPowerFullKw*t, wblFull=d.BlowerAuxPowerFullKw*t;
        double wbrMin=d.BurnerAuxPowerMinKw*t, wblMin=d.BlowerAuxPowerMinKw*t;
        var endpoint=ModulationLosses(d,1);
        double avg=actual/t;
        for(int n=1;n<=d.MaxIterationCount;n++)
        {
            double mod=(avg-d.MinimumThermalInputKw)/(d.FullLoadThermalInputKw-d.MinimumThermalInputKw);
            double qbr=(wbrMin+(wbrFull-wbrMin)*mod)*k;
            double qbl=(wblMin+(wblFull-wblMin)*mod)*k;
            double loss=endpoint.Min+(endpoint.Full-endpoint.Min)*mod;
            double denom=t*(1-loss/100);
            Guard(double.IsFinite(denom)&&denom>0,"MODULATION_DENOMINATOR");
            double nextAvg=(actual-qbr-qbl)/denom;
            double nextMod=(nextAvg-d.MinimumThermalInputKw)/(d.FullLoadThermalInputKw-d.MinimumThermalInputKw);
            if(Math.Abs(nextMod-mod)<Tolerance)
            {
                Between(nextMod,0,1,"MODULATION_FACTOR");
                double aux=wbrMin+wblMin+(wbrFull+wblFull-wbrMin-wblMin)*nextMod;
                return new(max,actual,"continuous_intermediate_power",d.ControlType,beta,nextMod,nextAvg,
                    nextAvg*t,aux,0,it+n,limited);
            }
            avg=nextAvg;
        }
        throw Err("MODULATION_NO_CONVERGENCE");
    }

    /// <summary>§8.2.2.1 Eq. (74), dry stove full-load thermal input on the net calorific basis.</summary>
    public static double DryStoveRatedFuelInputKw(double declaredRoomOutputKw,double combustionEfficiencyNetPct)
    {
        Nonnegative(declaredRoomOutputKw,"DRY_STOVE_RATED_OUTPUT");
        Positive(combustionEfficiencyNetPct,"DRY_STOVE_EFFICIENCY");
        return declaredRoomOutputKw/(combustionEfficiencyNetPct/100);
    }

    /// <summary>§8.2.2.2 Eqs. (75)/(76), net-efficiency chimney loss at full/minimum power;
    /// condensation is handled downstream, not as a negative sensible flue loss.</summary>
    public static double DryStoveChimneyLossPct(double combustionEfficiencyNetPct)
    {
        Nonnegative(combustionEfficiencyNetPct,"DRY_STOVE_EFFICIENCY");
        return Math.Max(100-combustionEfficiencyNetPct,0);
    }

    public static En48WaterStoveResult CalculateWaterStove(En48WaterStoveInput d)
    {
        ArgumentNullException.ThrowIfNull(d);
        Nonnegative(d.RequiredAirHeatOutputKwh,"Q_REQUIRED");Positive(d.RatedAirOutputKw,"RATED_AIR");
        Nonnegative(d.RatedWaterOutputKw,"RATED_WATER");Positive(d.CombustionEfficiencyNetPct,"EFFICIENCY");
        Guard(d.CombustionEfficiencyNetPct<=120,"EFFICIENCY_LIMIT");
        Nonnegative(d.GeneratorOperationTimeH,"TIME");
        double fullInput=(d.RatedAirOutputKw+d.RatedWaterOutputKw)/(d.CombustionEfficiencyNetPct/100);
        double airEff=100*d.RatedAirOutputKw/fullInput;
        double chimney=100-airEff;
        Guard(chimney>=0,"NO_CONDENSATION_STOVE");
        var on=CalculateOnOff(new En48OnOffInput(d.RequiredAirHeatOutputKwh,fullInput,
            d.GeneratorOperationTimeH,chimney,d.GeneratorAirTemperatureC,d.TestAirTemperatureC,
            d.TemperatureCorrectionFactorPctPerK,d.LoadFactorExponent,
            d.VentilationLossOnPct,d.VentilationLossOffPct,0,1,100,
            d.PilotLossPct,d.BurnerAuxPowerKw,d.BlowerAuxPowerKw,d.StandbyAuxPowerKw,
            d.AuxiliaryEnergyRecoveryFactor,d.MaxIterationCount));
        double water=on.ActualHeatOutputKwh*d.RatedWaterOutputKw/d.RatedAirOutputKw;
        double? auto=(d.AutomaticFeedControl && d.GeneratorOperationTimeH>0)
            ? on.ActualHeatOutputKwh/(d.GeneratorOperationTimeH*(d.CombustionEfficiencyNetPct/100)*
                (d.RatedWaterOutputKw+d.RatedAirOutputKw)):null;
        return new(fullInput,airEff,chimney,on.MaximumHeatOutputKwh,on.ActualHeatOutputKwh,
            water,on.LoadFactor,on.GenerationInputKwh,on.AuxiliaryEnergyKwh,
            on.RecoverableGenerationLossesKwh,on.IterationCount,on.CapacityLimited,auto);
    }

    /// <summary>§5.3: room demand is distributed to same-room devices proportionally to their declared room-heat capacities.
    /// No sharing across rooms or hydronic services; no automatic post-processing of unmet heat.</summary>
    public static IReadOnlyList<En48RoomAllocation> AllocateRoomDemand(
        IReadOnlyList<En15316Part48FrozenHeaterContract> devices, string installationRoomId, double requestedRoomHeatKwh)
    {
        ArgumentNullException.ThrowIfNull(devices);
        Guard(!string.IsNullOrWhiteSpace(installationRoomId) && devices.Count>0,"ALLOCATION_ID");
        Nonnegative(requestedRoomHeatKwh,"ROOM_DEMAND");
        foreach(var f in devices)
        {
            En15316Part48FrozenValidator.Validate(f);
            Guard(f.Authoring.InstallationRoomId==installationRoomId,"CROSS_ROOM_ALLOCATION");
            Positive(f.Authoring.Product.RatedDirectRoomOutputKilowatts??0,"RATED_ROOM_HEAT_REQUIRED");
        }
        Guard(devices.Select(d=>d.Authoring.HeaterId).Distinct(StringComparer.Ordinal).Count()==devices.Count,
            "DUPLICATE_HEATER");
        double total=devices.Sum(d=>d.Authoring.Product.RatedDirectRoomOutputKilowatts!.Value);
        Positive(total,"SUM_RATED_HEAT");
        // The last share receives the remainder, avoiding even floating point energy-creation by rounding.
        double accrued=0;
        var rows=new List<En48RoomAllocation>();
        for(int i=0;i<devices.Count;i++)
        {
            var d=devices[i];
            double rated=d.Authoring.Product.RatedDirectRoomOutputKilowatts!.Value;
            double part=i==devices.Count-1 ? requestedRoomHeatKwh-accrued : requestedRoomHeatKwh*rated/total;
            rows.Add(new(d.Authoring.HeaterId,installationRoomId,part,rated));
            accrued+=part;
        }
        return rows.AsReadOnly();
    }

    private static bool EqualRated(double measured,double frozen) =>
        Math.Abs(measured-frozen)<=1e-9*Math.Max(1,Math.Abs(frozen));

    private static void VerifyFrozenRated(En15316Part48FrozenHeaterContract frozen,double fullKw, double blowerKw,
        params (En15316Part48ParameterCode Code,double Value)[] known)
    {
        double? rated=frozen.Authoring.Product.RatedNetThermalInputKilowatts;
        if(rated.HasValue) Guard(EqualRated(fullKw,rated.Value),"FROZEN_RATED_INPUT_MISMATCH");
        if(frozen.Authoring.AirMoverOwner==En15316Part48AirMoverOwner.SharedVentilation)
            Guard(blowerKw==0,"AHU_DOUBLE_COUNTING");
        foreach(var (code,value) in known)
        {
            foreach(var p in frozen.Authoring.StaticParameters.Where(x=>x.Code==code))
                Guard(EqualRated(value,p.Value),"FROZEN_PARAMETER_MISMATCH_"+code);
        }
    }

    /// <summary>Explicit binding to Stage 6F.1 frozen method/identity; does not update Calculate or national energy ledgers.</summary>
    public static En48OnOffResult CalculateForFrozen(En15316Part48FrozenHeaterContract frozen,
        En15316Part48RoomDemandReceipt demand, En48OnOffInput input)
    {
        En15316Part48FrozenValidator.ValidateDemand(frozen,demand);
        Guard(frozen.Procedure==En15316Part48Procedure.Clause6OnOff,"FROZEN_METHOD");
        Guard(demand.RequestedRoomHeatKilowattHours==input.RequiredHeatOutputKwh &&
            demand.StepDurationHours>=input.GeneratorOperationTimeH,"DEMAND_MISMATCH");
        VerifyFrozenRated(frozen,input.FullLoadThermalInputKw,input.BlowerAuxPowerKw,
            (En15316Part48ParameterCode.ChimneyLossOnPercent,input.ChimneyLossOnPct),
            (En15316Part48ParameterCode.BurnerAuxiliaryPowerKilowatts,input.BurnerAuxPowerKw),
            (En15316Part48ParameterCode.BlowerAuxiliaryPowerKilowatts,input.BlowerAuxPowerKw),
            (En15316Part48ParameterCode.StandbyAuxiliaryPowerKilowatts,input.StandbyAuxPowerKw),
            (En15316Part48ParameterCode.GeneratorEnvelopeLossPercent,input.EnvelopeLossPct),
            (En15316Part48ParameterCode.PilotFlameLossPercent,input.PilotLossPct));
        return CalculateOnOff(input);
    }

    public static En48ModulatingResult CalculateForFrozen(En15316Part48FrozenHeaterContract frozen,
        En15316Part48RoomDemandReceipt demand, En48ModulatingInput input)
    {
        En15316Part48FrozenValidator.ValidateDemand(frozen,demand);
        Guard(frozen.Procedure==En15316Part48Procedure.Clause7HighLowOrModulating &&
            input.ControlType==(frozen.Authoring.PowerControl==En15316Part48PowerControl.HighLow?"high_low":"modulating"),"FROZEN_METHOD");
        Guard(demand.RequestedRoomHeatKilowattHours==input.RequiredHeatOutputKwh &&
            demand.StepDurationHours>=input.GeneratorOperationTimeH,"DEMAND_MISMATCH");
        VerifyFrozenRated(frozen,input.FullLoadThermalInputKw,input.BlowerAuxPowerFullKw,
            (En15316Part48ParameterCode.ChimneyLossOnPercent,input.ChimneyLossOnFullPct),
            (En15316Part48ParameterCode.ChimneyLossAtMinimumPercent,input.ChimneyLossOnMinPct),
            (En15316Part48ParameterCode.MinimumThermalInputKilowatts,input.MinimumThermalInputKw),
            (En15316Part48ParameterCode.BurnerAuxiliaryPowerKilowatts,input.BurnerAuxPowerFullKw));
        Guard(frozen.Authoring.AirMoverOwner!=En15316Part48AirMoverOwner.SharedVentilation ||
            input.BlowerAuxPowerMinKw==0,"AHU_DOUBLE_COUNTING_MIN");
        return CalculateModulating(input);
    }

    public static En48WaterStoveResult CalculateForFrozen(En15316Part48FrozenHeaterContract frozen,
        En15316Part48RoomDemandReceipt demand, En48WaterStoveInput input)
    {
        En15316Part48FrozenValidator.ValidateDemand(frozen,demand);
        Guard(frozen.Procedure==En15316Part48Procedure.Clause8WaterConnectedStoveOnOff,"FROZEN_METHOD");
        Guard(demand.RequestedRoomHeatKilowattHours==input.RequiredAirHeatOutputKwh &&
            demand.StepDurationHours>=input.GeneratorOperationTimeH &&
            frozen.Authoring.Product.RatedDirectRoomOutputKilowatts == input.RatedAirOutputKw &&
            frozen.Authoring.WaterConnection?.RatedWaterOutputKilowatts == input.RatedWaterOutputKw,"DEMAND_OR_RATING_MISMATCH");
        Guard(frozen.Authoring.WaterConnection!.AutomaticFeedControl==input.AutomaticFeedControl,
            "AUTOMATIC_FEED_MISMATCH");
        double full=(input.RatedAirOutputKw+input.RatedWaterOutputKw)/(input.CombustionEfficiencyNetPct/100);
        VerifyFrozenRated(frozen,full,input.BlowerAuxPowerKw,
            (En15316Part48ParameterCode.PilotFlameLossPercent,input.PilotLossPct),
            (En15316Part48ParameterCode.BurnerAuxiliaryPowerKilowatts,input.BurnerAuxPowerKw));
        return CalculateWaterStove(input);
    }
}
