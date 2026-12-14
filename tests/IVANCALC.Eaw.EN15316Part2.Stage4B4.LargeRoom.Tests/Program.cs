using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2LargeRoomEquations;

int checks=0;
void Assert(bool yes,string note){if(!yes)throw new Exception("FAIL "+note);checks++;}
void Near(double actual,double expected,string note,double tolerance=1e-10){Assert(double.IsFinite(actual)&&Math.Abs(actual-expected)<=tolerance*Math.Max(1,Math.Abs(expected)),note+" : "+actual+" versus "+expected);}
void Reject(Action run,string id){try{run();}catch(InvalidOperationException e){Assert(e.Message.Contains(id,StringComparison.Ordinal),"rejected expected "+id+" but was "+e.Message);return;}throw new Exception("Expected rejection "+id);}
const string supplements="im_ctr=0;im_ctr_source=PRODUCT:control-sheet;im_emit=0;im_emit_source=PRODUCT:system-sheet;hydr=0;hydr_source=NATIONAL:heat-network;aut=0;aut_source=PRODUCT:automation-data";
const string warm="variant=horizontal_wall;cert=certified;rad=0;rad_source=PRODUCT:air-emitter;"+supplements;
const string tube="variant=standard;cert=certified;specific_power_w_m2=70;power_source=PRODUCT:tube-70;"+supplements;
const string luminous="variant=improved;cert=certified;specific_power_w_m2=70;power_source=PRODUCT:luminous-70;"+supplements;
EawEn15316Part2EmissionAuthoring Auth(string emitter,string selection,string heights="Z|10")=>new(){Mode="HEATING_MONTHLY",Method="MONTHLY_YEARLY",Applicability="LARGE_ROOM",DataBasis="ANNEX_B_INFORMATIVE",AuthorityReference="BS EN 15316-2:2017 Annex B INFORMATIVE",EmitterCategory=emitter,ControllerCategory="pi_controller",AutomationCategory="standalone",HydraulicCategory="declared_none",RoomHeightByZone=heights,AuxiliaryOwnership="NONE",AnnexBCategorySelection=selection};
EawFrozenEn15316Part2Emission Freeze(EawEn15316Part2EmissionAuthoring a,string[]? zones=null)=>a.Freeze("HEATING",zones??new[]{"Z"},"DOCUMENTED_AUTHORING")!;
var w=Freeze(Auth("warm_air_large",warm));
var wc=En15316Part2MonthlyHeatingRuntime.ParseComponents(w.MonthlyHeatingComponentsK);
Near(wc.StratificationK,2.4375,"B8 warm air Eq6");
Near(wc.ControlK,0.7,"B7 controller");
Near(wc.EmbeddedK,0,"B7 embedded");
Near(wc.RadiationK,0,"sourced warm-air radiation, not implicit");
Assert(w.AnnexBResolutionProvenance.Contains("B.7") && w.AnnexBResolutionProvenance.Contains("B.8") && w.AnnexBResolutionProvenance.Contains("PRODUCT:air-emitter"),"table plus supplement provenance");
var t=Freeze(Auth("radiant_tube_large",tube));
var tc=En15316Part2MonthlyHeatingRuntime.ParseComponents(t.MonthlyHeatingComponentsK);
Near(tc.StratificationK,0.4875,"B8 tube Eq6");
Near(tc.RadiationK,-0.66,"B9 RF and Eq7");
Assert(t.AnnexBResolutionProvenance.Contains("B.9")&&t.AnnexBResolutionProvenance.Contains("CLAUSE_6.4.3_EQ7"),"tube traceable Eq7");
var l=Freeze(Auth("luminous_large",luminous));
Near(En15316Part2MonthlyHeatingRuntime.ParseComponents(l.MonthlyHeatingComponentsK).RadiationK,RadiantEq7(.69,10,70),"B9 luminous improved RF");
Assert(w.Readiness.Contains("STATIC_FROZEN_ONLY"),"Stage3C physically separate");
Assert(t.PhysicalEnergyLedgerOwnership=="EN15316_1_STAGE3C_UNCHANGED","Stage3C unchanged");
Assert(t.MonthlyHeatingNumericReadiness.Contains("FROZEN"),"downstream month can consume frozen components");
// Independently computed Decimal (60 significant digits) cross-language vectors.
var lines=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"fixtures","independent_decimal_50.csv"));
Assert(lines.Length==51,"50 independent fixtures plus header");
foreach(var line in lines.Skip(1)){
 var p=line.Split(',');var d=double.Parse(p[1],CultureInfo.InvariantCulture);var x=double.Parse(p[2],CultureInfo.InvariantCulture);
 var expected=double.Parse(p[4],CultureInfo.InvariantCulture);
 var val=p[0]=="6"?StratificationEq6(d,x):RadiantEq7(x,d,double.Parse(p[3],CultureInfo.InvariantCulture));
 Near(val,expected,"decimal fixture "+p[0]+" "+d);
}
foreach(var (h,grad) in new[]{(4d,0d),(4d,.35d),(6d,.35d),(10d,1d),(50d,0d),(50d,.2d)})Near(StratificationEq6(h,grad),10*(grad/16d)*(.5*h-1.1),"Eq6 boundaries");
foreach(var (rf,h,power) in new[]{(0d,4d,70d),(1d,50d,120d),(.55d,10d,70d),(.69d,6d,80d)})Near(RadiantEq7(rf,h,power),10*(.36/(rf+.2)+.354*Math.Pow(70/power,.12)*Math.Pow(10/h,.15)-.9),"Eq7 boundaries");
foreach(var h in new[]{3.99d,51d,double.NaN,double.PositiveInfinity})Reject(()=>StratificationEq6(h,.3),"4B4-060");
foreach(var grad in new[]{-.001d,double.NaN,double.PositiveInfinity})Reject(()=>StratificationEq6(10,grad),"4B4-060");
foreach(var (rf,h,p) in new[]{(-.1d,10d,70d),(1.1d,10d,70d),(.5d,3d,70d),(.5d,51d,70d),(.5d,10d,0d),(.5d,10d,-1d),(.5d,10d,double.NaN)})Reject(()=>RadiantEq7(rf,h,p),"4B4-061");
foreach(var (variant,gradient,emb) in new[]{("horizontal_wall",1d,0d),("horizontal_wall_low_temp",.35d,0d),("ceiling_outlet",.6d,0d),("ceiling_low_temp",.35d,0d),("vertical_recirculation_two_step",.35d,0d),("vertical_recirculation_pi",.25d,0d)}){
 var auth=Auth("warm_air_large",warm.Replace("variant=horizontal_wall","variant="+variant));
 var c=En15316Part2MonthlyHeatingRuntime.ParseComponents(Freeze(auth).MonthlyHeatingComponentsK);
 Near(c.StratificationK,StratificationEq6(10,gradient),"B8 exact gradient "+variant);
 Near(c.EmbeddedK,emb,"B7 exact embedded "+variant);
}
foreach(var (variant,expectedAt6,expectedAt8) in new[]{("horizontal_wall_low_temp",1.03d,2.93d),("ceiling_low_temp",1.03d,1.76d)}){
 foreach(var (height,expected) in new[]{(6d,expectedAt6),(8d,expectedAt8)}){
  var a=Auth("warm_air_large",warm.Replace("variant=horizontal_wall","variant="+variant)+";strat_method=B7_LOW_TEMP_NOTE","Z|"+height.ToString(CultureInfo.InvariantCulture));
  var c=En15316Part2MonthlyHeatingRuntime.ParseComponents(Freeze(a).MonthlyHeatingComponentsK);
  Near(c.StratificationK,expected,"B7 low-temp footnote directly (not Eq6) "+variant+" "+height);
 }
}
foreach(var (control,c1,c2) in new[]{("unregulated",2.5d,2.5d),("two_step",1.8d,1.6d),("p_controller",1.2d,.7d),("pi_controller",1.2d,.7d),("pi_optimized",.9d,.5d)}){
 foreach(var (cert,expected) in new[]{("not_certified",c1),("certified",c2)}){
  var a=Auth("warm_air_large",warm.Replace("cert=certified","cert="+cert)) with{ControllerCategory=control};
  Near(En15316Part2MonthlyHeatingRuntime.ParseComponents(Freeze(a).MonthlyHeatingComponentsK).ControlK,expected,"B7 exact control/quality path");
 }
}
foreach(var emitter in new[]{"radiant_tube_large","luminous_large"})foreach(var variant in new[]{"standard","improved"}){
 var a=Auth(emitter,(emitter=="radiant_tube_large"?tube:luminous).Replace("variant="+(emitter=="radiant_tube_large"?"standard":"improved"),"variant="+variant));
 var c=En15316Part2MonthlyHeatingRuntime.ParseComponents(Freeze(a).MonthlyHeatingComponentsK);
 Near(c.RadiationK,RadiantEq7(variant=="standard"?.55:.69,10,70),"B9 4 family/variant combinations");
}
// 54 climate-independent frozen height/gradient cross-checks (6 equipment choices × 9 heights).
foreach(var height in new[]{4d,4.5d,5d,6d,7d,8d,9d,10d,12d})
 foreach(var (variant,gradient) in new[]{("horizontal_wall",1d),("horizontal_wall_low_temp",.35d),
   ("ceiling_outlet",.6d),("ceiling_low_temp",.35d),("vertical_recirculation_two_step",.35d),
   ("vertical_recirculation_pi",.25d)})
 {
  var setting=warm.Replace("variant=horizontal_wall","variant="+variant);
  var frozen=Freeze(Auth("warm_air_large",setting,"Z|"+height.ToString(CultureInfo.InvariantCulture)));
  Near(En15316Part2MonthlyHeatingRuntime.ParseComponents(frozen.MonthlyHeatingComponentsK).StratificationK,
   StratificationEq6(height,gradient),"54 exact height/variant cross-checks");
 }
// No inferred missing components, no mismatched zone heights and no categorization without source.
Reject(()=>Freeze(Auth("warm_air_large",warm.Replace("rad_source=PRODUCT:air-emitter;",""))),"4B2-004");
Reject(()=>Freeze(Auth("radiant_tube_large",tube.Replace("power_source=PRODUCT:tube-70;",""))),"4B2-004");
Reject(()=>Freeze(Auth("radiant_tube_large",tube.Replace("power_source=PRODUCT:tube-70","power_source=NATIONAL:guess"))),"4B4-048");
Reject(()=>Freeze(Auth("radiant_tube_large",tube.Replace("specific_power_w_m2=70","specific_power_w_m2=-1"))),"4B4-048");
Reject(()=>Freeze(Auth("warm_air_large",warm.Replace("variant=horizontal_wall","variant=unknown"))),"4B4-043");
Reject(()=>Freeze(Auth("luminous_large",luminous.Replace("variant=improved","variant=bad"))),"4B4-044");
Reject(()=>Freeze(Auth("warm_air_large",warm.Replace("cert=certified","cert=bad"))),"4B4-045");
Reject(()=>Freeze(Auth("warm_air_large",warm+";strat_method=B7_LOW_TEMP_NOTE")),"4B4-046");
Reject(()=>Freeze(Auth("radiant_tube_large",tube+";strat_method=B7_LOW_TEMP_NOTE")),"4B4-046");
Reject(()=>Freeze(Auth("warm_air_large",warm+";power_source=PRODUCT:extra")),"4B4-047");
Reject(()=>Freeze(Auth("radiant_tube_large",tube+";rad=0;rad_source=PRODUCT:double")),"4B4-049");
Reject(()=>Freeze(Auth("warm_air_large",warm+";unknown=0")),"4B4-050");
Reject(()=>Freeze(Auth("warm_air_large",warm,"Z|3.5")),"4A-007");
Reject(()=>Freeze(Auth("warm_air_large",warm,"Z|51")),"4B4-040");
Reject(()=>Freeze(Auth("warm_air_large",warm,"Z|10;Z2|11"),new[]{"Z","Z2"}),"4B4-041");
Reject(()=>Freeze(Auth("radiant_ceiling_panel",warm)),"4B4-042");
Reject(()=>Freeze(Auth("floor_heating_large",warm)),"4B4-042");
Reject(()=>Freeze(Auth("warm_air_large",warm) with {DeclaredTemperatureVariationK=99}),"4B4-051");
Assert((Auth("warm_air_large",warm) with {DataBasis="NATIONAL_REGIONAL"}).Freeze("HEATING",new[]{"Z"},"TEST") is null,"missing jurisdiction fails closed before Annex B");
Reject(()=>Freeze(Auth("warm_air_large",warm) with {AuthorityReference="EN15316-2 Mandatory National Annex"}),"4B2-007");
Reject(()=>Freeze(Auth("warm_air_large",warm) with {AnnexBCategorySelection=warm+";rad=0"}),"4B2-005");
Reject(()=>Freeze(Auth("warm_air_large",warm) with {MonthlyHeatingComponentsK="str=1;ctr=0"}),"4B2-008");
// Explicitly unsupported cooling, central-air family and source-only B.5/B.6.
foreach(var family in new[]{"electric_direct","air_heating","central_AHU","cooling_floor"})Reject(()=>Freeze(Auth(family,warm)),"4B4-042");
Assert(Auth("radiant_tube_large",tube).Fingerprint!=Auth("radiant_tube_large",tube.Replace("specific_power_w_m2=70","specific_power_w_m2=80")).Fingerprint,"frozen source owner invalidates cache");
Assert(JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(JsonSerializer.Serialize(Auth("luminous_large",luminous)))!.Fingerprint==Auth("luminous_large",luminous).Fingerprint,"JSON authoring round-trip");
// External publisher validation gate: only explicitly sourced authoritative documents count.
// The package deliberately contains zero official, independent complete worked examples.
var authoritativeDir=args.Length==2&&args[0]=="--authoritative-dir"?args[1]:null;
int official=0;
if(authoritativeDir is not null){
 if(!Directory.Exists(authoritativeDir))throw new Exception("Authoritative fixture directory does not exist");
 foreach(var file in Directory.GetFiles(authoritativeDir,"*.json")){
  using var j=JsonDocument.Parse(File.ReadAllText(file));var obj=j.RootElement;
  string Field(string key)=>obj.GetProperty(key).GetString()??"";
  var kind=Field("source_kind");var page=Field("page_or_table");var identifier=Field("document_id");
  if(kind is not ("OFFICIAL_PUBLISHER" or "AUTHORIZED_NATIONAL")||page.Length<2||identifier.Length<5)
   throw new Exception("UNQUALIFIED_AUTHORITATIVE_FIXTURE: "+file);
  var formula=Field("equation");var height=obj.GetProperty("height_m").GetDouble();
  var input=obj.GetProperty("input").GetDouble();var expected=obj.GetProperty("expected_k").GetDouble();
  var power= obj.TryGetProperty("specific_power_w_m2",out var pn)?pn.GetDouble():0d;
  Near(formula=="6"?StratificationEq6(height,input):formula=="7"?RadiantEq7(input,height,power):double.NaN,
      expected,"authoritative fixture "+file,1e-8);
  official++;
 }
}
Console.WriteLine($"Stage4B.4 compiled checks: {checks}/{checks} PASS; independent decimal: 50/50; authoritative external worked examples: {official} (0 means NOT CERTIFIED)");
