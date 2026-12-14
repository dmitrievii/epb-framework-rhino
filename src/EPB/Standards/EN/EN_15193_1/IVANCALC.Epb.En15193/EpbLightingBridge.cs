using System;
using System.Collections.Generic;
using System.Linq;
using static Ivancalc.Epb.En15193.InputGuard;

namespace Ivancalc.Epb.En15193;

/// <summary>
/// Seam between frozen Zone Manager lighting configuration and the existing hourly thermal/energy ledger.
/// Native .NET only. It does not own EPB's thermal solver, time calendar, or electrical carrier ledger.
/// </summary>
public static class EpbLightingBridge
{
    public const string StandardId="ÖNORM-EN-15193-1:2021";
    public const string SourcePackage="v1.0_final_audit_validated";
    public const string HourlyRoute="EN15193-METHOD1-HOURLY-PREPARED-FACTORS";

    public static IReadOnlyList<LightingHourResult> CalculateHours(IEnumerable<LightingHourInput> hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        var input=hours.ToArray();
        // Repeated ownership within the same hour is prohibited. No silent merge of duplicate events.
        var ownership=new HashSet<(string Zone,string Circuit,DateTimeOffset Start)>();
        var output=new List<LightingHourResult>(input.Length);
        foreach(var item in input)
        {
            if(string.IsNullOrWhiteSpace(item.ZoneId)||string.IsNullOrWhiteSpace(item.CircuitId)||string.IsNullOrWhiteSpace(item.FactorSourceId))
                throw new ArgumentException("ZoneId, CircuitId and FactorSourceId are required");
            if(item.IntervalStartUtc.Offset!=TimeSpan.Zero)throw new ArgumentException("Interval start must be UTC-offset zero");
            if(!ownership.Add((item.ZoneId,item.CircuitId,item.IntervalStartUtc)))
                throw new ArgumentException("Duplicate lighting circuit ownership in zone and hour");
            var dt=Positive(item.TimeStepHours,nameof(item.TimeStepHours));
            if(item.DaylightHours<0||item.NightHours<0||item.DaylightHours+item.NightHours>dt+1e-12)
                throw new ArgumentOutOfRangeException(nameof(item.DaylightHours),"Daylight+night operation hours may not exceed step duration");
            if(item.EmergencyChargingHoursH>dt+1e-12)throw new ArgumentOutOfRangeException(nameof(item.EmergencyChargingHoursH));
            var op=LightingEnergy.LightingOperationEnergyKwh(new[]{item.InstalledPowerW},new[]{item.ConstantLightFactor},
                new[]{item.OccupancyFactor},new[]{item.DaylightHours},new[]{item.DaylightFactor},new[]{item.NightHours});
            var standby=LightingStandby.AnnexHStandbyEnergyKwh(item.ControlStandbyPowerW,dt,
                item.EmergencyStandbyPowerW,item.EmergencyChargingHoursH);
            var operationInZone=Fraction(item.OperationHeatRetainedInZoneFraction,nameof(item.OperationHeatRetainedInZoneFraction));
            var standbyInZone=Fraction(item.StandbyHeatRetainedInZoneFraction,nameof(item.StandbyHeatRetainedInZoneFraction));
            var radiantSplit=Fraction(item.RadiantHeatFraction,nameof(item.RadiantHeatFraction));
            var retainedWh=1000*(op*operationInZone+standby*standbyInZone);
            var thermalW=retainedWh/dt;
            // A single physical consumption event; the thermal terms are transfers, not additional electric consumption.
            output.Add(new LightingHourResult(item.ZoneId,item.CircuitId,item.FactorSourceId,item.IntervalStartUtc,
                dt,op,standby,op+standby,thermalW*(1-radiantSplit),thermalW*radiantSplit,retainedWh,
                StandardId,HourlyRoute,"EXPLICIT_FACTORS_WITH_SOURCE_PROVENANCE"));
        }
        return output;
    }

    /// <summary>
    /// Annual LENI is produced ONLY when an entire source-defined 8760-hour calendar is present.
    /// Missing/DST/duplicate hours and leap-year 8784h cases are rejected pending the common EPB calendar policy.
    /// </summary>
    public static HourlyLightingTotals AggregateSequentialHours(IEnumerable<LightingHourResult> results,double usefulFloorAreaM2)
    {
        ArgumentNullException.ThrowIfNull(results);
        var list=results.ToArray();
        if(list.Length==0)throw new ArgumentException("Empty lighting series");
        if(list.Any(x=>Math.Abs(x.TimeStepHours-1.0)>1e-12))
            throw new ArgumentException("This annual aggregator requires one-hour records");
        var times=list.Select(x=>x.IntervalStartUtc).Distinct().OrderBy(x=>x).ToArray();
        if(times.Length!=8760)throw new ArgumentException("EN 15193 annual LENI requires a complete 8760-hour chronology, not representative or partial hours");
        if(times[0].Month!=1||times[0].Day!=1||times[0].Hour!=0||DateTime.IsLeapYear(times[0].Year))
            throw new ArgumentException("Expected Jan 1 00:00 of a non-leap standard year; time calendar policy must be explicit");
        for(int i=1;i<times.Length;i++)if(times[i]!=times[i-1].AddHours(1))
            throw new ArgumentException("Gap, duplicated or DST-shaped chronology is not a complete hourly calendar");
        var annualElectric=list.Sum(x=>x.TotalElectricalEnergyKwh);
        var thermal=list.Sum(x=>x.RetainedThermalEnergyWh);
        return new(annualElectric,LightingEnergy.LeniKwhM2Year(annualElectric,usefulFloorAreaM2),thermal);
    }

}

/// <summary>Source-owned lighting inputs for one UTC-aligned calculation interval; retains physical heat split.</summary>
/// <param name="ZoneId">Identifier of the physical thermal zone.</param>
/// <param name="CircuitId">Source-owned lighting circuit identifier.</param>
/// <param name="IntervalStartUtc">UTC instant at the beginning of this interval.</param>
/// <param name="TimeStepHours">Duration of the calculation interval in hours.</param>
/// <param name="InstalledPowerW">Installed luminaire electrical power in watts.</param>
/// <param name="ConstantLightFactor">Resolved constant-light control factor.</param>
/// <param name="OccupancyFactor">Resolved occupancy control factor.</param>
/// <param name="DaylightHours">Daylight hours attributable to this interval.</param>
/// <param name="DaylightFactor">Qualified daylight control factor.</param>
/// <param name="NightHours">Non-daylight hours attributable to this interval.</param>
/// <param name="ControlStandbyPowerW">Standby electric power of controls in watts.</param>
/// <param name="EmergencyStandbyPowerW">Emergency lighting standby electric power in watts.</param>
/// <param name="EmergencyChargingHoursH">Emergency lighting charging duration in hours.</param>
/// <param name="RadiantHeatFraction">Radiative share of heat actually retained in the zone.</param>
/// <param name="FactorSourceId">Identifies validated source of Fo, Fc, Fd. No inferred climate/daylight defaults.</param>
/// <param name="OperationHeatRetainedInZoneFraction">Required source-defined fraction; exhaust luminaires may be below 1.</param>
/// <param name="StandbyHeatRetainedInZoneFraction">Required source-defined fraction; remote control gear may be outside zone.</param>
public sealed record LightingHourInput(
    string ZoneId,string CircuitId,string FactorSourceId,DateTimeOffset IntervalStartUtc,double TimeStepHours,
    double InstalledPowerW,double ConstantLightFactor,double OccupancyFactor,double DaylightHours,double DaylightFactor,
    double NightHours,double ControlStandbyPowerW,double EmergencyStandbyPowerW,double EmergencyChargingHoursH,
    double OperationHeatRetainedInZoneFraction,double StandbyHeatRetainedInZoneFraction,double RadiantHeatFraction);
public sealed record LightingHourResult(
    string ZoneId,string CircuitId,string FactorSourceId,DateTimeOffset IntervalStartUtc,double TimeStepHours,
    double OperationElectricalEnergyKwh,double StandbyElectricalEnergyKwh,double TotalElectricalEnergyKwh,
    double ConvectiveHeatGainW,double RadiantHeatGainW,double RetainedThermalEnergyWh,
    string StandardId,string MethodId,string FactorQualification);
public sealed record HourlyLightingTotals(double TotalElectricalEnergyKwh,double LeniKwhM2Year,double RetainedThermalEnergyWh);

/// <summary>Annex F table-oriented weather/daylight inputs; no F.9 raytracing assumed.</summary>
public static class AnnexFMethods
{
    public static FacadeDaylightFactors VerticalFacade(string facadeOrientation,double latitudeDeg,double timeFractionHdirHglob,
        string latitudeBand,double supplyFactorHdirHglob,double daylightQuotientPercent,double maintainedIlluminanceLx,
        string activatedShadingSystemSolution,string daylightClass,double? obstructionIndex=null,
        string obstructedFacadePolicy="table_as_unobstructed")
    {
        var unshaded=LightingTables.FacadeUnshadedTimeFraction(facadeOrientation,latitudeDeg,timeFractionHdirHglob,
            obstructionIndex,obstructedFacadePolicy);
        return new(unshaded,1.0-unshaded,
            LightingTables.FacadeUnshadedSupplyFactor(facadeOrientation,latitudeBand,supplyFactorHdirHglob,
                daylightQuotientPercent,maintainedIlluminanceLx),
            LightingTables.ActivatedShadingSupplyFactor(activatedShadingSystemSolution,daylightClass));
    }
    public static FacadeDaylightFactors RooflightFrankfurt(string locationKey,string orientation,double inclinationDeg,
        string unshadedDaylightClass,string shadedDaylightClass,double maintainedIlluminanceLx)
    {
        if(locationKey!="frankfurt_de")throw new ArgumentException("Tables F.14/F.15 are supplied for Frankfurt only");
        var (unshaded,shaded)=LightingTables.RooflightShadingTimeFractions(locationKey,orientation,inclinationDeg);
        return new(unshaded,shaded,LightingTables.RooflightUnshadedSupplyFactorFrankfurt(orientation,inclinationDeg,
            unshadedDaylightClass,maintainedIlluminanceLx),
            LightingTables.RooflightShadedSupplyFactorFrankfurt(orientation,inclinationDeg,
            shadedDaylightClass,maintainedIlluminanceLx));
    }
}
public sealed record FacadeDaylightFactors(double UnshadedTimeFraction,double ShadedTimeFraction,
    double UnshadedSupplyFactor,double ShadedSupplyFactor);
