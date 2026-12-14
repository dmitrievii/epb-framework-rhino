using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
var src=new EpbSourceReference("WP05R4_STAGEJ_MATRIX_TEST","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();
var original=BuildConstruction(building,src);
var construction=original with{OpaqueConstructions=original.OpaqueConstructions.ToDictionary(x=>x.Key,
    x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)})};
var climate=BuildFullYearClimate(src);
var atProfiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
EawUseContextDefinition Use(string id)
{
 if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))
  throw new InvalidOperationException("No profile "+id);
 return new EawUseContextDefinition(id,20,26,"MODEL:WP05R4",Array.Empty<string>(),
    op with { HumanPhysiology=new EpbSiaHumanPhysiology(1.2,1,.5,21,26,0,"MODEL:WP05R6:PERSONS"),
        LightingRuntimeControl=id=="OFFICE" ? new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,500,0,"MODEL:WP05R6:NATIVE_LUX",src)
        {DeskIlluminanceModel=new EpbLightingDaylightDeskModel("WIN:O1",115,1,.05,0,"MODEL:WP05R6:DESK_PHOTOMETRY"),
         RatedArtificialIlluminanceLux=600}:null},opSource,false,false) {Profile=atProfiles.Resolve(new UsageProfileId(id))};
}
var uses=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){["ZA"]=Use("OFFICE"),["ZB"]=Use("EDUCATION")};
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
    ["ZA"]=new("ZA",true,false,true,true,.12,.75,false,"MODEL:R4",Array.Empty<string>(),
        LightingSpecificConnectedPowerWattsPerSquareMetre:5,
        VentilationSupplyControl:EawVentilationSupplyControlMode.OutdoorAir) {LightingDimmingAvailable=false,
        LightingDaylightDeskModel=new EpbLightingDaylightDeskModel("WIN:O1",115,1,.05,0,"MODEL:WP05R6:DESK_PHOTOMETRY"),
        LightingRatedArtificialIlluminanceLux=600},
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
// Deliberately AUTHOR source-method contracts before national Calculate.
// Annex defaults are explicitly selected and labelled as a synthetic source
// fixture. They are NOT source-exact estimates of the accepted monthly kWh.
hpAuthored=hpAuthored with {En15316Part42HeatPumpAuthoring=
    new EawEn15316Part42HeatPumpAuthoring(EawEn15316Part42Method.MethodA,
       EawEn15316Part42PerformanceSource.ExplicitNationalAnnex,
       "HP_TYPE_AIR_WATER","HP_USE_H","HP_FUEL_EL",
       "MODEL:SOURCE_TEMPERATURE_ZA","MODEL:SINK_TEMPERATURE_ZA",null,
       "STANDARD:EN15316-4-2:2017/ANNEX_C/SYNTHETIC_FIXTURE",true,
       Array.Empty<string>(),new[]{"PUMP-ZA"},"ZONE_MANAGER:EXCLUSIVE_HP_ZA")};
boilerAuthored=boilerAuthored with {En15316Part4BoilerAuthoring=
    new EawEn15316Part4BoilerAuthoring(EawEn15316Part4BoilerDataRoute.DefaultValues,
       "NaturalGas","BOILER","GAS_BURNER","ROOM_CONTROL","HYDRONIC_SINGLE",
       "HEATED_ROOM","STANDARD:EN15316-4-1:2017/ANNEX_B/SYNTHETIC_FIXTURE",
       true,Array.Empty<string>(),new[]{"PUMP-ZB"},"ZONE_MANAGER:EXCLUSIVE_BOILER_ZB")};
hpPlant=hpPlant with {Generators=new[]{hpPhysical with {
    En15316Part42HeatPump=En15316Part42HeatPumpContractRuntime.Freeze("HP-ZA",hpAuthored)}}};
boilerPlant=boilerPlant with {Generators=new[]{boilerPhysical with {
    En15316Part4Boiler=En15316Part4BoilerContractRuntime.Freeze("BOILER-ZB",boilerAuthored)}}};
EawHeatingSystem HeatFor(string zone,EawHeatGeneratorData author,EawUniversalGenerationPlant frozen)
{
    var gen=frozen.Generators.Single();
    var hp=gen.Kind==H5056GeneratorKind.HeatPump;
    // Testing ORIGINAL normative equations using independently authored device
    // metadata, not monthly values transferred from the physical solution.
    var family=new H5056GeneratorClassification(gen.Kind,gen.Carrier,
        hp?"AIR_WATER_HEAT_PUMP":"NATURAL_GAS_BOILER","From2025",6)
    {IndependentProductionGenerator=true,
     HeatPumpSourceSinkFamily=hp?H5056HeatPumpSourceSinkFamily.OutdoorAirToWater:null};
    var norm=new H5056HeatingDhwDefinition(new ZoneId(zone),
        hp?H5056HeatingDhwPreset.EfhGroundwaterHeatPump:H5056HeatingDhwPreset.EfhGasCombination70_55,
        "ZONE_MANAGER:TEST_NORMATIVE_SERVICE:"+zone)
        {GeneratorClassification=family};
    return new EawHeatingSystem("SOURCE:","MODEL:HEAT_"+zone,false) {Data=
        new EawHeatingSystemData(new[]{new ZoneId(zone)},null,null,null,author,null,
            new[]{norm},norm.Preset,true,"MODEL:AUTHORED")
        {ResolvedGenerationPlant=frozen,ResolvedHourlyHeatingCircuit=curve}};
}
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
Console.WriteLine("WP21 R2C input fail-closed: 5/5 PASS");
// Independently authored B 8110 ventilation and H 5059 definitions: never
// source these national inputs from the already computed H5050 candidate.
var nationalVentilation=new[]{"ZA","ZB"}.Select(zone=>
    new EawVentilation("MODEL:PHYSICAL_AIR_"+zone,"MODEL:AT_AIR_"+zone,false)
    {
        AirTightness=new AirTightnessDefinition(new AirTightnessId("N50_"+zone),
            new[]{new ZoneId(zone)},1.0,300,EvidenceType.DesignValue),
        CoreVentilation=new VentilationDefinition(new VentilationId("VENT_"+zone),
            new[]{new ZoneId(zone)},VentilationMode.Mechanical,0.3,200,.7,
            nightVentilationAvailable:false,summerBypassAvailable:true,EvidenceType.DesignValue)
    }).ToArray();
var nationalLighting=new[]{"ZA","ZB"}.Select(zone=>
    new EawLightingSystem("NORMATIVE-LIGHT-"+zone,"MODEL:AT_LUX_"+zone,false)
    {Definition=new EawLightingSystemDefinition(
        new H5059LightingDefinition(new ZoneId(zone),H5059LightingMethod.FastTrack,1.0,
            H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
            H5059OccupancyControl.ManualOnAutoOff,
            H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,false,
            5.0,null,"NORM:AT-H5059-CONTRACT:"+zone),1,"MODEL:AT-H5059-"+zone)}).ToArray();
var stageCModel=new EawModel("WP21 R2C native physical two-zone","MODEL:WP21R2C:ANNUAL",false)
{
    ResolvedEpbModel=resolved,AuthoringRoute="HOURLY_EPW",
    Systems=new EawBuildingSystems("R2C Native","MODEL:R2C",false)
    {
        NativeAirNetworks=new[]{network},NativeAhus=new[]{ahuFrozen},
        Ventilation=nationalVentilation,Lighting=nationalLighting,
        NativeCo2Zones=passports,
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
var stageC=BuildingEnergyCalculationCoordinator.Execute(stageCModel);
if(stageC.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed ||
   stageC.Result.Data?.ThermalBalance is not { } thermal)
    throw new Exception("WP21 R2C Stage-C failed: "+
        string.Join("; ",stageC.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
if(stageC.Result.Data.UnifiedDeviceEnergyProof?.FullAcCertified==true ||
   stageC.Result.Data.SourceClosure.IsClosed ||
   stageC.Result.Data.AcceptedLightingByPreparedHour?.Count!=expected ||
   stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId is null)
    throw new Exception("Native Stage J/lighting/annual proof absent or H5050 prematurely certified");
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
// WP21-R2D source-native postings: this test never infers equipment IDs from H5056 row names.
var pumpRoster=new[]{
    new EawERealDevice("PUMP-ZA","DISTRIBUTION","NODE:PUMP-ZA","SET",new[]{"ZA"},1,
        "RealSiteClimate","H5056/ZA/HEATING_HYDRONIC_DISTRIBUTION","ZONE_MANAGER:EXCLUSIVE_DEVICE:PUMP-ZA"),
    new EawERealDevice("PUMP-ZB","DISTRIBUTION","NODE:PUMP-ZB","SET",new[]{"ZB"},1,
        "RealSiteClimate","H5056/ZB/HEATING_HYDRONIC_DISTRIBUTION","ZONE_MANAGER:EXCLUSIVE_DEVICE:PUMP-ZB")};
var r2dSystems=stageCModel.Systems! with {PhysicalDeviceNodes=pumpRoster};
var physD=PhysicalNationalCandidates.FromAcceptedHydronicBalance(receipts,audit,rawMat,r2dSystems);
Console.WriteLine("STAGE-E GENERATED IDs="+string.Join(" | ",physD.HeatPumps.Select(x=>"HP:"+x.ZoneId+":"+x.SystemId+":"+x.HeatPumpGeneratorId).Concat(physD.Boilers.Select(x=>"BOILER:"+x.ZoneId+":"+x.SystemId+":"+x.GeneratorId))));
if(physD.HeatPumps.Count!=1||physD.Boilers.Count!=1||physD.Pumps.Count!=2||
   physD.AnnualHours!=8760||physD.PhysicalSha256!=audit.PhysicalReceiptSha256)
    throw new Exception("R2D real physical national candidates not complete");
var partialRoster=PhysicalNationalCandidates.FromAcceptedHydronicBalance(receipts,audit,rawMat,
    stageCModel.Systems!);
if(partialRoster.Pumps.Count!=0||!partialRoster.Holds.Any(x=>x.StartsWith("PUMPS:",StringComparison.Ordinal)))
    throw new Exception("R2D did not hold missing frozen pump ownership");
var duplicateRoster=PhysicalNationalCandidates.FromAcceptedHydronicBalance(receipts,audit,rawMat,
    r2dSystems with{PhysicalDeviceNodes=pumpRoster.Concat(new[]{pumpRoster[0]}).ToArray()});
if(duplicateRoster.Pumps.Count!=1 || !duplicateRoster.Holds.Any(x=>x.StartsWith("PUMPS:",StringComparison.Ordinal)))
    throw new Exception("R2D duplicate pump roster not held");
Hold(()=>PhysicalNationalCandidates.FromAcceptedHydronicBalance(receipts,audit,rawMat,
    r2dSystems with{PhysicalDeviceNodes=pumpRoster.Select(p=>p with{Source="MODEL:NOT_EXCLUSIVE"}).ToArray()}),
    "EN3-5E-100");

var lightHours=stageC.Result.Data.AcceptedLightingByPreparedHour!;
var litZone=lightHours.SelectMany(x=>x.Keys).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
var lightBindings=litZone.Select(z=>new EawLuminaireBinding(z,"LAMP-"+z,
    lightHours.First(h=>h.ContainsKey(z))[z].EffectiveRatedInputWatts,
    "H5059SEG-"+z,"ZONE_MANAGER:EXCLUSIVE_DEVICE:LAMP-"+z)).ToArray();
var lightD=PhysicalNationalCandidates.FromAcceptedLighting(rawMat,lightHours,lightBindings);
if(lightD.Candidates.Count!=litZone.Length||lightD.Holds.Count!=0||
   lightD.Candidates.Any(x=>x.AcceptedSourceSha256.Length!=64))
    throw new Exception("R2D light sources not independently frozen");
var incompleteLights=PhysicalNationalCandidates.FromAcceptedLighting(rawMat,lightHours,
    Array.Empty<EawLuminaireBinding>());
if(incompleteLights.Candidates.Count!=0||incompleteLights.Holds.Count!=litZone.Length)
    throw new Exception("R2D missing lamp inventory not held");
Hold(()=>PhysicalNationalCandidates.FromAcceptedLighting(rawMat,lightHours,
    lightBindings.Select((x,i)=>i==0?x with{RatedInputWatts=x.RatedInputWatts+30}:x).ToArray()),
    "LIGHTING_DEVICE_POWER_OR_HOUR_MISMATCH");
if(lightBindings.Length>1)
    Hold(()=>PhysicalNationalCandidates.FromAcceptedLighting(rawMat,lightHours,
        lightBindings.Select(x=>x with{DeviceId="SHARED_LAMP"}).ToArray()),"LIGHTING_DUPLICATE_FROZEN_LUMINAIRE_ID");


// WP-21 E-R1: one read-only PHYSICAL month projection from the already
// accepted Stage-C hours. Do not require an unrelated H5059 FastTrack estimate
// to equal the actual native lux controller electricity.
var corePhysical=stageC.Result.Data.PhysicalMonthlyClosure??
    throw new InvalidOperationException("WP21 E-R1 physical monthly proof missing in Stage-C result");
if(!corePhysical.PhysicalMonthConserved || corePhysical.FullBuildingPhysicalAcCertified ||
   corePhysical.AustrianRegulatoryAcCertified || corePhysical.Devices.Count!=4 ||
   !corePhysical.Holds.Any(h=>h.StartsWith("LIGHTING:",StringComparison.Ordinal)) ||
   !corePhysical.Holds.Any(h=>h.StartsWith("VENTILATION:",StringComparison.Ordinal)))
    throw new InvalidOperationException("WP21 E-R1 failed to distinguish physically closed devices from missing frozen owners");
var physicalMonths=PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts,audit,lightD);
var reprojected=PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts,audit,lightD);
PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(physicalMonths,reprojected);
if(!physicalMonths.PhysicalMonthConserved || physicalMonths.Devices.Count!=5 ||
   physicalMonths.FullBuildingPhysicalAcCertified || physicalMonths.AustrianRegulatoryAcCertified ||
   physicalMonths.ProjectionSha256.Length!=64 ||
   Math.Abs(physicalMonths.Devices.Where(d=>d.Service=="SpaceHeatingGenerator" && d.Carrier=="Electricity")
       .Sum(d=>d.AnnualKwh)-audit.AnnualGeneratorElectricityKwh)>1e-6 ||
   Math.Abs(physicalMonths.Devices.Where(d=>d.Service=="SpaceHeatingGenerator" && d.Carrier=="NaturalGas")
       .Sum(d=>d.AnnualKwh)-audit.AnnualOtherGeneratorCarrierKwh)>1e-6 ||
   Math.Abs(physicalMonths.Devices.Where(d=>d.Service=="HeatingCirculationPump")
       .Sum(d=>d.AnnualKwh)-audit.AnnualPumpElectricityKwh)>1e-6 ||
   Math.Abs(physicalMonths.Devices.Where(d=>d.Service=="Lighting")
       .Sum(d=>d.AnnualKwh)-lightD.Candidates.Sum(c=>c.AcceptedElectricityKwh.ToArray().Sum()))>1e-6)
    throw new InvalidOperationException("WP21 E-R1 physical month sums disagree with accepted hours");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts.Skip(1).ToArray(),audit,lightD),
    "INDEPENDENT_PHYSICAL_AUDIT_OR_HOUR_COUNT_MISSING");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts.Select((r,i)=>i==75?
    r with{PreparedHour=74}:r).ToArray(),audit,lightD),"MISSING_DUPLICATED_OR_REASSIGNED_HOUR");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts.Select((r,i)=>i==100?
    r with{GeneratorCarrierKwh=-1}:r).ToArray(),audit,lightD),"DEVICE_OR_CARRIER_REASSIGNED");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts.Select(r=>r with{
    PumpId=r.GeneratorId}).ToArray(),audit,lightD),"MISSING_OR_DUPLICATE_CROSS_SERVICE_DEVICE_ID");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts,audit,
    lightD with{Candidates=lightD.Candidates.Select(c=>c with{DeviceId="PUMP-ZA"}).ToArray()}),
    "MISSING_OR_DUPLICATE_CROSS_SERVICE_DEVICE_ID");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.Project(rawMat,receipts,audit,
    lightD with{PhysicalLightingSha256="FAKE_SHA"}),"LUMINAIRE_SOURCE_OR_ZONE_UNPROVEN");
var originalMonth=physicalMonths.Devices[0];
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(physicalMonths with {
    Devices=new[]{originalMonth with{MonthsKwh=originalMonth.MonthsKwh.Select((v,i)=>
        i==0?v+1:v).ToArray()}}.Concat(physicalMonths.Devices.Skip(1)).ToArray()},reprojected),
    "PHYSICAL_DEVICE_MONTH_TAMPERED");
Hold(()=>PhysicalDeviceEnergyMonthlyProjector.VerifyUnmodifiedProjection(physicalMonths with{
    ProjectionSha256=new string('0',64)},reprojected),"PHYSICAL_MONTH_PROJECTION_TAMPERED");
Console.WriteLine("STAGE-E-R1 PHYSICAL MONTHS: devices="+physicalMonths.Devices.Count+
    " electricity="+physicalMonths.AnnualElectricityKwh.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
    " gas="+physicalMonths.AnnualGaseousFossilKwh.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
    " SHA256="+physicalMonths.ProjectionSha256+" NEGATIVE 8/8 PASS");

// Extended full Stage-J4/AT national integration is opt-in: it is not a
// release qualification until a run completes within the campaign budget.
if(Environment.GetEnvironmentVariable("WP21_R2E1_LONG_J4")=="1")
{
// R2 E-R1: second fully physical Stage-C run with frozen canonical fan and
// luminaire identities. This triggers the actual Stage-J4 ORIGINAL H5050
// materializer, which lacks qualifying NWG H5056 methods in this fixture.
// A failed regulatory assessment must NOT erase accepted physical hours.
var nativeFanRoster=new[]{
    new EawERealDevice("FAN-SUP-R4","VENTILATION","AHU-R4|SUPF","SYS:AHU-R4",
        new[]{"ZA","ZB"},1,"RealSiteClimate","H5057/AHU-R4/FAN-SUP",
        "ZONE_MANAGER:EXCLUSIVE_DEVICE:FAN-SUP-R4"),
    new EawERealDevice("FAN-EXH-R4","VENTILATION","AHU-R4|EXF","SYS:AHU-R4",
        new[]{"ZA","ZB"},1,"RealSiteClimate","H5057/AHU-R4/FAN-EXH",
        "ZONE_MANAGER:EXCLUSIVE_DEVICE:FAN-EXH-R4")};
var frozenLiveLighting=new[]{new EawLuminaireBinding(
    "ZA","LAMP-ZA",500,"H5059SEG-ZA","ZONE_MANAGER:EXCLUSIVE_DEVICE:LAMP-ZA")};
var integratedModel=stageCModel with{Systems=stageCModel.Systems! with{
    PhysicalDeviceNodes=nativeFanRoster.Concat(pumpRoster).ToArray(),
    FrozenLuminaires=frozenLiveLighting}};
var integrated=BuildingEnergyCalculationCoordinator.Execute(integratedModel);
if(integrated.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed ||
   integrated.Result.Data?.PhysicalMonthlyClosure is not{ } integratedMonths)
    throw new InvalidOperationException("WP21 E-R1 integrated original H5050 fallback failed: "+
       string.Join("; ",integrated.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
if(!integratedMonths.PhysicalMonthConserved || integratedMonths.AnnualHours!=8760 ||
   integratedMonths.Devices.Count!=7 ||
   integratedMonths.Devices.Count(x=>x.Service=="VentilationFan")!=2 ||
   integratedMonths.Devices.Count(x=>x.Service=="Lighting")!=1 ||
   integrated.Result.Data.SourceClosure.IsClosed ||
   integratedMonths.FullBuildingPhysicalAcCertified||integratedMonths.AustrianRegulatoryAcCertified ||
   !integrated.Diagnostics.Entries.Any(d=>d.Code=="WP21-R2E1-NATIONAL-HOLD-PHYSICAL-PASS"))
    throw new InvalidOperationException("WP21 E-R1 original national HOLD not separated from physical PASS");
Console.WriteLine("STAGE-E-R1 INTEGRATED StageJ4+H5050: physical PASSED, " +
    "physical devices="+integratedMonths.Devices.Count+
    ", original national HOLD, no duplicate ledger or fictitious national rows");


}
// Source-exact H5056 contract gate: neither a residential water/water
// validation preset nor a combination-boiler preset can identify the two
// independent non-residential air/water HP + simple boiler.  There is
// no representative NWG HP / gas boiler row in the registered catalog.
var authoritativeH5056=heatSystems.SelectMany(h=>h.Data!.CoreDefinitions).ToArray();
var bindStageE=En15316Part4NativeH5056Runtime.Bind(stageCModel.Systems, authoritativeH5056);
if(bindStageE.VerifiedRows!=0 || bindStageE.AggregatedRows!=2)
    throw new InvalidOperationException("STAGE-E FAIL: fictitious H5056 ownership admitted");
var nwgConfigurations=H5056HeatingDhwCatalog.All
    .Where(m=>m.IntendedUsageGroup==UsageProfileGroup.NonResidential)
    .Select(m=>m.GeneratorKind+"/"+m.EnergyCarrier).ToArray();
if(nwgConfigurations.Any(c=>c=="HeatPump/Electricity" || c=="Boiler/NaturalGas"))
    throw new InvalidOperationException("STAGE-E catalog changed: revisit source preflight");
Console.WriteLine("STAGE-E H5056 SOURCE GATE: unqualified NWG HP/BOILER 2/2 rejected; catalog="+
    string.Join(",",nwgConfigurations));

// Stage E — genuine original national route; no mock national rows.
// The actual scenario must be computed by Phase44ComponentRuntime from the
// same physical source year. Never construct a EawScenarioResultData from
// physical receipts and never claim this alone is the Stage-C production J4 path.
var bridgeE=HourlyAtMonthlyBridgeRuntime.Materialize(stageCModel,thermal);
Console.WriteLine("STAGE-E ORIGINAL BRIDGE READY="+bridgeE.IsReady+" DIAGNOSTICS="+
    string.Join(" | ",bridgeE.Diagnostics.Select(x=>x.Code+":"+x.Message)));
if(!bridgeE.IsReady || bridgeE.AtSystemsModel is null)
{
    Console.WriteLine("STAGE-E H5056/H5059/H5050 ORIGINAL HOLD: no original national calculation is executable");
}
else
{
    // Execute the ORIGINAL normative H5059 kernel separately so that an
    // H5056 failure does not hide lighting-source incompleteness. No H5050
    // outputs are constructed by this diagnostic calculation.
    var originalLightDefinitions=bridgeE.AtSystemsModel.LightingDefinitions;
    var originalLightProject=bridgeE.AtSystemsModel.CoreProject;
    if(originalLightProject is null) throw new InvalidOperationException("H5059 source project missing");
    var genuineH5059=new H5059LightingCalculator().Calculate(
        originalLightProject,originalLightDefinitions.Select(x=>x.H5059).ToArray(),atProfiles);
    Console.WriteLine("STAGE-E ORIGINAL H5059: zones="+genuineH5059.Zones.Count+
        " annual_kWh="+genuineH5059.AnnualLightingEnergyKilowattHours.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
        " physical_receipt_devices="+lightD.Candidates.Count+
        " errors="+string.Join(",",genuineH5059.Diagnostics.Where(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).Select(x=>x.Code)));
    var unsupportedMethod1=originalLightDefinitions.Select((x,i)=>
        i==0 ? x.H5059 with { Method=H5059LightingMethod.DetailedEn15193Method1,
            DetailedEvidence=null } : x.H5059).ToArray();
    var failClosedMethod1=new H5059LightingCalculator().Calculate(
        originalLightProject,unsupportedMethod1,atProfiles);
    if(!failClosedMethod1.Diagnostics.Any(x=>x.Code=="EAW-H5059-PRIORITY-002"))
        throw new InvalidOperationException("STAGE-E FAIL: H5059 fabricated Method-1 evidence admitted");
    Console.WriteLine("STAGE-E H5059 METHOD1 NO ORIGINAL EVIDENCE: negative PASS");
    var originalLightingZA=genuineH5059.Zones.Single(x=>x.ZoneId.Value=="ZA");
    // FastTrack is a DIFFERENT calculation basis. The comparison is informative,
    // not a source-energy gate. Same-basis mismatches remain national HOLD.

    var fastTrackComparison=PhysicalDeviceEnergyMonthlyProjector.CompareLighting(physicalMonths,"ZA",
        originalLightingZA.MonthlyLightingEnergyKilowattHours.ToArray(),"AT_H5059_FASTTRACK");
    var intentionallyWrongSameBasis=PhysicalDeviceEnergyMonthlyProjector.CompareLighting(physicalMonths,"ZA",
        originalLightingZA.MonthlyLightingEnergyKilowattHours.ToArray(),"SAME_BASIS_FIXTURE",true);
    if(!fastTrackComparison.PhysicalAccountingValid||fastTrackComparison.SameCalculationBasis||
       fastTrackComparison.Interpretation!="DIFFERENT_ASSESSMENT_BASIS_NOT_PHYSICAL_FAILURE"||
       intentionallyWrongSameBasis.Interpretation!="SAME_BASIS_MONTHS_MISMATCH_NATIONAL_HOLD")
        throw new InvalidOperationException("WP21 E-R1 conflated national estimation with physical energy");
    Console.WriteLine("STAGE-E-R1 H5059 COMPARISON: accepted="+
        fastTrackComparison.PhysicalAnnualKwh.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
        " normative="+fastTrackComparison.NormativeAnnualKwh.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
        " physical PASS; different-method national comparison only");
    var acceptedLightingZA=lightD.Candidates.Single(x=>x.ZoneId=="ZA")
        .AcceptedElectricityKwh.ToArray().Sum();
    Console.WriteLine("STAGE-E H5059 ORIGINAL VS PHYSICAL ZA: normative_kWh="+
        originalLightingZA.AnnualLightingEnergyKilowattHours.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
        " accepted_kWh="+acceptedLightingZA.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+
        " monthly_equal="+Enumerable.Range(0,12).All(m=>Math.Abs(
            originalLightingZA.MonthlyLightingEnergyKilowattHours[m]-
            lightD.Candidates.Single(x=>x.ZoneId=="ZA").AcceptedElectricityKwh[m])<1e-7));
    var originalAt=bridgeE.AtSystemsModel with {
        NativeBoilerCandidates=physD.Boilers,
        NativeHeatPumpCandidates=physD.HeatPumps,
        NativePumpCandidates=physD.Pumps,
        NativeLightingCandidates=lightD.Candidates
    };
    var originalResult=AustrianEnergyAssessmentCoordinator.ExecuteComplete(originalAt);
    Console.WriteLine("STAGE-E ORIGINAL H5050 STATUS="+originalResult.Status+
        " ERRORS="+string.Join(" | ",originalResult.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
    if(originalResult.Result.Data is { } actualResult)
    {
        Console.WriteLine("STAGE-E ORIGINAL NATIONAL SCENARIOS="+actualResult.Scenarios.Count);
        if(actualResult.Scenarios.Count!=0 ||
           originalResult.Diagnostics.Entries.Count(x=>x.Code=="EAW-H5056-DEF-003")!=2)
            throw new InvalidOperationException("STAGE-E FAIL: unexpected original H5050 source acceptance state");
        Console.WriteLine("STAGE-E EXPECTED ORIGINAL NATIONAL SOURCE-HOLD: negative PASS (2 contract errors)");
        var actualProof=NativeNationalAcceptance.Verify(physD,lightD,actualResult.Scenarios,false);
        Console.WriteLine("STAGE-E ORIGINAL READBACK generators="+actualProof.GeneratorDevicesVerified+
            "/"+actualProof.GeneratorDevicesExpected+" pumps="+actualProof.PumpDevicesVerified+
            "/"+actualProof.PumpDevicesExpected+" lighting="+actualProof.LightingDevicesVerified+
            "/"+actualProof.LightingDevicesExpected+" HOLDS="+string.Join(";",actualProof.Holds));
    }
}
Console.WriteLine("STAGE-E REAL ORIGINAL NATIONAL CAMPAIGN: FULL_AC_HOLD until native H5056/H5059/H5057 source-complete, no mocks");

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

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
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
        {WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>{{"O1",ov}}};
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildFullYearClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,8760).Select(i=>
    {
        var t=start.AddHours(i);var seasonal=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI);var daily=3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        return new EpbWeatherSample(t,seasonal+daily,0.60,
            0,0,0,2,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);
    }).ToArray();
    return new EpbClimateDataset("P722_CLIMATE_8760","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("P722 8760 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Full-year SIA ownership fixture"));
}

