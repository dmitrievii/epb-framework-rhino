using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>One verified luminaire per H5059 segment/zone. A zone lux trace
/// alone is never sufficient; the independent rated power and source-segment
/// identity must be frozen in Zone Manager.</summary>
public sealed record H5050NativeAcceptedLuminaireCandidate(
    H5050ScenarioKind Scenario,string ZoneId,string DeviceId,string H5059SegmentSourceId,
    double FrozenRatedInputWatts,string ExclusiveDeviceEvidence,
    MonthlyValues<EnergyKWh> AcceptedElectricityKwh,string AcceptedSourceSha256);

public static class H5050NativeAcceptedLightingOwnership
{
    private static InvalidOperationException Hold(string x)=>new("WP21-R2D-LIGHT-HOLD:"+x);
    private static bool Close(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static H5050EnergyCarrierLedger Apply(H5050EnergyCarrierLedger ledger,
        IReadOnlyList<H5050NativeAcceptedLuminaireCandidate> candidates,H5050ScenarioKind scenario)
    {
        ArgumentNullException.ThrowIfNull(ledger);ArgumentNullException.ThrowIfNull(candidates);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        if(selected.Length==0)return ledger;
        if(scenario!=H5050ScenarioKind.RealSiteClimate ||
            selected.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()!=selected.Length||
            selected.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()!=selected.Length)
            throw Hold("SCENARIO_OR_DUPLICATE_OWNER");
        var rows=ledger.Flows.ToArray();
        var used=new HashSet<int>();
        foreach(var c in selected)
        {
            if(string.IsNullOrWhiteSpace(c.ZoneId)||string.IsNullOrWhiteSpace(c.DeviceId)||
               string.IsNullOrWhiteSpace(c.H5059SegmentSourceId)||c.FrozenRatedInputWatts<=0||
               !double.IsFinite(c.FrozenRatedInputWatts)||c.AcceptedSourceSha256.Length!=64||
               !c.ExclusiveDeviceEvidence.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:",StringComparison.Ordinal)||
               c.AcceptedElectricityKwh.ToArray().Any(x=>!double.IsFinite(x)||x<0))
                throw Hold("UNVERIFIED_LUMINAIRE_INPUT");
            var matching=rows.Select((row,index)=>(row,index)).Where(x=>
                x.row.Use==H5050EnergyUse.Lighting&&x.row.Carrier==H5050EnergyCarrier.Electricity&&
                !x.row.IsExport&&x.row.NativeLightingComponents.Any(n=>n.ZoneId==c.ZoneId)).ToArray();
            if(matching.Length!=1||!used.Add(matching[0].index))throw Hold("MISSING_OR_SHARED_H5059_ZONE:"+c.ZoneId);
            var (old,index)=matching[0];
            var components=old.NativeLightingComponents;
            if(components.Count!=1 || components[0].ZoneId!=c.ZoneId ||
               components[0].H5059SegmentSourceId!=c.H5059SegmentSourceId ||
               components[0].IsSingleDeviceVerified||!components[0].SingleH5059Segment ||
               !Enumerable.Range(0,12).All(m=>Close(old.EnergyKilowattHours[m],c.AcceptedElectricityKwh[m])&&
                   Close(components[0].MonthlyKilowattHours[m],c.AcceptedElectricityKwh[m])))
                throw Hold("H5059_NORMATIVE_SOURCE_OR_MONTH_MISMATCH:"+c.ZoneId);
            if(rows.Any(r=>r.NativeLightingComponents.Any(n=>n.PhysicalDeviceId==c.DeviceId)))
                throw Hold("DUPLICATE_LUMINAIRE_ID:"+c.DeviceId);
            rows[index]=old with {NativeLightingComponents=new[]{components[0] with {
                PhysicalDeviceId=c.DeviceId,IsSingleDeviceVerified=true,
                FrozenDeviceEvidence=c.ExclusiveDeviceEvidence,
                PhysicalReceiptSha256=c.AcceptedSourceSha256}}};
        }
        return ledger with {Flows=rows};
    }
}
