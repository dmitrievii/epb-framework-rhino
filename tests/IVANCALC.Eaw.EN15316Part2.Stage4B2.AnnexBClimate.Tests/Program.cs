using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Text.Json;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2MonthlyHeatingRuntime;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2AnnexBResolver;
int checks=0;
void Test(bool b,string name){checks++;if(!b)throw new Exception("Stage4B2 failed #"+checks+": "+name);}
void Near(double x,double y,string name){Test(Math.Abs(x-y)<1e-10*Math.Max(1,Math.Abs(y)),name+" actual="+x+" reference="+y);}
void Reject(Action f,string marker){var hit=false;try{f();}catch(InvalidOperationException e){hit=e.Message.Contains(marker,StringComparison.Ordinal);}Test(hit,"reject "+marker);}
const string goodB2="cert=certified;hyd_system=two_pipe;emitters=8;over=two_pipe_or_renovated_one_pipe_30;external=radiator_internal_wall";
EawEn15316Part2EmissionAuthoring Author(string category="radiator",string control="pi_controller",string automate="standalone",string hyd="dynamic_per_emitter",string selector=goodB2)=>new(){
    Mode="HEATING_MONTHLY",Method="MONTHLY_YEARLY",Applicability="LOW_HEIGHT",DataBasis="ANNEX_B_INFORMATIVE",
    AuthorityReference="BS EN 15316-2:2017 Annex B INFORMATIVE",EmitterCategory=category,
    ControllerCategory=control,AutomationCategory=automate,HydraulicCategory=hyd,
    RoomHeightByZone="Z01|3",AuxiliaryOwnership="NONE",AnnexBCategorySelection=selector};
var auth=Author();Test(auth.MissingFields(new[]{"Z01"}).Count==0,"Annex B choice fulfills manual variations missing field");
var frozen=auth.Freeze("HEATING",new[]{"Z01"},"ZONE_MANAGER:SRC")!;
Test(frozen.ExecutionMode=="HEATING_MONTHLY","explicit-only Annex B frozen numeric enabled");
Near(ParseComponents(frozen.MonthlyHeatingComponentsK).StratificationK,0.9,"Eq32 average exact");
Near(ParseComponents(frozen.MonthlyHeatingComponentsK).ControlK,0.7,"B2 certified pi control");
Near(ParseComponents(frozen.MonthlyHeatingComponentsK).HydraulicK,0,"B1 dynamic per emitter");
Near(ParseComponents(frozen.MonthlyHeatingComponentsK).AutomationK,-0.5,"B2 automation negative retained");
// The supplied Python v0.8 dot-path reader mis-splits decimal key 42.5.
// Read the real normalized table JSON key exactly rather than copying that defect.
var fortyTwo=Author(selector:goodB2.Replace("_30","_42_5")).Freeze("HEATING",new[]{"Z01"},"TEST")!;
Near(ParseComponents(fortyTwo.MonthlyHeatingComponentsK).StratificationK,1.0,"B2 exact 42.5 key: (0.7+1.3)/2");
var onePipe42=Author(selector:goodB2.Replace("two_pipe_or_renovated_one_pipe_30","one_pipe_not_renovated_42_5")).Freeze("HEATING",new[]{"Z01"},"TEST")!;
Near(ParseComponents(onePipe42.MonthlyHeatingComponentsK).StratificationK,1.25,"B2 exact 42.5 one-pipe key: (1.2+1.3)/2");

Test(frozen.VariationSourceReference.Contains("INFORMATIVE") && frozen.VariationSourceReference.Contains("B.1:") && frozen.VariationSourceReference.Contains("B.2:Eq32"),"field-level category path provenance frozen");
var r=Compute(frozen,new PeriodInput("Z01",1,100,20,0,"M2","PROFILE","AT_MONTHLY"));
Near(r.AdditionalNormativeEmissionRequirementKwh,100*r.TotalVariationK/(20+r.TotalVariationK),"existing monthly numerical path reused");
Test(auth.Fingerprint!=(auth with{AnnexBCategorySelection=goodB2.Replace("emitters=8","emitters=12")}).Fingerprint,"category selection invalidates zone manager fingerprint");
Test(JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(JsonSerializer.Serialize(auth))!.Fingerprint==auth.Fingerprint,"GH JSON roundtrip native selection");
Test((auth with{Mode="OFF"}).Freeze("HEATING",new[]{"Z01"},"TEST")==null,"old OFF intact");
Test((auth with{Mode="PREPARE"}).Freeze("HEATING",new[]{"Z01"},"TEST") is {ExecutionMode:"PREPARE"},"PREPARE never auto-executes category resolver");
Reject(()=>(auth with{MonthlyHeatingComponentsK="str=0"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-008");
Reject(()=>(auth with{AnnexBCategorySelection=goodB2.Replace("cert=certified","cert=unknown")}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-011");
Reject(()=>(auth with{AnnexBCategorySelection=goodB2.Replace("emitters=8","emitters=0")}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-012");
Reject(()=>(auth with{AnnexBCategorySelection=goodB2.Replace("emitters=8;","")}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-004");
Reject(()=>(auth with{AnnexBCategorySelection=goodB2+";unexpected=1"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-017");
Reject(()=>(auth with{RoomHeightByZone="Z01|5",Applicability="LARGE_ROOM"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-006");
Reject(()=>(auth with{EmitterCategory="thermally_activated_building_system"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-010");
Reject(()=>(auth with{DataBasis="NATIONAL_REGIONAL",Jurisdiction="AT"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-006");
Reject(()=>(auth with{DeclaredTemperatureVariationK=5}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-021");
var golden=Path.Combine(AppContext.BaseDirectory,"python_v08_annex_b_golden.csv");
var lines=File.ReadAllLines(golden);Test(lines.Length==121,"120 Python v0.8 oracle cases");
foreach(var line in lines.Skip(1))
{
    var c=line.Split(',');Test(c.Length==13,"CSV fixture exact field count");
    var a=Author(c[0],c[1],c[2],c[3],c[4]);
    var snap=a.Freeze("HEATING",new[]{"Z01"},"TEST")!;
    var actual=ParseComponents(snap.MonthlyHeatingComponentsK);
    var actuals=new[]{actual.StratificationK,actual.ControlK,actual.EmbeddedK,actual.RadiationK,
        actual.IntermittentControlK,actual.IntermittentEmitterK,actual.HydraulicK,actual.AutomationK};
    for(var i=0;i<8;i++)Near(actuals[i],double.Parse(c[i+5],CultureInfo.InvariantCulture),"Python Annex B #"+(checks)+" component "+i);
    Near(actuals.Sum(),actual.TotalK,"annex B eight-way balance");
    Test(snap.AnnexBResolutionProvenance==snap.VariationSourceReference,"frozen provenance exact");
}
var b3Missing=Author("embedded_surface","pi_controller","standalone","dynamic_per_emitter",
    "cert=certified;hyd_system=two_pipe;emitters=8;system=floor_screed;laying=with_en1264_minimum_insulation");
Reject(()=>b3Missing.Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-004");
Reject(()=>(b3Missing with{AnnexBCategorySelection=b3Missing.AnnexBCategorySelection+";rad=0;rad_source=INFORMATIVE"}).Freeze("HEATING",new[]{"Z01"},"TEST"),"4B2-022");
// Native Austrian climate: reference + site are distinct and must be retained/selected exactly.
var repo=new At2025ClimateDataRepository();
var climateService=new At2025ClimateService(repo);
var reference=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Reference,null,null));
var siteRow=repo.Locations.Records.First();
var site=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Site,siteRow.CadastralCommunityNumber,(double)siteRow.ElevationMinimumMetres));
var profileSource=repo.UsageProfiles.Profiles.First();
var zone=new EawUseZone(new ZoneId("Z01"),"Test",new UsageProfileId(profileSource.Id),100,300,default,null,true,false)
 {ProfileOverrides=new UsageProfileOverrides(HeatingSetpointCelsius:23)};
var project=new EawProject(default,default,null!,null!,null!,null!,new[]{zone},null,null,null,null,null,null,null);
var climateContext=new EawClimateContextDefinition(EawClimateModeKind.AtNormative,EawClimateTemporalResolution.Monthly,
 reference,site,null,null,null,null,"AT_B8110_5_NATIVE_PAIR",Array.Empty<string>());
var emission=new EawHeatEmissionData(null!,"radiator","pi",null,null,null!,true,"TEST") {FrozenEn15316Part2Emission=frozen};
var heating=new EawHeatingSystem{Data=new EawHeatingSystemData(null!,emission,null,null,null!,null,null!,default!,true,"TEST")};
var systems=new EawBuildingSystems{Heating=new[]{heating}};
var months=Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,100,0,null,null,null,null,null,null,null,null,null,null)).ToArray();
var mzone=new EpbThermalBalanceZoneResult("Z01",months,1200,0);
var thermal=new EpbThermalBalanceResult("AT-M2",EpbThermalBalanceMethod.Monthly,"MONTHLY","B8110_NATIVE",new[]{mzone},1200,0,Array.Empty<string>(),null!);
var model=new EawModel("TEST","FINGERPRINT",false){CoreProject=project,Systems=systems,ClimateContext=climateContext,
 AuthoringRoute="AT_NORMATIVE",ClimateBasis=ClimateBasis.Site};
var atResult=FromNativeAtMonthly(model,thermal,new[]{heating});
Test(atResult.CompleteZoneCoverage,"site AT native month all 12 resolved");
Near(atResult.Zones[0].Months[0].CombinedOutdoorTemperatureC,site.MonthlyOutdoorTemperatureCelsius[0],"native AT site temperature exact Jan");
Near(atResult.Zones[0].Months[0].EquivalentIndoorTemperatureC,23+ParseComponents(frozen.MonthlyHeatingComponentsK).TotalK,"profile overrides applied to AT setpoint");
Test(atResult.Zones[0].Months[0].Source.Contains("BS EN"),"frozen normative AnnexB source included");
var atRef=FromNativeAtMonthly(model with{ClimateBasis=ClimateBasis.Reference},thermal,new[]{heating});
Near(atRef.Zones[0].Months[0].CombinedOutdoorTemperatureC,reference.MonthlyOutdoorTemperatureCelsius[0],"native AT reference climate exact Jan");
Test(atResult.Zones[0].Months[0].CombinedOutdoorTemperatureC!=atRef.Zones[0].Months[0].CombinedOutdoorTemperatureC,"site/reference temperature selection not collapsed");
Reject(()=>FromNativeAtMonthly(model with{ClimateContext=climateContext with{SiteMonthlyAt2025=null}},thermal,new[]{heating}),"4B2-NATIVE-002");
Reject(()=>FromNativeAtMonthly(model with{AuthoringRoute="HOURLY_EPW"},thermal,new[]{heating}),"4B2-NATIVE-001");
Test(TryFromCalculate(model,thermal)!.CompleteZoneCoverage,"production TryFromCalculate uses native AT pair");
Test(TryFromCalculate(model with{ClimateContext=climateContext with{SiteMonthlyAt2025=null}},thermal)!.Status.StartsWith("UNRESOLVED"),"production fail closed source absence");
Test(new EawEn15316Part2EmissionAuthoring().Mode=="OFF","legacy default preserved");
Console.WriteLine("EN15316-2 Stage 4B.2 Annex B/Native Monthly PASS: "+checks+"/"+checks);
