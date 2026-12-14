using System.Collections;
using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var failed=new List<string>();var checks=0;
void Check(bool ok,string name,string detail=""){checks++;if(ok)Console.WriteLine("PASS "+name);else failed.Add($"FAIL {name}: {detail}");}
var model=new BuildingModelSnapshot
{
    ModelId="REPAIR17-PROFILE-WORKSPACE",IsValid=true,
    Zones=Enumerable.Range(0,4).Select(i=>new ZoneRecord{ZoneId=$"Z{i+1:00}",BuildingId="B1",StoreyId="S1",LevelIndex=0,ComponentIndex=i,ExternalKey=$"Zone {i+1}",SourceGroup="TEST",FloorAreaM2=25*(i+1),VolumeM3=75*(i+1)}).ToArray()
};
var flags=BindingFlags.Instance|BindingFlags.NonPublic;
var manager=new ZoneManagerComponent();
GH_TestDataAccess Solve(){var da=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(da);return da;}
Solve();
typeof(ZoneManagerComponent).GetMethod("ActivateSet",flags)!.Invoke(manager,new object[]{"Default"});
typeof(ZoneManagerComponent).GetMethod("SetProvider",flags)!.Invoke(manager,new object[]{"SIA2024"});
typeof(ZoneManagerComponent).GetMethod("SetProfile",flags)!.Invoke(manager,new object[]{"SIA2024:3.01"});
typeof(ZoneManagerComponent).GetMethod("SetScenario",flags)!.Invoke(manager,new object[]{"Standard"});
var callArgs=new object?[]{"SIA:people.area_per_person",10d,null};
var accepted=(bool)typeof(ZoneManagerComponent).GetMethod("TrySetFunctionalProfileOverride",flags)!.Invoke(manager,callArgs)!;
Check(accepted,"SIA canonical scalar override accepted",callArgs[2]?.ToString()??string.Empty);
var plan=(EawZoneAssignmentPlan)Solve().Data[0]!;
Check(plan.Rows.All(x=>x.UseProfileId=="SIA2024:3.01"),"SIA source profile identity retained");
Check(plan.IndoorConditionsByZoneId.Values.All(x=>Math.Abs((x.OperatingProfile?.OccupancyAreaM2PerPerson??0)-10)<1e-9),"SIA area/person override reaches calculation-ready operating profile");

var load=typeof(ZoneManagerComponent).GetMethod("LoadBuildingMixTemplate",flags)!;
load.Invoke(manager,new object[]{"SIA2024_BUILDING:I.2 Hotel","Standard"});
var rows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("BuildingMixRows",flags)!.Invoke(manager,null)!;
var list=rows.Cast<object>().ToList();
Check(list.Count==9,"Building Mix loads all 9 SIA Hotel composition rows",list.Count.ToString());
double total=0;double hotelRoom=-1;
foreach(var item in list)
{
    var t=item.GetType();var provider=(string)t.GetField("Item1")!.GetValue(item)!;var profile=(string)t.GetField("Item2")!.GetValue(item)!;var scenario=(string)t.GetField("Item3")!.GetValue(item)!;var target=(double)t.GetField("Item4")!.GetValue(item)!;
    Check(provider=="SIA2024","template row remains SIA provider",provider);Check(scenario=="Standard","template row receives selected scenario",scenario);total+=target;if(profile=="SIA2024:2.01")hotelRoom=target;
}
Check(Math.Abs(total-100)<1e-9,"loaded Building Mix closes to 100 percent",total.ToString());
Check(Math.Abs(hotelRoom-55)<1e-9,"loaded Hotel Room share is 55 percent",hotelRoom.ToString());
load.Invoke(manager,new object[]{"SIA2024_BUILDING:I.2 Hotel","Target"});
rows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("BuildingMixRows",flags)!.Invoke(manager,null)!;
var targetRows=rows.Cast<object>().Where(item=>(double)item.GetType().GetField("Item4")!.GetValue(item)!>0d).ToArray();var targetScenarios=targetRows.Select(item=>(string)item.GetType().GetField("Item3")!.GetValue(item)!).ToArray();Check(targetRows.Length==9&&targetScenarios.All(x=>x=="Target"),"Building Mix scenario selector rematerializes template target rows",string.Join("|",targetScenarios));

if(failed.Count>0){foreach(var f in failed)Console.Error.WriteLine(f);Environment.Exit(1);}Console.WriteLine($"REPAIR17 PROFILE WORKSPACE RUNTIME: {checks}/{checks} PASS");
