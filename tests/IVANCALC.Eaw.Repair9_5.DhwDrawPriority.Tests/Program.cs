using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using System.Reflection;
using System.Collections;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;

int assertions=0;
void Check(bool c,string m){assertions++;if(!c)throw new Exception("REPAIR95 TEST FAILED: "+m);}
void Near(double a,double b,string m,double t=1e-8) =>Check(Math.Abs(a-b)<t*Math.Max(1,Math.Abs(a)+Math.Abs(b)),m+": "+a+" vs "+b);
void Reject(Action f,string code) {var ok=false;try{f();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException){ok=ex.Message.Contains(code);}Check(ok,code);}
// B 8110-5 sets TOTAL DAILY heat need, occupancy only distributes it within the day.
var occ=Enumerable.Range(0,24).Select(i=>i is >=7 and <19 ? 0.8:0.0).ToArray();
var v=DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(8.7,occ,0.998,0.001163,40);
Near(v.Sum()*0.998*0.001163*40,8.7,"daily demand energy not multiplied by mean occupancy");
Check(v.Take(7).All(x=>x==0)&&v.Skip(19).All(x=>x==0),"unoccupied hours receive zero DHW");
Check(v.Skip(7).Take(12).All(x=>x>0),"occupied hours receive draw");
var zero=DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(9,new double[24],1,0.00116,40);
Near(zero.Sum(),0,"unoccupied use day does not fabricate DHW");
Reject(()=>DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(1,new double[23],1,0.00116,40),"REPAIR95-DHW-030");
Reject(()=>DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(1,occ,1,0.00116,0),"REPAIR95-DHW-030");
Reject(()=>DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(double.NaN,occ,1,0.00116,40),"REPAIR95-DHW-030");
var bad=(double[])occ.Clone();bad[0]=-0.1;
Reject(()=>DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(1,bad,1,0.00116,40),"REPAIR95-DHW-030");
var hours=Enumerable.Range(0,48).Select(i=>i%24+1).ToArray();
var profile24=Enumerable.Range(1,24).Select(i=>i*0.5).ToArray();
var expanded=DhwDrawResolutionRuntime.ExpandAuthoredLitres(profile24,hours);
Check(expanded.SequenceEqual(profile24.Concat(profile24)),"repeating local 24h authored draw has priority");
var explicitZero=DhwDrawResolutionRuntime.ExpandAuthoredLitres(new double[24],hours);
Near(explicitZero.Sum(),0,"explicit authored zero remains zero; never replaced with occupancy norm");
var annual=Enumerable.Range(0,48).Select(i=>(double)i).ToArray();
Check(DhwDrawResolutionRuntime.ExpandAuthoredLitres(annual,hours).SequenceEqual(annual),
    "full authored annual draw is untouched");
Reject(()=>DhwDrawResolutionRuntime.ExpandAuthoredLitres(new double[23],hours),"REPAIR95-DHW-020");
Reject(()=>DhwDrawResolutionRuntime.ExpandAuthoredLitres(new[]{double.NaN}.Concat(Enumerable.Repeat(0d,23)).ToArray(),hours),"REPAIR95-DHW-020");
var badHours=hours.ToArray();badHours[10]=0;
Reject(()=>DhwDrawResolutionRuntime.ExpandAuthoredLitres(profile24,badHours),"REPAIR95-DHW-019");
// High coverage of time alignment and first law for every constructed fallback litre row.
var random=new Random(9505);
for(var n=0;n<1800;n++)
{
   var daily=random.NextDouble()*80;
   var hourly=Enumerable.Range(0,24).Select(_=>random.NextDouble()>0.2?random.NextDouble():0).ToArray();
   var c=DhwDrawResolutionRuntime.DistributeNormativeDailyEnergy(daily,hourly,1,0.00116,35);
   Near(c.Sum()*0.00116*35,hourly.Sum()>0?daily:0,"random daily energy closure");
   Check(c.All(x=>double.IsFinite(x)&&x>=0),"random nonnegative draw");
}
// UI typed contract and authoring of 24 source-clock values.
var component=new ZoneManagerComponent();
var building=new BuildingModelSnapshot{ModelId="R95",IsValid=true,Zones=new[]{new ZoneRecord{
 ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=100,VolumeM3=300,ExternalKey="Z"}}};
component.TestSolve(new GH_TestDataAccess().WithInput(0,building));
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
void Call(string n,params object?[] a)=>typeof(ZoneManagerComponent).GetMethod(n,flags)!.Invoke(component,a);
Call("SetMode","Systems");Call("ActivateSet","Default");
Call("SetStorageHourlyMode",EawResolvedHourlyStorage.TankInTankDirect);
Call("SetStorageHourlyNumeric","HeatingDhwColdInlet",10d);
Call("SetStorageHourlyNumeric","HeatingDhwServiceOutlet",48d);
Call("SetAuthoredDhw24h",string.Join(",",profile24.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
var sets=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(component)!;
var selected=sets.Cast<object>().Single(x=>string.Equals((string)x.GetType().GetProperty("Name")!.GetValue(x)!,"Default",StringComparison.Ordinal));
var typed=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"})!;
Near(typed.HourlyDhwColdInletCelsius!.Value,10,"cold inlet frozen from UI");
Near(typed.HourlyDhwRequiredOutletCelsius!.Value,48,"service temperature frozen from UI");
Check(typed.HourlyDhwAuthored24hDrawLitres!.Split(',').Length==24,"authored 24h list in frozen contract");
var original=typed.HourlyDhwAuthored24hDrawLitres;
Call("SetAuthoredDhw24h","1,2,3");
Check(((EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"})!).HourlyDhwAuthored24hDrawLitres==original,"reject partial authored list");
Call("SetAuthoredDhw24h",(object?)null);
Check(((EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"})!).HourlyDhwAuthored24hDrawLitres is null,"explicit fallback selection");
Call("SetStorageHourlyMode","OFF");
Check(typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"}) is not EawPhysicalServiceCustomization disabled ||
    disabled.HourlyDhwRequiredOutletCelsius is null,"disabled storage cannot leak DHW controls");
Console.WriteLine($"REPAIR9.5 DHW PRIORITY / B8110_5 TESTS PASS: {assertions}/{assertions}");
