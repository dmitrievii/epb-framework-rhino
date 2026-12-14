using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
var scenario=(Environment.GetEnvironmentVariable("WP22_R3_SCENARIO")??"FULL").Trim().ToUpperInvariant();
if(!new[]{"FULL","NO_SHADE","NO_LUX","NO_SHADE_NO_LUX","SUNNY_FULL","SUNNY_NO_SHADE"}.Contains(scenario))
    throw new InvalidOperationException("WP22-R3-UNKNOWN-SCENARIO:"+scenario);
var shadeEnabled=scenario is "FULL" or "NO_LUX" or "SUNNY_FULL";
var luxEnabled=scenario is "FULL" or "NO_SHADE" or "SUNNY_FULL" or "SUNNY_NO_SHADE";
var sunny=scenario.StartsWith("SUNNY_",StringComparison.Ordinal);
var faultsOnly=Environment.GetEnvironmentVariable("WP22_R3_FAULTS_ONLY")=="1";
var r31Bound=Environment.GetEnvironmentVariable("WP23_R31_FROZEN_ALL_DEVICES")=="1";
var r31BadLamp=Environment.GetEnvironmentVariable("WP23_R31_FAULT_LAMP_RATING")=="1";
var r31UnboundFans=Environment.GetEnvironmentVariable("WP23_R31_FAULT_UNBOUND_FANS")=="1";
Console.WriteLine($"WP22 R3 scenario={scenario} shade={shadeEnabled} lux={luxEnabled} faultsOnly={faultsOnly}");
var src=new EpbSourceReference("WP05R4_STAGEJ_MATRIX_TEST","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();
var original=BuildConstruction(building,src,shadeEnabled);
var construction=original with{OpaqueConstructions=original.OpaqueConstructions.ToDictionary(x=>x.Key,
    x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)})};
var climate=BuildFullYearClimate(src,sunny);
EawUseContextDefinition Use(string id)
{
 if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))
  throw new InvalidOperationException("No profile "+id);
 return new EawUseContextDefinition(id,20,26,"MODEL:WP05R4",Array.Empty<string>(),
    op with { HumanPhysiology=new EpbSiaHumanPhysiology(1.2,1,.5,21,26,0,"MODEL:WP05R6:PERSONS"),
        LightingRuntimeControl=id=="OFFICE" && luxEnabled ? new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,500,0,"MODEL:WP05R6:NATIVE_LUX",src)
        {DeskIlluminanceModel=new EpbLightingDaylightDeskModel("WIN:O1",115,1,.05,0,"MODEL:WP05R6:DESK_PHOTOMETRY"),
         RatedArtificialIlluminanceLux=600}:null},opSource,false,false);
}
var uses=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){["ZA"]=Use("OFFICE"),["ZB"]=Use("EDUCATION")};
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
    ["ZA"]=new("ZA",true,false,true,true,.12,.75,false,"MODEL:R4",Array.Empty<string>(),
        LightingSpecificConnectedPowerWattsPerSquareMetre:5,
        VentilationSupplyControl:EawVentilationSupplyControlMode.OutdoorAir) {LightingDimmingAvailable=false,
        LightingDaylightDeskModel=luxEnabled?new EpbLightingDaylightDeskModel("WIN:O1",115,1,.05,0,"MODEL:WP05R6:DESK_PHOTOMETRY"):null,
        LightingRatedArtificialIlluminanceLux=luxEnabled?600:null},
    ["ZB"]=new("ZB",true,false,false,true,.12,.75,false,"MODEL:R4",Array.Empty<string>(),
        VentilationSupplyControl:EawVentilationSupplyControlMode.OutdoorAir),
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,null,systems);
if(!resolved.IsResolved)throw new InvalidOperationException("R4 StageJ fixture unresolved: "+string.Join(";",resolved.Diagnostics));
var rawMat=EawIso52016HourlyMaterializer.Materialize(resolved);
// Controlled orientation-resolved incident irradiance fixture, explicitly sourced.
// This test isolates the actual gTot/tau-v → heat/lux → J2 coupling; it does NOT
// qualify ISO52010 sky transposition or use inconsistent synthetic GHI/DNI/DHI.
var mat=rawMat with {InputsByZoneId=rawMat.InputsByZoneId.ToDictionary(x=>x.Key,x=>
    x.Value with{Boundary=x.Value.Boundary with{
        IncidentSolarIrradianceByOrientationWattsPerSquareMetre=x.Value.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre
        .ToDictionary(k=>k.Key,k=>(IReadOnlyList<double>)Enumerable.Range(0,k.Value.Count).Select(h=>
           h%24 is >=9 and <=10?128d:h%24 is >=11 and <=14?150d:0d).ToArray(),StringComparer.Ordinal)
    }},StringComparer.Ordinal)};
if(!mat.IsReady || mat.InputsByZoneId.Count!=2)throw new InvalidOperationException("R4 StageJ materialization invalid");
var pair=resolved.AnnexDInterfaces.Single();
var physical=construction.ResolveOpaque(EawConstructionRole.InternalWall,pair.BoundaryIdsA.Single()).Construction!;
var layers=EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(physical,true);
var owners=new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>(StringComparer.Ordinal){
 [pair.PairId]=new(pair.PairId,layers,"MODEL:WP05R4:AUTHORED_A_TO_B")};
const string ahu="AHU-R4";const string evidence="MODEL:WP05R4_STAGEJ";
var network=new J.FrozenNetwork(ahu,evidence,
    new J.Node[]{new("O",J.NodeKind.OutsideReference),new("MIX",J.NodeKind.Duct),
        new("SUP",J.NodeKind.Duct),new("ZAN",J.NodeKind.Zone,"ZA"),
        new("ZBN",J.NodeKind.Zone,"ZB"),new("RET",J.NodeKind.Duct),new("EXH",J.NodeKind.Duct)},
    new J.Duct[]{new("OA","O","MIX",J.PathKind.OutsideIntake,4000,1,evidence),
        new("REC","RET","MIX",J.PathKind.Recirculation,2500,.7,evidence),
        new("VAV1","SUP","ZAN",J.PathKind.TerminalVav,6000,1,evidence),
        new("VAV2","SUP","ZBN",J.PathKind.TerminalVav,8000,1,evidence),
        new("RETURN1","ZAN","RET",J.PathKind.Return,5000,1,evidence),
        new("RETURN2","ZBN","RET",J.PathKind.Return,5000,1,evidence),
        new("EXHAUST","EXH","O",J.PathKind.Exhaust,3000,1,evidence)},
    new J.Fan[]{new("SUPF","MIX","SUP",J.FanMode.FanCurve,500,800,800,.70,.20,1,1400,evidence),
        new("EXF","RET","EXH",J.FanMode.FanCurve,300,800,800,.65,.20,1,1400,evidence)},
    "OA","REC","SUPF","EXF",evidence);
var demand=new J.Demand("SITE",0,1,400,.8,new Dictionary<string,double>{{"ZA",100},{"ZB",100}},null,evidence);
var demands=new Dictionary<string,IReadOnlyList<J.Demand>>{{ahu,Enumerable.Range(0,8760).Select(h=>demand with{Hour=h}).ToArray()}};
var exterior=new Dictionary<string,IReadOnlyList<V.Input>>(StringComparer.Ordinal);
foreach(var (zone,input) in mat.InputsByZoneId)
{
    var rows=Enumerable.Range(0,input.Boundary.Count).Select(i=>new V.Input(zone,"SITE",i,
        1.2,293.15,input.Boundary.OutdoorAirTemperatureCelsius[i]+273.15,
        input.InitialStateTemperatureCelsius+273.15,1.2,1.2,2,
        new[]{new V.PressurePath("LEAK:"+zone,V.PathCategory.Leakage,1,0,100,.65,evidence)},
        Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray();
    exterior.Add(zone,rows);
}
var first=mat.InputsByZoneId.Values.First();
var plant=new G.Plant(ahu,evidence,new[]{"ZA","ZB"},1.2,.000279,.68,500,300,.7,.65,.8,.30,true);
var ahuFrozen=new H.FrozenAhu(plant,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,-3,
    H.FrostStrategy.SourceVerified,"MODEL:WP05R6:AHU_CONTROL");
var passports=new I.ZonePassport[]{new("ZA",300,1.2,1100,evidence),new("ZB",300,1.2,900,evidence)};
var yearSource=Enumerable.Range(0,8760).Select(h=>new J2.HourSource("SITE",h,
    420,first.Boundary.OutdoorAirTemperatureCelsius[first.InitializationHours+h],.0005,101325,
    first.Boundary.OutdoorAirTemperatureCelsius[first.InitializationHours+h],.0005,
    0,0,G.HeatRecoveryControl.Uncontrolled,15,20,
    Math.Min(15d,first.Boundary.OutdoorAirTemperatureCelsius[first.InitializationHours+h]-1d),.0003,.0003,false,0,0,0,0,
    new[]{new I.ZoneCo2Source("ZA",.03,evidence),new I.ZoneCo2Source("ZB",.01,evidence)},
    new Dictionary<string,double>{{"ZA",.002},{"ZB",.002}},Array.Empty<I.InterzoneTransfer>(),evidence)).ToArray();
var j2=new J2(new[]{ahuFrozen},passports,new Dictionary<string,double>{{"ZA",.008},{"ZB",.008}},
    new Dictionary<string,IReadOnlyList<J2.HourSource>>{{ahu,yearSource}},
    first.InitializationHours,first.AnnualHours);
var bridge=new VentilationHourlyCouplingAdapter(new[]{network},demands,exterior,
    mat.InputsByZoneId.Keys.ToArray(),first.InitializationHours,first.AnnualHours,j2);

// Physical ISO7730 person heat REPLACES frozen SIA gains; moisture goes to
// the actual Stage-J2 well-mixed zone mass balance in the SAME accepted hour.
var expected=first.Boundary.Count;
var human=new EawIso7730CouplingSettings(
   new Dictionary<string,IReadOnlyList<double>>{
     ["ZA"]=Enumerable.Repeat(.002d,expected).ToArray(),
     ["ZB"]=Enumerable.Repeat(.002d,expected).ToArray()},
   new Dictionary<string,string>{{"ZA","MODEL:WP05R6:NONHUMAN"},{"ZB","MODEL:WP05R6:NONHUMAN"}},
   MaximumIterations:120,Relaxation:.85);
Console.WriteLine("WP21 R2C: executing genuine Stage-C only, no duplicate direct annual ISO pass");
// WP21-R2C: one physical fixed-speed hydraulic circuit and C4 emitter per zone.
// Same native J2/ISO7730/lighting model; 9504 hours, same committed thermal state.
var hpPhysical=new EawUniversalGenerator("HP-ZA",H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    6.0,6.0,6.0,null,.5,null,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
    "From2025","OutdoorAir","Water",true,false,"PRODUCT:HP-ZA");
var boilerPhysical=new EawUniversalGenerator("BOILER-ZB",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
    6.0,6.0,6.0,null,null,.9,null,null,null,"Water",true,false,"PRODUCT:BOILER-ZB");
var hpPlant=new EawUniversalGenerationPlant(new[]{hpPhysical},
    new EawUniversalGenerationControl("Single","HP-ZA",null,null,null),"MODEL:HP-ZA");
var boilerPlant=new EawUniversalGenerationPlant(new[]{boilerPhysical},
    new EawUniversalGenerationControl("Single","BOILER-ZB",null,null,null),"MODEL:BOILER-ZB");
var curve=new EawResolvedHourlyHeatingCircuit(20,-12,16,45,35,1.3,0,0,"MODEL:WP21R2C:CURVE");
var hpAuthored=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,6,
    false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
    new H5056SystemOverrides(),true,"MODEL:HP_AUTHORED");
var boilerAuthored=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,6,
    false,"BOILER",null,null,null,null,null,null,null,null,
    new H5056SystemOverrides(),true,"MODEL:BOILER_AUTHORED");
EawHeatingSystem HeatFor(string zone,EawHeatGeneratorData author,EawUniversalGenerationPlant frozen)=>
    new EawHeatingSystem("SOURCE:","MODEL:HEAT_"+zone,false) {Data=
        new EawHeatingSystemData(new[]{new ZoneId(zone)},null,null,null,author,null,
            Array.Empty<H5056HeatingDhwDefinition>(),default,true,"MODEL:AUTHORED")
        {ResolvedGenerationPlant=frozen,ResolvedHourlyHeatingCircuit=curve}};
var heatSystems=new[]{HeatFor("ZA",hpAuthored,hpPlant),HeatFor("ZB",boilerAuthored,boilerPlant)};
var heatEquipment=new EawFrozenEn15316C4Emission(3,30,10,1.3,1.163,60,1,"DIRECT",
    "POWER_PER_ZONE_IDENTICAL","ON_OFF","PRODUCT:TEST_EMITTER_C4");
var inlet=Enumerable.Range(0,expected).Select(h=>{
    double outside=first.Boundary.OutdoorAirTemperatureCelsius[h];
    return HourlyHeatingCircuitRuntime.Evaluate(curve,outside,1,1).GeneratorRequiredSupplyTemperatureCelsius;
}).ToArray();
var heatBoundary=new[]{"ZA","ZB"}.Select(zone=>new EawHourlyC4HydronicBoundary(
    zone,"MODEL:C4:"+zone,heatEquipment,inlet,
    Enumerable.Repeat(3d,expected).ToArray(),
    Enumerable.Repeat(1d,expected).ToArray(),
    Enumerable.Repeat(1d,expected).ToArray(),false)).ToArray();
var terminals=new[]{"ZA","ZB"}.Select(zone=>new EawHourlyEmitterCapacitySchedule(
    zone,"MODEL:TERMINAL:"+zone,Enumerable.Repeat(3000d,expected).ToArray(),
    Enumerable.Repeat(5000d,expected).ToArray())).ToArray();
EawHydraulicNetwork Pump(string id,string zone)=>new(
    id,50,1,0,.55,false,
    new[]{new EawHydraulicBranch(zone,1100,150,"PRODUCT:PIPE_"+zone)},
    Enumerable.Repeat(1d,expected).ToArray(),"PRODUCT:PUMP_"+zone)
    {ThermalPartition=new EawPumpThermalPartition(1,0,0,"PRODUCT:PUMP_HEAT_"+zone)};
var plantLinks=new[]{
    new EawSourceLink(0,new Dictionary<string,double>{{"ZA",1}},"MODEL:LINK_ZA")
        {SharedHydraulicNetwork=Pump("PUMP-ZA","ZA")},
    new EawSourceLink(1,new Dictionary<string,double>{{"ZB",1}},"MODEL:LINK_ZB")
        {SharedHydraulicNetwork=Pump("PUMP-ZB","ZB")}};
var physicalSystems=new EawBuildingSystems
{
    Heating=heatSystems,HourlySourceCouplingLinks=plantLinks,
    HourlyC4HydronicBoundaries=heatBoundary,HourlyEmitterAvailableCapacities=terminals
};
void Hold(Action action,string expectedCode)
{
    try{action();throw new Exception("WP21 R2C negative gate not enforced: "+expectedCode);}
    catch(InvalidOperationException ex) when(ex.Message.Contains(expectedCode,StringComparison.Ordinal)){}
}
var dummy=new EawIso52016HumanJ2CoupledSource(new EawIso52016MultizoneTransaction(bridge,mat),
    bridge,mat,human);
Hold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select(x=>x with{SharedHydraulicNetwork=null}).ToArray()},mat),
    "PHYSICAL_PUMP_MISSING");
Hold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        SharedHydraulicNetwork=x.SharedHydraulicNetwork! with{PumpDeviceId="PUMP-ZB"}}:x).ToArray()},mat),
    "PUMP_HEAT_LOCATION_OR_BRANCH_NETWORK_UNSUPPORTED");
Hold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        SharedHydraulicNetwork=x.SharedHydraulicNetwork! with{ThermalPartition=null}}:x).ToArray()},mat),
    "PUMP_HEAT_LOCATION_OR_BRANCH_NETWORK_UNSUPPORTED");
Hold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlyC4HydronicBoundaries=heatBoundary.Take(1).ToArray()},mat),
    "COMPLETE_FROZEN_CIRCUIT_ROSTER_REQUIRED");
Hold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Concat(new[]{plantLinks[0]}).ToArray()},mat),
    "COMPLETE_FROZEN_CIRCUIT_ROSTER_REQUIRED");
// R3: deliberately malformed physical device rosters and circuit topologies.
var additionalFaults=0;
void MustHold(Action action,string expectedCode)
{
    Hold(action,expectedCode);
    additionalFaults++;
}
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    Heating=new[]{heatSystems[0],heatSystems[1] with {Data=heatSystems[1].Data! with{
        ResolvedGenerationPlant=boilerPlant with {Generators=new[]{boilerPhysical with {Id="HP-ZA"}}, Control=boilerPlant.Control with{PrimaryGeneratorId="HP-ZA"}}}}}
},mat),"GENERATOR_OWNER_OR_SHARED_DHW_UNRESOLVED");
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        SharedHydraulicNetwork=x.SharedHydraulicNetwork! with{ThreeWayConstantFlowBypass=true}}:x).ToArray()
},mat),"PUMP_HEAT_LOCATION_OR_BRANCH_NETWORK_UNSUPPORTED");
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        SharedHydraulicNetwork=x.SharedHydraulicNetwork! with{Branches=new[]{
            x.SharedHydraulicNetwork!.Branches[0],x.SharedHydraulicNetwork!.Branches[0]}}}:x).ToArray()
},mat),"EN2-4C3-001");
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        SharedHydraulicNetwork=x.SharedHydraulicNetwork! with{ThermalPartition=
            new EawPumpThermalPartition(.5,.5,0,"MODEL:WRONG_PARTITION")}}:x).ToArray()
},mat),"PUMP_HEAT_LOCATION_OR_BRANCH_NETWORK_UNSUPPORTED");
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlyC4HydronicBoundaries=heatBoundary.Select((x,i)=>i==0?x with{
        SourceInletTemperatureC=Enumerable.Repeat(double.NaN,expected).ToArray()}:x).ToArray()
},mat),"UNSUPPORTED_C4_FLOW_OR_CLOCK");
MustHold(()=>new FixedSpeedSingleBranchHydronicHourSource(dummy,physicalSystems with{
    HourlySourceCouplingLinks=plantLinks.Select((x,i)=>i==0?x with{
        EnableThermalFeedback=true}:x).ToArray()
},mat),"COMPLEX_OR_DUPLICATE_PLANT_TO_ZONE");
Console.WriteLine($"WP22 R3 frozen input failures: {5+additionalFaults}/{5+additionalFaults} PASS");
if(faultsOnly)return;
Console.WriteLine("WP21 R2C input fail-closed: 5/5 PASS");
var stageCModel=new EawModel("WP21 R2C native physical two-zone","MODEL:WP21R2C:ANNUAL",false)
{
    ResolvedEpbModel=resolved,AuthoringRoute="HOURLY_EPW",
    Systems=new EawBuildingSystems("R2C Native","MODEL:R2C",false)
    {
        NativeAirNetworks=new[]{network},NativeAhus=new[]{ahuFrozen},
        NativeCo2Zones=passports,
        PhysicalDeviceNodes=r31Bound?new[]{
            new EawERealDevice("FAN-SUP","VENTILATION",ahu+(r31UnboundFans?"|NONEXISTENT-SUPF":"|SUPF"),"AHU-SET",
                new[]{"ZA","ZB"},1,"","","ZONE_MANAGER:SOURCE_EXACT_FAN_SUP"),
            new EawERealDevice("FAN-EXT","VENTILATION",ahu+(r31UnboundFans?"|NONEXISTENT-EXF":"|EXF"),"AHU-SET",
                new[]{"ZA","ZB"},1,"","","ZONE_MANAGER:SOURCE_EXACT_FAN_EXTRACT")
        }:Array.Empty<EawERealDevice>(),
        FrozenLuminaires=luxEnabled?new[]{new EawLuminaireBinding(
            "ZA","LAMP-ZA",r31BadLamp?501d:500d,"MODEL:H5059:ZA", "ZONE_MANAGER:EXCLUSIVE_DEVICE:LAMP-ZA")}:Array.Empty<EawLuminaireBinding>(),
        Heating=heatSystems,HourlySourceCouplingLinks=plantLinks,
        HourlyC4HydronicBoundaries=heatBoundary,
        HourlyEmitterAvailableCapacities=terminals
    },
    NativeSharedWallLayersByPairId=owners,
    NativeEn16798Part7PhysicalAirflowByZoneId=exterior,
    NativeEn16798Part51AirNetworkDemandsByAhuId=demands,
    NativeEn16798Part51AirNetworkHourSourcesByAhuId=new Dictionary<string,IReadOnlyList<J2.HourSource>>{{ahu,yearSource}},
    NativeEn16798Part51InitialHumidityKgKgByZoneId=new Dictionary<string,double>{{"ZA",.008},{"ZB",.008}},
    NativeIso7730Coupling=human
};
var tracePath=Environment.GetEnvironmentVariable("WP22_R3_TRACE_PATH") ??
    System.IO.Path.GetFullPath("WP22_R3_RUNTIME_EVENTS.tsv");
using var traceFile=new System.IO.StreamWriter(tracePath,false,
    new System.Text.UTF8Encoding(false),131072);
traceFile.WriteLine("hour\titeration\tphase\tactor\tzone\tquantity\tvalue\tevidence");
// The complete native Stage-C model is executed EXACTLY ONCE in this scope.
// A broken observer must not propagate into the physical solver state.
using (var faulty=Iso52016RuntimeObservation.Begin(_=>throw new IOException("observer fault")))
{
    Iso52016RuntimeObservation.Emit(0,0,"probe","test");
    if(faulty.FailureCount!=1)throw new Exception("WP22 R2 trace failure isolation failed");
}
var stageC=RunTraced();
traceFile.Flush();
Console.WriteLine("WP22 R2 runtime trace: "+tracePath);
if(r31BadLamp)
{
    if(stageC.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Failed ||
       !stageC.Diagnostics.Entries.Any(x=>x.Message.Contains(
           "WP23-R3.1-DEVICE-HOUR-HOLD:LIGHTING_FROZEN_RATING_OR_CONTROL_MISMATCH",
           StringComparison.Ordinal)))
        throw new Exception("R3.1 failed to reject the forged luminaire rating before commit: "+
            string.Join(";",stageC.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
    // No Stage J2 accept may have taken place before the cross-service guard.
    if(System.IO.File.ReadLines(tracePath).Any(x=>x.Contains("stagej.commit.end",StringComparison.Ordinal)))
        throw new Exception("R3.1 FATAL: a physical Stage J hour was committed before device preflight");
    Console.WriteLine("WP23 R3.1 fault-injected luminaire pre-commit rejection: PASS; committed hours=0");
    return;
}

// Local expression retains the real Stage-C result type; no second solve.
IVANCALC.Eaw.Grasshopper.Runtime.EnergyAssessmentExecution RunTraced()
{
    using var traceScope=Iso52016RuntimeObservation.Begin(ev=>traceFile.WriteLine(
        string.Join("\t",ev.Hour,ev.Iteration,ev.Phase,ev.Actor,ev.ZoneId,
            ev.Quantity,ev.Value.ToString("R",System.Globalization.CultureInfo.InvariantCulture),ev.Evidence)));
    var result=BuildingEnergyCalculationCoordinator.Execute(stageCModel);
    if(traceScope.FailureCount!=0)throw new Exception("WP22 R2 observer dropped events: "+traceScope.FailureCount);
    return result;
}
if(stageC.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed ||
   stageC.Result.Data?.ThermalBalance is not { } thermal)
    throw new Exception("WP21 R2C Stage-C failed: "+
        string.Join("; ",stageC.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
if(stageC.Result.Data.UnifiedDeviceEnergyProof?.FullAcCertified==true ||
   stageC.Result.Data.SourceClosure.IsClosed ||
   (luxEnabled && (stageC.Result.Data.AcceptedLightingByPreparedHour?.Count!=expected ||
   stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId is null)))
    throw new Exception("Native Stage J/lighting/annual proof absent or H5050 prematurely certified");
if(r31Bound)
{
    var info=stageC.Diagnostics.Entries.SingleOrDefault(x=>x.Code=="EAW-WP23R31-DEVICE-COVERAGE")
        ??throw new Exception("WP23 R3.1: no cross-service ownership diagnostic");
    var expectedDeviceCount=r31UnboundFans?(luxEnabled?1:0):(luxEnabled?3:2);
    if(r31UnboundFans && !info.Message.Contains("FANS:NO_EXACT_SINGLE_DEVICE_FROZEN_ROSTER",StringComparison.Ordinal))
        throw new Exception("WP23 R3.1 missing explicit fan identity HOLD");
    if(!info.Message.Contains("device-hours="+(expectedDeviceCount*expected),StringComparison.Ordinal))
        throw new Exception("WP23 R3.1: fan/luminaire receipt count did not close: "+info.Message);
    Console.WriteLine("WP23 R3.1 real Stage-C device-hour source-qualified: "+
        (expectedDeviceCount*expected)+" receipts; "+info.Message);
}
var receipts=stageC.Result.Data.SameHourHydronicSourceEvidence??throw new Exception("Missing native hydronic receipts");
var audit=stageC.Result.Data.SameHourHydronicSourceAudit??throw new Exception("Missing independent hydronic audit");
if(receipts.Count!=2*expected||audit.Receipts!=2*expected||
   audit.PreparedHours!=expected||audit.AnnualHours!=8760||audit.FullAcCertified||
   !receipts.Where(x=>x.PreparedHour>=first.InitializationHours).Any(x=>x.PumpElectricityKwh>0)||
   audit.AnnualPumpElectricityKwh<=0||audit.MaxAbsolutePhysicalResidualKwh>1e-6)
    throw new Exception("WP21 R2C annual physics / pump evidence failed");
var again=HydronicAcceptedHourAudit.Verify(receipts,thermal,rawMat,stageCModel.Systems!,stageCModel.ValueFingerprint);
if(again.PhysicalReceiptSha256!=audit.PhysicalReceiptSha256)
    throw new Exception("R2C SHA256 physical proof not reproducible");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Skip(1).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"MISSING_OR_DUPLICATE_PHYSICAL_HOURS");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==3?r with{
    PumpElectricityKwh=r.PumpElectricityKwh+1}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"ACCEPTED_ROOM_WATER_PUMP_GENERATOR_FIRST_LAW");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    GeneratedHeatKwh=r.GeneratedHeatKwh+1}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"ACCEPTED_ROOM_WATER_PUMP_GENERATOR_FIRST_LAW");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    PreparedHour=r.PreparedHour+1}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"MISSING_DUPLICATE_OR_SHIFTED_HOUR");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    PumpId="FORGED-PUMP"}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"DEVICE_ID_OR_ZONE_OWNER_CHANGED");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    PumpHeadKpa=r.PumpHeadKpa+4}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"INDEPENDENT_PUMP_FLOW_PRESSURE_ELECTRICITY_SOURCE_MISMATCH");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    ReturnC=r.ReturnC+3}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"INDEPENDENT_C4_EMITTER_RETURN_MISMATCH");
Hold(()=>HydronicAcceptedHourAudit.Verify(receipts.Select((r,i)=>i==55?r with{
    GeneratorCarrierKwh=r.GeneratorCarrierKwh+1}:r).ToArray(),thermal,rawMat,
    stageCModel.Systems!,stageCModel.ValueFingerprint),"INDEPENDENT_GENERATOR_CARRIER_SOURCE_MISMATCH");
if(audit.AnnualGeneratorElectricityKwh<=0||audit.AnnualOtherGeneratorCarrierKwh<=0||
   Math.Abs(audit.AnnualGeneratorElectricityKwh+audit.AnnualOtherGeneratorCarrierKwh-audit.AnnualGeneratorCarrierKwh)>1e-7)
    throw new Exception("Source carrier ownership not split");
Console.WriteLine($"WP21 R2C Stage-C authoritative year: physical native lighting={(stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId?.GetValueOrDefault("ZA")??0d):R} kWh, H5050 closed={stageC.Result.Data.SourceClosure.IsClosed}");
// R3 source-exact energy/device ownership record. No new carrier ledger;
// only an exported read-only image of already accepted equipment receipts.
var e1=stageC.Result.Data.PhysicalMonthlyClosure;
if(e1 is null||!e1.PhysicalMonthConserved||e1.FullBuildingPhysicalAcCertified||e1.AustrianRegulatoryAcCertified)
    throw new Exception("WP22 R3 PHYSICAL_MONTH_CLOSURE_OR_NATIONAL_STATUS_INVALID");
// R3 fault-injection: deliberate mutation of actual accepted physical month
// proof must NEVER change the accepted hourly ledger or receive admission.
var changedMonth=e1 with{Devices=e1.Devices.Select((d,i)=>i==0?d with{
    MonthsKwh=d.MonthsKwh.Select((x,m)=>m==0?x+0.2:x).ToArray()}:d).ToArray()};
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(changedMonth,e1),
    "PHYSICAL_DEVICE_MONTH_TAMPERED");
var changedCarrier=e1 with{Devices=e1.Devices.Select((d,i)=>i==0?d with{
    Carrier="NaturalGas"}:d).ToArray()};
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(changedCarrier,e1),
    "PHYSICAL_DEVICE_MONTH_TAMPERED");
var changedZone=e1 with{Devices=e1.Devices.Select((d,i)=>i==0?d with{
    ZoneId="FORGED-ZONE"}:d).ToArray()};
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(changedZone,e1),
    "PHYSICAL_DEVICE_MONTH_TAMPERED");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(e1 with{
    Devices=e1.Devices.Skip(1).ToArray()},e1),"PHYSICAL_MONTH_PROJECTION_TAMPERED");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(e1 with{
    PhysicalReceiptSha256=new string('0',64)},e1),"PHYSICAL_MONTH_PROJECTION_TAMPERED");
Console.WriteLine("WP22 R3 accepted-hour monthly projection faults: 5/5 PASS");
if(luxEnabled)
{
    if(!e1.Devices.Any(d=>d.DeviceId=="LAMP-ZA" && d.Service=="Lighting"))
        throw new Exception("WP22 R3 EXCLUSIVE_LUMINAIRE_NOT_CLOSED");
    // Inject a cross-service collision into a correctly matched ORIGINAL hourly
    // light source: a lamp is falsely assigned the HP generator's physical ID.
    var collision=PhysicalNationalCandidates.FromAcceptedLighting(rawMat,
        stageC.Result.Data.AcceptedLightingByPreparedHour,
        new[]{new EawLuminaireBinding("ZA","HP-ZA",500d,
             "MODEL:H5059:ZA","ZONE_MANAGER:EXCLUSIVE_DEVICE:FORGED_HP")});
    Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts,audit,collision),
        "MISSING_OR_DUPLICATE_CROSS_SERVICE_DEVICE_ID");
    Console.WriteLine("WP22 R3 cross-service ID collision: PASS (rejected)");
}
if(e1.Devices.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()!=e1.Devices.Count ||
   !e1.Devices.Any(x=>x.Service=="HeatingCirculationPump") ||
   !e1.Devices.Any(x=>x.Service=="SpaceHeatingGenerator"))
    throw new Exception("WP22 R3 CROSS_SERVICE_DEVICE_COLLISION");
var exported=new {
  scenario,sha256=audit.PhysicalReceiptSha256,projectionSha256=e1.ProjectionSha256,
  preparedHours=audit.PreparedHours,annualHours=audit.AnnualHours,
  annualRoomKwh=audit.AnnualRoomHeatKwh,
  annualGeneratorHeatKwh=audit.AnnualGeneratorHeatKwh,
  annualPumpKwh=audit.AnnualPumpElectricityKwh,
  annualGeneratorElectricKwh=audit.AnnualGeneratorElectricityKwh,
  annualGeneratorOtherKwh=audit.AnnualOtherGeneratorCarrierKwh,
  annualLightingByZone=stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId,
  devices=e1.Devices.Select(d=>new {id=d.DeviceId,zone=d.ZoneId,service=d.Service,
      carrier=d.Carrier,monthly=d.MonthsKwh,annual=d.AnnualKwh,source=d.Source}).ToArray(),
  holds=e1.Holds,
  firstLawMaxKwh=audit.MaxAbsolutePhysicalResidualKwh
};
var r3Summary=Environment.GetEnvironmentVariable("WP22_R3_SUMMARY_PATH")??System.IO.Path.Combine("artifacts","wp22","WP22_R3_SCENARIO.json");
System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(r3Summary))!);
System.IO.File.WriteAllText(r3Summary,System.Text.Json.JsonSerializer.Serialize(exported,
    new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"WP22 R3 CASE {scenario}: PASS, receipts={receipts.Count}, electricity={e1.AnnualElectricityKwh:R}, gas={e1.AnnualGaseousFossilKwh:R}, holds={e1.Holds.Count}, source={audit.PhysicalReceiptSha256}");
Console.WriteLine($"WP21 R2C ACTUAL STAGE-C TWO ZONE 8760+744 PASS: receipts={audit.Receipts}, " +
    $"room={audit.AnnualRoomHeatKwh:R}, generator={audit.AnnualGeneratorHeatKwh:R}, " +
    $"pump electric={audit.AnnualPumpElectricityKwh:R}, generator carrier={audit.AnnualGeneratorCarrierKwh:R}, " +
    $"physical SHA256={audit.PhysicalReceiptSha256}; negative audit 8/8 PASS; HP electricity={audit.AnnualGeneratorElectricityKwh:R}, fuel={audit.AnnualOtherGeneratorCarrierKwh:R}; NATIONAL AC HOLD");

BuildingModelSnapshot BuildModel()
{
    BoundaryRecord B(string id,string z,BoundaryConditionKind c,double area,double az,string adj="",string pair="",bool withWindow=false)=>new()
    {
        BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision=id+"G",Role=BoundaryRole.Wall,Condition=c,
        ThermalTreatment=c==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,
        AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=withWindow?area-1:area,OpeningIds=withWindow?new[]{"O1"}:Array.Empty<string>(),TiltDegrees=90,AzimuthDegrees=az,MinimumElevationM=0,MaximumElevationM=3,
    };
    return new BuildingModelSnapshot
    {
        ModelId="P722_NATIVE",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=600,ZoneIds=new[]{"ZA","ZB"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZA","ZB"}}},
        Zones=new[]{
            new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100},
            new ZoneRecord{ZoneId="ZB",BuildingId="B",StoreyId="S",GeometryRevision="ZB",LevelIndex=0,ComponentIndex=1,VolumeM3=300,FloorAreaM2=100},
        },
        Boundaries=new[]{
            B("EXT-A","ZA",BoundaryConditionKind.Outdoors,20,180,withWindow:true),
            B("AB-A","ZA",BoundaryConditionKind.AdjacentZone,12,90,"ZB","PAIR_AB"),
            B("EXT-B","ZB",BoundaryConditionKind.Outdoors,20,0),
            B("AB-B","ZB",BoundaryConditionKind.AdjacentZone,12,270,"ZA","PAIR_AB"),
        },
        Openings=new[]{new OpeningRecord{OpeningId="O1",SourceOpeningId="O1",SourceAreaM2=1,BuildingId="B",StoreyId="S",ZoneId="ZA",HostBoundaryId="EXT-A",SurfaceElementId="SE-WIN-O1",GeometryRevision="OG",AreaM2=1,WidthM=1,HeightM=1,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D}},
        SurfaceElements=new[]{
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=19,TiltDegrees=90,AzimuthDegrees=180},
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-B",ParentBoundaryId="EXT-B",BuildingId="B",StoreyId="S",ZoneId="ZB",GeometryRevision="EXT-BG",SurfaceDomainId="SD-EXT-B",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=0},
        },Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source,bool shadeEnabled)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new EawAssignedOpaqueConstruction(EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,
        1.2,null,null,1.1,1.3,.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,
        source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var win=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,
        .55,.70,.80,"Outdoors",source);
    var ov=new EawWindowEnvelopeOverride("O1",ActivatedSolarEnergyTransmittance:.12,
        SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE")
        {ActivatedDaylightTransmittance=.10};
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter},win) with
        {WindowOverridesByOpeningId=shadeEnabled?new Dictionary<string,EawWindowEnvelopeOverride>{{"O1",ov}}:new Dictionary<string,EawWindowEnvelopeOverride>()};
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildFullYearClimate(EpbSourceReference source,bool sunny)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,8760).Select(i=>
    {
        var t=start.AddHours(i);var seasonal=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI);var daily=3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        // R3 causal control perturbation: physically consistent diffuse-only
        // horizontal solar components; no invented direct beam or orientation data.
        var diff=sunny && t.Hour is >=10 and <=12 ? 150d : 0d;
        return new EpbWeatherSample(t,seasonal+daily,0.60,
            diff,0,diff,2,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);
    }).ToArray();
    return new EpbClimateDataset("P722_CLIMATE_8760","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("P722 8760 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Full-year SIA ownership fixture"));
}

