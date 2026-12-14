using System;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyRuntime;
int pass=0;
void Check(bool yes,string context){if(!yes)throw new Exception("FAILED "+context);pass++;}
void Near(double result,double expected,string context){Check(Math.Abs(result-expected)<1e-10,context+": "+result+" != "+expected);}
void Reject(Action call,string error){try{call();}catch(InvalidOperationException e){Check(e.Message.Contains(error,StringComparison.Ordinal),"error context "+error+" but "+e.Message);return;}catch(ArgumentException e){Check(e.Message.Contains(error,StringComparison.Ordinal),"error context "+error+" but "+e.Message);return;}throw new Exception("Expected "+error);}
const string authority="BS EN 15316-2:2017 Annex B INFORMATIVE";
EawEn15316Part2EmissionAuthoring Auth(string service,string selector)=>new(){Mode="HOURLY_PERFORMANCE",Method="HOURLY",Applicability="LOW_HEIGHT",DataBasis="ANNEX_B_INFORMATIVE",AuthorityReference=authority,EmitterCategory=service=="HEATING"?"air_heating":"cooling_ceiling",ControllerCategory="pi_optimized",AutomationCategory="standalone",HydraulicCategory="product_approved",RoomHeightByZone="Z|3",AuxiliaryOwnership="NONE",AnnexBCategorySelection=selector};
var cool=Auth("COOLING","table=B11;control=pi_optimized;cert=certified;system=ceiling_cooling;automation=standalone");
var frozen=cool.Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER")!;
Near(frozen.DeclaredTemperatureVariationK!.Value,-1.5,"B11 sum -0.5 -0.2 -0.3 -0.5");
Check(frozen.ExecutionMode=="HOURLY_PERFORMANCE","cooling opt-in frozen");
Check(frozen.CoolingSignStatus.Contains("SIGNED_SETPOINT"),"signed cooling owned");
Check(frozen.VariationSourceReference.Contains("B.11"),"B11 source trace");
var hot=Auth("HEATING","table=B5;region=external_wall_region;category=air_zone_p_1k;intermittent=integrated_feedback").Freeze("HEATING",new[]{"Z"},"ZONE_MANAGER")!;
Near(hot.DeclaredTemperatureVariationK!.Value,0.9,"B5 combined plus signed intermittent");
var air=Auth("HEATING","table=B6;system=room_temperature_cascade_supply;control=high_control_quality").Freeze("HEATING",new[]{"Z"},"ZONE_MANAGER")!;
Near(air.DeclaredTemperatureVariationK!.Value,1.0,"B6 exact row");
Check(air.VariationSourceReference.Contains("B.6"),"B6 source trace");
foreach(var (control,u,c) in new[]{("unregulated_central_supply",-2.5,-2.5),("master_room_or_one_pipe",-2.0,-1.8),("room_temperature_control",-1.8,-1.6),("p_controller_pre_1988",-1.4,-1.4),("p_controller",-1.2,-0.7),("pi_controller",-1.2,-0.7),("pi_optimized",-0.9,-0.5)})
{
 var a=ResolveB11($"table=B11;control={control};cert=uncertified;system=fan_coil_ceiling;automation=standalone");
 var b=ResolveB11($"table=B11;control={control};cert=certified;system=fan_coil_ceiling;automation=standalone");
 Near(a.ShiftK,u-0.3-0.5,"B11 uncertified "+control);
 Near(b.ShiftK,c-0.3-0.5,"B11 certified "+control);
}
foreach(var (emitter,value) in new[]{("floor_cooling",-1.4),("wall_cooling",-1.1),("ceiling_cooling",-0.2),("fan_coil_ceiling",0d),("fan_coil_external_wall",-0.4)})
 Near(ResolveB11($"table=B11;control=pi_optimized;cert=certified;system={emitter};automation=standalone").ShiftK,value-1.3,"B11 all system rows");
foreach(var (aut,delta) in new[]{("standalone",-0.5),("self_adaptive_start_stop",-1d),("networked_interaction",-1.2)})
 Near(ResolveB11($"table=B11;control=pi_optimized;cert=certified;system=ceiling_cooling;automation={aut}").ShiftK,-0.5-0.2-0.3+delta,"B11 automation");
foreach(var (cat,external,internalTemp) in new[]{("air_zone_p_1k",1.2,1.6),("air_central_master_plus_pilot_plus_single_room_p_1k",1.1,1.5),("electric_direct_or_air_single_room_p_1k",1.1,1.5),("electric_direct_or_air_single_room_pi_optimized",.7,1.1),("storage_unregulated_no_external_temp_charging",2.7,3.1),("storage_p_1k_external_temp_charging",1.5,1.9),("storage_pid_optimized_external_temp_charging",1.1,1.5)})
 {
 Near(ResolveB56($"table=B5;region=external_wall_region;category={cat};intermittent=integrated_feedback").ShiftK,external-.3,"B5 outer region "+cat);
 Near(ResolveB56($"table=B5;region=internal_wall_region;category={cat};intermittent=integrated_feedback").ShiftK,internalTemp-.3,"B5 inner region "+cat);
 }
foreach(var (sys,low,high) in new[]{("room_temperature",1.8,1.3),("room_temperature_cascade_supply",1.2,1.0),("exhaust_air_temperature",1.9,1.5),("recirculation_air_heating_room_temperature",1.1,.7)})
{
 Near(ResolveB56($"table=B6;system={sys};control=low_control_quality").ShiftK,low,"B6 low "+sys);
 Near(ResolveB56($"table=B6;system={sys};control=high_control_quality").ShiftK,high,"B6 high "+sys);
}
Reject(()=>ResolveB11("table=B11;control=pi_optimized;cert=certified;system=unknown;automation=standalone"),"SELECTOR-004");
Reject(()=>ResolveB11("table=B11;control=pi_optimized;cert=certified;system=ceiling_cooling;automation=standalone;extra=2"),"SELECTOR-003");
Reject(()=>ResolveB56("table=B5;region=external_wall_region;category=air_zone_p_1k;intermittent=foo"),"B5-002");
Reject(()=>(cool with {DeclaredTemperatureVariationK=-3}).Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER"),"4C-003");
Reject(()=>(cool with{DeclaredTemperatureVariationK=1,AnnexBCategorySelection="",VariationSourceReference="PRODUCT:check"}).Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER"),"4A-006");
Reject(()=>(Auth("HEATING","table=B6;system=room_temperature;control=low_control_quality") with{Method="MONTHLY_YEARLY"}).Freeze("HEATING",new[]{"Z"},"ZONE_MANAGER"),"4C-001");
Reject(()=>(Auth("HEATING","table=B6;system=room_temperature;control=low_control_quality") with{Applicability="LARGE_ROOM",RoomHeightByZone="Z|10"}).Freeze("HEATING",new[]{"Z"},"ZONE_MANAGER"),"4C-004");
Reject(()=>(cool with{DataBasis="PRODUCT"}).Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER"),"4C-007");
Reject(()=>(cool with{MonthlyHeatingComponentsK="str=0;ctr=0;emb=0;rad=0;im_ctr=0;im_emit=0;hydr=0;aut=0"}).Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER"),"4C-005");
Reject(()=>(cool with{AuxiliaryOwnership="EN15316_2",AuxiliaryDeviceId="COOL_FAN"}).Freeze("COOLING",new[]{"Z"},"ZONE_MANAGER"),"4C-006");
Check(frozen.PhysicalEnergyLedgerOwnership=="EN15316_1_STAGE3C_UNCHANGED","physical ledger unchanged");
Check(Boundary.Contains("NON_ADDITIVE"),"nonadditive result declared");

// Actual native two-pass integration on a 24-hour two-zone Annex-D fixture.
var source=new EpbSourceReference("EN2_STAGE4C_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"Independent Stage4C two-pass runtime fixture");
var model=BuildModel();var construction=BuildConstruction(model,source);var climate=BuildClimate(source);
EawUseContextDefinition Use(string id) {
    if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))throw new Exception("missing operating profile");
    return new EawUseContextDefinition(id,20,26,"STAGE4C_FIXTURE",Array.Empty<string>(),op,opSource,false,false);
}
var uses=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){{"ZA",Use("OFFICE")},{"ZB",Use("EDUCATION")}};
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
  ["ZA"]=new("ZA",true,true,false,false,null,null,false,"fixture",Array.Empty<string>()),
  ["ZB"]=new("ZB",true,true,false,false,null,null,false,"fixture",Array.Empty<string>()),
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,
    new[]{new EawInterzoneAirflowDefinition("ZA","ZB",0.02,source)},systems);
Check(resolved.IsResolved,"Stage4C fixture resolved with Annex D ownership");
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady,"Stage4C fixture hourly materialization ready");
var baseline=EawIso52016HourlyExecutor.Execute(mat);
Check(baseline.Method==EpbThermalBalanceMethod.Hourly,"Stage4C baseline hourly ISO52016");
var hfreeze=new EawEn15316Part2EmissionAuthoring {Mode="HOURLY_PERFORMANCE",Method="HOURLY",Applicability="LOW_HEIGHT",
   DataBasis="PRODUCT",AuthorityReference="PRODUCT:hourly-temperature-heat",EmitterCategory="radiator",ControllerCategory="pi",
   AutomationCategory="standalone",HydraulicCategory="balanced",RoomHeightByZone="ZA|3;ZB|3",AuxiliaryOwnership="NONE",
   DeclaredTemperatureVariationK=1,VariationSourceReference="PRODUCT:tested-heating-shift"}.Freeze("HEATING",new[]{"ZA","ZB"},"ZONE_MANAGER")!;
var cfreeze=new EawEn15316Part2EmissionAuthoring {Mode="HOURLY_PERFORMANCE",Method="HOURLY",Applicability="LOW_HEIGHT",
   DataBasis="PRODUCT",AuthorityReference="PRODUCT:hourly-temperature-cool",EmitterCategory="ceiling_cooling",ControllerCategory="pi",
   AutomationCategory="standalone",HydraulicCategory="balanced",RoomHeightByZone="ZA|3;ZB|3",AuxiliaryOwnership="NONE",
   DeclaredTemperatureVariationK=-1,VariationSourceReference="PRODUCT:tested-cooling-shift"}.Freeze("COOLING",new[]{"ZA","ZB"},"ZONE_MANAGER")!;
var coupled=Execute(mat,baseline,new[]{hfreeze,cfreeze});
Check(coupled.Status.StartsWith("RESEARCH_TWO_PASS_COMPLETE",StringComparison.Ordinal),"Stage4C real double ISO52016 execution completed");
Check(coupled.Zones.Count==2&&coupled.Zones.All(z=>z.MonthlyHeatingDifferenceKwh.Count==12 && z.MonthlyCoolingDifferenceKwh.Count==12),"Stage4C monthly output for two zones");
Check(coupled.Zones.All(z=>z.AdjustedHeatingKwh>=z.BaselineHeatingKwh-1e-6),"Stage4C heating shift increases or preserves demand");
Check(coupled.Zones.All(z=>z.AdjustedCoolingKwh>=z.BaselineCoolingKwh-1e-6),"Stage4C cooling shift increases or preserves demand");
Check(coupled.Zones.All(z=>Math.Abs(z.MonthlyHeatingDifferenceKwh.Sum()-(z.AdjustedHeatingKwh-z.BaselineHeatingKwh))<1e-6),"Stage4C heating energy is difference in two ISO runs");
Check(coupled.Zones.All(z=>Math.Abs(z.MonthlyCoolingDifferenceKwh.Sum()-(z.AdjustedCoolingKwh-z.BaselineCoolingKwh))<1e-6),"Stage4C cooling energy is difference in two ISO runs");
var neutral=Execute(mat,baseline,new[]{hfreeze with{DeclaredTemperatureVariationK=0},cfreeze with{DeclaredTemperatureVariationK=0}});
Near(neutral.AnnualHeatingDifferenceKwh,0,"Stage4C zero-shift identical heat");
Near(neutral.AnnualCoolingDifferenceKwh,0,"Stage4C zero-shift identical cool");
Check(mat.InputsByZoneId.Values.All(i=>i.Boundary.HeatingSetpointCelsius.Zip(i.Boundary.CoolingSetpointCelsius,(x,y)=>x<y).All(x=>x)),"Stage4C baseline inputs not mutated");
Reject(()=>Execute(mat,baseline,new[]{hfreeze,hfreeze}),"4C-106");
Reject(()=>Execute(mat,baseline,new[]{hfreeze with{DeclaredTemperatureVariationK=5},cfreeze with{DeclaredTemperatureVariationK=-5}}),"4C-108");
Console.WriteLine($"EN15316-2 Stage 4C: {pass}/{pass} PASS");

// Stage 4C.1 source-owned full physical second-pass fixture, including 2-zone Annex-D.
var timeCount=mat.InputsByZoneId["ZA"].Boundary.Count;
var hLimit=Enumerable.Repeat(150d,timeCount).ToArray();
var cLimit=Enumerable.Repeat(200d,timeCount).ToArray();
var capacityZA=new EawHourlyEmitterCapacitySchedule("ZA","MEASURED:ZA_available_terminal_w",hLimit,cLimit);
var capacityZB=new EawHourlyEmitterCapacitySchedule("ZB","PRODUCT:ZB_available_terminal_w",hLimit,cLimit);
var fan=new En15316Part2HourlyDeliveryRuntime.Auxiliary(
    "FCU-1","EMISSION","PRODUCT:FCU_FAN_W",Enumerable.Repeat(70d,timeCount).ToArray(),
    Enumerable.Repeat(.5d,timeCount).ToArray());
var central=new En15316Part2HourlyDeliveryRuntime.Auxiliary(
    "AHU-1","VENTILATION","MEASURED:AHU_W",Enumerable.Repeat(130d,timeCount).ToArray(),
    Enumerable.Repeat(1d,timeCount).ToArray());
EawModel CoupledModel(EawHourlyEmitterCapacitySchedule[] caps,params En15316Part2HourlyDeliveryRuntime.Auxiliary[] devs)
    =>new(){Systems=new EawBuildingSystems(){HourlyEmitterAvailableCapacities=caps,
       HourlyEmissionAuxiliaryDevices=devs}};
var capped=CoupledModel(new[]{capacityZA,capacityZB},fan,central);
var physical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(capped,mat);
Check(physical is not null,"4C1 physical Calculate projection returned");
Check(physical!.Zones.Count==2,"4C1 entire AnnexD building accounted");
Check(physical.Building.StepCount==mat.InputsByZoneId["ZA"].AnnualHours,"4C1 warmup excluded from reporting");
Check(physical.Building.Devices.Count==2 && physical.Building.Owners.Count==5,"4C1 exclusive building devices owners");
Check(physical.Building.HeatingUnmetKwh.Sum()+physical.Building.CoolingUnmetKwh.Sum()>0,"4C1 equipment shortage from SAME physical state");
Check(physical.Zones.All(z=>z.Hours.All(h=>
    Math.Abs(h.RequiredHeatingKwh-h.DeliveredHeatingKwh-h.UnmetHeatingKwh)<1e-8 &&
    Math.Abs(h.RequiredCoolingKwh-h.DeliveredCoolingKwh-h.UnmetCoolingKwh)<1e-8)),"4C1 conservation at every hour");
Check(physical.Building.HeatingDeliveredKwh.Sum()<baseline.AnnualHeatingNeedKilowattHours+1e-7,"4C1 limited room delivery");
Check(physical.PhysicalThermalBalance.Zones.Any(z=>z.Hourly!.OperativeTemperatureCelsius.Zip(
    baseline.Zones.Single(b=>b.ZoneId==z.ZoneId).Hourly!.OperativeTemperatureCelsius,
    (x,y)=>Math.Abs(x-y)>1e-5).Any(v=>v)),"4C1 thermal state reacts to limiting emitter capacity");
var expectedAux=mat.InputsByZoneId["ZA"].AnnualHours * (70*.5+130)/1000d;
Check(Math.Abs(physical.Building.Owners.Sum(x=>x.TotalKwh)-expectedAux)<1e-6,"4C1 no auxiliary double posting");
Check(Math.Abs(physical.Building.Owners.Single(x=>x.Owner=="VENTILATION").TotalKwh-
    mat.InputsByZoneId["ZA"].AnnualHours*.130)<1e-6,"4C1 central fan belongs to ventilation");
Check(physical.Boundary.Contains("NO_H505X_POSTING"),"4C1 separate ledger");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    CoupledModel(new[]{capacityZA}),mat),"EXEC-001");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    CoupledModel(new[]{capacityZA with{Source=""},capacityZB}),mat),"EXEC-002");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    CoupledModel(new[]{capacityZA,capacityZB},fan,fan),mat),"BLD-004");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    CoupledModel(new[]{capacityZA,capacityZB},fan with{PowerW=new[]{12d}}),mat),"CALC-007");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    CoupledModel(Array.Empty<EawHourlyEmitterCapacitySchedule>(),fan),mat),"CALC-001");
// Public production Calculate entry point, not just a direct reconciliation call.
var fullCalculate=BuildingEnergyCalculationCoordinator.Execute(capped with{ResolvedEpbModel=resolved,IsPlaceholder=false});
if(fullCalculate.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
    Console.WriteLine("CALCULATE_DIAGNOSTICS: "+string.Join(" | ",fullCalculate.Diagnostics.Entries.Select(d=>d.Code+": "+d.Message)));
Check(fullCalculate.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,"4C1 StageC production Calculate completes");
Check(fullCalculate.Result.Data?.HourlyEn15316Part2Physical is not null,"4C1 physical building ledger attached to Calculate result");
Check(fullCalculate.Result.Data!.HourlyEn15316Part2Physical!.Building.Devices.Count==2,"4C1 devices attached to Calculate");
Check(fullCalculate.Diagnostics.Entries.Any(d=>d.Code=="EAW-EN15316-2-4C1-100"),"4C1 Calculate emits physical closure diagnostics");

Console.WriteLine($"Stage4C.1 real AnnexD ISO52016 physical closure: {pass}/{pass} cumulative PASS");

// Stage 4C.1 hydronic C.4 -> ISO 52016 coupled iteration; 2 independent
// source-backed water branches and explicit source ON-power ceilings.
var c4=new EawFrozenEn15316C4Emission(1.3,30,10,1.3,1.16,70,1,
    "DIRECT","POWER_PER_ZONE_IDENTICAL","ON_OFF","PRODUCT:radiator-type-13");
EawHourlyC4HydronicBoundary Hydronic(string zone,double inlet,double peak,bool modulating=false) =>
    new(zone,"MEASURED:terminal-water-branch-"+zone,c4,
        Enumerable.Repeat(inlet,timeCount).ToArray(),
        Enumerable.Repeat(peak,timeCount).ToArray(),
        Enumerable.Repeat(1d,timeCount).ToArray(),
        Enumerable.Repeat(1d,timeCount).ToArray(),modulating);
var hydronicModel=new EawModel{Systems=new EawBuildingSystems{
    HourlyC4HydronicBoundaries=new[]{Hydronic("ZA",38,5),Hydronic("ZB",38,5)},
    HourlyEmissionAuxiliaryDevices=new[]{fan,central}
}};
var hydraulic=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(hydronicModel,mat);
Check(hydraulic is not null,"4C1 C4 two-zone hydronic Calculate projection");
Check(hydraulic!.HydronicZones.Count==2,"4C1 both independent C4 branches present");
Check(hydraulic.HydronicIterations.HasValue&&hydraulic.HydronicIterations>1,
    "4C1 C4 room-temperature iteration executed");
Check(hydraulic.HydronicTemperatureResidualC<=.015,
    "4C1 fixed point converged within declared tolerance");
Check(hydraulic.HydronicZones.All(z=>z.Hours.All(h=>
    h.ActualOnHours<=h.AllowedOnFraction+1e-3&&
    Math.Abs(h.WaterExtractedKwh-h.DeliveredRoomEnergyKwh)<.003&&
    h.EmitterOnPowerKw<=h.SourceOnPowerLimitKw+1e-5)),
    "4C1 hourly water to room enthalpy, source ON power, duty closure");
Check(hydraulic.Building.Devices.Count==2,"4C1 hydronic integration does not duplicate fans");
Check(hydraulic.Boundary.Contains("NO_GENERATOR_DISPATCH"),"4C1 hydronic source boundary visible");
Reject(()=>En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",45,.05),Hydronic("ZB",45,.05)},
    Array.Empty<EawHourlyEmitterCapacitySchedule>()),"HYD-006");
var modulated=En15316AnnexC4EmitterRuntime.EvaluateOnCapacity(20,45,
    1.3,30,10,1.3,1.16,70,false,0.1);
Check(modulated.HeatPowerKw>0&&modulated.HeatPowerKw<1.3,
    "4C1 source power can be reduced via explicitly modulated water flow");
Reject(()=>En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",38,5),Hydronic("ZA",38,5)},
    new[]{capacityZB}),"HYD-009");
Reject(()=>En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",38,5)},
    Array.Empty<EawHourlyEmitterCapacitySchedule>()),"HYD-011");
Reject(()=>En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",38,5) with {AllowedOnFraction=new[]{1d}}, Hydronic("ZB",38,5)},
    Array.Empty<EawHourlyEmitterCapacitySchedule>()),"HYD-004");
var waterNoHeat=En15316AnnexC4EmitterRuntime.EvaluateOnCapacity(85,40,1.3,30,10,1.3,1.16,70,false);
Check(waterNoHeat.HeatPowerKw==0,"4C1 radiator cannot heat room warmer than source");
Console.WriteLine($"Stage4C.1 hydronic water-to-room: {pass}/{pass} cumulative PASS");

var hydronicProduction=BuildingEnergyCalculationCoordinator.Execute(hydronicModel with {
    ResolvedEpbModel=resolved,IsPlaceholder=false});
if(hydronicProduction.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
    Console.WriteLine("HYDRONIC_CALC_DIAGNOSTICS: "+string.Join(" | ",
        hydronicProduction.Diagnostics.Entries.Select(d=>d.Code+": "+d.Message)));
Check(hydronicProduction.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
    "4C1 hydronic production Calculate executes");
Check(hydronicProduction.Result.Data!.HourlyEn15316Part2Physical!.HydronicZones.Count==2,
    "4C1 full Calculate materializes C4 zone ledger");
Check(hydronicProduction.Diagnostics.Entries.Any(d=>d.Code=="EAW-EN15316-2-4C1-HYD-100"),
    "4C1 production Calculate exposes water source boundary diagnostic");
var mC4=En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",45,.20,true),Hydronic("ZB",45,.20,true)},
    Array.Empty<EawHourlyEmitterCapacitySchedule>());
Check(mC4.WaterZones.All(z=>z.Hours.All(h=>h.EmitterOnPowerKw<=.200001)),
    "4C1 explicitly modulating emitter never exceeds source ON-power");
Check(mC4.WaterZones.All(z=>Math.Abs(z.AnnualWaterHeatKwh-z.AnnualDeliveredRoomHeatKwh)<.005),
    "4C1 annual water/room delivered heat reconciled excluding initialization");
var noFlow=En15316C4IsoCoupledRuntime.Execute(mat,
    new[]{Hydronic("ZA",38,5) with{FlowAvailableFraction=Enumerable.Repeat(0d,timeCount).ToArray()},
          Hydronic("ZB",38,5)},Array.Empty<EawHourlyEmitterCapacitySchedule>());
Check(noFlow.WaterZones.Single(z=>z.ZoneId=="ZA").AnnualDeliveredRoomHeatKwh==0,
    "4C1 hydraulic branch without circulation transfers no heat");
Console.WriteLine($"Stage4C.1 full production C4/ISO coupling: {pass}/{pass} cumulative PASS");




// Stage 4C.2: frozen single plant, two C.4 radiators, explicit zone weights.
var sourcePlant = new EawUniversalGenerationPlant(
    new[]{new EawUniversalGenerator("plant-boiler",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
        3,3,3,null,null,.90,null,null,null,null,true,false,"PRODUCT:boiler-3kw")},
    new EawUniversalGenerationControl("Single","plant-boiler",null,null,null),"PRODUCT:plant");
var sourceCircuit=new EawResolvedHourlyHeatingCircuit(20,-12,16,50,40,1.3,0,0,"MODEL:frozen-source-curve");
var authorGenerator=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,3,
    false,"BOILER",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"PRODUCT:boiler-3kw");
var sourceHeatingData=new EawHeatingSystemData(new[]{new ZoneId("ZA"),new ZoneId("ZB")},
    null,null,null,authorGenerator,null,Array.Empty<H5056HeatingDhwDefinition>(),default,true,"PRODUCT:source")
    {ResolvedGenerationPlant=sourcePlant,ResolvedHourlyHeatingCircuit=sourceCircuit};
var sourceLink=new EawSourceLink(0,
    new Dictionary<string,double>(StringComparer.Ordinal){{"ZA",.5},{"ZB",.5}},"MODEL:authored-plant-topology");
var sourceSystems=new EawBuildingSystems{
    HourlySourceCouplingLinks=new[]{sourceLink},
    Heating=new[]{new EawHeatingSystem{Data=sourceHeatingData}},
    HourlyC4HydronicBoundaries=new[]{Hydronic("ZA",38,5,true),Hydronic("ZB",38,5,true)},
    HourlyEmissionAuxiliaryDevices=new[]{fan,central}
};
var sourcePlants=En15316SourceChainRuntime.Resolve(sourceSystems,mat);
Check(sourcePlants.Count==1&&sourcePlants[0].Emitters.Count==2,"4C2 frozen 2-zone source linked exactly once");
var weatherSteps=mat.PreparedWeatherSamples.Select((x,i)=>new HourlyGenerationProductionRuntime.WeatherStep(
    mat.InputsByZoneId["ZA"].Boundary.DurationSeconds[i]/3600,x.DryBulbTemperatureC)).ToArray();
var syntheticNeed=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal){
    ["ZA"]=Enumerable.Repeat(.4d,timeCount).ToArray(),
    ["ZB"]=Enumerable.Repeat(.6d,timeCount).ToArray()};
var dispatched=En15316SourceChainRuntime.Dispatch(sourcePlants,syntheticNeed,weatherSteps);
Check(dispatched.Count==1&&dispatched[0].Hours.Count==timeCount,"4C2 source has a single chronological dispatch");
Check(dispatched[0].Hours.All(h=>Math.Abs(h.FirstLawResidualKwh)<1e-8),"4C2 generator+distribution energy conservation");
Check(dispatched[0].Hours.All(h=>h.CarrierInputKwh>=h.GeneratedKwh-1e-8),"4C2 boiler input not counted as thermal output");
Check(dispatched[0].Hours.All(h=>h.GeneratedKwh<=3.0000001),"4C2 generator nameplate cap per source, not per emitter");
var zeroAlloc=En15316SourceChainRuntime.Allocate(2,
    new Dictionary<string,double>{{"ZA",0},{"ZB",1}},sourceLink.AllocationWeights);
Check(zeroAlloc["ZA"]==0&&Math.Abs(zeroAlloc["ZB"]-1)<1e-9,"4C2 no heat allocation to inactive zone");
var scarceAlloc=En15316SourceChainRuntime.Allocate(.8,
    new Dictionary<string,double>{{"ZA",.4},{"ZB",1}},sourceLink.AllocationWeights);
Check(Math.Abs(scarceAlloc["ZA"]-.4)<1e-9&&Math.Abs(scarceAlloc["ZB"]-.4)<1e-9,"4C2 explicit priority allocation conserves shared source");
Reject(()=>(sourceLink with{AllocationWeights=new Dictionary<string,double>{{"ZA",.7},{"ZB",.7}}}).Validate(),"4C2-001");
Reject(()=>En15316SourceChainRuntime.Resolve(sourceSystems with {
    HourlySourceCouplingLinks=new[]{sourceLink,sourceLink}},mat),"4C2-004");
Reject(()=>En15316SourceChainRuntime.Resolve(sourceSystems with {
    Heating=new[]{new EawHeatingSystem{Data=sourceHeatingData with {ResolvedHourlyHeatingCircuit=sourceCircuit with {
        NonRecoverableDistributionUaWattsPerKelvin=null,DistributionLossEnvironmentTemperatureCelsius=null}}}}},mat),"4C2-007");
// Real stateful coupled ISO run (including both start-up and reporting hours).
var sourceCoupled=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(new EawModel{Systems=sourceSystems},mat);
Check(sourceCoupled?.SourceChain is not null,"4C2 source-to-room fixed point returned");
Check(sourceCoupled!.SourceChain!.Plants.Count==1,"4C2 a single physical plant ledger committed");
Check(sourceCoupled.SourceChain.MaximumUnusedKwh<=.002,"4C2 room/source energy balance converged");
Check(sourceCoupled.SourceChain.Plants[0].Hours.All(h=>Math.Abs(h.FirstLawResidualKwh)<1e-5),"4C2 full coupled first-law conservation");
Check(sourceCoupled.HydronicZones.Count==2,"4C2 two physical C4 radiators from one source");
Check(sourceCoupled.Building.Devices.Count==2,"4C2 central and terminal auxiliaries have unique ownership");
var sourceProduction=BuildingEnergyCalculationCoordinator.Execute(new EawModel{Systems=sourceSystems,
    ResolvedEpbModel=resolved,IsPlaceholder=false});
if(sourceProduction.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
    Console.WriteLine("4C2_CALCULATE_DIAGNOSTICS: "+string.Join(" | ",sourceProduction.Diagnostics.Entries.Select(d=>d.Code+": "+d.Message)));
Check(sourceProduction.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,"4C2 actual Calculate end-to-end");
Check(sourceProduction.Result.Data?.HourlyEn15316Part2Physical?.SourceChain?.Plants.Count==1,"4C2 Calculate results expose one committed source chain");
Check(sourceProduction.Diagnostics.Entries.Any(d=>d.Code=="EAW-EN15316-2-4C2-100"),"4C2 Calculate diagnostics expose source physical closure");
// Non-recoverable distribution losses must be counted once against source heat.
var lossySystems=sourceSystems with {Heating=new[]{new EawHeatingSystem{
    Data=sourceHeatingData with{ResolvedHourlyHeatingCircuit=sourceCircuit with{
        NonRecoverableDistributionUaWattsPerKelvin=20,DistributionLossEnvironmentTemperatureCelsius=5}}}}};
var lossy=En15316SourceChainRuntime.Dispatch(
    En15316SourceChainRuntime.Resolve(lossySystems,mat),syntheticNeed,weatherSteps);
Check(lossy[0].Hours.Any(h=>h.DistributionLossKwh>0),"4C2 sourced pipe UA loss is active");
Check(lossy[0].Hours.All(h=>Math.Abs(h.GeneratedKwh-h.DistributionLossKwh-h.TerminalBudgetKwh)<1e-8),
    "4C2 direct circuit source heat equals terminal plus distribution");
// The same physical plant power ceiling applies regardless of number of served rooms.
var scarceSource=sourcePlant with{Generators=new[]{sourcePlant.Generators[0] with{
    RatedThermalPowerKilowatts=.15,DeclaredAvailablePowerAtDesignPointKilowatts=.15,
    AbsoluteThermalPowerLimitKilowatts=.15}}};
var scarceSystems=sourceSystems with{Heating=new[]{new EawHeatingSystem{
    Data=sourceHeatingData with{ResolvedGenerationPlant=scarceSource}}}};
var scarce=En15316SourceChainRuntime.Dispatch(
    En15316SourceChainRuntime.Resolve(scarceSystems,mat),syntheticNeed,weatherSteps);
Check(scarce[0].Hours.All(h=>h.GeneratedKwh<=.150001),"4C2 underpowered shared source never duplicates nameplate");
Check(scarce[0].Hours.All(h=>h.TerminalBudgetKwh<=h.GeneratedKwh+1e-9),"4C2 no heat invented downstream of underpowered source");
// Test homogeneous storage ledger: same generator charges only one tank, and all
// room-serving energy must be withdrawn from that tank (never also direct boiler).
var store=new EawResolvedHourlyStorage(
    new PhysicalStorageRuntime.Definition(600,1,.001163,5,18,20,80,5,5,
        "PRODUCT:buffer-test-600L"),55,60,65,EawResolvedHourlyStorage.IdealDirectSeries,"PRODUCT:buffer-configuration");
var storedSystems=sourceSystems with{Heating=new[]{new EawHeatingSystem{
    Data=sourceHeatingData with{ResolvedHourlyStorage=store}}}};
var stored=En15316SourceChainRuntime.Dispatch(
    En15316SourceChainRuntime.Resolve(storedSystems,mat),syntheticNeed,weatherSteps);
Check(stored[0].Hours.Any(h=>h.StorageDeltaKwh>0),"4C2 storage thermal state updates across hours");
Check(stored[0].Hours.All(h=>Math.Abs(h.GeneratedKwh-h.StorageAmbientExchangeKwh-
    h.StorageDeltaKwh-h.DistributionLossKwh-h.TerminalBudgetKwh)<1e-7),"4C2 generator-storage-pipe first-law each hour");
Check(stored[0].Hours.All(h=>Math.Abs(h.StorageUsefulKwh-h.DistributionLossKwh-h.TerminalBudgetKwh)<1e-8),
    "4C2 storage withdrawal cannot be bypassed by generator");
Reject(()=>En15316SourceChainRuntime.Resolve(storedSystems with{
    Heating=new[]{new EawHeatingSystem{Data=sourceHeatingData with{
        ResolvedHourlyStorage=store with{Topology=EawResolvedHourlyStorage.TankInTankDirect}}}}},mat),"STO-001");
// An emitter with fixed flow must not be silently converted to a modulating valve.
var noMod=sourceSystems with{HourlyC4HydronicBoundaries=new[]{Hydronic("ZA",38,5,false),Hydronic("ZB",38,5,false)}};
Check(!En15316SourceChainRuntime.Resolve(noMod,mat)[0].Emitters["ZA"].FlowModulationPermitted,
    "4C2 fixed-flow authoring retained without artificial flow modulation");
// End-to-end storage topology must be coupled to the SAME ISO/C4 room solve.
var storedPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=storedSystems},mat);
Check(storedPhysical?.SourceChain?.Plants.Count==1,"4C2 storage source coupled to real ISO52016");
Check(storedPhysical!.SourceChain!.Plants[0].Hours.All(h=>Math.Abs(h.FirstLawResidualKwh)<1e-5),
    "4C2 source/storage/distribution/C4/ISO per-hour balance");
Check(storedPhysical.SourceChain.Plants[0].Hours.Any(h=>Math.Abs(h.StorageDeltaKwh)>1e-6),
    "4C2 storage internal state affects coupled room supply");
var lossyPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=lossySystems},mat);
Check(lossyPhysical?.SourceChain?.Plants[0].Hours.Any(h=>h.DistributionLossKwh>0)==true,
    "4C2 nonrecoverable distribution loss in real coupled ISO pass");
var scarcePhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=scarceSystems},mat);
Check(scarcePhysical?.SourceChain?.Plants.Count==1,"4C2 scarce source solved in stateful ISO");
Check(scarcePhysical!.SourceChain!.Plants[0].Hours.All(h=>h.GeneratedKwh<=.150001),
    "4C2 scarce generator bound retained after ISO feedback");
Check(scarcePhysical.Building.HeatingUnmetKwh.Sum()>0,
    "4C2 insufficient plant output produces an explicitly unmet room demand");
Console.WriteLine($"Stage 4C.2 source chain: {pass}/{pass} cumulative PASS");

// Stage 4C.3: physically solved shared fixed-speed pump and two parallel valves.
var sharedNetwork=new EawHydraulicNetwork("PUMP-DIST-01",20,20,5,.60,true,
    new[]{new EawHydraulicBranch("ZA",1500,500,"PRODUCT:branch-a-resistance"),
          new EawHydraulicBranch("ZB",1000,1000,"PRODUCT:branch-b-resistance")},
    Enumerable.Repeat(1d,timeCount).ToArray(),"PRODUCT:pump-performance-curve");
var sharedLink=sourceLink with {SharedHydraulicNetwork=sharedNetwork};
var sharedSystem=sourceSystems with {HourlySourceCouplingLinks=new[]{sharedLink}};
var sharedPlants=En15316SourceChainRuntime.Resolve(sharedSystem,mat);
Check(sharedPlants.Count==1&&sharedPlants[0].Link.SharedHydraulicNetwork is not null,"4C3 one shared pump owner");
var work=En15316SharedHydraulicsRuntime.Solve(sharedNetwork,
    new Dictionary<string,double>{{"ZA",1},{"ZB",1}},sharedPlants[0].Emitters,0,timeCount);
var g=2d/Math.Sqrt(2000);
var parallel=20/(1+(20+5)*g*g);
Near(work.ParallelHeadKpa,parallel,"4C3 exact analytic parallel pressure");
Near(work.TotalFlowM3h,g*Math.Sqrt(parallel),"4C3 common mass flow sum");
Near(work.BranchFlowM3h["ZA"],work.BranchFlowM3h["ZB"],"4C3 balanced parallel branches");
Near(work.PumpHeadKpa,work.ParallelHeadKpa+work.CommonHeadLossKpa,"4C3 pump common branch pressure loss");
Near(work.HydraulicPowerW,work.PumpHeadKpa*work.TotalFlowM3h/3.6,"4C3 W physical unit conversion");
Near(work.ElectricalPowerW,work.HydraulicPowerW/.6,"4C3 wire-to-water pump efficiency");
Near(work.ElectricalKwh,work.ElectricalPowerW/1000,"4C3 one hour pump electricity");
var branchOff=En15316SharedHydraulicsRuntime.Solve(sharedNetwork,
    new Dictionary<string,double>{{"ZA",1},{"ZB",0}},sharedPlants[0].Emitters,0,timeCount);
Check(branchOff.BranchFlowM3h["ZB"]==0 && branchOff.BranchFlowM3h["ZA"]>0,
    "4C3 closed branch does not consume water flow");
var allOff=En15316SharedHydraulicsRuntime.Solve(sharedNetwork,
    new Dictionary<string,double>{{"ZA",0},{"ZB",0}},sharedPlants[0].Emitters,0,timeCount);
Check(allOff.ElectricalKwh==0&&allOff.TotalFlowM3h==0,"4C3 explicit demand-switched pump idle");
Reject(()=>En15316SourceChainRuntime.Resolve(sharedSystem with {
    HourlySourceCouplingLinks=new[]{sourceLink with {SharedHydraulicNetwork=sharedNetwork with {
        ThreeWayConstantFlowBypass=false}}}},mat),"4C2-031");
Reject(()=>En15316SourceChainRuntime.Resolve(sharedSystem with {
    HourlySourceCouplingLinks=new[]{sourceLink with {SharedHydraulicNetwork=sharedNetwork with {
        Branches=new[]{sharedNetwork.Branches[0],sharedNetwork.Branches[0]}}}}},mat),"4C3-001");
Reject(()=>En15316SharedHydraulicsRuntime.Solve(sharedNetwork with{ShutoffHeadKpa=300},
    new Dictionary<string,double>{{"ZA",1},{"ZB",1}},sharedPlants[0].Emitters,0,timeCount),"4C3-007");
Reject(()=>En15316SharedHydraulicsRuntime.Solve(sharedNetwork with{
    PumpAvailableDutyByHour=Enumerable.Repeat(0d,timeCount).ToArray()},
    new Dictionary<string,double>{{"ZA",1},{"ZB",1}},sharedPlants[0].Emitters,0,timeCount),"4C3-003");
var sharedDispatch=En15316SourceChainRuntime.Dispatch(sharedPlants,syntheticNeed,weatherSteps);
Check(sharedDispatch.Count==1&&sharedDispatch[0].HydraulicHours?.Count==timeCount,
    "4C3 generator and network dispatched on same timeline");
Check(sharedDispatch[0].HydraulicHours!.All(h=>h.PressureResidualKpa<1e-7 && h.MassResidualM3h<1e-9),
    "4C3 flow and head closure throughout timetable");
var sharedPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=sharedSystem},mat);
Check(sharedPhysical?.SourceChain?.Plants.Count==1,"4C3 source+hydraulic+C4+ISO production coupling");
Check(sharedPhysical!.SourceChain!.Plants[0].HydraulicMixedReturnC?.Count==timeCount,
    "4C3 mixed water return from real C4 extraction");
Check(sharedPhysical.SourceChain.Plants[0].HydraulicBypassVolumeM3!.All(v=>v>=-1e-8),
    "4C3 branch bypass water volume nonnegative");
Check(sharedPhysical.SourceChain.Plants[0].Hours.All(h=>Math.Abs(h.FirstLawResidualKwh)<1e-5),
    "4C3 source/storage/pipes/emitter first law retained");
Check(sharedPhysical.Building.Devices.Count==3 &&
      sharedPhysical.Building.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01").Owner=="DISTRIBUTION",
    "4C3 physical pump is posted once to building distribution owner");
Near(sharedPhysical.Building.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01").TotalKwh,
    sharedPhysical.SourceChain.Plants[0].AnnualPumpElectricityKwh(mat.InputsByZoneId["ZA"].InitializationHours),
    "4C3 pump plant ledger agrees with building auxiliary ledger");
var sharedCalculation=BuildingEnergyCalculationCoordinator.Execute(new EawModel{
    Systems=sharedSystem,ResolvedEpbModel=resolved,IsPlaceholder=false});
Check(sharedCalculation.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
    "4C3 real Calculate completes with shared pump");
Check(sharedCalculation.Result.Data?.HourlyEn15316Part2Physical?.Building.Devices.Any(
    x=>x.DeviceId=="PUMP-DIST-01")==true,"4C3 Calculate exposes pump ledger");
Reject(()=>En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=sharedSystem with{HourlyEmissionAuxiliaryDevices=
        new[]{fan,central,fan with{DeviceId="PUMP-DIST-01"}}}},mat),"BLD-004");
Console.WriteLine($"Stage 4C.3 shared hydraulic physics: {pass}/{pass} cumulative PASS");
// EN 15316-3 Stage 5A: the SAME physical pump electrical joules are
// partitioned by sourced data; they are NOT re-posted as additional electricity.
var thermalPartition=new EawPumpThermalPartition(.7,.2,.1,"PRODUCT:pump-loss-allocation");
var thermalSharedNetwork=sharedNetwork with {ThermalPartition=thermalPartition};
var thermalSharedSystems=sharedSystem with {HourlySourceCouplingLinks=
    new[]{sharedLink with{SharedHydraulicNetwork=thermalSharedNetwork}}};
var thermalSharedPlants=En15316SourceChainRuntime.Resolve(thermalSharedSystems,mat);
var thermalSharedDispatch=En15316SourceChainRuntime.Dispatch(thermalSharedPlants,syntheticNeed,weatherSteps);
Check(thermalSharedDispatch[0].PumpThermalAudits?.Count==timeCount,
    "EN3 Stage5A sourced pump thermal audits on one shared plant timeline");
for(int h=0;h<timeCount;h++)
{
    var auditPump=thermalSharedDispatch[0].PumpThermalAudits![h];
    Near(auditPump.ElectricalEnergyKwh,thermalSharedDispatch[0].HydraulicHours![h].ElectricalKwh,
        "EN3 pump same electric joules as Stage4C3");
    Near(auditPump.ToWaterKwh+auditPump.ToConditionedZoneKwh+auditPump.ToExternalKwh,
        auditPump.ElectricalEnergyKwh,"EN3 physical thermal partition first-law equality");
}
var thermalSharedPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=thermalSharedSystems},mat);
Check(thermalSharedPhysical?.SourceChain?.Plants[0].PumpThermalAudits is not null,
    "EN3 Stage5A real Calculate source chain carries pump thermal trace");
Near(thermalSharedPhysical!.Building.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01").TotalKwh,
    thermalSharedPhysical.SourceChain!.Plants[0].AnnualPumpElectricityKwh(mat.InputsByZoneId["ZA"].InitializationHours),
    "EN3 no second pump energy posting");
Reject(()=>En15316SourceChainRuntime.Resolve(sharedSystem with {
    HourlySourceCouplingLinks=new[]{sharedLink with {SharedHydraulicNetwork=sharedNetwork with {
        ThermalPartition=new EawPumpThermalPartition(.5,.4,.2,"PRODUCT:bad-fractions")}}}},mat),"EN3-PHYS-019");
Reject(()=>En15316SourceChainRuntime.Dispatch(En15316SourceChainRuntime.Resolve(sharedSystem with {
    HourlySourceCouplingLinks=new[]{sharedLink with {SharedHydraulicNetwork=sharedNetwork with {
        ThermalPartition=new EawPumpThermalPartition(.4,.4,.2,"PRODUCT:under-hydraulic-heat")}}}},mat),syntheticNeed,weatherSteps),"EN3-PHYS-018");
Console.WriteLine($"EN 15316-3 Stage5A physical pump cross-coupling: {pass}/{pass} cumulative PASS");

// Stage 5B: sourced pipe / shared pump heat fed back to ISO 52016, not copied
// into occupancy's inherited 40% convective internal heat. All formerly
// non-recoverable UA is ZERO; only one physical pipe inventory owns these watts.
var stage5BPartition=thermalPartition with {
    ConditionedZoneId="ZA",ConditionedZoneConvectiveFraction=.65};
var stage5BNetwork=sharedNetwork with {ThermalPartition=stage5BPartition};
var stage5BPipes=new[]{
    new EawBThermalPipeSection("PIPE-ZA","ZA",.20,8,1,true,null,.72,"PRODUCT:zone-a-pipe"),
    new EawBThermalPipeSection("PIPE-ZB","ZB",.13,4,1,false,10,null,"PRODUCT:unheated-shaft")};
var stage5BLink=sharedLink with {SharedHydraulicNetwork=stage5BNetwork,
    EnableThermalFeedback=true,
    InjectionTopology="DOWNSTREAM_STORAGE_UPSTREAM_DISTRIBUTION",
    ThermalPipeSections=stage5BPipes};
var stage5BSystems=sharedSystem with {HourlySourceCouplingLinks=new[]{stage5BLink}};
var stage5BPlants=En15316SourceChainRuntime.Resolve(stage5BSystems,mat);
Check(stage5BPlants.Count==1,"5B sourced network and pipe topology resolved once");
var stage5BPhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(
    new EawModel{Systems=stage5BSystems},mat);
Check(stage5BPhysical?.DistributionThermalFeedback is not null,
    "5B production physical ISO solver exposes sourced thermal feedback");
var fb=stage5BPhysical!.DistributionThermalFeedback!;
var stage5BPlant=stage5BPhysical.SourceChain!.Plants.Single();
Check(stage5BPlant.PipeThermalHours?.Count==timeCount &&
    stage5BPlant.PumpThermalAudits?.Count==timeCount,"5B pipe / pump same full time axis");
Check(fb.PipeHeatToConditionedKwh>0 && fb.PipeHeatToExternalKwh>0,
    "5B physical pipe heat goes to conditioned and external space exactly once");
Check(fb.PumpHeatToWaterKwh>0 && fb.PumpHeatToConditionedKwh>0 && fb.PumpElectricityKwh>0,
    "5B pump heat distributed into source-water and ISO zone and environment");
Check(fb.ConvectiveWattsByZone["ZA"].Any(x=>x>0) &&
    fb.RadiantWattsByZone["ZA"].Any(x=>x>0),
    "5B source-owned separate convective/radiant ISO boundary terms");
Check(fb.ConvectiveWattsByZone["ZB"].All(x=>x==0) &&
    fb.RadiantWattsByZone["ZB"].All(x=>x==0),
    "5B unconditioned shaft pipe does not add room gain");
Check(Math.Abs(fb.PipeAndPumpEnergyResidualKwh)<1e-7,
    "5B pump + pipe energy partition first-law closure");
var zoneHeatFromSystemW=fb.ConvectiveWattsByZone.Values.Sum(x=>x.Sum())+
    fb.RadiantWattsByZone.Values.Sum(x=>x.Sum());
Near(zoneHeatFromSystemW/1000,
    fb.PipeHeatToConditionedKwh+fb.PumpHeatToConditionedKwh,
    "5B ISO matrix system thermal sources equal only recovered pipe and pump heat");
Check(mat.InputsByZoneId.Values.All(x=>x.Boundary.AdditionalSystemConvectiveHeatWatts is null &&
      x.Boundary.AdditionalSystemRadiantHeatWatts is null),
    "5B original ISO occupancy/solar materialization is untouched");
var stage5BTemperatureDifference=stage5BPhysical.PhysicalThermalBalance.Zones.Sum(x=>
    x.Hourly!.AirTemperatureCelsius.Zip(sharedPhysical.PhysicalThermalBalance.Zones.Single(
        y=>y.ZoneId==x.ZoneId).Hourly!.AirTemperatureCelsius,(a,b)=>Math.Abs(a-b)).Sum());
Check(stage5BTemperatureDifference>1e-8,
    "5B recovered distribution heat alters ISO52016 thermal state");
Check(stage5BPlant.Hours.All(h=>Math.Abs(h.FirstLawResidualKwh)<1e-6),
    "5B generator + pump water = storage + pipe + emitter heat by hour");
// Stage 7.1: validate the *committed* multi-zone receipt at EACH solver hour.
// Counterbalancing room errors must not be hidden behind an annual first-law sum.
En15316Part3ThermalFeedbackRuntime.VerifyCrossZoneHourlyClosure(
    mat,stage5BPlants,stage5BPhysical.SourceChain.Plants,fb);
Check(true,"7.1 committed two-zone pipe/pump/ISO receipt closure");
Check(En15316SourceChainRuntime.IsNumericallyConverged(.8,.001,.014,true),
    "7.1 converged room load, enthalpy and water/room temperature");
Check(!En15316SourceChainRuntime.IsNumericallyConverged(.8,.001,.016,true),
    "7.1 temperature alone prevents erroneous fixed-point acceptance");
Check(!En15316SourceChainRuntime.IsNumericallyConverged(.8,.003,.001,true),
    "7.1 undelivered terminal enthalpy prevents acceptance");
Check(!En15316SourceChainRuntime.IsNumericallyConverged(double.NaN,.001,.001,true),
    "7.1 nonfinite room load residual cannot converge");
var faultyZone=fb.ConvectiveWattsByZone.ToDictionary(x=>x.Key,
    x=>(IReadOnlyList<double>)x.Value.ToArray(),StringComparer.Ordinal);
faultyZone["ZB"]=faultyZone["ZB"].Select((x,i)=>i==0?x+100d:x).ToArray();
Reject(()=>En15316Part3ThermalFeedbackRuntime.VerifyCrossZoneHourlyClosure(
    mat,stage5BPlants,stage5BPhysical.SourceChain.Plants,
    fb with{ConvectiveWattsByZone=faultyZone}),"EN3-5B-096");
var displaced=fb.ConvectiveWattsByZone.ToDictionary(x=>x.Key,
    x=>(IReadOnlyList<double>)x.Value.ToArray(),StringComparer.Ordinal);
var sourceA=displaced["ZA"].ToArray();
var sourceB=displaced["ZB"].ToArray();
sourceA[0]-=50;sourceB[0]+=50;
displaced["ZA"]=sourceA;displaced["ZB"]=sourceB;
Reject(()=>En15316Part3ThermalFeedbackRuntime.VerifyCrossZoneHourlyClosure(
    mat,stage5BPlants,stage5BPhysical.SourceChain.Plants,
    fb with{ConvectiveWattsByZone=displaced}),"EN3-5B-096");
Reject(()=>En15316Part3ThermalFeedbackRuntime.VerifyCrossZoneHourlyClosure(
    mat,stage5BPlants,stage5BPhysical.SourceChain.Plants,
    fb with{PumpElectricityKwh=fb.PumpElectricityKwh+.1}),"EN3-5B-097");
var phantom=mat.InputsByZoneId.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
phantom["ZA"]=phantom["ZA"] with {Boundary=phantom["ZA"].Boundary with {
    AdditionalSystemConvectiveHeatWatts=Enumerable.Repeat(10d,timeCount).ToArray()}};
Reject(()=>En15316Part3ThermalFeedbackRuntime.Apply(
    mat with{InputsByZoneId=phantom},stage5BPlants,stage5BPhysical.SourceChain.Plants),"EN3-5B-079");
var zeroBase=mat.InputsByZoneId.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
zeroBase["ZA"]=zeroBase["ZA"] with{Boundary=zeroBase["ZA"].Boundary with{
    AdditionalSystemConvectiveHeatWatts=new double[timeCount]}};
Check(En15316Part3ThermalFeedbackRuntime.Apply(
    mat with{InputsByZoneId=zeroBase},stage5BPlants,stage5BPhysical.SourceChain.Plants).Feedback is not null,
    "7.1 explicitly zero prior source term can be safely replaced");
Near(stage5BPhysical.Building.Devices.Single(d=>d.DeviceId=="PUMP-DIST-01").TotalKwh,
    stage5BPlant.AnnualPumpElectricityKwh(mat.InputsByZoneId["ZA"].InitializationHours),
    "5B pump electrical energy posted exactly once in building ledger");
Check(stage5BPhysical.Building.Devices.Count==sharedPhysical.Building.Devices.Count,
    "5B pump thermalization does not add a second electrical device");
Check(stage5BPhysical.SourceChain!.Iterations>1,
    "5B thermal room/pipe/water feedback iterates to fixed point");
var real5B=BuildingEnergyCalculationCoordinator.Execute(new EawModel{
    Systems=stage5BSystems,ResolvedEpbModel=resolved,IsPlaceholder=false});
Check(real5B.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
    "5B full production Calculate executes with physical distribution feedback");
Check(real5B.Result.Data?.HourlyEn15316Part2Physical?.DistributionThermalFeedback is not null,
    "5B Calculate results expose distribution and pump heat feedback");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        EnableThermalFeedback=false}}},mat),"4C2-053");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        InjectionTopology="UNVERIFIED"}}},mat),"4C2-054");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        ThermalPipeSections=new[]{stage5BPipes[0],stage5BPipes[0]}}}},mat),"4C2-042");
Reject(()=>En15316SourceChainRuntime.Resolve(lossySystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink}},mat),"4C2-041");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        SharedHydraulicNetwork=stage5BNetwork with {ThermalPartition=thermalPartition}}}},mat),"4C2-044");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        ThermalPipeSections=new[]{stage5BPipes[0] with {ZoneConvectiveFraction=null},stage5BPipes[1]}}}},mat),"5B-001");
Reject(()=>En15316SourceChainRuntime.Resolve(stage5BSystems with {
    HourlySourceCouplingLinks=new[]{stage5BLink with {
        SharedHydraulicNetwork=stage5BNetwork with {
            ThermalPartition=stage5BPartition with {HeatToWaterFraction=.5,HeatToExternalFraction=.3}}}}},mat),"4C2-045");
Console.WriteLine($"EN 15316-3 Stage5B ISO distribution feedback: {pass}/{pass} cumulative PASS");

// Stage 5C: reconcile physical DeviceId with H5050 monthly carrier rows ONLY
// when an independently owned, exclusive source token is present on each row.
var audit5C=UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    Array.Empty<EawScenarioResultData>(),Array.Empty<EawCDeviceH5050Binding>());
Check(audit5C.Status=="PHYSICAL_ONLY_NO_H505X" && audit5C.NoAdditionalNationalPosting,
    "5C no national final-energy posting from physical devices");
Check(audit5C.PhysicalDeviceIds.Count==3 && audit5C.MaximumPhysicalPlantFirstLawResidualKwh<1e-5,
    "5C physical device and first-law census");
Check(audit5C.ThermalTransfers.Count==7 && audit5C.AnnualConditionedSystemGainsKwh>0,
    "5C exactly one pipe section and pump heat partition per thermal sink");
Near(audit5C.ThermalTransfers.Where(x=>x.AccountingBoundary=="SAME_ELECTRIC_PUMP_DEVICE_HEAT_PARTITION")
    .Sum(x=>x.FullAxisKwh),fb.PumpElectricityKwh,
    "5C physical pump electric joules partition exactly once into thermal sinks");
Near(audit5C.ThermalTransfers.Where(x=>x.Receiver=="CONDITIONED_ROOM")
    .Sum(x=>x.FullAxisKwh),fb.PipeHeatToConditionedKwh+fb.PumpHeatToConditionedKwh,
    "5C zone heat source is not duplicated by pipe/pump reporting");
Check(real5B.Result.Data!.UnifiedEnergyOwnership?.Status=="PHYSICAL_ONLY_NO_H505X",
    "5C real production Calculate exposes cross-ledger audit");
var devicePump=stage5BPhysical.Building.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01");
var pm=new double[12];
for(int i=0;i<devicePump.HourlyKwh.Count;i++)
    pm[mat.InputsByZoneId["ZA"].Boundary.MonthIndexOneBased![mat.InputsByZoneId["ZA"].InitializationHours+i]-1]
        +=devicePump.HourlyKwh[i];
var h5050Row=new EawCarrierLedgerRowData("AUDIT-PUMP-ROW",
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyCarrier.Electricity,
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyUse.HeatingAuxiliary,
    false,"DEVICE:PUMP-DIST-01",pm);
EawScenarioResultData Case(params EawCarrierLedgerRowData[] rows)=>new(
    "FROZEN_CASE",IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind.RealSiteClimate,
    false,"TEST_ONLY",100,new Dictionary<string,EawMetricSeriesData>(),rows,
    Array.Empty<EawRequirementCheckData>(),false,"TEST_ONLY");
var match=new EawCDeviceH5050Binding("PUMP-DIST-01","DISTRIBUTION","FROZEN_CASE",
    "AUDIT-PUMP-ROW","DEVICE:PUMP-DIST-01",
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyUse.HeatingAuxiliary,
    "ZONE_MANAGER:verified-national-row");
var standaloneNational=UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row)},new[]{match});
Check(standaloneNational.Scenarios[0].ProvenDevices.Count==1 &&
    standaloneNational.Scenarios[0].UnresolvedPhysicalDeviceIds.Count==2,
    "5C exact one pump monthly reconciliation without falsely closing all devices");
Check(standaloneNational.Scenarios[0].NationalThermalBasisIdenticalToPhysical==false,
    "5C H505x baseline and physical feedback not silently declared identical");
Check(standaloneNational.PhysicalAnnualAuxiliaryKwh>=devicePump.TotalKwh &&
    standaloneNational.Scenarios[0].ProvenDeviceElectricityKwh==devicePump.TotalKwh,
    "5C audited electric copy is not new electrical posting");
var aggregateRow=h5050Row with {SourceId="H5056:aggregated:heating-auxiliary"};
var nationalUnresolved=UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(aggregateRow)},Array.Empty<EawCDeviceH5050Binding>());
Check(nationalUnresolved.Scenarios[0].UnattributedNationalAuxiliaryRowPaths.Count==1 &&
    nationalUnresolved.Status=="H505X_IDENTITIES_UNRESOLVED_NO_POSTING",
    "5C aggregate normative heating auxiliary not accepted as one device");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(aggregateRow)},new[]{match}),"5C-021");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row with{Values=pm.Select(x=>x+.001).ToArray()})},new[]{match}),"5C-024");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row,h5050Row with{Path="DUPLICATE"})},new[]{match}),"5C-036");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row)},new[]{match,match}),"5C-004");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row)},new[]{match with{Owner="VENTILATION"}}),"5C-019");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(h5050Row)},new[]{match with{Source="UNVERIFIED"}}),"5C-030");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,stage5BPhysical,
    Array.Empty<EawScenarioResultData>(),new[]{match}),"5C-025");
Check(real5B.Result.Data!.UnifiedEnergyOwnership!.PhysicalPumpHeatToConditionedKwh>0 &&
    real5B.Result.Data.UnifiedEnergyOwnership.PhysicalPipeHeatToConditionedKwh>0,
    "5C real Calculate exposes non-duplicated pipe/pump heat reporting evidence");
Console.WriteLine($"EN 15316-3 Stage5C unified carrier identity and physical energy: {pass}/{pass} cumulative PASS");



// Stage 5D: source-calculated H5056/H5057/H5058 components survive the H5050
// carrier boundary, never produce additional final energy, and only gain a
// physical device identity with explicit frozen exclusive-device provenance.
var n5d=IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAuxiliaryProvenance
    .SingleAggregate("H5056","ZA","HEATING_HYDRONIC_DISTRIBUTION","DISTRIBUTION",
        new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm),
        "H5056 §13 pump energy -- source calculated");
Check(n5d.Count==1 && n5d[0].SourceComponentPath=="H5056/ZA/HEATING_HYDRONIC_DISTRIBUTION",
    "5D canonical source-native component path");
var nativeRow=aggregateRow with{NativeAuxiliaryComponents=n5d};
Check(nativeRow.SourceId!="DEVICE:PUMP-DIST-01" && nativeRow.NativeAuxiliaryComponents.Count==1,
    "5D H5050 row remains aggregated while native component is visible");
var sourceOnly5D=NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},Array.Empty<EawDNativeDeviceBinding>());
Check(sourceOnly5D.Scenarios.Single().Components.Count==1 &&
    sourceOnly5D.Scenarios.Single().Components[0].Status=="NATIVE_COMPONENT_NOT_EXCLUSIVE_DEVICE",
    "5D no invented single physical device from an aggregate H5050 row");
var b5d=new EawDNativeDeviceBinding("FROZEN_CASE",
    n5d[0].SourceComponentPath,"PUMP-DIST-01","DISTRIBUTION",
    "ZONE_MANAGER:EXCLUSIVE_DEVICE:source-backed physical pump within H5056 branch");
var nmatch=NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d});
Check(nmatch.Scenarios.Single().Components.Single().PhysicalDeviceId=="PUMP-DIST-01",
    "5D source-native component matched to explicit frozen canonical physical ID");
Check(nmatch.Scenarios.Single().Components.Single().Status==
    "FROZEN_EXCLUSIVE_IDENTITY_AND_MONTHLY_ENERGY_MATCH",
    "5D exact twelve-month native electricity agreement");
Check(nmatch.Scenarios.Single().UnmatchedPhysicalDevices.Count==2 &&
    !nmatch.NationalThermalBasisIdenticalToPhysical,
    "5D partial source native identity does not falsely certify whole building");
Check(nmatch.NationalCarrierRowsUnchanged && nmatch.Scenarios.Single().NativeComponentElectricityKwh==devicePump.TotalKwh,
    "5D native component is not additionally posted to final energy");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d with{Owner="VENTILATION"}}),"5D-216");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d with{ExclusiveDeviceEvidence="UNVERIFIED"}}),"5D-201");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d,b5d}),"5D-203");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow with{Values=pm.Select(v=>v+.001).ToArray()})},new[]{b5d}),"5D-103");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow with{NativeAuxiliaryComponents=IVANCALC.Eaw.Normative.At2025.H5050_1
        .H5050NativeAuxiliaryProvenance.SingleAggregate("H5056","ZA","UNATTRIBUTED_AUXILIARY_REMAINDER",
            "EXTERNAL",new(pm),"unattributed aggregate")})},
    new[]{b5d with{NormativeComponentPath="H5056/ZA/UNATTRIBUTED_AUXILIARY_REMAINDER",Owner="EXTERNAL"}}),"5D-217");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d with{DeviceId="NOT-IN-LEDGER"}}),"5D-218");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d with{NormativeComponentPath="H5056/ZA/WRONG"}}),"5D-224");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},new[]{b5d with{ScenarioId="OTHER"}}),"5D-206");
var splitNative=IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAuxiliaryProvenance.FromH5058(
    "ZA",new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm),
    ("STATIC_PUMP","DISTRIBUTION",new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm.Select(v=>v*.4))),
    ("ROOM_FAN","EMISSION",new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm.Select(v=>v*.6))));
Check(splitNative.Count==2 && splitNative.Select(x=>x.Owner).Distinct().Count()==2,
    "5D H5058 native pump/fan split conserves the carrier row");
Reject(()=>IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAuxiliaryProvenance.FromH5058(
    "ZA",new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm),
    ("STATIC_PUMP","DISTRIBUTION",new IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>(pm.Select(v=>v*.5)))),"5D-103");
Check(real5B.Result.Data?.NativeDeviceOwnership?.Status=="NO_NATIONAL_SCENARIOS",
    "5D production Calculate attaches independent native ownership result when no H505x scenario");
Console.WriteLine($"EN 15316-3 Stage5D native H505x source component/device identity: {pass}/{pass} cumulative PASS");


// Stage 5E: Zone Manager authored real hardware identities and a frozen heat-basis
// policy must be conserved across production Calculate without inferred devices.
var editorSpec=string.Join(";",stage5BPhysical.Building.Devices.Select(d=>
    $"{d.DeviceId}|{d.Owner}|PHYSICAL_NODE:{d.DeviceId}|ZA,ZB|1||"));
var authorDevices=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    editorSpec,"ZONE_MANAGER:DEFAULT_SYSTEM_SET");
Check(authorDevices.Count==stage5BPhysical.Building.Devices.Count,
    "5E inventory parses one independent equipment record per physical device");
Check(authorDevices.All(x=>!x.HasNativeBinding),
    "5E without normative component path does not invent an H505x identity");
var policyAudit=FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalDeviceNodes=authorDevices});
Check(policyAudit.Policy=="AUDIT_ONLY"&&!policyAudit.AppliedToH505x&&
    ReferenceEquals(policyAudit.SelectedThermalBasis,baseline),
    "5E default leaves legacy H505x thermal inputs unchanged");
Check(policyAudit.TopologyStatus=="ALL_PHYSICAL_DEVICES_ACCOUNTED" &&
    policyAudit.MissingPhysicalDeviceIds.Count==0,
    "5E canonical device census reconciles with actual separate hourly ledger");
var aggregateHardware=authorDevices.Select(d=>d.DeviceId=="PUMP-DIST-01"
    ?d with{UnitCount=2}:d).ToArray();
var incompleteHardware=FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalDeviceNodes=aggregateHardware});
Check(incompleteHardware.TopologyStatus=="PARTIAL_OR_UNMATCHED_DEVICE_TOPOLOGY",
    "5E two physical pumps cannot masquerade as one canonical device even with matching ID");
Check(policyAudit.Zones.Count==baseline.Zones.Count &&
    policyAudit.Zones.All(x=>x.BaselineHeatingKwh.Count==12&&x.PhysicalHeatingKwh.Count==12),
    "5E original and physical ISO heat needs compared month-by-month");
var mappedEditor=editorSpec.Replace("PUMP-DIST-01|DISTRIBUTION|PHYSICAL_NODE:PUMP-DIST-01|ZA,ZB|1||",
    "PUMP-DIST-01|DISTRIBUTION|PHYSICAL_NODE:PUMP-DIST-01|ZA,ZB|1|FROZEN_CASE|"+n5d[0].SourceComponentPath);
var mappedTopology=FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(mappedEditor,"ZONE_MANAGER:DEFAULT_SYSTEM_SET");
var mappedNative=FrozenTopologyHeatBasisRuntime.NativeBindings(mappedTopology);
Check(mappedNative.Count==1 && mappedNative[0].DeviceId=="PUMP-DIST-01" &&
    mappedNative[0].ExclusiveDeviceEvidence.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:STAGE5E:",StringComparison.Ordinal),
    "5E source-authored native component path maps only the singular pump");
var matched5E=NativeH505xOwnershipRuntime.Audit(mat,stage5BPhysical,
    new[]{Case(nativeRow)},mappedNative);
Check(matched5E.Scenarios.Single().Components.Single().PhysicalDeviceId=="PUMP-DIST-01",
    "5E generated frozen identity survives native H5056 -> H5050 monthly check");
var matchedRebase5D=NativeH505xOwnershipRuntime.Audit(mat,
    stage5BPhysical,new[]{Case(nativeRow)},mappedNative,true);
Check(matchedRebase5D.NationalThermalBasisIdenticalToPhysical &&
    matchedRebase5D.NationalCarrierRowsUnchanged,
    "5E Stage5D identity ledger explicitly reflects selected physical monthly heat basis");
var matchedRebase5C=UnifiedH505xEnergyOwnershipRuntime.Audit(mat,
    stage5BPhysical,new[]{Case(h5050Row)},new[]{match},true);
Check(matchedRebase5C.Scenarios.Single().NationalThermalBasisIdenticalToPhysical &&
    matchedRebase5C.NoAdditionalNationalPosting,
    "5E Stage5C physical heat-source annotation keeps electricity non-additive");
Reject(()=>NativeH505xOwnershipRuntime.Audit(mat,null,
    new[]{Case(nativeRow)},Array.Empty<EawDNativeDeviceBinding>(),true),"5D-225");
Reject(()=>UnifiedH505xEnergyOwnershipRuntime.Audit(mat,null,
    new[]{Case(h5050Row)},Array.Empty<EawCDeviceH5050Binding>(),true),"5C-040");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|NODE|ZA|2|FROZEN_CASE|H5056/PUMP","ZONE_MANAGER:DEFAULT"),"5E-108");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|N1|ZA|1||;P|VENTILATION|N2|ZB|1||","ZONE_MANAGER:DEFAULT"),"5E-105");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|N1|ZA|1||;Q|VENTILATION|N1|ZB|1||","ZONE_MANAGER:DEFAULT"),"5E-106");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|N1|ZA|1|S|PATH;Q|VENTILATION|N2|ZB|1|S|PATH","ZONE_MANAGER:DEFAULT"),"5E-107");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|N1|ZA|1|S|","ZONE_MANAGER:DEFAULT"),"5E-100");
Reject(()=>FrozenTopologyHeatBasisRuntime.ParseZoneManagerInventory(
    "P|DISTRIBUTION|N1|ZA|bad||","ZONE_MANAGER:DEFAULT"),"5E-103");
Reject(()=>FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalDeviceNodes=new[]{authorDevices[0] with{ZoneIds=new[]{"NOT_A_ZONE"}}}}),"5E-112");
Reject(()=>FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalDeviceNodes=new[]{authorDevices[0] with{Owner="VENTILATION"}}}),"5E-113");
Reject(()=>FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    null,new EawBuildingSystems{PhysicalHeatBasisPolicy="REBASE_VERIFIED"}),"5E-117");
Reject(()=>FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalHeatBasisPolicy="REBASE_VERIFIED"}),"5E-118");
Reject(()=>FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,
    stage5BPhysical,new EawBuildingSystems{PhysicalHeatBasisPolicy="INVALID"}),"5E-111");
var production5E=BuildingEnergyCalculationCoordinator.Execute(new EawModel{
    Systems=stage5BSystems with { PhysicalDeviceNodes=authorDevices,
        PhysicalHeatBasisPolicy="AUDIT_ONLY"},
    ResolvedEpbModel=resolved,IsPlaceholder=false});
Check(production5E.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
    "5E real production Calculate completes with source-authored topology");
Check(production5E.Result.Data?.PhysicalHeatBasisAndTopology?.TopologyStatus==
    "ALL_PHYSICAL_DEVICES_ACCOUNTED", "5E typed topology is present in Calculate result");
Check(production5E.Result.Data?.PhysicalHeatBasisAndTopology?.AppliedToH505x==false,
    "5E national final energy is not modified in default mode");
var ampleWatts=Enumerable.Repeat(1e7,timeCount).ToArray();
var ampleSystem=CoupledModel(new[]{
    new EawHourlyEmitterCapacitySchedule("ZA","MEASURED:ample-capacity-a",ampleWatts,ampleWatts),
    new EawHourlyEmitterCapacitySchedule("ZB","MEASURED:ample-capacity-b",ampleWatts,ampleWatts)});
var amplePhysical=En15316Part2PhysicalCalculateRuntime.TryFromCalculate(ampleSystem,mat);
Check(amplePhysical is not null && amplePhysical.Building.Devices.Count==0,
    "5E test full-capacity coupled system without auxiliary devices");
Check(amplePhysical!.Building.HeatingUnmetKwh.Concat(amplePhysical.Building.CoolingUnmetKwh)
    .All(x=>Math.Abs(x)<1e-7),"5E full-capacity fixture has zero unmet zone heat");
var rebased=FrozenTopologyHeatBasisRuntime.Reconcile(mat,baseline,amplePhysical,
    ampleSystem.Systems! with{PhysicalHeatBasisPolicy="REBASE_VERIFIED"});
Check(rebased.AppliedToH505x && ReferenceEquals(rebased.SelectedThermalBasis,
    amplePhysical.PhysicalThermalBalance),"5E zero-unmet physical solution selected for monthly H505x source bridge");
Check(rebased.Zones.Count==2&&rebased.Zones.All(x=>x.PhysicalHeatingKwh.Count==12),
    "5E physically-rebased month and zone accounting complete");
var ampleProduction=BuildingEnergyCalculationCoordinator.Execute(new EawModel{
    Systems=ampleSystem.Systems with{PhysicalHeatBasisPolicy="REBASE_VERIFIED"},
    ResolvedEpbModel=resolved,IsPlaceholder=false});
Check(ampleProduction.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed &&
    ampleProduction.Result.Data?.PhysicalHeatBasisAndTopology?.AppliedToH505x==true,
    "5E production Calculate selects physically-consistent thermal basis when explicitly requested");

Console.WriteLine($"EN 15316-3 Stage5E device topology and thermal basis: {pass}/{pass} cumulative PASS");

// Stage 5F: a name typed into Zone Manager is NOT a graph anchor.
// Only an independently resolved source network can identify a real pump.
var stage5FGraph=CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems);
Check(stage5FGraph.SourceGraph.Any(x=>x.EquipmentNodeId=="HYDRAULIC_PUMP:PUMP-DIST-01" &&
      x.DeviceId=="PUMP-DIST-01" && x.Owner=="DISTRIBUTION"),
    "5F native pump anchor originates in independent frozen hydraulic network");
var graphBound=authorDevices.Select(d=>d.DeviceId=="PUMP-DIST-01" ?
    d with{EquipmentNodeId="HYDRAULIC_PUMP:PUMP-DIST-01"}:d).ToArray();
var audit5F=CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphBound});
Check(audit5F.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01").Status==
    "FROZEN_SOURCE_GRAPH_ANCHORED", "5F source graph attests pump hardware identity");
Check(audit5F.Devices.Count(x=>x.Status=="AUTHOR_DECLARATION_NOT_GRAPH_ANCHORED")==2,
    "5F independently unbound fans are not invented from system service labels");
var graphNative=graphBound.Select(d=>d.DeviceId=="PUMP-DIST-01"?
    d with{ScenarioId="FROZEN_CASE",NormativeComponentPath=n5d[0].SourceComponentPath}:d).ToArray();
var graphNativeAudit=CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphNative});
Check(graphNativeAudit.VerifiedNativeBindings==1&&graphNativeAudit.UnverifiedNativeBindings==0,
    "5F source-anchored pump can be matched to independent H505x component evidence");
var legacyNativeAudit=CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=mappedTopology});
Check(legacyNativeAudit.VerifiedNativeBindings==0&&legacyNativeAudit.UnverifiedNativeBindings==1,
    "5F old authored PHYSICAL_NODE alias is not misrepresented as verified equipment graph");
Reject(()=>CanonicalEquipmentProvenanceRuntime.RequireNativeBindingsGraphAnchored(
    stage5BSystems with{PhysicalDeviceNodes=mappedTopology}),"5F-011");
Check(CanonicalEquipmentProvenanceRuntime.RequireNativeBindingsGraphAnchored(
    stage5BSystems with{PhysicalDeviceNodes=graphNative}).VerifiedNativeBindings==1,
    "5F only source-anchored native H505x claims can be promoted from Stage5E inventory");
Reject(()=>CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphBound.Select(d=>d.DeviceId=="PUMP-DIST-01"?
        d with{EquipmentNodeId="HYDRAULIC_PUMP:UNKNOWN"}:d).ToArray()}),"5F-007");
Reject(()=>CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphBound.Select(d=>d.DeviceId=="PUMP-DIST-01"?
        d with{DeviceId="FALSE-PUMP"}:d).ToArray()}),"5F-008");
Reject(()=>CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphBound.Select(d=>d.DeviceId=="PUMP-DIST-01"?
        d with{ZoneIds=new[]{"ZA"}}:d).ToArray()}),"5F-010");
Reject(()=>CanonicalEquipmentProvenanceRuntime.Audit(stage5BSystems with{
    PhysicalDeviceNodes=graphBound.Select(d=>d.DeviceId=="PUMP-DIST-01"?
        d with{UnitCount=2}:d).ToArray()}),"5F-009");
var stage5FProduction=BuildingEnergyCalculationCoordinator.Execute(new EawModel{
    Systems=stage5BSystems with {PhysicalDeviceNodes=graphBound},
    ResolvedEpbModel=resolved,IsPlaceholder=false});
Check(stage5FProduction.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed &&
    stage5FProduction.Result.Data?.PhysicalEquipmentProvenance?.Devices.Single(x=>x.DeviceId=="PUMP-DIST-01").Status==
    "FROZEN_SOURCE_GRAPH_ANCHORED", "5F source proof survives production Calculate");
Check(stage5FProduction.Result.Data?.PhysicalEquipmentProvenance?.Boundary.Contains("NO_H505X_POSTING")==true,
    "5F evidence audit never creates additional H505x final-energy charges");
Console.WriteLine($"EN 15316-3 Stage5F verified equipment graph: {pass}/{pass} cumulative PASS");





BuildingModelSnapshot BuildModel()
{
    BoundaryRecord B(string id,string z,BoundaryConditionKind c,double area,double az,string adj="",string pair="")=>new()
    {
        BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision=id+"G",Role=BoundaryRole.Wall,Condition=c,
        ThermalTreatment=c==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,
        AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=90,AzimuthDegrees=az,MinimumElevationM=0,MaximumElevationM=3,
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
            B("EXT-A","ZA",BoundaryConditionKind.Outdoors,20,180),
            B("AB-A","ZA",BoundaryConditionKind.AdjacentZone,12,90,"ZB","PAIR_AB"),
            B("EXT-B","ZB",BoundaryConditionKind.Outdoors,20,0),
            B("AB-B","ZB",BoundaryConditionKind.AdjacentZone,12,270,"ZA","PAIR_AB"),
        },
        SurfaceElements=new[]{
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180},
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
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter});
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var s=Enumerable.Range(0,24).Select(i=>new EpbWeatherSample(start.AddHours(i),5+3*Math.Sin(i/24d*2*Math.PI),0.60,0,0,0,2,DayOfYear:1,ClockHour:i+1)).ToArray();
    return new EpbClimateDataset("P722_CLIMATE","CUSTOM",47,15,350,s,source,
        new EpbWeatherDatasetMetadata("P722 short fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Phase 7.22 native fixture"));
}
