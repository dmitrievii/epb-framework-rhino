using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

using IVANCALC.Eaw.Grasshopper.Runtime;
using Resolution = global::IVANCALC.Eaw.Grasshopper.Runtime.DhwDrawResolutionRuntime.Resolution;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage;

/// <summary>
/// Research hourly potable draw resolver. Priority: explicit litres (full annual series or
/// authored repeating 24-hour clock) > B8110-5 resolved daily Wh/(m2 d) × zone floor area
/// distributed with already materialized ISO52016 occupancy factors. The occupancy factors
/// distribute daily energy; they DO NOT multiply its daily total a second time.
/// Neither the normative monthly H5056 result nor a hidden cold/service temperature
/// supplies hourly physical input. No fallback without B8110-5 profile evidence.
/// </summary>
public static class HourlyDomesticHotWaterDrawResolver
{


    public static double[] DistributeNormativeDailyEnergy(
        double dailyDemandKilowattHours, IReadOnlyList<double> hourlyOccupancy,
        double densityKilogramsPerLitre, double cpKilowattHoursPerKgKelvin,
        double temperatureRiseKelvin)
    {
        if(hourlyOccupancy is null || hourlyOccupancy.Count!=24 ||
           !double.IsFinite(dailyDemandKilowattHours)||dailyDemandKilowattHours<0 ||
           !double.IsFinite(densityKilogramsPerLitre)||densityKilogramsPerLitre<=0 ||
           !double.IsFinite(cpKilowattHoursPerKgKelvin)||cpKilowattHoursPerKgKelvin<=0 ||
           !double.IsFinite(temperatureRiseKelvin)||temperatureRiseKelvin<=0 ||
           hourlyOccupancy.Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("REPAIR95-DHW-030: invalid normative daily need, physical water properties or 24h occupancy weights.");
        var sum=hourlyOccupancy.Sum();
        var result=new double[24];
        if(sum==0)return result; // no demand on a wholly unoccupied calendar day
        var dailyVolume=dailyDemandKilowattHours/(densityKilogramsPerLitre*cpKilowattHoursPerKgKelvin*temperatureRiseKelvin);
        for(var j=0;j<24;j++)result[j]=dailyVolume*hourlyOccupancy[j]/sum;
        return result;
    }

    public static double[] ExpandAuthoredLitres(IReadOnlyList<double> authored,
        IReadOnlyList<int> localSourceHoursOneTo24)
    {
        ArgumentNullException.ThrowIfNull(authored);
        ArgumentNullException.ThrowIfNull(localSourceHoursOneTo24);
        var annual=localSourceHoursOneTo24.Count;
        if(annual==0 || (authored.Count!=24 && authored.Count!=annual) ||
           authored.Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("REPAIR95-DHW-020: authored profile must be 24h or aligned with the complete annual hourly series.");
        var result=new double[annual];
        for(var j=0;j<annual;j++)
        {
            var hour=localSourceHoursOneTo24[j];
            if(hour is <1 or >24)throw new InvalidOperationException("REPAIR95-DHW-019: invalid source hour.");
            result[j]=authored.Count==24?authored[hour-1]:authored[j];
        }
        return result;
    }

    public static Resolution Resolve(EawResolvedHourlyStorage storage,
        IReadOnlyList<string> zoneIds, EpbThermalBalanceResult thermal,
        EawIso52016HourlyMaterialization operating)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(operating);
        var dhw=storage.DhwDemand ?? throw new InvalidOperationException(
            "REPAIR95-DHW-010: frozen cold/service temperatures and draw policy are missing.");
        dhw.Validate();
        var inner=storage.TankInTank ?? throw new InvalidOperationException("REPAIR95-DHW-011: no potable inner tank.");
        inner.Validate();
        if(zoneIds is null || zoneIds.Count==0 || zoneIds.Distinct(StringComparer.Ordinal).Count()!=zoneIds.Count)
            throw new InvalidOperationException("REPAIR95-DHW-012: missing or duplicate zone ownership.");
        var thermalById=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        var zones=zoneIds.Select(z=>thermalById.TryGetValue(z,out var row)?row:
            throw new InvalidOperationException("REPAIR95-DHW-013: unknown thermal zone "+z)).ToArray();
        if(zones.Any(z=>z.Hourly is null)) throw new InvalidOperationException("REPAIR95-DHW-014: missing hourly loads.");
        var init=zones[0].Hourly!.InitializationHours;
        var annual=zones[0].Hourly!.AnnualHours;
        if(annual<=0 || zones.Any(z=>z.Hourly!.InitializationHours!=init || z.Hourly.AnnualHours!=annual))
            throw new InvalidOperationException("REPAIR95-DHW-015: inconsistent ISO52016 reporting clock.");
        var states=zoneIds.Select(z=>operating.OperatingStatesByZoneId.TryGetValue(z,out var s)?s:
            throw new InvalidOperationException("REPAIR95-DHW-016: no occupancy schedule for zone "+z)).ToArray();
        if(states.Any(s=>s.Count!=annual+init))
            throw new InvalidOperationException("REPAIR95-DHW-017: occupancy and thermal time axes mismatch.");
        // Cross-zone clock equality ensures a shared draw series cannot be silently shifted.
        for(var k=init;k<init+annual;k++)
            if(states.Any(s=>s[k].SourceHour1To24!=states[0][k].SourceHour1To24 ||
                             s[k].DayType!=states[0][k].DayType))
                throw new InvalidOperationException("REPAIR95-DHW-018: zone operating calendars disagree.");
        var litres=new double[annual];
        string source;
        if(dhw.AuthoredLitresPerStep is { } authored)
        {
            var clock=Enumerable.Range(0,annual).Select(i=>states[0][i+init].SourceHour1To24).ToArray();
            litres=ExpandAuthoredLitres(authored,clock);
            source=authored.Count==24?"AUTHORED_DAILY_24H_LITRES":"AUTHORED_ANNUAL_LITRES";
        }
        else
        {
            if(annual%24!=0 || states.Any(s=>Enumerable.Range(0,annual).Any(j=>s[init+j].SourceHour1To24!=j%24+1)))
                throw new InvalidOperationException("REPAIR95-DHW-021: occupancy fallback requires complete 24h local-clock days starting at hour 1; no hourly interpolation.");
            var floor=operating.ResolvedModel.BuildingModel.Zones.ToDictionary(z=>z.ZoneId,z=>z.FloorAreaM2,StringComparer.Ordinal);
            var cp=inner.DensityKgPerL*inner.SpecificHeatKwhPerKgKelvin;
            var dt=dhw.RequiredOutletCelsius-dhw.ColdInletCelsius;
            for(var iz=0;iz<zoneIds.Count;iz++)
            {
                var id=zoneIds[iz];
                if(!operating.ResolvedModel.UseByZoneId.TryGetValue(id,out var use) ||
                   use.Profile is null)
                    throw new InvalidOperationException("REPAIR95-DHW-022: no normative resolved B8110-5 daily DHW rate for zone "+id);
                var rate=use.ProfileOverrides?.DailyDhwHeatDemandWhPerSquareMetre
                    ?? use.Profile.DailyDhwHeatDemandWhPerSquareMetre;
                if(!double.IsFinite(rate)||rate<0 || !floor.TryGetValue(id,out var area)||!double.IsFinite(area)||area<=0)
                    throw new InvalidOperationException("REPAIR95-DHW-023: invalid B8110-5 daily consumption rate/zone area.");
                var dailyEnergy=rate*area/1000.0;
                for(var start=0;start<annual;start+=24)
                {
                    var occupancies=new double[24];
                    for(var h=0;h<24;h++)occupancies[h]=states[iz][init+start+h].OccupancyFactor;
                    var day=DistributeNormativeDailyEnergy(dailyEnergy,occupancies,
                        inner.DensityKgPerL,inner.SpecificHeatKwhPerKgKelvin,dt);
                    for(var h=0;h<24;h++)litres[start+h]+=day[h];
                }
            }
            source="B8110_5_DAILY_WH_M2_DISTRIBUTED_BY_ISO52016_OCCUPANCY";
        }
        var rows=new HourlyGenerationProductionRuntime.PotableDrawStep[annual];
        var energy=0.0;var volume=0.0;
        for(var i=0;i<annual;i++)
        {
            if(!double.IsFinite(litres[i])||litres[i]<0)
                throw new InvalidOperationException("REPAIR95-DHW-025: invalid physical withdrawal volume.");
            rows[i]=new HourlyGenerationProductionRuntime.PotableDrawStep(
                litres[i],dhw.ColdInletCelsius,dhw.RequiredOutletCelsius);
            volume+=litres[i];
            energy+=litres[i]*inner.DensityKgPerL*inner.SpecificHeatKwhPerKgKelvin*
                    (dhw.RequiredOutletCelsius-dhw.ColdInletCelsius);
        }
        return new Resolution(Array.AsReadOnly(rows),source,energy,volume,
            "RESEARCH_HOURLY_DHW; prior authored litres else occupancy-weighted B8110-5 daily thermal need; " +
            "cold/service temperatures explicit; no additional H5056 monthly energy; no potable circulation");
    }
}
