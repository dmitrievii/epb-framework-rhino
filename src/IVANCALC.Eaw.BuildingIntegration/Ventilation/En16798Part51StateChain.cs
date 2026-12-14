using System;
using System.Collections.Generic;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EN 16798-5-1:2017 clauses 6.4.3.2 (selected verified state equations).
/// The only physical airflow owner is EN 16798-7 and the only fan/coil energy
/// operator is En16798Part51NativeHourlyAhuEnergy. No H5057/H5050 posting.
/// Source-backed temperatures, efficiencies and device identity are mandatory.
/// Unresolved frost/control and normative conflicts must be adjudicated before
/// admitting those branches to native production.
/// </summary>
public static class En16798Part51StateChain
{
    private static double F(double v,string name)
    {
        if(!double.IsFinite(v)) throw new ArgumentOutOfRangeException(name);
        return v;
    }
    private static double Pos(double v,string name)
    {
        if(!double.IsFinite(v)||v<=0)throw new ArgumentOutOfRangeException(name);
        return v;
    }
    private static double Fraction(double v,string name)
    {
        if(!double.IsFinite(v)||v<0||v>1)throw new ArgumentOutOfRangeException(name);
        return v;
    }
    private static double X(double v,string name)
    {
        if(!double.IsFinite(v)||v<0)throw new ArgumentOutOfRangeException(name);
        return v;
    }
    private static string Source(string s,string name)
    {
        if(string.IsNullOrWhiteSpace(s))throw new ArgumentException("HOLD: missing "+name);
        return s;
    }

    // Exact Python v0.30 equation correspondences; no corrections to ambiguous branches.
    public static double RecoveryUncontrolledC(double oda,double eta,double extract)
        => F(oda,nameof(oda))+Fraction(eta,nameof(eta))*(F(extract,nameof(extract))-oda); // (39a)
    public static double RecoveryHeatingLimitedC(double limit,double oda,double eta,double extract,double frostOda)
        => Math.Min(F(limit,nameof(limit)),F(oda,nameof(oda))+Fraction(eta,nameof(eta))*(F(extract,nameof(extract))-F(frostOda,nameof(frostOda)))); // (39b)
    public static double RecoveryCoolingLimitedC(double required,double oda,double eta,double extract,double frostOda)
        => Math.Max(F(required,nameof(required)),F(oda,nameof(oda))+Fraction(eta,nameof(eta))*(F(extract,nameof(extract))-F(frostOda,nameof(frostOda)))); // (39c)
    public static double RecoveryOtherwiseC(double frostOda)=>F(frostOda,nameof(frostOda)); // (39d)
    public static double RecoveryHumidity(double xOutdoor,double moistureEfficiency,double xExtract)
        => X(xOutdoor,nameof(xOutdoor))+Fraction(moistureEfficiency,nameof(moistureEfficiency))*(X(xExtract,nameof(xExtract))-xOutdoor); // (44)
    public static double RotaryMoistureEfficiency(double nominal,double condensation,double massRatio,double velocity,double rotation)
        => F(nominal,nameof(nominal))*F(condensation,nameof(condensation))*F(massRatio,nameof(massRatio))*F(velocity,nameof(velocity))*F(rotation,nameof(rotation));
    public static double OtherMoistureEfficiency(double nominal,double factor)
        => F(nominal,nameof(nominal))*F(factor,nameof(factor));
    public static double MinOutdoorVariable(double hrFraction,IReadOnlyList<double> required,IReadOnlyList<double> supply)
    {
        Fraction(hrFraction,nameof(hrFraction));
        if(required==null||supply==null||required.Count==0||required.Count!=supply.Count)
            throw new InvalidOperationException("HOLD: variable recirculation requires matching zone flow arrays.");
        double highest=double.NegativeInfinity;
        for(int i=0;i<required.Count;i++)highest=Math.Max(highest,X(required[i],nameof(required))/Pos(supply[i],nameof(supply)));
        return Math.Min(hrFraction,highest); // (35a)
    }
    public static double MinOutdoorFixed(double hrFraction,IReadOnlyList<double> requiredDesign,double nominalSupply)
    {
        Fraction(hrFraction,nameof(hrFraction));
        if(requiredDesign==null)throw new ArgumentNullException(nameof(requiredDesign));
        double sum=0;foreach(var v in requiredDesign)sum+=X(v,nameof(requiredDesign));
        return Math.Min(hrFraction,sum/Pos(nominalSupply,nameof(nominalSupply))); // (35b)
    }
    public static double MixTemperature(double outdoorFraction,double extractTemp,double recoveredTemp)
        => (1-Fraction(outdoorFraction,nameof(outdoorFraction)))*F(extractTemp,nameof(extractTemp)) + outdoorFraction*F(recoveredTemp,nameof(recoveredTemp)); // (36a)
    public static double MixHumidity(double outdoorFraction,double xExtract,double xRecovered)
        => (1-Fraction(outdoorFraction,nameof(outdoorFraction)))*X(xExtract,nameof(xExtract)) + outdoorFraction*X(xRecovered,nameof(xRecovered)); // (37)
    public static double CurrentOutdoorFraction(double minFraction,double hrFraction,double mixedC,double extractC,double recoveredC)
    {
        Fraction(minFraction,nameof(minFraction));Fraction(hrFraction,nameof(hrFraction));
        F(mixedC,nameof(mixedC));F(extractC,nameof(extractC));F(recoveredC,nameof(recoveredC));
        if(recoveredC==extractC)return hrFraction; // (38a)
        return Math.Max(minFraction,Math.Min(hrFraction,(mixedC-extractC)/(recoveredC-extractC))); // (38b)
    }
    public static double ControlledCoolingTargetC(double requiredDehumidC,double requiredAhuC,double afterMixC)
        => Math.Min(F(requiredDehumidC,nameof(requiredDehumidC)),Math.Min(F(requiredAhuC,nameof(requiredAhuC)),F(afterMixC,nameof(afterMixC))));
    public static double RequiredCoolingHumidity(double maximumSupplyX,double afterMixX,double uncontrolledDifferenceX)
        => Math.Min(X(maximumSupplyX,nameof(maximumSupplyX)),Math.Min(X(afterMixX,nameof(afterMixX)),X(uncontrolledDifferenceX,nameof(uncontrolledDifferenceX))));
    public static double HumidifierOutputHumidity(double requiredMinimumX,double afterCoolingX)
        => Math.Max(X(requiredMinimumX,nameof(requiredMinimumX)),X(afterCoolingX,nameof(afterCoolingX))); // (65)
    public static double NonSteamHumidifierTemperatureChangeK(double evaporationKwhKg,double cpKwhKgK,double afterHumX,double afterCoolX)
        => Math.Max(0,Pos(evaporationKwhKg,nameof(evaporationKwhKg))/Pos(cpKwhKgK,nameof(cpKwhKgK))*(X(afterHumX,nameof(afterHumX))-X(afterCoolX,nameof(afterCoolX)))); // (66b)
    public static double FanTemperatureRiseK(double pa,double fraction,double rho,double cp,double efficiency)
        => F(pa,nameof(pa))*F(fraction,nameof(fraction))/(Pos(rho,nameof(rho))*Pos(cp,nameof(cp))*Pos(efficiency,nameof(efficiency))*3600000d);
    public static double ActualAfterHeatingC(double afterCoolC,double heatInputKwh,double qM3H,double rho,double cp,double humidifierDeltaK)
        => F(afterCoolC,nameof(afterCoolC))+F(heatInputKwh,nameof(heatInputKwh))/(Pos(qM3H,nameof(qM3H))*Pos(rho,nameof(rho))*Pos(cp,nameof(cp)))-F(humidifierDeltaK,nameof(humidifierDeltaK)); // (69), one-hour reference
    public static double VariableSupplyFlow(double operationSignal,double minRatio,double nominalFlow,double requiredFlow)
        => F(operationSignal,nameof(operationSignal))*Math.Max(F(minRatio,nameof(minRatio))*F(nominalFlow,nameof(nominalFlow)),F(requiredFlow,nameof(requiredFlow)));

    /// <summary>Source-provided state of ONE AHU serving ONE zone for a given hour.
    /// No arbitrary inferred temperature, humidity, pressure or control coefficients.</summary>
    public sealed record StateInput(
        string ZoneId,string Scenario,int Hour,string AhuId,string Source,
        double OutsidePreheatC,double OutsidePreheatX,double ExtractC,double ExtractX,
        double TemperatureRecoveryEfficiency,double MoistureRecoveryEfficiency,
        double ActualOutdoorFraction,
        double PostCoolingC,double PostCoolingX,double PostHumidifierX,
        bool SteamHumidifier,double WaterEvaporationKwhKg,
        double ActualHeatingCoilKwh,double ActualCoolingCoilKwh,double ActualHumidifierWaterKg,
        double SupplyFanHeatRecoveryFraction,
        double AirDensityKgM3,double AirSpecificHeatKwhKgK,
        double SupplyFanPressurePa,double ExtractFanPressurePa,
        double SupplyFanEfficiency,double ExtractFanEfficiency,
        double HeatRecoveryAuxiliaryKwh,double FrostPreheaterEnergyKwh,double ControlsAuxiliaryKwh);
    public sealed record StateReceipt(
        string ZoneId,string Scenario,int Hour,string AhuId,
        double RecoveredC,double RecoveredX,double MixedC,double MixedX,
        double AfterCoolingC,double AfterCoolingX,double AfterHumidifierX,
        double HumidifierDeltaK,double FanTemperatureRiseK,double FinalMechanicalSupplyC,
        En16798Part51NativeHourlyAhuEnergy.HourReceipt Energy,
        string Status);

    /// <summary>Source-driven chain. Uses EN16798-7 actual mechanical airflow,
    /// and enforces equivalence with ALREADY EXECUTED ISO52016 mechanical boundary.
    /// The staged recovery mode here is uncontrolled (39a). Other control types
    /// require independently sourced frost/control branches before dispatch.</summary>
    public static StateReceipt Resolve(StateInput s,En16798Part7Iso52016Coupling.HourBoundary physical,double hours)
    {
        ArgumentNullException.ThrowIfNull(s);ArgumentNullException.ThrowIfNull(physical);
        Source(s.ZoneId,nameof(s.ZoneId));Source(s.Scenario,nameof(s.Scenario));Source(s.AhuId,nameof(s.AhuId));
        Source(s.Source,nameof(s.Source));
        if(!s.Source.StartsWith("MODEL:",StringComparison.Ordinal)&&!s.Source.StartsWith("MEASURED:",StringComparison.Ordinal)&&!s.Source.StartsWith("PRODUCT:",StringComparison.Ordinal))
            throw new InvalidOperationException("HOLD: source-backed AHU equipment state required.");
        if(s.ZoneId!=physical.Airflow.ZoneId||s.Scenario!=physical.Airflow.Scenario||s.Hour!=physical.Airflow.Hour)
            throw new InvalidOperationException("HOLD: state vs actual airflow lineage mismatch.");
        Pos(hours,nameof(hours));
        var q=Pos(physical.Airflow.MechanicalSupplyM3H,"actual mechanical supply");
        var rho=Pos(s.AirDensityKgM3,nameof(s.AirDensityKgM3));
        var cp=Pos(s.AirSpecificHeatKwhKgK,nameof(s.AirSpecificHeatKwhKgK));
        var fraction=Fraction(s.ActualOutdoorFraction,nameof(s.ActualOutdoorFraction));
        // Stage E binds fan volume to EN16798-7 OUTDOOR mechanical air.
        // A recirculating AHU has greater TOTAL fan flow: q_AHU = q_outdoor/f.
        // Until a plant-level AHU/recirculation topology supplies that distinct flow,
        // treating the outdoor mass flow as fan/coil flow would violate conservation.
        if(Math.Abs(fraction-1)>1e-10)
            throw new InvalidOperationException("HOLD: recirculation requires independent plant-level total AHU fan airflow; EN16798-7 outdoor flow is insufficient.");
        var recoveredC=RecoveryUncontrolledC(s.OutsidePreheatC,s.TemperatureRecoveryEfficiency,s.ExtractC);
        var recoveredX=RecoveryHumidity(s.OutsidePreheatX,s.MoistureRecoveryEfficiency,s.ExtractX);
        var mixedC=MixTemperature(fraction,s.ExtractC,recoveredC);
        var mixedX=MixHumidity(fraction,s.ExtractX,recoveredX);
        X(s.PostCoolingX,nameof(s.PostCoolingX));X(s.PostHumidifierX,nameof(s.PostHumidifierX));
        if(s.PostCoolingC>mixedC+1e-8||s.PostCoolingX>mixedX+1e-10||s.PostHumidifierX<s.PostCoolingX-1e-10)
            throw new InvalidOperationException("HOLD: AHU cooling/dehumidification/humidification direction inconsistent with source states.");
        var cool=En16798Part51NativeHourlyAhuEnergy.CoolingCoilKwh(rho,cp,q,mixedC,s.PostCoolingC,
            Pos(s.WaterEvaporationKwhKg,nameof(s.WaterEvaporationKwhKg)),mixedX,s.PostCoolingX,hours);
        var water=En16798Part51NativeHourlyAhuEnergy.HumidificationWaterKg(q,rho,s.PostHumidifierX,s.PostCoolingX,hours);
        if(!double.IsFinite(s.ActualCoolingCoilKwh)||!double.IsFinite(s.ActualHumidifierWaterKg)||
           Math.Abs(cool-s.ActualCoolingCoilKwh)>1e-8*Math.Max(1,Math.Abs(cool))||
           Math.Abs(water-s.ActualHumidifierWaterKg)>1e-8*Math.Max(1,Math.Abs(water)))
            throw new InvalidOperationException("HOLD: independently sourced cooling or humidification receipt disagrees with physical AHU states.");
        if(!double.IsFinite(s.ActualHeatingCoilKwh)||s.ActualHeatingCoilKwh<0)
            throw new InvalidOperationException("HOLD: invalid positive heating-coil input.");
        var humidDelta=s.SteamHumidifier ? 0 : NonSteamHumidifierTemperatureChangeK(s.WaterEvaporationKwhKg,cp,s.PostHumidifierX,s.PostCoolingX);
        var preFan=s.PostCoolingC+s.ActualHeatingCoilKwh/(rho*cp*q*hours)-humidDelta;
        var fanRise=FanTemperatureRiseK(s.SupplyFanPressurePa,Fraction(s.SupplyFanHeatRecoveryFraction,nameof(s.SupplyFanHeatRecoveryFraction)),rho,cp,Pos(s.SupplyFanEfficiency,nameof(s.SupplyFanEfficiency)));
        var finalC=preFan+fanRise;
        if(Math.Abs(finalC-physical.MechanicalSupplyTemperatureC)>1e-6)
            throw new InvalidOperationException("HOLD: calculated downstream AHU temperature differs from executed ISO52016 mechanical boundary.");
        var energyInput=new En16798Part51NativeHourlyAhuEnergy.HourInput(s.ZoneId,s.Scenario,s.Hour,s.AhuId,s.Source,
            rho,cp,s.SupplyFanPressurePa,s.ExtractFanPressurePa,s.SupplyFanEfficiency,s.ExtractFanEfficiency,
            mixedC,s.PostCoolingC,preFan,humidDelta,mixedX,s.PostCoolingX,s.PostHumidifierX,s.WaterEvaporationKwhKg,
            s.HeatRecoveryAuxiliaryKwh,s.FrostPreheaterEnergyKwh,s.ControlsAuxiliaryKwh,finalC);
        var receipt=En16798Part51NativeHourlyAhuEnergy.Evaluate(energyInput,physical,hours);
        if(Math.Abs(receipt.CoolingCoilRemovedKwh-cool)>1e-8||Math.Abs(receipt.HeatingCoilRequiredKwh-s.ActualHeatingCoilKwh)>1e-8*Math.Max(1,s.ActualHeatingCoilKwh))
            throw new InvalidOperationException("HOLD: independent AHU state and Stage E energy equation diverged.");
        return new StateReceipt(s.ZoneId,s.Scenario,s.Hour,s.AhuId,recoveredC,recoveredX,mixedC,mixedX,s.PostCoolingC,s.PostCoolingX,
            s.PostHumidifierX,humidDelta,fanRise,finalC,receipt,
            "SOURCE_MATCHED_EN16798_7_TO_ISO52016:STATE_CHAIN_READ_ONLY:H5057_H5050_HOLD");
    }
    /// <summary>Audits independently sourced complete AHU states; no second fan/coil
    /// ledger, no native H5057/H5050 posting. Source hour axes must be real ISO axes.</summary>
    public static En16798Part51NativeHourlyAhuEnergy.YearAudit AuditYear(
        IReadOnlyDictionary<string,IReadOnlyList<StateInput>> statesByZone,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>> physicalByZone,
        IReadOnlyList<double> durationHours)
    {
        ArgumentNullException.ThrowIfNull(statesByZone);
        ArgumentNullException.ThrowIfNull(physicalByZone);
        ArgumentNullException.ThrowIfNull(durationHours);
        if(statesByZone.Count==0||statesByZone.Count!=physicalByZone.Count||durationHours.Count==0)
            throw new InvalidOperationException("HOLD: Stage F physical AHU state time axes missing.");
        var devices=new Dictionary<string,string>(StringComparer.Ordinal);
        var owners=new Dictionary<string,string>(StringComparer.Ordinal);
        var byDevice=new Dictionary<string,double>(StringComparer.Ordinal);
        double fans=0,heat=0,cool=0,aux=0;
        string? scenario=null;
        foreach(var (zone,series) in statesByZone)
        {
            if(!physicalByZone.TryGetValue(zone,out var physical)||series==null||physical==null||
               series.Count!=durationHours.Count||physical.Count!=durationHours.Count)
                throw new InvalidOperationException("HOLD: complete independent AHU/EN16798-7 source required: "+zone);
            for(int h=0;h<durationHours.Count;h++)
            {
                if(series[h].Hour!=h)throw new InvalidOperationException("HOLD: noncontiguous Stage F AHU hour.");
                var result=Resolve(series[h],physical[h],durationHours[h]);
                if(scenario is null)scenario=result.Scenario;
                else if(scenario!=result.Scenario)throw new InvalidOperationException("HOLD: SITE and REFERENCE mixed.");
                if(!owners.TryAdd(result.AhuId,zone)&&owners[result.AhuId]!=zone)
                    throw new InvalidOperationException("HOLD: shared AHU needs plant-level fan flow/receipt, not one per zone.");
                if(!devices.TryAdd(result.AhuId,series[h].Source)&&devices[result.AhuId]!=series[h].Source)
                    throw new InvalidOperationException("HOLD: physical AHU source changes during calendar.");
                var e=result.Energy;
                fans+=e.FanElectricKwh;heat+=e.HeatingCoilRequiredKwh;
                cool+=e.CoolingCoilRemovedKwh;aux+=e.AuxiliaryKwh;
                byDevice[e.AhuId]=byDevice.GetValueOrDefault(e.AhuId)+e.FanElectricKwh;
            }
        }
        return new En16798Part51NativeHourlyAhuEnergy.YearAudit(durationHours.Count,devices.Count,fans,heat,cool,aux,
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(byDevice),
            "HOLD: independently identified H5057/H5050 electrical component ownership required; no second posting");
    }

}
