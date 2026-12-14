using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

public sealed record LightingMethodEligibility(string Method,string ProjectStage,bool EligibilityConfirmed,bool SelectionIsExplicit);
public sealed record LightingDetailedArea(double InstalledPowerW,double ConstantLightFactor,double OccupancyFactor,
    double DaylightHoursH,double DaylightFactor,double NightHoursH,double ControlStandbyPowerW,
    double EmergencyStandbyPowerW,double EmergencyChargingHoursH);
public sealed record LightingAreaTimeStep(double LightingOperationEnergyKwh,double StandbyEnergyKwh,double TimeStepEnergyKwh);
public sealed record LightingDetailedResult(LightingAreaTimeStep[] Areas,double AnnualEnergyKwh,double LeniKwhM2Year,double TimeStepHours);
public sealed record LightingQuickArea(double AreaM2,double ConstantLightFactor,double LightingPowerDensityWM2,double OccupancyFactor,
    double DaylightHoursH,double DaylightFactor,double NightHoursH,double EmergencyStandbyEnergyDensityKwhM2Year,
    double ControlStandbyEnergyDensityKwhM2Year);
public sealed record LightingQuickAreaResult(double LeniSubKwhM2Year,double AnnualZoneEnergyKwh);
public sealed record LightingQuickResult(LightingQuickAreaResult[] Areas,double LeniKwhM2Year,double AnnualEnergyKwh);
public sealed record LightingMeasuredResult(double MeasuredTimeStepEnergyKwh,double AnnualEnergyKwh,double LeniKwhM2Year);
public sealed record LightingOccupancyAssessment(double AbsenceFactor,double ControlFactor,double OccupancyFactor,bool ForcedToOne,string DecisionReason);
public sealed record LightingConstantLumenAssessment(double MinimumInputPowerW,double MaximumInputPowerW,double CloLlmf,
    double MaintenanceFactor,bool MaintenanceFactorUsesCloLlmf,double ConstantLightFactor,string EquationRoute);
public sealed record LightingStandbyAssessment(double EmergencyStandbyPowerW,double ControlStandbyPowerW,
    double EmergencyChargingHoursH,double AnnualEmergencyChargingHoursH,double TimeStepStandbyEnergyKwh,
    double AnnualStandbyEnergyKwh,string ProcedureRoute);
public sealed record ExistingBuildingLoadAssessment(double KnownLuminaireConnectedLoadW,double DirectMainsEstimatedConnectedLoadW,
    double BallastedEstimatedConnectedLoadW,double ConnectedLoadW,bool AnnexBStandbyDefaultsUsed,
    double? EmergencyBatteryChargingEnergyDensityKwhM2Year,double? AutomaticLightingControlsEnergyDensityKwhM2Year);
public sealed record TertiaryConnectedLoadAssessment(double RoomIndex,double PowerDensityPerLuxWLm,double SurroundingIlluminanceLx,
    double MaintenanceFactorMultiplier,double AreaCorrectionFactor,double LightingPowerDensityWM2,double ConnectedLoadW);

public static class LightingProcedures
{
    public static LightingMethodEligibility SelectMethod(string requestedMethod,string projectStage,
        bool detailedLightingSystemDataAvailable=false,bool buildingOperational=false,bool isolatedLightingMeteringAvailable=false)
    {
        if(requestedMethod is not ("method1" or "method2" or "method3"))throw new ArgumentException("Unknown EN15193 method");
        if(projectStage is not ("concept" or "detailed_design" or "existing_operational"))throw new ArgumentException("Unknown project stage");
        if(requestedMethod=="method1"&&!detailedLightingSystemDataAvailable)throw new ArgumentException("Method 1 requires detailed system data");
        if(requestedMethod=="method2"&&projectStage!="concept")throw new ArgumentException("Method 2 is limited to concept stage");
        if(requestedMethod=="method3"&&(!buildingOperational||!isolatedLightingMeteringAvailable))
            throw new ArgumentException("Method 3 requires operational building and isolated lighting metering");
        return new(requestedMethod,projectStage,true,true);
    }
    public static LightingDetailedResult RunDetailedMethod(IEnumerable<LightingDetailedArea> areas,double usefulFloorAreaM2,double timeStepHours)
    {
        var entries=areas?.ToArray()??throw new ArgumentNullException(nameof(areas));
        if(entries.Length==0)throw new ArgumentException("At least one area is required");
        var ts=Positive(timeStepHours,nameof(timeStepHours));
        var res=entries.Select(x=>
        {
            ArgumentNullException.ThrowIfNull(x);
            var wl=LightingEnergy.LightingOperationEnergyKwh(new[]{x.InstalledPowerW},new[]{x.ConstantLightFactor},
                new[]{x.OccupancyFactor},new[]{x.DaylightHoursH},new[]{x.DaylightFactor},new[]{x.NightHoursH});
            var wp=LightingStandby.StandbyEnergyKwh(new[]{x.ControlStandbyPowerW},new[]{ts},
                new[]{x.EmergencyStandbyPowerW},new[]{x.EmergencyChargingHoursH});
            return new LightingAreaTimeStep(wl,wp,LightingEnergy.TotalLightingEnergyKwh(wl,wp));
        }).ToArray();
        var annual=LightingEnergy.AnnualLightingEnergyKwh(res.Select(x=>x.TimeStepEnergyKwh),ts);
        return new(res,annual,LightingEnergy.LeniKwhM2Year(annual,usefulFloorAreaM2),ts);
    }
    public static LightingQuickResult RunQuickMethod(IEnumerable<LightingQuickArea> areas,double totalUsefulFloorAreaM2)
    {
        var entries=areas?.ToArray()??throw new ArgumentNullException(nameof(areas));
        if(entries.Length==0)throw new ArgumentException("At least one area is required");
        var total=Positive(totalUsefulFloorAreaM2,nameof(totalUsefulFloorAreaM2));
        var res=entries.Select(x=>
        {
            ArgumentNullException.ThrowIfNull(x);
            var leni=LightingEnergy.QuickLeniSubareaKwhM2Year(x.ConstantLightFactor,x.LightingPowerDensityWM2,x.OccupancyFactor,
                x.DaylightHoursH,x.DaylightFactor,x.NightHoursH,x.EmergencyStandbyEnergyDensityKwhM2Year,
                x.ControlStandbyEnergyDensityKwhM2Year);
            return new LightingQuickAreaResult(leni,LightingEnergy.AnnualZoneLightingEnergyKwh(leni,x.AreaM2));
        }).ToArray();
        var l=LightingEnergy.BuildingLeniKwhM2Year(res.Select(x=>x.LeniSubKwhM2Year),entries.Select(x=>x.AreaM2),total);
        return new(res,l,LightingEnergy.BuildingLightingEnergyKwh(l,total));
    }
    public static LightingMeasuredResult RunMeasuredMethod(IEnumerable<double> meteredTimeStepEnergiesKwh,double timeStepHours,
        double usefulFloorAreaM2,bool lightingOnlyMeteringConfirmed=false)
    {
        if(!lightingOnlyMeteringConfirmed)throw new ArgumentException("Requires verified lighting-only metering");
        var values=Values(meteredTimeStepEnergiesKwh,nameof(meteredTimeStepEnergiesKwh));
        if(values.Length==0)throw new ArgumentException("Measured series must not be empty");
        var measured=LightingMeasurement.MeasuredLightingEnergyKwh(values);
        var annual=LightingMeasurement.AnnualMeasuredLightingEnergyKwh(values,timeStepHours);
        return new(measured,annual,LightingEnergy.LeniKwhM2Year(annual,usefulFloorAreaM2));
    }
    public static LightingOccupancyAssessment AssessOccupancyFactor(double absenceFactor,string controlSystem,
        bool centrallySwitchedOnWithOtherAreas=false,bool luminairesSameRoom=true,bool controlConditionsSatisfied=true,
        string roomCategory="other",double switchedLightingAreaM2=0)
    {
        var fa=Fraction(absenceFactor,nameof(absenceFactor));var foc=LightingTables.AnnexEControlFactor(controlSystem);
        if(roomCategory is not ("assembly" or "other"))throw new ArgumentException("roomCategory must be assembly or other");
        var a=Nonnegative(switchedLightingAreaM2,nameof(switchedLightingAreaM2));
        string? reason=null;
        if(centrallySwitchedOnWithOtherAreas)reason="central_switch_on_forces_Fo_1";
        else if(roomCategory=="other"&&a>30)reason="other_room_switched_area_over_30m2_forces_Fo_1";
        else if(roomCategory=="other"&&!luminairesSameRoom)reason="other_room_luminaires_not_all_same_room_forces_Fo_1";
        else if(!controlConditionsSatisfied)reason="control_timing_or_dimming_conditions_not_satisfied_forces_Fo_1";
        return reason is null ? new(fa,foc,LightingControl.OccupancyFactorAnnexE(fa,foc),false,"annex_e_reduced_factor_equation_E1")
            : new(fa,foc,1.0,true,reason);
    }
    public static LightingConstantLumenAssessment AssessConstantLumenOutputSystem(double minimumInputPowerW,double maximumInputPowerW,
        double maintenanceFactor,bool maintenanceFactorUsesCloLlmf=false)
    {
        if(!maintenanceFactorUsesCloLlmf)throw new ArgumentException("Annex G.3 requires MF based on CLO LLMF");
        var llmf=LightingControl.CloLlmfFromInputPowers(minimumInputPowerW,maximumInputPowerW);
        var mf=Fraction(maintenanceFactor,nameof(maintenanceFactor));
        return new(minimumInputPowerW,maximumInputPowerW,llmf,mf,true,LightingControl.ConstantIlluminanceFactorSimplified(mf),"G.3 -> G.2");
    }
    public static LightingStandbyAssessment AssessStandbySystem(IEnumerable<double> emergencyLuminaireChargingPowersW,
        IEnumerable<double> luminaireControlStandbyPowersW,double timeStepHoursH,double emergencyTestHoursH,
        double annualHoursH,double annualEmergencyTestHoursH,bool includesRemoteControlsNotSuppliedThroughLuminaires=false,
        bool usesCentralBatteryEmergencySystem=false)
    {
        if(includesRemoteControlsNotSuppliedThroughLuminaires||usesCentralBatteryEmergencySystem)
            throw new ArgumentException("Excluded Annex H standalone controls / central-battery system");
        var pem=LightingStandby.AnnexHEmergencyStandbyPowerW(emergencyLuminaireChargingPowersW);
        var ppc=LightingStandby.AnnexHControlStandbyPowerW(luminaireControlStandbyPowersW);
        var step=LightingStandby.AnnexHEmergencyChargingHours(timeStepHoursH,emergencyTestHoursH);
        var annual=LightingStandby.AnnexHEmergencyChargingHours(annualHoursH,annualEmergencyTestHoursH);
        return new(pem,ppc,step,annual,LightingStandby.AnnexHStandbyEnergyKwh(ppc,timeStepHoursH,pem,step),
            LightingStandby.AnnexHAnnualStandbyEnergyKwh(ppc,annualHoursH,pem,annual),"H.1 -> H.2 -> Note 3 -> H.3 -> H.4");
    }
    public static ExistingBuildingLoadAssessment AssessExistingBuildingConnectedLoadW(IEnumerable<double> knownLuminaireInputPowersW,
        IEnumerable<double> directMainsLampRatedPowersW,IEnumerable<int> directMainsLampCounts,
        IEnumerable<double> ballastedLampRatedPowersW,IEnumerable<int> ballastedLampCounts,bool useAnnexBStandbyDefaults=false)
    {
        var known=Values(knownLuminaireInputPowersW,nameof(knownLuminaireInputPowersW));
        var dp=Values(directMainsLampRatedPowersW,nameof(directMainsLampRatedPowersW));
        var dn=directMainsLampCounts.ToArray();var bp=Values(ballastedLampRatedPowersW,nameof(ballastedLampRatedPowersW));
        var bn=ballastedLampCounts.ToArray();SameLength(dp,dn);SameLength(bp,bn);
        var k=LightingInstalledPower.ExistingBuildingInstalledPowerW(known);
        var d=dp.Select((x,i)=>LightingInstalledPower.DirectMainsLuminairePowerW(x,dn[i])).Sum();
        var b=bp.Select((x,i)=>LightingInstalledPower.BallastedLuminairePowerW(x,bn[i])).Sum();
        return new(k,d,b,k+d+b,useAnnexBStandbyDefaults,
            useAnnexBStandbyDefaults?LightingTables.AnnexBStandbyEnergyDensityKwhM2Year("emergency_battery_charging"):null,
            useAnnexBStandbyDefaults?LightingTables.AnnexBStandbyEnergyDensityKwhM2Year("automatic_lighting_controls"):null);
    }
    public static TertiaryConnectedLoadAssessment EstimateTertiaryConnectedLoadW(double areaM2,double roomLengthM,double roomWidthM,
        double luminaireHeightAboveWorkplaneM,int upwardFluxFractionPercent,double maintainedTaskIlluminanceLx,
        double taskAreaM2,double maintenanceFactor,double lightSourceEfficiencyFactor,
        double? powerDensityPerLuxWLm=null,double? surroundingIlluminanceLx=null)
    {
        var area=Positive(areaM2,nameof(areaM2));var k=LightingInstalledPower.RoomIndex(roomLengthM,roomWidthM,luminaireHeightAboveWorkplaneM);
        if(k<0.6)throw new ArgumentOutOfRangeException(nameof(roomLengthM),"Annex C Table C.1 requires k >= 0.6");
        var pj=powerDensityPerLuxWLm.HasValue?Nonnegative(powerDensityPerLuxWLm.Value,nameof(powerDensityPerLuxWLm)):
            LightingTables.AnnexCPowerDensityPerLuxWLm(k,upwardFluxFractionPercent);
        var es=surroundingIlluminanceLx.HasValue?Nonnegative(surroundingIlluminanceLx.Value,nameof(surroundingIlluminanceLx)):
            LightingTables.AnnexCSurroundingIlluminanceLx(maintainedTaskIlluminanceLx);
        var mf=LightingInstalledPower.MaintenanceFactorMultiplier(maintenanceFactor);
        var ca=LightingInstalledPower.TaskSurroundingAreaFactor(area,taskAreaM2,maintainedTaskIlluminanceLx,es);
        var density=LightingInstalledPower.LightingPowerDensityWM2(pj,maintainedTaskIlluminanceLx,mf,ca,lightSourceEfficiencyFactor);
        return new(k,pj,es,mf,ca,density,LightingInstalledPower.InstalledPowerFromDensityW(area,density));
    }
}
