using System.Collections;
using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;

namespace RepairR7EStorageUi;
public static class Checks
{
 public static int Run()
 {
  var count=0;
  void Ok(bool value,string name)
  {count++;if(!value)throw new Exception("R7E UI FAIL: "+name);Console.WriteLine("PASS R7E-UI: "+name);}
  var c=new ZoneManagerComponent();
  var model=new BuildingModelSnapshot{ModelId="R7E-GLOBAL-STORAGE",IsValid=true,Zones=new[]{new ZoneRecord{
   ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=100,VolumeM3=300,ExternalKey="Z"}}};
  c.TestSolve(new GH_TestDataAccess().WithInput(0,model));
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  void Call(string name,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(name,flags)!.Invoke(c,args);
  object? Get(string name)=>typeof(ZoneManagerComponent).GetMethod(name,flags)!.Invoke(c,null);
  bool Basic(string workspace,string key,string origin)=>
    (bool)typeof(ZoneManagerComponent).GetMethod("IsBasicSystemParameterForUi",
       BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,
       [workspace,key,origin,"OFF","OFF","OFF","OFF"])!;
  string[] Keys(string workspace)=>((IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!
     .Invoke(c,new object[]{workspace,"Storage"})!).Cast<object>()
     .Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
  Call("SetMode","Systems");Call("ActivateSet","Default");
  Ok(Get("ActiveR7EStorage") is null,"empty physical storage library means no-storage route");
  Ok(Keys("Heating").Contains("R7EPlant:Add") && !Keys("Heating").Contains("R7EStorage"),
    "Heating has one Add storage action, no duplicate");
  Ok(Keys("Cooling").Contains("R7EPlant:Add") && !Keys("Cooling").Contains("R7EStorage"),
    "Cooling has one Add storage action, no duplicate");
  Ok(Keys("DHW").Contains("R7EPlant:Add") && !Keys("DHW").Contains("R7EStorage"),
    "DHW has one Add storage action, no duplicate");
  // One-click template insertion is validated in the same native runtime library.
  var t1=StorageTemplates.AddTemplate(null,StorageKind.HeatingBuffer);
  Ok(t1.Units.Count==1 && t1.Units[0].Id=="ST-H01" && t1.Units[0].VolumeLitres==500,
    "one-click heating buffer has generated ID and complete template defaults");
  var t2=StorageTemplates.AddTemplate(t1,StorageKind.HeatingBuffer);
  Ok(t2.Units.Select(x=>x.Id).SequenceEqual(new[]{"ST-H01","ST-H02"}),
    "repeated Add generates deterministic unique storage IDs");
  var t3=StorageTemplates.ReplaceTemplate(t1,"ST-H01",StorageKind.CoolingBuffer);
  Ok(t3.Units[0].Id=="ST-H01" && t3.Units[0].ChargeTargetCelsius==8,
    "switching tank template resets properties with stable physical ID");
  var combo=StorageTemplates.AddTemplate(null,StorageKind.TankInTank);
  Ok(combo.Units.Count==2 && combo.Units.Single(x=>x.Kind==StorageKind.TankInTank)
    .ExchangePartnerStorageId==combo.Units.Single(x=>x.Kind==StorageKind.DhwCylinder).Id,
    "one-click tank-in-tank creates separate inner inventory atomically");
  Ok(StorageValidator.ReadAndValidate(StorageValidator.Save(combo)).Units.Count==2,
    "template pair persists and reloads without raw ID editing");
  Ok(StorageTemplates.IsTemplateField(t1.Units[0],"Volume") &&
    !StorageTemplates.IsTemplateField(StorageTemplates.MarkEdited(t1.Units[0],"Volume"),"Volume"),
    "template provenance distinguishes user-edited tank fields");
  var genTemplate=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorTemplates.AddTemplate(null,
    IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorTechnology.HeatPump,
    IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorService.Heating);
  Call("ApplyR7DPlant",genTemplate);
  var available=(System.Collections.IEnumerable)typeof(ZoneManagerComponent).GetMethod(
    "AvailableR7FGenerators",flags)!.Invoke(c,[t1.Units[0]])!;
  Ok(available.Cast<object>().Any(x=>x.GetType().GetProperty("Id")!.GetValue(x)!.ToString()=="HP01"),
    "charging-generator picker lists real existing physical units");
  Ok(IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorTemplates.NextId(
    IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorTechnology.HeatPump,["HP01"])=="HP02",
    "generator IDs automatically avoid collisions");
  var h=new PhysicalStorageUnit("ST-H01",StorageKind.HeatingBuffer,StorageService.Heating,
      500,1,0.001163,2,20,10,90,35,45,3,25,25,"User test")
      {ChargingGeneratorIds=["HP01"],DischargeCircuitIds=["H01"]};
  var cUnit=new PhysicalStorageUnit("ST-C01",StorageKind.CoolingBuffer,StorageService.Cooling,
      800,1,0.001163,3,20,2,25,12,8,2,30,30,"User test")
      {ChargingGeneratorIds=["CH01"],DischargeCircuitIds=["C01"]};
  var d=new PhysicalStorageUnit("ST-D01",StorageKind.DhwCylinder,StorageService.Dhw,
      300,1,0.001163,2,20,10,80,45,60,5,20,20,"User test")
      {ChargingGeneratorIds=["HP01"],DischargeCircuitIds=["D01"]};
  var plant=new PhysicalStoragePlant([h,cUnit,d],"Zone Manager shared tank test evidence");
  Call("ApplyR7EStorage",plant);
  var stored=(PhysicalStoragePlant)Get("ActiveR7EStorage")!;
  Ok(stored.Units.Count==3,"three distinct physical tanks stored once at building scope");
  var linked=(System.Collections.IEnumerable)typeof(ZoneManagerComponent).GetMethod(
    "StorageDependentsForGenerator",flags)!.Invoke(c,["HP01"])!;
  Ok(linked.Cast<string>().ToHashSet().SetEquals(["ST-H01","ST-D01"]),
    "cross-service storage references protect generator deletion");

  Ok(Keys("Heating").Contains("R7ESto:ST-H01:Volume"),"Heating tank volume uses one canonical ID");
  Ok(!Keys("Heating").Contains("R7ESto:ST-C01:Volume"),"no Cooling tank duplicated in Heating");
  Ok(Keys("Cooling").Contains("R7ESto:ST-C01:Volume"),"Cooling tank physical editor renders");
  Ok(!Keys("Cooling").Contains("R7ESto:ST-D01:Volume"),"DHW tank not duplicated in Cooling");
  Ok(Keys("DHW").Contains("R7ESto:ST-D01:Volume"),"DHW physical editor renders");
  Ok(Keys("Heating").Contains("R7ESto:ST-H01:Generators"),"explicit Heating generator connections");
  Ok(Keys("Cooling").Contains("R7ESto:ST-C01:Circuits"),"explicit Cooling circuit connections");
  Ok(Keys("DHW").Contains("R7ESto:ST-D01:ChargeTarget"),"DHW charging target authoring");
  Ok(Keys("Heating").Contains("R7ESto:ST-H01:AdvancedHxUa"),"advanced heat-exchanger row available");
  Ok(Keys("Cooling").Contains("R7ESto:ST-C01:AdvancedProtection"),"cooling vapour protection row available");
  Ok(Keys("Heating").Contains("HeatingStorageHourlyMode"),"accepted legacy physical Heating store unaffected");
  Ok(Keys("DHW").Contains("DhwStorageType"),"existing normative DHW classification preserved");
  Ok(Keys("Heating").Contains("R7EPlant:AdvancedAdmission"),"research-only admission status shown");
  Ok(Basic("Heating","R7ESto:ST-H01:Volume","OVERRIDE"),
    "basic storage volume row visible");
  Ok(!Basic("Heating","R7ESto:ST-H01:AdvancedDensity","OVERRIDE"),
    "density row Advanced only");
  Ok(!Basic("Cooling","R7ESto:ST-C01:AdvancedProtection","OVERRIDE"),
    "vapour barrier detail Advanced only");
  Ok(Basic("DHW","R7EPlant:Add","TEMPLATE"),
    "add storage native Basic row present");
  // Switching systems cannot allocate a copied tank: registry is global to component.
  Call("SetSystemsWorkspace","Cooling");
  Ok(((PhysicalStoragePlant)Get("ActiveR7EStorage")!).Units.Count==3,"workspace switch preserves global registry");
  Ok(((PhysicalStoragePlant)Get("ActiveR7EStorage")!).Units.Single(x=>x.Id=="ST-H01").VolumeLitres==500,
    "switching to Cooling cannot mutate Heating storage");
  Call("ApplyR7EStorage",(object?)null);
  Ok(Get("ActiveR7EStorage") is null,"explicit clear leaves unconfigured registry");
  Ok(Keys("Cooling").Contains("R7EPlant:Add"),"adding first Cooling physical storage remains possible");
  Console.WriteLine($"R7E ZONE MANAGER HEADLESS TESTS: {count}/{count} PASS");
  return count;
 }
}
