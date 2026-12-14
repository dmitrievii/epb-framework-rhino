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
using static IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyRuntime;
int pass=0;
void Check(bool yes,string context){if(!yes)throw new Exception("FAILED "+context);pass++;}
void Near(double result,double expected,string context){Check(Math.Abs(result-expected)<1e-10,context+": "+result+" != "+expected);}
void Reject(Action call,string error){try{call();}catch(InvalidOperationException e){Check(e.Message.Contains(error,StringComparison.Ordinal),"error context "+error+" but "+e.Message);return;}throw new Exception("Expected "+error);}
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
