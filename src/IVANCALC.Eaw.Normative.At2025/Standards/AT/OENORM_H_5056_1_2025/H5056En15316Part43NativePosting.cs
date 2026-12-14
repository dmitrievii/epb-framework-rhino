using System;
using System.Collections.Generic;
using System.Linq;
using U = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43UnifiedRenewables;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Stage 6C.4: explicitly settled renewable thermal energy, not collector potential.
/// For a collector-to-store method this is a physical storage receipt: accepted solar heat
/// plus initial store energy equals useful deliveries, losses, curtailed energy and end
/// store energy. Method 2 has already settled its solar-storage losses in its F-chart.
/// No source is credited by H5056 without service owner, storage owner, and closure.
/// </summary>
public static class H5056En15316Part43NativePosting
{
    public sealed record Settlement(
        U.RenewableMonth Source,
        string ZoneId,
        string StorageOwnerId,
        string StorageEvidence,
        double HeatingDeliveredKWh,
        double DhwDeliveredKWh,
        double StorageLossKWh,
        double StorageInitialKWh,
        double StorageFinalKWh,
        double CurtailedKWh,
        double RecoverableCollectorLoopHeatKWh,
        string AuxiliaryService,
        string ServiceAllocationEvidence,
        double StorageRecoverableHeatKWh = 0);

    /// <summary>All month vectors are kWh. Source storage losses have already been settled
    /// by the EN method/storage owner and must NEVER be added a second time.</summary>
    public sealed record Posting(
        string ZoneId,
        IReadOnlyList<Settlement> Settlements,
        IReadOnlyList<double> HeatingKWh,
        IReadOnlyList<double> DhwKWh,
        IReadOnlyList<double> HeatingAuxiliaryKWh,
        IReadOnlyList<double> DhwAuxiliaryKWh,
        IReadOnlyList<double> RecoverableLoopHeatKWh,
        string SourceEvidence)
    {
        public IReadOnlyList<double> RecoverableStorageHeatKWh { get; init; } = Array.Empty<double>();
    }

    private static double Nonnegative(double x, string label)
    {
        if (!double.IsFinite(x) || x < 0)
            throw new InvalidOperationException($"EN43-6C4-NUMERIC: {label} must be finite and nonnegative");
        return x;
    }
    private static void Require(bool ok, string code, string message)
    {
        if (!ok) throw new InvalidOperationException($"EN43-6C4-{code}: {message}");
    }

    public static Posting Prepare(string zoneId, IEnumerable<Settlement> input)
    {
        Require(!string.IsNullOrWhiteSpace(zoneId), "ZONE", "Zone identity required");
        ArgumentNullException.ThrowIfNull(input);
        var rows = input.ToArray();
        Require(rows.Length > 0, "EMPTY", "No explicitly allocated source/storage settlements supplied");
        if (rows.Any(x => x is null || x.Source is null))
            throw new InvalidOperationException("EN43-6C4-NULL: source/settlement must be present");
        U.ValidateExclusiveMonths(rows.Select(x => x.Source));
        var storageMonths = new HashSet<(string StorageOwnerId, int MonthIndex)>();
        var sourceMethods = new Dictionary<string, U.RenewableMethod>(StringComparer.Ordinal);
        var h = new double[12];var d = new double[12];var ah = new double[12];var ad = new double[12];var recover = new double[12];var recoverStorage=new double[12];
        foreach (var r in rows)
        {
            var src = r.Source;
            Require(!string.IsNullOrWhiteSpace(src.Evidence), "SOURCE-EVIDENCE", "Frozen source and method provenance required");
            Nonnegative(src.SourceOwnedStorageLossKWh,"source-owned storage loss");
            Require(src.Boundary != U.EnergyBoundary.PvGrossBeforeNationalUseExport,
                "PV-THERMAL", "Photovoltaics cannot be posted to thermal service");
            Require(r.ZoneId == zoneId, "ZONE-OWNER", "Source settlement belongs to a different zone");
            Require(!string.IsNullOrWhiteSpace(r.StorageOwnerId) && !string.IsNullOrWhiteSpace(r.StorageEvidence),
                "STORAGE-OWNER", "Named real storage owner and supporting evidence required");
            Require(!string.IsNullOrWhiteSpace(r.ServiceAllocationEvidence), "SERVICE-OWNER", "Service allocation evidence required");
            Require(storageMonths.Add((r.StorageOwnerId, src.MonthIndex)), "SHARED-STORAGE",
                "Several sources cannot independently close the same storage owner in one month");
            if (!sourceMethods.TryAdd(src.DeviceId,src.Method))
                Require(sourceMethods[src.DeviceId] == src.Method,"METHOD-SWITCH","One device must use one method within a posting period");
            Require(r.AuxiliaryService is "HEATING" or "DHW", "AUX-OWNER", "Collector electrical auxiliary must have one service owner");
            var heating=Nonnegative(r.HeatingDeliveredKWh, "heating delivery");
            var dhw=Nonnegative(r.DhwDeliveredKWh,"DHW delivery");
            var loss=Nonnegative(r.StorageLossKWh,"storage loss");
            var initial=Nonnegative(r.StorageInitialKWh,"storage initial state");
            var final=Nonnegative(r.StorageFinalKWh,"storage final state");
            var curtailed=Nonnegative(r.CurtailedKWh,"storage curtailment");
            var recovered=Nonnegative(r.RecoverableCollectorLoopHeatKWh,"recoverable loop heat");
            var recoveredStorage=Nonnegative(r.StorageRecoverableHeatKWh,"recoverable storage heat");
            Require(recoveredStorage<=loss+1e-8*Math.Max(1,loss),"STORAGE-RECOVERY",
                "Recoverable storage heat cannot exceed physically settled storage loss");
            var auxiliary=Nonnegative(src.ElectricAuxiliaryKWh,"source electrical auxiliary");
            // For EN Method2, output is already useful after solar storage and belongs to
            // one service; it is NOT the energy entering a second storage component.
            if(src.Boundary == U.EnergyBoundary.UsefulSolarHeatAfterStorage)
            {
                Require(src.Method==U.RenewableMethod.En15316Part43Method2 && src.SourceIncludesStorageLoss &&
                    src.Service is "HEATING" or "DHW",
                    "M2-BOUNDARY", "After-storage output requires Method2 and one declared service owner");
                Require(Math.Abs((heating+dhw)-src.EnergyKWh)<=1e-8*Math.Max(1,src.EnergyKWh),
                    "M2-DELIVERY", "Useful delivered heat must match Method2 output");
                Require(Math.Abs(loss-src.SourceOwnedStorageLossKWh)<=1e-8*Math.Max(1,loss),
                    "M2-STORAGE", "Storage loss must be identical to the source-owned loss");
                Require(initial==0 && final==0 && curtailed==0, "M2-STATE",
                    "Method2 already accounts for the solar storage; no fictitious state/carryover allowed");
                Require(src.Service != "HEATING" || dhw==0, "M2-SERVICE", "Heating-owned Method2 cannot credit DHW");
                Require(src.Service != "DHW" || heating==0, "M2-SERVICE", "DHW-owned Method2 cannot credit heating");
            }
            else
            {
                Require(src.Boundary==U.EnergyBoundary.CollectorToStorageInlet && !src.SourceIncludesStorageLoss &&
                    src.SourceOwnedStorageLossKWh==0,
                    "INLET-BOUNDARY", "Unsettled collector heat cannot hide already-owned storage losses");
                // State is explicitly in kWh.  Store heat is not eligible for simultaneous
                // use and curtailment; neither auxiliary electricity nor recoverable pipe
                // heat is an extra solar delivery.
                var residual=src.EnergyKWh+initial-heating-dhw-loss-final-curtailed;
                Require(Math.Abs(residual)<=1e-8*Math.Max(1,src.EnergyKWh+initial),"STORAGE-CLOSURE",
                    $"Solar storage conservation failed for {src.DeviceId}/{src.MonthIndex}: residual={residual:R} kWh");
            }
            var m=src.MonthIndex;
            h[m]+=heating;d[m]+=dhw;recover[m]+=recovered;recoverStorage[m]+=recoveredStorage;
            if(r.AuxiliaryService=="HEATING")ah[m]+=auxiliary;else ad[m]+=auxiliary;
        }
        // A complete year for every selected device.  Missing months must be explicitly
        // supplied as zero-output physical receipts, not guessed by the posting layer.
        foreach(var id in sourceMethods.Keys)
            Require(rows.Count(x=>x.Source.DeviceId==id)==12 &&
                rows.Where(x=>x.Source.DeviceId==id).Select(x=>x.Source.MonthIndex).Distinct().Count()==12,
                "YEAR",$"Device {id} requires exactly twelve explicit monthly settlements");
        // When modeling a physical storage trajectory, month-end and next-month-beginning
        // are a conservation boundary. Method2 already closes storage internally.
        foreach(var g in rows.Where(x=>x.Source.Boundary==U.EnergyBoundary.CollectorToStorageInlet)
            .GroupBy(x=>x.StorageOwnerId,StringComparer.Ordinal))
        {
            var sorted=g.OrderBy(x=>x.Source.MonthIndex).ToArray();
            for(var k=1;k<sorted.Length;k++)
                if(sorted[k].Source.MonthIndex==sorted[k-1].Source.MonthIndex+1)
                    Require(Math.Abs(sorted[k].StorageInitialKWh-sorted[k-1].StorageFinalKWh)<=1e-8*Math.Max(1,sorted[k].StorageInitialKWh),
                        "STATE-CONTINUITY","Storage month-start does not equal prior month-end");
        }
        return new Posting(zoneId,Array.AsReadOnly(rows),Array.AsReadOnly(h),Array.AsReadOnly(d),
            Array.AsReadOnly(ah),Array.AsReadOnly(ad),Array.AsReadOnly(recover),
            "EN15316-4-3:2017;AT-H5056-1:2025;PHYSICAL_STORAGE_SETTLEMENT_ONLY")
        { RecoverableStorageHeatKWh=Array.AsReadOnly(recoverStorage) };
    }
}
