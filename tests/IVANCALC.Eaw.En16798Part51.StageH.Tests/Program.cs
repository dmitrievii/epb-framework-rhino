using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;

var n=0;
void Check(bool ok,string name)
{
 if(!ok)throw new InvalidOperationException("FAIL: "+name);n++;
}
void Close(double actual,double expected,string name)
    =>Check(Math.Abs(actual-expected)<1e-9,name);
void Reject(Action act,string label)
{
 try{act();}catch(InvalidOperationException ex)when(ex.Message.Contains("HOLD",StringComparison.Ordinal)){n++;return;}
 throw new InvalidOperationException("FAIL: accepted forbidden "+label);
}
const string row="AHU-A|MODEL:AHU-A|Z1,Z2|1.2|0.000279|0.68|500|400|0.6|0.65|0.8|0.3|true|CO2_HYSTERESIS|1000|800|0.7|-3|VERIFIED_BYPASS|MODEL:CONTROL:AHU-A";
var roster=H.ParseZoneManager(row);
Check(roster.Count==1,"one authored plant");
var frozen=roster[0];
Check(frozen.Plant.AhuId=="AHU-A"&&frozen.Plant.ZoneIds.Count==2,"identity and zones");
Check(frozen.Demand==H.DemandMode.SensorCo2Hysteresis,"controller mode persisted");
Close(frozen.Plant.MinimumOutdoorAirFraction,.3,"fraction frozen");
Check(frozen.Plant.VerifiedSharedReturnMixingPlenum,"verified plenum frozen");
Check(H.ParseZoneManager(null).Count==0,"absent authoring retains legacy");
Reject(()=>H.ParseZoneManager(row+";"+row),"duplicate physical AHU identity");
Reject(()=>H.ParseZoneManager(row+";"+row.Replace("AHU-A","AHU-B")),"overlapping zone ownership");
Reject(()=>H.ParseZoneManager(row.Replace("|true|","|maybe|")),"unverified mixing plenum");
Reject(()=>H.ParseZoneManager(row.Replace("|0.6|0.65|","|0|0.65|")),"zero supply fan efficiency");
Reject(()=>H.ParseZoneManager(row.Replace("|1000|800|","|750|800|")),"inverted hysteresis");
Reject(()=>H.ParseZoneManager(row.Replace("|MODEL:AHU-A|","|unverified|")),"unproven physical equipment");
Reject(()=>H.ParseZoneManager(row.Replace("CO2_HYSTERESIS","CO2_MAGIC")),"unknown controller");
Reject(()=>H.ParseZoneManager(row[..row.LastIndexOf('|')]),"incomplete passport");
Reject(()=>H.ParseZoneManager(row.Replace("|1.2|","|NaN|")),"nonfinite density");

G.PlantHour Hour(int i,string scenario,double outside,bool bypass)
    =>new("AHU-A","MODEL:AHU-A",scenario,i,outside,1000-outside,200,
        5,5,.004,0,.7,.5,
        bypass?G.HeatRecoveryControl.Bypassed:G.HeatRecoveryControl.Uncontrolled,
        15,bypass?-4:5,"MODEL:CONTROL:AHU-A",15,.005,.006,false,
        1,1,.2,.1,.05,.01,1,1,"MODEL:AHU_HOURLY");
H.ControlHour Control(int i,string scenario,double c1,double c2)
    =>new("AHU-A",scenario,i,new Dictionary<string,double>{{"Z1",c1},{"Z2",c2}},
        "MEASURED:CO2_SENSORS","MODEL:CONTROL:AHU-A");

foreach(var (scenario,count) in new[]{("SITE",8760),("REFERENCE",8784)})
{
 var plant=new G.PlantHour[count];var controls=new H.ControlHour[count];
 for(var i=0;i<count;i++)
 {
  // 4 hours low -> 4 hours high -> 4 hours between -> 4 hours low.
  var phase=i%16;
  var high=phase>=4&&phase<12;
  var outside=high?800d:400d;
  var frost=i%37==0;
  plant[i]=Hour(i,scenario,outside,frost);
  controls[i]=Control(i,scenario,phase<4||phase>=12?700:phase<8?1100:900,700);
 }
 var accepted=H.VerifyYear(frozen,plant,controls);
 Check(accepted.Count==count,"full non-leap/leap calendar");
 Check(accepted[0].FrostBypassRequired,"frost protection initial hour");
 Check(!accepted[3].DemandActive&&accepted[4].DemandActive&&accepted[11].DemandActive&&
       !accepted[12].DemandActive,"CO2 two-threshold hysteresis");
 Close(accepted[6].MinimumOutdoorFraction,.7,"high CO2 outdoor control");
 Close(accepted[13].MinimumOutdoorFraction,.3,"lower threshold returns baseline");
 Check(accepted.All(x=>x.Status.Contains("HOLD",StringComparison.Ordinal)),"read-only no double posting");
 Reject(()=>H.VerifyYear(frozen,plant[..^1],controls[..^1]),"short physical year");
 Reject(()=>H.VerifyYear(frozen,plant,null),"CO2 without sensor evidence");
 var invalid=controls.ToArray();invalid[0]=invalid[0] with {SensorEvidence="PROFILE:OCCUPANCY"};
 Reject(()=>H.VerifyYear(frozen,plant,invalid),"occupancy assumed as sensor");
 invalid=controls.ToArray();invalid[0]=invalid[0] with {MeasuredZoneCo2Ppm=new Dictionary<string,double>{{"Z1",700}}};
 Reject(()=>H.VerifyYear(frozen,plant,invalid),"missing sensor zone");
 invalid=controls.ToArray();invalid[1]=invalid[1] with {ControlEvidence="MODEL:DIFFERENT"};
 Reject(()=>H.VerifyYear(frozen,plant,invalid),"unbound controls");
 var bad=plant.ToArray();bad[5]=bad[5] with {OutdoorIntakeM3H=400,RecirculationM3H=600};
 Reject(()=>H.VerifyYear(frozen,bad,controls),"CO2 demanded outdoor flow not actually delivered");
 bad=plant.ToArray();bad[0]=bad[0] with {RecoveryControl=G.HeatRecoveryControl.Uncontrolled};
 Reject(()=>H.VerifyYear(frozen,bad,controls),"frost bypass failed");
 bad=plant.ToArray();bad[10]=bad[10] with {Scenario=scenario=="SITE"?"REFERENCE":"SITE"};
 Reject(()=>H.VerifyYear(frozen,bad,controls),"mixed site reference");
 bad=plant.ToArray();bad[7]=bad[7] with {Hour=8};
 Reject(()=>H.VerifyYear(frozen,bad,controls),"gap in calendar");
}
var manual=H.ParseZoneManager(row.Replace("CO2_HYSTERESIS","SOURCE_VERIFIED").Replace("VERIFIED_BYPASS","SOURCE_VERIFIED"))[0];
Check(manual.Demand==H.DemandMode.SourceVerified&&manual.Frost==H.FrostStrategy.SourceVerified,"source verified controller");
var manualPlant=Enumerable.Range(0,8760).Select(i=>Hour(i,"SITE",400,false)).ToArray();
Check(H.VerifyYear(manual,manualPlant,null).Count==8760,"source verified doesn't fabricate sensor data");
Console.WriteLine($"Stage H native AHU physical authoring and controller: {n}/{n} PASS");

// Independent original-national monthly evidence, not derived from physical
// fan receipts by the production method. These purpose-built fixtures prove
// the reconciliation rejects bad zonal ownership and mismatched H5050 rows.
{
 var months=Enumerable.Range(0,8760).Select(i=>i/730+1).ToArray();
 var receipts=Enumerable.Range(0,8760).Select(i=>new G.Receipt(
     "AHU-A","SITE",i,1000,900,400,600,300,.4,
     23,.008,12,.006,15,.006,18,.2,.1,1,1,.5,0,.01,"MODEL:RECEIPT")).ToArray();
 var monthly=Enumerable.Repeat(219d,12).ToArray();
 var energy=new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(monthly);
 var zero=IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>.Zero;
 var change=IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.AirChangeRatePerHour>.Zero;
 IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ZoneResult Z(string id,string ventilationId,bool withFan)
   =>new(new(id),new(ventilationId),
     IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SystemKind.VariableVolumeProcess,
     IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ConditioningKind.Heating,
     change,change,withFan?energy:zero,zero,zero,zero,zero,zero,true,"MODEL:H5057");
 var original=new IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltResult(
     new[]{Z("Z1","VENT-A",true),Z("Z2","VENT-A",false)},
     Array.Empty<IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer>(),
     Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),true,true);
 var independentLinks=new[]{new IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.NativeLink(
     "AHU-A","VENT-A","H5057:VENT-A","H5050:AHU-A:FAN","MODEL:IDENTITY")};
 var national=Enumerable.Range(1,12).Select(m=>new IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy.NationalFanMonth(
     "AHU-A","H5057:VENT-A","H5050:AHU-A:FAN",m,219,219)).ToArray();
 var receiptSet=new Dictionary<string,IReadOnlyList<G.Receipt>>{{"AHU-A",receipts}};
 var matched=IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original,independentLinks,receiptSet,months,national);
 Check(matched.Plants==1&&matched.VerifiedMonths==12,"native fan monthly provenance 12 months");
 Close(matched.PhysicalKwh,2628,"year physical fan energy once");
 Check(matched.Status.Contains("HOLD"),"national read-only not whole-ledger closure");
 Reject(()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original with{H5057_2NumericallyAccepted=false},independentLinks,receiptSet,months,national),
     "unqualified H5057 source");
 Reject(()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original with{Zones=new[]{Z("Z1","VENT-A",true),Z("Z2","OTHER",false)}},
     independentLinks,receiptSet,months,national),"unowned H5057 zone");
 Reject(()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original,independentLinks,receiptSet,months,
     national.Select((x,i)=>i==7?x with{H5050PostedFanKwh=220}:x).ToArray()),
     "national component mismatches physical source");
 Reject(()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original,independentLinks,receiptSet,months,
     national.Select((x,i)=>i==7?x with{H5050ComponentId="OTHER"}:x).ToArray()),
     "national component identity drift");
 Reject(()=>IVANCALC.Eaw.BuildingIntegration.En16798Part51NationalFanOwnership.Audit(
     roster,original,independentLinks,receiptSet,months,
     national[..^1]),"national month missing");
}
Console.WriteLine($"Stage H including national fan provenance: {n}/{n} PASS");
