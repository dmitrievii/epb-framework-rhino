using System;
using System.Linq;
using System.Collections.Generic;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using U=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43UnifiedRenewables;
using P=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43NativePosting;

var checkedCount=0;
void Check(bool b,string reason) {if(!b) throw new Exception("FAIL "+reason);checkedCount++;}
void Near(double a,double b,string reason) => Check(double.IsFinite(a)&&Math.Abs(a-b)<1e-8,reason);
void Reject(Action action,string reason)
{
    try{action();} catch(InvalidOperationException) {Check(true,reason);return;}
    throw new Exception("NOT REJECTED "+reason);
}
U.RenewableMonth Source(int month,U.EnergyBoundary boundary=U.EnergyBoundary.CollectorToStorageInlet,
    U.RenewableMethod method=U.RenewableMethod.En15316Part43Method3,double amount=30,
    double aux=.3,double storageLoss=0,bool includesStorage=false,string service="HEATING_AND_DHW_UNALLOCATED",string device="SOL01") =>
    new(device,month,method,boundary,amount,aux,storageLoss,includesStorage,
        "STANDARD:EN15316-4-3:2017","SOURCE_STORE_OWNER_SETTLEMENT_PENDING",service);
P.Settlement Receipt(int month,double initial=3,double final=3)=>
    new(Source(month),"ZONE01","STORE01","STANDARD:EN15316-5:STORAGE-CALLBACK",
        20,5,5,initial,final,0,0,"HEATING","AUTHOR:SOL01->ZONE01/HEATING+DHW");
var rows=Enumerable.Range(0,12).Select(m=>Receipt(m)).ToArray();
var posting=P.Prepare("ZONE01",rows);
Near(posting.HeatingKWh.Sum(),240,"heating delivered 12 months");
Near(posting.DhwKWh.Sum(),60,"DHW delivered 12 months");
Near(posting.HeatingAuxiliaryKWh.Sum(),3.6,"source auxiliary is owned once");
Near(posting.DhwAuxiliaryKWh.Sum(),0,"no duplicated auxiliary");
Check(posting.Settlements.Count==12,"all receipts immutable snapshot");
Check(posting.SourceEvidence.Contains("STORAGE_SETTLEMENT"),"boundary evidence");
Near(posting.HeatingKWh[2]+posting.DhwKWh[2]+rows[2].StorageLossKWh,30,"monthly physical closure");
Reject(()=>P.Prepare("OTHER",rows),"foreign zone rejected");
Reject(()=>P.Prepare("ZONE01",rows.Take(11)),"incomplete calendar blocked");
Reject(()=>P.Prepare("ZONE01",rows.Concat(rows.Take(1))),"duplicate device/month blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {StorageOwnerId=""}:r)),"unowned storage blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {StorageEvidence=""}:r)),"storage evidence mandatory");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {ServiceAllocationEvidence=""}:r)),"service evidence mandatory");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {HeatingDeliveredKWh=21}:r)),"energy creation blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {HeatingDeliveredKWh=-1}:r)),"negative energy blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {StorageFinalKWh=4}:r)),"monthly energy creation blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {StorageLossKWh=double.NaN}:r)),"nonfinite storage loss blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==1?r with {StorageInitialKWh=5,CurtailedKWh=2}:r)),"monthly storage continuity blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {AuxiliaryService="BOTH"}:r)),"unassigned pump ownership blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {Source=r.Source with {Method=U.RenewableMethod.H5056SimplifiedMonthly}}:r)),"method switch blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {Source=Source(i,U.EnergyBoundary.PvGrossBeforeNationalUseExport,U.RenewableMethod.En15316Part43Pv6)}:r)),"PV to heat bus blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with {Source=r.Source with {SourceIncludesStorageLoss=true}}:r)),"source loss overlap blocked");

// The F-chart already delivered useful heat after storage. Do not subtract losses
// again or apply any separate storage dynamic state to that output.
P.Settlement M2(int month) => new(Source(month,U.EnergyBoundary.UsefulSolarHeatAfterStorage,
    U.RenewableMethod.En15316Part43Method2,18,.2,4,true,"HEATING"),
    "ZONE01","SOLAR-STORE01","STANDARD:EN15316-4-3:2017/METHOD2",18,0,4,0,0,0,
    0,"HEATING","SOURCE:METHOD2/HEATING");
var m2=Enumerable.Range(0,12).Select(M2).ToArray();
var p2=P.Prepare("ZONE01",m2);
Near(p2.HeatingKWh.Sum(),216,"monthly method2 useful after storage credit");
Near(p2.DhwKWh.Sum(),0,"Method2 not credited to second service");
Near(p2.HeatingAuxiliaryKWh.Sum(),2.4,"Method2 collector pump once");
Reject(()=>P.Prepare("ZONE01",m2.Select((r,i)=>i==0?r with {DhwDeliveredKWh=1,HeatingDeliveredKWh=17}:r)),"Method2 service invariant");
Reject(()=>P.Prepare("ZONE01",m2.Select((r,i)=>i==0?r with {StorageLossKWh=3}:r)),"Method2 source-owned storage loss retained");
Reject(()=>P.Prepare("ZONE01",m2.Select((r,i)=>i==0?r with {StorageFinalKWh=1}:r)),"Method2 cannot invent storage carryover");
Reject(()=>P.Prepare("ZONE01",m2.Select((r,i)=>i==0?r with {Source=r.Source with {SourceIncludesStorageLoss=false}}:r)),"Method2 missing storage ownership blocked");
var dhw=Enumerable.Range(0,12).Select(i=>M2(i) with {Source=Source(i,U.EnergyBoundary.UsefulSolarHeatAfterStorage,U.RenewableMethod.En15316Part43Method2,18,.2,4,true,"DHW"),DhwDeliveredKWh=18,HeatingDeliveredKWh=0,AuxiliaryService="DHW"}).ToArray();
var pd=P.Prepare("ZONE01",dhw);
Near(pd.DhwKWh.Sum(),216,"DHW method2 allowed");
Near(pd.DhwAuxiliaryKWh.Sum(),2.4,"DHW pump not duplicated to heating");
Reject(()=>P.Prepare("ZONE01",dhw.Select((r,i)=>i==0?r with {HeatingDeliveredKWh=1,DhwDeliveredKWh=17}:r)),"DHW service leakage blocked");
Reject(()=>P.Prepare("ZONE01",rows.Select((r,i)=>i==0?r with{Source=r.Source with{ElectricAuxiliaryKWh=-1}}:r)),"negative electric auxiliary blocked");
// Two completely independent physical sources/stores can share a zone but
// one store cannot be closed twice per month as though it has two owners.
var second=m2.Select(r=>r with {Source=r.Source with {DeviceId="SOL02"},StorageOwnerId="STORE02"}).ToArray();
Check(P.Prepare("ZONE01",m2.Concat(second)).Settlements.Count==24,"independent devices allowed");
Reject(()=>P.Prepare("ZONE01",m2.Concat(second.Select(x=>x with{StorageOwnerId="SOLAR-STORE01"}))),"same physical storage double-closed");
Console.WriteLine($"STAGE6C4 NATIVE RENEWABLE POSTING PASS={checkedCount}");
// Stage 6C.5 identity-based storage-loss ownership: no guessed partial split.
var sourceOwner= new H5056SolarStorageLossOwnership("STORE01","DHW-TANK-OTHER",true,true,
    "ZONE_MANAGER:EXHAUSTIVE_SINGLE_TANK_SERVICE_LOSS_IDS");
var hLoss=Enumerable.Repeat(4d,12).ToArray();
var dLoss=Enumerable.Repeat(2d,12).ToArray();
var resolved=H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner,hLoss,dLoss);
Check(resolved.ExcludeHeatingLoss&&!resolved.ExcludeDhwLoss,
    "only physically identical storage loss is excluded, other DHW tank retained");
var both=H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner with {DhwLossOwnerId="STORE01"},hLoss,dLoss);
Check(both.ExcludeHeatingLoss&&both.ExcludeDhwLoss,"same physical combined tank legacy rows both replaced");
var separate=H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner with {HeatingLossOwnerId="BACKUP-STORE"},hLoss,dLoss);
Check(!separate.ExcludeHeatingLoss&&!separate.ExcludeDhwLoss,"different physically identified stores retain national losses");
var zeroLoss=H5056SolarStorageLossReconciliation.Resolve(posting,null,new double[12],new double[12]);
Check(!zeroLoss.ExcludeHeatingLoss&&!zeroLoss.ExcludeDhwLoss,"zero national loss needs no fabricated owner");
Reject(()=>H5056SolarStorageLossReconciliation.Resolve(posting,null,hLoss,dLoss),"unknown national storage owners rejected");
Reject(()=>H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner with {HeatingLossIsSinglePhysicalStore=false},hLoss,dLoss),"mixed heating storage aggregate rejected");
Reject(()=>H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner with {DhwLossIsSinglePhysicalStore=false},hLoss,dLoss),"mixed DHW storage aggregate rejected");
Reject(()=>H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner with {Evidence="UNKNOWN"},hLoss,dLoss),"incomplete storage inventory evidence rejected");
Reject(()=>H5056SolarStorageLossReconciliation.Resolve(posting,sourceOwner,Enumerable.Repeat(double.NaN,12).ToArray(),dLoss),"nonfinite national storage loss rejected");
var physicallyRecovered=rows.Select(r=>r with{StorageRecoverableHeatKWh=1.2}).ToArray();
var recoveredPosting=P.Prepare("ZONE01",physicallyRecovered);
Near(recoveredPosting.RecoverableStorageHeatKWh.Sum(),14.4,"named storage recoverable heat exported exactly once");
Reject(()=>P.Prepare("ZONE01",rows.Select(r=>r with{StorageRecoverableHeatKWh=6})),"recoverable storage heat exceeds total standby loss rejected");
Console.WriteLine($"STAGE6C5 LOSS OWNER RECONCILIATION PASS, combined checks={checkedCount}");

Reject(()=>H5056SolarStorageLossReconciliation.RequireIndependentAuxiliary(resolved,sourceOwner,
    Enumerable.Repeat(1d,12).ToArray(),new double[12]),"same heating storage pump without independently sourced owner rejected");
H5056SolarStorageLossReconciliation.RequireIndependentAuxiliary(resolved,
    sourceOwner with {HeatingStoragePumpIndependentOfCollector=true,IndependentPumpEvidence="ZONE_MANAGER:DISTINCT_SOLAR_AND_STORAGE_PUMP_IDS"},
    Enumerable.Repeat(1d,12).ToArray(),new double[12]);
Check(true,"physically distinct heating storage pump may retain separate national auxiliary");
Reject(()=>H5056SolarStorageLossReconciliation.RequireIndependentAuxiliary(both,sourceOwner,
    new double[12],Enumerable.Repeat(1d,12).ToArray()),"same DHW storage auxiliary without ownership rejected");
