namespace IVANCALC.Epb.Iso52016Part3;

/// <summary>Resolved ISO 52016-3 control-mode tuple. A1:2025 makes LN/LL the authoritative DAYL identifiers.</summary>
public sealed record Iso52016Part3ControlModes(
    string DayMode,string HcMode,string TintMode,string RadMode,string OccupancyMode,string GlareMode,string DaylightMode,string HeatFlowMode)
{
    public void Validate()
    {
        One(DayMode,"DAY",new[]{"DA","NI"}); One(HcMode,"HC",new[]{"HE","NE","CO"}); One(TintMode,"TINT",new[]{"TN","TH","TV"});
        One(RadMode,"RAD",new[]{"RL","RH","RX"}); One(OccupancyMode,"OCC",new[]{"OCC-AW","OCC-SLP","UNOCC"});
        One(GlareMode,"GLARE",new[]{"GN","GY","GX"}); One(DaylightMode,"DAYL",new[]{"LN","LL","LX"}); One(HeatFlowMode,"HFLOW",new[]{"HFLOUT","HFLIN"});
    }
    private static void One(string value,string name,IReadOnlyCollection<string> allowed){if(!allowed.Contains(value,StringComparer.Ordinal))throw new ArgumentOutOfRangeException(name,value,$"Unsupported {name} mode.");}
}

/// <summary>
/// External/control-source context for one hour. AUTO is permitted for DAY/RAD/GLARE/DAYL when the associated raw sensor value is supplied.
/// TINT is deliberately not supplied here: A1 Table 26 MM1 requires the calculated operative temperature from the previous time interval.
/// HFLOW is derived from the current provisional ISO 52016-1 solution.
/// </summary>
public sealed record Iso52016Part3HourlyControlSignal(
    string DayMode,string HcMode,string RadMode,string OccupancyMode,string GlareMode,string DaylightMode,
    double? SolarHeightDegrees=null,double? IncidentSolarIrradianceWattsPerSquareMetre=null,double? ExternalIlluminanceLux=null,double? InternalDeskIlluminanceLux=null)
{
    public void Validate()
    {
        OneOrAuto(DayMode,"DAY",new[]{"DA","NI"});if(!new[]{"HE","NE","CO"}.Contains(HcMode,StringComparer.Ordinal))throw new ArgumentOutOfRangeException(nameof(HcMode),HcMode,"HC mode must be materialized from the completed previous-24h context before the hourly solve.");OneOrAuto(RadMode,"RAD",new[]{"RL","RH","RX"});
        if(!new[]{"OCC-AW","OCC-SLP","UNOCC"}.Contains(OccupancyMode,StringComparer.Ordinal))throw new ArgumentOutOfRangeException(nameof(OccupancyMode));
        OneOrAuto(GlareMode,"GLARE",new[]{"GN","GY","GX"});OneOrAuto(DaylightMode,"DAYL",new[]{"LN","LL","LX"});
        if(DayMode=="AUTO"&&SolarHeightDegrees is null&&IncidentSolarIrradianceWattsPerSquareMetre is null)throw new InvalidOperationException("DAY=AUTO requires solar height or incident irradiance.");
        if(RadMode=="AUTO"&&ExternalIlluminanceLux is null&&IncidentSolarIrradianceWattsPerSquareMetre is null)throw new InvalidOperationException("RAD=AUTO requires external illuminance or incident irradiance.");
        if(GlareMode=="AUTO"&&ExternalIlluminanceLux is null&&IncidentSolarIrradianceWattsPerSquareMetre is null)throw new InvalidOperationException("GLARE=AUTO requires external illuminance or incident irradiance.");
        if(DaylightMode=="AUTO"&&InternalDeskIlluminanceLux is null)throw new InvalidOperationException("DAYL=AUTO requires calculated internal desk illuminance; no product/daylight model is silently invented.");
        NonNeg(IncidentSolarIrradianceWattsPerSquareMetre,nameof(IncidentSolarIrradianceWattsPerSquareMetre));NonNeg(ExternalIlluminanceLux,nameof(ExternalIlluminanceLux));NonNeg(InternalDeskIlluminanceLux,nameof(InternalDeskIlluminanceLux));
        if(SolarHeightDegrees is { } sh&&!double.IsFinite(sh))throw new ArgumentOutOfRangeException(nameof(SolarHeightDegrees));
    }
    private static void OneOrAuto(string value,string name,IReadOnlyCollection<string> allowed){if(value!="AUTO"&&!allowed.Contains(value,StringComparer.Ordinal))throw new ArgumentOutOfRangeException(name,value,$"Unsupported {name} mode.");}
    private static void NonNeg(double? x,string n){if(x is { } v&&(v<0||!double.IsFinite(v)))throw new ArgumentOutOfRangeException(n);}
}

public enum Iso52016Part3HcAutomaticMethod { PreviousCompleted24hNeedsAndOperativeTemperatureAM1, PreviousCompleted24hOutdoorTemperatureAM2 }
public sealed record Iso52016Part3AutomaticControlSignalInput(
    double? SolarHeightDegrees,double IncidentSolarIrradianceWattsPerSquareMetre,bool OccupiedAwake,bool OccupiedSleeping,bool FixedAbsence,
    Iso52016Part3HcAutomaticMethod HcMethod=Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,
    double? PreviousCompleted24hHeatingNeedKilowattHours=null,double? PreviousCompleted24hCoolingNeedKilowattHours=null,double? PreviousCompleted24hMeanOperativeTemperatureCelsius=null,double? PreviousCompleted24hMeanOutdoorTemperatureCelsius=null,
    double? InternalDeskIlluminanceLux=null,double LuminousEfficacyLumensPerWatt=115);

/// <summary>Materializes the external parts of DAY/HC/RAD/OCC/GLARE/DAYL from climate/use/history data. TINT and HFLOW remain solver-coupled.</summary>
public static class Iso52016Part3AutomaticControlSignalMaterializer
{
    public static Iso52016Part3HourlyControlSignal Materialize(Iso52016Part3AutomaticControlSignalInput input)
    {
        if(input.IncidentSolarIrradianceWattsPerSquareMetre<0||!double.IsFinite(input.IncidentSolarIrradianceWattsPerSquareMetre))throw new ArgumentOutOfRangeException(nameof(input));
        var day=input.SolarHeightDegrees is { } sh?Iso52016Part3ModeDerivation.DayFromSolarHeight(sh):Iso52016Part3ModeDerivation.DayFromIrradiance(input.IncidentSolarIrradianceWattsPerSquareMetre);
        string hc;
        if(input.HcMethod==Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1)
        {
            if(input.PreviousCompleted24hHeatingNeedKilowattHours is null||input.PreviousCompleted24hCoolingNeedKilowattHours is null||input.PreviousCompleted24hMeanOperativeTemperatureCelsius is null)throw new InvalidOperationException("HC AM1 materialization requires previous completed 24 h heating need, cooling need and mean operative temperature.");
            hc=Iso52016Part3ModeDerivation.HcFromPreviousDayNeeds(input.PreviousCompleted24hHeatingNeedKilowattHours.Value,input.PreviousCompleted24hCoolingNeedKilowattHours.Value,input.PreviousCompleted24hMeanOperativeTemperatureCelsius.Value);
        }
        else
        {
            if(input.PreviousCompleted24hMeanOutdoorTemperatureCelsius is null)throw new InvalidOperationException("HC AM2 materialization requires previous completed 24 h mean outdoor temperature.");
            hc=Iso52016Part3ModeDerivation.HcFromPreviousDayOutdoorTemperature(input.PreviousCompleted24hMeanOutdoorTemperatureCelsius.Value);
        }
        var occ=Iso52016Part3ModeDerivation.Occupancy(input.OccupiedAwake,input.OccupiedSleeping,input.FixedAbsence);
        var ext=Iso52016Part3Equations.Formula2ExternalIlluminance(input.IncidentSolarIrradianceWattsPerSquareMetre,input.LuminousEfficacyLumensPerWatt);
        var signal=new Iso52016Part3HourlyControlSignal(day,hc,"AUTO",occ,"AUTO",input.InternalDeskIlluminanceLux is null?"LX":"AUTO",input.SolarHeightDegrees,input.IncidentSolarIrradianceWattsPerSquareMetre,ext,input.InternalDeskIlluminanceLux);
        signal.Validate();return signal;
    }
}

public static class Iso52016Part3ModeDerivation
{
    public static string HcFromPreviousDayNeeds(double heatingNeedKWh,double coolingNeedKWh,double operativeTemperatureC,double lowHeatingC=20,double highCoolingC=23)
    {
        NonNeg(heatingNeedKWh,nameof(heatingNeedKWh)); NonNeg(coolingNeedKWh,nameof(coolingNeedKWh)); Fin(operativeTemperatureC,nameof(operativeTemperatureC)); Ordered(lowHeatingC,highCoolingC);
        var he=heatingNeedKWh>coolingNeedKWh||operativeTemperatureC<lowHeatingC; var co=coolingNeedKWh>heatingNeedKWh||operativeTemperatureC>highCoolingC;
        if(he&&co) throw new InvalidOperationException("Conflicting HC-MODE signals from previous-day needs and operative temperature.");
        return he?"HE":co?"CO":"NE";
    }
    public static string HcFromPreviousDayOutdoorTemperature(double outdoorTemperatureC,double lowHeatingC=12,double highCoolingC=16){Fin(outdoorTemperatureC,nameof(outdoorTemperatureC));Ordered(lowHeatingC,highCoolingC);return outdoorTemperatureC<lowHeatingC?"HE":outdoorTemperatureC>highCoolingC?"CO":"NE";}
    public static string Occupancy(bool occupiedAwake,bool occupiedSleeping=false,bool fixedAbsence=false){if(occupiedAwake&&occupiedSleeping)throw new InvalidOperationException("OCC-AW and OCC-SLP cannot both be active.");if(fixedAbsence)return "UNOCC";return occupiedAwake?"OCC-AW":occupiedSleeping?"OCC-SLP":"UNOCC";}
    public static string Tint(double operativeTemperatureC,double fineToHighC=22,double highToVeryHighC=24){Fin(operativeTemperatureC,nameof(operativeTemperatureC));Ordered(fineToHighC,highToVeryHighC);return operativeTemperatureC<fineToHighC?"TN":operativeTemperatureC<highToVeryHighC?"TH":"TV";}
    public static string Radiation(double value,double low,double high,string? previous=null)
    {
        NonNeg(value,nameof(value));NonNeg(low,nameof(low));NonNeg(high,nameof(high));Ordered(low,high);if(previous is not null&&previous is not ("RL" or "RH"))throw new ArgumentOutOfRangeException(nameof(previous));return value<low?"RL":value>high?"RH":previous??"NO_CHANGE";
    }
    public static string RadiationFromAnnexC(string scenarioId,string hcMode,string tintMode,double externalIlluminanceLx,string? previous=null)
    {
        NonNeg(externalIlluminanceLx,nameof(externalIlluminanceLx));var hc=hcMode.ToUpperInvariant();var tint=tintMode.ToUpperInvariant();if(hc is not ("HE" or "NE" or "CO"))throw new ArgumentOutOfRangeException(nameof(hcMode));if(tint is not ("TN" or "TH" or "TV"))throw new ArgumentOutOfRangeException(nameof(tintMode));if(hc=="HE"||tint=="TN")return "RX";
        var lo=1000*Iso52016Part3AdaptiveReferenceData.GetRadiationThresholdKlux(scenarioId,hc,tint,"RL");var hi=1000*Iso52016Part3AdaptiveReferenceData.GetRadiationThresholdKlux(scenarioId,hc,tint,"RH");return Radiation(externalIlluminanceLx,lo,hi,previous);
    }
    public static string RadiationFromAnnexCIrradiance(string scenarioId,string hcMode,string tintMode,double solarIrradianceWm2,double luminousEfficacyLmW=115,string? previous=null)=>RadiationFromAnnexC(scenarioId,hcMode,tintMode,Iso52016Part3Equations.Formula2ExternalIlluminance(solarIrradianceWm2,luminousEfficacyLmW),previous);
    public static string HeatFlow(double indoorOperativeTemperatureC,double outdoorTemperatureC){Fin(indoorOperativeTemperatureC,nameof(indoorOperativeTemperatureC));Fin(outdoorTemperatureC,nameof(outdoorTemperatureC));return indoorOperativeTemperatureC>outdoorTemperatureC?"HFLOUT":"HFLIN";}
    public static string DayFromSolarHeight(double solarHeightDegrees){Fin(solarHeightDegrees,nameof(solarHeightDegrees));return solarHeightDegrees>0?"DA":"NI";}
    public static string DayFromSunriseSunset(double hour,double sunrise,double sunset){if(hour<0||hour>=24||sunrise<0||sunrise>=24||sunset<0||sunset>24||sunrise>=sunset)throw new ArgumentOutOfRangeException(nameof(hour));return hour>=sunrise&&hour<sunset?"DA":"NI";}
    public static string DayFromFixedHours(double hour,double start,double end)=>DayFromSunriseSunset(hour,start,end);
    public static string DayFromIrradiance(double irradianceWm2,double thresholdWm2=1){NonNeg(irradianceWm2,nameof(irradianceWm2));NonNeg(thresholdWm2,nameof(thresholdWm2));return irradianceWm2>thresholdWm2?"DA":"NI";}
    public static string Glare(double externalIlluminanceLx,double probabilityLimit=.45){NonNeg(probabilityLimit,nameof(probabilityLimit));return Iso52016Part3Equations.Formula3DaylightGlareProbability(externalIlluminanceLx)>probabilityLimit?"GY":"GN";}
    public static string DaylightFromInternalDeskIlluminance(double internalDeskIlluminanceLx,double lowLimitLx=300){NonNeg(internalDeskIlluminanceLx,nameof(internalDeskIlluminanceLx));NonNeg(lowLimitLx,nameof(lowLimitLx));return internalDeskIlluminanceLx<lowLimitLx?"LL":"LN";}
    public static string Daylight(double externalIlluminanceLx,double tauV,double heightAbove1m,double aDaylPerM,double bDaylLx,double lowLimitLx=300){NonNeg(lowLimitLx,nameof(lowLimitLx));return DaylightFromInternalDeskIlluminance(Iso52016Part3Equations.Formula4InternalDeskIlluminance(externalIlluminanceLx,tauV,heightAbove1m,aDaylPerM,bDaylLx),lowLimitLx);}
    private static void Ordered(double a,double b){Fin(a,nameof(a));Fin(b,nameof(b));if(a>=b)throw new ArgumentException("Low limit must be lower than high limit.");}
    private static void NonNeg(double x,string n){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}private static void Fin(double x,string n){if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}

public sealed record Iso52016Part3ReferenceStateDecision(string TableNumber,int StateNumber,string StateIdentifier,int StateExtensionNumber,string SelectionRule,Iso52016Part3ControlModes Modes,double FractionExtendedByRule,double OccupantCorrectionFraction,bool OccupantCorrectionApplied,double CorrectedExtendedFraction);

public static class Iso52016Part3ReferenceStateSelector
{
    public static bool StateIdentifierMatches(string stateIdentifier,Iso52016Part3ControlModes modes)
    {
        var t=stateIdentifier.Split('-');if(t.Length!=6)throw new ArgumentException("State identifier must contain six tokens.",nameof(stateIdentifier));var v=new[]{modes.DayMode,modes.HcMode,modes.TintMode,modes.RadMode,modes.GlareMode,modes.DaylightMode};return t.Zip(v,TokenMatches).All(x=>x);
    }
    public static Iso52016Part3ReferenceStateDecision Select(string elementFamily,string spaceCategory,Iso52016Part3ControlType controlType,Iso52016Part3ControlModes inputModes,int? previousStateNumber=null,bool applyOccupantCorrection=true)
    {
        inputModes.Validate();if(controlType==Iso52016Part3ControlType.Integrated)throw new NotSupportedException("CNTRL_INTEGR has no ISO 52016-3 reference control scenario; predictive/MPC behaviour must be supplied as an explicitly non-reference strategy.");if(controlType==Iso52016Part3ControlType.Passive)throw new InvalidOperationException("CNTRL_PAS is environmentally activated and is resolved by the adaptive control plan's explicit passive-state rule, not Annex C Tables C.2-C.8.");
        var manual=controlType is Iso52016Part3ControlType.Manual or Iso52016Part3ControlType.Motorized;var control=manual?"manual":"automated";var table=Iso52016Part3AdaptiveReferenceData.ResolveStateTable(elementFamily,spaceCategory);var occupancy=inputModes.OccupancyMode;var day=inputModes.DayMode;var hc=inputModes.HcMode;var tint=inputModes.TintMode;var rad=inputModes.RadMode;var glare=inputModes.GlareMode;var dayl=inputModes.DaylightMode;
        Iso52016Part3AnnexCStatePosition row;string rule;var correctionAllowed=applyOccupantCorrection;
        if(manual&&(occupancy is "OCC-SLP" or "UNOCC")){if(previousStateNumber is null)throw new InvalidOperationException("Manual/Motorized OCC-SLP or UNOCC requires a previous occupied state for persistence.");row=Iso52016Part3AdaptiveReferenceData.GetStatePosition(table,"manual",previousStateNumber.Value);rule="manual_same_position_as_last_occupied_hour";}
        else
        {
            if(!manual&&(occupancy is "OCC-SLP" or "UNOCC")&&string.Equals(spaceCategory,"office",StringComparison.Ordinal)){glare="GN";if(dayl=="LL")dayl="LN";correctionAllowed=false;rule="automated_office_unoccupied_no_glare_no_low_daylight_no_correction";}
            else if(!manual&&(occupancy is "OCC-SLP" or "UNOCC")){correctionAllowed=false;rule="automated_residential_same_as_occupied_without_occupant_correction";}else rule="occupied_awake_direct_state_match";
            var effective=new Iso52016Part3ControlModes(day,hc,tint,rad,occupancy,glare,dayl,inputModes.HeatFlowMode);var matches=Iso52016Part3AdaptiveReferenceData.AnnexC2ToC8StatePositions.Where(x=>x.TableNumber==table&&x.ControlMode==control&&StateIdentifierMatches(x.StateIdentifier,effective)).ToArray();if(matches.Length!=1)throw new KeyNotFoundException($"Expected one Annex C state match, got {matches.Length} for {table}/{control}/{day}/{hc}/{tint}/{rad}/{glare}/{dayl}.");row=matches[0];
        }
        var modes=new Iso52016Part3ControlModes(day,hc,tint,rad,occupancy,glare,dayl,inputModes.HeatFlowMode);return new(table,row.StateNumber,row.StateIdentifier,row.StateExtensionNumber,rule,modes,row.FractionExtendedByRule,row.OccupantCorrectionFraction,correctionAllowed,row.FractionExtendedByRule+(correctionAllowed?row.OccupantCorrectionFraction:0));
    }
    private static bool TokenMatches(string pattern,string value){var p=pattern.Trim();var v=value.Trim().ToUpperInvariant();if(p=="Tx")return v is "TN" or "TH";var u=p.ToUpperInvariant();return u.Length==2&&u[1]=='X'?v.StartsWith(u[0]):u==v;}
}
