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
var src=new EpbSourceReference("WP05R4_STAGEJ_MATRIX_TEST","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();
var original=BuildConstruction(building,src);
var construction=original with{OpaqueConstructions=original.OpaqueConstructions.ToDictionary(x=>x.Key,
    x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)})};
var climate=BuildFullYearClimate(src);
EawUseContextDefinition Use(string id)
{
 if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))
  throw new InvalidOperationException("No profile "+id);
 return new EawUseContextDefinition(id,20,26,"MODEL:WP05R4",Array.Empty<string>(),
    op with { HumanPhysiology=new EpbSiaHumanPhysiology(1.2,1,.5,21,26,0,"MODEL:WP05R6:PERSONS"),
        LightingRuntimeControl=id=="OFFICE" ? new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,500,0,"MODEL:WP05R6:NATIVE_LUX",src)
        {DeskIlluminanceModel=new EpbLightingDaylightDeskModel("WIN:O1",115,1,.05,0,"MODEL:WP05R6:DESK_PHOTOMETRY"),
         RatedArtificialIlluminanceLux=600}:null},opSource,false,false);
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
Console.WriteLine($"WP05R6 source setup: zones={mat.InputsByZoneId.Count} steps={expected} init={first.InitializationHours}");
var result=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"WP05_R6_REAL_ISO7730_J2",
    nativeAirNetwork:bridge,approvedSharedWallLayers:owners,coupledHuman:human);
if(result.ThermalBalance.Zones.Count!=2 ||
   bridge.Completed.Count!=expected ||j2.Completed.Count!=expected ||
   bridge.CompletedAnnualHours!=first.AnnualHours ||
   j2.CompletedAnnualHours!=first.AnnualHours)
    throw new InvalidOperationException("WP05R6 FAIL: not all multi-physics hours committed exactly once");
if(j2.Completed.Any(x=>x.MaximumCo2ResidualKg>1e-8||x.MaximumHumidityResidualKg>1e-8))
    throw new InvalidOperationException("WP05R6 FAIL: CO2 or water balance");
if(j2.Completed.Any(x=>x.ZoneVaporStorageChangeKg.Count!=2||x.FanElectricityByDeviceKwh.Count!=2))
    throw new InvalidOperationException("WP05R6 FAIL: missing physical receipts");
if(result.PhysicalAirflowByZoneId is null || result.PhysicalAirflowByZoneId.Values.Any(x=>x.Count!=expected))
    throw new InvalidOperationException("WP05R6 FAIL: no executed airflow lineage");
if(result.GlobalLightingAcceptedByHour?.Count!=expected ||result.GlobalSolarAcceptedByHour?.Count!=expected)
    throw new InvalidOperationException("WP05R6 CONTROLS FAIL: accepted lux/solar hour receipts absent");
var lum=result.GlobalLightingAcceptedByHour.Select(x=>x["ZA"]).ToArray();
if(result.GlobalLightingAnnualElectricalKwhByZoneId is null ||
   !result.GlobalLightingAnnualElectricalKwhByZoneId.TryGetValue("ZA",out var actualLightingKwh))
    throw new InvalidOperationException("WP05-R7 LIGHTING HOLD: annual physical lighting energy lost in multizone result");
var independentLightingKwh=lum.Skip(first.InitializationHours)
   .Select((x,index)=>x.EffectiveRatedInputWatts*x.ElectricPowerFraction*
       first.Boundary.DurationSeconds[index+first.InitializationHours]/3_600_000d).Sum();
if(Math.Abs(actualLightingKwh-independentLightingKwh)>1e-8*Math.Max(1,independentLightingKwh))
    throw new InvalidOperationException("WP05-R7 LIGHTING HOLD: annual physical lighting electricity differs from accepted hour records");
var incompleteLightDenied=false;
try { EawGlobalLightingElectricity.Annual(mat,result.GlobalLightingAcceptedByHour.Take(expected-1).ToArray()); }
catch(InvalidOperationException e) when(e.Message.Contains("WP05-R7-LIGHTING-HOLD",StringComparison.Ordinal))
{ incompleteLightDenied=true; }
if(!incompleteLightDenied)throw new InvalidOperationException("WP05-R7: missing accepted lighting hour must fail closed");
Console.WriteLine($"WP05 R7 accepted native lighting annual electricity={actualLightingKwh:R} kWh; independent hour sum PASS; missing hour HOLD; no H5059/H5050 posting");
if(lum.Any(x=>!double.IsFinite(x.DeskLux)|| x.ElectricPowerFraction is <0 or >1 ||
              x.ElectricPowerFraction is >1e-9 and <.999999999))
    throw new InvalidOperationException("WP05R6 CONTROLS FAIL: nondimmable group not strictly 0/100");
if(!lum.Any(x=>x.ElectricPowerFraction==0 && x.DeskLux>500)||!lum.Any(x=>x.ElectricPowerFraction==1 && x.DeskLux<500))
    throw new InvalidOperationException("WP05R6 CONTROLS FAIL: did not exercise both OFF and full ON");
var solar=result.GlobalSolarAcceptedByHour.Select(x=>x.TryGetValue("ZA",out var z)&&z.TryGetValue("WIN:O1",out var g)?g:double.NaN).ToArray();
if(!solar.Any(x=>Math.Abs(x-.12)<1e-6)||!solar.Any(x=>Math.Abs(x-.55)<1e-6))
    throw new InvalidOperationException("WP05R6 CONTROLS FAIL: open/closed gTot never exercised; range="+solar.Min()+".."+solar.Max());
Console.WriteLine($"WP05R6 REAL NATIVE CONTROLS PASS: total={expected}; light full-on={lum.Count(x=>x.ElectricPowerFraction==1)}; off={lum.Count(x=>x.ElectricPowerFraction==0)}; blind closed={solar.Count(x=>Math.Abs(x-.12)<1e-6)}; blind open={solar.Count(x=>Math.Abs(x-.55)<1e-6)}");
Console.WriteLine($"WP05R6 REAL ISO7730/J2 TWO-ZONE PASS: annual={first.AnnualHours}, preparatory={first.InitializationHours}; one accepted joint thermal+water+CO2+fan state per hour; fan electric={bridge.AnnualFanElectricKwh:R} kWh");

// R2B: two different real frozen physical generators constrain TWO coupled zones
// inside the actual native ISO52016/J2 annual sequence. This is a limited
// no-storage/no-hydraulic-pump research subset, not a national AC certificate.
var hpPhysical=new EawUniversalGenerator("HP-ZA",H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    3.0,3.0,3.0,null,.5,null,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
    "From2025","OutdoorAir","Water",true,false,"PRODUCT:HP-ZA");
var boilerPhysical=new EawUniversalGenerator("BOILER-ZB",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
    3.0,3.0,3.0,null,null,.9,null,null,null,"Water",true,false,"PRODUCT:BOILER-ZB");
var hpPlant=new EawUniversalGenerationPlant(new[]{hpPhysical},
    new EawUniversalGenerationControl("Single","HP-ZA",null,null,null),"MODEL:HP-ZA");
var boilerPlant=new EawUniversalGenerationPlant(new[]{boilerPhysical},
    new EawUniversalGenerationControl("Single","BOILER-ZB",null,null,null),"MODEL:BOILER-ZB");
var nativeCircuit=new EawResolvedHourlyHeatingCircuit(20,-12,16,45,35,1.3,0,0,"MODEL:WP21R2B:FROZEN_CURVE");
var hpAuthored=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,3,
    false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
    new H5056SystemOverrides(),true,"MODEL:HP_AUTHORED");
var boilerAuthored=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,3,
    false,"BOILER",null,null,null,null,null,null,null,null,
    new H5056SystemOverrides(),true,"MODEL:BOILER_AUTHORED");
EawHeatingSystem HeatFor(string zone,EawHeatGeneratorData author,EawUniversalGenerationPlant frozen)=>
    new EawHeatingSystem("SOURCE:","MODEL:HP_"+zone,false) {Data=
        new EawHeatingSystemData(new[]{new ZoneId(zone)},null,null,null,author,null,
            Array.Empty<H5056HeatingDhwDefinition>(),default,true,"MODEL:AUTHORED")
        {ResolvedGenerationPlant=frozen,ResolvedHourlyHeatingCircuit=nativeCircuit}};
var heatSystems=new[]{HeatFor("ZA",hpAuthored,hpPlant),HeatFor("ZB",boilerAuthored,boilerPlant)};
var plantLinks=new[]{
    new EawSourceLink(0,new Dictionary<string,double>{{"ZA",1}},"MODEL:ZA_PHYSICAL_PLANT"),
    new EawSourceLink(1,new Dictionary<string,double>{{"ZB",1}},"MODEL:ZB_PHYSICAL_PLANT")};
var terminalHeat=Enumerable.Repeat(2900d,expected).ToArray();
var terminalCool=Enumerable.Repeat(5000d,expected).ToArray();
var terminals=new[]{
    new EawHourlyEmitterCapacitySchedule("ZA","MEASURED:ZA_DELIVERABLE",terminalHeat,terminalCool),
    new EawHourlyEmitterCapacitySchedule("ZB","MEASURED:ZB_DELIVERABLE",terminalHeat,terminalCool)};
// Negative input-contract checks are executed before the annual solve.
void ExpectedHold(Action action,string code)
{
    try {action();throw new Exception("R2B missing HOLD: "+code);}
    catch(InvalidOperationException e) when(e.Message.Contains(code,StringComparison.Ordinal)) { }
}
var dummySource=new EawIso52016HumanJ2CoupledSource(new EawIso52016MultizoneTransaction(bridge,mat),
    bridge,mat,human);
var baseSystems=new EawBuildingSystems {HourlySourceCouplingLinks=plantLinks,Heating=heatSystems,
    HourlyEmitterAvailableCapacities=terminals};
ExpectedHold(()=>new SameHourPlantSource(dummySource,baseSystems with{
    HourlySourceCouplingLinks=Array.Empty<EawSourceLink>()},mat),"missing frozen plant-to-zone");
ExpectedHold(()=>new SameHourPlantSource(dummySource,baseSystems with{
    HourlyEmitterAvailableCapacities=terminals.Take(1).ToArray()},mat),"terminal capacity ownership missing");
ExpectedHold(()=>new SameHourPlantSource(dummySource,baseSystems with{
    HourlyEmitterAvailableCapacities=terminals.Select((x,i)=>i==0?x with{
        AvailableHeatingWatts=Enumerable.Repeat(-1d,expected).ToArray()}:x).ToArray()},mat),
    "invalid terminal heat power evidence");
ExpectedHold(()=>new SameHourPlantSource(dummySource,baseSystems with{
    HourlySourceCouplingLinks=plantLinks.Concat(new[]{plantLinks[0]}).ToArray()},mat),
    "duplicate or missing generator identity");
ExpectedHold(()=>new SameHourPlantSource(dummySource,baseSystems with{
    HourlyEmissionAuxiliaryDevices=new[]{new En15316Part2HourlyDeliveryRuntime.Auxiliary(
        "PUMP-UNWIRED","DISTRIBUTION","PRODUCT:PUMP-UNWIRED",
        Enumerable.Repeat(20d,expected).ToArray(),Enumerable.Repeat(1d,expected).ToArray())}},mat),
    "water-side emitter or pump physics requires native same-hour coupled model");
Console.WriteLine("WP21 R2B source negative gates: 5/5 PASS (including unresolved physical pump)");

// R7: rerun the physically coupled year via the genuine Stage-C entry point,
// with the SAME frozen source provenance. Its read-only physical lighting
// energy must survive the Calculate result, without claiming H5050 admission.
var stageCModel=new EawModel("WP05 R7 full-year coupled Stage-C", "MODEL:WP05R7:STAGEC_8760", false)
{
    ResolvedEpbModel=resolved,
    AuthoringRoute="HOURLY_EPW",
    Systems=new EawBuildingSystems("WP05 R7 source Stage J","MODEL:WP05R7:STAGEJ",false)
    {
        NativeAirNetworks=new[]{network}, NativeAhus=new[]{ahuFrozen},
        NativeCo2Zones=passports,
        Heating=heatSystems,
        HourlySourceCouplingLinks=plantLinks,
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
   stageC.Result.Data?.ThermalBalance is not { } stageThermal || stageThermal.Zones.Count!=2)
    throw new InvalidOperationException("WP05-R7 FULL STAGEC HOLD: "+
        string.Join(" || ",stageC.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
var physicalProof=stageC.Result.Data.SameHourGeneratorSourceEvidence
    ??throw new InvalidOperationException("WP21-R2B HOLD: no accepted physical generator receipts in Stage-C");
if(physicalProof.Count!=expected*2 ||
   physicalProof.Count(r=>r.SystemId=="HeatingSystem-1")!=expected ||
   physicalProof.Count(r=>r.SystemId=="HeatingSystem-2")!=expected)
    throw new InvalidOperationException("WP21-R2B HOLD: actual yearly generator state not committed once per physical plant");
var annual=physicalProof.Where(r=>r.PreparedHour>=first.InitializationHours).ToArray();
if(annual.Length!=8760*2 ||annual.Any(r=>r.GeneratedHeatKwh+1e-6<r.RoomHeatKwhByZone.Values.Sum()+r.NonRecoverableDistributionKwh||
    r.CarrierInputKwh<0 ||r.CarrierInputKwh>1e8))
    throw new InvalidOperationException("WP21-R2B HOLD: missing physical delivery or impossible carrier receipt");
if(stageC.Result.Data.UnifiedDeviceEnergyProof?.FullAcCertified == true)
    throw new InvalidOperationException("WP21-R2B HOLD: no all-device national evidence should be certified");
Console.WriteLine($"WP21 R2B REAL NATIVE STAGEC TWO-ZONE GENERATORS PASS: {expected} prepared hours x 2; annual generator={annual.Sum(r=>r.GeneratedHeatKwh):R} kWh, carrier={annual.Sum(r=>r.CarrierInputKwh):R} kWh; AC HOLD");
var hourAudit=stageC.Result.Data.SameHourGeneratorSourceAudit
    ??throw new Exception("WP21 R2B missing independent full-hour audit");
if(hourAudit.PreparedHours!=expected||hourAudit.AnnualHours!=8760||hourAudit.PlantCount!=2||
   hourAudit.PhysicalHourReceipts!=2*expected||hourAudit.WholeAcCertified||
   hourAudit.AcceptedHourVectorSha256.Length!=64 ||
   Math.Abs(hourAudit.AnnualGeneratorHeatKwh-hourAudit.AnnualRoomHeatKwh-hourAudit.AnnualDistributionLossKwh)>1e-6)
    throw new Exception("WP21 R2B independent annual source audit failed");
var reverified=AcceptedHourPlantAudit.Verify(physicalProof,stageThermal,rawMat,stageCModel.ValueFingerprint);
if(reverified.AcceptedHourVectorSha256!=hourAudit.AcceptedHourVectorSha256)
    throw new Exception("WP21 R2B raw all-hour source digest was not deterministic");
ExpectedHold(()=>AcceptedHourPlantAudit.Verify(physicalProof.Skip(1).ToArray(),stageThermal,rawMat,stageCModel.ValueFingerprint),
    "missing plant-hour receipt");
ExpectedHold(()=>AcceptedHourPlantAudit.Verify(physicalProof.Select((r,i)=>i==0?r with{
    PreparedHour=r.PreparedHour+1}:r).ToArray(),stageThermal,rawMat,stageCModel.ValueFingerprint),
    "duplicate, lost or shifted physical device hour");
ExpectedHold(()=>AcceptedHourPlantAudit.Verify(physicalProof.Select((r,i)=>i==1800?r with{
    RoomHeatKwhByZone=r.RoomHeatKwhByZone.ToDictionary(x=>x.Key,x=>x.Value+1)}:r).ToArray(),
    stageThermal,rawMat,stageCModel.ValueFingerprint),"accepted ISO heat != physical generator room heat");
ExpectedHold(()=>AcceptedHourPlantAudit.Verify(physicalProof.Select((r,i)=>i==1500?r with{
    CarrierInputKwh=r.CarrierInputKwh+1}:r).ToArray(),stageThermal,rawMat,stageCModel.ValueFingerprint),
    "generator, emitter and distribution first-law mismatch");
Console.WriteLine($"WP21 R2B all-hour source SHA256={hourAudit.AcceptedHourVectorSha256}; independent audit 4/4 tampering gates PASS; annual electricity={hourAudit.AnnualElectricityKwh:R} kWh, fuel/other={hourAudit.AnnualOtherCarrierKwh:R} kWh");
// Counterfactual with IDENTICAL frozen thermal/ventilation/optical sources but
// without the physical plant cap must differ in at least one accepted hour.
var baselineModel=stageCModel with{Systems=stageCModel.Systems! with{
    Heating=Array.Empty<EawHeatingSystem>(),
    HourlySourceCouplingLinks=Array.Empty<EawSourceLink>(),
    HourlyEmitterAvailableCapacities=Array.Empty<EawHourlyEmitterCapacitySchedule>()}};
var baseline=BuildingEnergyCalculationCoordinator.Execute(baselineModel);
if(baseline.Result.Data?.ThermalBalance is not { } baseThermal||
   baseline.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
    throw new InvalidOperationException("WP21 R2B counterfactual baseline failed");
var roomDiff=stageThermal.Zones.Sum(z=>{
    var before=baseThermal.Zones.Single(k=>k.ZoneId==z.ZoneId).Hourly!.SignedLoadWatts;
    var after=z.Hourly!.SignedLoadWatts;
    return before.Zip(after,(a,b)=>Math.Abs(a-b)).Sum();
});
if(!(roomDiff>1))throw new Exception("WP21 R2B generator limit did not physically affect the accepted coupled zone hours");
Console.WriteLine($"WP21 R2B native zone-temperature/heat delivery feedback counterfactual PASS: signed thermal room load difference={roomDiff:R} W-samples");

if(stageC.Result.Data.SourceClosure.IsClosed)
    throw new InvalidOperationException("WP05-R7: StageC M2 preview must not claim full normative source closure");
if(stageC.Result.Data.AcceptedLightingByPreparedHour?.Count!=expected ||
   stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId is null)
    throw new InvalidOperationException("WP05-R7: accepted source-exact physical lighting energy not preserved by Stage-C");
Console.WriteLine($"WP05 R7 FULL STAGE-C M2 PASS: 8760+744 h, joint 2-zone ISO52016/7730/J2/simple shade/lux, physical light kWh={stageC.Result.Data.ReadOnlyLightingAnnualElectricityKwhByZoneId["ZA"]:R}; national H5050 CLOSED=false");

// Negative contract: missing actual Stage J2 cannot be upgraded from Stage J.
var pressureOnly=new VentilationHourlyCouplingAdapter(new[]{network},demands,exterior,
    mat.InputsByZoneId.Keys.ToArray(),first.InitializationHours,first.AnnualHours);
try
{
    EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"INVALID",
        nativeAirNetwork:pressureOnly,approvedSharedWallLayers:owners,coupledHuman:human);
    throw new Exception("WP05R6 FAIL: missing Stage J2 passed");
}
catch(Exception e) when(e is InvalidOperationException or NotSupportedException && e.Message.Contains("WP05-R6-HOLD"))
{Console.WriteLine("WP05R6 PASS: rejected missing J2 real source");}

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

