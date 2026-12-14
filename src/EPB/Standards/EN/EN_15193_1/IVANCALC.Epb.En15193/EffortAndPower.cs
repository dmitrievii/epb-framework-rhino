using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

/// <summary>EN 15193-1 Clause 6.5 effort and installed power functions, plus Annexes C/D.</summary>
public static class LightingEffort
{
    // Eq. 14: used-to-reference effort.
    public static double LightingSystemEffortRatio(double usedLightingEnergyKwh,double referenceNeededEnergyKwh)
        => Nonnegative(usedLightingEnergyKwh,nameof(usedLightingEnergyKwh))/Positive(referenceNeededEnergyKwh,nameof(referenceNeededEnergyKwh));
    // Eq. 15
    public static double CombinedLightingEffortRatio(double constantLightEffort,double occupancyEffort,double daylightEffort,double electricSystemEffort)
        => Nonnegative(constantLightEffort,nameof(constantLightEffort))*Nonnegative(occupancyEffort,nameof(occupancyEffort))
           *Nonnegative(daylightEffort,nameof(daylightEffort))*Nonnegative(electricSystemEffort,nameof(electricSystemEffort));
    // Eq. 16
    public static double ConstantLightEffortRatio(double controlEfficiencyFactor,double maintenanceFactor)
    {
        var f=Fraction(controlEfficiencyFactor,nameof(controlEfficiencyFactor));var mf=Fraction(maintenanceFactor,nameof(maintenanceFactor));
        return (1-0.5*f*(1-mf))/(1-0.5*(1-mf));
    }
    // Eq. 17
    public static double OccupancyEffortRatio(double occupancyFactor,double absenceFactor)
    {
        var fo=Fraction(occupancyFactor,nameof(occupancyFactor));var fa=Fraction(absenceFactor,nameof(absenceFactor));
        if(fa>=1)throw new ArgumentOutOfRangeException(nameof(absenceFactor));return fo/(1-fa);
    }
    // Eq. 18
    public static double DaylightEffortRatio(double daylightAreaM2,double nonDaylightAreaM2,double daylightTimeHours,
        double nightTimeHours,double daylightSupplyFactor,double daylightControlFactor)
    {
        var ad=Nonnegative(daylightAreaM2,nameof(daylightAreaM2));var and=Nonnegative(nonDaylightAreaM2,nameof(nonDaylightAreaM2));
        var td=Nonnegative(daylightTimeHours,nameof(daylightTimeHours));var tn=Nonnegative(nightTimeHours,nameof(nightTimeHours));
        var fds=Fraction(daylightSupplyFactor,nameof(daylightSupplyFactor));var fdc=Fraction(daylightControlFactor,nameof(daylightControlFactor));
        var num=ad*(td*(1-fds*fdc)+tn)+and*(td+tn);
        var den=ad*(td*(1-fds)+tn)+and*(td+tn);
        if(den==0)throw new ArgumentException("Equation (18) denominator zero");return num/den;
    }
    // Eq. 19
    public static double ElectricSystemEffortRatio(double installedPowerDensityWM2,double referencePowerDensityWM2)
        => Nonnegative(installedPowerDensityWM2,nameof(installedPowerDensityWM2))/Positive(referencePowerDensityWM2,nameof(referencePowerDensityWM2));
    // Eq. 20
    public static double ElectricSystemEffortProduct(double deliveryEffort,double distributionEffort,double generationEffort)
        => Nonnegative(deliveryEffort,nameof(deliveryEffort))*Nonnegative(distributionEffort,nameof(distributionEffort))*Nonnegative(generationEffort,nameof(generationEffort));
    // Eq. 21
    public static double DeliveryEffortRatio(double referenceUtilizationFactor,double utilizationFactor)
        => Nonnegative(referenceUtilizationFactor,nameof(referenceUtilizationFactor))/Positive(utilizationFactor,nameof(utilizationFactor));
    // Eq. 22
    public static double DistributionEffortRatio(double luminaireOperatingEfficiency)
        => 1.0/Positive(luminaireOperatingEfficiency,nameof(luminaireOperatingEfficiency));
    // Eq. 23
    public static double GenerationEffortRatio(double ballastEfficiencyFactor,double sourceLuminousEfficacyLmW)
        => 140.0*Nonnegative(ballastEfficiencyFactor,nameof(ballastEfficiencyFactor))/Positive(sourceLuminousEfficacyLmW,nameof(sourceLuminousEfficacyLmW));
    // Eq. 34
    public static double QuickElectricSystemEffortRatio(double powerDensityPerLuxWLm,double referenceDirectPowerDensityPerLuxWLm,double equipmentEfficiencyFactor)
        => 1.75*Nonnegative(powerDensityPerLuxWLm,nameof(powerDensityPerLuxWLm))
           /Positive(referenceDirectPowerDensityPerLuxWLm,nameof(referenceDirectPowerDensityPerLuxWLm))
           *Nonnegative(equipmentEfficiencyFactor,nameof(equipmentEfficiencyFactor));
}

public static class LightingInstalledPower
{
    // Eq. 1
    public static double TotalInstalledLightingPowerW(IEnumerable<double> luminaireInputPowersW)
        => Values(luminaireInputPowersW,nameof(luminaireInputPowersW)).Sum();
    // Eq. 24
    public static double InstalledPowerFromDensityW(double areaM2,double powerDensityWM2)
        => Nonnegative(areaM2,nameof(areaM2))*Nonnegative(powerDensityWM2,nameof(powerDensityWM2));
    // Eq. 25
    public static double LightingPowerDensityWM2(double powerDensityPerLuxWLm,double maintainedTaskIlluminanceLx,
        double maintenanceFactorMultiplier,double areaCorrectionFactor,double lightSourceEfficiencyFactor)
        => Nonnegative(powerDensityPerLuxWLm,nameof(powerDensityPerLuxWLm))
           *Nonnegative(maintainedTaskIlluminanceLx,nameof(maintainedTaskIlluminanceLx))
           *Nonnegative(maintenanceFactorMultiplier,nameof(maintenanceFactorMultiplier))
           *Nonnegative(areaCorrectionFactor,nameof(areaCorrectionFactor))
           *Nonnegative(lightSourceEfficiencyFactor,nameof(lightSourceEfficiencyFactor));
    // Eq. 26
    public static double RoomIndex(double roomLengthM,double roomWidthM,double luminaireHeightAboveWorkplaneM)
    {
        var l=Positive(roomLengthM,nameof(roomLengthM));var w=Positive(roomWidthM,nameof(roomWidthM));
        var h=Positive(luminaireHeightAboveWorkplaneM,nameof(luminaireHeightAboveWorkplaneM));return l*w/(h*(l+w));
    }
    // Eq. 27
    public static double MaintenanceFactorMultiplier(double maintenanceFactor)
        => 0.8/Positive(maintenanceFactor,nameof(maintenanceFactor));
    // Eq. 28
    public static double TaskSurroundingAreaFactor(double roomAreaM2,double taskAreaM2,double maintainedTaskIlluminanceLx,double surroundingIlluminanceLx)
    {
        var a=Positive(roomAreaM2,nameof(roomAreaM2));var t=Nonnegative(taskAreaM2,nameof(taskAreaM2));
        if(t>a)throw new ArgumentOutOfRangeException(nameof(taskAreaM2));
        var lx=Positive(maintainedTaskIlluminanceLx,nameof(maintainedTaskIlluminanceLx));var s=Nonnegative(surroundingIlluminanceLx,nameof(surroundingIlluminanceLx));
        return (t*lx+(a-t)*s)/(lx*a);
    }
    // Annex D
    public static double ExistingBuildingInstalledPowerW(IEnumerable<double> luminaireInputPowersW)
        => TotalInstalledLightingPowerW(luminaireInputPowersW);
    public static double DirectMainsLuminairePowerW(double lampRatedPowerW,int lampsPerLuminaire)
    {
        if(lampsPerLuminaire<0)throw new ArgumentOutOfRangeException(nameof(lampsPerLuminaire));
        return Nonnegative(lampRatedPowerW,nameof(lampRatedPowerW))*lampsPerLuminaire;
    }
    public static double BallastedLuminairePowerW(double lampRatedPowerW,int lampsPerLuminaire)
        => 1.2*DirectMainsLuminairePowerW(lampRatedPowerW,lampsPerLuminaire);
    public static double ResidentialConnectedLoadW(IEnumerable<double> lampPowerRatingsW)
        => Values(lampPowerRatingsW,nameof(lampPowerRatingsW)).Sum();
}

public static class LightingMeasurement
{
    public static double MeasuredLightingEnergyKwh(IEnumerable<double> meteredTimeStepEnergiesKwh)
        => Values(meteredTimeStepEnergiesKwh,nameof(meteredTimeStepEnergiesKwh)).Sum();
    public static double AnnualMeasuredLightingEnergyKwh(IEnumerable<double> meteredTimeStepEnergiesKwh,double timeStepHours)
        => LightingEnergy.AnnualLightingEnergyKwh(meteredTimeStepEnergiesKwh,timeStepHours);
}
