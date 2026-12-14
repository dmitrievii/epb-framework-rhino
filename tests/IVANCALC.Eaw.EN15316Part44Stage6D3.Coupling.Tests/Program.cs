using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Runtime;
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

// STAGE6D3: CHP + HP + solar to ONE heating+DHW tank. CHP's gross electricity
// is a co-product, never a storage heat loss or invented source allocation.
void Reject44(Action action,string code)
{
    try { action();throw new Exception("FAIL NOT REJECTED: "+code); }
    catch(InvalidOperationException ex){OK(ex.Message.Contains("EN44-"+code,StringComparison.Ordinal),ex.Message);}
}
var point0=new En15316Part44ProductPoint(12,4,.4,.88,.56,.32);
var point1=new En15316Part44ProductPoint(20,4.1,.7,.91,.71,.20);
var authoring=new En15316Part44Authoring("CHP",1,"SYSTEM",En15316Part44ChpType.CEG,
    En15316Part44Fuel.NG,En15316Part44Use.XY,En15316Part44Location.INT,
    En15316Part44Hydraulics.HEX,En15316Part44TimeBasis.Hourly,"SHARED_HW",
    "BUS-CHP","TANK-1","M10-8:CONTROL","PRODUCT:CHP_EVIDENCE","EN50465",
    "ZONE_MANAGER:SYSTEM",point0,point1,0,.2,0,.1,0,
    En15316Part44StandbyHeatBasis.ManufacturerEvidence,0,"PRODUCT:STANDBY",
    En15316Part44AuxiliaryBasis.ExplicitInterpolatedPower,new[]{"CHP-AUX"},new[]{"TANK-PUMP"});
var frozen=En15316Part44FrozenChpValidator.Freeze(authoring);
var tickets=new List<En15316Part44ChpHourlyReceipt>();
for(int h=0;h<8760;h++)
{
    var date=new DateTime(2026,1,1).AddHours(h);
    var q=date.Day==1&&date.Hour==0 ? 2.0 : 0.0;
    tickets.Add(new(new("CHP",En15316Part44TimeBasis.Hourly,"SITE",
        "M10-8:CONTROL/H"+h,"Q_CHW,gen,out:H"+h,q,1,0),q,"TANK-1/H"+h));
}
var chp=H5050NativeChpCandidate.Build("Z1","SYSTEM",H5050ScenarioKind.RealSiteClimate,2026,frozen,tickets);
OK(chp.UsefulHeat.AnnualSum==24,"CHP heat from true calendar months");
OK(chp.FuelInput.AnnualSum>chp.UsefulHeat.AnnualSum,"CHP fuel includes standby and electrical coproduct");
OK(chp.GrossElectricity.AnnualSum>0&&chp.AuxiliaryElectricity.AnnualSum>0,"gross and auxiliary separately owned");
Reject44(()=>H5050NativeChpCandidate.Build("Z1","SYSTEM",H5050ScenarioKind.RealSiteClimate,2026,frozen,
    tickets.Take(10).ToArray()),"6D3-CALENDAR");
var badChp=tickets.ToArray();badChp[0]=badChp[0] with{StorageAcceptedKilowattHours=1};
Reject44(()=>H5050NativeChpCandidate.Build("Z1","SYSTEM",H5050ScenarioKind.RealSiteClimate,2026,frozen,badChp),"6D3-ACCEPTED");
Reject44(()=>H5050NativeChpCandidate.Build("Z1","SYSTEM",H5050ScenarioKind.RealReferenceClimate,2026,frozen,tickets),"6D3-HOUR");
Reject44(()=>H5050NativeChpCandidate.Carrier(En15316Part44Fuel.BG),"6D3-FUEL-CLASS");
var monthsChp=months.Select((x,i)=>x with
{
    GeneratorCarrierInputsKwh=new Dictionary<string,double>{{"Electricity",2},{"GaseousFuel",chp.FuelInput[i]}},
    SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"SOLAR",1},{"HP",6},{"CHP",2}},
    DeviceCarrierReceipts=new[]{
        new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",2,"HP verified"),
        new EawUnifiedStorageDeviceCarrierReceipt("CHP","GaseousFuel",chp.FuelInput[i],"EN44 source")}
}).ToArray();
var physicalChp=phys with{Months=monthsChp};
var bindingChp=bindings with{Devices=new[]{
    bindings.Devices[0],
    new H5056UnifiedStorageDeviceBinding("CHP",H5050EnergyCarrier.GaseousFossil,zero,
        chp.GenerationLoss,"EN44 product") {ElectricalCoproductKwh=chp.GrossElectricity}
}};
var hpOnly=hpProof with {BackupGeneratorId=null,BackupCarrier=null,
    BackupUsefulKwh=zero,BackupFuelKwh=zero};
var oldGeneration=new H5050MonthlyEnergyFlow(H5050EnergyUse.OnSiteGeneration,
    H5050EnergyCarrier.Electricity,M(.6),"ÖNORM H 5056-1:2025-10 CHP electrical yield — Z1",true);
var oldWithChp=oldLedger with{Flows=oldLedger.Flows.Concat(new[]{oldGeneration}).ToArray()};
H5056UnifiedSharedPlantResult ApplyChp(EawUnifiedStoragePhysicalEvidence? p=null,
  H5056UnifiedStorageAtomicBinding? b=null,H5050EnergyCarrierLedger? l=null,
  IReadOnlyList<H5050NativeChpCandidate>? proofs=null)=>
  H5056UnifiedStorageSharedPlantClosure.Apply(original,l??oldWithChp,p??physicalChp,
    b??bindingChp,def,new[]{hpOnly},Array.Empty<H5050NativeBoilerCandidate>(),proofs??new[]{chp});
var closed=ApplyChp();
Equal(closed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.SharedHeatingDhwPlant&&
    x.Carrier==H5050EnergyCarrier.GaseousFossil).EnergyKilowattHours[0],chp.FuelInput[0],"CHP fuel once");
OK(closed.H5050.Flows.Count(x=>x.Use==H5050EnergyUse.OnSiteGeneration)==1,"only one CHP generation row");
Equal(closed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.OnSiteGeneration).EnergyKilowattHours[0],
    chp.GrossElectricity[0],"CHP gross output replaces old H5056 electricity");
Equal(closed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.HeatingAuxiliary).EnergyKilowattHours[0],
    .8+.15+chp.AuxiliaryElectricity[0],"CHP aux + physical storage pump + unrelated distribution once");
Equal(closed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.Lighting).EnergyKilowattHours[0],1,"unrelated building use unchanged");
Equal(closed.H5050.SharedHeatingDhwPlantEvidence.Single().GenerationLoss[0],chp.GenerationLoss[0],
    "CHP gross electricity not mislabelled as thermal loss");
OK(!closed.ServiceSpecificH5056CarrierAttributionClosed,"no invented service fuel allocation");
Reject(()=>ApplyChp(proofs:Array.Empty<H5050NativeChpCandidate>()),"6C9-SOURCE-VERIFICATION");
Reject(()=>ApplyChp(b:bindingChp with{Devices=bindingChp.Devices.Select(d=>
    d.DeviceId=="CHP"?d with{ElectricalCoproductKwh=zero}:d).ToArray()}),"6C9-FIRST-LAW");
Reject(()=>ApplyChp(l:oldLedger with{Flows=oldLedger.Flows.Concat(new[]{oldGeneration with{SourceId="UNKNOWN:legacy"}}).ToArray()}),
    "6C9-CHP-OLD-ELECTRIC");
Reject(()=>ApplyChp(l:oldLedger with{Flows=oldLedger.Flows.Concat(new[]{oldGeneration,oldGeneration}).ToArray()}),
    "6C9-CHP-OLD-ELECTRIC");
var chpResult=new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(
    H5050ScenarioKind.RealSiteClimate,closed.H5050,M(8),zero,zero,zero,100,false,"Stage6D3 CHP source-open H5056 service split"));
Equal(chpResult.OnSiteElectricityAllocation!.ChpGrossGeneration[0],chp.GrossElectricity[0],
    "H5050 section16 gets source-exact CHP gross electricity");
OK(!chpResult.IsComplete,"H5056 service-specific attribution not miscertified");
Console.WriteLine($"Stage6D3 CHP/HP/solar physical and H5050 coupling: {n}/{n} PASS");
// Annual runtime: actual dispatch -> CHP C# numerical kernel -> existing EN15316-5
// tank -> settled receipt. The tank, not a synthetic monthly ratio, decides heat.
var tankD=new En15316Part5StorageRuntime.Definition("TANK-1",
    En15316Part5StorageRuntime.Model.HomogeneousB,5000,1,.00116,
    .1,1,1,20,80,95,new[]{5000.0},"ZONE_MANAGER:PHYSICAL_TANK");
var heatPort=new En15316Part5StorageRuntime.Demand(
    En15316Part5StorageRuntime.ServiceType.Heating,.0006,35,25,3,0,null,"HEAT");
var dhwPort=new En15316Part5StorageRuntime.Demand(
    En15316Part5StorageRuntime.ServiceType.Dhw,.0004,36,10,3,0,null,"DHW");
var chpPort=new En15316Part5StorageRuntime.Source("CHP",
    En15316Part5StorageRuntime.SourceType.Other,0,95,20,0,null,0,0,true,
    "ZONE_MANAGER:CHP_PORT");
var simulationInputs=Enumerable.Range(0,8760).Select(i=>new UnifiedStorageLedgerRuntime.HourInput(
    new En15316Part5StorageRuntime.Request(1,new[]{chpPort},new[]{heatPort,dhwPort},true,.5,0),
    Array.Empty<UnifiedStorageLedgerRuntime.CarrierReceipt>())).ToArray();
var simulation=new UnifiedStorageLedgerRuntime.Plan(2026,"Z1","SITE",tankD,
    new En15316Part5StorageRuntime.State(new[]{45.0}),simulationInputs,
    "",75,"ZONE_MANAGER:FROZEN_TANK_TOPOLOGY");
var realRun=ChpStorageCouplingRuntime.Run(simulation,frozen,
    H5050ScenarioKind.RealSiteClimate,"SYSTEM",tickets.Select(x=>x.Dispatch).ToArray());
OK(realRun.Storage.Hours.Count==8760 && realRun.Storage.Months.Count==12,
    "real tank annual CHP 8760/12");
Equal(realRun.Storage.AnnualResidualKwh,0,"real tank hourly physical closure");
Equal(realRun.Chp.FuelInput.AnnualSum,chp.FuelInput.AnnualSum,"real tank CHP fuel numerically traced");
Equal(realRun.Chp.GrossElectricity.AnnualSum,chp.GrossElectricity.AnnualSum,"real tank electric co-product traced");
Equal(realRun.H5050Evidence.Months.Sum(x=>x.SourceAcceptedHeatByDeviceKwh["CHP"]),24,
    "real tank CHP charging 24 kWh/a");
OK(realRun.H5050Evidence.Months.Sum(x=>x.HeatingDeliveredKwh)>0 &&
    realRun.H5050Evidence.Months.Sum(x=>x.DhwDeliveredKwh)>0,
    "real tank both heating and DHW services");
var noHeatSource=chpPort with{SupplyC=25};
var blocked=simulation with{Hours=simulationInputs.Select(x=>x with{
    StorageRequest=x.StorageRequest with{Sources=new[]{noHeatSource}}}).ToArray()};
Reject(()=>ChpStorageCouplingRuntime.Run(blocked,frozen,
    H5050ScenarioKind.RealSiteClimate,"SYSTEM",tickets.Select(x=>x.Dispatch).ToArray()),
    "6C7-CARRIER-HEAT");
Console.WriteLine($"Stage6D3 real 8760 h CHP -> tank -> H5050: {n}/{n} PASS");
// Separate non-additive auxiliary identities and source-open combined CHP/PV export.
var auxComponents=closed.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.HeatingAuxiliary)
    .NativeAuxiliaryComponents;
OK(auxComponents.Count(x=>x.Owner=="CHP_GENERATOR")==1,
    "CHP internal electric auxiliaries have a distinct physical generator owner");
Equal(auxComponents.Single(x=>x.Owner=="CHP_GENERATOR").MonthlyKilowattHours[0],
    chp.AuxiliaryElectricity[0],"generator auxiliary distinct from tank pump");
Equal(closed.H5050.SharedHeatingDhwPlantEvidence[0].PumpElectricity[0],.15,
    "physical audit retains only physical tank pumps in pump ownership field");
var pvCombined=H5050OnSiteElectricitySemantics.AllocateMonth(.2,chp.GrossElectricity[0],3);
Equal(pvCombined.GrossProducedKilowattHours,chp.GrossElectricity[0]+3,
    "CHP plus PV gross electricity single building power balance");
OK(!pvCombined.ComponentExportAttributionSourceClosed &&
    pvCombined.ChpExportKilowattHours is null && pvCombined.PhotovoltaicExportKilowattHours is null,
    "no invented CHP versus PV export shares");
Console.WriteLine($"Stage6D3 all coupling, owner and electrical tests: {n}/{n} PASS");
