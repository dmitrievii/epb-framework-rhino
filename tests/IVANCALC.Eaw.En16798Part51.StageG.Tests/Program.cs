using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using F=IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
using B=IVANCALC.Eaw.Grasshopper.Runtime.En16798Part51CalculateBinding;

int checks=0;
void Check(bool pass,string name) {if(!pass)throw new InvalidOperationException("FAIL: "+name);checks++;}
void Close(double a,double b,string name) {Check(double.IsFinite(a)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Abs(b)),name+$" {a} vs {b}");}
void Reject(Action a,string name){bool rejected=false;try{a();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}Check(rejected,name);}
static G.Plant Plant() => new("AHU1","MODEL:AHU1",new[]{"Z1","Z2"},1.2,.000279,.680,500,400,.6,.65,.8,.3,true);
static G.ZoneHour Zone(string name,string scenario,int hour,double qSup,double qEx,double returnC,double x,double minOutdoor,double finalC=18)
{
    var receipts=new V.Receipt[]{
      new(name+":SUP",V.PathCategory.MechanicalSupply,qSup,qSup*1.2,"MODEL:SUP"),
      new(name+":EX",V.PathCategory.MechanicalExtract,-qEx,-qEx*1.2,"MODEL:EX"),
      new(name+":LEAK",V.PathCategory.Leakage,0,0,"MODEL:LEAK")};
    var flow=new V.Result(name,scenario,hour,0,0,1,receipts,qSup,qEx,0,0,qSup*1.2,qEx*1.2,"EN16798-7");
    var b=new C.HourBoundary(flow,finalC,5,1005,qSup*.335,qEx*.335,(qSup+qEx)*.335,finalC,"PHYSICAL");
    return new G.ZoneHour(name,b,returnC,x,minOutdoor,"MODEL:ZONE_AIR");
}
static G.ZoneHour[] Zones(string scenario,int h,double finalC=18)=>new[]{
    Zone("Z1",scenario,h,600,500,22,.008,120,finalC),
    Zone("Z2",scenario,h,400,400,24,.009,100,finalC)};
static G.PlantHour Hour(string scenario,int h,G.HeatRecoveryControl control=G.HeatRecoveryControl.Uncontrolled,
                       double outdoor=400,double recirc=600,double exhaust=300)
{
    var p=Plant();
    var tReturn=(500*22+400*24)/900d;
    var xReturn=(500*.008+400*.009)/900d;
    var tempLimit=control switch {G.HeatRecoveryControl.HeatingLimited=>10d,G.HeatRecoveryControl.CoolingLimited=>16d,_=>18d};
    var tRecover=control switch {
        G.HeatRecoveryControl.Bypassed=>5d,
        G.HeatRecoveryControl.HeatingLimited=>F.RecoveryHeatingLimitedC(tempLimit,5,.7,tReturn,5),
        G.HeatRecoveryControl.CoolingLimited=>F.RecoveryCoolingLimitedC(tempLimit,5,.7,tReturn,5),
        _=>F.RecoveryUncontrolledC(5,.7,tReturn)};
    var xRecover=control==G.HeatRecoveryControl.Bypassed?.004:F.RecoveryHumidity(.004,.5,xReturn);
    var fraction=outdoor/1000;
    var tMix=F.MixTemperature(fraction,tReturn,tRecover);
    var xMix=F.MixHumidity(fraction,xReturn,xRecover);
    var cooling=E.CoolingCoilKwh(1.2,.000279,1000,tMix,15,.68,xMix,.0055,1);
    var water=E.HumidificationWaterKg(1000,1.2,.006,.0055,1);
    var humidDelta=F.NonSteamHumidifierTemperatureChangeK(.68,.000279,.006,.0055);
    var rise=F.FanTemperatureRiseK(500,.8,1.2,.000279,.6);
    var heating=1.2*.000279*1000*(18-15+humidDelta-rise);
    var fanS=E.FanElectricKwh(1000,0,500,0,.6,1,1);
    var fanE=E.FanElectricKwh(0,900,0,400,1,.65,1);
    return new G.PlantHour("AHU1","MODEL:AHU1",scenario,h,outdoor,recirc,exhaust,5,5,.004,0,
        .7,.5,control,tempLimit,5,"MODEL:HR_CONTROL",15,.0055,.006,false,heating,cooling,water,
        .1,.05,.01,fanS,fanE,"MODEL:HOURLY_STATE");
}
var result=G.Evaluate(Plant(),Hour("SITE",0),Zones("SITE",0),1);
Close(result.PlantSupplyM3H,1000,"shared supply");
Close(result.PlantExtractM3H,900,"shared extract");
Close(result.OutdoorIntakeM3H,400,"outside intake independent");
Close(result.RecirculationM3H,600,"recirculation");
Close(result.OutdoorFraction,.4,"outside fraction");
Close(result.FinalSupplyC,18,"ISO supply state");
Close(result.TotalFanElectricKwh,E.FanElectricKwh(1000,900,500,400,.6,.65,1),"fan once");
Close(result.HumidifierWaterKg,.6,"water conservation");
Check(result.Provenance.Contains("H5057_H5050_HOLD"),"no national double posting");
var heatingLimited=G.Evaluate(Plant(),Hour("SITE",0,G.HeatRecoveryControl.HeatingLimited),Zones("SITE",0),1);
Close(heatingLimited.RecoveredOutdoorC,10,"limited heating HR source route");
var coolingLimited=G.Evaluate(Plant(),Hour("SITE",0,G.HeatRecoveryControl.CoolingLimited),Zones("SITE",0),1);
Close(coolingLimited.RecoveredOutdoorC,F.RecoveryUncontrolledC(5,.7,(500*22+400*24)/900d),"limited cooling HR source route");
var bypass=G.Evaluate(Plant(),Hour("SITE",0,G.HeatRecoveryControl.Bypassed),Zones("SITE",0),1);
Close(bypass.RecoveredOutdoorC,5,"verified bypass temperature");
Close(bypass.RecoveredOutdoorX,.004,"verified bypass humidity");
Close(bypass.TotalFanElectricKwh,result.TotalFanElectricKwh,"fan independent of HR");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{OutdoorIntakeM3H=0},Zones("SITE",0),1),"intake+recirc mass balance");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{OutdoorIntakeM3H=100,RecirculationM3H=900,ExhaustM3H=0},Zones("SITE",0),1),"outdoor minimum required");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{ExhaustM3H=600},Zones("SITE",0),1),"extract mass balance");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{ActualSupplyFanElectricKwh=2},Zones("SITE",0),1),"fan physical electricity source");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{RecoveryControl=G.HeatRecoveryControl.CoolingLimited, RecoveryTemperatureLimitC=28},Zones("SITE",0),1),"passive recovery cannot heat above extract air");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{ActualCoolingCoilKwh=0},Zones("SITE",0),1),"coil physics source");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{ActualHumidifierWaterKg=0},Zones("SITE",0),1),"humidifier water physical source");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0),Zones("REFERENCE",0),1),"scenario mismatch");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0),Zones("SITE",0,20),1),"ISO temperature mismatch");
Reject(()=>G.Evaluate(Plant() with{ZoneIds=new[]{"Z1","Z1"}},Hour("SITE",0),Zones("SITE",0),1),"duplicate zones");
Reject(()=>G.Evaluate(Plant() with{VerifiedSharedReturnMixingPlenum=false},Hour("SITE",0),Zones("SITE",0),1),"no verified mixing plenum");
Reject(()=>G.Evaluate(Plant() with{MinimumOutdoorAirFraction=.8},Hour("SITE",0),Zones("SITE",0),1),"frozen outdoor minimum");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{EquipmentSource="MODEL:DIFFERENT"},Zones("SITE",0),1),"physical source identity mismatch");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0),Zones("SITE",0).Select((z,i)=>i==0?z with {Boundary=z.Boundary with {Airflow=z.Boundary.Airflow with {Receipts=z.Boundary.Airflow.Receipts.Select(r=>r.Category==V.PathCategory.MechanicalSupply?r with {SignedMassKgH=r.SignedMassKgH*1.1}:r).ToArray()}}}:z).ToArray(),1),"isodense flow mass check");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0) with{HourSource=""},Zones("SITE",0),1),"hour source missing");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0),Zones("SITE",0)[..1],1),"missing linked zone");
Reject(()=>G.Evaluate(Plant(),Hour("SITE",0),Zones("SITE",0),0),"non-positive time interval");
var src1=Enumerable.Range(0,24).Select(i=>Zones("SITE",i)[0]).ToArray();
var src2=Enumerable.Range(0,24).Select(i=>Zones("SITE",i)[1]).ToArray();
var claimed=new Dictionary<string,IReadOnlyList<G.ZoneHour>>{{"Z1",src1},{"Z2",src2}};
var real=new Dictionary<string,IReadOnlyList<C.HourBoundary>>{
  {"Z1",src1.Select(z=>z.Boundary).ToArray()}, {"Z2",src2.Select(z=>z.Boundary).ToArray()}};
var bound=B.BindToExecuted(claimed,real);
Check(bound.Count==2&&bound["Z1"].Count==24,"verified production binding to executed ISO");
Reject(()=>B.BindToExecuted(claimed,new Dictionary<string,IReadOnlyList<C.HourBoundary>>{
  {"Z1",src1.Select((z,i)=>i==0?z.Boundary with{MechanicalSupplyTemperatureC=20}:z.Boundary).ToArray()},
  {"Z2",real["Z2"]}}),"forged ISO supply-temperature provenance rejected");
Reject(()=>B.BindToExecuted(claimed,new Dictionary<string,IReadOnlyList<C.HourBoundary>>{
  {"Z1",src1.Select((z,i)=>i==0?z.Boundary with{Airflow=z.Boundary.Airflow with{MechanicalSupplyM3H=20}}:z.Boundary).ToArray()},
  {"Z2",real["Z2"]}}),"forged executed ISO flow rejected");
// National values are independent evidence in production, never synthesized
// from this physical source. These equal-valued fixtures test reconciliation only.
var physicalMonths=Enumerable.Range(0,12).Select(i=>G.Evaluate(Plant(),Hour("SITE",i),Zones("SITE",i),1)).ToArray();
var monthAxis=Enumerable.Range(1,12).ToArray();
var nativeMonths=Enumerable.Range(1,12).Select(m=>new E.NationalFanMonth("AHU1","H5057:AHU1",
    "H5050:FAN_AHU1",m,result.TotalFanElectricKwh,result.TotalFanElectricKwh)).ToArray();
var matching=G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis,nativeMonths);
Close(matching.PhysicalFanKwh,12*result.TotalFanElectricKwh,"national physical fan reconciliation");
Check(matching.MatchedDeviceMonths==12&&matching.Status.Contains("HOLD"),"no additional H5050 posting");
Reject(()=>G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis,
    nativeMonths.Select((m,i)=>i==6?m with {H5050PostedFanKwh=m.H5050PostedFanKwh*1.1}:m).ToArray()),
    "national H5050 mismatch");
Reject(()=>G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis,
    nativeMonths.Select((m,i)=>i==6?m with {H5050ComponentId="H5050:DIFFERENT"}:m).ToArray()),
    "changing H5050 component identity");
Reject(()=>G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis,
    nativeMonths.Select((m,i)=>i==6?m with {H5057SourceId="H5057:WRONG"}:m).ToArray()),
    "changing H5057 plant source");
Reject(()=>G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis,
    nativeMonths.Select((m,i)=>i==6?m with {MonthOneBased=6}:m).ToArray()),
    "duplicate national month");
Reject(()=>G.ReconcileNationalFanMonths(
    new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU1",physicalMonths}},monthAxis[..^1],nativeMonths),
    "incomplete national calendar");
foreach(var (scenario,number) in new[]{("SITE",8760),("REFERENCE",8784)})
{
 var ph=Enumerable.Range(0,number).Select(i=>Hour(scenario,i)).ToArray();
 var zs1=Enumerable.Range(0,number).Select(i=>Zones(scenario,i)[0]).ToArray();
 var zs2=Enumerable.Range(0,number).Select(i=>Zones(scenario,i)[1]).ToArray();
 var calendar=Enumerable.Repeat(1d,number).ToArray();
 var annual=G.AuditYear(new Dictionary<string,G.Plant>{{"AHU1",Plant()}},
     new Dictionary<string,IReadOnlyList<G.PlantHour>>{{"AHU1",ph}},
     new Dictionary<string,IReadOnlyList<G.ZoneHour>>{{"Z1",zs1},{"Z2",zs2}},calendar);
 Close(annual.FanKwh,number*result.TotalFanElectricKwh,"annual fan once "+scenario);
 Close(annual.CoolingCoilKwh,number*result.CoolingCoilKwh,"annual cooling coil "+scenario);
 Check(annual.Plants==1&&annual.Zones==2,"shared plant year topology");
 Check(annual.Status.StartsWith("HOLD"),"national ledger still HOLD");
 Reject(()=>G.AuditYear(new Dictionary<string,G.Plant>{{"AHU1",Plant()}},
     new Dictionary<string,IReadOnlyList<G.PlantHour>>{{"AHU1",ph[..^1]}},
     new Dictionary<string,IReadOnlyList<G.ZoneHour>>{{"Z1",zs1},{"Z2",zs2}},calendar),"incomplete plant source year");
 Reject(()=>G.AuditYear(new Dictionary<string,G.Plant>{{"AHU1",Plant()}},
     new Dictionary<string,IReadOnlyList<G.PlantHour>>{{"AHU1",ph.Select((p,i)=>i==number-1?p with{Scenario="SITE"==scenario?"REFERENCE":"SITE"}:p).ToArray()}},
     new Dictionary<string,IReadOnlyList<G.ZoneHour>>{{"Z1",zs1},{"Z2",zs2}},calendar),"mixed SITE/REFERENCE year");
}
Console.WriteLine($"Stage G shared AHU: {checks}/{checks} PASS: two-zone source-driven recirculation, 8760/8784 hours, no fan duplicate, H5057/H5050 HOLD");
