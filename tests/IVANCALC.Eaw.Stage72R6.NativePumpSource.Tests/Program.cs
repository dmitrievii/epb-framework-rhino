using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R6=IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R4=IVANCALC.Eaw.Orchestration.PumpOwnershipClosure;
using R5=IVANCALC.Eaw.Orchestration.CompleteElectricalDeviceOwnership;

const int year=2026, nh=8760;
var cases=0;var fail=0;
void Run(string name,Action action) {cases++;try{action();Console.WriteLine("PASS "+name);}catch(Exception ex){fail++;Console.WriteLine("FAIL "+name+": "+ex);}}
void Assert(bool test,string message="assertion") {if(!test)throw new Exception(message);}
void Reject(string name,Action action,string error)=>Run(name,()=>{try{action();}catch(InvalidOperationException ex) when(ex.Message.Contains(error,StringComparison.Ordinal)){return;}throw new Exception("Expected "+error);});
const string topo="FROZEN:R6:SYSTEM:1", ev="ZONE_MANAGER:PHYSICAL:P1", path="H5056/P1/PHYSICAL_PUMP";
R6.FrozenPump Pump()=>new("P1","HYDRAULIC_PUMP:P1","SYS-1",new[]{"HEAT","DHW"},
    new[]{R6.Service.Heating,R6.Service.Dhw},"Z1",.0001,10000,.02,
    "SOURCE_EXPLICIT",path,ev,topo,"ZONE_MANAGER:SYSTEMS:PUMPS");
P.Plan Plan(ClimateBasis c)
{
    var circuits=new List<P.Hour>(2*nh);
    for(var h=0;h<nh;h++)
    {
        circuits.Add(new(h,"HEAT",P.Service.Heating,"Z1","Z1","P1",1,.8,.204,.05,0,.004,.002,"H5056:hourly"));
        circuits.Add(new(h,"DHW",P.Service.Dhw,"Z1","Z1","P1",.5,.4,.102,.02,0,.002,.002,"H5056:dhw-hourly"));
    }
    return new(year,c,topo,circuits);
}
Dictionary<ClimateBasis,P.Plan> Plans()=>new(){{ClimateBasis.Site,Plan(ClimateBasis.Site)},
    {ClimateBasis.Reference,Plan(ClimateBasis.Reference)}};
R6.HourlySource Hour(ClimateBasis climate,int hour)=>new(climate,year,hour,"P1",
    R6.SourceKind.NativeHourlyHydraulics,.01,.006,.004,0,10000,.0001,1,10,
    "NATIVE_HOURLY:"+climate+":RUN-1");
R6.HourlySource[] Hours()=>new[]{ClimateBasis.Site,ClimateBasis.Reference}.SelectMany(c=>
    Enumerable.Range(0,nh).Select(h=>Hour(c,h))).ToArray();
MonthlyValues<EnergyKWh> Monthly(double kwhPerHour)=>new(
    Enumerable.Range(1,12).Select(month=>DateTime.DaysInMonth(year,month)*24*kwhPerHour));
H5050ScenarioResult NativeScenario(H5050ScenarioKind scenario,double nativeHours=.01,bool identified=true)
{
    var amounts=Monthly(nativeHours);
    var component=new H5050NativeAuxiliaryComponent(path,"DISTRIBUTION",amounts,
        "H5056:EXPLICIT_DEVICE_NATIVE",identified)
    {PhysicalDeviceId=identified?"P1":"",FrozenDeviceEvidence=identified?ev:""};
    var ledger=new H5050EnergyCarrierLedger(new[]{new H5050MonthlyEnergyFlow(
        H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,amounts,"H5056:NATIVE")
        {NativeAuxiliaryComponents=new[]{component}}});
    var zero=MonthlyValues<EnergyKWh>.Zero;
    return new H5050ScenarioResult(Scenario:scenario,
        HeatingEnergyDemand:zero,CoolingEnergyDemand:zero,LightingEnergyDemand:zero,
        HouseholdOrOperationalElectricity:zero,FinalEnergyDemand:zero,
        PrimaryEnergyDemand:zero,PrimaryEnergyNonRenewable:zero,PrimaryEnergyRenewable:zero,
        CarbonDioxideEquivalentKilograms:zero,GrossFloorAreaSquareMetres:100,
        HeatingDemandKilowattHoursPerSquareMetreYear:0,FinalEnergyKilowattHoursPerSquareMetreYear:0,
        PrimaryEnergyKilowattHoursPerSquareMetreYear:0,PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear:0,
        PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear:0,
        CarbonDioxideEquivalentKilogramsPerSquareMetreYear:0,
        PhotovoltaicExportKilowattHoursPerYear:0,Ledger:ledger,IsComplete:true,CompletenessNote:"source");
}
H5050Result Native(double hours=.01,bool id=true)=>new(
    BuildingCategory.SingleFamilyHouse,100,1,new[]{
        NativeScenario(H5050ScenarioKind.RealSiteClimate,hours,id),
        NativeScenario(H5050ScenarioKind.RealReferenceClimate,hours,id)},
    Array.Empty<H5050RequirementResult>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),true,false);
R6.Result Bind(R6.HourlySource[]? hours=null,H5050Result? native=null)=>R6.Bind(new[]{Pump()},hours??Hours(),Plans(),native??Native());
R6.HourlySource[] Mutate(int index,Func<R6.HourlySource,R6.HourlySource> f)
{var hours=Hours();hours[index]=f(hours[index]);return hours;}
Run("source-driven shared pump 8760 x 2: exact native monthly energy and no re-posting",()=>{
    var result=Bind();
    Assert(result.SourceHourlyClosure&&result.NativeH5050PumpClosure&&result.Blockers.Count==0);
    Assert(result.PumpSourceAndNativeMatched&&!result.ProductionH5050Closed);
    Assert(result.SourceDrivenPlans.Count==2&&result.NativeBindings.Count==2);
    var plan=result.SourceDrivenPlans[ClimateBasis.Site];
    Assert(plan.PhysicalPumpHours!.Count==nh&&Math.Abs(plan.PhysicalPumpHours.Sum(x=>x.ElectricKwh)-87.6)<1e-6);
    Assert(plan.Circuits.All(x=>x.PumpElectricKwh==0));
    var audited=IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),result.SourceDrivenPlans);
    Assert(audited.ThermalScenarios.Values.All(x=>x.IndependentlyReceiptedPhysicalPumps));
    var r4=R4.Audit(audited,Native(),result.NativeBindings);
    Assert(r4.PhysicalPumpsMatchedToNativeComponents&&r4.VerifiedMonths.Count==24);
    var deviceBindings=result.NativeBindings.Select(x=>new R5.FrozenDeviceBinding(x.Climate,x.PumpId,
        R5.ElectricalDeviceKind.Pump,x.NativeSourceComponentPath,x.FrozenTopologyEvidence,
        x.IndependentDeviceIdentityEvidence)).ToArray();
    var r5=R5.Audit(audited,r4,Native(),deviceBindings);
    Assert(r5.AllImportedElectricityDeviceOwned&&r5.VerifiedDeviceMonths.Count==24);
});
Run("leap year 8784 source hours per climate, no fabricated native ledger",()=>{
    const int leap=2028;
    var plans=new Dictionary<ClimateBasis,P.Plan>();
    var hourly=new List<R6.HourlySource>(2*8784);
    foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
    {
        var ordinary=Plan(climate);
        var added=ordinary.Circuits.Take(48).Select(x=>x with{HourIndex=x.HourIndex+nh});
        plans.Add(climate,new P.Plan(leap,climate,topo,ordinary.Circuits.Concat(added).ToArray()));
        hourly.AddRange(Enumerable.Range(0,8784).Select(index=>Hour(climate,index) with{Year=leap}));
    }
    var outR6=R6.Bind(new[]{Pump()},hourly,plans,null);
    Assert(outR6.SourceHourlyClosure&&!outR6.NativeH5050PumpClosure &&
        outR6.SourceDrivenPlans.Values.All(x=>x.PhysicalPumpHours!.Count==8784));
    foreach(var plan in outR6.SourceDrivenPlans.Values)
        Assert(P.Audit(plan).PhysicalPumpMonths.Count==12);
});
Run("no Zone Manager pump roster: explicit blocker",()=>{var r=R6.Bind(Array.Empty<R6.FrozenPump>(),Hours(),Plans(),Native());Assert(r.Blockers.Contains("NO_ZONE_MANAGER_PHYSICAL_PUMPS")&&!r.SourceHourlyClosure);});
Run("missing actual two-climate thermal plans is a blocker",()=>{var r=R6.Bind(new[]{Pump()},Hours(),new Dictionary<ClimateBasis,P.Plan>(),Native());Assert(r.Blockers.Contains("SOURCE_NATIVE_TWO_CLIMATE_THERMAL_PLANS_MISSING"));});
Run("missing actual hour series does NOT generate 8760 from H505x months",()=>{var r=R6.Bind(new[]{Pump()},Array.Empty<R6.HourlySource>(),Plans(),Native());Assert(r.Blockers.Contains("SOURCE_HOURLY_PUMP_OUTPUTS_MISSING")&&!r.SourceHourlyClosure);});
Run("missing original H5050 native pair remains non-posting blocked",()=>{var r=R6.Bind(new[]{Pump()},Hours(),Plans(),null);Assert(r.Blockers.Contains("NATIVE_REAL_H5050_CLIMATE_PAIR_MISSING")&&r.SourceHourlyClosure&&!r.NativeH5050PumpClosure);});
Run("native H5050 identity not independently verified is a blocker",()=>{var r=R6.Bind(new[]{Pump()},Hours(),Plans(),Native(id:false));Assert(r.Blockers.Any(x=>x.Contains("NATIVE_DEVICE_SOURCE_IDENTITY_MISSING_OR_AMBIGUOUS")));});
Reject("different H5050 kWh is rejected",()=>Bind(native:Native(.011)),"NATIVE_PUMP_KWH_DIFFERENCE");
Reject("missing one hour blocked",()=>Bind(Hours()[1..]),"HOURLY_DEVICE_SERIES_INCOMPLETE");
Reject("duplicate hour source blocked",()=>Bind(Mutate(1,x=>x with{HourIndex=0})),"SOURCE_HOURLY_DUPLICATE_OR_GAP");
Reject("different calendar year blocked",()=>Bind(Mutate(0,x=>x with{Year=2027})),"SOURCE_HOUR_CALENDAR_MISMATCH");
Reject("incorrect source method provenance blocked",()=>Bind(Mutate(0,x=>x with{SourceRunEvidence="MODEL:UNKNOWN"})),"SOURCE_RUN_EVIDENCE_CHANGED");
Reject("source run immutable over whole year",()=>Bind(Mutate(0,x=>x with{SourceRunEvidence="NATIVE_HOURLY:Site:RUN-2"})),"SOURCE_RUN_EVIDENCE_CHANGED");
Reject("method immutable over year",()=>Bind(Mutate(0,x=>x with{Source=R6.SourceKind.IntervalMeter})),"SOURCE_METHOD_CHANGED_IN_YEAR");
Reject("two distinct climate sources required",()=>Bind(Hours().Select(x=>x.Climate==ClimateBasis.Reference?x with{SourceRunEvidence="NATIVE_HOURLY:Site:RUN-1"}:x).ToArray()),"SITE_REFERENCE_SOURCE_RUN_NOT_INDEPENDENT");
Reject("hourly pump electrical rating enforced",()=>Bind(Mutate(0,x=>x with{ElectricKwh=.04,HeatToFluidKwh=.03,HeatToZoneKwh=.01})),"ELECTRICITY_EXCEEDS_FROZEN_RATING");
Reject("hourly electric heat split conservation enforced",()=>Bind(Mutate(0,x=>x with{HeatToZoneKwh=.005})),"PUMP_FIRST_LAW_NOT_CLOSED");
Reject("hydraulic minimum input enforced",()=>Bind(Mutate(0,x=>x with{PressurePa=200000})),"HYDRAULIC_WORK_EXCEEDS_ELECTRICITY");
Reject("native hydraulic expenditure factor enforced",()=>Bind(Mutate(0,x=>x with{ExpenditureFactor=11})),"NATIVE_PUMP_OPERATOR_MISMATCH");
Reject("cannot circulate with declared zero active time",()=>Bind(Mutate(0,x=>x with{OperatingHours=0})),"ELECTRICITY_EXCEEDS_FROZEN_RATING");
Reject("source thermal outputs must match circuits",()=>Bind(Mutate(0,x=>x with{HeatToFluidKwh=.005,AmbientHeatKwh=.001})),"SOURCE_PHYSICAL_THERMAL_PARTITION_MISMATCH");
Reject("frozen evidence must match circulation plans",()=>{var plans=Plans();plans[ClimateBasis.Site]=plans[ClimateBasis.Site] with{FrozenTopologyEvidence="WRONG"};R6.Bind(new[]{Pump()},Hours(),plans,Native());},"FROZEN_TOPOLOGY_MISMATCH");
Reject("explicit duplicate pump cannot be auto-merged",()=>R6.ValidateFrozenRoster(new[]{Pump(),Pump()}),"DUPLICATE_PHYSICAL_PUMP_OR_NATIVE_PATH");
Reject("equipment node identity must be strict",()=>R6.ValidateFrozenRoster(new[]{Pump() with{EquipmentNodeId="HYDRAULIC_PUMP:Other"}}),"PUMP_NODE_IDENTITY_MISMATCH");
Reject("electrical path is unique per physical device",()=>R6.ValidateFrozenRoster(new[]{Pump(),Pump() with{PumpId="P2",EquipmentNodeId="HYDRAULIC_PUMP:P2"}}),"DUPLICATE_PHYSICAL_PUMP_OR_NATIVE_PATH");
Reject("cooling/heating shared source must not be guessed",()=>R6.ValidateFrozenRoster(new[]{Pump() with{Services=new[]{R6.Service.Cooling,R6.Service.Heating}}}),"HOT_COLD_SHARED_PUMP_TOPOLOGY");
Reject("invalid zone manager pump design values fail",()=>R6.ValidateFrozenRoster(new[]{Pump() with{DesignVolumeFlowM3s=double.NaN}}),"INVALID_FROZEN_PUMP");
Console.WriteLine($"Stage72R6 NativePumpSource: {cases-fail}/{cases} PASS; failures={fail}");
Environment.Exit(fail==0?0:1);
