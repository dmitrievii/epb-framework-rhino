using System;
using System.Collections.Generic;
using System.Linq;
using L=IVANCALC.Eaw.Grasshopper.Runtime.UnifiedStorageLedgerRuntime;
using S=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;
int n=0;
void Yes(bool condition,string name){if(!condition)throw new Exception("FAIL "+name);n++;}
void Near(double actual,double expected,string name)
    =>Yes(double.IsFinite(actual)&&Math.Abs(actual-expected)<=1e-7*Math.Max(1,Math.Abs(expected)),name+" actual="+actual+" expected="+expected);
void Reject(Action action,string marker)
{
    try{action();throw new Exception("UNEXPECTED ACCEPT "+marker);}
    catch(InvalidOperationException ex){Yes(ex.Message.Contains(marker,StringComparison.Ordinal),marker);}
}
var d=new S.Definition("STORAGE_TEST_HYBRID",S.Model.HomogeneousB,1000,1,.00116,2,1,1,20,70,95,new[]{1000.0},"ZM:physical-tank");
var state=new S.State(new[]{40.0});
var hp=new S.Source("HP_TEST",S.SourceType.Other,.5,70,2,0,1000,.1,1,true,"HP:hourly") {PumpDeviceId="PUMP_HP"};
var boiler=new S.Source("BOILER_TEST",S.SourceType.Backup,.7,90,2,0,null,.05,1,true,"BOILER:hourly") {PumpDeviceId="PUMP_BOILER"};
var heat=new S.Demand(S.ServiceType.Heating,.4,35,25,2,0,null,"ZM:heating-circuit");
var dhw=new S.Demand(S.ServiceType.Dhw,.3,36,10,2,0,null,"ZM:dhw-circuit");
var year=2025;
var inputs=new List<L.HourInput>();
for(int h=0;h<8760;h++)
{
    var s1=hp with{OfferedKwh=(h%24>6&&h%24<20)?.5:0};
    var s2=boiler with{OfferedKwh=(h%24<=6||h%24>=20)?.7:0};
    var req=new S.Request(1,new[]{s1,s2},new[]{heat,dhw},true,.5,.25);
    var result=S.Step(d,state,req);
    var acceptedHp=result.Sources.Single(x=>x.DeviceId=="HP_TEST").AcceptedKwh;
    var acceptedBoiler=result.Sources.Single(x=>x.DeviceId=="BOILER_TEST").AcceptedKwh;
    var receipt=new[]{new L.CarrierReceipt("HP_TEST",L.Carrier.Electricity,acceptedHp/3,acceptedHp,"TEST:independently reconciled HP"),
        new L.CarrierReceipt("BOILER_TEST",L.Carrier.GaseousFuel,acceptedBoiler/.9,acceptedBoiler,"TEST:independently reconciled fuel")};
    inputs.Add(new(req,receipt));state=result.EndState;
}
var plan=new L.Plan(year,"ZONE_A","SITE",d,new S.State(new[]{40.0}),inputs,"",65,"ZM:SOURCE_TOPOLOGY_FROZEN");
var run=L.Run(plan);
Yes(run.Hours.Count==8760,"year hours");
Yes(run.Months.Count==12,"12 monthly reconciliations");
Yes(run.Months.All(x=>x.PhysicalStorageId==d.PhysicalStorageId),"single physical storage owner");
Yes(run.Months.Any(x=>x.BackupAcceptedKwh>0)&&run.Months.Any(x=>x.OtherAcceptedKwh>0),"HP and boiler heat both accepted");
Yes(run.HasMixedHeatSources,"mixing across hours is still mixing");
Near(run.AnnualResidualKwh,0,"annual thermal closure");
Near(run.Months.Sum(x=>x.HeatingDeliveredKwh),run.Hours.Sum(x=>x.Storage.HeatingDeliveredKwh),"heating ledger");
Near(run.Months.Sum(x=>x.DhwDeliveredKwh),run.Hours.Sum(x=>x.Storage.DhwDeliveredKwh),"DHW ledger");
Near(run.Months.Sum(x=>x.GeneratorAndStoragePumpElectricityKwh),run.Hours.Sum(x=>x.Storage.AuxiliaryElectricityKwh),"pump once");
Near(run.Months.Sum(x=>x.CarrierInputsKwh[L.Carrier.Electricity]),run.Hours.Sum(x=>x.CarrierReceipts.First().FinalInputKwh),"HP carrier");
Near(run.Months.Sum(x=>x.CarrierInputsKwh[L.Carrier.GaseousFuel]),run.Hours.Sum(x=>x.CarrierReceipts.Last().FinalInputKwh),"boiler carrier");
Near(run.Months.Sum(x=>x.StartStoredKwh-x.EndStoredKwh+x.OtherAcceptedKwh+x.BackupAcceptedKwh-x.HeatingDeliveredKwh-x.DhwDeliveredKwh-x.StorageLossKwh),0,"monthly residual");
Reject(()=>L.RequireNoUnprovenSolarPosting(run,d.PhysicalStorageId),"DOUBLE-POST");
L.RequireNoUnprovenSolarPosting(run,"ANOTHER_STORAGE");Yes(true,"separate tank does not block");
var badReceipt=inputs.ToArray();
badReceipt[0]=badReceipt[0] with{CarrierReceipts=new[]{badReceipt[0].CarrierReceipts[0] with{AcceptedGeneratorHeatKwh=50},badReceipt[0].CarrierReceipts[1]}};
Reject(()=>L.Run(plan with{Hours=badReceipt}),"CARRIER-HEAT");
var badTopology=inputs.ToArray();
badTopology[1]=badTopology[1] with{StorageRequest=badTopology[1].StorageRequest with{DhwFirst=false}};
Reject(()=>L.Run(plan with{Hours=badTopology}),"TOPOLOGY");
var missing=inputs.ToArray();
missing[0]=missing[0] with{CarrierReceipts=Array.Empty<L.CarrierReceipt>()};
// First hour has a non-solar receipt; accepted non-solar generation must be explicitly billed.
Reject(()=>L.Run(plan with{Hours=missing}),"CARRIER-MISSING");
Reject(()=>L.Run(plan with{ClimateBasis="UNSPECIFIED"}),"FROZEN");
Reject(()=>L.Run(plan with{Hours=inputs.Take(24).ToArray()}),"CALENDAR");
var otherTank=new S.Definition("STORAGE_B",S.Model.HomogeneousB,1000,1,.00116,0,1,1,20,70,95,new[]{1000.0},"ZM:other");
Reject(()=>L.Run(plan with{Storage=otherTank,InitialState=new S.State(new[]{40.0}),Hours=inputs.Take(24).ToArray()}),"CALENDAR");
// Independent repeated 168 h stratified example is tested at Stage 6C6. Here verify the
// annual shared source-neutral contract accepts an explicitly frozen stratified topology.
var a=d with{Method=S.Model.StratifiedA,LayerVolumesL=new[]{200.0,300.0,500.0}};
var ahp=hp with{LayerIndex=0,SupplyC=80};
var aboiler=boiler with{LayerIndex=1,SupplyC=88};
var aheat=heat with{LayerIndex=2,ExchangerUaWK=1200};
var adhw=dhw with{LayerIndex=2,MinimumOutletC=40};
var initialA=new S.State(new[]{35.0,40.0,50.0});
var aInputs=new List<L.HourInput>();var aState=initialA;
for(int h=0;h<8760;h++)
{
    var sr=new[]{ahp with{OfferedKwh=h%24>=7&&h%24<19?.35:0},aboiler with{OfferedKwh=h%24<7||h%24>=19?.55:0}};
    var r=new S.Request(1,sr,new[]{aheat,adhw},true,.5,0);
    var o=S.Step(a,aState,r);
    var hh=o.Sources.Single(x=>x.DeviceId=="HP_TEST").AcceptedKwh;
    var bb=o.Sources.Single(x=>x.DeviceId=="BOILER_TEST").AcceptedKwh;
    aInputs.Add(new(r,new[]{new L.CarrierReceipt("HP_TEST",L.Carrier.Electricity,hh/3,hh,"TEST:A-HP"),
      new L.CarrierReceipt("BOILER_TEST",L.Carrier.GaseousFuel,bb/.9,bb,"TEST:A-boiler")}));
    aState=o.EndState;
}
var arun=L.Run(plan with{Storage=a,InitialState=initialA,Hours=aInputs});
Yes(arun.Hours.Count==8760,"stratified full year");
Near(arun.AnnualResidualKwh,0,"stratified year first law");
Yes(arun.HasMixedHeatSources,"stratified mixed source no split");
var evidence=L.ToH5050Evidence(run);
evidence.Validate();
Yes(evidence.Months.Count==12&&evidence.HasMultipleHeatSources,"H5050 typed mixed-source evidence");
Near(evidence.Months.Sum(x=>x.SolarAcceptedKwh),0,"H5050 no invented solar heat");
Near(evidence.Months.Sum(x=>x.NonSolarAcceptedKwh),run.Months.Sum(x=>x.OtherAcceptedKwh+x.BackupAcceptedKwh),"H5050 source-neutral transfer");
Yes(evidence.Months.All(m=>m.GeneratorCarrierInputsKwh.ContainsKey("GaseousFuel")),"H5050 documented carrier identities");
Reject(()=>L.ToH5050Evidence(run with{ClimateBasis="UNCERTAIN"}),"CLIMATE");
var wrongOrder=evidence.Months.ToArray();
wrongOrder[0]=wrongOrder[0] with{MonthIndex=8};
Reject(()=>(evidence with{Months=wrongOrder}).Validate(),"ORDER");
var wrongClosure=evidence.Months.ToArray();
wrongClosure[0]=wrongClosure[0] with{HeatingDeliveredKwh=wrongClosure[0].HeatingDeliveredKwh+10};
Reject(()=>(evidence with{Months=wrongClosure}).Validate(),"CLOSURE");
var wrongCarryover=evidence.Months.ToArray();
wrongCarryover[1]=wrongCarryover[1] with{InitialStorageKwh=wrongCarryover[1].InitialStorageKwh+.5,FinalStorageKwh=wrongCarryover[1].FinalStorageKwh+.5};
Reject(()=>(evidence with{Months=wrongCarryover}).Validate(),"CONTINUITY");
var requestType=typeof(IVANCALC.Eaw.Orchestration.EawCalculationRequest);
Yes(requestType.GetProperty("NativeUnifiedStorageEvidenceByClimate") is not null,"H5050 request native physical evidence field");
Yes(evidence.Months.All(m=>m.DeviceCarrierReceipts.Any(r=>r.DeviceId=="HP_TEST"&&r.Carrier=="Electricity") &&
    m.DeviceCarrierReceipts.Any(r=>r.DeviceId=="BOILER_TEST"&&r.Carrier=="GaseousFuel")),"C8 per-generator monthly receipts");
Near(evidence.Months.Sum(m=>m.DeviceCarrierReceipts.Where(r=>r.DeviceId=="HP_TEST").Sum(r=>r.FinalInputKwh)),
    run.Months.Sum(m=>m.CarrierInputsKwh[L.Carrier.Electricity]),"C8 exact HP electricity");
Near(evidence.Months.Sum(m=>m.DeviceCarrierReceipts.Where(r=>r.DeviceId=="BOILER_TEST").Sum(r=>r.FinalInputKwh)),
    run.Months.Sum(m=>m.CarrierInputsKwh[L.Carrier.GaseousFuel]),"C8 exact boiler gas");
var carrierTamper=evidence.Months.ToArray();
carrierTamper[0]=carrierTamper[0] with{DeviceCarrierReceipts=carrierTamper[0].DeviceCarrierReceipts.Select(x=>
    x.DeviceId=="HP_TEST" ? x with { FinalInputKwh=x.FinalInputKwh+1.0 } : x).ToArray()};
Reject(()=>(evidence with{Months=carrierTamper}).Validate(),"CARRIER-TOTAL");
Yes(requestType.GetProperty("NativeUnifiedStorageAtomicBindingsByClimate") is not null,
    "C8 explicit opt-in source-exact native posting contract");
Console.WriteLine($"PASS {n}/{n} Stage6C7/6C8 independent assertions (plus two 8760-hour first-law ledgers)");

// REF7R: the same physical tank accepts actual Method 3 collector output and two
// independently offered generator streams. Conversion data below are explicit test
// COP/efficiency values, not national generator equations or an installed device rating.
var ref7rStart=n;int ref7vChecks=0;
int ref7tNativeChecks=0;
int ref7uChecks=0;
var col=IVANCALC.Epb.Core.TechnicalSystems.En15316Part43FrozenContractValidator.Freeze(new(
 "COL_TEST",IVANCALC.Epb.Core.TechnicalSystems.En15316Part43SourceKind.SolarThermal,
 IVANCALC.Epb.Core.TechnicalSystems.En15316Part43Method.SolarThermalHourlyCollectorStorage,"ROOF_TEST",4,
 "PRODUCT:TEST_COEFFICIENTS","HOURLY:SYNTHETIC_TEST","ZONE_A","HEATING_AND_DHW",d.PhysicalStorageId,
 Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:REF7R_FIXTURE"));
var collector=new IVANCALC.Epb.Core.TechnicalSystems.En15316Part43HourlySolar.Input(col,"OUT",20,10,500,2,2,.75,.95,3.5,.01,.05,4186,40,5,8,30,0,.4);
var solarPort=new S.Source("COL_TEST",S.SourceType.Solar,0,80,4,0,null,0,0,true,"SOLAR:explicit fixture");
foreach(var climate in new[]{"REFERENCE","SITE"})
{
 var forcing=Enumerable.Range(0,8760).Select(h=>new L.HourInput(
  new S.Request(1,new[]{solarPort,hp with{OfferedKwh=h%24 is >=8 and <17 ?.25:.4,PumpOperatingHours=1},boiler with{OfferedKwh=h%24 is >=8 and <17 ?.15:.4,PumpOperatingHours=1}},
   new[]{heat,dhw},true,0,0),Array.Empty<L.CarrierReceipt>(),collector with{
     PlaneIrradianceWm2=h%24 is >=8 and <17 ? (climate=="REFERENCE"?800:650):0,
     OutsideAirTemperatureC=climate=="REFERENCE"?20:15})).ToArray();
 var shared=plan with{ClimateBasis=climate,Hours=forcing,SolarCollectorId="COL_TEST",CollectorSupplyC=80,Storage=d with{SetC=55},InitialState=new S.State(new[]{45d})};
 int calls=0;
 IReadOnlyList<L.CarrierReceipt> Settle(int h,S.StepResult step){if(h!=calls++)throw new Exception("REF7R duplicate or unordered committed receipt callback");return step.Sources.Where(x=>x.Type!=S.SourceType.Solar).Select(x=>new L.CarrierReceipt(x.DeviceId,x.DeviceId=="HP_TEST"?L.Carrier.Electricity:L.Carrier.GaseousFuel,x.AcceptedKwh/(x.DeviceId=="HP_TEST"?3:.9),x.AcceptedKwh,"FIXTURE:explicit conversion ratio after commit")).ToArray();}
 var r=L.RunWithCommittedCarrierSettlement(shared,Settle);
 Yes(calls==8760&&r.Hours.Count==8760,"complete single transaction calendar");
 Yes(r.HasMixedHeatSources&&r.Months.Sum(x=>x.SolarAcceptedKwh)>0&&r.Months.Sum(x=>x.OtherAcceptedKwh)>0&&r.Months.Sum(x=>x.BackupAcceptedKwh)>0,"three active independent sources");
 Yes(r.Months.Sum(x=>x.HeatingDeliveredKwh)>0&&r.Months.Sum(x=>x.DhwDeliveredKwh)>0,"both service outputs");
 Near(r.AnnualResidualKwh,0,"shared tank annual closure");
 Yes(r.Hours.All(x=>Math.Abs(x.Storage.EnergyResidualKwh)<1e-7),"all hourly first-law closures");
 var ev=L.ToH5050Evidence(r);ev.Validate();
 Yes(ev.HasMultipleHeatSources&&ev.Months.All(x=>x.SourceAcceptedHeatByDeviceKwh.Count==3),"source-neutral annual evidence with three source IDs");
 Reject(()=>L.RequireNoUnprovenSolarPosting(r,d.PhysicalStorageId),"DOUBLE-POST");
 foreach(var m in r.Months)Console.WriteLine($"REF7R_SHARED_MONTH,{climate},{m.MonthIndex+1},{m.StartStoredKwh:R},{m.EndStoredKwh:R},{m.SolarAcceptedKwh:R},{m.OtherAcceptedKwh:R},{m.BackupAcceptedKwh:R},{m.HeatingDeliveredKwh:R},{m.DhwDeliveredKwh:R},{m.UnmetHeatingKwh:R},{m.UnmetDhwKwh:R},{m.StorageLossKwh:R},{m.GeneratorAndStoragePumpElectricityKwh:R},{m.CarrierInputsKwh[L.Carrier.Electricity]:R},{m.CarrierInputsKwh[L.Carrier.GaseousFuel]:R},{m.ResidualKwh:R}");
 // REF7T: same thermal plan, but no provisional compressor or boiler energy.
 // Fractions below are DECLARED fixture charging duties, not an inferred physical service split.
 var ref7tNativeStart=n;
 IVANCALC.Eaw.Orchestration.H5056NationalStorageConversionPlan Allocate(IReadOnlyList<L.MonthlyAcceptedHeat> accepted){
  var hpMonths=accepted.Select(m=>{var q=m.ByDeviceKwh["HP_TEST"];var days=DateTime.DaysInMonth(year,m.Month);return new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.HeatPumpMonth(q,q*.6,q*.4,days,35,45,new Dictionary<(int,int),int>{{(climate=="REFERENCE"?5:3,climate=="REFERENCE"?5:3),days*24}});}).ToArray();
  var bMonths=accepted.Select(m=>{var q=m.ByDeviceKwh["BOILER_TEST"];var days=DateTime.DaysInMonth(year,m.Month);return new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.BoilerMonth(q,q*.6,q*.4,days,days,35,climate=="REFERENCE"?5:3,45);}).ToArray();
  var hi=new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.HeatPumpInput("HP_TEST",d.PhysicalStorageId,year,new("AIR",IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir){PartLoadPolicy=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,SourceAuxiliary=new("AIR",3,false,0,0)},12,.36,20,1000,true,"TEST independently declared 60/40 charging duty",hpMonths);
  var bi=new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.BoilerInput("BOILER_TEST",d.PhysicalStorageId,year,new(IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18FuelClass.Gaseous,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18BoilerFamily.Condensing,2022,12),true,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056BoilerPlacement.Conditioned,1000,3,100,21,20,55,24,1.11,"TEST independently declared 60/40 charging duty",bMonths);
  return new(hi,bi,0);
 }
 var native=L.RunWithNationalMonthlySettlement(shared,Allocate);
 Yes(native.ThermalHours==8760,"REF7T national settlement full calendar");Near(native.ThermalResidualKwh,0,"REF7T physical closure");
 var nr=native.Evidence;nr.Validate();
 var climateBasis=climate=="REFERENCE"?IVANCALC.Eaw.Core.Model.ClimateBasis.Reference:IVANCALC.Eaw.Core.Model.ClimateBasis.Site;
 var nativeHp=IVANCALC.Eaw.Orchestration.H5056SharedStorageNationalConversion.PrepareHeatPump(nr,climateBasis,native.ConversionPlan.HeatPump);
 var nativeBoiler=IVANCALC.Eaw.Orchestration.H5056SharedStorageNationalConversion.PrepareBoiler(nr,climateBasis,native.ConversionPlan.Boiler);
 for(int i=0;i<12;i++){
   var m=nr.Months[i];var old=r.Months[i];var h=nativeHp[i];var b=nativeBoiler[i];
   Yes(m.ServiceBoundaryMeasured,"REF7T explicit boundary receipt");
   Near(m.NonSolarAcceptedKwh,old.OtherAcceptedKwh+old.BackupAcceptedKwh,"REF7T same accepted heat");
   Near(m.SolarAcceptedKwh,old.SolarAcceptedKwh,"REF7T same solar");
   Near(m.FinalStorageKwh,old.EndStoredKwh,"REF7T same stored energy");
   Near(m.HeatingDeliveredKwh,old.HeatingDeliveredKwh,"REF7T same heating delivered");
   Near(m.DhwDeliveredKwh,old.DhwDeliveredKwh,"REF7T same DHW delivered");
   Near(m.GeneratorCarrierInputsKwh["Electricity"],h.HeatingDriveKwh+h.DhwDriveKwh,"REF7T native HP electricity");
   Near(m.GeneratorCarrierInputsKwh["GaseousFuel"],b.FuelKwh,"REF7T native boiler fuel");
   Near(m.GeneratorCarrierInputsKwh.Values.Sum()+h.EnvironmentalHeatKwh+m.SolarAcceptedKwh,m.HeatingDeliveredKwh+m.DhwDeliveredKwh+m.StorageLossKwh+m.FinalStorageKwh-m.InitialStorageKwh+b.HeatingLossKwh+b.DhwLossKwh,"REF7T joint first law");
   Console.WriteLine($"REF7T_NATIVE_MONTH,{climate},{i+1},{m.SolarAcceptedKwh:R},{h.HeatingChargeKwh+h.DhwChargeKwh:R},{b.HeatingChargeKwh+b.DhwChargeKwh:R},{h.HeatingDriveKwh+h.DhwDriveKwh:R},{h.EnvironmentalHeatKwh:R},{b.FuelKwh:R},{b.HeatingLossKwh+b.DhwLossKwh:R},{m.HeatingDeliveredKwh:R},{m.DhwDeliveredKwh:R},{m.StorageLossKwh:R},{m.FinalStorageKwh-m.InitialStorageKwh:R}");
 }
 ref7tNativeChecks+=n-ref7tNativeStart;
 var uStart=n;
 var boundary=new L.BuildingServiceBoundary(shared.ZoneId,climate,year,d.PhysicalStorageId,"TEST independent monthly service boundary",
   Enumerable.Range(0,12).Select(i=>{var hours=DateTime.DaysInMonth(year,i+1)*24;return new L.BuildingServiceMonth(i,.4*hours,0,2,0,0,0,0,.3*hours,0,0,0,0);}).ToArray());
 var coupledPlan=shared with{Hours=shared.Hours.Select(x=>x with{StorageRequest=x.StorageRequest with{RoomLossFraction=.5}}).ToArray()};
 var coupled=L.RunCoupledBuildingStorage(coupledPlan,boundary);
 Yes(coupled.Iterations>1 && coupled.ThermalTransactions==8760*coupled.Iterations,"REF7U genuine thermal replay");
 Yes(!coupled.NationalPostingAdmitted,"REF7U no inferred service conversion");
 Yes(coupled.MaximumRecoveryResidualKwh<=1e-6 && coupled.MaximumDemandResidualKwh<=1e-6,"REF7U residuals");
 foreach(var m in coupled.Months){
   var b=boundary.Months[m.MonthIndex];var gamma=m.RecoveryCalculatedKwh/b.TransferTimesHeatingFractionKwh;
   var eta= (1+gamma)/(1+gamma+gamma*gamma);
   Near(m.HeatingRequestedKwh,b.TransferTimesHeatingFractionKwh-eta*m.RecoveryCalculatedKwh,"REF7U independent useful heating");
   Near(m.DhwRequestedKwh,b.UsefulDhwKwh,"REF7U independent DHW");
   Near(m.HeatingDeliveredKwh,m.HeatingRequestedKwh,"REF7U heating delivered");
   Near(m.DhwDeliveredKwh,m.DhwRequestedKwh,"REF7U DHW delivered");
   Near(m.RecoveryCalculatedKwh,.5*m.StorageLossKwh,"REF7U recovery owner");
   Near(m.SolarAcceptedKwh+m.NonSolarAcceptedKwh,m.HeatingDeliveredKwh+m.DhwDeliveredKwh+m.StorageLossKwh+m.DeltaStoredKwh,"REF7U first law");
   Console.WriteLine($"REF7U_MONTH,{climate},{m.MonthIndex+1},{b.TransferTimesHeatingFractionKwh:R},{m.HeatingRequestedKwh:R},{m.DhwRequestedKwh:R},{m.RecoveryUsedKwh:R},{m.RecoveryCalculatedKwh:R},{m.HeatingDeliveredKwh:R},{m.DhwDeliveredKwh:R},{m.StorageLossKwh:R},{m.SolarAcceptedKwh:R},{m.NonSolarAcceptedKwh:R},{m.DeltaStoredKwh:R},{m.DemandResidualKwh:R}");
 }
 Reject(()=>L.RunCoupledBuildingStorage(coupledPlan,boundary,maximumIterations:1),"REF7U-NONCONVERGENCE");
 Reject(()=>L.RunCoupledBuildingStorage(coupledPlan,boundary with{ClimateBasis="WRONG"}),"REF7U-BOUNDARY");
 var noProfile=coupledPlan with{Hours=coupledPlan.Hours.Select(x=>x with{StorageRequest=x.StorageRequest with{Demands=x.StorageRequest.Demands.Select(y=>y.Service==S.ServiceType.Heating?y with{RequiredKwh=0}:y).ToArray()}}).ToArray()};
 Reject(()=>L.RunCoupledBuildingStorage(noProfile,boundary),"REF7U-PROFILE");
 ref7uChecks+=n-uStart;
 var vStart=n;int allocations=0;
 var joint=L.RunCoupledWithNationalMonthlySettlement(coupledPlan,boundary,accepted=>{allocations++;return Allocate(accepted);});
 Yes(allocations==1&&!joint.NationalPostingAdmitted,"REF7V settle final trajectory exactly once");
 Yes(joint.Balance.Iterations==coupled.Iterations&&joint.Settlement.ThermalHours==8760,"REF7V same converged calendar");
 var evV=joint.Settlement.Evidence;evV.Validate();
 var hpV=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.ConvertHeatPump(joint.Settlement.ConversionPlan.HeatPump);
 var bV=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(joint.Settlement.ConversionPlan.Boiler);
 for(int i=0;i<12;i++){var m=evV.Months[i];var c=coupled.Months[i];
  Near(m.HeatingDeliveredKwh,c.HeatingDeliveredKwh,"REF7V settled heating duty");Near(m.DhwDeliveredKwh,c.DhwDeliveredKwh,"REF7V settled DHW duty");
  Near(m.RecoverableStorageLossKwh,c.RecoveryCalculatedKwh,"REF7V recovery not erased");
  Near(m.NonSolarAcceptedKwh,c.NonSolarAcceptedKwh,"REF7V actual non-solar heat");
  Near(m.GeneratorCarrierInputsKwh.Values.Sum()+hpV[i].EnvironmentalHeatKwh+m.SolarAcceptedKwh,m.HeatingDeliveredKwh+m.DhwDeliveredKwh+m.StorageLossKwh+m.FinalStorageKwh-m.InitialStorageKwh+bV[i].HeatingLossKwh+bV[i].DhwLossKwh,"REF7V coupled national first law");
  Console.WriteLine($"REF7V_SETTLED,{climate},{i+1},{m.HeatingDeliveredKwh:R},{m.DhwDeliveredKwh:R},{m.RecoverableStorageLossKwh:R},{m.SolarAcceptedKwh:R},{m.NonSolarAcceptedKwh:R},{m.GeneratorCarrierInputsKwh["Electricity"]:R},{m.GeneratorCarrierInputsKwh["GaseousFuel"]:R},{hpV[i].EnvironmentalHeatKwh:R},{bV[i].HeatingLossKwh+bV[i].DhwLossKwh:R},{m.StorageLossKwh:R},{m.FinalStorageKwh-m.InitialStorageKwh:R}");
 }
 Reject(()=>evV.RequireNationalPostingBoundary(climateBasis),"REF7S-RECOVERY");
 int rejectedAllocations=0;Reject(()=>L.RunCoupledWithNationalMonthlySettlement(coupledPlan,boundary,a=>{rejectedAllocations++;return Allocate(a);},maximumIterations:1),"REF7U-NONCONVERGENCE");
 Yes(rejectedAllocations==0,"REF7V no conversion before convergence");
 ref7vChecks+=n-vStart;
 Console.WriteLine($"REF7V_COUPLED,{climate},{n-vStart}");
 Console.WriteLine($"REF7U_COUPLED,{climate},{vStart-uStart},{coupled.Iterations},{coupled.ThermalTransactions},{coupled.MaximumRecoveryResidualKwh:R},{coupled.MaximumDemandResidualKwh:R}");

 var pre=forcing.ToArray();pre[0]=pre[0] with{CarrierReceipts=new[]{new L.CarrierReceipt("HP_TEST",L.Carrier.Electricity,1,1,"TEST")}};
 Reject(()=>L.RunWithCommittedCarrierSettlement(shared with{Hours=pre},(_,_)=>Array.Empty<L.CarrierReceipt>()),"CARRIER-COMPETING");
 Reject(()=>L.RunWithCommittedCarrierSettlement(shared,(_,_)=>Array.Empty<L.CarrierReceipt>()),"CARRIER-MISSING");
 Reject(()=>L.RunWithCommittedCarrierSettlement(shared,(i,step)=>step.Sources.Where(x=>x.Type!=S.SourceType.Solar).Select(x=>new L.CarrierReceipt(x.DeviceId,i==0?L.Carrier.Electricity:L.Carrier.GaseousFuel,x.AcceptedKwh,x.AcceptedKwh,"TEST")).ToArray()),"CARRIER-DRIFT");
}
Console.WriteLine($"REF7R shared storage PASS {n-ref7rStart-ref7tNativeChecks-ref7uChecks-ref7vChecks}/{n-ref7rStart-ref7tNativeChecks-ref7uChecks-ref7vChecks} checks; 17520 hourly callbacks checked separately");
Console.WriteLine($"REF7T native monthly storage settlement PASS {ref7tNativeChecks}/{ref7tNativeChecks} checks; 17520 thermal-only transactions");
var ref7sStart=n;
for(int m=0;m<12;m++){
 Near(evidence.Months[m].UnmetHeatingKwh,run.Months[m].UnmetHeatingKwh,"unmet H preserved");
 Near(evidence.Months[m].UnmetDhwKwh,run.Months[m].UnmetDhwKwh,"unmet DHW preserved");
 Near(evidence.Months[m].RecoverableStorageLossKwh,run.Months[m].RecoverableLossKwh,"recovery preserved");
}
Console.WriteLine($"REF7S PASS {n-ref7sStart}/{n-ref7sStart} physical handoff checks");

// REF7U: Method A losses depend on the actual layer temperatures. This separates
// genuine feedback from the constant SET-temperature Method B test above.
var dynamicStart=n;
var dynamicHours=Enumerable.Range(0,8760).Select(h=>new L.HourInput(
    new S.Request(1,new[]{ahp with{OfferedKwh=2,LayerIndex=0},aboiler with{OfferedKwh=2,LayerIndex=2}},
        new[]{aheat with{RequiredKwh=.12,ExchangerUaWK=1200},adhw with{RequiredKwh=.10,ExchangerUaWK=1200}},true,.3,0),Array.Empty<L.CarrierReceipt>())).ToArray();
var dynamicPlan=plan with{Storage=a with{SetC=55},InitialState=new S.State(new[]{45d,50d,55d}),Hours=dynamicHours};
var dynamicBoundary=new L.BuildingServiceBoundary(plan.ZoneId,plan.ClimateBasis,year,a.PhysicalStorageId,"TEST variable-temperature independent monthly service boundary",
    Enumerable.Range(0,12).Select(i=>{var h=DateTime.DaysInMonth(year,i+1)*24;return new L.BuildingServiceMonth(i,.12*h,0,2,0,0,0,0,.10*h,0,0,0,0);}).ToArray());
var noRecovery=L.RunCoupledBuildingStorage(dynamicPlan with{Hours=dynamicHours.Select(x=>x with{StorageRequest=x.StorageRequest with{RoomLossFraction=0}}).ToArray()},dynamicBoundary);
var variable=L.RunCoupledBuildingStorage(dynamicPlan,dynamicBoundary);
Yes(noRecovery.Iterations==1,"REF7U zero recovery single replay");
Yes(variable.Iterations>2,"REF7U variable loss requires more than two replays");
Yes(variable.Months.Zip(noRecovery.Months).Any(x=>Math.Abs(x.First.StorageLossKwh-x.Second.StorageLossKwh)>1e-4),"REF7U loss changes with duty");
foreach(var m in variable.Months){
    Near(m.RecoveryCalculatedKwh,.3*m.StorageLossKwh,"REF7U stratified recovery");
    Near(m.HeatingDeliveredKwh,m.HeatingRequestedKwh,"REF7U stratified H duty");
    Near(m.DhwDeliveredKwh,m.DhwRequestedKwh,"REF7U stratified DHW duty");
    Near(m.SolarAcceptedKwh+m.NonSolarAcceptedKwh,m.HeatingDeliveredKwh+m.DhwDeliveredKwh+m.StorageLossKwh+m.DeltaStoredKwh,"REF7U stratified first law");
    Console.WriteLine($"REF7U_VARIABLE,{m.MonthIndex+1},{noRecovery.Months[m.MonthIndex].StorageLossKwh:R},{m.StorageLossKwh:R},{m.RecoveryCalculatedKwh:R},{m.HeatingRequestedKwh:R},{m.DhwRequestedKwh:R},{m.DemandResidualKwh:R}");
}
var unmetPlan=dynamicPlan with{Hours=dynamicHours.Select(x=>x with{StorageRequest=x.StorageRequest with{RoomLossFraction=0,Demands=x.StorageRequest.Demands.Select(y=>y.Service==S.ServiceType.Heating?y with{MaximumPowerKw=0}:y).ToArray()}}).ToArray()};
Reject(()=>L.RunCoupledBuildingStorage(unmetPlan,dynamicBoundary),"REF7U-UNMET");
Console.WriteLine($"REF7U_VARIABLE_SUMMARY,{n-dynamicStart},{variable.Iterations},{variable.ThermalTransactions},{variable.MaximumRecoveryResidualKwh:R},{variable.MaximumDemandResidualKwh:R}");

Console.WriteLine($"REF7V coupled settlement PASS {ref7vChecks}/{ref7vChecks}");
