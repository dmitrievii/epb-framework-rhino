using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

/// <summary>Direct port of EN 15193-1 Clauses 6.4 and 6.5 scalar and sum equations.</summary>
public static class LightingEnergy
{
    // Equation (9)
    public static double TotalLightingEnergyKwh(double lightingOperationEnergyKwh, double standbyEnergyKwh)
        => Nonnegative(lightingOperationEnergyKwh,nameof(lightingOperationEnergyKwh)) + Nonnegative(standbyEnergyKwh,nameof(standbyEnergyKwh));
    // Equation (10): source sums over equally aligned area lists, for one explicit calculation interval.
    public static double LightingOperationEnergyKwh(IEnumerable<double> installedPowersW, IEnumerable<double> constantLightFactors,
        IEnumerable<double> occupancyFactors, IEnumerable<double> daylightHours, IEnumerable<double> daylightFactors, IEnumerable<double> nightHours)
    {
        var p=Values(installedPowersW,nameof(installedPowersW)); var fc=Values(constantLightFactors,nameof(constantLightFactors));
        var fo=Values(occupancyFactors,nameof(occupancyFactors)); var td=Values(daylightHours,nameof(daylightHours));
        var fd=Values(daylightFactors,nameof(daylightFactors)); var tn=Values(nightHours,nameof(nightHours));
        SameLength(p,fc,fo,td,fd,tn);
        foreach(var x in fc.Concat(fo).Concat(fd)) if(x > 1) throw new ArgumentOutOfRangeException("partial operation factor");
        double result=0;
        for(int i=0;i<p.Length;i++) result+=p[i]*fc[i]*fo[i]*(td[i]*fd[i]+tn[i]);
        return result/1000.0;
    }
    // Equation (12), identical to upstream's annualization of an explicitly represented time slice.
    // For a complete 8760-hour series DO NOT use this factor per hourly entry: aggregate hours directly.
    public static double AnnualLightingEnergyKwh(IEnumerable<double> timeStepEnergiesKwh, double timeStepHours)
        => 8760.0/Positive(timeStepHours,nameof(timeStepHours))*Values(timeStepEnergiesKwh,nameof(timeStepEnergiesKwh)).Sum();
    public static double AggregateChronologicalHourlyEnergyKwh(IEnumerable<double> sequentialHourlyKwh)
        => Values(sequentialHourlyKwh,nameof(sequentialHourlyKwh)).Sum();
    // Equation (13)
    public static double LeniKwhM2Year(double annualLightingEnergyKwh, double usefulFloorAreaM2)
        => Nonnegative(annualLightingEnergyKwh,nameof(annualLightingEnergyKwh))/Positive(usefulFloorAreaM2,nameof(usefulFloorAreaM2));
    // Equation (30)
    public static double QuickLeniSubareaKwhM2Year(double constantLightFactor, double lightingPowerDensityWM2,
        double occupancyFactor, double daylightHours, double daylightFactor, double nightHours,
        double emergencyStandbyEnergyDensityKwhM2Year, double controlStandbyEnergyDensityKwhM2Year)
        => Fraction(constantLightFactor,nameof(constantLightFactor))*Nonnegative(lightingPowerDensityWM2,nameof(lightingPowerDensityWM2))/1000.0
          *Fraction(occupancyFactor,nameof(occupancyFactor))*(Nonnegative(daylightHours,nameof(daylightHours))*Fraction(daylightFactor,nameof(daylightFactor))
          +Nonnegative(nightHours,nameof(nightHours)))+Nonnegative(emergencyStandbyEnergyDensityKwhM2Year,nameof(emergencyStandbyEnergyDensityKwhM2Year))
          +Nonnegative(controlStandbyEnergyDensityKwhM2Year,nameof(controlStandbyEnergyDensityKwhM2Year));
    // Equation (31)
    public static double AnnualZoneLightingEnergyKwh(double leniSubKwhM2Year, double areaM2)
        => Nonnegative(leniSubKwhM2Year,nameof(leniSubKwhM2Year))*Nonnegative(areaM2,nameof(areaM2));
    // Equation (32)
    public static double BuildingLeniKwhM2Year(IEnumerable<double> leniSubValuesKwhM2Year, IEnumerable<double> areaValuesM2, double totalUsefulFloorAreaM2)
    {
        var l=Values(leniSubValuesKwhM2Year,nameof(leniSubValuesKwhM2Year)); var a=Values(areaValuesM2,nameof(areaValuesM2));
        SameLength(l,a);double sum=0; for(int i=0;i<l.Length;i++)sum+=l[i]*a[i];
        return sum/Positive(totalUsefulFloorAreaM2,nameof(totalUsefulFloorAreaM2));
    }
    // Equation (33)
    public static double BuildingLightingEnergyKwh(double buildingLeniKwhM2Year, double totalUsefulFloorAreaM2)
        => Nonnegative(buildingLeniKwhM2Year,nameof(buildingLeniKwhM2Year))*Nonnegative(totalUsefulFloorAreaM2,nameof(totalUsefulFloorAreaM2));
}

/// <summary>Source equations for occupancy, daylight control and constant illuminance.</summary>
public static class LightingControl
{
    // Equations (4)-(6): preserve source's three piecewise expressions and domain guards.
    public static double OccupancyFactorLowAbsence(double absenceFactor, double controlFactor)
    {
        var fa=Fraction(absenceFactor,nameof(absenceFactor));var f=Fraction(controlFactor,nameof(controlFactor));
        if(fa>=0.2)throw new ArgumentOutOfRangeException(nameof(absenceFactor));
        return 1.0-(1.0-f)*fa/0.2;
    }
    public static double OccupancyFactorMidAbsence(double absenceFactor, double controlFactor)
    {
        var fa=Fraction(absenceFactor,nameof(absenceFactor));var f=Fraction(controlFactor,nameof(controlFactor));
        if(fa<0.2 || fa>=0.9)throw new ArgumentOutOfRangeException(nameof(absenceFactor));
        return f+0.2-fa;
    }
    public static double OccupancyFactorHighAbsence(double absenceFactor, double controlFactor)
    {
        var fa=Fraction(absenceFactor,nameof(absenceFactor));var f=Fraction(controlFactor,nameof(controlFactor));
        if(fa<0.9)throw new ArgumentOutOfRangeException(nameof(absenceFactor));
        return (7.0-10.0*f)*(fa-1.0);
    }
    // Annex E.1: the source specifies MIN of three branches (not simply whichever interval contains F_A).
    public static double OccupancyFactorAnnexE(double absenceFactor, double controlFactor)
    {
        var fa=Fraction(absenceFactor,nameof(absenceFactor)); var f=Fraction(controlFactor,nameof(controlFactor));
        return Math.Min(1-(1-f)*fa/0.2,Math.Min(f+0.2-fa,(7-10*f)*(fa-1)));
    }
    // Equation (7)
    public static double DaylightPartialOperationFactor(double daylightSupplyFactor,double daylightControlFactor)
        => 1.0-Fraction(daylightSupplyFactor,nameof(daylightSupplyFactor))*Fraction(daylightControlFactor,nameof(daylightControlFactor));
    // Equation (8)
    public static double ConstantIlluminanceFactor(double controlEfficiencyFactor,double maintenanceFactor)
        => 1.0-0.5*Fraction(controlEfficiencyFactor,nameof(controlEfficiencyFactor))*(1-Fraction(maintenanceFactor,nameof(maintenanceFactor)));
    // Equation G.1 (controlled) reuses Equation (8)
    public static double ConstantIlluminanceFactorControlled(double controlEfficiencyFactor,double maintenanceFactor)
        => ConstantIlluminanceFactor(controlEfficiencyFactor,maintenanceFactor);
    // Equation G.2
    public static double ConstantIlluminanceFactorSimplified(double maintenanceFactor)
        => (1.0+Fraction(maintenanceFactor,nameof(maintenanceFactor)))/2.0;
    // Equation G.3
    public static double CloLlmfFromInputPowers(double minimumInputPowerW,double maximumInputPowerW)
    {
        var lo=Nonnegative(minimumInputPowerW,nameof(minimumInputPowerW));var hi=Positive(maximumInputPowerW,nameof(maximumInputPowerW));
        if(lo>hi)throw new ArgumentException("Minimum input power exceeds maximum");
        return lo/hi;
    }
    public static double QuickDaylightSupplyFactorOrientation1(double unshadedDaylightSupplyFactor)
        => 0.65*Fraction(unshadedDaylightSupplyFactor,nameof(unshadedDaylightSupplyFactor))+0.07;
    public static double QuickDaylightSupplyFactorOrientation2(double unshadedDaylightSupplyFactor)
        => 0.65*Fraction(unshadedDaylightSupplyFactor,nameof(unshadedDaylightSupplyFactor))+0.25;
    public static double QuickDaylightPartialOperationFactor(double daylightSupplyFactor)
        => 1-0.52*Fraction(daylightSupplyFactor,nameof(daylightSupplyFactor));
    public static double QuickVerticalDaylightQuotientPercent(double transparencyIndexValue,double roomDepthIndexValue)
        => 0.34*(4.13+20*Nonnegative(transparencyIndexValue,nameof(transparencyIndexValue))-1.36*Nonnegative(roomDepthIndexValue,nameof(roomDepthIndexValue)));
    public static double TransparencyIndex(double grossOpeningAreaM2,double daylightAreaM2)
        => Nonnegative(grossOpeningAreaM2,nameof(grossOpeningAreaM2))/Positive(daylightAreaM2,nameof(daylightAreaM2));
    public static double RoomDepthIndex(double daylightDepthM,double windowHeadHeightM,double taskPlaneHeightM)
    {
        var d=Nonnegative(daylightDepthM,nameof(daylightDepthM));var h=Nonnegative(windowHeadHeightM,nameof(windowHeadHeightM));
        var t=Nonnegative(taskPlaneHeightM,nameof(taskPlaneHeightM));if(h<=t)throw new ArgumentException("Window head must exceed task plane");return d/(h-t);
    }
    public static double QuickRooflightDaylightQuotientPercent(IEnumerable<double> grossRooflightOpeningAreasM2,double daylightAreaM2,
        double visibleTransmittance,double roomUtilizationFactor)
        => 0.54*Fraction(visibleTransmittance,nameof(visibleTransmittance))*Values(grossRooflightOpeningAreasM2,nameof(grossRooflightOpeningAreasM2)).Sum()
        /Positive(daylightAreaM2,nameof(daylightAreaM2))*Fraction(roomUtilizationFactor,nameof(roomUtilizationFactor));
}
