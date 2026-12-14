using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using E = IVANCALC.Eaw.BuildingIntegration.EawSourceExactEnergyClosure;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP-21 R1: read back the ORIGINAL H5050 monthly rows after its existing atomic
/// Stage J4 commit, and reconcile them with the accepted (not proposed) native
/// EN16798-5-1 fan-motor hours. No new carrier/AC posting is made here.
/// This is a strictly delimited VENTILATION/FAN ownership proof, not a global
/// H5050/AC certificate for HP, boilers, pumps, lighting or conditioning.
/// </summary>
public static class LiveSourceExactOwnership
{
    public sealed record Proof(string Scenario, string SourceSha256, int AnnualHours,
        int VerifiedFanDevices, double PhysicalFanElectricityKwh,
        double ReadBackH5050FanElectricityKwh, bool AllAcDevicesCertified,
        double OtherH5050ElectricityKwh, string Status);

    private static void Hold(bool condition, string code)
    {
        if (!condition) throw new InvalidOperationException("WP21-R1-LIVE-OWNERSHIP-HOLD:" + code);
    }

    /// <summary>Independent producer/post-commit readback: all source bytes come from
    /// executed hours; all posted amounts come from H5050 results, not a projection
    /// copied from the input fans. A partial fan roster is a failure.</summary>
    public static Proof VerifyFanPartition(
        H5050ScenarioKind scenario,
        IReadOnlyList<E.Device> entireFrozenFanRoster,
        IReadOnlyList<E.AcceptedHour> acceptedAnnualFanHours,
        IReadOnlyList<int> annualSourceMonthAxis,
        IReadOnlyList<EawCarrierLedgerRowData> actualNationalCarrierRows)
    {
        ArgumentNullException.ThrowIfNull(entireFrozenFanRoster);
        ArgumentNullException.ThrowIfNull(acceptedAnnualFanHours);
        ArgumentNullException.ThrowIfNull(annualSourceMonthAxis);
        ArgumentNullException.ThrowIfNull(actualNationalCarrierRows);
        Hold(scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate,
            "NOT_REAL_CLIMATE");
        Hold(entireFrozenFanRoster.Count>0 && entireFrozenFanRoster.All(d=>
                d.Carrier=="ELECTRICITY" && d.Service=="VENTILATION" &&
                d.ProducerOwner.StartsWith("MODEL:",StringComparison.Ordinal)),
            "NON_EXCLUSIVE_FAN_ROSTER");
        // Crucially, do NOT reconstruct or post H5050 monthly values from the
        // hourly source. Locate the original, persisted carrier rows instead.
        var ids=entireFrozenFanRoster.Select(d=>d.Id).ToHashSet(StringComparer.Ordinal);
        var rows=actualNationalCarrierRows.Where(r=>!r.IsExport &&
            r.SourceId.StartsWith("EN16798-5-1/DEVICE:",StringComparison.Ordinal)).ToArray();
        Hold(rows.Length==ids.Count,"INCOMPLETE_COMMITTED_FAN_ROSTER");
        Hold(rows.All(r=>r.Carrier==H5050EnergyCarrier.Electricity &&
            r.Use==H5050EnergyUse.Ventilation &&
            ids.Contains(r.SourceId["EN16798-5-1/DEVICE:".Length..]) &&
            r.Values.Count==12 &&
            r.NativeAuxiliaryComponents.Count==1 &&
            r.NativeAuxiliaryComponents[0].IsSingleDeviceVerified &&
            r.NativeAuxiliaryComponents[0].Owner=="VENTILATION" &&
            r.NativeAuxiliaryComponents[0].PhysicalDeviceId==r.SourceId["EN16798-5-1/DEVICE:".Length..] &&
            !string.IsNullOrWhiteSpace(r.NativeAuxiliaryComponents[0].FrozenDeviceEvidence) &&
            Enumerable.Range(0,12).All(m=>double.IsFinite(r.Values[m]) && r.Values[m]>=0 &&
                Math.Abs(r.NativeAuxiliaryComponents[0].MonthlyKilowattHours[m]-r.Values[m])<=
                1e-8*Math.Max(1d,Math.Abs(r.Values[m])))),
            "POST_COMMIT_DEVICE_OR_CARRIER_MISMATCH");
        Hold(rows.Select(r=>r.SourceId).Distinct(StringComparer.Ordinal).Count()==ids.Count,
            "DUPLICATE_COMMITTED_FAN");
        Hold(!actualNationalCarrierRows.Any(r=>
            !rows.Contains(r) &&
            (r.NativeAuxiliaryComponents.Any(c=>c.PhysicalDeviceId is not null && ids.Contains(c.PhysicalDeviceId)) ||
             r.NativeGeneratorComponents.Any(c=>ids.Contains(c.GeneratorId)))),
            "FAN_REPOSTED_IN_ANOTHER_NATIONAL_SERVICE");
        Hold(!actualNationalCarrierRows.Any(r=>!r.IsExport && r.Carrier==H5050EnergyCarrier.Electricity &&
            r.Use==H5050EnergyUse.Ventilation && !rows.Contains(r)),
            "UNOWNED_ADDITIONAL_VENTILATION_ELECTRICITY");
        var hash=E.Fingerprint(acceptedAnnualFanHours);
        var actualMonthly=rows.SelectMany(r=>Enumerable.Range(1,12).Select(m=>new E.PostedMonth(
            r.SourceId["EN16798-5-1/DEVICE:".Length..],"ELECTRICITY","VENTILATION",
            m,r.Values[m-1],hash))).ToArray();
        // AC here is the independently read-backed, EXCLUSIVE fan sub-bus.
        // It is NOT the full-building AC bus (other loads are quantified below).
        var acFanSubBus=Enumerable.Range(0,12).Select(m=>rows.Sum(r=>r.Values[m])).ToArray();
        var proof=E.Reconcile(entireFrozenFanRoster,acceptedAnnualFanHours,
            actualMonthly,annualSourceMonthAxis,acFanSubBus);
        var other=actualNationalCarrierRows.Where(r=>!r.IsExport &&
            r.Carrier==H5050EnergyCarrier.Electricity && !rows.Contains(r)).ToArray();
        Hold(other.All(r=>r.Values.Count==12 && r.Values.All(x=>double.IsFinite(x)&&x>=0)),
            "OTHER_NATIONAL_AC_INVALID");
        // The full AC identity is checked for arithmetic integrity, not for
        // all-device provenance. Non-fan devices are never classified as verified.
        var totalAc=Enumerable.Range(0,12).Select(m=>actualNationalCarrierRows.Where(r=>
            !r.IsExport && r.Carrier==H5050EnergyCarrier.Electricity).Sum(r=>r.Values[m])).ToArray();
        Hold(Enumerable.Range(0,12).All(m=>Math.Abs(totalAc[m]-acFanSubBus[m]-
            other.Sum(r=>r.Values[m]))<=1e-8*Math.Max(1,totalAc[m])),
            "AC_PARTITION_SUM");
        return new Proof(scenario.ToString(),proof.SourceSha256,proof.AnnualHourCount,
            proof.DeviceCount,proof.PhysicalElectricityKwh,proof.PostedElectricityKwh,
            false,other.Sum(r=>r.Annual),
            "FAN_PARTITION_SOURCE_EXACT_PASS; GLOBAL_HP_PUMP_LIGHTING_AC_HOLD");
    }

    public static Proof VerifyExecutedVentilationPosting(EawModel model,
        En16798Part51ClosedLoop executed,
        IReadOnlyList<int> isoMonthByPreparedHour,
        UnifiedVentilationScenarioPosting committedTransaction,
        IReadOnlyList<EawScenarioResultData> actualH5050Scenarios)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(executed);
        ArgumentNullException.ThrowIfNull(committedTransaction);
        var fans=model.Systems?.PhysicalDeviceNodes
            .Where(d=>d.Owner=="VENTILATION").ToArray() ?? Array.Empty<EawERealDevice>();
        var physical=executed.AnnualFanByPhysicalDeviceKwh();
        Hold(fans.Length==physical.Count && fans.All(f=>f.UnitCount==1 && f.HasNativeBinding &&
            physical.ContainsKey(f.EquipmentNodeId)),"FROZEN_FAN_TOPOLOGY");
        Hold(fans.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()==fans.Length &&
            fans.Select(f=>f.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()==fans.Length,
            "DUPLICATE_FAN_IDENTITY");
        var physicalToCanonical=fans.ToDictionary(f=>f.EquipmentNodeId,f=>f.DeviceId,
            StringComparer.Ordinal);
        var roster=fans.Select(f=>new E.Device(f.DeviceId,"ELECTRICITY","VENTILATION",
            "MODEL:EN16798-5-1/EXECUTED:"+f.EquipmentNodeId)).ToArray();
        var completed=executed.Completed.Where(r=>r.YearHour>=0).ToArray();
        var annualCount=executed.CompletedAnnualHours;
        Hold(annualCount is 8760 or 8784 && completed.Length==annualCount &&
            isoMonthByPreparedHour.Count>=annualCount,"ANNUAL_SOURCE_COMPLETENESS");
        var init=isoMonthByPreparedHour.Count-annualCount;
        Hold(completed.Select((r,i)=>r.YearHour==i && r.PreparedStep==i+init).All(x=>x),
            "ACCEPTED_HOUR_CHRONOLOGY");
        var accepted=new List<E.AcceptedHour>(checked(annualCount*fans.Length));
        foreach(var r in completed)
        {
            Hold(r.FanElectricityByDeviceKwh.Count==fans.Length &&
                r.FanElectricityByDeviceKwh.Keys.ToHashSet(StringComparer.Ordinal)
                    .SetEquals(physicalToCanonical.Keys),"ACCEPTED_FAN_DEVICE_HOUR_ROSTER");
            foreach(var fan in fans)
            {
                var deviceId=physicalToCanonical[fan.EquipmentNodeId];
                accepted.Add(new E.AcceptedHour(deviceId+":"+r.YearHour,deviceId,
                    "ELECTRICITY","VENTILATION", "MODEL:EN16798-5-1/EXECUTED:"+fan.EquipmentNodeId,
                    r.YearHour,r.FanElectricityByDeviceKwh[fan.EquipmentNodeId]));
            }
        }
        Hold(actualH5050Scenarios.Count(x=>x.CoreScenario==committedTransaction.Scenario)==1,
            "NATIONAL_SCENARIO_READBACK");
        var national=actualH5050Scenarios.Single(x=>x.CoreScenario==committedTransaction.Scenario);
        return VerifyFanPartition(committedTransaction.Scenario,roster,accepted,
            isoMonthByPreparedHour.Skip(init).ToArray(),national.CarrierLedger);
    }
}
