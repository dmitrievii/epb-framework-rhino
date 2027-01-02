using System.Globalization;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Ordinary physical PV/battery bus integration, independent of wind.
/// The normative monthly OIB allocation is not overwritten or added to. Only supplied
/// chronological AC demand/generation and explicitly declared battery physics are used.</summary>
public static class H5050NativePvBatteryDispatch
{
    private static void Require(bool condition,string message)
    { if(!condition) throw new InvalidOperationException("REF11R-PV: "+message); }
    public static IReadOnlyList<HourlyDispatchResult> Calculate(
        H5050Result national, IReadOnlyList<ElectricalBusEvidence> buses,
        IReadOnlyList<HourlyBusInput> hourly)
    {
        ArgumentNullException.ThrowIfNull(national);
        var kinds=new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate};
        Require(buses.Count==2 && hourly.Count==2 && kinds.All(k=>buses.Count(b=>b.Scenario==k)==1 && hourly.Count(h=>h.Scenario==k)==1),
            "independent actual RK and SK inputs required; no copied or allowable-state dispatch");
        var first=hourly.Single(h=>h.Scenario==kinds[0]);
        var other=hourly.Single(h=>h.Scenario==kinds[1]);
        Require(first.Battery is not null && first.Battery==other.Battery && first.BusId==other.BusId && first.CalendarYear==other.CalendarYear,
            "same explicitly declared physical battery, calendar and bus required in both climates");
        var firstBus=buses.Single(b=>b.Scenario==kinds[0]);
        var otherBus=buses.Single(b=>b.Scenario==kinds[1]);
        Require(firstBus.PvDeviceIds is not null && otherBus.PvDeviceIds is not null && firstBus.PvDeviceIds.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(otherBus.PvDeviceIds.OrderBy(x=>x,StringComparer.Ordinal)),"same PV owners required in RK and SK");
        var results=new List<HourlyDispatchResult>(2);
        foreach(var kind in kinds)
        {
            var h=hourly.Single(x=>x.Scenario==kind);var b=buses.Single(x=>x.Scenario==kind);
            Require(b.ElectricalBusId==h.BusId && !string.IsNullOrWhiteSpace(b.SourceEvidence) && b.PvDeviceIds is {Count:>0} && b.ChpDeviceIds is {Count:0},"PV-only bus ownership required");
            Require(h.Devices is not null && h.Devices.All(d=>d.Technology==ElectricalBusTechnology.Photovoltaic),"PV-only generation series required");
            var s=national.Scenarios.SingleOrDefault(x=>x.Scenario==kind);
            Require(s is not null && s.Ledger.PhotovoltaicElectricalStoragePresent && s.OnSiteElectricityAllocation is not null,"installed PV/storage and H5050 electrical ledger required");
            var a=s!.OnSiteElectricityAllocation!;
            Require(a.BuildingElectricityDemand.Count==12 && a.PhotovoltaicGrossGeneration.Count==12 && a.ChpGrossGeneration.Count==12 && a.ChpGrossGeneration.ToArray().All(v=>Math.Abs(v)<=1e-9) && a.PhotovoltaicGrossGeneration.AnnualSum>0,"complete PV-only monthly ledger required");
            Require(h.CalendarYear is >=2000 and <=2100,"calendar outside supported range");
            var months=Enumerable.Range(0,12).Select(m=>{
                double d=a.BuildingElectricityDemand[m],p=a.PhotovoltaicGrossGeneration[m];
                Require(double.IsFinite(d)&&d>=0&&double.IsFinite(p)&&p>=0,"invalid monthly demand/generation");
                return new H5050UnifiedPhysicalBusMonth(new DateTime(h.CalendarYear,m+1,1).ToString("yyyy-MM",CultureInfo.InvariantCulture),d,0,p,0,p,null,null,null,H5050PhysicalElectricalOperation.Split(d,p).Direct,0,0);
            }).ToArray();
            // Battery invalidates storage-free monthly minimum import/export estimates.
            // Do not publish this internal monthly binding as a physical result.
            var binding=new H5050UnifiedPhysicalBusResult(h.BusId,kind,Array.Empty<string>(),b.PvDeviceIds,Array.Empty<string>(),months,false,false,"PV battery monthly source reconciliation only");
            var dispatch=HourlyElectricalDispatch.Calculate(binding,h,b.BoundaryMeterMonths);
            results.Add(dispatch with {Status="PHYSICAL_PV_BATTERY_DISPATCH_CLOSED; MONTHLY_H5050_RECONCILED; SOURCE_LINEAGE_NOT_NATIVE_VERIFIED; OIB_LEGAL_CREDIT_UNCHANGED"});
        }
        return results.AsReadOnly();
    }
}
