using System.Reflection;
using System.Collections;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

int count=0;
void Check(bool ok,string label) {count++;if(!ok)throw new InvalidOperationException($"STAGE3A FAILURE {count}: {label}");}
void Near(double actual,double expected,string label)=>Check(Math.Abs(actual-expected)<1e-9*Math.Max(1,Math.Abs(expected)),label);
void Reject(Action a,string expected)
{
    bool failed=false;
    try{a();}catch(InvalidOperationException ex){failed=ex.Message.Contains(expected,StringComparison.Ordinal);}
    Check(failed,$"reject {expected}");
}
EawEn15316C4EmissionAuthoring Source()=>new("ON_OFF",10,50,20,1.3,1.16,90,.8,"MIXING_VALVE","POWER_PER_ZONE_IDENTICAL","ZONE_MANAGER:TEST");
var source=Source();
var frozen=source.Freeze(20) ?? throw new InvalidOperationException("Expected frozen C4 contract");
Check(source.MissingFields().Count==0,"all required passport values supplied");
Near(frozen.NominalEmitterPowerKw,10,"power survives freeze");
Near(frozen.NominalMeanWaterToAirDeltaK,50,"mean water/air difference survives freeze");
Near(frozen.NominalWaterDeltaK,20,"nominal supply/return delta survives freeze");
Near(frozen.EmitterExponent,1.3,"rated exponent survives freeze; not 1.1 fallback");
Near(frozen.WaterVolumetricHeatCapacityKwhPerM3K,1.16,"water capacity survives freeze");
Near(frozen.MaximumEmitterFlowTemperatureC,90,"maximum flow survives freeze");
Near(frozen.DesiredOnDutyFraction,.8,"duty survives freeze");
Check(frozen.MixingValvePresent,"mixing explicitly declared");
Check(frozen.RatedPowerScope=="POWER_PER_ZONE_IDENTICAL","rating scope explicitly declared");
Check(frozen.Source.Contains("ZONE_MANAGER"),"snapshot keeps provenance");
Check((source with {Mode="OFF"}).Freeze() is null,"explicit OFF never freezes even with retained values");
Check((source with {NominalEmitterPowerKw=null}).Freeze() is null,"partial authoring not frozen");
Check((source with {HydraulicConnection=null}).Freeze() is null,"missing topology not replaced with direct");
Check((source with {HydraulicConnection=null}).MissingFields().Contains("HydraulicConnection"),"missing topology diagnosable");
Check((source with {RatedPowerScope=null}).MissingFields().Contains("RatedPowerScope"),"no guessed zone rating multiplier");
Check((source with {RatedPowerScope=null}).Freeze() is null,"absent scope cannot freeze");
Check((source with {NominalEmitterPowerKw=null,NominalWaterDeltaK=null}).MissingFields().Count==2,"all missing parameters separately tracked");
Reject(()=> (source with {NominalEmitterPowerKw=-1}).Freeze(),"EN15316-1-3A-002");
Reject(()=> (source with {NominalWaterDeltaK=100}).Freeze(),"EN15316-1-3A-003");
Reject(()=> (source with {DesiredOnDutyFraction=1.01}).Freeze(),"EN15316-1-3A-002");
Reject(()=> (source with {EmitterExponent=double.NaN}).Freeze(),"EN15316-1-3A-001");
Reject(()=> (source with {HydraulicConnection="UNDECLARED"}).Freeze(),"EN15316-1-3A-004");
Reject(()=> (source with {RatedPowerScope="UNDECLARED"}).Freeze(),"EN15316-1-3A-004");
Reject(()=> (source with {Mode="UNKNOWN"}).Freeze(),"EN15316-1-3A-007");
Reject(()=> source.Freeze(95),"EN15316-1-3A-006");
Check((source with {HydraulicConnection="DIRECT"}).Freeze()!.MixingValvePresent==false,"direct hydraulic topology explicit");
var initial=new EawPhysicalServiceCustomization("Heating",null,null,null,"TEST");
Check(!initial.HasOverrides,"old/customization defaults untouched");
Check((initial with {En15316C4Mode="ON_OFF"}).HasOverrides,"opt-in C4 changes customization");
Check(initial.Fingerprint!=(initial with {En15316C4Mode="ON_OFF"}).Fingerprint,"mode invalidates static fingerprint");
Check((initial with {En15316C4Mode="ON_OFF",En15316C4Exponent=1.3}).Fingerprint !=
    (initial with {En15316C4Mode="ON_OFF",En15316C4Exponent=1.4}).Fingerprint,"exponent invalidates static fingerprint");
var heat=new EawHeatEmissionData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),"Radiator","Thermostat",null,null,
    Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST")
    {FrozenEn15316C4Emission=frozen};
Check(heat.FrozenEn15316C4Emission?.ControlMode=="ON_OFF","frozen data attached to existing emission contract");
Check(EawFingerprint.Of(heat)!=EawFingerprint.Of(heat with {FrozenEn15316C4Emission=null}),"immutable emission identity includes new physical data");

// Public physical kernel remains ONE Stage-2 algorithm, with all equipment data supplied explicitly.
var stage2=En15316Part1Runtime.ResolveIntermittentEmitter(new En15316AnnexC4EmitterRuntime.Inputs(
    5,1,1,20,80,frozen.NominalEmitterPowerKw,frozen.NominalMeanWaterToAirDeltaK,
    frozen.NominalWaterDeltaK,frozen.EmitterExponent,frozen.WaterVolumetricHeatCapacityKwhPerM3K,
    frozen.MaximumEmitterFlowTemperatureC,frozen.DesiredOnDutyFraction,frozen.MixingValvePresent));
Near(stage2.DeliveredRoomHeatKwh,5,"frozen inputs reproduce original C4 delivered kWh");
Near(stage2.FirstLawResidualKwh,0,"freeze does not disturb physical energy conservation");

var model=new BuildingModelSnapshot{ModelId="C4-3A",IsValid=true,Zones=new[]{
    new ZoneRecord{ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=95,VolumeM3=285,ExternalKey="Z01"}}};
var manager=new ZoneManagerComponent();
manager.TestSolve(new GH_TestDataAccess().WithInput(0,model));
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
void Call(string n,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(n,flags)!.Invoke(manager,args);
Call("SetMode","Systems");Call("ActivateSet","Default");
var sets=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(manager)!;
var selected=sets.Cast<object>().Single(x=>(string)x.GetType().GetProperty("Name")!.GetValue(x)! == "Default");
EawPhysicalServiceCustomization? Customization()=>(EawPhysicalServiceCustomization?)
    typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(manager,new object[]{selected,"Heating"});
var before=Customization();
Check(before is null || before.En15316C4Mode!="ON_OFF","default GH state contains no C4 activation");
Call("SetHeatingC4Mode","ON_OFF");
var partial=Customization()!;
Check(partial.En15316C4Mode=="ON_OFF","opt-in reaches typed customization");
Check(partial.En15316C4NominalPowerKw is null && partial.En15316C4HydraulicConnection is null &&
    partial.En15316C4RatedPowerScope is null,"no passport values or zone capacity scope inferred");
// A partially entered ON_OFF row must be visible as pending but never frozen.
var partialSolve=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(partialSolve);
var partialPlan=(EawZoneAssignmentPlan)partialSolve.Data[0]!;
Check(partialPlan.Systems!.Heating.All(h=>h.Data?.Emission?.FrozenEn15316C4Emission is null),"partial GH authoring cannot activate C4");
var rows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(manager,new object[]{"Heating","Emission"})!;
var keys=rows.Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToHashSet(StringComparer.Ordinal);
foreach(var key in new[]{"HeatingC4Mode","HeatingC4NominalPower","HeatingC4MeanDelta","HeatingC4WaterDelta",
    "HeatingC4Exponent","HeatingC4VolumetricHeatCapacity","HeatingC4MaximumFlow","HeatingC4DutyFraction","HeatingC4Hydraulics","HeatingC4PowerScope"})
    Check(keys.Contains(key),"Zone Manager emission editor exposes "+key);
// Completeness is tested independently of the GH document serializer, which is not available in the Linux stubs.
foreach(var (key,val) in new[]{("HeatingC4NominalPower",10d),("HeatingC4MeanDelta",50d),("HeatingC4WaterDelta",20d),
    ("HeatingC4Exponent",1.3d),("HeatingC4VolumetricHeatCapacity",1.16d),("HeatingC4MaximumFlow",90d),
    ("HeatingC4DutyFraction",.8d)}) Call("SetHeatingC4Numeric",key,(double?)val);
Call("SetHeatingC4Hydraulics","MIXING_VALVE");
Call("SetHeatingC4PowerScope","POWER_PER_ZONE_IDENTICAL");
var resolved=Customization()!;
Check(resolved.En15316C4HydraulicConnection=="MIXING_VALVE","UI hydraulic choice reaches customization");
Check(resolved.En15316C4RatedPowerScope=="POWER_PER_ZONE_IDENTICAL","UI power scope reaches customization");
Near(resolved.En15316C4NominalPowerKw!.Value,10,"UI authored power reaches customization");
Near(resolved.En15316C4VolumetricHeatCapacityKwhM3K!.Value,1.16,"UI authored capacity reaches customization");
// Real GH component Write/Read is excluded from Linux stub compilation.
// Exact native serialization source keys are separately checked by the static gate.
var run=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(run);
var plan=(EawZoneAssignmentPlan)run.Data[0]!;
var liveEmission=plan.Systems!.Heating.Select(h=>h.Data?.Emission?.FrozenEn15316C4Emission).FirstOrDefault(x=>x is not null);
Check(liveEmission is not null,"Zone Manager -> Stage G freezes complete C.4 actual system payload");
Near(liveEmission!.NominalEmitterPowerKw,10,"frozen project emission has declared rated power");
Near(liveEmission!.EmitterExponent,1.3,"frozen project emission uses declared exponent");
Call("SetHeatingC4Numeric","HeatingC4Exponent",(double?)1.5d);
var runChanged=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(runChanged);
var changed=(EawZoneAssignmentPlan)runChanged.Data[0]!;
var changedEmission=changed.Systems!.Heating.Select(h=>h.Data?.Emission?.FrozenEn15316C4Emission).FirstOrDefault(x=>x is not null);
Check(changedEmission is not null,"changed C4 rebuilds contract");
Near(changedEmission!.EmitterExponent,1.5,"editing exponent updates frozen snapshot");
Near(liveEmission!.EmitterExponent,1.3,"previous immutable snapshot unchanged");
Call("SetHeatingC4Mode","OFF");
var offRun=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(offRun);
var offPlan=(EawZoneAssignmentPlan)offRun.Data[0]!;
Check(offPlan.Systems!.Heating.All(h=>h.Data?.Emission?.FrozenEn15316C4Emission is null),"OFF switches off C4 without erasing legacy heating");
Check(offPlan.Systems.Heating.Count>0,"H5056 heating remains available after C4 deactivation");
Console.WriteLine($"EN15316-1 Stage3A Frozen Emission Contract PASS: {count}/{count}");
