using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy;
using F=IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;

var tested=0;
void Check(bool b,string why){if(!b)throw new InvalidOperationException("FAIL "+why);tested++;}
void Near(double a,double b,double t,string why){Check(double.IsFinite(a)&&Math.Abs(a-b)<=t,why+$" {a} != {b}");}
void Reject(Action a,string why){try{a();}catch(InvalidOperationException ex)when(ex.Message.Contains("HOLD")){tested++;return;}throw new InvalidOperationException("FAIL accepted "+why);}
const string inventory="AHU1|MODEL:AHU1|Z1,Z2|1.2|0.000279|0.68|500|400|0.6|0.65|0.8|0.3|true|CO2_HYSTERESIS|1000|800|0.8|-3|VERIFIED_BYPASS|MODEL:CONTROL:AHU1";
var f=H.ParseZoneManager(inventory).Single();
var zones=new I.ZonePassport[]{new("Z1",250,1.2,1100,"MODEL:VOLUME:Z1"),new("Z2",190,1.2,900,"MODEL:VOLUME:Z2")};
G.ZoneHour Zone(string id,string scenario,int hour,double sup,double extract,double t,double x,double required)
{
    var leak=id=="Z1"?-100:0;
    var receipts=new[]{new V.Receipt(id+":SUP",V.PathCategory.MechanicalSupply,sup,sup*1.2,"MODEL:DUCT"),
      new V.Receipt(id+":EXTRACT",V.PathCategory.MechanicalExtract,-extract,-extract*1.2,"MODEL:DUCT"),
      new V.Receipt(id+":LEAK",V.PathCategory.Leakage,leak,leak*1.2,"MODEL:PRESSURE:LEAK")};
    var flow=new V.Result(id,scenario,hour,0,0,1,receipts,sup,extract,0,Math.Max(0,-leak),
         1.2*sup,1.2*(extract-leak),"EN16798-7:ACTUAL");
    var b=new C.HourBoundary(flow,18,5,1005,sup*.335,0,sup*.335,18,"ISO52016:EXECUTED");
    return new G.ZoneHour(id,b,t,x,required,"MODEL:EXECUTED_ZONE_T_X");
}
G.ZoneHour[] ZoneHours(string scenario,int hour)=>new[]{Zone("Z1",scenario,hour,600,500,22,.008,120),
    Zone("Z2",scenario,hour,400,400,24,.009,100)};
G.PlantHour PlantHour(string scenario,int hour,double outdoor,bool frost=false)
{
    var returnC=(500*22+400*24)/900d;
    var returnX=(500*.008+400*.009)/900d;
    var recovered=frost?5:F.RecoveryUncontrolledC(5,.7,returnC);
    var recoveredX=frost?.004:F.RecoveryHumidity(.004,.5,returnX);
    var fraction=outdoor/1000;
    var mixC=F.MixTemperature(fraction,returnC,recovered);
    var mixX=F.MixHumidity(fraction,returnX,recoveredX);
    var postCoolC=Math.Min(15,mixC);
    var postCoolX=Math.Min(.0055,mixX);
    var cool=E.CoolingCoilKwh(1.2,.000279,1000,mixC,postCoolC,.68,mixX,postCoolX,1);
    var water=E.HumidificationWaterKg(1000,1.2,.006,postCoolX,1);
    var humidDelta=F.NonSteamHumidifierTemperatureChangeK(.68,.000279,.006,postCoolX);
    var rise=F.FanTemperatureRiseK(500,.8,1.2,.000279,.6);
    var heat=1.2*.000279*1000*(18-postCoolC+humidDelta-rise);
    return new G.PlantHour("AHU1","MODEL:AHU1",scenario,hour,outdoor,1000-outdoor,900-(1000-outdoor),
        5,5,.004,0,.7,.5,frost?G.HeatRecoveryControl.Bypassed:G.HeatRecoveryControl.Uncontrolled,
        15,frost?-4:5,"MODEL:CONTROL:AHU1",postCoolC,postCoolX,.006,false,heat,cool,water,
        .1,.05,.01,E.FanElectricKwh(1000,0,500,0,.6,1,1),
        E.FanElectricKwh(0,900,0,400,1,.65,1),"MODEL:ACTUAL_PLANT_DISPATCH");
}
I.HourInput Input(string scenario,int i,double outside=800,double source=0.03,bool frost=false)
    =>new(PlantHour(scenario,i,outside,frost),ZoneHours(scenario,i),
        new[]{new I.ZoneCo2Source("Z1",source,"MODEL:PERSON_EMISSION"),
              new I.ZoneCo2Source("Z2",source*.3,"MODEL:PERSON_EMISSION")},
        Array.Empty<I.InterzoneTransfer>(),420,1,"MODEL:ACTUAL_CO2_SOURCE");

var parsed=I.ParseZoneManagerZones("Z1|250|1.2|1100|MODEL:VOLUME:Z1; Z2|190|1.2|900|MODEL:VOLUME:Z2");
Check(parsed.Count==zones.Length&&parsed[0]==zones[0],"Zone Manager frozen CO2 topology");
Reject(()=>I.ParseZoneManagerZones("Z1|250|1.2|1100|MODEL:S;Z1|200|1.2|900|MODEL:S"),"duplicate CO2 authored zone");
Reject(()=>I.ParseZoneManagerZones("Z1|-1|1.2|1100|MODEL:S"),"negative CO2 room volume");
Reject(()=>I.ParseZoneManagerZones("Z1|250|1.2|1100|GUESSED"),"unproven zone air state");
var ppm=new Dictionary<string,double>{{"Z1",1100},{"Z2",900}};
var initial=I.Step(f,zones,ppm,false,Input("SITE",0));
Check(initial.HighCo2Demand,"CO2 high demand h0");
Near(initial.MinimumOutdoorFraction,.8,1e-12,"commanded outdoor fraction");
Check(initial.Zones.Count==2&&initial.Zones.All(x=>Math.Abs(x.ResidualKg)<1e-9),"mass closure exact");
Check(initial.Zones.Single(x=>x.ZoneId=="Z1").EndPpm<1100,"CO2 falls under ventilation");
Check(initial.SupplyCo2Ppm>=420&&initial.SupplyCo2Ppm<1100,"recirculation CO2 correctly mixed");
Near(initial.Zones.Single(x=>x.ZoneId=="Z1").EndPpm,614.1210174383469,1e-9,"independent analytical Z1 CO2 transport");
Near(initial.Zones.Single(x=>x.ZoneId=="Z2").EndPpm,593.1289052215419,1e-9,"independent analytical Z2 CO2 transport");
Near(initial.ReturnCo2Ppm,(500*1100+400*900)/900d,1e-9,"return air uses actual extract mass");
Check(initial.PhysicalAhu.TotalFanElectricKwh>0,"one physical fan receipt");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0,400)),"unexecuted CO2 high-air command");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {Co2Generation=new[]{
     new I.ZoneCo2Source("Z1",.03,"MODEL:G"),new I.ZoneCo2Source("Z2",.02,"PROFILE:OCCUPANCY")}}),
    "CO2 emission without independent provenance");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {OutdoorCo2Ppm=double.NaN}),"bad weather CO2");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {InterzoneAir=new[]{
     new I.InterzoneTransfer("EDGE","Z1","Z2",10,"MODEL:PRESSURE_NETWORK:1")}}),"unbalanced interzone network");
var links=new[]{new I.InterzoneTransfer("12","Z1","Z2",10,"MODEL:PRESSURE_NETWORK:PAIR"),
    new I.InterzoneTransfer("21","Z2","Z1",10,"MODEL:PRESSURE_NETWORK:PAIR")};
var withTransfers=I.Step(f,zones,ppm,false,Input("SITE",0) with {InterzoneAir=links});
Check(withTransfers.Zones.All(x=>Math.Abs(x.ResidualKg)<1e-9),"mass-balanced pressure sourced interzone transfer");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {InterzoneAir=links.Select((x,i)=>i==1?x with {Id="12"}:x).ToArray()}),"duplicate interzone edge");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {PhysicalPlantHour=PlantHour("REFERENCE",0,800)}),"SITE/REFERENCE flow mismatch");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {ExecutedZoneHours=ZoneHours("SITE",1)}),"different ISO hour");
Reject(()=>I.Step(f,zones,ppm,false,Input("SITE",0) with {PhysicalPlantHour=PlantHour("SITE",0,800) with {ActualSupplyFanElectricKwh=999}}),"double counted fan source");
var noDemand=H.ParseZoneManager(inventory.Replace("CO2_HYSTERESIS","SOURCE_VERIFIED"))[0];
var low=I.Step(noDemand,zones,ppm,false,Input("SITE",0,400));
Near(low.MinimumOutdoorFraction,.3,1e-12,"source mode not converted into CO2 command");
foreach(var (scenario,count) in new[]{("SITE",8760),("REFERENCE",8784)})
{
    var year=Enumerable.Range(0,count).Select(i=>Input(scenario,i,800,i%13==0?.09:.03,i%29==0)).ToArray();
    var audit=I.RunYear(f,zones,year);
    Check(audit.Hours==count,"full climate axis "+scenario);
    Check(audit.Hourly.Count==count,"hourly receipts "+scenario);
    Check(audit.MaximumCo2ConservationResidualKg<1e-8,"full year CO2 closure "+scenario);
    Check(audit.TotalCo2GeneratedKg>0&&audit.PhysicalFanElectricKwh>0,"mass and physical electricity "+scenario);
    Check(audit.Status.Contains("HOLD"),"no invented H5050 closure "+scenario);
    Reject(()=>I.RunYear(f,zones,year[..^1]),"missing last climate hour "+scenario);
    var switched=year.ToArray();switched[100]=Input(scenario=="SITE"?"REFERENCE":"SITE",100);
    Reject(()=>I.RunYear(f,zones,switched),"mixed climate scenario "+scenario);
    var commands=0;var seenHigh=false;var seenLow=false;
    var dispatch=I.DispatchYear(f,zones,scenario,count,cmd=>
    {
        Check(cmd.Hour==commands++,"time-causal command order");
        seenHigh|=cmd.HighCo2Demand;seenLow|=!cmd.HighCo2Demand;
        var outside=cmd.HighCo2Demand?800d:400d;
        return Input(scenario,cmd.Hour,outside,cmd.Hour%17==0?.09:.03,cmd.Hour%29==0);
    });
    Check(dispatch.Hours==count&&commands==count,"automatic causal dispatch "+scenario);
    Check(seenHigh&&seenLow,"controller traverses active/inactive states "+scenario);
    Check(dispatch.MaximumCo2ConservationResidualKg<1e-8,"dispatch mass conservation "+scenario);
    Reject(()=>I.DispatchYear(f,zones,scenario,count,c=>Input(scenario,c.Hour,400)),
        "controller command not actuated "+scenario);
}
Console.WriteLine($"Stage I CO2 causal transport, shared AHU real flows and 8760/8784-hour dispatch: {tested}/{tested} PASS");
