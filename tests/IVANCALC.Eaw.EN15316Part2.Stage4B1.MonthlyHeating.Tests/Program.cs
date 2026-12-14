using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2MonthlyHeatingRuntime;

var passed=0;
void Check(bool v,string description){if(!v)throw new Exception("STAGE4B1 TEST FAILED #"+(passed+1)+": "+description);passed++;}
void Near(double a,double b,string msg){Check(Math.Abs(a-b)<=1e-10*Math.Max(1d,Math.Max(Math.Abs(a),Math.Abs(b))),msg+" ("+a+" vs "+b+")");}
void Reject(Action a,string code){bool hit=false;try{a();}catch(InvalidOperationException ex){hit=ex.Message.Contains(code,StringComparison.Ordinal);}Check(hit,"reject "+code);}
const string defaultVariations="str=0.4;ctr=0.5;emb=0;rad=0;im_ctr=0;im_emit=-0.2;hydr=0.1;aut=-0.1";
EawEn15316Part2EmissionAuthoring Authored(string variations=defaultVariations)=>new(){
 Mode="HEATING_MONTHLY",Method="MONTHLY_YEARLY",Applicability="LOW_HEIGHT",DataBasis="PRODUCT",
 AuthorityReference="MANUFACTURER_2026_PRODUCT_DECLARATION_TEST",EmitterCategory="radiator",
 ControllerCategory="pi_controller",AutomationCategory="standalone",HydraulicCategory="dynamic_per_emitter",
 RoomHeightByZone="Z01|3",AuxiliaryOwnership="NONE",VariationSourceReference="MANUFACTURER_ASSIGNED_COEFFICIENTS_2026",
 MonthlyHeatingComponentsK=variations};
var a=Authored();
Check(a.MissingFields(new[]{"Z01"}).Count==0,"fully declared numeric mode");
var frozen=a.Freeze("HEATING",new[]{"Z01"},"ZONE_MANAGER:TEST")!;
Check(frozen.ExecutionMode=="HEATING_MONTHLY","execution specifically opted in");
Check(frozen.MonthlyHeatingNumericReadiness.StartsWith("EIGHT_VARIATIONS"),"8 coefficients ready");
Check(frozen.Readiness.StartsWith("STATIC_FROZEN_ONLY"),"legacy 4A readiness deliberately unchanged");
var p=new PeriodInput("Z01",1,100,20,0,"M2_MONTHLY","PROFILE_HEATING_SETPOINT","EPW_2026_JAN");
var result=Compute(frozen,p);
Near(result.TotalVariationK,0.7,"sum of 8 variations");
Near(result.EquivalentIndoorTemperatureC,20.7,"Eq1a");
Near(result.AdditionalNormativeEmissionRequirementKwh,3.3816425120772946,"Python v0.8 Eq8 reference");
Near(result.NormativeEmissionInputKwh,103.3816425120773,"Eq1+Eq8");
Near(result.EmitterSystemVariationK,0.2,"Eq3 emitter part");
Near(result.ControlSystemVariationK,0.4,"Eq4 control part");
Near(result.EmitterSystemVariationK+result.ControlSystemVariationK+0.1,0.7,"Eq2=Eq5");
var zero=Compute(frozen,p with {Month=7,UsefulHeatingOutputKwh=0,InitialIndoorHeatingTemperatureC=22,MeanOutdoorTemperatureC=18});
Near(zero.AdditionalNormativeEmissionRequirementKwh,0,"no heating: no normative cost");
Near(Compute(frozen,p with{Month=8,UsefulHeatingOutputKwh=0,MeanOutdoorTemperatureC=35}).AdditionalNormativeEmissionRequirementKwh,0,"zero heating summer even if outdoor>equivalent indoor");
Near(Compute(frozen,p with{Month=9,UsefulHeatingOutputKwh=0,MeanOutdoorTemperatureC=20.7}).AdditionalNormativeEmissionRequirementKwh,0,"zero heating exactly zero driving force: no active Eq8");
Near(Compute(frozen,p with {Month=2,UsefulHeatingOutputKwh=240,InitialIndoorHeatingTemperatureC=21,MeanOutdoorTemperatureC=3}).AdditionalNormativeEmissionRequirementKwh,8.983957219251337,"Python v0.8 Feb");
Near(Compute(frozen,p with {Month=12,UsefulHeatingOutputKwh=92,MeanOutdoorTemperatureC=-5}).AdditionalNormativeEmissionRequirementKwh,2.505836575875486,"Python v0.8 Dec");
Reject(()=>Compute(frozen,p with{UsefulHeatingOutputKwh=-1}),"4B1-014");
Reject(()=>Compute(frozen,p with{InitialIndoorHeatingTemperatureC=double.NaN}),"4B1-014");
Reject(()=>Compute(frozen,p with{InitialIndoorHeatingTemperatureC=-1}),"4B1-014");
Reject(()=>Compute(frozen,p with{MeanOutdoorTemperatureC=double.PositiveInfinity}),"4B1-014");
Reject(()=>Compute(frozen,p with{MeanOutdoorTemperatureC=40}),"4B1-015");
Reject(()=>Compute(frozen,p with{Month=13}),"4B1-012");
Reject(()=>Compute(frozen,p with{IndoorSource=""}),"4B1-013");
Reject(()=>Compute(frozen,p with{OutdoorSource=""}),"4B1-013");
Reject(()=>Compute(frozen,p with{UsefulOutputSource=""}),"4B1-013");
Reject(()=>Compute(frozen,p with{ZoneId="UNKNOWN"}),"4B1-010");
Reject(()=>Compute(frozen with{ExecutionMode="PREPARE"},p),"4B1-010");
Reject(()=>Compute(frozen with{Service="COOLING"},p),"4B1-010");
Reject(()=>Compute(frozen with{Method="HOURLY"},p),"4B1-010");
Reject(()=>Compute(frozen with{MonthlyHeatingComponentsK=""},p),"4B1-011");
Reject(()=>ParseComponents("str=0.1"),"4B1-002");
Reject(()=>ParseComponents(defaultVariations+";str=0"),"4B1-003");
Reject(()=>ParseComponents(defaultVariations.Replace("hydr=0.1","hydr=-0.1")),"4B1-005");
Reject(()=>ParseComponents(defaultVariations.Replace("ctr=0.5","ctr=5.1")),"4B1-005");
Reject(()=>ParseComponents(defaultVariations.Replace("ctr=0.5","ctr=NaN")),"4B1-001");
Reject(()=>ParseComponents(defaultVariations.Replace("rad=0","rad=1,2")),"4B1-001");
Reject(()=>ParseComponents(defaultVariations.Replace("rad=0","other=0")),"4B1-003");
Check((a with {MonthlyHeatingComponentsK=""}).Freeze("HEATING",new[]{"Z01"},"TEST") is null,"no authored eight components, fail closed");
Check((a with {VariationSourceReference=""}).Freeze("HEATING",new[]{"Z01"},"TEST") is null,"no coefficient source, fail closed");
Reject(()=> (a with {DeclaredTemperatureVariationK=0.75}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B1-004");
Reject(()=> (a with {Method="HOURLY"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B1-040");
Reject(()=> a.Freeze("COOLING",new[]{"Z01"},"TEST"),"4B1-040");
Check(a.Fingerprint!=(a with{MonthlyHeatingComponentsK=defaultVariations.Replace("str=0.4","str=0.5")}).Fingerprint,"coefficients invalidate Zone Manager cache");
Check(JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(JsonSerializer.Serialize(a))!.Fingerprint==a.Fingerprint,"GH JSON source serialization roundtrip");
Check(new EawEn15316Part2EmissionAuthoring().Mode=="OFF","legacy opt out remains");
var legacy=a with {Mode="PREPARE",MonthlyHeatingComponentsK=""};
Check(legacy.Freeze("HEATING",new[]{"Z01"},"TEST")!.ExecutionMode=="PREPARE","old PREPARE never auto-executes");
var twelve=Enumerable.Range(1,12).Select(m=>p with{Month=m,UsefulHeatingOutputKwh=m*50,MeanOutdoorTemperatureC=m-6}).ToArray();
var yearly=CalculateYear(frozen,twelve);
Check(yearly.Months.Count==12,"12 distinct months");
Near(yearly.AnnualUsefulOutputKwh,3900,"annual useful heat");
Near(yearly.Months.Sum(m=>m.AdditionalNormativeEmissionRequirementKwh),yearly.AnnualAdditionalRequirementKwh,"annual loss from period rows");
Near(yearly.AnnualUsefulOutputKwh+yearly.AnnualAdditionalRequirementKwh,yearly.AnnualNormativeEmissionInputKwh,"annual energy reconciliation");
Near(yearly.AnnualExpenditureFactor!.Value,yearly.AnnualNormativeEmissionInputKwh/yearly.AnnualUsefulOutputKwh,"Eq12 annual expenditure ratio");
Reject(()=>CalculateYear(frozen,twelve.Take(11).ToArray()),"4B1-020");
Reject(()=>CalculateYear(frozen,twelve.Select(x=>x.Month==12?x with{Month=1}:x).ToArray()),"4B1-020");
var noHeat=CalculateYear(frozen,twelve.Select(x=>x with{UsefulHeatingOutputKwh=0}).ToArray());
Check(noHeat.AnnualExpenditureFactor is null,"zero annual demand: expenditure ratio undefined");
var em=new EawHeatEmissionData(null!,"radiator","pi",null,null,null!,true,"TEST") {FrozenEn15316Part2Emission=frozen};
EawHeatingSystem MakeSystem(EawFrozenEn15316Part2Emission snap)=>new(){Data=new EawHeatingSystemData(null!,em with{FrozenEn15316Part2Emission=snap},null,null,null!,null,null!,default!,true,"TEST")};
var systems=new EawBuildingSystems {Heating=new[]{MakeSystem(frozen)}};
var monthly=Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m*50,0,null,null,null,null,null,null,null,null,null,null)).ToArray();
var zone=new EpbThermalBalanceZoneResult("Z01",monthly,3900,0);
var thermal=new EpbThermalBalanceResult("M2",EpbThermalBalanceMethod.Monthly,"MONTHLY","ISO52016",new[]{zone},3900,0,Array.Empty<string>(),null!);
var dictionary=new Dictionary<string,IReadOnlyList<PeriodInput>>(StringComparer.Ordinal){{"Z01",twelve}};
var projection=CalculateAll(systems,thermal,dictionary);
Check(projection.Zones.Count==1,"typed StageG heating owner to M2 zone");
Check(projection.CompleteZoneCoverage && projection.DeclaredZoneCount==1 && projection.CalculatedZoneCount==1,"complete verified zone coverage");
Check(projection.Status=="NORMATIVE_HEATING_RESEARCH_ONLY","research-only status");
Near(projection.AnnualUsefulOutputKwh,3900,"M2 useful zone monthly series owner");
Near(projection.AnnualAdditionalRequirementKwh,yearly.AnnualAdditionalRequirementKwh,"projection != second numerical dispatch");
Near(projection.AnnualNormativeEmissionInputKwh,projection.AnnualUsefulOutputKwh+projection.AnnualAdditionalRequirementKwh,"normative ledger reconciles");
Check(projection.Boundary.Contains("SEPARATE_FROM_STAGE3C"),"Stage3C double counting excluded");
var withAux=CalculateAll(new EawBuildingSystems{Heating=new[]{MakeSystem(frozen with{AuxiliaryOwnership="EN15316_2",AuxiliaryDeviceId="FAN_1"})}},thermal,dictionary);
Check(withAux.Status=="THERMAL_HEATING_ONLY_UNRESOLVED_AUXILIARIES" && !withAux.CompleteZoneCoverage,"EN2-owned auxiliary electricity is explicitly unresolved, not silently zero");
Check(systems.Heating[0].Data!.Emission!.FrozenEn15316Part2Emission is { ExecutionMode:"HEATING_MONTHLY" },"unchanged immutable source topology");
var unresolved=CalculateAll(systems,thermal,new Dictionary<string,IReadOnlyList<PeriodInput>>());
Check(unresolved.Status.Contains("PARTIAL") && !unresolved.CompleteZoneCoverage && unresolved.DeclaredZoneCount==1 && unresolved.CalculatedZoneCount==0,"missing dynamic temperature data unresolved, zero only known subtotal");
Reject(()=>CalculateAll(new EawBuildingSystems{Heating=new[]{MakeSystem(frozen),MakeSystem(frozen)}},thermal,dictionary),"4B1-032");
Reject(()=>CalculateAll(systems,thermal,new Dictionary<string,IReadOnlyList<PeriodInput>>{{"Z01",twelve.Select(x=>x.Month==1?x with {UsefulHeatingOutputKwh=25}:x).ToArray()}}),"4B1-035");
Reject(()=>CalculateAll(systems,thermal with{Method=EpbThermalBalanceMethod.Hourly},dictionary),"4B1-030");
// 120 independent C.4-unrelated EN2 Eq (1a)/(8) cases produced by the user-provided
// BS EN 15316-2:2017 Python v0.8 run_monthly_yearly_emission_procedure.
var path=Path.Combine(AppContext.BaseDirectory,"python_v08_cross_language_golden.csv");
if(!File.Exists(path))path=Path.Combine("tests","IVANCALC.Eaw.EN15316Part2.Stage4B1.MonthlyHeating.Tests","python_v08_cross_language_golden.csv");
var lines=File.ReadAllLines(path);
Check(lines.Length==121,"120 independently generated Python v0.8 cases present");
for(var i=1;i<lines.Length;i++)
{
    var v=lines[i].Split(',').Select(x=>double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
    var key=new[]{"str","ctr","emb","rad","im_ctr","im_emit","hydr","aut"};
    var words=string.Join(';',key.Select((x,j)=>x+"="+v[j].ToString("R",CultureInfo.InvariantCulture)));
    var snap=Authored(words).Freeze("HEATING",new[]{"Z01"},"TEST")!;
    var row=Compute(snap,new PeriodInput("Z01",1,v[8],v[9],v[10],"M2","USE","WEATHER"));
    Near(row.AdditionalNormativeEmissionRequirementKwh,v[11],"Python v0.8 Eq8 #"+i);
    Near(row.EquivalentIndoorTemperatureC,v[12],"Python v0.8 Eq1a #"+i);
}
Console.WriteLine($"EN 15316-2 Stage 4B.1 Monthly/Yearly Heating PASS: {passed}/{passed}");
