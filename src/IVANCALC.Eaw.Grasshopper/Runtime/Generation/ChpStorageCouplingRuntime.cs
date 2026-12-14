using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Tank=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;
using Physical=IVANCALC.Eaw.Grasshopper.Runtime.UnifiedStorageLedgerRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// EN 15316-4-4 M10-8 CHP generation into the ONE existing EN 15316-5 tank.
/// A frozen thermal source port is charged with the calculated CHP heat. After
/// tank settlement a source-exact energy receipt is issued ONLY when the tank
/// accepted the entire CHP heat. This is a dispatch acceptance contract, not a
/// hidden second storage simulation or an implicit M10-8 dispatch optimizer.
/// </summary>
public static class ChpStorageCouplingRuntime
{
    public sealed record Result(Physical.Series Storage,
        H5050NativeChpCandidate Chp,
        EawUnifiedStoragePhysicalEvidence H5050Evidence);
    private static void Check(bool ok,string code,string description)
    { if(!ok)throw new InvalidOperationException("EN44-6D3-"+code+": "+description); }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static Result Run(Physical.Plan basePlan,En15316Part44FrozenChpContract frozen,
        H5050ScenarioKind scenario,string systemSetId,
        IReadOnlyList<En15316Part44DispatchRequest> hourlyDispatches)
    {
        ArgumentNullException.ThrowIfNull(basePlan);
        ArgumentNullException.ThrowIfNull(frozen);
        ArgumentNullException.ThrowIfNull(hourlyDispatches);
        var a=frozen.Authoring;
        var climate=scenario==H5050ScenarioKind.RealSiteClimate?"SITE":
            scenario==H5050ScenarioKind.RealReferenceClimate?"REFERENCE":"UNSUPPORTED";
        Check(climate==basePlan.ClimateBasis && a.PhysicalStorageId==basePlan.Storage.PhysicalStorageId &&
            a.SystemSetId==systemSetId && a.TimeBasis==En15316Part44TimeBasis.Hourly,
            "FROZEN","CHP system, storage, climate and hourly frozen contract mismatch");
        Check(a.HeatUse is En15316Part44Use.H or En15316Part44Use.W or En15316Part44Use.XY,
            "SERVICE","This thermal tank route does not model CHP absorption cooling");
        Check(basePlan.Hours.Count==hourlyDispatches.Count &&
            hourlyDispatches.Count==(DateTime.IsLeapYear(basePlan.Year)?8784:8760),
            "CALENDAR","Complete hourly M10-8 dispatch must match tank calendar");
        var mapped=H5050NativeChpCandidate.Carrier(a.Fuel) switch
        {
            H5050EnergyCarrier.GaseousFossil=>Physical.Carrier.GaseousFuel,
            H5050EnergyCarrier.LiquidFossil=>Physical.Carrier.LiquidFuel,
            H5050EnergyCarrier.SolidBiogenic=>Physical.Carrier.SolidFuel,
            _=>throw new InvalidOperationException("EN44-6D3-CARRIER: unsourced carrier")
        };
        var transformed=new List<Physical.HourInput>(basePlan.Hours.Count);
        var computed=new List<En15316Part44GenerationStep>(basePlan.Hours.Count);
        for(int i=0;i<basePlan.Hours.Count;i++)
        {
            var hour=basePlan.Hours[i];
            var dispatch=hourlyDispatches[i];
            var result=En15316Part44LoadProfileCalculator.Calculate(frozen,dispatch);
            Check(dispatch.ClimateScenarioId==climate && Near(dispatch.StepHours,1),
                "CLIMATE","CHP hourly dispatch belongs to the wrong climate or time base");
            var ports=hour.StorageRequest.Sources.Where(x=>x.DeviceId==a.GeneratorId).ToArray();
            Check(ports.Length==1 && ports[0].Type==Tank.SourceType.Other &&
                Near(ports[0].OfferedKwh,0) && ports[0].Authorized &&
                ports[0].MaximumPowerKw+1e-10>=a.Chp100Sup100.UsefulHeatKilowatts,
                "CHP-PORT","One uncharged, authorized physical CHP port with sufficient capacity required");
            var allPumps=hour.StorageRequest.Sources.Where(x=>x.PumpPowerKw>0).Select(x=>x.PumpDeviceId).ToHashSet(StringComparer.Ordinal);
            Check(!a.ChpAuxiliaryDeviceIds.Any(x=>allPumps.Contains(x)) &&
                !a.ChpAuxiliaryDeviceIds.Any(x=>x==a.GeneratorId) &&
                !hour.CarrierReceipts.Any(x=>x.DeviceId==a.GeneratorId),
                "CHP-AUX-OWNER","Duplicate CHP electrical device or fuel receipt");
            var adjusted=hour.StorageRequest with {Sources=hour.StorageRequest.Sources.Select(s=>
                s.DeviceId==a.GeneratorId?s with {OfferedKwh=result.UsefulHeatKilowattHours}:s).ToArray()};
            var receipts=hour.CarrierReceipts.Concat(new[]{new Physical.CarrierReceipt(
                a.GeneratorId,mapped,result.GenerationInputKilowattHours,result.UsefulHeatKilowattHours,
                "EN15316-4-4:2017/M10-8/"+dispatch.ControllerReceipt)}).ToArray();
            transformed.Add(hour with {StorageRequest=adjusted,CarrierReceipts=receipts});
            computed.Add(result);
        }
        var storage=Physical.Run(basePlan with {Hours=transformed});
        var evidence=storage.Hours.Select((h,i)=>
        {
            var accepted=h.Storage.Sources.Single(x=>x.DeviceId==a.GeneratorId).AcceptedKwh;
            Check(Near(accepted,computed[i].UsefulHeatKilowattHours),
                "DISPATCH-CURTAIL","Tank did not accept all CHP heat: upstream M10-8 redispatch required before committing carrier/electricity");
            return new En15316Part44ChpHourlyReceipt(hourlyDispatches[i],accepted,
                basePlan.Storage.PhysicalStorageId+"/H"+i);
        }).ToArray();
        var chp=H5050NativeChpCandidate.Build(basePlan.ZoneId,systemSetId,scenario,
            basePlan.Year,frozen,evidence);
        for(int m=0;m<12;m++)
        {
            var sum=storage.Hours.Where(x=>x.MonthIndex==m).Sum(x=>x.Storage.Sources.Single(y=>y.DeviceId==a.GeneratorId).AcceptedKwh);
            Check(Near(sum,chp.UsefulHeat[m]),"MONTH","CHP input differs from physical tank month");
        }
        return new(storage,chp,Physical.ToH5050Evidence(storage));
    }
}
