using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using S = IVANCALC.Eaw.Orchestration.IntegratedPhysicalClosureAudit;

int passed=0,failed=0;
void Run(string title,Action action){try{action();passed++;}catch(Exception e){failed++;Console.WriteLine($"FAIL {title}: {e}");}}
void Yes(bool x){if(!x)throw new Exception("Expected true");}
void Bad(string title,Action action,string diagnostic)=>Run(title,()=>{try{action();}catch(InvalidOperationException e) when(e.Message.Contains(diagnostic,StringComparison.Ordinal)){return;}throw new Exception("Expected "+diagnostic);});
EawUnifiedStoragePhysicalEvidence Storage(ClimateBasis basis,string tank="tank1",string zone="Z1")
{
    var z=new ZoneId(zone);
    var months=Enumerable.Range(0,12).Select(m=>new EawUnifiedStorageMonthEvidence(m,0,0,0,10,6,3,1,0.2,
        new Dictionary<string,double>{{"GaseousFuel",12},{"Electricity",8}})
    {
        SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"boiler",4},{"heatpump",6}},
        DeviceCarrierReceipts=new[]{new EawUnifiedStorageDeviceCarrierReceipt("boiler","GaseousFuel",12,"EXECUTED:boiler"),new EawUnifiedStorageDeviceCarrierReceipt("heatpump","Electricity",8,"EXECUTED:hp")}
    }).ToArray();
    return new(z,tank,2026,basis,true,months,"ZONE_MANAGER:immutable");
}
Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>> Pair(
    Func<EawUnifiedStoragePhysicalEvidence,EawUnifiedStoragePhysicalEvidence>? modify=null)
{
    var a=Storage(ClimateBasis.Site);var b=Storage(ClimateBasis.Reference);
    if(modify!=null)b=modify(b);
    return new(){{ClimateBasis.Site,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{a.ZoneId,a}}},
                 {ClimateBasis.Reference,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{b.ZoneId,b}}}};
}
var empty=Array.Empty<HourlyDispatchResult>();
Run("exact source-carrier dual reconciliation",()=>{var result=S.Audit(Pair(),empty);Yes(result.PhysicalStorageScenarios==2 && result.DistinctStorageDevices==1 && result.AnnualHeatToSpaceKwh==72 && result.AnnualHeatToDhwKwh==36 && !result.NationalServiceAllocationClosed);});
Run("two climates not additive",()=>{var result=S.Audit(Pair(),empty);Yes(result.AnnualHeatToSpaceKwh==72);});
Run("shared DHW service allocation held",()=>Yes(S.Audit(Pair(),empty).OutstandingSourceBlockers.Contains("SHARED_HEATING_DHW_CARRIER_ALLOCATION_UNPROVEN")));
Run("missing hourly evidence acknowledged",()=>Yes(S.Audit(Pair(),empty).OutstandingSourceBlockers.Contains("HOURLY_ELECTRICAL_EVIDENCE_ABSENT")));
Run("no evidence never closed",()=>{var result=S.Audit(new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),empty);Yes(!result.PhysicalLedgersValidated && !result.NationalServiceAllocationClosed);});
Bad("missing reverse climate",()=>{var a=Storage(ClimateBasis.Site);S.Audit(new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>{{ClimateBasis.Site,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{a.ZoneId,a}}}},empty);},"MISSING_SECOND_CLIMATE");
Bad("wrong frozen topology",()=>S.Audit(Pair(x=>x with{FrozenSourceEvidence="WRONG"}),empty),"CLIMATE_FROZEN_TOPOLOGY");
Bad("wrong tank identity",()=>S.Audit(Pair(x=>x with{PhysicalStorageId="other"}),empty),"CLIMATE_FROZEN_TOPOLOGY");
Bad("wrong calendar",()=>S.Audit(Pair(x=>x with{Year=2027}),empty),"CLIMATE_FROZEN_TOPOLOGY");
Bad("missing final-energy carrier",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{GeneratorCarrierInputsKwh=new Dictionary<string,double>{{"GaseousFuel",12}}}).ToArray()});S.Audit(d,empty);},"CARRIER-BIJECTION");
Bad("extra aggregate fuel carrier",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{GeneratorCarrierInputsKwh=new Dictionary<string,double>{{"GaseousFuel",12},{"Electricity",8},{"Other",1}}}).ToArray()});S.Audit(d,empty);},"CARRIER-BIJECTION");
Bad("shadow unowned carrier receipt",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{DeviceCarrierReceipts=m.DeviceCarrierReceipts.Append(new EawUnifiedStorageDeviceCarrierReceipt("heatpump","Unbilled",2,"FORGED")).ToArray()}).ToArray()});S.Audit(d,empty);},"CARRIER-BIJECTION");
Bad("positive non-solar heat without fuel",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{DeviceCarrierReceipts=m.DeviceCarrierReceipts.Where(r=>r.DeviceId!="heatpump").ToArray(),GeneratorCarrierInputsKwh=new Dictionary<string,double>{{"GaseousFuel",12}}}).ToArray()});S.Audit(d,empty);},"SOURCE-RECEIPT");
Bad("negative initial thermal energy",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{InitialStorageKwh=-1,FinalStorageKwh=-1}).ToArray()});S.Audit(d,empty);},"NEGATIVE-STORAGE");
Bad("tampered heat service balance",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{DhwDeliveredKwh=4}).ToArray()});S.Audit(d,empty);},"CLOSURE");
Bad("duplicate physical tank across zones",()=>{var x=Pair();foreach(var basis in x.Keys.ToArray()){var old=x[basis].Values.Single();var duplicate=old with{ZoneId=new ZoneId("Z2")};x[basis]=new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{old.ZoneId,old},{duplicate.ZoneId,duplicate}};}S.Audit(x,empty);},"DUPLICATE_PHYSICAL_STORAGE");
Bad("duplicated climate zone differs",()=>S.Audit(Pair(x=>x with{ZoneId=new ZoneId("Z2")}),empty),"CLIMATE_ZONE_ROSTER");
Run("zero source carrier is not invented",()=>{var d=Pair(x=>x with{Months=x.Months.Select(m=>m with{SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>(),NonSolarAcceptedKwh=0,HeatingDeliveredKwh=0,DhwDeliveredKwh=0,StorageLossKwh=0,DeviceCarrierReceipts=Array.Empty<EawUnifiedStorageDeviceCarrierReceipt>(),GeneratorCarrierInputsKwh=new Dictionary<string,double>()}).ToArray(),HasMultipleHeatSources=false});var result=S.Audit(d,empty);Yes(result.PhysicalStorageScenarios==2);});

HourlyDispatchResult Electrical()
{
    var data=Enumerable.Repeat(1.0,8760).ToArray();
    var wind=Enumerable.Repeat(0.5,8760).ToArray();
    var monthly=Enumerable.Range(1,12).Select(m=>{
        var n=DateTime.DaysInMonth(2026,m)*24;
        return new H5050UnifiedPhysicalBusMonth($"2026-{m:00}",n,n/2.0,0,0,n/2.0,null,null,null,n/2.0,n/2.0,0);
    }).ToArray();
    var bus=new H5050UnifiedPhysicalBusResult("bus-1",H5050ScenarioKind.RealSiteClimate,
        new[]{"wind1"},Array.Empty<string>(),Array.Empty<string>(),monthly,false,false,"TEST:fixture");
    var devices=new[]{new DeviceHourlyReceipt("wind1",ElectricalBusTechnology.Wind,
        "EN410:fixture","TEST:fixture",HourlyElectricalDispatch.Digest(wind),wind)};
    var request=new HourlyBusInput(H5050ScenarioKind.RealSiteClimate,"bus-1",2026,data,
        "TEST:load",HourlyElectricalDispatch.Digest(data),devices,null,
        HourlyElectricalDispatch.Policy,"TEST:owner");
    return HourlyElectricalDispatch.Calculate(bus,request);
}
var electricity=Electrical();
HourlyDispatchResult[] ElecPair()=>new[]{electricity,electricity with{Scenario=H5050ScenarioKind.RealReferenceClimate}};
Run("complete independent thermal and electrical ledgers",()=>{
    var result=S.Audit(Pair(),ElecPair());
    Yes(result.PhysicalLedgersValidated && !result.NationalServiceAllocationClosed &&
        result.CompleteHourlyElectricalScenarios==2 && result.AnnualElectricalDemandKwh==8760 &&
        result.AnnualElectricalGenerationKwh==4380);
});
Bad("hourly electrical tamper after first-law computation",()=>{
    var h=electricity.Hours.ToArray();h[0]=h[0] with{GridImportKilowattHours=0};
    S.Audit(Pair(),new[]{electricity with{Hours=h},ElecPair()[1]});
},"ELECTRICAL_HOURLY_FIRST_LAW");
Bad("monthly electrical tamper after calculation",()=>{
    var m=electricity.Months.ToArray();m[0]=m[0] with{Wind=m[0].Wind+20};
    S.Audit(Pair(),new[]{electricity with{Months=m},ElecPair()[1]});
},"ELECTRICAL_MONTHLY_FIRST_LAW");
Bad("battery SOC falsified",()=>{
    S.Audit(Pair(),new[]{electricity with{FinalBatteryKilowattHours=20},ElecPair()[1]});
},"BATTERY_FINAL");
Bad("only one electrical climate",()=>S.Audit(Pair(),new[]{electricity}),"ELECTRICAL_CLIMATE_PAIR");
Bad("duplicate SITE electrical climate",()=>S.Audit(Pair(),new[]{electricity,electricity}),"ELECTRICAL_OWNERSHIP");
Bad("cross-domain thermal/electrical years differ",()=>{
    var p=Pair(x=>x with{Year=2025});
    var site=p[ClimateBasis.Site].Values.Single();
    p[ClimateBasis.Site]=new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{site.ZoneId,site with{Year=2025}}};
    S.Audit(p,ElecPair());
},"CROSS_DOMAIN_CALENDAR");
Run("national wind credit remains forbidden",()=>Yes(!S.Audit(Pair(),ElecPair()).NationalServiceAllocationClosed));
Console.WriteLine($"Stage7 integrated physical audit {passed}/{passed+failed} PASS");return failed==0?0:1;
