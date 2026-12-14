using System;
using System.Collections.Generic;
using System.Linq;
using O = IVANCALC.Eaw.Orchestration;
using N = IVANCALC.Eaw.Normative.At2025.H5056_1;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static partial class UnifiedStorageLedgerRuntime
{
    /// <summary>Explicit control intent for one generator charge, not attribution of later
    /// mixed-store withdrawals. A label must belong to an independently authorized port command.</summary>
    public sealed record HourlyChargingPurpose(int HourIndex,string GeneratorId,Tank.ServiceType Service,string ControlEvidence);
    public sealed record ChargingDuty(int Month,string GeneratorId,double HeatingChargeKwh,double DhwChargeKwh);
    public sealed record BuildingCoupledSettlement(MaterializedBoundary Materialization,CoupledNationalSettlement Coupled,
        IReadOnlyList<ChargingDuty> ChargingDuties)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<ControlledChargeMonth>? ControlAudit {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<TemperatureChargeMonth>? TemperatureAudit {get;init;}
        public IReadOnlyList<NationalAuxiliaryMonth>? NationalAuxiliaryAudit {get;init;}
        public bool NationalPostingAdmitted=>false;
    }

    /// <summary>REF7V restricted integrated route: installed building -> native monthly service boundary
    /// and temperature classes -> converged storage -> explicit controller charging purpose -> existing
    /// national conversion. Temperatures and auxiliary boundaries of the charging converters are still
    /// independently supplied. The charging purposes are not evidence of final source-to-service use.
    /// This API never activates the statutory scenario materializer.</summary>
    public static BuildingCoupledSettlement RunFromBuildingWithChargingPurpose(O.EawCalculationRequest request,Plan plan,
        IReadOnlyList<string> replacedStorageIds,IReadOnlyList<HourlyChargingPurpose> purposeSchedule,
        Func<MaterializedBoundary,IReadOnlyList<ChargingDuty>,O.H5056NationalStorageConversionPlan> equipmentAuthority,
        double toleranceKwh=1e-6,int maximumIterations=40)
        => RunFromBuildingChargingCore(request,plan,replacedStorageIds,purposeSchedule,equipmentAuthority,toleranceKwh,maximumIterations,null);

    private static BuildingCoupledSettlement RunFromBuildingChargingCore(O.EawCalculationRequest request,Plan plan,
        IReadOnlyList<string> replacedStorageIds,IReadOnlyList<HourlyChargingPurpose> purposeSchedule,
        Func<MaterializedBoundary,IReadOnlyList<ChargingDuty>,O.H5056NationalStorageConversionPlan> equipmentAuthority,
        double toleranceKwh,int maximumIterations,
        Func<Dictionary<(int,string),HourlyChargingPurpose>,Func<int,Tank.State,Tank.Request,Tank.Request>>? controller,bool allowExternalAirDrive=false,
        Func<Series,int,(double Heating,double Dhw)>? pumpRoomGain=null,
        Func<MaterializedBoundary,O.H5056NationalStorageConversionPlan,O.H5056NationalStorageConversionPlan>? temperatureAuthority=null,bool resolveNationalBoundary=false)
    {
        ArgumentNullException.ThrowIfNull(request);ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(purposeSchedule);ArgumentNullException.ThrowIfNull(equipmentAuthority);
        var materialized=MaterializeBuildingServiceBoundary(request,plan.Year,plan.Storage.PhysicalStorageId,replacedStorageIds,resolveNationalBoundary);
        Check(materialized.HeatPumpCalendar is {Count:12},"REF7V-CLASSES","executed native heat-pump classes required for this route");
        var def=request.HeatingDhwDefinitions.Single();
        var primary=def.NativeGeneratorIdentity;var secondary=def.PhysicalHeatPumpServices?.SecondaryBoiler;
        Check(primary is not null&&secondary is not null&&primary.GeneratorId!=secondary.GeneratorId,
            "REF7V-PLANT","installed physical HP and secondary boiler identities required");
        var devices=new[]{primary!.GeneratorId,secondary!.GeneratorId};
        var purposes=new Dictionary<(int,string),HourlyChargingPurpose>();
        foreach(var p in purposeSchedule){
            Check(p is not null&&p.HourIndex>=0&&p.HourIndex<plan.Hours.Count&&devices.Contains(p.GeneratorId,StringComparer.Ordinal)&&
                Enum.IsDefined(p.Service)&&!string.IsNullOrWhiteSpace(p.ControlEvidence)&&
                purposes.TryAdd((p.HourIndex,p.GeneratorId),p),"REF7V-PURPOSE","unknown, duplicate or unproven charging command");
        }
        var coupled=RunCoupledCore(plan,materialized.Boundary,toleranceKwh,maximumIterations,controller?.Invoke(purposes),pumpRoomGain);
        var series=coupled.Trajectory;
        var heat=new double[12,2];var water=new double[12,2];
        foreach(var hour in series.Hours){
            foreach(var src in hour.Storage.Sources.Where(x=>x.Type!=Tank.SourceType.Solar)){
                var j=Array.IndexOf(devices,src.DeviceId);
                Check(j>=0,"REF7V-PURPOSE","unowned non-solar source in storage trajectory");
                if(src.AcceptedKwh==0)continue;
                Check(purposes.TryGetValue((hour.Index,src.DeviceId),out var purpose),"REF7V-PURPOSE","accepted heat has no exclusive charging command");
                Check(j!=1||purpose!.Service==Tank.ServiceType.Heating,"REF7V-PURPOSE","existing secondary contract authorizes heating charging only");
                if(purpose!.Service==Tank.ServiceType.Heating)heat[hour.MonthIndex,j]+=src.AcceptedKwh;
                else water[hour.MonthIndex,j]+=src.AcceptedKwh;
            }
        }
        var duties=Array.AsReadOnly(Enumerable.Range(0,12).SelectMany(m=>Enumerable.Range(0,2)
            .Select(j=>new ChargingDuty(m+1,devices[j],heat[m,j],water[m,j]))).ToArray());
        var conversion=equipmentAuthority(materialized,duties);
        Check(conversion is not null&&conversion.HeatPump is not null&&conversion.Boiler is not null&&
            conversion.HeatPump.GeneratorId==devices[0]&&conversion.Boiler.GeneratorId==devices[1]&&
            conversion.HeatPump.Months is {Count:12}&&conversion.Boiler.Months is {Count:12}&&
            conversion.HeatPump.NominalKw==def.GeneratorClassification?.NominalPowerKilowatts&&
            conversion.HeatPump.Services==(def.PhysicalHeatPumpServices! with{SecondaryBoiler=null})&&
            conversion.Boiler.Selector==secondary.Selector&&conversion.Boiler.Modulating==secondary.Modulating&&
            Near(conversion.HeatPump.QualityFactor,materialized.HeatPumpQualityFactor!.Value),
            "REF7V-EQUIPMENT","conversion must preserve installed generator identity, technology and rating");
        // Check the independently supplied conversion plan against committed command duties
        // and native climate. Never silently overwrite or correct a mismatching plan.
        for(int i=0;i<12;i++){
            var h=conversion!.HeatPump!.Months[i];var b=conversion.Boiler!.Months[i];var c=materialized.HeatPumpCalendar![i];
            Check(h is not null&&b is not null&&h.Calendar is not null&&Near(h.HeatingChargeKwh,heat[i,0])&&Near(h.DhwChargeKwh,water[i,0])&&
                Near(b.HeatingChargeKwh,heat[i,1])&&Near(b.DhwChargeKwh,water[i,1])&&
                h.HeatingDays==c.HeatingDays&&b.HeatingDays==c.HeatingDays&&b.UsageDays==0&&Near(b.OutdoorC,c.OutdoorMeanC)&&
                h.Calendar.Count==c.Classes.Count&&h.Calendar.All(kv=>c.Classes.TryGetValue(kv.Key,out var value)&&value==kv.Value),
                "REF7V-CHARGE-CALENDAR","conversion changed committed command duties or the executed climate calendar");
        }
        var resolved=temperatureAuthority is null?conversion!:temperatureAuthority(materialized,conversion!);
        var settled=SettleNationalMonthly(plan,series,_=>resolved,false,allowExternalAirDrive);
        return new(materialized,new(coupled.Balance,settled),duties);
    }
}
