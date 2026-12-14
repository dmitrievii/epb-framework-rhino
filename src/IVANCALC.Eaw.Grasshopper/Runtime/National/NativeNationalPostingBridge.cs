using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Converts executed (NOT scheduled) Stage J2 per-fan hours to the unique
/// normal H5050 scenario's source transaction. The source calendar is the
/// existing ISO boundary; Zone Manager owns immutable physical/national IDs.
/// Requires a second validation in H5050NativeAhuAtomicPosting against the
/// actual national row and its independently proven single-device component.
/// </summary>
public static class NativeNationalPostingBridge
{
    private static void Hold(bool ok,string why)
    { if(!ok)throw new InvalidOperationException("STAGEJ3-H5050-POSTING-HOLD: "+why); }

    public static NativeAhuScenarioPosting Build(EawModel model,
        En16798Part51ClosedLoop executed,
        IReadOnlyList<int> isoMonthByPreparedHour)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(executed);
        ArgumentNullException.ThrowIfNull(isoMonthByPreparedHour);
        var sources=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId;
        Hold(sources.Count>0,"Stage J2 year has no independent AHU source");
        var climate=sources.Values.First()[0].Scenario;
        Hold(climate is "SITE" or "REFERENCE" && sources.Values.All(v=>
            v.Count==executed.CompletedAnnualHours && v.All(s=>s.Scenario==climate)),
            "source-identified calendar and AHU climates do not match");
        var scenario=climate=="SITE"?H5050ScenarioKind.RealSiteClimate:
            H5050ScenarioKind.RealReferenceClimate;
        var devices=model.Systems?.PhysicalDeviceNodes.Where(d=>d.Owner=="VENTILATION")
            .ToArray() ?? Array.Empty<EawERealDevice>();
        var original=executed.AnnualFanByPhysicalDeviceKwh();
        var frozen=devices.Where(d=>original.ContainsKey(d.EquipmentNodeId)).ToArray();
        Hold(frozen.Length==original.Count && frozen.All(d=>d.HasNativeBinding && d.UnitCount==1),
            "not every physical motor has one verified frozen Zone Manager device and normative component");
        Hold(frozen.Select(d=>d.DeviceId).Distinct(StringComparer.Ordinal).Count()==frozen.Length &&
             frozen.Select(d=>d.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()==frozen.Length,
             "nonexclusive electrical equipment identity");
        foreach(var d in frozen)d.Validate();
        var mapping=frozen.ToDictionary(d=>d.EquipmentNodeId,d=>d.DeviceId,StringComparer.Ordinal);
        var monthly=executed.FanMonthsByCanonicalDevice(mapping,isoMonthByPreparedHour);
        var national=model.Systems?.DeviceH5050Bindings
            .Where(b=>b.Owner=="VENTILATION").ToArray()
            ?? Array.Empty<EawCDeviceH5050Binding>();
        var matches=national.Where(b=>monthly.ContainsKey(b.DeviceId)).ToArray();
        Hold(matches.Length==monthly.Count &&
             matches.Select(b=>b.DeviceId).Distinct(StringComparer.Ordinal).Count()==monthly.Count,
             "national H5050 identities do not exactly cover the executed motors");
        foreach(var b in matches)b.Validate();
        Hold(matches.All(b=>b.ScenarioId==scenario.ToString()),
             "a frozen scenario ID does not correspond to the executed climate");
        var physical=new List<H5050NativeAhuAtomicPosting.ElectricalDeviceMonth>();
        var bindings=new List<H5050NativeAhuAtomicPosting.FrozenNationalBinding>();
        foreach(var d in frozen)
        {
            var b=matches.Single(x=>x.DeviceId==d.DeviceId);
            Hold(b.NormativeUse==H5050EnergyUse.Ventilation &&
                 d.ScenarioId==scenario.ToString(),
                 "fan device is not owned by this national ventilation calculation");
            Hold(!string.IsNullOrWhiteSpace(d.NormativeComponentPath),
                 "Zone Manager has not bound the exact H5057 device component");
            // Legacy H5057 H5050 default fan amounts are zonal aggregate receipts.
            // It is categorically invalid to relabel their source path as an AHU motor.
            Hold(!d.NormativeComponentPath.Contains("AIR_TRANSPORT_FAN_TRANSFER",StringComparison.Ordinal) &&
                 !d.NormativeComponentPath.Contains("UNATTRIBUTED",StringComparison.Ordinal),
                 "aggregate national H5057 component is not a single physical fan");
            physical.Add(new(d.DeviceId,monthly[d.DeviceId],
                "MODEL:STAGEJ3:EXECUTED_FAN:"+d.EquipmentNodeId));
            bindings.Add(new(d.DeviceId,b.NormativeRowSourceId,d.NormativeComponentPath,
                b.NormativeUse,"MODEL:"+d.Source));
        }
        return new(scenario,physical.AsReadOnly(),bindings.AsReadOnly());
    }
}
