using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Research hourly potable draw resolver. Priority: explicit litres (full annual series or
/// authored repeating 24-hour clock) > B8110-5 resolved daily Wh/(m2 d) × zone floor area
/// distributed with already materialized ISO52016 occupancy factors. The occupancy factors
/// distribute daily energy; they DO NOT multiply its daily total a second time.
/// Neither the normative monthly H5056 result nor a hidden cold/service temperature
/// supplies hourly physical input. No fallback without B8110-5 profile evidence.
/// </summary>
public static class DhwDrawResolutionRuntime
{

    public sealed record Resolution(
        IReadOnlyList<HourlyGenerationProductionRuntime.PotableDrawStep> Hours,
        string Source,
        double RequiredServiceEnergyKilowattHours,
        double TotalWithdrawnLitres,
        string Boundary);

    public static double[] DistributeNormativeDailyEnergy(
        double dailyDemandKilowattHours, IReadOnlyList<double> hourlyOccupancy,
        double densityKilogramsPerLitre, double cpKilowattHoursPerKgKelvin,
        double temperatureRiseKelvin)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HourlyDomesticHotWaterDrawResolver.DistributeNormativeDailyEnergy(dailyDemandKilowattHours,hourlyOccupancy,densityKilogramsPerLitre,cpKilowattHoursPerKgKelvin,temperatureRiseKelvin);

    public static double[] ExpandAuthoredLitres(IReadOnlyList<double> authored,
        IReadOnlyList<int> localSourceHoursOneTo24)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HourlyDomesticHotWaterDrawResolver.ExpandAuthoredLitres(authored,localSourceHoursOneTo24);

    public static Resolution Resolve(EawResolvedHourlyStorage storage,
        IReadOnlyList<string> zoneIds, EpbThermalBalanceResult thermal,
        EawIso52016HourlyMaterialization operating)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HourlyDomesticHotWaterDrawResolver.Resolve(storage,zoneIds,thermal,operating);
}
