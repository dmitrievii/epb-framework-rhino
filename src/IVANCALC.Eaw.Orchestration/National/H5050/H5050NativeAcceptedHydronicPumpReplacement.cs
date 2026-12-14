using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>WP21-R2D: one physically accepted pump, exactly one native H5056
/// heating-distribution auxiliary component; no new row or annual surcharge.</summary>
public sealed record H5050NativeAcceptedHydronicPumpCandidate(
    H5050ScenarioKind Scenario, string ZoneId, string PumpId,
    string H5056ComponentPath, string FrozenDeviceEvidence,
    MonthlyValues<EnergyKWh> AcceptedElectricityKwh, string PhysicalReceiptSha256);

public static class H5050NativeAcceptedHydronicPumpReplacement
{
    private static InvalidOperationException Hold(string reason) =>
        new("WP21-R2D-PUMP-HOLD:"+reason);
    private static bool Close(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static H5050EnergyCarrierLedger Apply(H5050EnergyCarrierLedger source,
        IReadOnlyList<H5050NativeAcceptedHydronicPumpCandidate> candidates,
        H5050ScenarioKind scenario)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(candidates);
        var selected=candidates.Where(c=>c.Scenario==scenario).ToArray();
        if(selected.Length==0)return source;
        if(scenario!=H5050ScenarioKind.RealSiteClimate)
            throw Hold("NOT_SITE_SCENARIO");
        if(selected.Select(c=>c.PumpId).Distinct(StringComparer.Ordinal).Count()!=selected.Length ||
           selected.Select(c=>c.H5056ComponentPath).Distinct(StringComparer.Ordinal).Count()!=selected.Length ||
           selected.Select(c=>c.ZoneId).Distinct(StringComparer.Ordinal).Count()!=selected.Length)
            throw Hold("DUPLICATE_PUMP_COMPONENT_OR_ZONE");
        var flows=source.Flows.ToArray();
        var claimed=new HashSet<int>();
        foreach(var item in selected)
        {
            if(string.IsNullOrWhiteSpace(item.PumpId)||string.IsNullOrWhiteSpace(item.ZoneId)||
               item.H5056ComponentPath!=$"H5056/{item.ZoneId}/HEATING_HYDRONIC_DISTRIBUTION"||
               !item.FrozenDeviceEvidence.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:",StringComparison.Ordinal)||
               item.PhysicalReceiptSha256.Length!=64||
               item.AcceptedElectricityKwh.ToArray().Any(e=>!double.IsFinite(e)||e<0))
                throw Hold("INVALID_FROZEN_PHYSICAL_CANDIDATE");
            var rows=flows.Select((flow,index)=>(flow,index)).Where(x=>
                !x.flow.IsExport && x.flow.Use==H5050EnergyUse.HeatingAuxiliary &&
                x.flow.Carrier==H5050EnergyCarrier.Electricity &&
                x.flow.NativeAuxiliaryComponents.Any(c=>c.SourceComponentPath==item.H5056ComponentPath)).ToArray();
            if(rows.Length!=1||!claimed.Add(rows[0].index))throw Hold("MISSING_OR_SHARED_H5056_PUMP_ROW:"+item.PumpId);
            var (old,index)=rows[0];
            var originals=old.NativeAuxiliaryComponents.Where(c=>c.SourceComponentPath==item.H5056ComponentPath).ToArray();
            if(originals.Length!=1 || originals[0].Owner!="DISTRIBUTION")
                throw Hold("INCOMPATIBLE_NATIVE_COMPONENT:"+item.PumpId);
            // The existing national component must be source-equivalent to the
            // actual electricity. No altered normative energy or silent rebase.
            if(Enumerable.Range(0,12).Any(m=>!Close(originals[0].MonthlyKilowattHours[m],item.AcceptedElectricityKwh[m])))
                throw Hold("PHYSICAL_VS_H5056_DISTRIBUTION_MISMATCH:"+item.PumpId);
            if(flows.Any((other)=>other.NativeAuxiliaryComponents.Any(c=>
                 c.PhysicalDeviceId==item.PumpId)) ||
               originals[0].IsSingleDeviceVerified && originals[0].PhysicalDeviceId!=item.PumpId)
                throw Hold("PUMP_ALREADY_OWNED_OR_REPOSTED:"+item.PumpId);
            var components=old.NativeAuxiliaryComponents.Select(c=>
                c.SourceComponentPath==item.H5056ComponentPath?c with {
                    PhysicalDeviceId=item.PumpId,IsSingleDeviceVerified=true,
                    FrozenDeviceEvidence=item.FrozenDeviceEvidence,
                    NormativeSource=c.NormativeSource+"; WP21-R2D:"+item.PhysicalReceiptSha256}
                :c).ToArray();
            H5050NativeAuxiliaryProvenance.Validate(old.EnergyKilowattHours,components);
            flows[index]=old with {NativeAuxiliaryComponents=components};
        }
        return source with {Flows=flows};
    }
}
