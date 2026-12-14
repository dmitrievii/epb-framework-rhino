using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Translate executed EN 16798-5-1 device hours to ONE H5050 service vector;
/// national H5057 aggregate paths are resolved by H5050, not invented for each fan.</summary>
public static class UnifiedVentilationBridge
{
    private static void Hold(bool ok,string why)
    { if(!ok)throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: "+why); }

    public static UnifiedVentilationScenarioPosting Build(EawModel model,
        En16798Part51ClosedLoop executed,
        IReadOnlyList<int> isoMonthByPreparedHour)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(executed);
        ArgumentNullException.ThrowIfNull(isoMonthByPreparedHour);
        var sources=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId;
        Hold(sources.Count>0 && sources.Values.All(v=>v.Count==executed.CompletedAnnualHours),
            "missing or incomplete physical AHU source years");
        var climates=sources.Values.SelectMany(v=>v.Select(s=>s.Scenario))
            .Distinct(StringComparer.Ordinal).ToArray();
        Hold(climates.Length==1 && climates[0] is "SITE" or "REFERENCE",
            "AHU inputs mix physical SITE/REFERENCE climates");
        var scenario=climates[0]=="SITE"?H5050ScenarioKind.RealSiteClimate:
            H5050ScenarioKind.RealReferenceClimate;
        var original=executed.AnnualFanByPhysicalDeviceKwh();
        Hold(original.Count>0,"no physically executed fan motors");
        // The exact roster is critical: otherwise H5057 total aggregates might include
        // an additional AHU, and replacing them would silently erase its energy.
        var frozen=model.Systems?.PhysicalDeviceNodes
            .Where(d=>d.Owner=="VENTILATION").ToArray() ?? Array.Empty<EawERealDevice>();
        Hold(frozen.Length==original.Count &&
             frozen.All(d=>d.HasNativeBinding && d.UnitCount==1 &&
                original.ContainsKey(d.EquipmentNodeId) &&
                d.ScenarioId==scenario.ToString()),
            "complete Zone Manager ventilation device roster not proven for physical year");
        foreach(var d in frozen)d.Validate();
        Hold(frozen.Select(d=>d.DeviceId).Distinct(StringComparer.Ordinal).Count()==frozen.Length &&
             frozen.Select(d=>d.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()==frozen.Length,
            "physical fan ids are not exclusive");
        var months=executed.FanMonthsByCanonicalDevice(frozen.ToDictionary(
            d=>d.EquipmentNodeId,d=>d.DeviceId,StringComparer.Ordinal),isoMonthByPreparedHour);
        var fans=frozen.Select(d=>new H5050UnifiedVentilationEnergy.Fan(
            d.DeviceId,months[d.DeviceId],"MODEL:EN16798-5-1/EXECUTED:"+d.EquipmentNodeId,
            "MODEL:"+d.Source)).ToArray();
        Hold(fans.Length==original.Count,"physical fan count does not match entire AHU inventory");
        return new(scenario,fans);
    }
}
