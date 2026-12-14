using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.TechnicalSystems;
using Physical = IVANCALC.Eaw.Grasshopper.Runtime.UnifiedStorageLedgerRuntime;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

int passed=0;
void Yes(bool v,string test){if(!v)throw new Exception("FAILED "+test);passed++;}
void Fail(Action run,string test){try{run();throw new Exception("MISSED "+test);}catch(InvalidOperationException e){if(e.Message.StartsWith("MISSED "))throw;passed++;}}
var rating=new En15316Part48ProductRating(10,6,80,null,10,11,"MANUFACTURER:STOVE","TEST:FUEL");
En15316Part48FrozenHeaterContract Frozen(string id,string circuit)
{
    var authored=new En15316Part48HeaterAuthoring("SYS",id,"ROOM","GAS-ID",
        En15316Part48HeaterFamily.LocalStove,En15316Part48PowerControl.OnOff,
        En15316Part48EvidenceBasis.ManufacturerDeclared,En15316Part48FuelHeatingValueBasis.Net,
        En15316Part48AirMoverOwner.NotApplicable,null,"ZONE_MANAGER:SOURCE","NATIONAL:AT2025",rating,
        Array.Empty<En15316Part48StaticParameter>(),Array.Empty<En15316Part48DedicatedRoomTransfer>(),
        Array.Empty<En15316Part48AuxiliaryDevice>(),
        new En15316Part48WaterConnection(circuit,"WATER_OWNER",2,false,"MANUFACTURER:WATER"));
    return En15316Part48FrozenValidator.Freeze(authored);
}
var frozen=Frozen("STOVE","CIRCUIT");
int n=8760;
var hours=Enumerable.Range(0,n).Select(i=>new En48HourlyGeneratorStep(i,new DateTime(2025,1,1).AddHours(i).Month,
    "STOVE","ROOM",1,1,i==0?1:0,0,i==0?1:0,i==0?1.25:0,i==0?0.05:0,0,false,
    "ISO52016:ROOM:2025:"+i,"CONTROL:"+i)).ToArray();
var monthlyWater=new double[12];monthlyWater[0]=1;
var monthlyFuel=new double[12];monthlyFuel[0]=1.25;
var monthlyAux=new double[12];monthlyAux[0]=0.05;
var generator=new En48NativeHourlyGenerationLedger("SITE",2025,"SYS","ROOM",hours,
    new double[12],new double[12],monthlyWater,monthlyFuel,monthlyAux,new double[12],"SOURCE");
var tank=new Tank.Definition("TANK",Tank.Model.HomogeneousB,1000,1,0.00116,0,1,1,20,80,90,
    new[]{1000d},"ZONE_MANAGER:TANK");
var initial=new Tank.State(new[]{55d});
Tank.Source StovePort()=>new("STOVE",Tank.SourceType.Other,0,70,3,0,null,0,0,true,"ZONE_MANAGER:STOVE_PORT");
Tank.Source BackupPort(int i)=>new("BACKUP",Tank.SourceType.Backup,i==0?1:0,70,3,0,null,0,0,true,"ZONE_MANAGER:BACKUP_PORT");
Tank.Demand Heating(int i)=>new(Tank.ServiceType.Heating,i==0?0.8:0,30,20,3,0,null,"ZONE_MANAGER:HEAT_PORT");
Tank.Demand Dhw(int i)=>new(Tank.ServiceType.Dhw,i==0?0.5:0,45,15,3,0,null,"ZONE_MANAGER:DHW_PORT");
var input=Enumerable.Range(0,n).Select(i=>new Physical.HourInput(
    new Tank.Request(1,new[]{StovePort(),BackupPort(i)},new[]{Heating(i),Dhw(i)},true,0,0),
    i==0?new[]{new Physical.CarrierReceipt("BACKUP",Physical.Carrier.GaseousFuel,1.2,1,"EN15316-4-1:BACKUP")}
    :Array.Empty<Physical.CarrierReceipt>())).ToArray();
var plan=new Physical.Plan(2025,"ROOM","SITE",tank,initial,input,"",0,"ZONE_MANAGER:TOPOLOGY");
var stove=new SharedEn48StorageTransaction.Stove(frozen,"SITE",2025,Physical.Carrier.GaseousFuel,
    "GAS-ID","ZONE_MANAGER:GAS_CARRIER","ZONE_MANAGER:STOVE_PORT");
var binding=new SharedEn48StorageTransaction.Binding("SYS",plan,new[]{stove});
var result=SharedEn48StorageTransaction.Execute(binding,new[]{generator});
Yes(result.Storage.Hours.Count==n,"full 8760 hours");
Yes(result.Storage.HasMixedHeatSources,"two sources one inventory");
Yes(Math.Abs(result.Storage.Months[0].HeatingDeliveredKwh-0.8)<1e-7,"heat service");
Yes(Math.Abs(result.Storage.Months[0].DhwDeliveredKwh-0.5)<1e-7,"DHW service");
Yes(result.Stoves.Count==1,"one stove fuel receipt");
Yes(Math.Abs(result.Stoves[0].FuelKwh-1.25)<1e-7,"EN48 fuel unchanged");
Yes(Math.Abs(result.Stoves[0].AcceptedWaterHeatKwh-1)<1e-7,"EN48 water heat accepted");
Yes(Math.Abs(result.Stoves[0].GeneratorAuxiliaryElectricityKwh-0.05)<1e-7,"EN48 auxiliary separate");
Yes(Math.Abs(result.Storage.Months[0].StartStoredKwh+result.Storage.Months[0].OtherAcceptedKwh+
    result.Storage.Months[0].BackupAcceptedKwh-result.Storage.Months[0].HeatingDeliveredKwh-
    result.Storage.Months[0].DhwDeliveredKwh-result.Storage.Months[0].StorageLossKwh-
    result.Storage.Months[0].EndStoredKwh)<1e-7,"physical monthly first law");
Yes(!result.H5056ServiceCarrierAllocationClosed,"no fictional national service allocation");
Yes(result.H5050PhysicalEvidence.Months[0].DeviceCarrierReceipts.Count==2,"two independent carriers");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{Stoves=new[]{stove,stove}},new[]{generator}),"duplicate stove");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{Stoves=new[]{stove with{FuelId="OTHER"}}},new[]{generator}),"wrong fuel identity");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{Stoves=new[]{stove with{CarrierEvidence="FAKE"}}},new[]{generator}),"no fuel provenance");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{Stoves=new[]{stove with{SourcePortEvidence="OTHER"}}},new[]{generator}),"wrong port evidence");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{ClimateBasis="REFERENCE"}},new[]{generator}),"wrong scenario");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{Year=2024}},new[]{generator}),"wrong calendar");
Fail(()=>SharedEn48StorageTransaction.Execute(binding,new[]{generator,generator}),"duplicate generator ledger");
Fail(()=>SharedEn48StorageTransaction.Execute(binding,new[]{generator with{MonthlyFuelInputKwh=new double[12]}}),"monthly fuel mismatch");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{
    Hours=input.Select((h,i)=>i==0?h with{CarrierReceipts=h.CarrierReceipts.Concat(new[]{new Physical.CarrierReceipt("STOVE",Physical.Carrier.GaseousFuel,1.25,1,"DUPLICATE")}).ToArray()}:h).ToArray()}},new[]{generator}),"double fuel receipt");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{
    Hours=input.Select((h,i)=>i==0?h with{StorageRequest=h.StorageRequest with{Sources=new[]{StovePort() with{OfferedKwh=1},BackupPort(i)}}}:h).ToArray()}},new[]{generator}),"duplicate stove heat");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{
    Hours=input.Select((h,i)=>i==0?h with{StorageRequest=h.StorageRequest with{Sources=new[]{StovePort() with{SupplyC=30},BackupPort(i)}}}:h).ToArray()}},new[]{generator}),"unaccepted water heat");
Fail(()=>SharedEn48StorageTransaction.Execute(binding with{AuthoredPlan=plan with{
    Hours=input.Select((h,i)=>i==0?h with{StorageRequest=h.StorageRequest with{Sources=new[]{StovePort() with{MaximumPowerKw=0.5},BackupPort(i)}}}:h).ToArray()}},new[]{generator}),"insufficient water port capacity");
Console.WriteLine($"Stage6F4R1 shared storage tests {passed}/{passed} PASS");
