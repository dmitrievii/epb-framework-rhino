using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace Repair7CircuitTests;
public static class Checks
{
 public static int Run()
 {
  int n=0;
  void Ok(bool c,string s){n++;if(!c)throw new Exception("FAIL R7 "+s);Console.WriteLine("PASS R7 "+s);}
  void Near(double a,double b,string s)=>Ok(Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(b)),s);
  void Error(Action action,string code){try{action();throw new Exception("No error: "+code);}catch(InvalidOperationException e){Ok(e.Message.Contains(code),code);}}
  var curve=new EawResolvedHourlyHeatingCircuit(20,-12,16,55,45,1.3,100,0,"ZoneManager static contract");
  var cold=HourlyHeatingCircuitRuntime.Evaluate(curve,-12,4,1);
  Near(cold.HeatingLoadFraction,1,"design fraction");
  Near(cold.GeneratorRequiredSupplyTemperatureCelsius,55,"design source flow");
  Near(cold.NonRecoverableDistributionLossKilowattHours,5,"external UA loss at design");
  Near(cold.GeneratorHeatingRequestKilowattHours,9,"loss inclusive request");
  var mid=HourlyHeatingCircuitRuntime.Evaluate(curve,2,4,1);
  Near(mid.HeatingLoadFraction,0.5,"H5056 normalized heating load");
  Ok(mid.EmitterSupplyTemperatureCelsius>37.5,"emitter exponent influences emitter temperature");
  Near(mid.GeneratorRequiredSupplyTemperatureCelsius,mid.EmitterSupplyTemperatureCelsius,"source no colder than emitter");
  Near(HourlyHeatingCircuitRuntime.Evaluate(curve,2,0,1).NonRecoverableDistributionLossKilowattHours,0,"idle zero artificial loss");
  Error(()=>HourlyHeatingCircuitRuntime.Evaluate(curve with {DistributionLossEnvironmentTemperatureCelsius=null},2,4,1),"REPAIR7-CURVE-004");
  Error(()=>HourlyHeatingCircuitRuntime.Evaluate(curve with {HeatingLimitOutdoorTemperatureCelsius=-15},2,4,1),"REPAIR7-CURVE-002");
  var hp=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,15,false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,new H5056SystemOverrides(),true,"H5056");
  var plant=UniversalGenerationRuntime.Resolve(hp);
  var hour=new EpbThermalBalanceHourlyResult(new double[]{0,4000},new double[]{20,20},new double[]{20,20},new double[]{20,20},new double[]{0,0},1,1);
  var z=new EpbThermalBalanceZoneResult("Z",Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?4:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),4,0,Hourly:hour);
  var thermal=new EpbThermalBalanceResult("T",EpbThermalBalanceMethod.Hourly,"T","T",new[]{z},4,0,Array.Empty<string>(),Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
  thermal.Validate();
  var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),new HourlyGenerationProductionRuntime.WeatherStep(1,2)};
  var run=HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"Z"},thermal,weather,55,curve);
  Ok(run.HasResolvedHourlyCircuit&&run.HeatingCircuitHours!.Count==1,"hourly circuit aligned without warmup");
  Near(run.IdealHeatingNeedKilowattHours,4,"ideal zone heat separately preserved");
  Near(run.NonRecoverableDistributionLossKilowattHours,mid.NonRecoverableDistributionLossKilowattHours,"UA loss exact step parity");
  Near(run.GeneratorHeatingRequestKilowattHours,mid.GeneratorHeatingRequestKilowattHours,"source request includes UA");
  Near(run.DeliveredHeatingKilowattHours+run.UnmetHeatingKilowattHours,run.GeneratorHeatingRequestKilowattHours,"dispatch energy conserved");
  Error(()=>HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"Z"},thermal,weather,35,curve),"REPAIR7-CURVE-007");
  var em=new EawHeatEmissionData(new[]{new ZoneId("Z")},"Radiator","Control",55,45,Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"H5056");
  var dat=new EawHeatingSystemData(new[]{new ZoneId("Z")},em,null,null,hp,null,Array.Empty<H5056HeatingDhwDefinition>(),default,true,"TEST") {ResolvedGenerationPlant=plant,ResolvedHourlyHeatingCircuit=curve};
  var systems=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=dat}}};
  var prod=HourlyGenerationProductionRuntime.Execute(systems,thermal,weather);
  Ok(prod.Status=="CircuitPostSolve"&&prod.Plants.Count==1&&prod.Plants[0].HasResolvedHourlyCircuit,"production executes frozen circuit");
  Near(prod.ExplicitDistributionLossKilowattHours,run.NonRecoverableDistributionLossKilowattHours,"production loss trace");
  var conflicting=HourlyGenerationProductionRuntime.Execute(
      systems with { Heating=new[]{new EawHeatingSystem{Data=dat with { Emission=em with {DesignSupplyTemperatureCelsius=50}}}}},thermal,weather);
  Ok(conflicting.Status=="NotExecutable" && conflicting.Diagnostics.Any(d=>d.Contains("REPAIR7-CURVE-010")),
      "contradictory Zone Manager frozen circuit fails closed");
  var old=HourlyGenerationProductionRuntime.Execute(systems with{Heating=new[]{new EawHeatingSystem{Data=dat with {ResolvedHourlyHeatingCircuit=null}}}},thermal,weather);
  Near(old.Plants[0].NonRecoverableDistributionLossKilowattHours,0,"generator only legacy unchanged");
  Ok(old.Plants[0].HeatingCircuitHours is null,"no synthetic curve without static snapshot");
  return n;
 }
}
