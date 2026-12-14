using System.Reflection;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using Grasshopper.Kernel;

var checks=0;var failures=new List<string>();
void Check(bool condition,string message)
{
 checks++;
 Console.WriteLine($"{(condition?"PASS":"FAIL")} {message}");
 if(!condition)failures.Add(message);
}
var model=new BuildingModelSnapshot
{
 ModelId="STAGE_C_LIGHTING",IsValid=true,
 Zones=new[]{new ZoneRecord{ZoneId="Z01",BuildingId="B1",StoreyId="S1",LevelIndex=0,ComponentIndex=0,ExternalKey="Office 1",SourceGroup="OFFICE",FloorAreaM2=100,VolumeM3=300},new ZoneRecord{ZoneId="Z02",BuildingId="B1",StoreyId="S1",LevelIndex=0,ComponentIndex=1,ExternalKey="Office 2",SourceGroup="OFFICE",FloorAreaM2=100,VolumeM3=300}}
};
var manager=new ZoneManagerComponent();
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
object? Invoke(string method,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(manager,args);
T State<T>(string name)=>(T)typeof(ZoneManagerComponent).GetProperty(name,flags)!.GetValue(manager)!;
EawZoneAssignmentPlan Solve()
{
 var access=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(access);
 return (EawZoneAssignmentPlan)access.Data[0]!;
}
Check(State<string>("SystemsWorkspace")=="Assignments","fresh system workspace defaults to Assignments");
var baseline=Solve();
Check(baseline.Rows.Count==2,"baseline includes two zones");
Check(baseline.Systems is not null,"baseline materializes technical Systems");
var before=baseline.Systems?.Lighting.Select(x=>x.ValueFingerprint).ToArray()??Array.Empty<string>();
Invoke("SetMode","Systems");
foreach(var tab in new[]{"Heating","Cooling","Ventilation","DHW","Lighting","Assignments"})
{
 Invoke("SetSystemsWorkspace",tab);
 Check(State<string>("SystemsWorkspace")==tab,$"workspace {tab} is selectable");
}
Invoke("SetSystemsWorkspace","not-a-real-tab");
Check(State<string>("SystemsWorkspace")=="Assignments","unknown tab is rejected");
Invoke("SetSystemsWorkspace","Lighting");
Invoke("AddSet","Lighting Alpha");
Check((bool)State<bool>("IsActiveSystemEditable"),"custom System Set is editable");
var persistentId=State<string>("ActiveSystemStableId");
Check(persistentId!="—"&&persistentId!="", "custom System Set has stable identifier");
Invoke("TogglePicked","Z01");
Invoke("SetLightingMethod","FastTrack");
Invoke("SetLightingParameter","Lamp","LedUnspecified");
Invoke("SetLightingParameter","Luminaire","DirectIndirectPendant");
Invoke("SetLightingParameter","Occupancy","ManualOnAutoOff");
Invoke("SetLightingParameter","Constant","LedL80DimmableEnclosedSurfaceClean");
Invoke("SetLightingPower",15.0);
Invoke("SetLightingEmergency",true);
var configured=Solve();
var setBinding=configured.Rows.Single(x=>x.ZoneId=="Z01");
Check(setBinding.Lighting.Contains("LedUnspecified",StringComparison.Ordinal),"Z01 lighting changed to declared FastTrack segment");
var segment=configured.Systems!.Lighting.Single(x=>x.Definition?.H5059.ZoneId.Value=="Z01");
Check(segment.Definition!.H5059.SpecificConnectedLightingPowerWattsPerSquareMetre==15.0,"connected lighting power transferred to H5059 numerical provider");
Check(segment.Definition.H5059.EmergencyLighting,"emergency lighting transferred to H5059 provider");
Check(segment.Definition.H5059.LuminaireType.ToString()=="DirectIndirectPendant","luminaire transferred to H5059 provider");
Check(configured.Rows.Single(x=>x.ZoneId=="Z02").Lighting==baseline.Rows.Single(x=>x.ZoneId=="Z02").Lighting,"override does not affect unselected Z02");
Check(configured.Systems.Lighting.Any(x=>x.Definition?.H5059.ZoneId.Value=="Z02"),"Z02 inherited numerical lighting survives explicit Z01 override");
Invoke("RenameActiveSet","Lighting Beta");
Check(State<string>("ActiveSystemStableId")==persistentId,"rename retains System Set identity");
var renamed=Solve();
Check(renamed.Systems!.Lighting.Single(x=>x.Definition?.H5059.ZoneId.Value=="Z01").Definition!.H5059.SpecificConnectedLightingPowerWattsPerSquareMetre==15.0,"lighting numerical override survives rename");
Invoke("SetLightingMethod","INHERIT");
var inherited=Solve();
Check(inherited.Rows.Single(x=>x.ZoneId=="Z01").Lighting==baseline.Rows.Single(x=>x.ZoneId=="Z01").Lighting,"INHERIT returns original provider lighting");
Invoke("SetLightingMethod","Benchmark");
var benchmark=Solve();
Check(benchmark.Systems!.Lighting.Single(x=>x.Definition?.H5059.ZoneId.Value=="Z01").Definition!.H5059.Method.ToString()=="Benchmark","benchmark route numerically bound");
Invoke("SetLightingPower",-2.0);
Check((double?)((System.Runtime.CompilerServices.ITuple)Invoke("ActiveLightingConfiguration")!)[6]==15,"invalid negative power rejected");
Invoke("SetLightingMethod","Declared");
Check(((System.Runtime.CompilerServices.ITuple)Invoke("ActiveLightingConfiguration")!)[0]?.ToString()=="Benchmark","non-fast normative Declared lighting method rejected");
// Building-owned n50 reaches actual B8110 AirTightness records, including inherited ventilation.
Invoke("SetBuildingN50",2.25);
var airUpdated=Solve();
Check(airUpdated.Systems!.Ventilation.Where(x=>x.AirTightness is not null).All(x=>Math.Abs(x.AirTightness!.AirChangeRateAt50PascalPerHour-2.25)<1e-10),"building n50 override reaches typed airtightness contracts");
Check(airUpdated.Systems.Ventilation.Any(x=>x.AirTightness is not null),"n50 case includes real airtightness inputs");
Invoke("SetBuildingN50",-4.0);
Check(Math.Abs(State<double?>("BuildingN50Override")!.Value-2.25)<1e-10,"invalid negative n50 rejected");
Invoke("SetBuildingN50",(object?)null);
Check(State<double?>("BuildingN50Override") is null,"n50 normative reset restores null override");
var airDefault=Solve();
Check(airDefault.Systems!.Ventilation.Where(x=>x.AirTightness is not null).All(x=>Math.Abs(x.AirTightness!.AirChangeRateAt50PascalPerHour-1.0)<1e-10),"n50 reset restores provider default without duplicate definition");
Invoke("SetLightingMethod","INHERIT");
Invoke("SetLightingParameter","Lamp","StandardIncandescent");
Check(((System.Runtime.CompilerServices.ITuple)Invoke("ActiveLightingConfiguration")!)[2]?.ToString()=="LedUnspecified","inherited lighting template not silently modified");
Console.WriteLine($"STAGE C WORKSPACE TESTS {checks-failures.Count}/{checks}");
if(failures.Count>0)Environment.Exit(1);
