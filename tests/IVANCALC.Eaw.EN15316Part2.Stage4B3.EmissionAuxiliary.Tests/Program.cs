using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2MonthlyHeatingRuntime;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AuxiliaryRuntime;

int count=0;
void Test(bool b,string name){count++;if(!b)throw new Exception($"EN2 Stage4B3 test #{count}: {name}");}
void Near(double a,double b,string name)=>Test(Math.Abs(a-b)<1e-9*Math.Max(1,Math.Abs(b)),name+" actual:"+a+" expected:"+b);
void Reject(Action a,string marker){bool hit=false;try{a();}catch(InvalidOperationException e){hit=e.Message.Contains(marker,StringComparison.Ordinal);}Test(hit,"must fail: "+marker);}
string hours=string.Join(',',Enumerable.Range(1,12).Select(n=>(n*10).ToString(CultureInfo.InvariantCulture)));
string B13(string category="fan_coil_unit")=>$"basis=B13;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category={category};count=2;hours={hours};hours_source=OPERATION:declared-monthly-fan-hours";
var first=Freeze("UNIT_A",B13(),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","BS EN 15316-2:2017 INFORMATIVE");
Near(first.UnitPowerW,10,"B13 source-rated fan power W");
Near(first.MonthlyOperationHours[0],10,"operation hours January sourced");
var period=Compute(first);
Near(period.Months[0].EnergyKwh,0.2,"Eq (13)-(14) January");
Near(period.AnnualEnergyKwh,15.6,"Eq (13)-(14) year");
Test(period.Months.Count==12 && period.DeviceId=="UNIT_A","device accounting retains identity");
Test(first.PowerSource.Contains("INFORMATIVE TABLE B.13") && first.HoursSource.StartsWith("OPERATION:"),"independent source evidence retained");
foreach(var category in new[]{"electric_direct_fan_coil_unit","storage_dynamic_discharge","storage_continuous_dynamic_discharge"})
{
 var x=Freeze("ID_"+category,B13(category),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE 2017");
 Near(x.UnitPowerW,category.EndsWith("discharge")?12:category=="storage_continuous_dynamic_discharge"?12:10,"exact B13: "+category);
 Near(Compute(x).Months[11].EnergyKwh,x.UnitPowerW*2*120/1000,"B13 monthly numerical: "+category);
}
var act=Freeze("ACT",B13()+";actuator=electric_motor_actuation","LOW_HEIGHT","ANNEX_B_INFORMATIVE","2017 INFORMATIVE");
Near(act.ActuatorReferencePowerW!.Value,0.1,"B12 control-power only");
Near(Compute(act).AnnualEnergyKwh,period.AnnualEnergyKwh,"B12 not inventing Eq(13) energy term");
foreach(var (category,w) in new[]{("luminous_heater",25d),("radiant_tube_le_50kw",80d),("radiant_tube_gt_50kw",100d)})
{
 var x=Freeze(category,$"basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category={category};count=1;hours={hours};hours_source=NATIONAL:running-schedule","LARGE_ROOM","ANNEX_B_INFORMATIVE","2017 INFORMATIVE");
 Near(x.UnitPowerW,w,"B14 direct rated W "+category);
 Near(Compute(x).Months[2].EnergyKwh,w*30/1000,"B14 electricity "+category);
}
foreach(var (category,k) in new[]{("warm_air_atmospheric_axial_fan",0.014),("warm_air_fan_assisted_radial_fan",0.022)})
{
 var x=Freeze(category,$"basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category={category};count=3;hours={hours};hours_source=OPERATION:room-operation;design_load_w=10000;design_load_scope=PER_UNIT;design_load_source=EN12831-1:design-load-report","LARGE_ROOM","ANNEX_B_INFORMATIVE","2017 INFORMATIVE");
 Near(x.UnitPowerW,10000*k,"B14 sourced EN12831-1 rated power");
 Near(Compute(x).Months[0].EnergyKwh,3*10*10000*k/1000,"B14 EN12831-1 monthly calculation");
}
var product=Freeze("PROD","basis=PRODUCT;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=manufacturer_fan;power_w=30;power_source=PRODUCT:datasheet;count=3;hours="+hours+";hours_source=PRODUCT:operation-schedule","LOW_HEIGHT","PRODUCT","manufacturer");
Near(Compute(product).AnnualEnergyKwh,3*30*780/1000d,"product source alternative");
Reject(()=>Freeze("",B13(),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-009");
Reject(()=>Freeze("R",B13().Replace("count=2","count=1.4"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-010");
Reject(()=>Freeze("R",B13().Replace("count=2","count=0"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-010");
Reject(()=>Freeze("R",B13().Replace("count=2","count=-1"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-010");
Reject(()=>Freeze("R",B13().Replace("hours="+hours,"hours=10,20"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-011");
Reject(()=>Freeze("R",B13().Replace("hours="+hours,"hours="+hours.Replace("10,20","999,20")),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-012");
Reject(()=>Freeze("R",B13().Replace("hours="+hours,"hours="+hours.Replace("10,20","NaN,20")),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-004");
Reject(()=>Freeze("R",B13().Replace("hours_source=OPERATION:","hours_source=UNKNOWN:"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-005");
Reject(()=>Freeze("R",B13(),"LARGE_ROOM","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-013");
Reject(()=>Freeze("R",B13(),"LOW_HEIGHT","PRODUCT","INFORMATIVE"),"AUX-013");
Reject(()=>Freeze("R",B13("nonexisting"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-014");
Reject(()=>Freeze("R",B13()+";count=3","LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-002");
Reject(()=>Freeze("R",B13()+";unknown=1","LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-024");
Reject(()=>Freeze("R","basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=warm_air_atmospheric_axial_fan;count=1;hours="+hours+";hours_source=OPERATION:r","LARGE_ROOM","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-003");
Reject(()=>Freeze("R","basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=warm_air_atmospheric_axial_fan;count=1;hours="+hours+";hours_source=OPERATION:r;design_load_w=10000;design_load_scope=PER_UNIT;design_load_source=PRODUCT:r","LARGE_ROOM","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-018");
Reject(()=>Freeze("R","basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=luminous_heater;count=1;hours="+hours+";hours_source=OPERATION:r;design_load_w=10000;design_load_scope=PER_UNIT;design_load_source=EN12831-1:x","LARGE_ROOM","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-025");
Reject(()=>Freeze("R",B13().Replace("calendar_year=2025;",""),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-003");
Reject(()=>Freeze("R",B13().Replace("EMISSION_ONLY","CENTRAL_AHU"),"LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-029");
Reject(()=>Freeze("R","basis=B14;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=warm_air_atmospheric_axial_fan;count=1;hours="+hours+";hours_source=OPERATION:r;design_load_w=10000;design_load_source=EN12831-1:x","LARGE_ROOM","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-003");
Reject(()=>Freeze("R",B13()+";actuator=unknown","LOW_HEIGHT","ANNEX_B_INFORMATIVE","INFORMATIVE"),"AUX-023");
Reject(()=>Freeze("R","basis=PRODUCT;equipment_boundary=EMISSION_ONLY;calendar_year=2025;category=unit;power_w=-3;power_source=PRODUCT:x;count=1;hours="+hours+";hours_source=OPERATION:r","LOW_HEIGHT","PRODUCT","x"),"AUX-004");
const string supplementedB10="room=single_floor;cert=not_certified;emb=0;emb_source=PRODUCT:manufacturer;rad=0;rad_source=PRODUCT:manufacturer;im_ctr=0;im_ctr_source=NATIONAL:profile;im_emit=0;im_emit_source=NATIONAL:profile;hydr=0;hydr_source=PRODUCT:no-hydronics;aut=0;aut_source=NATIONAL:no-automation";
EawEn15316Part2EmissionAuthoring B10()=>new(){Mode="HEATING_MONTHLY",Method="MONTHLY_YEARLY",Applicability="LOW_HEIGHT",DataBasis="ANNEX_B_INFORMATIVE",
 AuthorityReference="EN15316-2:2017 Annex B INFORMATIVE",EmitterCategory="solid_fuel_local",ControllerCategory="manual_thermostat",AutomationCategory="none",HydraulicCategory="none",RoomHeightByZone="Z01|3",AuxiliaryOwnership="NONE",AnnexBCategorySelection=supplementedB10};
var b10=B10().Freeze("HEATING",new[]{"Z01"},"TEST")!;
Near(ParseComponents(b10.MonthlyHeatingComponentsK).StratificationK,0.9,"B10 stratification");
Near(ParseComponents(b10.MonthlyHeatingComponentsK).ControlK,2.5,"B10 control");
Test(b10.VariationSourceReference.Contains("B.10")&&b10.VariationSourceReference.Contains("PRODUCT:"),"supplement provenance retained");
Reject(()=> (B10() with{AnnexBCategorySelection=supplementedB10.Replace("emb_source=PRODUCT:manufacturer;","")}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-004");
Reject(()=> (B10() with{AnnexBCategorySelection=supplementedB10+";none=3"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-034");
const string supplementedB4="control=central_supply_temperature_regulation;str=0;str_source=PRODUCT:project;emb=0;emb_source=PRODUCT:project;hydr=0;hydr_source=NATIONAL:declaration";
var b4=B10() with{EmitterCategory="tabs",AutomationCategory="standalone",ControllerCategory="none",AnnexBCategorySelection=supplementedB4};
var f4=b4.Freeze("HEATING",new[]{"Z01"},"TEST")!;
Near(ParseComponents(f4.MonthlyHeatingComponentsK).ControlK,2.7,"B4 exact category");
Near(ParseComponents(f4.MonthlyHeatingComponentsK).IntermittentEmitterK,-0.2,"B4 signed intermittent");
Near(ParseComponents(f4.MonthlyHeatingComponentsK).AutomationK,-0.5,"B4 source automation");
Reject(()=> (b4 with{AnnexBCategorySelection=supplementedB4.Replace("emb_source=PRODUCT:project","emb_source=IMPLICIT")}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-022");
Test(new EawEn15316Part2EmissionAuthoring().Mode=="OFF","legacy optout");
var normal=new EawEn15316Part2EmissionAuthoring(){Mode="HEATING_MONTHLY",Method="MONTHLY_YEARLY",Applicability="LOW_HEIGHT",DataBasis="ANNEX_B_INFORMATIVE",AuthorityReference="EN15316-2:2017 INFORMATIVE",EmitterCategory="radiator",ControllerCategory="pi_controller",AutomationCategory="standalone",HydraulicCategory="dynamic_per_emitter",RoomHeightByZone="Z01|3",AuxiliaryOwnership="EN15316_2",AuxiliaryDeviceId="FAN_A",AuxiliaryConfiguration=B13(),AnnexBCategorySelection="cert=certified;hyd_system=two_pipe;emitters=8;over=two_pipe_or_renovated_one_pipe_30;external=radiator_internal_wall"};
// Actual device identifier in contract is provided by frozen Zone Manager field.
var ff=normal.Freeze("HEATING",new[]{"Z01"},"SRC")!;
Test(ff.Auxiliary is not null&&ff.Auxiliary.DeviceId=="FAN_A","static auxiliary frozen");
Near(ff.Auxiliary!.UnitPowerW,10,"static B13 normalized reference embedded");
Test(normal.Fingerprint!=(normal with{AuxiliaryConfiguration=B13().Replace("count=2","count=3")}).Fingerprint,"auxiliary static change invalidates cache");
Test(JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(JsonSerializer.Serialize(normal))!.Fingerprint==normal.Fingerprint,"GH authoring JSON roundtrip");
Reject(()=> (normal with{AuxiliaryOwnership="EXTERNAL"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"AUX-001");
var m=Enumerable.Range(1,12).Select(i=>new EpbThermalBalanceMonthResult(i,100,0,null,null,null,null,null,null,null,null,null,null)).ToArray();
var zone=new EpbThermalBalanceZoneResult("Z01",m,1200,0);
var thermal=new EpbThermalBalanceResult("M2",EpbThermalBalanceMethod.Monthly,"MONTHLY","ISO52016",new[]{zone},1200,0,Array.Empty<string>(),null!);
EawHeatingSystem Make(EawFrozenEn15316Part2Emission f)=>new(){Data=new EawHeatingSystemData(null!,new EawHeatEmissionData(null!,"radiator","pi",null,null,null!,true,"TEST"){FrozenEn15316Part2Emission=f},null,null,null!,null,null!,default!,true,"TEST")};
var inputs=Enumerable.Range(1,12).Select(i=>new PeriodInput("Z01",i,100,20,0,"M2","INDOOR","CLIMATE")).ToArray();
var raw=new Dictionary<string,IReadOnlyList<PeriodInput>>{{"Z01",inputs}};
var systems=new EawBuildingSystems{Heating=new[]{Make(ff)}};
var projection=CalculateAll(systems,thermal,raw);
Test(projection.CompleteZoneCoverage && projection.CompleteAuxiliaryCoverage,"both heating & auxiliary complete");
Near(projection.AnnualAuxiliaryElectricityKwh!.Value,period.AnnualEnergyKwh,"EN2 auxiliary electricity independent of thermal ledger");
Test(projection.AuxiliaryDevices[0].DeviceId=="FAN_A","device ID preserved in results");
Near(projection.AnnualNormativeEmissionInputKwh,projection.AnnualUsefulOutputKwh+projection.AnnualAdditionalRequirementKwh,"thermal first law unchanged");
Test(projection.AuxiliaryEnergyBoundary.Contains("NOT_H505X_OR_STAGE3C"),"auxiliary cannot be confused with national final energy");
var unknown=ff with{Auxiliary=null};
var partial=CalculateAll(new EawBuildingSystems{Heating=new[]{Make(unknown)}},thermal,raw);
Test(partial.AnnualAuxiliaryElectricityKwh is null && !partial.CompleteAuxiliaryCoverage,"unresolved electricity never becomes numerical zero");
Test(partial.Diagnostics.Any(x=>x.Contains("UNRESOLVED_AUXILIARY")),"diagnostics for missing owner configuration");
Test(CalculateAll(new EawBuildingSystems{Heating=new[]{Make(ff with{AuxiliaryOwnership="EXTERNAL",Auxiliary=null,AuxiliaryDeviceId=""})}},thermal,raw).AnnualAuxiliaryElectricityKwh==0,"EXTERNAL has no EN2-owned electricity, not modeled zero consumption");
Reject(()=>CalculateAll(new EawBuildingSystems{Heating=new[]{Make(ff)},Cooling=new[]{new EawCoolingSystem{Data=new EawCoolingSystemData(null!,"",null,null,null!,null,null!,true,"TEST") {FrozenEn15316Part2Emission=ff with{Service="COOLING"}}}}},thermal,raw),"AUX-027");
Console.WriteLine($"EN15316-2 Stage 4B.3 Emission + Auxiliaries PASS: {count}/{count}");
