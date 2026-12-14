using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 6F.4 opt-in, source-capped SINGLE physical ISO 52016 pass. Source-backed
/// terminal availability is applied INSIDE the evolving zone-state solver, not subtracted
/// from ideal heating after the solve. For EN48 the available terminal is bounded by the
/// frozen manufacturer direct-room rating; water output is excluded. No inferred duct
/// transfer, rated-combustion-input-to-heat conversion or invented annual control schedule.</summary>
public static class ThermalFeedbackRuntime
{
    private static void Require(bool ok,string code)
    { if(!ok)throw new InvalidOperationException("EN48-6F4-FEEDBACK-"+code); }

    public static EawIso52016HourlyExecutionResult Execute(
        EawModel model, EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls,
        IReadOnlyList<EawAvfControlDefinition>? avfControls,
        EawHourlyTraceSettings? trace,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>>? physicalAirflowByZoneId=null)
    {
        ArgumentNullException.ThrowIfNull(model);ArgumentNullException.ThrowIfNull(materialization);
        var caps=model.TerminalCapacitySchedules;
        Require(caps.Count>0 && model.HourlyOperatingSchedules.Count>0,"MISSING_AUTHORED_CAPACITY");
        var frozen=model.Systems?.FrozenEn48Heaters;
        Require(frozen is {Count:>0},"MISSING_FROZEN");
        var zoneIds=materialization.InputsByZoneId.Keys.ToHashSet(StringComparer.Ordinal);
        Require(caps.Count==zoneIds.Count && caps.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zoneIds),"ALL_ZONES");
        Require(frozen!.Select(x=>x.Authoring.HeaterId).Distinct(StringComparer.Ordinal).Count()==frozen!.Count,"DEVICE_UNIQUENESS");
        Require(model.HourlyOperatingSchedules.Count==frozen.Count &&
            model.HourlyOperatingSchedules.All(s=>frozen!.Count(f=>ReferenceEquals(f,s.Frozen))==1),"FROZEN_SNAPSHOT");
        foreach(var zone in zoneIds)
        {
            var devices=frozen.Where(x=>x.Authoring.InstallationRoomId==zone).ToArray();
            Require(devices.Length>0,"NON_EN48_ZONE_HOLD"); // no fictitious terminals from another system
            var cap=caps[zone];var input=materialization.InputsByZoneId[zone];
            Require(cap is not null && cap.ZoneId==zone &&
                cap.Source.StartsWith("PRODUCT:EN15316-4-8:ZONE_MANAGER:",StringComparison.Ordinal) &&
                cap.AvailableHeatingWatts is {Count:>0} &&
                cap.AvailableHeatingWatts.Count==input.Boundary.Count &&
                cap.AvailableCoolingWatts is {Count:>0} && cap.AvailableCoolingWatts.Count==input.Boundary.Count,
                "CAPACITY_PROVENANCE");
            var rated=devices.Sum(x=>x.Authoring.Product.RatedDirectRoomOutputKilowatts??double.NaN);
            Require(double.IsFinite(rated)&&rated>0,"RATED_DIRECT_ROOM");
            Require(cap!.AvailableHeatingWatts.All(x=>double.IsFinite(x)&&x>=0&&x<=rated*1000+1e-7) &&
                cap.AvailableCoolingWatts.All(x=>double.IsFinite(x)&&x>=0),"CAPACITY_BOUNDS");
        }
        var physical=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,"ISO52016",adaptiveControls,avfControls,trace,caps,physicalAirflowByZoneId);
        Require(physical.RequiredLoadWattsByZoneId is not null,"MISSING_SAME_STATE_REQUIRED_LOAD");
        foreach(var zone in zoneIds)
        {
            var delivered=physical.ThermalBalance.Zones.Single(z=>z.ZoneId==zone).Hourly!;
            var required=physical.RequiredLoadWattsByZoneId![zone];
            Require(required.Count==delivered.SignedLoadWatts.Count &&
                Enumerable.Range(0,required.Count).All(h=>!double.IsNaN(required[h]) &&
                    !double.IsNaN(delivered.SignedLoadWatts[h]) &&
                    Math.Max(0,delivered.SignedLoadWatts[h])<=caps[zone].AvailableHeatingWatts[h]+1e-6),
                "PHYSICAL_CAPACITY_CLOSURE");
        }
        return physical;
    }

    /// <summary>All delivered room heat must be produced by exactly one EN48 physical output.
    /// A lower actual generator output is a hard refusal; rerunning the zone on an invented
    /// alternative terminal schedule would violate the frozen-controller architecture.</summary>
    public static void ValidateDeliveredHeat(EpbThermalBalanceResult thermal,
        IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En48NativeHourlyGenerationLedger> ledgers)
    {
        foreach(var zone in thermal.Zones)
        {
            var matching=ledgers.Where(x=>x.RoomId==zone.ZoneId).ToArray();
            Require(matching.Length==1 && matching[0].Hours.Count==zone.Hourly!.AnnualHours, "EXCLUSIVE_ROOM_LEDGER");
            var h=zone.Hourly!;
            for(var i=0;i<h.AnnualHours;i++)
            {
                var fromIso=Math.Max(0,h.SignedLoadWatts[i+h.InitializationHours])/1000d;
                var fromGen=matching[0].Hours[i].ActualDirectRoomHeatKwh;
                Require(double.IsFinite(fromGen)&&Math.Abs(fromIso-fromGen)<=1e-7*Math.Max(1,fromIso),
                    "ACTUAL_GENERATION_VS_ISO");
            }
        }
    }
}
