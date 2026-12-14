using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int n=0;
void OK(bool b,string msg){if(!b)throw new Exception("FAIL: "+msg);n++;}
void Equal(double a,double b,string msg)=>OK(double.IsFinite(a)&&Math.Abs(a-b)<1e-7*Math.Max(1,Math.Abs(b)),msg+" "+a+" vs "+b);
void Reject(Action a,string code)
{
    try{a();throw new Exception("FAIL: NOT REJECTED "+code);}
    catch(InvalidOperationException ex){OK(ex.Message.Contains("EN15316-5-"+code,StringComparison.Ordinal),ex.Message);}
}
MonthlyValues<EnergyKWh> M(double v)=>new(Enumerable.Repeat(v,12));
var zero=M(0);
var ledger=new H5056MonthlySystemLedger(zero,zero,zero,zero,zero,zero,M(1),zero,
    zero,zero,M(2),zero,zero,M(2.5),zero,zero,M(1),zero,M(.9),zero,zero,null,zero,zero);
var aux=new H5056AuxiliaryEnergyDiagnostics("stage6c9",true,
    zero,zero,zero,zero,zero,zero,M(.8),zero,zero,M(.1),M(.9),zero,zero,M(.9),zero,zero,zero,zero,
    Array.Empty<H5056AuxiliaryEnergyMonthDiagnostic>());
var final=new H5056FinalBalanceDiagnostics(M(2),M(2.5),new double[12],new double[12],zero,zero,zero,zero,"source-exact legacy");
var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("Z1"),
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,M(5),M(3),zero,M(5),M(.9),ledger,
    true,true,"original source")
{
    FinalBalance=final,AuxiliaryEnergy=aux,Section17Indicators=new(.10,.01,.02,"original"),
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"VERIFIED",Array.Empty<string>(),"C9"),
    ExecutionProfileId=H5056ExecutionProfiles.ReconciledProduction.ProfileId
};
var breakdown=new H5056RecoverableDhwBreakdown(100,0,0,0,0,0,50,0,"none","none",0,0,0);
var pre=new H5056ZonePreBalanceResult(new ZoneId("Z1"),new UsageProfileId("UP"),zone.Preset,100,100,zero,zero,breakdown,"C9");
var original=new H5056HeatingDhwResult(new(new[]{pre},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),
    new[]{zone},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
var e=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,M(2),
    "ÖNORM H 5056-1:2025-10 source-exact HP");
var g=new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.GaseousFossil,M(2.5),
    "ÖNORM H 5056-1:2025-10 source-exact boiler");
var oldPump=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,M(.9),"H5056:auxiliary")
{
    NativeAuxiliaryComponents=new[]{
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_GENERATION","GEN",M(.1),"H5056"),
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_DISTRIBUTION","DISTRIBUTION",M(.8),"H5056")}
};
var other=new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,M(1),"LIGHT");
var oldLedger=new H5050EnergyCarrierLedger(new[]{e,g,oldPump,other});
var months=Enumerable.Range(0,12).Select(i=>new EawUnifiedStorageMonthEvidence(
    i,10,10,1,8,5,3,1,.15,new Dictionary<string,double>{{"Electricity",2},{"GaseousFuel",2.5}})
{
    SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"SOLAR",1},{"HP",6},{"BOILER",2}},
    SolarAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"SOLAR",1}},
    DeviceCarrierReceipts=new[]{
        new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",2,"HP verified"),
        new EawUnifiedStorageDeviceCarrierReceipt("BOILER","GaseousFuel",2.5,"boiler verified")}
}).ToArray();
var phys=new EawUnifiedStoragePhysicalEvidence(new ZoneId("Z1"),"TANK-1",2026,
    ClimateBasis.Site,true,months,"Frozen topology C9");
var bindings=new H5056UnifiedStorageAtomicBinding(H5050ScenarioKind.RealSiteClimate,
    new ZoneId("Z1"),"TANK-1","SYSTEM",new[]{
        new H5056UnifiedStorageDeviceBinding("HP",H5050EnergyCarrier.Electricity,M(4),zero,"HP source"),
        new H5056UnifiedStorageDeviceBinding("BOILER",H5050EnergyCarrier.GaseousFossil,zero,M(.5),"boiler source")},
    "Frozen topology C9");
var def=new H5056HeatingDhwDefinition(new ZoneId("Z1"),zone.Preset,"SYSTEM")
{
    HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:1000,SourceId:"C9")
        {PhysicalStorageId="TANK-1"},
    StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.Combined,
        "WATER",1000,"BoilerRoom","stage6c9") {PhysicalStorageId="TANK-1"}}
};
var hpProof=new H5050NativeHeatPumpCandidate(H5050ScenarioKind.RealSiteClimate,"SYSTEM", "HP","BOILER","Z1",
    H5050EnergyCarrier.GaseousFossil,M(6),M(2),M(2),M(4),M(2.5),M(.15),
    "EN15316-4-2:PHYSICAL_VERIFIED:independently simulated");
H5056UnifiedSharedPlantResult Apply(
    EawUnifiedStoragePhysicalEvidence? p=null,H5056UnifiedStorageAtomicBinding? b=null,
    H5056HeatingDhwDefinition? d=null,H5050EnergyCarrierLedger? l=null,
    IReadOnlyList<H5050NativeHeatPumpCandidate>? proof=null) =>
    H5056UnifiedStorageSharedPlantClosure.Apply(original,l??oldLedger,p??phys,b??bindings,d??def,proof??new[]{hpProof});
var committed=Apply();
OK(committed.Proof.Contains("UNDIVIDED-PLANT"),"atomic plant provenance");
OK(!committed.ServiceSpecificH5056CarrierAttributionClosed,"no invented service fuel");
OK(ReferenceEquals(committed.H5056,original),"legacy H5056 not falsified");
Equal(original.Zones[0].FinalBalance!.HeatingComponentKilowattHours[0],2,"old heating intact");
Equal(original.Zones[0].FinalBalance!.DhwComponentKilowattHours[0],2.5,"old DHW intact");
var plants=committed.H5050.SharedHeatingDhwPlantEvidence;
OK(plants.Count==1 && plants[0].StorageId=="TANK-1","unique tank source");
OK(!plants[0].NormativeServiceCarrierSplitClosed,"service split remains explicit source-open");
Equal(plants[0].DeliveredHeating[0],5,"actual heating delivered");
Equal(plants[0].DeliveredDhw[0],3,"actual DHW delivered");
Equal(plants[0].SolarAccepted[0],1,"solar heat once");
Equal(plants[0].GenerationLoss[0],.5,"boiler conversion losses");
Equal(plants[0].EnvironmentalHeat[0],4,"HP extracted environmental heat");
Equal(plants[0].StorageLoss[0],1,"physical tank loss");
OK(committed.H5050.Flows.Count(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant)==2,"one plant row per purchased carrier");
Equal(committed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant&&x.Carrier==H5050EnergyCarrier.Electricity).EnergyKilowattHours[0],2,"HP electricity exactly once");
Equal(committed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant&&x.Carrier==H5050EnergyCarrier.GaseousFossil).EnergyKilowattHours[0],2.5,"gas exactly once");
OK(!committed.H5050.Flows.Any(x=>x.Use==H5050EnergyUse.SpaceHeating||x.Use==H5050EnergyUse.DomesticHotWater),"legacy source rows removed atomically");
Equal(committed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.HeatingAuxiliary).EnergyKilowattHours[0],.95,"physical pump exactly once, unrelated distribution stays");
Equal(committed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.Lighting).EnergyKilowattHours[0],1,"lighting unchanged");
Equal(committed.H5050.AnnualImportedKilowattHours,12*(2+2.5+.95+1),"annual ledger exact");
var h5050=new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate,committed.H5050,M(8),zero,zero,zero,100,false,
    "Stage6C9 technical plant; H5056 service attribution unresolved");
var calc=new H5050ScenarioCalculator().Calculate(h5050);
Equal(calc.FinalEnergyKilowattHoursPerSquareMetreYear,12*(2+2.5+.95+1)/100,"H5050 real carrier aggregation by month");
OK(!calc.IsComplete,"official source closure is NOT claimed");
Reject(()=>Apply(b:bindings with{PhysicalStorageId="wrong"}),"6C9-IDENTITY");
Reject(()=>Apply(b:bindings with{Devices=bindings.Devices.Take(1).ToArray()}),"6C9-DEVICE-COVERAGE");
Reject(()=>Apply(proof:Array.Empty<H5050NativeHeatPumpCandidate>()),"6C9-SOURCE-VERIFICATION");
Reject(()=>Apply(l:oldLedger with{Flows=new[]{e,g,oldPump with{EnergyKilowattHours=M(.02)},other}}),"6C9-OLD-AUX");
Reject(()=>Apply(l:oldLedger with{Flows=new[]{e,g,oldPump,other,
    new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.LiquidFossil,M(.5),"unrelated")} }),"6C9-OLD-OWNER");
Reject(()=>Apply(d:def with{StorageTopology=Array.Empty<H5056StorageTopologyDescriptor>()}),"6C9-STORAGE-OWNER");
var wrong=months.ToArray(); wrong[0]=wrong[0] with{HeatingDeliveredKwh=4.9};
Reject(()=>Apply(p:phys with{Months=wrong}),"6C7-CLOSURE");
var tamper=months.ToArray();tamper[0]=tamper[0] with{DeviceCarrierReceipts=new[]{
    new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",3,"fake"),
    new EawUnifiedStorageDeviceCarrierReceipt("BOILER","GaseousFuel",2.5,"real")}};
Reject(()=>Apply(p:phys with{Months=tamper}),"6C8-CARRIER-TOTAL");
var extra=oldLedger.Flows.Concat(new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,
    H5050EnergyCarrier.Electricity,M(.1),"duplicated")}).ToArray();
Reject(()=>Apply(l:oldLedger with{Flows=extra}),"6C9-AUX-OWNER");
Console.WriteLine($"PASS {n}/{n} Stage6C9 physically undivided heating+DHW plant tests");
var ref7sStart=n;
Reject(()=>Apply(p:phys with{ClimateBasis=ClimateBasis.Reference}),"REF7S-CLIMATE");
foreach(var service in new[]{"H","W"}){
 var incomplete=months.ToArray();incomplete[0]=service=="H"?incomplete[0] with{UnmetHeatingKwh=1}:incomplete[0] with{UnmetDhwKwh=1};
 Reject(()=>Apply(p:phys with{Months=incomplete}),"REF7S-UNMET");
}
var recovery=months.ToArray();recovery[0]=recovery[0] with{RecoverableStorageLossKwh=.25};
Reject(()=>Apply(p:phys with{Months=recovery}),"REF7S-RECOVERY");
var invalidRecovery=months.ToArray();invalidRecovery[0]=invalidRecovery[0] with{RecoverableStorageLossKwh=2};
Reject(()=>Apply(p:phys with{Months=invalidRecovery}),"REF7S-SERVICE-BOUNDARY");
Console.WriteLine($"REF7S PASS {n-ref7sStart}/{n-ref7sStart} added posting boundary checks");
var conversionStart=n;
var converter=new H5056SharedStorageGeneratorConversion.BoilerInput("B","T",2025,new(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2022,12),true,H5056BoilerPlacement.Conditioned,1000,3,100,21,20,55,24,1.11,"TEST: independently allocated charging duties",Enumerable.Range(1,12).Select(m=>new H5056SharedStorageGeneratorConversion.BoilerMonth(300,200,100,DateTime.DaysInMonth(2025,m),DateTime.DaysInMonth(2025,m),35,5,45)).ToArray());
foreach(var selector in new[]{converter.Selector,new H5056Section18BoilerSelector(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2022,12)}){
 var receipts=H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(converter with{Selector=selector,HigherToLowerHeatingValueFactor=selector.FuelClass==H5056Section18FuelClass.Gaseous?1.11:1.08});
 OK(receipts.Count==12,"12 months combined charging");
 foreach(var r in receipts){
  Equal(r.HeatingLossKwh+r.DhwLossKwh,r.Detail.CombinedGenerationLossBeforeAllocationKilowattHours,"combined loss once");
  Equal(r.FuelKwh,r.HeatingChargeKwh+r.DhwChargeKwh+r.HeatingLossKwh+r.DhwLossKwh,"fuel balance");
  Equal(r.HeatingLossKwh,2*r.DhwLossKwh,"Eq27/58 split");
  Console.WriteLine($"REF7S_BOILER,{selector.BoilerFamily},{r.Month},{r.HeatingChargeKwh:R},{r.DhwChargeKwh:R},{r.HeatingLossKwh:R},{r.DhwLossKwh:R},{r.FuelKwh:R}");
 }
}
var wrongCharges=converter.Months.ToArray();wrongCharges[0]=wrongCharges[0] with{DhwChargeKwh=200};
try{H5056SharedStorageGeneratorConversion.ConvertCombinedBoiler(converter with{Months=wrongCharges});throw new Exception("FAIL: accepted inconsistent charging");}catch(InvalidOperationException ex){OK(ex.Message.Contains("REF7S-BOILER-ALLOCATION"),"reject inconsistent charge split");}
Console.WriteLine($"REF7S PASS {n-conversionStart}/{n-conversionStart} combined boiler conversion checks");
var reconciliationStart=n;
var physicalCharging=Enumerable.Range(0,12).Select(i=>new EawUnifiedStorageMonthEvidence(i,10,10,1,300,200,100,1,0,new Dictionary<string,double>{{"GaseousFuel",400}}){
 SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"SOLAR",1},{"B",300}},SolarAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"SOLAR",1}},DeviceCarrierReceipts=new[]{new EawUnifiedStorageDeviceCarrierReceipt("B","GaseousFuel",400,"synthetic prior conversion")}}).ToArray();
var trajectory=new EawUnifiedStoragePhysicalEvidence(new ZoneId("Z1"),"T",2025,ClimateBasis.Site,true,physicalCharging,"Synthetic charging fixture; independent declared split");
var reconciled=H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter);
OK(reconciled.Count==12,"committed source matches native conversion");
foreach(var r in reconciled)Equal(r.HeatingChargeKwh+r.DhwChargeKwh,physicalCharging[r.Month-1].SourceAcceptedHeatByDeviceKwh["B"],"committed source heat conserved");
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Reference,converter),"REF7S-CLIMATE");
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter with{StorageId="bad"}),"REF7S-BOILER-IDENTITY");
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter with{Year=2024}),"REF7S-BOILER-IDENTITY");
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter with{GeneratorId="SOLAR"}),"REF7S-BOILER-SOURCE");
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter with{GeneratorId="missing"}),"REF7S-BOILER-SOURCE");
var mismatchedDuty=converter.Months.ToArray();mismatchedDuty[0]=mismatchedDuty[0] with{AcceptedHeatKwh=301,HeatingChargeKwh=201};
Reject(()=>H5056SharedStorageNationalConversion.PrepareBoiler(trajectory,ClimateBasis.Site,converter with{Months=mismatchedDuty}),"REF7S-BOILER-HEAT");
Console.WriteLine($"REF7S PASS {n-reconciliationStart}/{n-reconciliationStart} committed heat reconciliation checks");
var ref7tStart=n;
var hpInput=new H5056SharedStorageGeneratorConversion.HeatPumpInput("HP","TANK-1",2026,
    new H5056PhysicalHeatPumpServices("AIR",H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir){
        PartLoadPolicy=H5056PhysicalHeatPumpPartLoadPolicy.SharedHeatingStorage,
        SourceAuxiliary=new("AIR",3,false,0,0)},12,.36,20,1000,true,"TEST independently declared service charges",
    Enumerable.Range(1,12).Select(m=>new H5056SharedStorageGeneratorConversion.HeatPumpMonth(6,4,2,
        DateTime.DaysInMonth(2026,m),35,45,new Dictionary<(int,int),int>{{(5,5),DateTime.DaysInMonth(2026,m)*24}})).ToArray());
var bInput=converter with{GeneratorId="BOILER",StorageId="TANK-1",Year=2026,Months=Enumerable.Range(1,12).Select(m=>new H5056SharedStorageGeneratorConversion.BoilerMonth(2,1.5,.5,DateTime.DaysInMonth(2026,m),DateTime.DaysInMonth(2026,m),35,5,45)).ToArray()};
var hpResult=H5056SharedStorageNationalConversion.PrepareHeatPump(phys,ClimateBasis.Site,hpInput);
var bResult=H5056SharedStorageNationalConversion.PrepareBoiler(phys,ClimateBasis.Site,bInput);
var nationalMonths=months.Select((m,i)=>{
    var eh=hpResult[i].HeatingDriveKwh+hpResult[i].DhwDriveKwh;var eb=bResult[i].FuelKwh;
    return m with {ServiceBoundaryMeasured=true,GeneratorCarrierInputsKwh=new Dictionary<string,double>{{"Electricity",eh},{"GaseousFuel",eb}},
        DeviceCarrierReceipts=new[]{new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",eh,"H5056 recalculated fixture"),new EawUnifiedStorageDeviceCarrierReceipt("BOILER","GaseousFuel",eb,"H5056 recalculated fixture")}};
}).ToArray();
var nationalPhysical=phys with{Months=nationalMonths};
var nationalBinding=bindings with{Devices=new[]{bindings.Devices[0] with{EnvironmentalHeatKwh=new( hpResult.Select(x=>x.EnvironmentalHeatKwh))},bindings.Devices[1] with{GenerationLossKwh=new(bResult.Select(x=>x.HeatingLossKwh+x.DhwLossKwh))}}};
var settled=H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,nationalPhysical,nationalBinding,def,hpInput,bInput,0);
OK(settled.Proof.Contains("REF7T-COMPARATIVE"),"distinct national comparative proof");
OK(!settled.ServiceSpecificH5056CarrierAttributionClosed&&ReferenceEquals(settled.H5056,original),"legacy per-service H5056 not fabricated");
for(int i=0;i<12;i++){
    var h=hpResult[i];var b=bResult[i];
    Equal(h.HeatingChargeKwh+h.DhwChargeKwh,6,"HP accepted heat");
    Equal(h.HeatingDriveKwh+h.DhwDriveKwh+h.EnvironmentalHeatKwh,6,"HP first law");
    Equal(h.Intervals.Sum(x=>x.CalendarHours),DateTime.DaysInMonth(2026,i+1)*24,"calendar");
    OK(h.Intervals.All(x=>x.HeatingHours+x.DhwHours<=x.CalendarHours+1e-8),"shared compressor occupancy");
    Equal(settled.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant&&x.Carrier==H5050EnergyCarrier.Electricity).EnergyKilowattHours[i],h.HeatingDriveKwh+h.DhwDriveKwh,"posted HP drive");
    Equal(settled.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant&&x.Carrier==H5050EnergyCarrier.GaseousFossil).EnergyKilowattHours[i],b.FuelKwh,"posted boiler fuel");
    Console.WriteLine($"REF7T_SETTLED,{i+1},{h.HeatingChargeKwh:R},{h.DhwChargeKwh:R},{h.HeatingDriveKwh:R},{h.DhwDriveKwh:R},{h.EnvironmentalHeatKwh:R},{b.FuelKwh:R},{b.HeatingLossKwh+b.DhwLossKwh:R}");
}
Reject(()=>H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,phys with{Months=months.Select(m=>m with{ServiceBoundaryMeasured=true}).ToArray()},nationalBinding,def,hpInput,bInput,0),"6C9-FIRST-LAW");
Reject(()=>H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,nationalPhysical,nationalBinding,def,hpInput,bInput,.1),"REF7T-PLANT-CONTRACT");
Reject(()=>H5056SharedStorageNationalConversion.PrepareHeatPump(phys,ClimateBasis.Reference,hpInput),"REF7S-CLIMATE");
Reject(()=>H5056SharedStorageNationalConversion.PrepareHeatPump(phys,ClimateBasis.Site,hpInput with{GeneratorId="SOLAR"}),"REF7T-HP-SOURCE");
Reject(()=>H5056SharedStorageNationalConversion.PrepareHeatPump(phys,ClimateBasis.Site,hpInput with{StorageId="bad"}),"REF7T-HP-IDENTITY");
var badHp=hpInput.Months.ToArray();badHp[0]=badHp[0] with{AcceptedHeatKwh=7,HeatingChargeKwh=5};
Reject(()=>H5056SharedStorageNationalConversion.PrepareHeatPump(phys,ClimateBasis.Site,hpInput with{Months=badHp}),"REF7T-HP-HEAT");
Reject(()=>H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,phys,nationalBinding,def,hpInput,bInput,0),"REF7T-BOUNDARY-EVIDENCE");
var hpExternal=hpInput with{Services=hpInput.Services with{SourceAuxiliary=new("AIR",3,false,1,.12)}};
Reject(()=>H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,nationalPhysical,nationalBinding,def,hpExternal,bInput,0),"REF7T-AUX-OWNER");
var recovered=nationalMonths.ToArray();recovered[0]=recovered[0] with{RecoverableStorageLossKwh=.25};
Reject(()=>H5056SharedStorageNationalConversion.ApplyVerifiedNationalConversion(original,oldLedger,nationalPhysical with{Months=recovered},nationalBinding,def,hpInput,bInput,0),"REF7S-RECOVERY");
Console.WriteLine($"REF7T PASS {n-ref7tStart}/{n-ref7tStart} combined native conversion settlement checks");
