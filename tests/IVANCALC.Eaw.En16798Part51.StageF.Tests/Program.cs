using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using F=IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
int checks=0;
void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("FAIL: "+why);checks++;}
void Close(double actual,double expected,string why,double rel=1e-11){Check(double.IsFinite(actual)&&Math.Abs(actual-expected)<=rel*Math.Max(1,Math.Abs(expected)),why+" expected="+expected+" actual="+actual);}
void MustReject(Action action,string why)
{
  bool rejected=false;
  try {action();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}
  Check(rejected,why);
}
var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"stage_f_python_oracle.json")));
foreach(var row in json.RootElement.EnumerateArray())
{
 var key=row.GetProperty("key").GetString();
 var a=row.GetProperty("args").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
 double found=key switch {
  "HR39a"=>F.RecoveryUncontrolledC(a[0],a[1],a[2]),
  "HR39b"=>F.RecoveryHeatingLimitedC(a[0],a[1],a[2],a[3],a[4]),
  "HR39c"=>F.RecoveryCoolingLimitedC(a[0],a[1],a[2],a[3],a[4]),
  "HR39d"=>F.RecoveryOtherwiseC(a[0]),
  "HR_X"=>F.RecoveryHumidity(a[0],a[1],a[2]),
  "ROTARY_X"=>F.RotaryMoistureEfficiency(a[0],a[1],a[2],a[3],a[4]),
  "OTHER_X"=>F.OtherMoistureEfficiency(a[0],a[1]),
  "MIN_VAR"=>F.MinOutdoorVariable(a[0],a[1..4],a[4..7]),
  "MIN_FIXED"=>F.MinOutdoorFixed(a[0],a[1..4],a[4]),
  "MIX_T"=>F.MixTemperature(a[0],a[1],a[2]),
  "MIX_X"=>F.MixHumidity(a[0],a[1],a[2]),
  "CURRENT_F"=>F.CurrentOutdoorFraction(a[0],a[1],a[2],a[3],a[4]),
  "COOL_TARGET"=>F.ControlledCoolingTargetC(a[0],a[1],a[2]),
  "COOL_X"=>F.RequiredCoolingHumidity(a[0],a[1],a[2]),
  "HUM_X"=>F.HumidifierOutputHumidity(a[0],a[1]),
  "HUM_DT"=>F.NonSteamHumidifierTemperatureChangeK(a[0],a[1],a[2],a[3]),
  "FAN_DT"=>F.FanTemperatureRiseK(a[0],a[1],a[2],a[3],a[4]),
  "HEAT_T"=>F.ActualAfterHeatingC(a[0],a[1],a[2],a[3],a[4],a[5]),
  "VARIABLE_Q"=>F.VariableSupplyFlow(a[0],a[1],a[2],a[3]),
  _=>throw new Exception("unknown key "+key)
 };
 Close(found,row.GetProperty("expected").GetDouble(),"Python comparison "+key);
}
static V.Receipt P(string id,V.PathCategory category,double volume,double mass)
 =>new(id,category,volume,mass,"MODEL:PHYSICAL_FLOW");
static C.HourBoundary Physical(string scenario,int hour,double supplyC)
{
 var items=new[]{P("SUP",V.PathCategory.MechanicalSupply,1000,1200),
  P("EXT",V.PathCategory.MechanicalExtract,-900,-1080),P("LEAK",V.PathCategory.Leakage,-100,-120)};
 var flow=new V.Result("Z1",scenario,hour,0,0,1,items,1000,900,0,100,1200,1200,"EN16798-7:ACTUAL");
 return new C.HourBoundary(flow,supplyC,0,1005,335,0,335,supplyC,"EN16798-7");
}
static F.StateInput State(string scenario,int hour,double fraction=1,bool steam=false)
{
 double rho=1.2,cp=.000279,q=1000, evap=.680;
 double xr=F.RecoveryHumidity(.004,.5,.008);
 double mr=F.MixHumidity(fraction,.008,xr);
 double tr=F.RecoveryUncontrolledC(5,.7,22);
 double mt=F.MixTemperature(fraction,22,tr);
 const double xcool=.0055,xc=.0065,tCool=15.5;
 var cooling=E.CoolingCoilKwh(rho,cp,q,mt,tCool,evap,mr,xcool,1);
 var water=E.HumidificationWaterKg(q,rho,xc,xcool,1);
 var humidDelta=steam?0:F.NonSteamHumidifierTemperatureChangeK(evap,cp,xc,xcool);
 var fanRise=F.FanTemperatureRiseK(500,.8,rho,cp,.6);
 var heating=rho*cp*q*(18-tCool+humidDelta-fanRise);
 return new F.StateInput("Z1",scenario,hour,"AHU1","MODEL:AHU1",5,.004,22,.008,.7,.5,fraction,
  tCool,xcool,xc,steam,evap,heating,cooling,water,.8,rho,cp,500,400,.6,.65,.1,.05,.01);
}
var trial=F.Resolve(State("SITE",0),Physical("SITE",0,18),1);
Close(trial.FinalMechanicalSupplyC,18,"coupled temperature");
Close(trial.Energy.CoolingCoilRemovedKwh,State("SITE",0).ActualCoolingCoilKwh,"cooling energy preserved");
Close(trial.Energy.HeatingCoilRequiredKwh,State("SITE",0).ActualHeatingCoilKwh,"heating energy preserved");
Close(trial.Energy.HumidificationWaterDemandKg,State("SITE",0).ActualHumidifierWaterKg,"humidity mass preserved");
Check(trial.Energy.FanElectricKwh>0 && trial.Status.EndsWith("H5057_H5050_HOLD"),"no H5050 double posting");
var steamTrial=F.Resolve(State("SITE",0,steam:true),Physical("SITE",0,18),1);
Close(steamTrial.HumidifierDeltaK,0,"steam humidifier has no nonsteam Delta T");
for(int n=0;n<2;n++)
{
 string scenario=n==0?"SITE":"REFERENCE";int count=n==0?8760:8784;
 double totalFan=0,totalWater=0;
 for(int h=0;h<count;h++)
 {
   var resolved=F.Resolve(State(scenario,h),Physical(scenario,h,18),1);
   totalFan+=resolved.Energy.FanElectricKwh;
   totalWater+=resolved.Energy.HumidificationWaterDemandKg;
 }
 Close(totalFan,count*trial.Energy.FanElectricKwh,"annual fan energy "+scenario,1e-8);
 Close(totalWater,count*trial.Energy.HumidificationWaterDemandKg,"annual humidity mass "+scenario,1e-8);
}
var states24=Enumerable.Range(0,24).Select(i=>State("SITE",i)).ToArray();
var phys24=Enumerable.Range(0,24).Select(i=>Physical("SITE",i,18)).ToArray();
var audit24=F.AuditYear(new Dictionary<string,IReadOnlyList<F.StateInput>>{{"Z1",states24}},
    new Dictionary<string,IReadOnlyList<C.HourBoundary>>{{"Z1",phys24}},Enumerable.Repeat(1d,24).ToArray());
Close(audit24.FanKwh,24*trial.Energy.FanElectricKwh,"AHU plant annual audit no duplicate");
Check(audit24.PhysicalDevices==1&&audit24.NationalPostingStatus.StartsWith("HOLD"),"H5050 no second posting");
MustReject(()=>F.AuditYear(new Dictionary<string,IReadOnlyList<F.StateInput>>{{"Z1",states24[..23]}},
  new Dictionary<string,IReadOnlyList<C.HourBoundary>>{{"Z1",phys24}},Enumerable.Repeat(1d,24).ToArray()),"incomplete annual timeline");
MustReject(()=>F.AuditYear(new Dictionary<string,IReadOnlyList<F.StateInput>>{{"Z1",states24.Select((v,i)=>i==23?v with {Source="MODEL:DIFFERENT"}:v).ToArray()}},
  new Dictionary<string,IReadOnlyList<C.HourBoundary>>{{"Z1",phys24}},Enumerable.Repeat(1d,24).ToArray()),"source provenance changes");
MustReject(()=>F.Resolve(State("SITE",0,fraction:.75),Physical("SITE",0,18),1),"recirculation needs plant-level AHU fan flow");
MustReject(()=>F.Resolve(State("SITE",0) with {ActualCoolingCoilKwh=3},Physical("SITE",0,18),1),"independent coil source mismatch");
MustReject(()=>F.Resolve(State("SITE",0) with {ActualHumidifierWaterKg=2},Physical("SITE",0,18),1),"water conservation");
MustReject(()=>F.Resolve(State("SITE",0),Physical("SITE",0,19),1),"ISO actual mechanical supply mismatch");
MustReject(()=>F.Resolve(State("SITE",0),Physical("REFERENCE",0,18),1),"cross scenario");
MustReject(()=>F.Resolve(State("SITE",0) with {MoistureRecoveryEfficiency=1.5},Physical("SITE",0,18),1),"invalid recovery efficiency");
MustReject(()=>F.Resolve(State("SITE",0) with {PostCoolingX=.012},Physical("SITE",0,18),1),"humidification/dehumidification sign");
MustReject(()=>F.Resolve(State("SITE",0) with {Source="UNVERIFIED"},Physical("SITE",0,18),1),"unknown source lineage");
MustReject(()=>F.MinOutdoorVariable(.8,new[]{100d},new[]{0d}),"zero denominator");
Console.WriteLine($"EN16798-5-1 Stage F: {checks}/{checks} PASS; {json.RootElement.GetArrayLength()} independent v0.30 Python vectors; 8760 SITE/8784 REFERENCE source-driven AHU states; H5057/H5050 HOLD");
