using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;

var failures=new List<string>();
var checks=0;
void Check(bool condition,string name)
{
    checks++;
    if(condition)Console.WriteLine($"PASS {name}");
    else{failures.Add(name);Console.Error.WriteLine($"FAIL {name}");}
}

var model=new BuildingModelSnapshot{
    ModelId="V32-ZONE-SET-CLICK",IsValid=true,
    Zones=Enumerable.Range(1,4).Select(i=>new ZoneRecord{
        ZoneId=$"Z{i:00}",BuildingId="B1",StoreyId="S1",LevelIndex=0,
        ComponentIndex=i,ExternalKey=$"Room {i}",SourceGroup="TEST",FloorAreaM2=100,VolumeM3=300
    }).ToArray()
};
var manager=new ZoneManagerComponent();
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
object? Invoke(string name,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(name,flags)!.Invoke(manager,args);
GH_TestDataAccess Solve(){var da=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(da);return da;}
IReadOnlyList<EawZoneSet> Sets(int index)=>((IEnumerable<EawZoneSet>)Solve().Data[index]!).ToArray();
string Functional(string zoneId)=>Sets(6).First(x=>x.ZoneIds.Contains(zoneId)).Name;
IReadOnlyList<string> SystemSets(string zoneId)=>Sets(10).Where(x=>x.ZoneIds.Contains(zoneId)).Select(x=>x.Name).ToArray();

Solve();
Check(Functional("Z01")=="Default","initial functional fallback Default");
Invoke("InspectZone","Z01");
Check((bool)Invoke("IsInspected","Z01")!,"inspection initially marks zone without changing assignment");
Invoke("AddSet","Office");Invoke("SetProfile","WG_3_9");Invoke("AddSet","Hotel");
Invoke("AssignZoneToSet","Z01","Office");Invoke("AssignZoneToSet","Z02","Office");
Check(Functional("Z01")=="Office"&&Functional("Z02")=="Office","single-click assignment to Office");
Check(!(bool)Invoke("IsInspected","Z01")!,"a committed functional assignment clears stale blue inspection outline");
Check(((EawZoneAssignmentPlan)Solve().Data[0]!).Rows.Single(x=>x.ZoneId=="Z01").UseProfileId=="WG_3_9","resolved plan adopts assigned Office use profile");
Invoke("AssignZoneToSet","Z01","Hotel");
Check(Functional("Z01")=="Hotel"&&Sets(6).Single(x=>x.Name=="Office").ZoneIds.SequenceEqual(new[]{"Z02"}),"reassign removes previous custom ownership");
Check(((EawZoneAssignmentPlan)Solve().Data[0]!).Rows.Single(x=>x.ZoneId=="Z01").UseProfileId=="HOTEL","resolved plan updates when zone is reassigned to Hotel");
Invoke("AssignZoneToSet","Z01","Hotel");
Check(Functional("Z01")=="Hotel","same-set assignment is idempotent");
Invoke("AssignZoneToSet","Z01","Default");
Check(Functional("Z01")=="Default"&&Functional("Z02")=="Office","functional Default return removes custom membership without affecting others");
Invoke("AssignZoneToSet","Z02","Unknown");Invoke("AssignZoneToSet","UNKNOWN","Hotel");
Check(Functional("Z02")=="Office"&&Sets(6).Single(x=>x.Name=="Hotel").ZoneIds.Count==0,"invalid set and unknown zone do not alter state");
Invoke("TogglePicked","Z02"); // active Hotel -> legacy Ctrl+click still supported
Check(Functional("Z02")=="Hotel","legacy toggle preserves functional exclusivity");

Invoke("SetMode","Systems");
Invoke("AddSet","Heating Network");Invoke("AddSet","Ventilation Network");
Invoke("AssignZoneToSet","Z01","Heating Network");
Invoke("AssignZoneToSet","Z01","Ventilation Network");
Check(SystemSets("Z01").Order().SequenceEqual(new[]{"Default","Heating Network","Ventilation Network"}),"system mode supports two overlapping custom memberships plus Default");
Invoke("InspectZone","Z01");
Invoke("ToggleZoneInSystemSet","Z01","Heating Network");
Check(SystemSets("Z01").Order().SequenceEqual(new[]{"Default","Ventilation Network"}),"system Set-cell menu toggles off one membership without removing others");
Check(!(bool)Invoke("IsInspected","Z01")!,"a committed system toggle clears stale blue inspection outline");
Invoke("ToggleZoneInSystemSet","Z01","Heating Network");
Check(SystemSets("Z01").Count==3,"system Set-cell menu toggles membership back on");
Invoke("AssignZoneToSet","Z01","Default");
Check(SystemSets("Z01").SequenceEqual(new[]{"Default"}),"system Default reset explicitly removes all custom memberships");
Invoke("AssignZoneToSet","Z03","Ventilation Network");
Check(SystemSets("Z03").Contains("Ventilation Network")&&!SystemSets("Z01").Contains("Ventilation Network"),"per-zone changes do not leak to other zones");
Invoke("ToggleZoneInSystemSet","UNKNOWN","Ventilation Network");
Invoke("AssignZoneToSet","Z03","Unknown");
Check(SystemSets("Z03").Contains("Ventilation Network"),"invalid zone/system set rejected");

// The runtime model tests above use the same methods as the canvas; use a separate source gate for mouse hit routing.
if(failures.Count>0)Environment.Exit(1);
Console.WriteLine($"STAGE V3.2 ZONE SET CLICK / MEMBERSHIP TESTS PASS: {checks}/{checks}");
