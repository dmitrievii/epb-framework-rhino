using System.Collections;
using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace Repair8ZoneManagerTests;
public static class Checks
{
 public static int Run()
 {
  var count=0;
  void Ok(bool c,string name){count++;if(!c)throw new Exception("FAIL R8-UI "+name);Console.WriteLine("PASS R8-UI "+name);}
  var component=new ZoneManagerComponent();
  var model=new BuildingModelSnapshot{ModelId="R8-UI",IsValid=true,Zones=new[]{new ZoneRecord{
   ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=100,VolumeM3=300,ExternalKey="Z"}}};
  component.TestSolve(new GH_TestDataAccess().WithInput(0,model));
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  void Call(string key,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(key,flags)!.Invoke(component,args);
  Call("SetMode","Systems");Call("ActivateSet","Default");
  Call("SetHeatingCircuitNumeric","HeatingCurveIndoor",20d);
  Call("SetHeatingCircuitNumeric","HeatingCurveOutdoorDesign",-12d);
  Call("SetHeatingCircuitNumeric","HeatingCurveLimit",16d);
  Call("SetHeatingCircuitNumeric","HeatingExternalPipeAmbient",10d);
  Call("SetHeatingCircuitNumeric","HeatingFlowDesign",40d);
  Call("SetHeatingCircuitNumeric","HeatingReturnDesign",30d);
  Call("SetHeatingCircuitNumeric","HeatingDistributionLength",12d);
  Call("SetHeatingCircuitNumeric","HeatingRiserLength",9d);
  Call("SetHeatingCircuitNumeric","HeatingBranchLength",18d);
  Call("SetHeatingPipeLocation","HeatingDistributionLocation","Unconditioned");
  Call("SetHeatingPipeLocation","HeatingRiserLocation","Conditioned");
  var states=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(component)!;
  var state=states.Cast<object>().Single(o=>string.Equals(o.GetType().GetProperty("Name")!.GetValue(o) as string,"Default",StringComparison.Ordinal));
  var c=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{state,"Heating"})!;
  Ok(c.HasOverrides,"Zone Manager owns hourly and pipe state");
  Ok(c.HourlyIndoorDesignTemperatureCelsius==20 && c.HourlyOutdoorDesignTemperatureCelsius==-12 && c.HourlyHeatingLimitTemperatureCelsius==16,"three hourly curve temperatures travel via project customization");
  Ok(c.HeatingDesignSupplyCelsius==40 && c.HeatingDesignReturnCelsius==30,"user design supply/return travel via one project contract");
  Ok(c.HeatingDistributionLengthMetres==12 && c.HeatingRiserLengthMetres==9 && c.HeatingBranchLengthMetres==18,"pipe lengths travel via one H5056 project contract");
  Ok(c.HeatingDistributionLocation==H5056PipeLocation.Unconditioned && c.HeatingRiserLocation==H5056PipeLocation.Conditioned,"zone manager pipe location is typed H5056 location");
  Ok(c.HourlyExternalPipeAmbientCelsius==10,"external pipe ambient explicitly set");
  var dist=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(component,new object[]{"Heating","Distribution"})!;
  var keys=dist.Cast<object>().Select(o=>(string)o.GetType().GetProperty("Key")!.GetValue(o)!).ToArray();
  Ok(keys.Contains("HeatingFlowDesign")&&keys.Contains("HeatingCurveIndoor")&&keys.Contains("HeatingDistributionLength")&&keys.Contains("HeatingRiserLocation"),"new inputs visible in Heating > Distribution parameter rows");
  Call("SetHeatingCircuitNumeric","HeatingRiserLength",(object?)null);
  var after=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{state,"Heating"})!;
  Ok(after.HeatingRiserLengthMetres is null && after.HeatingDistributionLengthMetres==12,"reset one field does not reset other physical definitions");
  Call("SetHeatingPipeLocation","HeatingDistributionLocation","NotApplicable");
  var guarded=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{state,"Heating"})!;
  Ok(guarded.HeatingDistributionLocation==H5056PipeLocation.Unconditioned,"invalid location rejected at authoring boundary");
  return count;
 }
}
