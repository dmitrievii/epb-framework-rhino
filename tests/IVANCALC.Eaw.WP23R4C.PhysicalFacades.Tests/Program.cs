using System;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Emission;
using IVANCALC.Eaw.Grasshopper.Runtime.Hydronics;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

static class Test
{
  static int n;
  static void Check(bool truth,string name){if(!truth)throw new Exception("FAIL: "+name); n++;}
  static void Equal(double a,double b,string name){Check(BitConverter.DoubleToInt64Bits(a)==BitConverter.DoubleToInt64Bits(b),name);}
  static void Main(){
    // Exact public nested DTOs continue to be used by new canonical implementations.
    Check(typeof(En15316SharedHydraulicsRuntime.Hour).DeclaringType==typeof(En15316SharedHydraulicsRuntime),"hydro DTO owner");
    Check(typeof(En15316AnnexC4EmitterRuntime.Result).DeclaringType==typeof(En15316AnnexC4EmitterRuntime),"emitter DTO owner");
    Check(typeof(En15316AnnexC4EmitterRuntime.Inputs).DeclaringType==typeof(En15316AnnexC4EmitterRuntime),"input DTO owner");
    Check(typeof(En15316AnnexC4EmitterRuntime.OnStateCapacity).DeclaringType==typeof(En15316AnnexC4EmitterRuntime),"capacity DTO owner");
    Check(typeof(EawHourlyGenerationResult).DeclaringType is null,"global generation result DTO");
    Check(En15316SharedHydraulicsRuntime.Boundary==FixedSpeedParallelHydronicNetworkSolver.Boundary,"hydraulic boundary");
    Check(En15316AnnexC4EmitterRuntime.Source==En15316AnnexC4EmitterModel.Source,"emitter source");
    Check(En15316AnnexC4EmitterRuntime.ModelBoundary==En15316AnnexC4EmitterModel.ModelBoundary,"emitter boundary");
    Check(typeof(En15316SharedHydraulicsRuntime).GetMethod("Solve") is not null,"legacy hydro method");
    Check(typeof(HourlyGenerationRuntime).GetMethod("Step") is not null,"legacy generator step");
    Check(typeof(HourlyGenerationRuntime).GetMethod("ExecuteSeries") is not null,"legacy generator series");
    Check(typeof(En15316AnnexC4EmitterRuntime).GetMethod("Execute") is not null,"legacy emitter execute");
    Check(typeof(En15316AnnexC4EmitterRuntime).GetMethod("EvaluateOnCapacity") is not null,"legacy emitter capacity");
    foreach(var (flow,ret,room) in new[]{(60d,40d,20d),(45d,35d,21d),(22d,21d,21d),(21.0001d,21.000099d,21d)})
      Equal(En15316AnnexC4EmitterRuntime.LogMeanWaterToRoomDeltaK(flow,ret,room),En15316AnnexC4EmitterModel.LogMeanWaterToRoomDeltaK(flow,ret,room),"LMTD parity");
    var a=En15316AnnexC4EmitterRuntime.EvaluateOnCapacity(21,55,3,35,10,1.3,1.16,70,false);
    var b=En15316AnnexC4EmitterModel.EvaluateOnCapacity(21,55,3,35,10,1.3,1.16,70,false);
    Equal(a.HeatPowerKw,b.HeatPowerKw,"capacity heat parity");
    Equal(a.ReturnTemperatureC,b.ReturnTemperatureC,"capacity return parity");
    var x=new En15316AnnexC4EmitterRuntime.Inputs(2,1,1,21,55,3,35,10,1.3,1.16,70,1,false);
    var old=En15316AnnexC4EmitterRuntime.Execute(x);
    var newer=En15316AnnexC4EmitterModel.Execute(x);
    Equal(old.DeliveredRoomHeatKwh,newer.DeliveredRoomHeatKwh,"emission heat parity");
    Equal(old.FirstLawResidualKwh,newer.FirstLawResidualKwh,"emission closure parity");
    Check(old.Equals(newer),"emission record equality");
    foreach(var cls in new[]{typeof(En15316SharedHydraulicsRuntime),typeof(En15316AnnexC4EmitterRuntime),typeof(HourlyGenerationRuntime)})
      Check(cls.IsAbstract&&cls.IsSealed,"legacy static facade");
    // Hydronic two-branch physically valid test, invoking both compatibility facade and canonical solver.
    var frozen=new EawFrozenEn15316C4Emission(1.3,30,10,1.3,1.16,70,1,
        "DIRECT","POWER_PER_ZONE_IDENTICAL","ON_OFF","PRODUCT:test-radiator");
    EawHourlyC4HydronicBoundary Boundary(string zone) => new(zone,"MEASURED:"+zone,frozen,
        new[]{38d},new[]{5d},new[]{1d},new[]{1d},false);
    var emitters=new Dictionary<string,EawHourlyC4HydronicBoundary>{["ZA"]=Boundary("ZA"),["ZB"]=Boundary("ZB")};
    var network=new EawHydraulicNetwork("PUMP",20,20,5,.6,true,
        new[]{new EawHydraulicBranch("ZA",1500,500,"PRODUCT:A"),
              new EawHydraulicBranch("ZB",1000,1000,"PRODUCT:B")},
        new[]{1d},"PRODUCT:fixed-speed-pump");
    var loads=new Dictionary<string,double>{["ZA"]=1,["ZB"]=1};
    var hydroOld=En15316SharedHydraulicsRuntime.Solve(network,loads,emitters,0,1);
    var hydroNew=FixedSpeedParallelHydronicNetworkSolver.Solve(network,loads,emitters,0,1);
    Equal(hydroOld.TotalFlowM3h,hydroNew.TotalFlowM3h,"hydraulic flow parity");
    Equal(hydroOld.PumpHeadKpa,hydroNew.PumpHeadKpa,"hydraulic pressure parity");
    Equal(hydroOld.ElectricalKwh,hydroNew.ElectricalKwh,"hydraulic energy parity");
    Equal(hydroOld.BranchFlowM3h["ZA"],hydroNew.BranchFlowM3h["ZA"],"hydraulic branch A parity");
    Equal(hydroOld.BranchFlowM3h["ZB"],hydroNew.BranchFlowM3h["ZB"],"hydraulic branch B parity");
    Check(hydroOld.PressureResidualKpa<1e-8,"hydraulic pressure conservation");
    Check(hydroOld.MassResidualM3h<1e-9,"hydraulic mass conservation");
    var none=new Dictionary<string,double>{["ZA"]=0,["ZB"]=0};
    var idle=FixedSpeedParallelHydronicNetworkSolver.Solve(network,none,emitters,0,1);
    Check(idle.ElectricalKwh==0&&idle.TotalFlowM3h==0,"switched-off hydraulic network");
    bool rejected=false;
    try{FixedSpeedParallelHydronicNetworkSolver.Solve(network with{ShutoffHeadKpa=300},loads,emitters,0,1);}
    catch(InvalidOperationException){rejected=true;}
    Check(rejected,"oversized pump violates emitter ceiling");
    // Generation request and DTO identity; verify the legacy API delegates to the same physical authority.
    var generator=new EawUniversalGenerator("GEN",H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,
        6,6,6,null,null,1,null,null,null,null,true,true,"MODEL:fixture");
    var plant=new EawUniversalGenerationPlant(new[]{generator},new EawUniversalGenerationControl("Single","GEN",null,null,null),"MODEL:fixture");
    var request=new EawHourlyGenerationRequest(1,5,2,40,1,55);
    var oldGen=HourlyGenerationRuntime.Step(plant,request);
    var newGen=HourlyHeatGenerationDispatcher.Step(plant,request);
    Equal(oldGen.DeliveredHeatKilowattHours,newGen.DeliveredHeatKilowattHours,"generator heat parity");
    Equal(oldGen.ByGenerator.Single().CarrierInputKilowattHours,newGen.ByGenerator.Single().CarrierInputKilowattHours,"generator purchase parity");
    Check(oldGen.DeliveredHeatKilowattHours==3,"generation heat demand");
    Check(oldGen.ByGenerator.Single().CarrierInputKilowattHours==3,"generation purchase energy ownership");
    var repeated=new[]{request,request with{HeatingDemandKilowatts=0.5}};
    var oldSeries=HourlyGenerationRuntime.ExecuteSeries(plant,repeated);
    var newSeries=HourlyHeatGenerationDispatcher.ExecuteSeries(plant,repeated);
    Check(oldSeries.Count==newSeries.Count,"generation series count");
    for(int j=0;j<oldSeries.Count;j++)
      Equal(oldSeries[j].DeliveredHeatKilowattHours,newSeries[j].DeliveredHeatKilowattHours,"generation series hour parity");
    Console.WriteLine($"WP23 R4C PHYSICAL FACADE TESTS: {n}/{n} PASS");
  }
}
