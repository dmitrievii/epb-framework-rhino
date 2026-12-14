using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R7=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicAdapter;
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

R7.NativeOperatingPoint Point(ClimateBasis c,int h,int y=year)=>new(c,y,h,"P1",10000,.0001,1,10,
    .006,.004,0,"H5056:RESOLVED_HOURLY_FACTOR:SYS-1",
    "NATIVE_HOURLY:"+c+":RUN-R7");
R7.NativeOperatingPoint[] Raw()=>new[]{ClimateBasis.Site,ClimateBasis.Reference}
    .SelectMany(c=>Enumerable.Range(0,nh).Select(h=>Point(c,h))).ToArray();
R7.NativeOperatingPoint[] Mutate(int index, Func<R7.NativeOperatingPoint,R7.NativeOperatingPoint> f)
{var raw=Raw(); raw[index]=f(raw[index]);return raw;}
R7.Output Produce(R7.NativeOperatingPoint[]? points=null)=>R7.Produce(new[]{Pump()},points??Raw(),Plans());
Run("R7 actual source points -> R3 hydraulic/electric physical operator, SITE and REFERENCE",()=>{
    var source=Produce();
    Assert(source.Complete&&source.Sources.Count==2*nh&&source.SourceLineage.Count==2);
    Assert(source.Sources.All(x=>Math.Abs(x.ElectricKwh-.01)<1e-10));
    Assert(source.Sources.All(x=>x.Source==R6.SourceKind.NativeHourlyHydraulics));
    var bound=R6.Bind(new[]{Pump()},source.Sources,Plans(),Native());
    Assert(bound.SourceHourlyClosure&&bound.NativeH5050PumpClosure&&bound.NativeBindings.Count==2);
    Assert(Math.Abs(bound.SourceDrivenPlans[ClimateBasis.Site].PhysicalPumpHours!.Sum(x=>x.ElectricKwh)-87.6)<1e-6);
    var audited=IntegratedPhysicalClosureAudit.Audit(
        new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>(),
        Array.Empty<HourlyDispatchResult>(),bound.SourceDrivenPlans);
    var r4=R4.Audit(audited,Native(),bound.NativeBindings);
    var devices=bound.NativeBindings.Select(x=>new R5.FrozenDeviceBinding(x.Climate,x.PumpId,
        R5.ElectricalDeviceKind.Pump,x.NativeSourceComponentPath,x.FrozenTopologyEvidence,
        x.IndependentDeviceIdentityEvidence)).ToArray();
    var r5=R5.Audit(audited,r4,Native(),devices);
    Assert(r4.PhysicalPumpsMatchedToNativeComponents&&r5.AllImportedElectricityDeviceOwned);
});
Run("monthly H5050 mismatch still rejected by downstream R6",()=>{
    var source=Produce();
    Reject("mismatched native monthly energy",()=>R6.Bind(new[]{Pump()},source.Sources,Plans(),Native(.012)),
        "NATIVE_PUMP_KWH_DIFFERENCE");
});
Run("missing true source does not fabricate 8760 hours",()=>{
    var r=R7.Produce(new[]{Pump()},Array.Empty<R7.NativeOperatingPoint>(),Plans());
    Assert(!r.Complete&&r.Sources.Count==0&&r.Blockers.Contains("NATIVE_HOURLY_HYDRAULIC_OPERATION_MISSING"));
});
Run("no genuine physical circuit plan is a HOLD",()=>{
    var r=R7.Produce(new[]{Pump()},Raw(),new Dictionary<ClimateBasis,P.Plan>());
    Assert(!r.Complete&&r.Sources.Count==0&&r.Blockers.Contains("NATIVE_SOURCE_TWO_CLIMATE_CIRCUIT_PLANS_MISSING"));
});
Reject("single missing hour",()=>Produce(Raw()[1..]),"RAW_YEAR_COUNT_MISMATCH");
Reject("duplicate hour with matching year length",()=>Produce(Mutate(1,x=>x with{HourIndex=0})),"NATIVE_SOURCE_DUPLICATE_OR_MISSING_HOUR");
Reject("wrong year",()=>Produce(Mutate(0,x=>x with{Year=2027})),"NATIVE_SOURCE_CALENDAR_MISMATCH");
Reject("unknown pump identifier",()=>Produce(Mutate(0,x=>x with{PumpId="UNKNOWN"})),"UNAUTHORED_PUMP_SOURCE");
Reject("wrong climate pairing",()=>Produce(Mutate(0,x=>x with{Climate=ClimateBasis.Reference})),"CLIMATE_RAW_YEAR_INCOMPLETE");
Reject("invalid national coefficient provenance",()=>Produce(Mutate(0,x=>x with{NativeCoefficientEvidence="NOT_A_NORMATIVE_METHOD"})),"NATIVE_COEFFICIENT_SOURCE_NOT_TRACED");
Reject("mutable hourly method evidence",()=>Produce(Mutate(0,x=>x with{NativeCoefficientEvidence="H5058:OTHER"})),"NATIVE_COEFFICIENT_SOURCE_NOT_TRACED");
Reject("mutable simulation run",()=>Produce(Mutate(0,x=>x with{SourceRunEvidence="NATIVE_HOURLY:Site:RUN-2"})),"NATIVE_SOURCE_RUN_CHANGED_OR_UNIDENTIFIED");
Reject("pump design pressure exceeded",()=>Produce(Mutate(0,x=>x with{PressurePa=12000})),"DESIGN_HYDRAULIC_LIMIT_EXCEEDED");
Reject("pump flow exceeded",()=>Produce(Mutate(0,x=>x with{VolumeFlowM3s=.0002})),"DESIGN_HYDRAULIC_LIMIT_EXCEEDED");
Reject("rated electrical power exceeded",()=>Produce(Mutate(0,x=>x with{ResolvedExpenditureFactor=30,HeatToFluidKwh=.026,HeatToZoneKwh=.004})),"RATED_PUMP_POWER_EXCEEDED");
Reject("hydraulic work cannot be heat only to the zone",()=>Produce(Mutate(0,x=>x with{HeatToFluidKwh=0,HeatToZoneKwh=.01})),"HYDRAULIC_WORK_MISSING_FROM_FLUID");
Reject("electricity thermal partition conservation",()=>Produce(Mutate(0,x=>x with{HeatToZoneKwh=.005})),"ELECTRIC_PUMP_FIRST_LAW_NOT_CLOSED");
Reject("operating duration is not annualized",()=>Produce(Mutate(0,x=>x with{OperatingHours=2})),"INVALID_HYDRAULIC_SOURCE");
Reject("off pump cannot circulate",()=>Produce(Mutate(0,x=>x with{OperatingHours=0})),"OFF_PUMP_HAS_HYDRAULIC_WORK");
Reject("NaN in native hydraulic input",()=>Produce(Mutate(0,x=>x with{PressurePa=double.NaN})),"NONFINITE_HYDRAULIC_SOURCE");
Run("leap year 8784 native operating points per independent climate",()=>{
    const int leap=2028, n=8784;
    var maps=new Dictionary<ClimateBasis,P.Plan>();
    var raw=new List<R7.NativeOperatingPoint>(2*n);
    foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
    {
        var ordinary=Plan(climate);
        var bonus=ordinary.Circuits.Take(48).Select(x=>x with {HourIndex=x.HourIndex+nh});
        maps.Add(climate,new P.Plan(leap,climate,topo,ordinary.Circuits.Concat(bonus).ToArray()));
        raw.AddRange(Enumerable.Range(0,n).Select(h=>Point(climate,h,leap)));
    }
    var outR7=R7.Produce(new[]{Pump()},raw,maps);
    Assert(outR7.Complete&&outR7.Sources.Count==2*n);
    var outR6=R6.Bind(new[]{Pump()},outR7.Sources,maps,null);
    Assert(outR6.SourceHourlyClosure&&outR6.SourceDrivenPlans.Values.All(x=>x.PhysicalPumpHours!.Count==n));
});
Run("two physical pumps: shared heating/DHW and separate cooling have distinct hourly owners",()=>{
    var cool=Pump() with {PumpId="P2",EquipmentNodeId="HYDRAULIC_PUMP:P2",
        CircuitIds=new[]{"COOL"},Services=new[]{R6.Service.Cooling},
        NativeComponentPath="H5058/P2/STATIC_PUMP",DeviceIdentityEvidence="ZONE_MANAGER:PHYSICAL:P2"};
    var plans=new Dictionary<ClimateBasis,P.Plan>();
    var inputs=new List<R7.NativeOperatingPoint>();
    foreach(var c in new[]{ClimateBasis.Site,ClimateBasis.Reference})
    {
        var heat=Plan(c);
        var cooling=Enumerable.Range(0,nh).Select(h=>new P.Hour(h,"COOL",P.Service.Cooling,
            "Z2","Z2","P2",.523,.5,.02,.01,0,.003,.002,"H5058:native-hour"));
        plans.Add(c,heat with{Circuits=heat.Circuits.Concat(cooling).ToArray()});
        inputs.AddRange(Enumerable.Range(0,nh).Select(h=>Point(c,h)));
        inputs.AddRange(Enumerable.Range(0,nh).Select(h=>Point(c,h) with {
            PumpId="P2",OperatingHours=.5,HeatToFluidKwh=.003,
            HeatToZoneKwh=.002,NativeCoefficientEvidence="H5058:RESOLVED_HOURLY_FACTOR:SYS-1"}));
    }
    var output=R7.Produce(new[]{Pump(),cool},inputs,plans);
    Assert(output.Complete&&output.Sources.Count==4*nh);
    Assert(Math.Abs(output.Sources.Where(x=>x.PumpId=="P1"&&x.Climate==ClimateBasis.Site)
        .Sum(x=>x.ElectricKwh)-87.6)<1e-6);
    Assert(Math.Abs(output.Sources.Where(x=>x.PumpId=="P2"&&x.Climate==ClimateBasis.Site)
        .Sum(x=>x.ElectricKwh)-43.8)<1e-6);
    var bound=R6.Bind(new[]{Pump(),cool},output.Sources,plans,null);
    Assert(bound.SourceHourlyClosure&&bound.SourceDrivenPlans[ClimateBasis.Site].PhysicalPumpHours!.Count==nh*2);
    var physical=P.Audit(bound.SourceDrivenPlans[ClimateBasis.Site]);
    Assert(physical.IndependentlyReceiptedPhysicalPumps&&physical.PhysicalPumpMonths.Count==24);
});
Console.WriteLine($"Stage72R7 NativeHydraulicProducer: {cases-fail}/{cases} PASS; failures={fail}");
Environment.Exit(fail==0?0:1);
