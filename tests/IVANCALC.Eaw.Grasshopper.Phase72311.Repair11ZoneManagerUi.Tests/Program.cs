using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Goo;
using System.Reflection;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

var failed = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failed.Add($"FAIL {name}: {detail}");
}

var model = new BuildingModelSnapshot
{
    ModelId = "REPAIR11-ZONE-MANAGER-UI",
    IsValid = true,
    Zones = Enumerable.Range(0, 3).Select(i => new ZoneRecord
    {
        ZoneId = $"Z{i + 1:00}",
        BuildingId = "B1",
        StoreyId = $"S{i:00}",
        LevelIndex = i,
        ComponentIndex = 0,
        ExternalKey = $"Level {i:00}",
        SourceGroup = "TEST",
        FloorAreaM2 = 100,
        VolumeM3 = 300
    }).ToArray()
};

var flags = BindingFlags.Instance | BindingFlags.NonPublic;
var manager = new ZoneManagerComponent();
Check(!manager.Params.Input.Any(x => x.Name == "Preview"), "legacy Preview boolean input removed");
Check(manager.Params.Input.Any(x => x.Name == "Preview View"), "Preview View remains the sole preview control");
var previewField = typeof(ZoneManagerComponent).GetField("_previewView", flags);
Check(previewField?.GetValue(manager)?.ToString() == "None", "Preview View defaults to None", previewField?.GetValue(manager)?.ToString() ?? "<null>");
GH_TestDataAccess Solve()
{
    var da = new GH_TestDataAccess().WithInput(0, model);
    manager.TestSolve(da);
    return da;
}

var fresh = Solve();
var freshSet = (EawZoneSet)fresh.Data[3]!;
var freshPlan = (EawZoneAssignmentPlan)fresh.Data[0]!;
Check(freshSet.Name == "NONE", "fresh editor has no active set", freshSet.Name);
Check(freshPlan.Rows.All(x => x.UseProfileId == "HOTEL"), "Functional Default owns AT2025 HOTEL fallback while inactive");
Check(freshPlan.Rows.All(x => x.Cooling == "Air-cooled room compression"), "Systems Default still owns fallback while inactive", string.Join(" | ",freshPlan.Rows.Select(x=>x.Cooling).Distinct()));

// This is the regression that Repair8 broke: Default must be activatable explicitly.
typeof(ZoneManagerComponent).GetMethod("ActivateSet", flags)!.Invoke(manager, new object[] { "Default" });
var activeFunctional = Solve();
var activeFunctionalSet = (EawZoneSet)activeFunctional.Data[3]!;
Check(activeFunctionalSet.Name == "Default" && activeFunctionalSet.ZoneIds.Count == 3,
    "Functional Default can be explicitly activated", activeFunctionalSet.Name);

typeof(ZoneManagerComponent).GetMethod("SetProfile", flags)!.Invoke(manager, new object[] { "WG_3_9" });
var editedFunctional = Solve();
Check(((EawZoneAssignmentPlan)editedFunctional.Data[0]!).Rows.All(x => x.UseProfileId == "WG_3_9"),
    "Functional Default profile can be edited");

typeof(ZoneManagerComponent).GetMethod("DeactivateActiveSet", flags)!.Invoke(manager, null);
var deactivatedFunctional = Solve();
Check(((EawZoneSet)deactivatedFunctional.Data[3]!).Name == "Default", "HF4 leaving a custom Functional Set returns to Default");
Check(((EawZoneAssignmentPlan)deactivatedFunctional.Data[0]!).Rows.All(x => x.UseProfileId == "WG_3_9"),
    "HF4 returning to Default preserves profile data");

// Same semantics for Systems Default.
typeof(ZoneManagerComponent).GetMethod("SetMode", flags)!.Invoke(manager, new object[] { "Systems" });
var systemsInactive = Solve();
Check(((EawZoneSet)systemsInactive.Data[3]!).Name == "NONE", "Systems mode starts with no active System Set");

typeof(ZoneManagerComponent).GetMethod("ActivateSet", flags)!.Invoke(manager, new object[] { "Default" });
var activeSystems = Solve();
Check(((EawZoneSet)activeSystems.Data[3]!).Name == "Default", "Systems Default can be explicitly activated");

typeof(ZoneManagerComponent).GetMethod("SetSystemService", flags)!.Invoke(manager, new object[] { "Cooling", "DISTRICT_COOLING" });
var editedSystems = Solve();
Check(((EawZoneAssignmentPlan)editedSystems.Data[0]!).Rows.All(x => x.Cooling == "District cooling"),
    "Systems Default service template can be edited", string.Join(" | ",((EawZoneAssignmentPlan)editedSystems.Data[0]!).Rows.Select(x=>x.Cooling).Distinct()));

typeof(ZoneManagerComponent).GetMethod("DeactivateActiveSet", flags)!.Invoke(manager, null);
var deactivatedSystems = Solve();
Check(((EawZoneSet)deactivatedSystems.Data[3]!).Name == "Default", "HF4 leaving an active System Set returns to Default");
Check(((EawZoneAssignmentPlan)deactivatedSystems.Data[0]!).Rows.All(x => x.Cooling == "District cooling"),
    "Systems Default edit persists on return to Default", string.Join(" | ",((EawZoneAssignmentPlan)deactivatedSystems.Data[0]!).Rows.Select(x=>x.Cooling).Distinct()));

// HF4: one member in a custom set must stay one selected ZoneId, not the
// complement in the virtual Functional Default. Re-clicking a row cannot toggle
// the active selection to NONE; a separate Default row changes the selection.
var singleSetManager=new ZoneManagerComponent();
GH_TestDataAccess SolveSingle(){var da=new GH_TestDataAccess().WithInput(0,model);singleSetManager.TestSolve(da);return da;}
void SingleCall(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(singleSetManager,args);
_=SolveSingle();SingleCall("AddSet","One-zone test");SingleCall("AssignZoneToSet","Z02","One-zone test");
var singleSelected=SolveSingle();
var oneMember=((System.Collections.IEnumerable)singleSelected.Data[2]!).Cast<EawZoneReference>().Select(z=>z.ZoneId).ToArray();
Check(oneMember.SequenceEqual(new[]{"Z02"}),"HF4 custom Functional Set selects exactly its one member",string.Join(",",oneMember));
SingleCall("ActivateSet","One-zone test");
var repeatedSet=SolveSingle();
Check(((EawZoneSet)repeatedSet.Data[3]!).Name=="One-zone test","HF4 re-clicking active custom set does not deselect it");
SingleCall("ActivateSet","Default");
var defaultSelected=SolveSingle();
var defaultIds=((System.Collections.IEnumerable)defaultSelected.Data[2]!).Cast<EawZoneReference>().Select(z=>z.ZoneId).ToArray();
Check(defaultIds.SequenceEqual(new[]{"Z01","Z03"}),"HF4 Functional Default shows only complement",string.Join(",",defaultIds));
SingleCall("SetMode","Systems");SingleCall("AddSet","One-system-zone");SingleCall("AssignZoneToSet","Z02","One-system-zone");
var systemSelected=SolveSingle();
var systemIds=((System.Collections.IEnumerable)systemSelected.Data[2]!).Cast<EawZoneReference>().Select(z=>z.ZoneId).ToArray();
Check(systemIds.SequenceEqual(new[]{"Z02"}),"HF4 custom System Set selects its one member",string.Join(",",systemIds));
SingleCall("DeactivateActiveSet");
Check(((EawZoneSet)SolveSingle().Data[3]!).Name=="Default","HF4 leaving custom System Set selects Default");

// UI-only policy: disabled normative branches must not flood the everyday editor.
var uiFilter=typeof(ZoneManagerComponent).GetMethod("IsAdvancedSystemParameterForUi",BindingFlags.Static|BindingFlags.NonPublic)!;
bool Advanced(string key,string status,string en2H="OFF",string en2C="OFF",string c4="OFF")=>
    (bool)uiFilter.Invoke(null,new object[]{key,status,en2H,en2C,c4})!;
Check(!Advanced("HeatingEmission","TEMPLATE"),"essential emission visible");
Check(!Advanced("HeatingControl","OVERRIDE"),"modified control visible");
Check(!Advanced("HeatingEn2Mode","TEMPLATE"),"EN2 mode visible");
Check(Advanced("HeatingEn2Method","INACTIVE"),"disabled EN2 passport hidden");
Check(!Advanced("HeatingEn2Method","TEMPLATE",en2H:"HEATING_MONTHLY"),"enabled EN2 passport visible");
Check(Advanced("CoolingEn2EmitterCategory","TEMPLATE"),"disabled cooling EN2 hidden");
Check(!Advanced("CoolingEn2EmitterCategory","TEMPLATE",en2C:"HOURLY_PERFORMANCE"),"enabled cooling EN2 visible");
Check(!Advanced("HeatingC4Mode","TEMPLATE"),"C4 mode visible");
Check(Advanced("HeatingC4Exponent","INACTIVE"),"disabled C4 passport hidden");
Check(!Advanced("HeatingC4Exponent","TEMPLATE",c4:"ON_OFF"),"active C4 passport visible");
Check(Advanced("Stage72R8HydraulicInventory","TEMPLATE"),"unconfigured technical inventory advanced");
Check(!Advanced("Stage72R8HydraulicInventory","OVERRIDE"),"configured technical inventory visible");
Check(Advanced("Static:Heating:Emission:Derived","CALCULATED"),"derived source row advanced");

// WP-23 R6: across-service equipment-first navigation (UI-only, no numerical defaults).
var basicFilter=typeof(ZoneManagerComponent).GetMethod("IsBasicSystemParameterForUi",
    BindingFlags.Static|BindingFlags.NonPublic)!;
bool Basic(string workspace,string key,string origin="TEMPLATE",
           string en2H="OFF",string en2C="OFF",string c4="OFF",string storage="OFF") =>
    (bool)basicFilter.Invoke(null,new object[]{workspace,key,origin,en2H,en2C,c4,storage})!;
foreach(var (service,key) in new (string,string)[]{
    ("Heating","HeatingPreset"),("Heating","HeatingEmission"),
    ("Heating","HeatingDistribution"),("Heating","HeatingFlowDesign"),
    ("Heating","HeatingReturnDesign"),("Heating","HeatingGeneratorMaxAvailable"),
    ("Cooling","CoolingPreset"),("Cooling","CoolingEmission"),("Cooling","CoolingDistribution"),
    ("DHW","DhwMode"),("DHW","DhwCirculation"),("DHW","DhwStorageVolume"),
    ("Ventilation","VentPreset"),("Ventilation","VentAirflow"),("Ventilation","VentRecovery"),
    ("Ventilation","VentFans"),("Ventilation","VentBypass"),
    ("Lighting","LightingMethod"),("Lighting","LightingLamp"),("Lighting","LightingPower"),
    ("Lighting","LightingDimming"),("Lighting","LightingOccupancy")})
    Check(Basic(service,key),$"R6 Basic includes {service}/{key}");
foreach(var (service,key) in new (string,string)[]{
    ("Heating","HeatingEn2AuthorityReference"),("Heating","HeatingC4Branches"),
    ("Heating","HeatingStorageHxUa"),("Heating","Stage72R8HydraulicInventory"),
    ("Heating","HeatingDhwAuthored24h"),("Cooling","CoolingEn2AuthorityReference"),
    ("Ventilation","StageHNativeAhuInventory"),("Ventilation","BuildingN50"),
    ("Ventilation","VentGhe"),("DHW","DhwBranchMaterial"),
    ("Lighting","LightingDeskModel"),("Heating","Static:Heating:Emission:Test")})
    Check(!Basic(service,key),$"R6 Advanced retains {service}/{key}");
Check(!Basic("Heating","HeatingEmission","INACTIVE"),"R6 inactive emitter excluded from Basic");
Check(!Basic("Lighting","LightingPower","INACTIVE"),"R6 provider-owned lighting excludes inactive custom watts");
Check(!Basic("Heating","HeatingEn2Method",en2H:"HEATING_MONTHLY"),"R6 source passport stays Advanced when enabled");
Check(Basic("Heating","HeatingEn2Mode",en2H:"HEATING_MONTHLY"),"R6 active EN2 mode visible in Basic");
Check(!Basic("Heating","HeatingEn2Mode"),"R6 dormant EN2 mode hidden in Basic");
Check(Basic("Heating","HeatingC4Mode",c4:"ON_OFF"),"R6 active C4 mode visible");
Check(!Basic("Heating","HeatingC4Mode"),"R6 dormant C4 mode hidden");
Check(Basic("Heating","HeatingStorageUa",storage:"IDEAL_DIRECT_SERIES"),"R6 active storage UA visible");
Check(!Basic("Heating","HeatingStorageUa"),"R6 dormant storage UA hidden");
Check(!Basic("DHW","HeatingGeneratorEfficiency"),"R6 DHW does not expose space heating generator efficiency");
Check(!Basic("Cooling","HeatingFlowDesign"),"R6 Cooling does not expose heating circuit inputs");

// R7A: four-column native emission editor, no duplicate capacity and no preliminary mode.
var rowsMethod=typeof(ZoneManagerComponent).GetMethod("SystemParameters", flags)!;
IReadOnlyList<object> EmitterRows(string service)=>( (System.Collections.IEnumerable)rowsMethod.Invoke(manager,new object[]{service,"Emission"})!).Cast<object>().ToArray();
string[] RowKeys(string service)=>EmitterRows(service).Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
typeof(ZoneManagerComponent).GetMethod("ActivateSet",flags)!.Invoke(manager,new object[]{"Default"});
typeof(ZoneManagerComponent).GetMethod("SetSystemService",flags)!.Invoke(manager,new object[]{"Cooling","AIR_COOLED_ROOM_COMPRESSION"});
var heatKeys=RowKeys("Heating");var coolKeys=RowKeys("Cooling");
foreach(var service in new[]{"Heating","Cooling"})
{
    var keys=RowKeys(service);
    foreach(var suffix in new[]{"Power","Convective","Sensor","Control","Actuator"})
        Check(keys.Contains(service+"Emitter"+suffix),$"R7A {service} native Emission {suffix}");
    Check(keys.Count(x=>x.EndsWith("EmitterPower",StringComparison.Ordinal))==1,$"R7A {service} exactly one rated power");
    Check(!keys.Any(x=>x.Contains("Preliminary",StringComparison.OrdinalIgnoreCase)), $"R7A {service} no preliminary mode");
    Check(!keys.Any(x=>x.Contains("Manufacturer",StringComparison.OrdinalIgnoreCase)||x.Contains("FractionSource",StringComparison.OrdinalIgnoreCase)), $"R7A {service} no rejected fields");
}
Check(!Basic("Heating","HeatingControl"),"R7A replaces legacy HeatingControl row in Basic");
var setPower=typeof(ZoneManagerComponent).GetMethod("SetEmitterPower",flags)!;
var setChoice=typeof(ZoneManagerComponent).GetMethod("SetEmitterChoice",flags)!;
setPower.Invoke(manager,new object?[]{"Heating",2000d,"W"});
setPower.Invoke(manager,new object?[]{"Cooling",60d,"W_M2"});
setChoice.Invoke(manager,new object[]{"HeatingEmitterControl","PI"});
setChoice.Invoke(manager,new object[]{"CoolingEmitterSensor","OPERATIVE"});
var firstState=typeof(ZoneManagerComponent).GetMethod("ActiveSystemState",flags)!.Invoke(manager,null)!;
Check((double?)firstState.GetType().GetProperty("HeatingEmitterPower")!.GetValue(firstState)==2000d,"R7A heating power written");
Check((string?)firstState.GetType().GetProperty("CoolingEmitterPowerUnit")!.GetValue(firstState)=="W_M2","R7A cooling power W/m² mode");
Check((string?)firstState.GetType().GetProperty("HeatingEmitterControl")!.GetValue(firstState)=="PI","R7A heating PI control stored");
setPower.Invoke(manager,new object?[]{"Heating",double.NaN,"W"});
Check((double?)firstState.GetType().GetProperty("HeatingEmitterPower")!.GetValue(firstState)==2000d,"R7A invalid power rejected");
setChoice.Invoke(manager,new object[]{"HeatingEmitterSensor","INVALID"});
Check((string?)firstState.GetType().GetProperty("HeatingEmitterSensor")!.GetValue(firstState)=="AIR","R7A invalid sensor rejected");

// R7B: symmetric Distribution authoring and no fake cooling water circuit
// when DX room equipment is selected. No calculation-side coupling is asserted.
var distributionRows = typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!;
string[] DistributionKeys(string service)=>((System.Collections.IEnumerable)distributionRows.Invoke(manager,new object[]{service,"Distribution"})!)
    .Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
var hDistribution=DistributionKeys("Heating");
foreach(var suffix in new[]{"FlowDesign","ReturnDesign","DistributionLength","PipeInsulation","DistributionLocation","SupplyControl","PumpControl"})
    Check(hDistribution.Contains("Heating"+suffix),"R7B heating distribution "+suffix);
var cDx=DistributionKeys("Cooling");
Check(!cDx.Contains("CoolingFlowDesign") && !cDx.Contains("CoolingPumpControl"),"R7B DX hides hydronic cooling fields");
// Change actual cooling equipment to central hydronic system.
typeof(ZoneManagerComponent).GetMethod("SetSystemService",flags)!.Invoke(manager,new object[]{"Cooling","WATER_COOLED_CENTRAL_COMPRESSION"});
var cDistribution=DistributionKeys("Cooling");
foreach(var suffix in new[]{"FlowDesign","ReturnDesign","DistributionLength","PipeInsulation","DistributionLocation","SupplyControl","PumpControl","CondensationProtection"})
    Check(cDistribution.Contains("Cooling"+suffix),"R7B hydronic cooling distribution "+suffix);
var choice=typeof(ZoneManagerComponent).GetMethod("SetDistributionChoice",flags)!;
var numeric=typeof(ZoneManagerComponent).GetMethod("SetCoolingCircuitNumeric",flags)!;
choice.Invoke(manager,new object[]{"CoolingSupplyControl","FIXED_DEWPOINT_LIMIT"});
choice.Invoke(manager,new object[]{"CoolingPipeInsulation","VAPOUR_TIGHT_INSULATED"});
choice.Invoke(manager,new object[]{"CoolingPumpControl","VARIABLE_FLOW"});
choice.Invoke(manager,new object[]{"CoolingCondensationProtection","DECLARED_EXTERNAL_PROTECTION"});
numeric.Invoke(manager,new object?[]{"CoolingFlowDesign",16d});
numeric.Invoke(manager,new object?[]{"CoolingReturnDesign",19d});
numeric.Invoke(manager,new object?[]{"CoolingDistributionLength",28d});
var ds=typeof(ZoneManagerComponent).GetMethod("ActiveSystemState",flags)!.Invoke(manager,null)!;
Check((double?)ds.GetType().GetProperty("CoolingFlowDesign")!.GetValue(ds)==16d,"R7B cooling supply stored");
Check((string?)ds.GetType().GetProperty("CoolingSupplyControl")!.GetValue(ds)=="FIXED_DEWPOINT_LIMIT","R7B cooling control stored");
Check((string?)ds.GetType().GetProperty("CoolingPipeInsulation")!.GetValue(ds)=="VAPOUR_TIGHT_INSULATED","R7B insulation stored");
Check((string?)ds.GetType().GetProperty("CoolingPumpControl")!.GetValue(ds)=="VARIABLE_FLOW","R7B pump authoring stored");
Check((string?)ds.GetType().GetProperty("CoolingCondensationProtection")!.GetValue(ds)=="DECLARED_EXTERNAL_PROTECTION","R7B condensation declaration stored");
Check((double?)ds.GetType().GetProperty("CoolingDistributionLength")!.GetValue(ds)==28d,"R7B length stored");
numeric.Invoke(manager,new object?[]{"CoolingReturnDesign",10d});
Check((double?)ds.GetType().GetProperty("CoolingReturnDesign")!.GetValue(ds)==19d,"R7B impossible cooling supply-return rejected");
numeric.Invoke(manager,new object?[]{"CoolingDistributionLength",-1d});
Check((double?)ds.GetType().GetProperty("CoolingDistributionLength")!.GetValue(ds)==28d,"R7B negative pipe length rejected");
choice.Invoke(manager,new object[]{"CoolingPumpControl","INVALID"});
Check((string?)ds.GetType().GetProperty("CoolingPumpControl")!.GetValue(ds)=="VARIABLE_FLOW","R7B invalid pump control rejected");
Check(!Basic("Cooling","CoolingRiserLength") && Basic("Cooling","CoolingDistributionLength"),"R7B Cooling Basic/Advanced separation");
Check(!Basic("Heating","HeatingRiserLength") && Basic("Heating","HeatingSupplyControl"),"R7B Heating Basic/Advanced separation");
var impact=typeof(ZoneManagerComponent).GetMethod("SystemCalculationEffect",flags)!;
var effect=impact.Invoke(manager,new object[]{"Cooling","CoolingFlowDesign"})!;
Check(effect.ToString()!.Contains("Not connected to accepted hourly source"),"R7B Info warns unqualified physical coupling");

// R7C: one validated shared physical generator inventory in the same four-column
// Generation table for all three services. Not admitted to accepted Calculate.
var r7cSet=typeof(ZoneManagerComponent).GetMethod("SetR7CPlantJson",flags)!;
var r7cGet=typeof(ZoneManagerComponent).GetMethod("ActiveR7CPlantJson",flags)!;
var p1=new PhysicalGenerator("HP01",GeneratorTechnology.HeatPump,
    GeneratorService.Heating|GeneratorService.Cooling,
    new GeneratorPerformance(GeneratorPerformanceMethod.Constant,12,4,null,
        GeneratorEnergyBoundary.CompressorOnly,"Test heating source"),
    new GeneratorPerformance(GeneratorPerformanceMethod.Constant,10,3,null,
        GeneratorEnergyBoundary.CompressorOnly,"Test cooling source"));
var p2=new PhysicalGenerator("DHW01",GeneratorTechnology.DirectElectric,GeneratorService.Dhw,
    new GeneratorPerformance(GeneratorPerformanceMethod.Constant,4,1,null,
        GeneratorEnergyBoundary.CompressorOnly,"Test DHW source"),null);
var plant=new PhysicalGenerationPlant(new[]{p1,p2},GeneratorArrangement.Independent,
    GeneratorDispatchStrategy.CapacityBased,"Zone Manager test fixture");
var json=GenerationPlantValidator.ToJson(plant);
r7cSet.Invoke(manager,new object?[]{json});
Check((string?)r7cGet.Invoke(manager,null)==json,"R7C one System Set plant JSON persisted in editor state");
foreach(var service in new[]{"Heating","Cooling","DHW"})
{
    var rows=((System.Collections.IEnumerable)distributionRows.Invoke(manager,new object[]{service,"Generation"})!)
        .Cast<object>().ToArray();
    string[] keys=rows.Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
    Check(keys.Contains("R7CPlant"),$"R7C {service} uses shared Generator row");
    Check(keys.Contains("R7DUnitToggle:HP01")&&keys.Contains("R7DUnitToggle:DHW01"),
        $"R7D {service} displays shared physical generator groups without duplicate unit state");
    Check(keys.Contains("R7DGen:HP01:Services") && keys.Contains("R7DGen:HP01:HeatingCapacity"),
        $"R7D {service} has per-generator service and rated-capacity rows");
    Check(keys.Contains("R7DPlant:Arrangement")&&keys.Contains("R7DPlant:Strategy"),
        $"R7D {service} has editable plant and dispatch controls");
    Check(Basic(service,"R7DGen:HP01:Services")&&Basic(service,"R7DPlant:Arrangement") &&
        !Basic(service,"R7DGen:HP01:HeatingAdvancedMinModulation"),
        $"R7D {service} splits Basic/Advanced generator controls");
    Check(keys.Contains("R7CAdmission"),$"R7C {service} discloses Calculate HOLD");
    Check(Basic(service,"R7CPlant"),$"R7C {service} generator editor visible in Basic");
}
var invalidRejected=false;
try{r7cSet.Invoke(manager,new object?[]{"{ invalid json"});}
catch(System.Reflection.TargetInvocationException e) when(e.InnerException is ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
{invalidRejected=true;}
Check(invalidRejected,"R7C invalid source cannot replace valid plant");
Check((string?)r7cGet.Invoke(manager,null)==json,"R7C rejected edit preserves previous authored graph");
var applyR7d=typeof(ZoneManagerComponent).GetMethod("ApplyR7DPlant",flags)!;
var readR7d=typeof(ZoneManagerComponent).GetMethod("ActiveR7DPlant",flags)!;
var candidate=GenerationPlantTableAuthoring.ChangeUnit(plant,"HP01",g=>g with {
    HeatingCircuitId="H01",CoolingCircuitId="C01"});
applyR7d.Invoke(manager,new object?[]{candidate});
var restored=(PhysicalGenerationPlant)readR7d.Invoke(manager,null)!;
Check(restored.Generators.Single(g=>g.Id=="HP01").CoolingCircuitId=="C01",
    "R7D edited supply/return links persist through the same System Set state");
var nativeFolder=new DirectoryInfo(Environment.CurrentDirectory);
while(nativeFolder is not null && !File.Exists(Path.Combine(nativeFolder.FullName,"Directory.Build.props")))
    nativeFolder=nativeFolder.Parent;
var nativeSource=File.ReadAllText(Path.Combine(nativeFolder!.FullName,
    "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs"));
Check(!nativeSource.Contains("private void EditR7CPlantJson()",StringComparison.Ordinal),
    "R7D replaces native raw JSON dialog, retaining data contract only");
Check(nativeSource.Contains("private void EditR7DMap(",StringComparison.Ordinal) &&
    nativeSource.Contains("DataGridView",StringComparison.Ordinal),
    "R7D provides a numeric point-grid editor in native code");

r7cSet.Invoke(manager,new object?[]{string.Empty});
Check(string.IsNullOrEmpty((string?)r7cGet.Invoke(manager,null)),"R7C graph reset is explicit");

// GH Write/Read are excluded under GRASSHOPPER_STUBS; native SDK
// serialization roundtrip must be qualified by the Windows build/Rhino tests.
var districtOverview=typeof(ZoneManagerComponent).GetMethod("DistrictNetworkOverview",BindingFlags.Instance|BindingFlags.NonPublic)!;
var districtItems=(System.Collections.IEnumerable)districtOverview.Invoke(manager,null)!;
Check(!districtItems.Cast<object>().Any(),"R6 district overview does not invent supplier/meter");

// WP-23 R7E HF2: source-level presentation contract, numerics remain source-owned.
var hf2Manager=new ZoneManagerComponent();
hf2Manager.TestSolve(new GH_TestDataAccess().WithInput(0,model));
typeof(ZoneManagerComponent).GetMethod("SetMode",flags)!.Invoke(hf2Manager,new object[]{"Systems"});
typeof(ZoneManagerComponent).GetMethod("ActivateSet",flags)!.Invoke(hf2Manager,new object[]{"Default"});
typeof(ZoneManagerComponent).GetMethod("SetSystemService",flags)!.Invoke(hf2Manager,new object[]{"Heating","GAS_CONDENSING_BOILER"});
typeof(ZoneManagerComponent).GetMethod("SetSystemService",flags)!.Invoke(hf2Manager,new object[]{"Cooling","AIR_COOLED_ROOM_COMPRESSION"});
hf2Manager.TestSolve(new GH_TestDataAccess().WithInput(0,model));
string[] Hf2Keys(string service) => ((System.Collections.IEnumerable)rowsMethod.Invoke(hf2Manager,new object[]{service,"Emission"})!)
    .Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
Check(!Hf2Keys("Heating").Intersect(new[]{"HeatingEmitterLoss","HeatingControlLoss","HeatingAccountingLoss"}).Any(),
    "HF2 removes three duplicate H5056 pseudo-input loss rows");
Check(Hf2Keys("Heating").Contains("HeatingEmission")&&Hf2Keys("Heating").Contains("HeatingControl")
    &&Hf2Keys("Heating").Contains("HeatingAccounting"),"HF2 preserves canonical H5056 selection rows");
var hf2Effect=typeof(ZoneManagerComponent).GetMethod("SystemCalculationEffect",flags)!
    .Invoke(hf2Manager,new object[]{"Heating","HeatingEmission"})!;
Check(hf2Effect.ToString()!.Contains("Emitter loss qH,Ab")&&hf2Effect.ToString()!.Contains("H5056 Tab.23"),
    "HF2 H5056 emitter numeric value and Table 23 source remain in canonical Info");
var en2Overview=typeof(ZoneManagerComponent).GetMethod("IsEn2OverviewFieldForUi",
    BindingFlags.Static|BindingFlags.NonPublic)!;
bool En2Overview(string field,string mode)=>(bool)en2Overview.Invoke(null,new object[]{field,mode})!;
foreach(var service in new[]{"Heating","Cooling"})
{
    var raw=Hf2Keys(service);
    Check(raw.Contains(service+"En2AuxiliaryConfiguration")&&raw.Contains(service+"En2RoomHeightByZone"),
        "HF2 "+service+" full frozen normative passport remains authored");
    Check(raw.Where(x=>x.StartsWith(service+"En2")&&En2Overview(x,"OFF"))
        .SequenceEqual(new[]{service+"En2Mode"}),"HF2 "+service+" OFF overview is one opt-in mode");
    var visible=raw.Where(x=>x.StartsWith(service+"En2")&&En2Overview(x,"PREPARE")).ToArray();
    Check(visible.Length==5&&visible.Contains(service+"En2AuthorityReference")
        &&visible.Contains(service+"En2Readiness")&&visible.Contains(service+"En2Method")
        &&visible.Contains(service+"En2DataBasis"),"HF2 "+service+" active normative overview is five fields");
    Check(!En2Overview(service+"En2HydraulicCategory","HOURLY_PERFORMANCE")
        &&!En2Overview(service+"En2AuxiliaryDeviceId","HEATING_MONTHLY"),
        "HF2 "+service+" equipment-specific and provenance technical fields remain collapsed");
}
var hf2Native=File.ReadAllText(Path.Combine(nativeFolder!.FullName,
    "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs"));
Check(hf2Native.Contains("_expandedEn2SourceFields",StringComparison.Ordinal)&&
    hf2Native.Contains("ZoneManagerComponent.IsEn2OverviewFieldForUi(key,en2Mode)",StringComparison.Ordinal),
    "HF2 native UI maintains an opt-in source-field expander");
Check(hf2Native.Contains("if(!string.IsNullOrWhiteSpace(_systemsSearchText))",StringComparison.Ordinal)
    &&hf2Native.Contains("var searching=!string.IsNullOrWhiteSpace(_systemsSearchText);",StringComparison.Ordinal),
    "HF2 full text search still exposes collapsed technical source settings");

// R7F1: values must not be replaced with explanatory captions when defaults are selected.
object BasicRow(ZoneManagerComponent owner,string service,string section,string key)=>
    ((System.Collections.IEnumerable)rowsMethod.Invoke(owner,new object[]{service,section})!).Cast<object>()
        .Single(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)! == key);
string Effective(object row)=>(string)row.GetType().GetProperty("Effective")!.GetValue(row)!;
string Origin(object row)=>(string)row.GetType().GetProperty("Status")!.GetValue(row)!;
Check(Effective(BasicRow(hf2Manager,"Heating","Emission","HeatingEmitterControl"))=="Proportional (P)","R7F1 shows effective default P control");
Check(Effective(BasicRow(hf2Manager,"Heating","Emission","HeatingEmitterConvective")).EndsWith("%"),"R7F1 shows numeric default convective fraction");
Check(Effective(BasicRow(hf2Manager,"Heating","Emission","HeatingEmitterActuator"))!="From emitter type","R7F1 shows actual default actuator");
Check(Effective(BasicRow(hf2Manager,"Heating","Generation","HeatingGeneratorEfficiency"))=="Pending nominal power / source","R7F1 unresolved boiler efficiency is not a fabricated number");
var boilerInfo=typeof(ZoneManagerComponent).GetMethod("SystemCalculationEffect",flags)!.Invoke(hf2Manager,new object[]{"Heating","HeatingGeneratorEfficiency"})!;
Check(boilerInfo.ToString()!.Contains("type/year/power unresolved"),"R7F1 retains full boiler diagnostic in Info");
Check(Effective(BasicRow(hf2Manager,"Heating","Distribution","HeatingFlowDesign")).EndsWith("°C"),"R7F1 resolved heating supply design temperature shown");
Check(Effective(BasicRow(hf2Manager,"Heating","Distribution","HeatingReturnDesign")).EndsWith("°C"),"R7F1 resolved heating return design temperature shown");
Check(Origin(BasicRow(hf2Manager,"Cooling","Emission","CoolingEmitterSubtype"))=="INACTIVE","R7F1 irrelevant default subtype inactive");
Check(Basic("Heating","HeatingEmitterPBand")&&Basic("Heating","HeatingEmitterIntegralMinutes")&&Basic("Heating","HeatingEmitterHysteresis"),"R7F1 relevant controller parameters in Basic");
Check(Basic("Cooling","CoolingEmitterPBand")&&Basic("Cooling","CoolingEmitterIntegralMinutes")&&Basic("Cooling","CoolingEmitterHysteresis"),"R7F1 symmetric cooling controller settings");
Check(Basic("Heating","R7DGen:HP01:AdvancedDelete"),"R7F1 generator removal visible in Basic");
Check(!Basic("Heating","R7CAdmission")&&!Basic("DHW","R7EPlant:AdvancedAdmission")&&!Basic("Heating","R7F2:Admission"),"R7F4 duplicate subsystem notices moved to Advanced; global scope remains in Basic");
r7cSet.Invoke(hf2Manager,new object?[]{json});
Check(Effective(BasicRow(hf2Manager,"Heating","Generation","R7DGen:HP01:Technology"))==GenerationPlantTableAuthoring.TechnologyLabel(p1.Technology),"R7F1 generator technology not replaced by source explanation");
var tank=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageTemplates.Create(IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageKind.HeatingBuffer,"TEST-STORAGE");
var storagePlant=new IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.PhysicalStoragePlant(new[]{tank},"R7F1 test");
typeof(ZoneManagerComponent).GetMethod("ApplyR7EStorage",flags)!.Invoke(hf2Manager,new object[]{storagePlant});
Check(Effective(BasicRow(hf2Manager,"Heating","Storage","R7ESto:TEST-STORAGE:Volume"))=="500 L","R7F1 template storage numeric volume visible");
Check(Effective(BasicRow(hf2Manager,"Heating","Storage","R7ESto:TEST-STORAGE:ChargeTarget"))=="45 °C","R7F1 template storage target visible");
Check(Effective(BasicRow(hf2Manager,"Heating","Storage","R7EPlant:Add"))=="Add storage…","R7F1 add storage concise action");
var researchPolicy=typeof(ZoneManagerComponent).GetMethod("IsResearchOnlySystemParameterForUi",BindingFlags.Static|BindingFlags.NonPublic)!;
bool ResearchOnly(string key)=>(bool)researchPolicy.Invoke(null,new object[]{key})!;
Check(ResearchOnly("R7DGen:HP01:HeatingCapacity")&&ResearchOnly("R7ESto:TEST-STORAGE:Volume")&&ResearchOnly("HeatingEmitterPower")&&ResearchOnly("CoolingSupplyControl"),"R7F1 research-only fields marked independently of override status");
Check(!ResearchOnly("HeatingGeneratorEfficiency")&&!ResearchOnly("HeatingFlowDesign"),"R7F1 source path controls not misclassified as research-only");
Check(hf2Native.Contains("const float sectionHeight=34f;")&&hf2Native.Contains("const float rowHeight=28f;"),"R7F1 compact layout dimensions");
Check(!hf2Native.Contains("rows=rows.Where(row=>row.Key is not (\"HeatingGeneratorMaxAvailable\""),"R7F1 accepted generator source inputs not hidden by research plant");
Check(!hf2Native.Contains("rows=rows.Where(row=>row.Key.StartsWith(\"R7E\",StringComparison.Ordinal)).ToList();"),"R7F1 accepted storage source inputs not hidden by research storage");

// R7F1B: the new temperature curve is an isolated authoring contract.
var curve = new TemperatureCurveAuthoring.Point[]{new(10,30),new(-5,38),new(-15,38)};
var curveJson = TemperatureCurveAuthoring.Save(curve,true);
var sortedCurve = TemperatureCurveAuthoring.Read(curveJson,true);
Check(sortedCurve.Select(x=>x.OutdoorCelsius).SequenceEqual(new double[]{-15,-5,10}),"R7F1B curve canonical sorting and JSON round trip");
Check(Math.Abs(TemperatureCurveAuthoring.Evaluate(curve,true,2.5)-34)<1e-12,"R7F1B linear interpolation");
Check(TemperatureCurveAuthoring.Evaluate(curve,true,-30)==38&&TemperatureCurveAuthoring.Evaluate(curve,true,30)==30,"R7F1B endpoint clamp");
bool RejectCurve(TemperatureCurveAuthoring.Point[] pts,bool heating){try{_=TemperatureCurveAuthoring.Save(pts,heating);return false;}catch(ArgumentException){return true;}}
Check(RejectCurve(new[]{new TemperatureCurveAuthoring.Point(0,30),new TemperatureCurveAuthoring.Point(0,35)},true),"R7F1B duplicate outdoor temperature rejected");
Check(RejectCurve(new[]{new TemperatureCurveAuthoring.Point(0,30)},true),"R7F1B incomplete table rejected");
Check(RejectCurve(new[]{new TemperatureCurveAuthoring.Point(0,30),new TemperatureCurveAuthoring.Point(10,double.NaN)},true),"R7F1B non-finite rejected");
Check(RejectCurve(new[]{new TemperatureCurveAuthoring.Point(0,30),new TemperatureCurveAuthoring.Point(10,121)},true),"R7F1B heating temperature bounds");
Check(RejectCurve(new[]{new TemperatureCurveAuthoring.Point(0,30),new TemperatureCurveAuthoring.Point(10,-21)},false),"R7F1B cooling temperature bounds");
Check(!TemperatureCurveAuthoring.TryNumber("NaN",out _)&&!TemperatureCurveAuthoring.TryNumber("Infinity",out _)&&TemperatureCurveAuthoring.TryNumber("38.5",out var number)&&number==38.5,"R7F1B finite numerical parser");
var f1bSetCurve=typeof(ZoneManagerComponent).GetMethod("SetSupplyCurve",flags)!;
var f1bReadCurve=typeof(ZoneManagerComponent).GetMethod("ActiveSupplyCurve",flags)!;
f1bSetCurve.Invoke(hf2Manager,new object[]{"Heating",curve});
Check(((TemperatureCurveAuthoring.Point[])f1bReadCurve.Invoke(hf2Manager,new object[]{"Heating"})!).SequenceEqual(sortedCurve),"R7F1B heating curve state round trip");
Check(Effective(BasicRow(hf2Manager,"Heating","Distribution","HeatingSupplyCurve")).StartsWith("3 points"),"R7F1B curve row summary");
Check(ResearchOnly("HeatingSupplyCurve")&&ResearchOnly("CoolingSupplyCurve"),"R7F1B no implicit Calculate admission");
Check(((TemperatureCurveAuthoring.Point[])f1bReadCurve.Invoke(hf2Manager,new object[]{"Cooling"})!).Length==0,"R7F1B heating and cooling states independent");
f1bSetCurve.Invoke(hf2Manager,new object[]{"Heating",Array.Empty<TemperatureCurveAuthoring.Point>()});
Check(((TemperatureCurveAuthoring.Point[])f1bReadCurve.Invoke(hf2Manager,new object[]{"Heating"})!).Length==0,"R7F1B explicit curve reset");
Check(Effective(BasicRow(hf2Manager,"Heating","Generation","HeatingBoilerSourceMetadata")).Contains("Auto Pn"),"R7F1B boiler Pn source is auto sizing, not max output");
Check(Basic("Heating","HeatingSupplyCurve")&&Basic("Cooling","CoolingSupplyCurve"),"R7F1B curve visible in Basic mode when applicable");
bool MissingCurveFieldRejected(){try{_=TemperatureCurveAuthoring.Read("[{\"SupplyCelsius\":30},{\"OutdoorCelsius\":10,\"SupplyCelsius\":35}]",true);return false;}catch(System.Text.Json.JsonException){return true;}}
Check(MissingCurveFieldRejected(),"R7F1B persisted point with absent outdoor temperature rejected");
var sourceClass = new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorClassification(IVANCALC.Eaw.Normative.At2025.H5056_1.H5056GeneratorKind.CondensingBoiler,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.NaturalGas,"TEST","2020",20){ConstructionYear=2020,Section18BoilerFamily=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18BoilerFamily.Condensing};
Check(TemperatureCurveAuthoring.ResolveDeclaredBoiler(sourceClass) is { } resolvedBoiler && double.IsFinite(resolvedBoiler.EfficiencyAtFullLoad),"R7F1B actual declared Pn resolves §18 table");
Check(TemperatureCurveAuthoring.ResolveDeclaredBoiler(sourceClass with {AutomaticNominalPower=true}) is null,"R7F1B automatic nominal rating is not treated as declared");
Check(TemperatureCurveAuthoring.ResolveDeclaredBoiler(sourceClass with {ConstructionYear=null}) is null,"R7F1B missing year not filled by assumption");
Check(TemperatureCurveAuthoring.HistoricalInsulation(IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PipeInsulationRatio.EqualDiameterPre2025)&&!TemperatureCurveAuthoring.HistoricalInsulation(IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PipeInsulationRatio.ThreeThirds),"R7F1B historical insulation separate from current rows");
var f1bNumeric=typeof(ZoneManagerComponent).GetMethod("SetEmitterNumeric",flags)!;
f1bNumeric.Invoke(hf2Manager,new object?[]{"HeatingEmitterExponent",1.234567891});
Check((double?)typeof(ZoneManagerComponent).GetMethod("AuthoredNumericForEditor",flags)!.Invoke(hf2Manager,new object[]{"HeatingEmitterExponent"})==1.234567891,"R7F1B unrounded authored number retained for re-editing");
// R7F2: separate authoring registry and existing zone owner contract.
var f2=new ZoneManagerComponent();
EawZoneAssignmentPlan SolveF2(){var da=new GH_TestDataAccess().WithInput(0,model);f2.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
var baselineF2=SolveF2();
void F2Call(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(f2,args);
F2Call("SetMode","Systems");F2Call("ActivateSet","Default");
F2Call("SetSystemService","Heating","GAS_CONDENSING_BOILER");F2Call("SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");
var cleanF2=SolveF2();
var defId=(string)typeof(ZoneManagerComponent).GetProperty("ActiveSystemStableId",flags)!.GetValue(f2)!;
var floorCircuit=new MultiEmitterAuthoring.Circuit("H1","Floor loop","Heating",35,25,new[]{new TemperatureCurveAuthoring.Point(-5,38),new TemperatureCurveAuthoring.Point(0,35)});
var radCircuit=new MultiEmitterAuthoring.Circuit("H2","Radiator loop","Heating",60,40);
var ceilCircuit=new MultiEmitterAuthoring.Circuit("C1","Ceiling loop","Cooling",17,22);
var fanCircuit=new MultiEmitterAuthoring.Circuit("C2","Fan-coil loop","Cooling",6,12);
var floor=MultiEmitterAuthoring.NewTerminal(defId,"Heating","FLOOR_HEATING") with {CircuitId="H1",RatedWattsPerZone=3000,RefSupply=35,RefReturn=25,RefRoom=20,ConvectiveFraction=.3,Hysteresis=.3};
var rad=MultiEmitterAuthoring.NewTerminal(defId,"Heating","RADIATOR") with {CircuitId="H2",RatedWattsPerZone=1000,RefSupply=75,RefReturn=55,RefRoom=20,Exponent=1.3,ConvectiveFraction=.7,Hysteresis=.5,SetpointMode="ENABLE_THRESHOLD",Target=18};
var ceil=MultiEmitterAuthoring.NewTerminal(defId,"Cooling","COOLING_CEILING") with {CircuitId="C1",RatedWattsPerZone=1500,RefSupply=17,RefReturn=22,RefRoom=26,ConvectiveFraction=.2,Hysteresis=.3};
var fan=MultiEmitterAuthoring.NewTerminal(defId,"Cooling","FAN_COIL") with {CircuitId="C2",RatedWattsPerZone=2000,RefSupply=6,RefReturn=12,RefRoom=26,ConvectiveFraction=.9,Hysteresis=.4};
var graphF2=new MultiEmitterAuthoring.Graph([floorCircuit,radCircuit,ceilCircuit,fanCircuit],[floor,rad,ceil,fan]);
var jsonF2=MultiEmitterAuthoring.Save(graphF2,[defId]);
Check(MultiEmitterAuthoring.Save(MultiEmitterAuthoring.Read(jsonF2,[defId]))==jsonF2,"R7F2 deterministic graph JSON roundtrip");
Check(MultiEmitterAuthoring.Read("").Terminals.Length==0,"R7F2 old GH missing state maps to empty optional graph");
bool RejectF2(Action a){try{a();return false;}catch(ArgumentException){return true;}catch(System.Text.Json.JsonException){return true;}}
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {CircuitId="C1"})),"R7F2 cross-service connection rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {CircuitId="missing"})),"R7F2 dangling circuit rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.RemoveCircuit(graphF2,"H1")),"R7F2 connected circuit removal rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,floorCircuit with {Return=40})),"R7F2 invalid heating supply-return rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,ceilCircuit with {Return=10})),"R7F2 invalid cooling supply-return rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {RatedWattsPerZone=double.NaN})),"R7F2 non-finite power rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {RefRoom=60})),"R7F2 incompatible rated room temperatures rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {Target=null})),"R7F2 custom threshold must be declared");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,rad with {Algorithm="PI"})),"R7F2 stale inactive controller parameter rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Validate(graphF2 with {Terminals=[floor,floor]})),"R7F2 duplicate identity rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Validate(graphF2,["unknown"])),"R7F2 unknown set rejected");
Check(RejectF2(()=>MultiEmitterAuthoring.Read("{\"Circuits\":[{\"Id\":\"H1\",\"Name\":\"x\",\"Service\":\"Heating\",\"Return\":25}],\"Terminals\":[]}")),"R7F2 missing required saved temperature rejected");
Check(MultiEmitterAuthoring.RadiantCooling(ceil)&&ceil.DewPointProtection&&!fan.DewPointProtection,"R7F2 radiant cooling protection declaration only on applicable equipment");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,fan with {DewPointProtection=true})),"R7F2 incompatible cooling protection rejected");
var direct=MultiEmitterAuthoring.NewTerminal(defId,"Heating","DIRECT_ELECTRIC");
Check(RejectF2(()=>MultiEmitterAuthoring.Put(graphF2,direct with {CircuitId="H1"})),"R7F2 direct electric cannot bind water circuit");
var projectionF2=MultiEmitterAuthoring.Resolve(graphF2,model.Zones.SelectMany(z=>new[]{new MultiEmitterAuthoring.ZoneOwner(z.ZoneId,"Heating",defId),new MultiEmitterAuthoring.ZoneOwner(z.ZoneId,"Cooling",defId)}));
Check(projectionF2.Instances.Length==12&&projectionF2.Issues.Length==0,"R7F2 four terminal definitions expand over three zones, no circuit duplication");
Check(projectionF2.Instances.Select(x=>x.Id).Distinct().Count()==12,"R7F2 instance identity unique per zone");
Check(projectionF2.Instances.Where(x=>x.Definition.Id==rad.Id).All(x=>x.Definition.RefSupply==75&&x.Definition.Target==18&&x.Definition.SetpointMode=="ENABLE_THRESHOLD"),"R7F2 reference rating independent of circuit and zone setpoint");
Check(MultiEmitterAuthoring.Resolve(graphF2 with {Terminals=[direct]},[new("Z01","Heating",defId)]).Issues.Any(x=>x.Contains("rated watts")),"R7F2 incomplete draft visible, not an invented rating");
F2Call("ApplyR7F2Graph",graphF2);
var appliedF2=SolveF2();
Check(appliedF2.MultiEmitterGraph is not null&&appliedF2.MultiEmitterProjection?.Instances.Length==12,"R7F2 Zone Manager output contains separate projected authoring",appliedF2.MultiEmitterProjection is null?"missing projection":string.Join(";",appliedF2.MultiEmitterProjection.Issues));
Check(appliedF2.ValueFingerprint==cleanF2.ValueFingerprint&&appliedF2.Systems?.ValueFingerprint==cleanF2.Systems?.ValueFingerprint,"R7F2 existing calculation source fingerprint preserved");
Check(!string.IsNullOrEmpty(appliedF2.MultiEmitterFingerprint),"R7F2 independent authoring fingerprint");
Check(Effective(BasicRow(f2,"Heating","Emission","R7F2:Terminal:"+rad.Id+":Circuit"))=="Radiator loop","R7F2 row displays circuit name not free text ID");
Check(Effective(BasicRow(f2,"Heating","Emission","R7F2:Terminal:"+rad.Id+":Setpoint")).Contains("18"),"R7F2 threshold visible independently per terminal");
Check(Effective(BasicRow(f2,"Heating","Distribution","R7F2:Circuit:H1:Curve"))=="2 points","R7F2 independent custom curve row");
Check(Basic("Heating","R7F2:TerminalAdd")&&Basic("Cooling","R7F2:CircuitAdd")&&ResearchOnly("R7F2:TerminalAdd"),"R7F2 Basic visibility and non-admission policy");
F2Call("AddSet","Peak group");F2Call("SetSystemService","Heating","GAS_CONDENSING_BOILER");F2Call("SetSystemPriority",10);F2Call("TogglePicked","Z01");
var customId=(string)typeof(ZoneManagerComponent).GetProperty("ActiveSystemStableId",flags)!.GetValue(f2)!;
var custom=rad with {Id="CUSTOM-EM",SetId=customId};graphF2=MultiEmitterAuthoring.Put(graphF2,custom);F2Call("ApplyR7F2Graph",graphF2);
var customPlan=SolveF2();
Check(customPlan.MultiEmitterProjection?.Instances.Count(x=>x.ZoneId=="Z01"&&x.Definition.Service=="Heating")==1&&customPlan.MultiEmitterProjection.Instances.Any(x=>x.ZoneId=="Z01"&&x.Definition.Id==custom.Id),"R7F2 per-service System Set priority assigns custom zone independently",customPlan.MultiEmitterProjection is null?"missing":string.Join(";",customPlan.MultiEmitterProjection.Issues));
Check(customPlan.MultiEmitterProjection?.Instances.Count(x=>x.ZoneId=="Z01"&&x.Definition.Service=="Cooling")==2,"R7F2 heating override retains Default cooling");
F2Call("AddSet","Equal-priority set");F2Call("SetSystemService","Heating","GAS_CONDENSING_BOILER");F2Call("SetSystemPriority",10);F2Call("TogglePicked","Z01");
var tieF2=SolveF2();
Check(tieF2.MultiEmitterProjection?.Issues.Any(x=>x.Contains("equal-priority")&&x.Contains("Z01"))==true&&tieF2.MultiEmitterProjection.Instances.All(x=>!(x.ZoneId=="Z01"&&x.Definition.Service=="Heating")),"R7F2 equal-priority identical preset with different physical terminal ownership withheld");
F2Call("DeleteActiveSet");F2Call("ActivateSet","Peak group");
F2Call("RenameActiveSet","Renamed peak");var renamed=SolveF2();
Check(renamed.MultiEmitterProjection?.Instances.Any(x=>x.Definition.Id==custom.Id)==true,"R7F2 rename preserves stable emitter owner");
F2Call("DeleteActiveSet");var deletedF2=SolveF2();
Check(deletedF2.MultiEmitterGraph?.Terminals.Length==4&&deletedF2.MultiEmitterGraph.Circuits.Length==4,"R7F2 set deletion retires its terminal definitions but retains shared circuits");
Check(deletedF2.MultiEmitterProjection?.Instances.Length==12,"R7F2 default projection restored after custom set removal");
// R7F3: component-wide ownership projection and explicit accepted-only admission.
var gateF3=deletedF2.EquipmentAdmissionSnapshot!;
Check(gateF3.HasDraft&&!gateF3.CanUseAcceptedCalculation,"R7F3 complete authoring still held");
Check(gateF3.ActiveDraftItems.Any(x=>x.Contains("Draft circuit")&&x.Contains("H1")),"HF5 hold reasons identify the circuit that causes admission");
Check(gateF3.DraftExplanation(1).Contains("more"),"HF5 long diagnostic is bounded and reports omitted items");
Check(gateF3.Equipment.Length==8&&gateF3.Equipment.Count(x=>x.Kind=="Draft circuit")==4,"R7F3 no circuit multiplication in ownership projection");
Check(cleanF2.EquipmentAdmissionSnapshot?.CanUseAcceptedCalculation==true,"R7F3 legacy basic project remains admitted");
bool HeldF3(EawZoneAssignmentPlan p){try{EquipmentAdmission.RequireAcceptedCalculation(p);return false;}catch(InvalidOperationException e){return e.Message.Contains("EAW-R7F3-ADMISSION");}}
Check(HeldF3(deletedF2),"R7F3 gate holds draft");
Check(HeldF3(deletedF2 with {EquipmentAdmissionSnapshot=null}),"R7F3 old R7F2 draft plan cannot bypass admission");
Check(!HeldF3(cleanF2),"R7F3 standard accepted source continues");
var epbGate=typeof(EpbModelComponent).GetMethod("RequireCalculationReadyPlan",BindingFlags.NonPublic|BindingFlags.Static,null,new[]{typeof(object),typeof(IVANCALC.BuildingCreator.Core.BuildingModelSnapshot)},null)!;
bool EpbHeld(EawZoneAssignmentPlan p){try{epbGate.Invoke(null,new object[]{p,model});return false;}catch(System.Reflection.TargetInvocationException e){return e.InnerException?.Message.Contains("EAW-R7F3-ADMISSION")==true;}}
Check(EpbHeld(deletedF2),"R7F3 actual EPB Model admission boundary holds draft");
F2Call("SelectR7F3AcceptedOnly",true);var acceptedF3=SolveF2();
Check(acceptedF3.EquipmentAdmissionSnapshot?.AcceptedOnlyAcknowledged==true&&!HeldF3(acceptedF3)&&!EpbHeld(acceptedF3),"R7F3 explicit accepted-only scope admits existing source");
Check(acceptedF3.ValueFingerprint==deletedF2.ValueFingerprint&&acceptedF3.Systems?.ValueFingerprint==deletedF2.Systems?.ValueFingerprint,"R7F3 accepted-only scope preserves numerical source fingerprint");
F2Call("ApplyR7F2Graph",MultiEmitterAuthoring.Put(acceptedF3.MultiEmitterGraph!,floor with {RatedWattsPerZone=3500}));
Check(HeldF3(SolveF2()),"R7F3 changed draft requires fresh acknowledgement");
F2Call("ActivateSet","Default");
var linkedPlant=plant with {Generators=plant.Generators.Select(g=>g.Id=="HP01"?g with {HeatingCircuitId="H1",CoolingCircuitId="C2"}:g).ToArray()};
F2Call("ApplyR7DPlant",linkedPlant);
var linkedTank=tank with {ChargingGeneratorIds=["HP01"],DischargeCircuitIds=["H1"]};
F2Call("ApplyR7EStorage",storagePlant with {Units=[linkedTank]});
var combinedF3=SolveF2();
Check(combinedF3.EquipmentAdmissionSnapshot!.Equipment.Any(x=>x.Id=="HP01"&&x.Kind=="Generator")&&combinedF3.EquipmentAdmissionSnapshot.Equipment.Any(x=>x.Id==tank.Id&&x.Kind=="Storage"),"R7F3 generator and storage owners included in same projection");
Check(!combinedF3.EquipmentAdmissionSnapshot.Issues.Any(x=>x.Contains("link to H1")||x.Contains("link to C2")||x.Contains("link to HP01")),"R7F3 compatible cross-registry links resolved");
var badLink=EquipmentAdmission.Inspect(graphF2,projectionF2,[new(defId,linkedPlant with {Generators=linkedPlant.Generators.Select(g=>g.Id=="HP01"?g with {HeatingCircuitId="C2"}:g).ToArray()})],storagePlant,[],[],"accepted");
Check(badLink.Issues.Any(x=>x.Contains("HP01")&&x.Contains("C2")),"R7F3 cross-service generator connection reported");
var duplicates=EquipmentAdmission.Inspect(graphF2,projectionF2,[new(defId,plant),new("other",plant)],null,[],[],"accepted");
Check(duplicates.Issues.Any(x=>x.Contains("HP01")&&x.Contains("multiple owners")),"R7F3 identical generator IDs across sets remain ambiguous");
bool RejectedF3(Action action){try{action();return false;}catch(System.Reflection.TargetInvocationException e){return e.InnerException is ArgumentException or InvalidOperationException;}}
Check(RejectedF3(()=>F2Call("SetR7CPlantJson",string.Empty)),"R7F3 clearing plant cannot orphan linked storage");
var noFloor=combinedF3.MultiEmitterGraph! with {Terminals=combinedF3.MultiEmitterGraph!.Terminals.Where(t=>t.CircuitId!="H1").ToArray()};
Check(RejectedF3(()=>F2Call("ApplyR7F2Graph",MultiEmitterAuthoring.RemoveCircuit(noFloor,"H1"))),"R7F3 circuit cannot be removed while generator or storage references it");
var choicesF3=(IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageConnectionChoice>)typeof(ZoneManagerComponent).GetMethod("R7F3CircuitChoices",flags)!.Invoke(f2,new object[]{1})!;
Check(choicesF3.Any(x=>x.Id=="H1")&&!choicesF3.Any(x=>x.Id=="C2"),"R7F3 typed circuit picker includes shared draft circuit and excludes opposite service");
F2Call("AddSet","Duplicate generator set");
Check(RejectedF3(()=>F2Call("ApplyR7DPlant",linkedPlant)),"R7F3 duplicate generator ownership edit transaction rejected");
F2Call("DeleteActiveSet");
var onlyCurve=EquipmentAdmission.Inspect(MultiEmitterAuthoring.Graph.Empty,new([],[]),[],null,[new(defId,"Heating",curve)],[],"accepted");
Check(onlyCurve.HasDraft&&!onlyCurve.CanUseAcceptedCalculation,"R7F3 standalone curve cannot be silently ignored");
var onlyStorage=EquipmentAdmission.Inspect(MultiEmitterAuthoring.Graph.Empty,new([],[]),[],storagePlant,[],[],"accepted");
Check(onlyStorage.HasDraft&&!onlyStorage.CanUseAcceptedCalculation,"R7F3 standalone storage cannot be silently ignored");
var onlyGen=EquipmentAdmission.Inspect(MultiEmitterAuthoring.Graph.Empty,new([],[]),[new(defId,plant)],null,[],[],"accepted");
Check(onlyGen.HasDraft&&!onlyGen.CanUseAcceptedCalculation,"R7F3 standalone plant cannot be silently ignored");
Check(combinedF3.EquipmentAdmissionSnapshot!.Plants.Length==1&&combinedF3.EquipmentAdmissionSnapshot.Storage?.Units.Single().Id==tank.Id,"R7F3 complete draft plant and storage definitions available in non-numerical handoff");
Check(combinedF3.EquipmentAdmissionSnapshot!.Connections.Any(c=>c.OwnerId=="HP01"&&c.TargetId=="H1"&&c.Resolved)&&combinedF3.EquipmentAdmissionSnapshot.Connections.Any(c=>c.OwnerId==tank.Id&&c.TargetId=="HP01"&&c.Resolved),"R7F3 typed cross-registry reference evidence");
Check(badLink.Connections.Any(c=>c.OwnerId=="HP01"&&c.TargetId=="C2"&&!c.Resolved),"R7F3 unresolved reference retained for repair");
var scalarF3=new ZoneManagerComponent();
EawZoneAssignmentPlan SolveScalar(){var da=new GH_TestDataAccess().WithInput(0,model);scalarF3.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
var scalarBaseline=SolveScalar();
Check(!scalarBaseline.EquipmentAdmissionSnapshot!.HasDraft,"R7F3 defaults do not create draft hold");
void ScalarCall(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(scalarF3,args);
ScalarCall("SetMode","Systems");ScalarCall("ActivateSet","Default");
ScalarCall("SetEmitterNumeric","HeatingEmitterExponent",1.35d);
var scalarChanged=SolveScalar();
Check(scalarChanged.EquipmentAdmissionSnapshot!.UnexecutedSettings.Any(s=>s.Key=="HeatingEmitterExponent")&&HeldF3(scalarChanged),"R7F3 explicit R7A field creates hold without equipment graph");
Check(scalarChanged.EquipmentAdmissionSnapshot!.ActiveDraftItems.Any(x=>x.Contains("HeatingEmitterExponent")),"HF5 scalar admission cause lists exact edited key");
try { EquipmentAdmission.RequireAcceptedCalculation(scalarChanged);Check(false,"HF5 exception includes concrete cause"); }
catch(InvalidOperationException e) {Check(e.Message.Contains("HeatingEmitterExponent")&&e.Message.Contains("EAW-R7F3-ADMISSION"),"HF5 exception includes concrete cause");}
Check(scalarChanged.ValueFingerprint==scalarBaseline.ValueFingerprint,"R7F3 scalar draft change preserves accepted fingerprint");
ScalarCall("SelectR7F3AcceptedOnly",true);
Check(!HeldF3(SolveScalar()),"R7F3 scalar-only draft exclusion acknowledged");
ScalarCall("SetEmitterNumeric","HeatingEmitterExponent",1.4d);
Check(HeldF3(SolveScalar()),"R7F3 scalar edit invalidates prior scope acknowledgement");
// HF4: power of an inactive cooling service remains authored but must not
// create an active admission fingerprint. Enabling cooling restores the hold.
ScalarCall("SetEmitterPower","Cooling",0.1d,"W");
var coolingDraft=SolveScalar();
Check(coolingDraft.EquipmentAdmissionSnapshot!.UnexecutedSettings.Any(x=>x.Key=="CoolingEmitterPower"),"HF4 enabled cooling rated power remains draft");
ScalarCall("SetSystemService","Cooling","NOT_INSTALLED");
var disabledCooling=SolveScalar();
Check(disabledCooling.EquipmentAdmissionSnapshot!.UnexecutedSettings.All(x=>!x.Key.StartsWith("Cooling",StringComparison.Ordinal)),"HF4 inactive cooling excludes scalar draft from admission");
ScalarCall("SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");
Check(SolveScalar().EquipmentAdmissionSnapshot!.UnexecutedSettings.Any(x=>x.Key=="CoolingEmitterPower"),"HF4 enabling cooling restores retained equipment draft");
// R7F3B: existing canonical typed core graph, never the accepted calculation graph.
var canonical=combinedF3.EquipmentAdmissionSnapshot!.CanonicalDraft!;
Check(canonical.Model is not null && !canonical.CalculationAdmitted,"R7F3B separate canonical draft graph, never admitted");
Check(canonical.Model?.Emissions.Count==12 && canonical.Model.Circuits.Count==4 && canonical.Model.ZoneEmissionAssignments.Count==12,"R7F3B one terminal per zone, four shared circuits");
Check(canonical.Model?.GeneratorUnits.Count==2 && canonical.Model.StorageUnits.Count==1,"R7F3B generator and tank not multiplied by zones");
Check(canonical.Model is not null && IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemValidator.Validate(canonical.Model).IsValid,"R7F3B canonical core structural validator");
Check(canonical.GeneratorSources.Single(x=>x.Id=="HP01").ReachableHeatingZones.Length==3&&canonical.GeneratorSources.Single(x=>x.Id=="HP01").ReachableCoolingZones.Length==3,"R7F3B reachability per service; three unique zones");
Check(canonical.Model!.ZoneEmissionAssignments.All(x=>x.LoadFraction is null&&x.Priority is null),"R7F3B no invented terminal dispatch allocation");
Check(duplicates.CanonicalDraft?.Model is null,"R7F3B duplicate owner withholds canonical graph");
Check(badLink.CanonicalDraft!.BoundaryOrUnmappedLinks.Any(x=>x.OwnerId=="HP01"&&x.TargetId=="C2"),"R7F3B invalid edge retained, not converted into canonical connection");
var installed=new GeneratorInstalledBoilerSource("Gaseous","Condensing",2020,50,null,"Test nameplate B50");
var boiler=new PhysicalGenerator("B50",GeneratorTechnology.Boiler,GeneratorService.Heating|GeneratorService.Dhw,
    new GeneratorPerformance(GeneratorPerformanceMethod.Constant,42,0.92,null,GeneratorEnergyBoundary.FuelLowerHeatingValue,"Independent operating point"),null)
    { InstalledBoilerSource=installed,HeatingCircuitId="H1" };
var boilerPlant=plant with {Generators=[boiler]};
var metadataSaved=GenerationPlantValidator.ReadAndValidate(GenerationPlantValidator.ToJson(boilerPlant)).Generators.Single();
Check(metadataSaved.InstalledBoilerSource==installed&&metadataSaved.HeatingPerformance?.ConstantCapacityKw==42,"R7F3B nameplate roundtrip independent of available capacity");
var expectedEta=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18BoilerDefaultCatalog.Resolve(new(IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18FuelClass.Gaseous,IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18BoilerFamily.Condensing,2020,50));
Check(CanonicalDraftReconciliation.ResolveBoiler(boiler)==expectedEta,"R7F3B source-exact Section 18 selector at installed 50 kW");
Check(CanonicalDraftReconciliation.ResolveBoiler(boiler with {InstalledBoilerSource=null}) is null,"R7F3B missing metadata never invents normative efficiency");
Check(RejectF2(()=>CanonicalDraftReconciliation.ResolveBoiler(boiler with {InstalledBoilerSource=installed with {NominalPowerKilowatts=0}})),"R7F3B invalid nominal power rejected");
Check(RejectF2(()=>CanonicalDraftReconciliation.ResolveBoiler(boiler with {InstalledBoilerSource=installed with {FuelClass="invented"}})),"R7F3B invalid fuel rejected");
Check(RejectF2(()=>CanonicalDraftReconciliation.ResolveBoiler(boiler with {InstalledBoilerSource=installed with {Evidence=""}})),"R7F3B missing installed source evidence rejected");
var boilerDraft=EquipmentAdmission.Inspect(graphF2,projectionF2,[new(defId,boilerPlant)],null,[],[],"accepted");
var sourceB=boilerDraft.CanonicalDraft!.GeneratorSources.Single();
Check(sourceB.Installed?.NominalPowerKilowatts==50&&sourceB.ReachableHeatingZones.Length==3&&boilerDraft.CanonicalDraft.Model!.GeneratorUnits.Count==1,"R7F3B one installed 50 kW boiler for three zones, not 150 kW");
Check(boilerDraft.CanonicalDraft.Model!.GeneratorUnits.Single().Capabilities.All(c=>c.NominalOutputKilowatts is null),"R7F3B no duplicated nameplate onto each service capability");
Check(!sourceB.HasDhwStoragePath&&sourceB.ReachableCoolingZones.Length==0&&sourceB.Section18==expectedEta,"R7F3B no invented DHW zone allocation or cooling service");
var acceptedBoundary=EquipmentAdmission.Inspect(MultiEmitterAuthoring.Graph.Empty,new([],[]),[new(defId,boilerPlant)],null,[],[new("H1","Accepted circuit","Accepted source",1)],"accepted");
Check(acceptedBoundary.CanonicalDraft!.Model!.Circuits.Count==0&&acceptedBoundary.CanonicalDraft.BoundaryOrUnmappedLinks.Any(l=>l.TargetId=="H1"&&l.Resolved),"R7F3B accepted boundary retained without cloning legacy circuit");
Check(acceptedBoundary.CanonicalDraft.GeneratorSources.Single().ReachableHeatingZones.Length==0,"R7F3B accepted boundary never fabricates served zones");
var disabledDraft=EquipmentAdmission.Inspect(graphF2,projectionF2,[new(defId,boilerPlant with {Generators=[boiler with {Enabled=false}]})],null,[],[],"accepted");
Check(disabledDraft.CanonicalDraft!.GeneratorSources.Single().ReachableHeatingZones.Length==0,"R7F3B disabled generator does not claim operational reachability");
var changedBoiler=EquipmentAdmission.Inspect(graphF2,projectionF2,[new(defId,boilerPlant with {Generators=[boiler with {InstalledBoilerSource=installed with {ConstructionYear=2010}}]})],null,[],[],"accepted",boilerDraft.Fingerprint);
Check(!changedBoiler.CanUseAcceptedCalculation&&changedBoiler.Fingerprint!=boilerDraft.Fingerprint,"R7F3B metadata change revokes explicit accepted-only approval");
Check(canonical.Fingerprint==CanonicalDraftReconciliation.Reconcile(combinedF3.MultiEmitterGraph!,combinedF3.MultiEmitterProjection!,combinedF3.EquipmentAdmissionSnapshot!).Fingerprint,"R7F3B deterministic canonical draft fingerprint");
Check(cleanF2.EquipmentAdmissionSnapshot!.CanonicalDraft is null,"R7F3B ordinary accepted source does not acquire draft model");
// Exercise the actual editor transaction and row projection, not only the pure helpers.
F2Call("ActivateSet","Default");
var withBoiler=linkedPlant with {Generators=linkedPlant.Generators.Append(boiler).ToArray()};
F2Call("ApplyR7DPlant",withBoiler);
var editedB=SolveF2();
Check(editedB.EquipmentAdmissionSnapshot!.CanonicalDraft!.GeneratorSources.Single(x=>x.Id=="B50").Section18==expectedEta,"R7F3B editor handoff resolves installed boiler on actual Zone Manager solve");
var genRows=((System.Collections.IEnumerable)rowsMethod.Invoke(f2,new object[]{"Heating","Generation"})!).Cast<object>().ToArray();
var installedRow=genRows.Single(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)! =="R7DGen:B50:InstalledBoiler");
var etaRow=genRows.Single(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)! =="R7DGen:B50:Section18Reference");
Check(installedRow.ToString()!.Contains("50 kW")&&installedRow.ToString()!.Contains("2020"),"R7F3B editor shows installed boiler metadata");
Check(etaRow.ToString()!.Contains("T65-GAS-COND-2015+")&&!etaRow.ToString()!.Contains("Pending source"),"R7F3B editor displays resolved normative reference with source row");
var invalidEdited=withBoiler with {Generators=withBoiler.Generators.Select(g=>g.Id=="B50"?g with {InstalledBoilerSource=installed with {BoilerFamily="WoodChipAutomatic"}}:g).ToArray()};
Check(RejectedF3(()=>F2Call("ApplyR7DPlant",invalidEdited)),"R7F3B invalid family/fuel combination rejected at editor commit");
Check(SolveF2().EquipmentAdmissionSnapshot!.CanonicalDraft!.Fingerprint==editedB.EquipmentAdmissionSnapshot!.CanonicalDraft!.Fingerprint,"R7F3B rejected source edit preserves previous snapshot");
Check(editedB.ValueFingerprint==combinedF3.ValueFingerprint && EpbHeld(editedB),"R7F3B installed metadata does not change accepted source and remains held");
F2Call("SelectR7F3AcceptedOnly",true);var explicitB=SolveF2();
Check(!EpbHeld(explicitB)&&explicitB.ValueFingerprint==combinedF3.ValueFingerprint,"R7F3B explicit accepted-only retains old numerical input, not boiler allocation");
// R7F4: admission is a component-wide scope, not a generation parameter.
object[] F4Rows(ZoneManagerComponent owner,string workspace,string section)=>((System.Collections.IEnumerable)rowsMethod.Invoke(owner,new object[]{workspace,section})!).Cast<object>().ToArray();
string F4Key(object row)=>(string)row.GetType().GetProperty("Key")!.GetValue(row)!;
foreach(var workspace in new[]{"Heating","Cooling","DHW","Ventilation","Lighting"})
{
    var scopeRows=F4Rows(f2,workspace,"Calculation scope");
    Check(scopeRows.Length==1&&scopeRows.Any(r=>F4Key(r)=="R7F3:Admission"&&Effective(r).Contains("draft excluded")),"R7F4 scope row available in "+workspace);
    Check(Basic(workspace,"R7F3:Admission","OVERRIDE"),"R7F4 scope survives basic filtering in "+workspace);
    Check(F4Rows(f2,workspace,"Generation").All(r=>F4Key(r)!="R7F3:Admission"),"R7F4 no duplicate generation scope in "+workspace);
}
Check(Effective(F4Rows(scalarF3,"Heating","Calculation scope").Single(r=>F4Key(r)=="R7F3:Admission")).StartsWith("HOLD"),"R7F4 scope displays unresolved hold");
ScalarCall("SetEmitterNumeric","HeatingEmitterExponent",1.35d);
Check(HeldF3(SolveScalar()),"R7F4 restored old draft does not revive stale acknowledgement");
ScalarCall("SelectR7F3AcceptedOnly",true);
Check(!HeldF3(SolveScalar()),"R7F4 restored draft explicitly acknowledged again");
var f4Clean=new ZoneManagerComponent(); f4Clean.TestSolve(new GH_TestDataAccess().WithInput(0,model));
Check(F4Rows(f4Clean,"Heating","Calculation scope").Length==0,"R7G R3 clean source has no duplicate hourly calculation-policy selector");
// R7F4: service deactivation must not make the retained draft impossible to remove.
F2Call("SetSystemService","Heating","NOT_INSTALLED");var inactiveF4=SolveF2();
Check(EpbHeld(inactiveF4),"R7F4 installed-service change revokes previous approval");
var inactiveEmission=F4Rows(f2,"Heating","Emission");
Check(inactiveEmission.Any(r=>F4Key(r).StartsWith("R7F2:Terminal:")&&F4Key(r).EndsWith(":Delete")&&Origin(r)!="INACTIVE"),"R7F4 existing terminal removal remains editable on inactive service");
Check(Origin(inactiveEmission.Single(r=>F4Key(r)=="R7F2:TerminalAdd"))=="INACTIVE","R7F4 inactive service cannot add terminal in Basic");
var inactiveDistribution=F4Rows(f2,"Heating","Distribution");
Check(inactiveDistribution.Any(r=>F4Key(r)=="R7F2:Circuit:H1:Delete"&&Origin(r)!="INACTIVE"),"R7F4 existing circuit removal remains editable on inactive service");
Check(Origin(inactiveDistribution.Single(r=>F4Key(r)=="R7F2:CircuitAdd"))=="INACTIVE","R7F4 inactive service cannot add circuit in Basic");
F2Call("DeactivateActiveSet");var noSelectionF4=SolveF2();
Check(F4Rows(f2,"Heating","Calculation scope").Length==1&&EpbHeld(noSelectionF4),"HF4 draft hold remains after returning to Default System Set");
// R7G R3: one always-active capacity model, no ideal/actual UI switch.
var r7gEditor=new ZoneManagerComponent();
void R7GCall(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(r7gEditor,args);
EawZoneAssignmentPlan SolveR7G(){var d=new GH_TestDataAccess().WithInput(0,model);r7gEditor.TestSolve(d);return (EawZoneAssignmentPlan)d.Data[0]!;}
var r7gInitial=SolveR7G();
Check(r7gInitial.ZoneHvacLimits.Count==model.Zones.Count,"R7G R3 unified capacities freeze every zone by default");
R7GCall("SetMode","Systems");R7GCall("ActivateSet","Default");
R7GCall("SetSystemService","Heating","DIRECT_ELECTRIC");
R7GCall("SetSystemService","Cooling","AIR_COOLED_ROOM_COMPRESSION");
var r7gUnspecified=SolveR7G();
Check(r7gUnspecified.ZoneHvacLimits.Values.All(v=>v.HeatingInstalled==true && v.CoolingInstalled==true &&
    v.HeatingEmitterCapWatts is null && v.CoolingEmitterCapWatts is null),
    "R7G R3 installed services can retain unspecified capacity without a draft HOLD");
var r7gSetting=typeof(ZoneManagerComponent).GetMethod("SetEmitterPower",flags);
Check(r7gSetting is not null,"R7G R3 keeps one rated-emitter power field per service");
if(r7gSetting is not null)
{
    var r7gArgs=r7gSetting.GetParameters();
    if(r7gArgs.Length==3)r7gSetting.Invoke(r7gEditor,new object?[]{"Heating",0.1d,"W"});
}
var r7gRated=SolveR7G();
Check(r7gRated.ZoneHvacLimits.Values.All(v=>Math.Abs(v.HeatingEmitterCapWatts??double.NaN)-0.1d<1e-12),
    "R7G R3 0.1 W scalar freezes as actual hourly emitter limit without a second mode");
Check(r7gRated.EquipmentAdmissionSnapshot is {HasDraft:false},"R7G R3 declared emitter power does not trigger R7F3 draft HOLD");
Check(!ZoneManagerComponent.IsResearchOnlySystemParameterForUi("HeatingEmitterPower") &&
      !ZoneManagerComponent.IsResearchOnlySystemParameterForUi("CoolingEmitterPower"),
      "R7G R3 single rated power is executable, not shown as Research only");
Check(!ZoneManagerComponent.IsBasicSystemParameterForUi("Heating","R7F2:TerminalAdd","UI_ACTION","OFF","OFF","OFF","OFF") &&
      !ZoneManagerComponent.IsBasicSystemParameterForUi("Cooling","R7F2:CircuitAdd","UI_ACTION","OFF","OFF","OFF","OFF"),
      "R7G R3 Basic UI offers only one emitter capacity; experimental extra emitter authoring remains Advanced");
Check(F4Rows(r7gEditor,"Heating","Calculation scope").Length==0,
    "R7G R3 no ideal/actual selector remains in the editor");
var freeUi=new ZoneManagerComponent();
void FreeCall(string method,params object[] args)=>typeof(ZoneManagerComponent).GetMethod(method,flags)!.Invoke(freeUi,args);
void FreeSolve(){freeUi.TestSolve(new GH_TestDataAccess().WithInput(0,model));}
FreeSolve();FreeCall("SetMode","Systems");FreeCall("ActivateSet","Default");
FreeCall("SetSystemService","Heating","NOT_INSTALLED");
FreeCall("SetSystemService","Cooling","NOT_INSTALLED");FreeSolve();
freeUi.CreateAttributes();
var freeAttrs=freeUi.Attributes;
var sectionsMethod=freeAttrs.GetType().GetMethod("SystemsSections",flags)!;
foreach(var service in new[]{"Heating","Cooling"})
{
    var sectionArray=(System.Collections.IEnumerable)sectionsMethod.Invoke(freeAttrs,new object[]{service})!;
    var sectionNames=sectionArray.Cast<object>().Select(item=>(string)item.GetType().GetField("Item1")!.GetValue(item)!).ToArray();
    Check(!sectionNames.Contains("Calculation scope"),
        $"R7G R3 {service} clean Not installed no longer offers duplicate calculation mode");
}
var noHvacPlan=new GH_TestDataAccess().WithInput(0,model);
freeUi.TestSolve(noHvacPlan);
var policyPlan=(EawZoneAssignmentPlan)noHvacPlan.Data[0]!;
Check(policyPlan.ZoneHvacLimits.Count==model.Zones.Count && policyPlan.ZoneHvacLimits.Values.All(
    v=>v.HeatingInstalled==false && v.CoolingInstalled==false &&
       v.HeatingEmitterCapWatts is null && v.CoolingEmitterCapWatts is null),
    "R7G R3 heating/cooling Not installed freeze zero-service operation without a mode selector");

Console.WriteLine($"R6 ASSEMBLY TYPES: {typeof(ZoneManagerComponent).Assembly.GetTypes().Length}");
if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR11 ZONE MANAGER DEFAULT ACTIVATION RUNTIME TESTS PASS: {checks}/{checks}");
