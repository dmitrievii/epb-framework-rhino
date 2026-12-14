using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

/// <summary>EN 15193-1 Annex F equations (simplified daylight method). No implicit F.9 raytracing.</summary>
public static class AnnexFEquations
{
    private static double Rad(double degrees) => degrees*Math.PI/180.0;
    private static double Deg(double radians) => radians*180.0/Math.PI;
    public static double MaximumVerticalDaylightDepthM(double windowHeadHeightM,double taskPlaneHeightM)
    {
        var h=Positive(windowHeadHeightM,nameof(windowHeadHeightM));var t=Nonnegative(taskPlaneHeightM,nameof(taskPlaneHeightM));
        if(h<=t)throw new ArgumentException("Window head must exceed task plane");return 2.5*(h-t);
    }
    public static double DaylightAreaM2(double daylightDepthM,double daylightWidthM)
        => Nonnegative(daylightDepthM,nameof(daylightDepthM))*Nonnegative(daylightWidthM,nameof(daylightWidthM));
    public static bool RooflightDaylightReachCriterion(double distanceToRooflightEdgeM,double roomHeightM,double taskPlaneHeightM)
    {
        var d=Nonnegative(distanceToRooflightEdgeM,nameof(distanceToRooflightEdgeM));var h=Positive(roomHeightM,nameof(roomHeightM));
        var t=Nonnegative(taskPlaneHeightM,nameof(taskPlaneHeightM));if(h<=t)throw new ArgumentException("Room height must exceed task plane");
        return d<=h-t;
    }
    public static double AnnexFTransparencyIndex(double grossOpeningAreaM2,double daylightAreaM2Value)
        => Nonnegative(grossOpeningAreaM2,nameof(grossOpeningAreaM2))/Positive(daylightAreaM2Value,nameof(daylightAreaM2Value));
    public static double AnnexFRoomDepthIndex(double daylightDepthM,double windowHeadHeightM,double taskPlaneHeightM)
        => LightingControl.RoomDepthIndex(daylightDepthM,windowHeadHeightM,taskPlaneHeightM);
    public static double CombinedObstructionIndex(double linearObstructionFactor,double horizontalOverhangFactor,
        double verticalOverhangFactor,double courtyardAtriumFactor,double doubleSkinFacadeFactor)
        => Fraction(linearObstructionFactor,nameof(linearObstructionFactor))*Fraction(horizontalOverhangFactor,nameof(horizontalOverhangFactor))
          *Fraction(verticalOverhangFactor,nameof(verticalOverhangFactor))*Finite(courtyardAtriumFactor,nameof(courtyardAtriumFactor))
          *Fraction(doubleSkinFacadeFactor,nameof(doubleSkinFacadeFactor));
    public static double LinearObstructionFactor(double obstructionAngleDeg)
    {
        var a=Angle(obstructionAngleDeg,nameof(obstructionAngleDeg),0,90);
        return a<60?Math.Cos(Rad(1.5*a)):0.0;
    }
    public static double HorizontalOverhangFactor(double overhangAngleDeg)
    {
        var a=Angle(overhangAngleDeg,nameof(overhangAngleDeg),0,90);
        return a<67.5?Math.Cos(Rad(1.33*a)):0.0;
    }
    public static double VerticalOverhangFactor(double overhangAngleDeg)
        => 1.0-Angle(overhangAngleDeg,nameof(overhangAngleDeg),0,180)/300.0;
    public static double WellIndex(double courtyardHeightM,double courtyardDepthM,double courtyardWidthM)
    {
        var h=Nonnegative(courtyardHeightM,nameof(courtyardHeightM));var a=Positive(courtyardDepthM,nameof(courtyardDepthM));
        var b=Positive(courtyardWidthM,nameof(courtyardWidthM));return h*(a+b)/(2*a*b);
    }
    public static double CourtyardAtriumObstructionFactor(double wellIndexValue,string kind,double? atriumTransmittance=null,
        double? frameFactor=null,double? dirtFactor=null,double? nonverticalIncidenceFactor=null)
    {
        var wi=Nonnegative(wellIndexValue,nameof(wellIndexValue));
        if(kind!="courtyard" && kind!="atrium")throw new ArgumentException("kind must be courtyard or atrium",nameof(kind));
        if(wi>1.18)return 0.0;
        var baseValue=1-0.85*wi;
        if(kind=="courtyard")return baseValue;
        if(!atriumTransmittance.HasValue||!frameFactor.HasValue||!dirtFactor.HasValue||!nonverticalIncidenceFactor.HasValue)
            throw new ArgumentException("Atrium requires all optical reduction factors");
        return baseValue*Fraction(atriumTransmittance.Value,nameof(atriumTransmittance))*Fraction(frameFactor.Value,nameof(frameFactor))
            *Fraction(dirtFactor.Value,nameof(dirtFactor))*Fraction(nonverticalIncidenceFactor.Value,nameof(nonverticalIncidenceFactor));
    }
    public static double DoubleSkinFacadeObstructionFactor(double visibleTransmittance,double frameFactor,double dirtFactor,double nonverticalIncidenceFactor)
        => Fraction(visibleTransmittance,nameof(visibleTransmittance))*Fraction(frameFactor,nameof(frameFactor))
          *Fraction(dirtFactor,nameof(dirtFactor))*Fraction(nonverticalIncidenceFactor,nameof(nonverticalIncidenceFactor));
    public static double FrameMullionReductionFactor(double transparentAreaM2,double grossOpeningAreaM2)
    {
        var a=Nonnegative(transparentAreaM2,nameof(transparentAreaM2));var g=Positive(grossOpeningAreaM2,nameof(grossOpeningAreaM2));
        if(a>g)throw new ArgumentOutOfRangeException(nameof(transparentAreaM2));return a/g;
    }
    public static double FacadeDaylightQuotientPercent(double transparencyIndexValue,double roomDepthIndexValue,double obstructionIndexValue)
        => Math.Max(0,(4.13+20*Nonnegative(transparencyIndexValue,nameof(transparencyIndexValue))
          -1.36*Nonnegative(roomDepthIndexValue,nameof(roomDepthIndexValue)))*Nonnegative(obstructionIndexValue,nameof(obstructionIndexValue)));
    public static double WeightedDaylightSupplyFactor(double unshadedTimeFraction,double unshadedSupplyFactor,
        double shadedTimeFraction,double shadedSupplyFactor)
    {
        var tu=Fraction(unshadedTimeFraction,nameof(unshadedTimeFraction));var ts=Fraction(shadedTimeFraction,nameof(shadedTimeFraction));
        if(Math.Abs(tu+ts-1)>1e-9)throw new ArgumentException("Unshaded + shaded time fractions must equal 1");
        return tu*Fraction(unshadedSupplyFactor,nameof(unshadedSupplyFactor))
            +ts*Fraction(shadedSupplyFactor,nameof(shadedSupplyFactor));
    }
    public static double EffectiveUnshadedTransmittance(double visibleTransmittance,double frameFactor,double dirtFactor,double nonverticalIncidenceFactor)
        => DoubleSkinFacadeObstructionFactor(visibleTransmittance,frameFactor,dirtFactor,nonverticalIncidenceFactor);
    public static double RooflightDaylightQuotientUnshadedPercent(double exteriorDaylightQuotientPercent,double visibleTransmittance,
        double frameFactor,double dirtFactor,double nonverticalIncidenceFactor,double totalRooflightOpeningAreaM2,
        double daylightAreaM2Value,double roomUtilizationFactor)
        => Nonnegative(exteriorDaylightQuotientPercent,nameof(exteriorDaylightQuotientPercent))
           *EffectiveUnshadedTransmittance(visibleTransmittance,frameFactor,dirtFactor,nonverticalIncidenceFactor)
           *Nonnegative(totalRooflightOpeningAreaM2,nameof(totalRooflightOpeningAreaM2))
           /Positive(daylightAreaM2Value,nameof(daylightAreaM2Value))*Fraction(roomUtilizationFactor,nameof(roomUtilizationFactor));
    public static double RooflightDaylightQuotientShadedPercent(double exteriorDaylightQuotientPercent,double visibleTransmittance,
        double frameFactor,double dirtFactor,double nonverticalIncidenceFactor,double totalRooflightOpeningAreaM2,
        double daylightAreaM2Value,double roomUtilizationFactor)
        => RooflightDaylightQuotientUnshadedPercent(exteriorDaylightQuotientPercent,visibleTransmittance,frameFactor,
           dirtFactor,nonverticalIncidenceFactor,totalRooflightOpeningAreaM2,daylightAreaM2Value,roomUtilizationFactor);
    public static double ExteriorDaylightQuotientPercent(double roofSurfaceIlluminanceLx,double horizontalExteriorIlluminanceLx)
        => 100*Nonnegative(roofSurfaceIlluminanceLx,nameof(roofSurfaceIlluminanceLx))/Positive(horizontalExteriorIlluminanceLx,nameof(horizontalExteriorIlluminanceLx));
    public static double WeightedRooflightDaylightSupplyFactor(double unshadedTimeFraction,double unshadedSupplyFactor,
        double shadedTimeFraction,double shadedSupplyFactor)
        => WeightedDaylightSupplyFactor(unshadedTimeFraction,unshadedSupplyFactor,shadedTimeFraction,shadedSupplyFactor);
    public static double MonthlyDaylightPartialOperationFactor(double monthlyDistributionFactor,double daylightSupplyFactor,double daylightControlFactor)
    {
        var p=Nonnegative(monthlyDistributionFactor,nameof(monthlyDistributionFactor))
          *Fraction(daylightSupplyFactor,nameof(daylightSupplyFactor))*Fraction(daylightControlFactor,nameof(daylightControlFactor));
        return p<1?1-p:0;
    }
    public static double MonthlyDaylightHoursH(int daysInMonth,double weekendFactor,double useStartH,double useEndH,
        double beforeSunriseH,double afterSunsetH)
    {
        if(daysInMonth<=0)throw new ArgumentOutOfRangeException(nameof(daysInMonth));var c=Fraction(weekendFactor,nameof(weekendFactor));
        var s=Finite(useStartH,nameof(useStartH));var e=Finite(useEndH,nameof(useEndH));
        if(s<0||e<s||e>24)throw new ArgumentException("Invalid daily use interval");
        var night=Nonnegative(beforeSunriseH,nameof(beforeSunriseH))+Nonnegative(afterSunsetH,nameof(afterSunsetH));
        if(night>e-s+1e-12)throw new ArgumentException("Night hours exceed use hours");
        return daysInMonth*c*(e-s-night);
    }
    public static double MonthlyNightHoursH(int daysInMonth,double weekendFactor,double beforeSunriseH,double afterSunsetH)
    {
        if(daysInMonth<=0)throw new ArgumentOutOfRangeException(nameof(daysInMonth));
        return daysInMonth*Fraction(weekendFactor,nameof(weekendFactor))
            *(Nonnegative(beforeSunriseH,nameof(beforeSunriseH))+Nonnegative(afterSunsetH,nameof(afterSunsetH)));
    }
    public static double UseTimeBeforeSunriseH(double sunriseH,double useStartH)
    {
        var sr=Finite(sunriseH,nameof(sunriseH));var start=Finite(useStartH,nameof(useStartH));return Math.Max(0,sr-start);
    }
    public static double UseTimeAfterSunsetH(double useEndH,double sunsetH)
    {
        var end=Finite(useEndH,nameof(useEndH));var ss=Finite(sunsetH,nameof(sunsetH));return Math.Max(0,end-ss);
    }
    public static double SunriseTimeH(double hourAngleDeg,double equationOfTimeMinutes)
        => 12-Angle(hourAngleDeg,nameof(hourAngleDeg),0,180)/15-Finite(equationOfTimeMinutes,nameof(equationOfTimeMinutes))/60;
    public static double SunsetTimeH(double hourAngleDeg,double equationOfTimeMinutes)
        => 12+Angle(hourAngleDeg,nameof(hourAngleDeg),0,180)/15-Finite(equationOfTimeMinutes,nameof(equationOfTimeMinutes))/60;
    public static double SolarHourAngleDeg(double latitudeDeg,double solarDeclinationDeg,string polarDomainPolicy="raise")
    {
        var lat=Angle(latitudeDeg,nameof(latitudeDeg),-89.999999,89.999999);
        var dec=Angle(solarDeclinationDeg,nameof(solarDeclinationDeg),-89.999999,89.999999);
        if(polarDomainPolicy!="raise"&&polarDomainPolicy!="clip")throw new ArgumentException("Invalid polar-domain policy");
        var arg=-Math.Sin(Rad(lat))*Math.Sin(Rad(dec))/(Math.Cos(Rad(lat))*Math.Cos(Rad(dec)));
        if(arg< -1||arg>1)
        {
            if(polarDomainPolicy=="raise")throw new ArgumentOutOfRangeException(nameof(latitudeDeg),"Polar arccos domain unsupported");
            arg=Math.Clamp(arg,-1,1);
        }
        return Deg(Math.Acos(arg));
    }
    public static double SolarDeclinationDeg(int dayOfYear)
    {
        if(dayOfYear<1||dayOfYear>365)throw new ArgumentOutOfRangeException(nameof(dayOfYear));
        var jp=dayOfYear*360.0/365.0;
        return 0.3948-23.2559*Math.Cos(Rad(jp+9.1))-0.3915*Math.Cos(Rad(2*jp+5.4))-0.1764*Math.Cos(Rad(3*jp+26));
    }
    public static double EquationOfTimeMinutes(int dayOfYear)
    {
        if(dayOfYear<1||dayOfYear>365)throw new ArgumentOutOfRangeException(nameof(dayOfYear));
        var jp=dayOfYear*360.0/365.0;
        return 0.0066+7.3525*Math.Cos(Rad(jp+85.9))+9.9359*Math.Cos(Rad(2*jp+108.9))+0.3387*Math.Cos(Rad(3*jp+105.2));
    }
    public static double AnnualDaylightHoursH(IEnumerable<double> monthlyDaylightHours)
    {
        var v=Values(monthlyDaylightHours,nameof(monthlyDaylightHours));ExactlyTwelve(v);return v.Sum();
    }
    public static double AnnualNightHoursH(IEnumerable<double> monthlyNightHours)
    {
        var v=Values(monthlyNightHours,nameof(monthlyNightHours));ExactlyTwelve(v);return v.Sum();
    }
    public static DaylightZone DaylightZoneFromVerticalFacade(double windowHeadHeightM,double taskPlaneHeightM,double roomDepthM,double daylightWidthM)
    {
        var max=MaximumVerticalDaylightDepthM(windowHeadHeightM,taskPlaneHeightM);
        var room=Nonnegative(roomDepthM,nameof(roomDepthM));var width=Nonnegative(daylightWidthM,nameof(daylightWidthM));
        var selected=room<1.25*max?room:max;
        return new(max,selected,width,DaylightAreaM2(selected,width));
    }
    public static string SelectSlopedRoofModel(double roofSlopeDeg)
        => Angle(roofSlopeDeg,nameof(roofSlopeDeg),0,90)>=75?"vertical_facade":"rooflight_with_geometric_adaptation";
    public static double[] MonthlyDaylightFactors(IEnumerable<double> monthlyDistributionFactors,double daylightSupplyFactor,double daylightControlFactor)
    {
        var v=Values(monthlyDistributionFactors,nameof(monthlyDistributionFactors));ExactlyTwelve(v);
        var scale=Fraction(daylightSupplyFactor,nameof(daylightSupplyFactor))*Fraction(daylightControlFactor,nameof(daylightControlFactor));
        var p=v.Select(x=>x*scale).ToArray();var excess=p.Sum(x=>Math.Max(0,x-1));
        for(int i=0;i<p.Length;i++)p[i]=Math.Min(1,p[i]);
        while(excess>1e-12)
        {
            var active=Enumerable.Range(0,p.Length).Where(i=>p[i]<1-1e-12).ToArray();if(active.Length==0)break;
            var share=excess/active.Length;double used=0;
            foreach(var i in active){var add=Math.Min(share,1-p[i]);p[i]+=add;used+=add;}
            if(used<=1e-15)break;excess-=used;
        }
        return p.Select(x=>Math.Max(0,1-x)).ToArray();
    }
    public static DayNightHours MonthlyDayNightHours(double latitudeDeg,double useStartH,double useEndH,double weekendFactor,string polarDomainPolicy="raise")
    {
        var start=Finite(useStartH,nameof(useStartH));var end=Finite(useEndH,nameof(useEndH));
        if(start<0||end<start||end>24)throw new ArgumentException("Invalid daily use interval");
        var c=Fraction(weekendFactor,nameof(weekendFactor));Angle(latitudeDeg,nameof(latitudeDeg),-89.999999,89.999999);
        var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31};var jdays=new[]{15,46,74,105,135,166,196,227,258,288,319,349};
        var daylight=new double[12];var night=new double[12];var sunrise=new double[12];var sunset=new double[12];
        for(int i=0;i<12;i++)
        {
            var omega=SolarHourAngleDeg(latitudeDeg,SolarDeclinationDeg(jdays[i]),polarDomainPolicy);
            sunrise[i]=SunriseTimeH(omega,EquationOfTimeMinutes(jdays[i]));sunset[i]=SunsetTimeH(omega,EquationOfTimeMinutes(jdays[i]));
            var bs=Math.Min(UseTimeBeforeSunriseH(sunrise[i],start),end-start);
            var aS=Math.Min(UseTimeAfterSunsetH(end,sunset[i]),Math.Max(0,end-start-bs));
            daylight[i]=MonthlyDaylightHoursH(days[i],c,start,end,bs,aS);
            night[i]=MonthlyNightHoursH(days[i],c,bs,aS);
        }
        return new(daylight,night,daylight.Sum(),night.Sum(),sunrise,sunset,polarDomainPolicy);
    }
}
public sealed record DaylightZone(double MaximumDaylightDepthM,double DaylightDepthM,double DaylightWidthM,double DaylightAreaM2);
public sealed record DayNightHours(double[] MonthlyDaylightH,double[] MonthlyNightH,double AnnualDaylightH,double AnnualNightH,
    double[] SunriseH,double[] SunsetH,string PolarDomainPolicy);
