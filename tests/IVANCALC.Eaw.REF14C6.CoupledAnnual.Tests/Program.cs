using IVANCALC.Analysis.Contracts;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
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

// Geometry and weather fixture adapted from WP21 R2 Stage B; no new normative values.
var src=new EpbSourceReference("REF14C6_CAUSAL_EN7", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();
var original=BuildConstruction(building,src);
var construction=original with{OpaqueConstructions=original.OpaqueConstructions.ToDictionary(x=>x.Key,x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)}),WindowOverridesByOpeningId=null};
var climate=BuildFullYearClimate(src);
EawUseContextDefinition Use(string id)
{
 if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))throw new Exception("No profile "+id);
 return new EawUseContextDefinition(id,20,26,"MODEL:REF14C6",Array.Empty<string>(),op with {LightingRuntimeControl=null,HumanPhysiology=null},opSource,false,false);
}
var uses=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){["ZA"]=Use("OFFICE"),["ZB"]=Use("EDUCATION")};
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
 ["ZA"]=new("ZA",true,false,false,true,100d/3600d,null,false,"MODEL:REF14C6",Array.Empty<string>(),MaximumHeatingPowerWatts:2900),
 ["ZB"]=new("ZB",true,false,false,true,100d/3600d,null,false,"MODEL:REF14C6",Array.Empty<string>(),MaximumHeatingPowerWatts:2900)
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,null,systems);
if(!resolved.IsResolved)throw new Exception("Fixture unresolved: "+string.Join(";",resolved.Diagnostics));
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
if(!mat.IsReady)throw new Exception("Materialization unready: "+string.Join(";",mat.Diagnostics));
var pair=resolved.AnnexDInterfaces.Single();
var physical=construction.ResolveOpaque(EawConstructionRole.InternalWall,pair.BoundaryIdsA.Single()).Construction!;
var layers=EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(physical,true);
var owners=new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>(StringComparer.Ordinal){
 [pair.PairId]=new(pair.PairId,layers,"MODEL:WP05R4:AUTHORED_A_TO_B")};
const string evidence="MODEL:REF14C6:EN7_FIXTURE";
var exterior=new Dictionary<string,IReadOnlyList<V.Input>>(StringComparer.Ordinal);
foreach(var (zone,input) in mat.InputsByZoneId)
{
    var rows=Enumerable.Range(0,input.Boundary.Count).Select(i=>new V.Input(zone,"SITE",i,
        1.2,293.15,input.Boundary.OutdoorAirTemperatureCelsius[i]+273.15,
        input.InitialStateTemperatureCelsius+273.15,1.2,1.2,2,
        new[]{new V.PressurePath("LEAK:"+zone,V.PathCategory.Leakage,1,0,100,.65,evidence)},
        Array.Empty<V.WindowPath>(),new[]{new V.MechanicalPath("SUP:"+zone,V.PathCategory.MechanicalSupply,120,evidence),new V.MechanicalPath("EXH:"+zone,V.PathCategory.MechanicalExtract,-120,evidence)},-2000,2000,1e-5,1e-12,120)).ToArray();
    exterior.Add(zone,rows);
}
var first=mat.InputsByZoneId.Values.First();
var expected=first.Boundary.Count;
var boilerPhysical=new EawUniversalGenerator("BOILER-SHARED",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
 .2,.2,.2,null,null,.9,null,null,null,"Water",true,false,"MODEL:REF14C6:BOILER_FIXTURE");
var boilerPlant=new EawUniversalGenerationPlant(new[]{boilerPhysical},new EawUniversalGenerationControl("Single","BOILER-SHARED",null,null,null),"MODEL:REF14C6:PLANT");
var nativeCircuit=new EawResolvedHourlyHeatingCircuit(20,-12,16,45,35,1.3,0,0,"MODEL:REF14C6:CURVE");
var boilerAuthored=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,.2,
 false,"BOILER",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"MODEL:REF14C6:BOILER");
var heat=new EawHeatingSystem("SOURCE:","MODEL:REF14C6:SHARED",false){Data=new EawHeatingSystemData(new[]{new ZoneId("ZA"),new ZoneId("ZB")},null,null,null,boilerAuthored,null,Array.Empty<H5056HeatingDhwDefinition>(),default,true,"MODEL:AUTHORED") {ResolvedGenerationPlant=boilerPlant,ResolvedHourlyHeatingCircuit=nativeCircuit}};
var link=new EawSourceLink(0,new Dictionary<string,double>{{"ZA",.4},{"ZB",.6}},"MODEL:REF14C6:EXPLICIT_WEIGHTS");
var terminals=new[]{"ZA","ZB"}.Select(id=>new EawHourlyEmitterCapacitySchedule(id,"MODEL:REF14C6:TERMINAL",Enumerable.Repeat(2900d,expected).ToArray(),new double[expected])).ToArray();
var model=new EawModel("REF14C6 causal EN7", "MODEL:REF14C6:PLANT_8760",false){ResolvedEpbModel=resolved,AuthoringRoute="HOURLY_EPW",
 Systems=new EawBuildingSystems("REF14C6 source plant","MODEL:REF14C6:PLANT",false){Heating=new[]{heat},HourlySourceCouplingLinks=new[]{link},HourlyEmitterAvailableCapacities=terminals},
 NativeSharedWallLayersByPairId=owners,NativeEn16798Part7PhysicalAirflowByZoneId=exterior};
int n=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF14C6 COUPLED: "+name);n++;}
Check(IVANCALC.Eaw.Grasshopper.Components.EawCalculateCompleteComponent.AvailableCalculationModels(model).SequenceEqual(new[]{"ISO52016"}),"no monthly or legacy bypass");
EawCalculationResultData Calculate(EawModel m,string route="ISO52016"){
 var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(m)).WithInput(1,true).WithInput(2,route).WithInput(7,"OFF");
 new EawCalculateCompleteComponent().TestSolve(da);
 return (da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data??throw new Exception("Calculate returned no data");
}
Check(Calculate(model,"MONTHLY").ThermalBalance is null&&Calculate(model,"ISO13790").ThermalBalance is null,"explicit alternate route refused");
var result=Calculate(model);
if(result.ThermalBalance is not {} thermal)throw new Exception("Coupled route failed: "+string.Join(" || ",result.Diagnostics.Select(x=>x.Code+":"+x.Message)));
var receipts=result.SameHourGeneratorSourceEvidence??throw new Exception("No accepted plant receipts");
var audit=result.SameHourGeneratorSourceAudit??throw new Exception("No independent audit");
Check(receipts.Count==expected&&audit.AnnualHours==8760&&audit.PlantCount==1,"one physical shared generator receipt per prepared hour");
Check(receipts.All(r=>r.GeneratedHeatKwh<=.200001&&r.RoomHeatKwhByZone["ZA"]<=.080001&&r.RoomHeatKwhByZone["ZB"]<=.120001),"shared 200 W plant cap and authored 40/60 allocation");
Check(Math.Abs(audit.AnnualGeneratorHeatKwh-audit.AnnualRoomHeatKwh-audit.AnnualDistributionLossKwh)<1e-6&&audit.AnnualOtherCarrierKwh>0,"annual independent thermal and carrier closure");
Check(!result.IsComplete&&result.Scenarios.Count==0&&result.HourlyGeneration is null,"no second postsolve dispatch or national posting");
var baseline=BuildingEnergyCalculationCoordinator.Execute(model with{ValueFingerprint="MODEL:REF14C6:BASELINE",Systems=null});
if(baseline.Result.Data?.ThermalBalance is not {} baseThermal)throw new Exception("Counterfactual failed: "+string.Join(" || ",baseline.Diagnostics.Entries.Select(x=>x.Code+":"+x.Message)));
Check(thermal.Zones.Sum(z=>z.AnnualHeatingNeedKilowattHours)<baseThermal.Zones.Sum(z=>z.AnnualHeatingNeedKilowattHours),"generator shortfall changes annual thermal delivery");
Check(thermal.Zones.Any(z=>z.Hourly!.OperativeTemperatureCelsius.Zip(baseThermal.Zones.Single(b=>b.ZoneId==z.ZoneId).Hourly!.OperativeTemperatureCelsius,(a,b)=>b-a).Any(d=>d>0.1)),"same-hour shortfall changes accepted operative temperature");
Check(thermal.Zones.Any(z=>z.Hourly!.UnmetHeatingSetpointKelvin!.Any(v=>v>0.1)),"unmet heating retained separately");
var denied=BuildingEnergyCalculationCoordinator.Execute(model with{NativeEn16798Part7PhysicalAirflowByZoneId=new Dictionary<string,IReadOnlyList<V.Input>>()});
Check(denied.Result.Data?.ThermalBalance is null&&denied.Diagnostics.Entries.Any(e=>e.Message.Contains("REF14C6-PLANT-HOLD")),"missing exact EN7 source rejected rather than legacy fallback");
var conflict=Calculate(model with{ValueFingerprint="MODEL:REF14C6:CONFLICT",RequiresHourlyTerminals=true});
Check(conflict.ThermalBalance is null&&conflict.Diagnostics.Any(e=>e.Message.Contains("REF14C6-PLANT-HOLD")),"competing local terminal owner rejected");
Console.WriteLine($"REF14C6 shared plant annual kWh: baseline={baseThermal.AnnualHeatingNeedKilowattHours:R}; delivered={thermal.AnnualHeatingNeedKilowattHours:R}; carrier={audit.AnnualOtherCarrierKwh:R}; receipts={receipts.Count}; init={first.InitializationHours}; max unmet={thermal.Zones.Max(z=>z.Hourly!.UnmetHeatingSetpointKelvin!.Max()):R}");
Console.WriteLine($"REF14C6 COUPLED CHECKS {n}/{n} PASS");
int c7=0;
void Check7(bool ok,string name){if(!ok)throw new Exception("REF14C7: "+name);Console.WriteLine("PASS REF14C7: "+name);c7++;}
void Hold7(Action f,string name){bool held=false;try{f();}catch(InvalidOperationException){held=true;}Check7(held,name);}
var projection=result.PhysicalGeneratorMonths??throw new Exception("No monthly generator projection");
Check7(projection.PhysicalMonthConserved&&!projection.NationalPostingAdmitted&&projection.Devices.Count==1&&projection.Plants.Count==1,"one building plant/device month ledger, no national posting");
var device=projection.Devices.Single();
Check7(device.GeneratorId=="BOILER-SHARED"&&device.H5050CarrierClassification==IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyCarrier.GaseousFossil,"existing H5050 gas classification without posting");
Check7(Math.Abs(device.CarrierInputKwh.Sum()-audit.AnnualOtherCarrierKwh)<1e-8&&projection.InitializationHours==first.InitializationHours,"annual physical carrier sum excludes warm-up");
var monthAxis=first.Boundary.MonthIndexOneBased!;
Check7(Enumerable.Range(1,12).All(m=>Math.Abs(device.CarrierInputKwh[m-1]-receipts.Where(r=>r.PreparedHour>=first.InitializationHours&&monthAxis[r.PreparedHour]==m).Sum(r=>r.CarrierInputKwh))<1e-8),"all 12 physical calendar months match independent hourly sums");
Check7(projection.Plants.All(p=>Enumerable.Range(0,12).All(m=>Math.Abs(p.RoomHeatKwh[m]+p.DistributionLossKwh[m]-device.GeneratedHeatKwh[m])<1e-8)),"monthly delivered heat and loss conserved");
Hold7(()=>PhysicalDeviceEnergyMonthlyProjector.ProjectSharedGenerators(mat,receipts.Skip(1).Append(receipts[1]).ToArray(),audit,model.Systems!),"duplicated and missing hour rejected");
var bad=receipts.ToArray();bad[0]=bad[0] with {Generators=bad[0].Generators.Select(g=>g with {Carrier=H5056EnergyCarrier.Electricity}).ToArray()};
Hold7(()=>PhysicalDeviceEnergyMonthlyProjector.ProjectSharedGenerators(mat,bad,audit,model.Systems!),"changed physical carrier rejected");
var auto=model with {ValueFingerprint="MODEL:REF14C7:AUTO_TERMINALS",Systems=model.Systems! with {HourlyEmitterAvailableCapacities=Array.Empty<EawHourlyEmitterCapacitySchedule>()}};
Check7(PhysicalPlantMaterializer.NeedsAutomaticBinding(auto)&&EawCalculateCompleteComponent.AvailableCalculationModels(auto).SequenceEqual(new[]{"ISO52016"}),"automatic source only exposes same-hour route");
var bound=PhysicalPlantMaterializer.Bind(auto.Systems!,mat);
Check7(bound.HourlySourceCouplingLinks.Single().AllocationWeights["ZA"]==.4&&bound.HourlyEmitterAvailableCapacities.All(x=>x.AvailableHeatingWatts.Count==expected&&x.AvailableHeatingWatts.All(v=>v==2900d)&&x.AvailableCoolingWatts.All(v=>v==0d)),"resolved zone terminal power and prepared calendar materialized without changing explicit allocation");
Check7(auto.Systems!.HourlyEmitterAvailableCapacities.Count==0&&ReferenceEquals(bound.Heating,auto.Systems.Heating),"frozen authored generator/circuit unchanged");
var autoResult=Calculate(auto);
Check7(autoResult.ThermalBalance is not null&&autoResult.ThermalBalance.Zones.Zip(thermal.Zones,(a,b)=>a.Hourly!.SignedLoadWatts.SequenceEqual(b.Hourly!.SignedLoadWatts)&&a.Hourly.OperativeTemperatureCelsius.SequenceEqual(b.Hourly.OperativeTemperatureCelsius)).All(x=>x)&&autoResult.PhysicalGeneratorMonths!.Devices.Single().CarrierInputKwh.SequenceEqual(device.CarrierInputKwh),"automatic terminal annual execution equals explicit source bit-for-bit");
var noWeights=auto with {ValueFingerprint="MODEL:REF14C7:MISSING_WEIGHTS",Systems=auto.Systems with {HourlySourceCouplingLinks=Array.Empty<EawSourceLink>()}};
Check7(Calculate(noWeights).Diagnostics.Any(e=>e.Message.Contains("REF14C7-MATERIALIZATION-HOLD")&&e.Message.Contains("allocation weights")),"shared weights are never invented");
var partial=auto.Systems with{HourlyEmitterAvailableCapacities=terminals.Take(1).ToArray()};
Hold7(()=>PhysicalPlantMaterializer.Bind(partial,mat),"partial frozen terminal roster rejected");
var separate=new[]{"ZA","ZB"}.Select(id=>heat with {Data=heat.Data! with {ZoneIds=new[]{new ZoneId(id)},ResolvedGenerationPlant=new EawUniversalGenerationPlant(new[]{boilerPhysical with{Id="BOILER-"+id}},new EawUniversalGenerationControl("Single","BOILER-"+id,null,null,null),"MODEL:REF14C7:EXCLUSIVE_OWNER")}}).ToArray();
var separateModel=noWeights with {ValueFingerprint="MODEL:REF14C7:EXCLUSIVE",Systems=noWeights.Systems! with {Heating=separate}};
var separateBound=PhysicalPlantMaterializer.Bind(separateModel.Systems!,mat);
Check7(separateBound.HourlySourceCouplingLinks.Count==2&&separateBound.HourlySourceCouplingLinks.All(x=>x.AllocationWeights.Count==1&&x.AllocationWeights.Values.Single()==1d),"sole recipient source links generated from existing heating zone roster");
var separateResult=Calculate(separateModel);
Check7(separateResult.SameHourGeneratorSourceAudit?.PlantCount==2&&separateResult.PhysicalGeneratorMonths?.Devices.Count==2&&separateResult.SameHourGeneratorSourceEvidence?.Count==2*expected&&!separateResult.IsComplete,"two separately owned plants execute annually with unique carrier identities");
Console.WriteLine("REF14C7 MONTHLY CARRIER CSV: month,carrier_kwh,generated_kwh,room_kwh,loss_kwh");
for(int m=0;m<12;m++)Console.WriteLine(FormattableString.Invariant($"REF14C7 MONTH {m+1},{device.CarrierInputKwh[m]:R},{device.GeneratedHeatKwh[m]:R},{projection.Plants.Single().RoomHeatKwh[m]:R},{projection.Plants.Single().DistributionLossKwh[m]:R}"));
Console.WriteLine($"REF14C7 CHECKS {c7}/{c7} PASS");

// REF15B2: one ordinary authored plan drives EPB Model and Calculate without EN7 fixture injection.
int b2=0;
void CheckB2(bool ok,string name){if(!ok)throw new Exception("REF15B2: "+name);Console.WriteLine("PASS REF15B2: "+name);b2++;}
void HoldB2(Action f,string name){bool held=false;try{f();}catch(InvalidOperationException){held=true;}CheckB2(held,name);}
var commonUses=uses.ToDictionary(x=>x.Key,x=>x.Value with {OperatingProfile=x.Value.OperatingProfile! with {MinimumVentilationRateLpsM2=.25, VentilationRequirementReference=null}},StringComparer.Ordinal);
var commonGenerator=boilerAuthored with {MaximumAvailableThermalPowerKilowatts=.2,AbsoluteThermalPowerLimitKilowatts=.2,DeclaredHeatConversionEfficiency=.9};
var commonHeat=heat with {Data=heat.Data! with {Generator=commonGenerator,ResolvedGenerationPlant=UniversalGenerationRuntime.Resolve(commonGenerator)}};
var commonSystems=model.Systems! with {Heating=new[]{commonHeat},HourlyEmitterAvailableCapacities=Array.Empty<EawHourlyEmitterCapacitySchedule>()};
var commonPlan=new EawZoneAssignmentPlan("REF15B2 ordinary heating","MODEL:REF15B2:PLAN",false){ModelId=building.ModelId,IndoorConditionsByZoneId=commonUses,Systems=commonSystems,
 Rows=building.Zones.Select(z=>new EawZoneAssignmentRow(z.ZoneId,z.ZoneId,z.BuildingId,0,"FIXTURE",commonUses[z.ZoneId].ProfileId,"Heating","OFF","Natural","OFF","MODEL","MODEL","MODEL","MODEL","MODEL")).ToArray(),
 ZoneHvacLimits=building.Zones.ToDictionary(z=>z.ZoneId,z=>new EawZoneHvacLimit(z.ZoneId,2900,0,"ZONE_MANAGER_ZONE_EMITTER_CEILING:FIXTURE","NOT_INSTALLED"){HeatingInstalled=true,CoolingInstalled=false},StringComparer.Ordinal)};
CanonicalHeating.Validate(commonPlan);
CheckB2(CanonicalHeating.AdmitMonthly(commonPlan),"positive installed ratings eligible for ideal monthly admission (gate only)");
HoldB2(()=>CanonicalHeating.Validate(commonPlan with {Systems=commonSystems with {HourlySourceCouplingLinks=Array.Empty<EawSourceLink>()}}),"missing shared weights held");
HoldB2(()=>CanonicalHeating.Validate(commonPlan with {Systems=commonSystems with {Heating=new[]{commonHeat with {Data=commonHeat.Data! with {ResolvedHourlyHeatingCircuit=nativeCircuit with {NonRecoverableDistributionUaWattsPerKelvin=null,DistributionLossEnvironmentTemperatureCelsius=null}}}}}}),"unknown external UA held");
EawModel AssembleB2(EawZoneAssignmentPlan p){
 var da=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,construction).WithInput(3,p);
 new EpbModelComponent().TestSolve(da);
 return (da.Data.GetValueOrDefault(0) as EawModelGoo)?.Value??throw new Exception("REF15B2: no EPB Model");
}
var commonModel=AssembleB2(commonPlan);
CheckB2(commonModel.CanonicalHeating&&!commonModel.RequiresHourlyTerminals&&commonModel.NativeEn16798Part7PhysicalAirflowByZoneId.Count==0&&EawCalculateCompleteComponent.AvailableCalculationModels(commonModel).SequenceEqual(new[]{"ISO52016"}),"ordinary EPB Model selects common heating route without manufactured EN7");
var commonResult=Calculate(commonModel);
var commonAudit=commonResult.SameHourGeneratorSourceAudit??throw new Exception("REF15B2: " + string.Join(" || ",commonResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
CheckB2(commonAudit.AnnualHours==8760&&commonAudit.PhysicalHourReceipts==expected&&commonResult.SameHourGeneratorSourceEvidence!.All(r=>r.GeneratedHeatKwh<=.200001),"one capped plant commits every hour");
CheckB2(Math.Abs(commonAudit.AnnualGeneratorHeatKwh-commonAudit.AnnualRoomHeatKwh-commonAudit.AnnualDistributionLossKwh)<1e-6&&Math.Abs(commonAudit.AnnualOtherCarrierKwh*.9-commonAudit.AnnualGeneratorHeatKwh)<1e-6,"independent heat and fuel closure");
CheckB2(commonResult.PhysicalGeneratorMonths?.PhysicalMonthConserved==true&&!commonResult.IsComplete,"monthly carrier projection without statutory posting");
var changedLimits=commonPlan.ZoneHvacLimits.ToDictionary(x=>x.Key,x=>x.Key=="ZA"?x.Value with{HeatingEmitterCapWatts=30}:x.Value,StringComparer.Ordinal);
var reduced=Calculate(AssembleB2(commonPlan with{ZoneHvacLimits=changedLimits}));
CheckB2(reduced.ThermalBalance is not null&&reduced.ThermalBalance.Zones.Single(z=>z.ZoneId=="ZA").Hourly!.SignedLoadWatts.Max()<=30.000001&&reduced.ThermalBalance.Zones.Single(z=>z.ZoneId=="ZA").Hourly!.OperativeTemperatureCelsius.Zip(commonResult.ThermalBalance!.Zones.Single(z=>z.ZoneId=="ZA").Hourly!.OperativeTemperatureCelsius,(a,b)=>b-a).Any(d=>d>.01),"terminal rating affects accepted temperature in ordinary Calculate");
var zeroLimits=changedLimits.ToDictionary(x=>x.Key,x=>x.Key=="ZA"?x.Value with{HeatingEmitterCapWatts=0}:x.Value,StringComparer.Ordinal);
CheckB2(!CanonicalHeating.AdmitMonthly(commonPlan with{ZoneHvacLimits=zeroLimits}),"zero/off not silently dropped in monthly route");
Console.WriteLine(FormattableString.Invariant($"REF15B2 ANNUAL: room={commonAudit.AnnualRoomHeatKwh:R}; generated={commonAudit.AnnualGeneratorHeatKwh:R}; gas={commonAudit.AnnualOtherCarrierKwh:R}; reduced={reduced.SameHourGeneratorSourceAudit!.AnnualRoomHeatKwh:R}"));
EawModel VariantB2(EawHeatGeneratorData g,EawResolvedHourlyHeatingCircuit c){
 var h=commonHeat with{Data=commonHeat.Data! with{Generator=g,ResolvedGenerationPlant=UniversalGenerationRuntime.Resolve(g),ResolvedHourlyHeatingCircuit=c}};
 return AssembleB2(commonPlan with{Systems=commonSystems with{Heating=new[]{h}}});
}
var greater=Calculate(VariantB2(commonGenerator with{RatedPowerKilowatts=.4,MaximumAvailableThermalPowerKilowatts=.4,AbsoluteThermalPowerLimitKilowatts=.4},nativeCircuit));
var ga=greater.SameHourGeneratorSourceAudit??throw new Exception("REF15B2 increased generator held");
CheckB2(ga.AnnualRoomHeatKwh>commonAudit.AnnualRoomHeatKwh&&greater.SameHourGeneratorSourceEvidence!.All(x=>x.GeneratedHeatKwh<=.400001),"generator rating increase changes delivered heat under new cap");
var lessEff=Calculate(VariantB2(commonGenerator with{DeclaredHeatConversionEfficiency=.8},nativeCircuit));
var ea=lessEff.SameHourGeneratorSourceAudit??throw new Exception("REF15B2 efficiency held");
CheckB2(Math.Abs(ea.AnnualGeneratorHeatKwh-commonAudit.AnnualGeneratorHeatKwh)<1e-6&&Math.Abs(ea.AnnualOtherCarrierKwh*.8-ea.AnnualGeneratorHeatKwh)<1e-6,"efficiency changes carrier, not thermal delivery");
var lossy=Calculate(VariantB2(commonGenerator,nativeCircuit with{NonRecoverableDistributionUaWattsPerKelvin=.1}));
var la=lossy.SameHourGeneratorSourceAudit??throw new Exception("REF15B2 distribution held");
CheckB2(la.AnnualDistributionLossKwh>0&&Math.Abs(la.AnnualGeneratorHeatKwh-la.AnnualRoomHeatKwh-la.AnnualDistributionLossKwh)<1e-6&&la.AnnualRoomHeatKwh<commonAudit.AnnualRoomHeatKwh,"nonzero external UA consumes part of same-hour generation");
Console.WriteLine(FormattableString.Invariant($"REF15B2 SENSITIVITY: larger-room={ga.AnnualRoomHeatKwh:R}; lower-eff-carrier={ea.AnnualOtherCarrierKwh:R}; lossy-room={la.AnnualRoomHeatKwh:R}; loss={la.AnnualDistributionLossKwh:R}"));
Console.WriteLine($"REF15B2 CHECKS {b2}/{b2} PASS");

// REF15B2 HF1: no dummy walls, independent physical generator and HP tests.
int hf=0;
void CheckHF(bool ok,string name){if(!ok)throw new Exception("REF15B2HF1: "+name);Console.WriteLine("PASS REF15B2HF1: "+name);hf++;}
var single=BuildModel();
single.ModelId="MODEL:REF15B2HF1:SINGLE";
single.Zones=single.Zones.Where(z=>z.ZoneId=="ZA").ToArray();
single.Buildings.Single().ZoneIds=new[]{"ZA"}; single.Buildings.Single().VolumeM3=300;
single.Storeys.Single().ZoneIds=new[]{"ZA"};
single.Boundaries=single.Boundaries.Where(b=>b.ZoneId=="ZA"&&b.Condition==BoundaryConditionKind.Outdoors).ToArray();
single.SurfaceElements=single.SurfaceElements.Where(e=>e.ZoneId=="ZA").ToArray();
var singleOriginal=BuildConstruction(single,src);
var singleConstruction=singleOriginal with{OpaqueConstructions=singleOriginal.OpaqueConstructions.ToDictionary(x=>x.Key,x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)}),WindowOverridesByOpeningId=null};
var singleHeat=commonHeat with{Data=commonHeat.Data! with{ZoneIds=new[]{new ZoneId("ZA")}}};
var singlePlan=commonPlan with{ModelId=single.ModelId,Rows=commonPlan.Rows.Where(z=>z.ZoneId=="ZA").ToArray(),IndoorConditionsByZoneId=commonUses.Where(x=>x.Key=="ZA").ToDictionary(x=>x.Key,x=>x.Value),ZoneHvacLimits=commonPlan.ZoneHvacLimits.Where(x=>x.Key=="ZA").ToDictionary(x=>x.Key,x=>x.Value),Systems=commonSystems with{Heating=new[]{singleHeat},HourlySourceCouplingLinks=Array.Empty<EawSourceLink>()}};
EawModel AssembleSingle(EawZoneAssignmentPlan p){
 var da=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,single).WithInput(2,singleConstruction).WithInput(3,p);
 new EpbModelComponent().TestSolve(da);
 return (da.Data.GetValueOrDefault(0) as EawModelGoo)?.Value??throw new Exception("HF1: single EPB Model not created");
}
var singleModel=AssembleSingle(singlePlan);
CheckHF(singleModel.CanonicalHeating&&singleModel.ResolvedEpbModel!.AnnexDInterfaces.Count==0,"ordinary single zone has no synthetic interzone face");
var singleResult=Calculate(singleModel);
var sa=singleResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 single: "+string.Join(" || ",singleResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
CheckHF(sa.AnnualHours==8760&&sa.PlantCount==1&&sa.PhysicalHourReceipts==expected&&singleResult.ThermalBalance!.Zones.Count==1,"single-zone coupled annual calendar");
CheckHF(sa.AnnualRoomHeatKwh>0&&Math.Abs(sa.AnnualGeneratorHeatKwh-sa.AnnualRoomHeatKwh-sa.AnnualDistributionLossKwh)<1e-6&&Math.Abs(sa.AnnualOtherCarrierKwh*.9-sa.AnnualGeneratorHeatKwh)<1e-6&&singleResult.SameHourGeneratorSourceEvidence!.All(r=>r.GeneratedHeatKwh<=.200001),"single-zone power and carrier closure");
var singleZero=singlePlan with{ZoneHvacLimits=singlePlan.ZoneHvacLimits.ToDictionary(x=>x.Key,x=>x.Value with{HeatingEmitterCapWatts=0,HeatingInstalled=false})};
var zeroResult=Calculate(AssembleSingle(singleZero));
var za=zeroResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 zero: "+string.Join(" || ",zeroResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
CheckHF(Math.Abs(za.AnnualRoomHeatKwh)<1e-9&&Math.Abs(za.AnnualGeneratorHeatKwh)<1e-9,"zero installed terminal no thermal generation");
Console.WriteLine(FormattableString.Invariant($"HF1 SINGLE: room={sa.AnnualRoomHeatKwh:R}; gas={sa.AnnualOtherCarrierKwh:R}; zero={za.AnnualRoomHeatKwh:R}"));
var hp=commonGenerator with{GeneratorKind=H5056GeneratorKind.HeatPump,EnergyCarrier=H5056EnergyCarrier.Electricity,HeatSource="OutdoorAirToWater",HeatSink="Water",DeclaredHeatConversionEfficiency=null,Overrides=new H5056SystemOverrides(HeatPumpThermodynamicQualityFactor:.45)};
var hpResult=Calculate(VariantB2(hp,nativeCircuit));
var ha=hpResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 HP: "+string.Join(" || ",hpResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
var hpRows=hpResult.SameHourGeneratorSourceEvidence!.Where(x=>x.PreparedHour>=first.InitializationHours).SelectMany(x=>x.Generators).ToArray();
CheckHF(ha.AnnualHours==8760&&ha.PhysicalHourReceipts==expected&&hpRows.Sum(x=>x.CarrierInputKilowattHours)>0&&hpRows.Sum(x=>x.EnvironmentalHeatKilowattHours)>0,"HP full annual electrical and environmental heat");
CheckHF(hpRows.All(x=>Math.Abs(x.HeatingHeatKilowattHours-x.CarrierInputKilowattHours-x.EnvironmentalHeatKilowattHours)<1e-7)&&Math.Abs(ha.AnnualGeneratorHeatKwh-ha.AnnualRoomHeatKwh-ha.AnnualDistributionLossKwh)<1e-6,"HP first law and building balance");
var lowerHp=Calculate(VariantB2(hp with{Overrides=new H5056SystemOverrides(HeatPumpThermodynamicQualityFactor:.36)},nativeCircuit));
var lowRows=lowerHp.SameHourGeneratorSourceEvidence??throw new Exception("HF1 lower f0 held");
CheckHF(lowRows.Skip(first.InitializationHours).Sum(x=>x.CarrierInputKwh)>hpRows.Sum(x=>x.CarrierInputKilowattHours)&&Math.Abs(lowerHp.SameHourGeneratorSourceAudit!.AnnualRoomHeatKwh-ha.AnnualRoomHeatKwh)<1e-6,"f0 changes electric use without changing identical capacity curve");
var bi=hp with{GeneratorKind=H5056GeneratorKind.BivalentHeatPump,Primary=hp,Secondary=commonGenerator,OperatingMode="Alternative",BivalencePointCelsius=2};
var biResult=Calculate(VariantB2(bi,nativeCircuit));
var ba=biResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 bivalent: "+string.Join(" || ",biResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
var biRows=biResult.SameHourGeneratorSourceEvidence!.Where(x=>x.PreparedHour>=first.InitializationHours).ToArray();
CheckHF(ba.AnnualHours==8760&&biRows.SelectMany(x=>x.Generators).Where(x=>x.Carrier==H5056EnergyCarrier.Electricity).Sum(x=>x.CarrierInputKilowattHours)>0&&biRows.SelectMany(x=>x.Generators).Where(x=>x.Carrier==H5056EnergyCarrier.NaturalGas).Sum(x=>x.CarrierInputKilowattHours)>0,"bivalent alternative uses both energy carriers");
CheckHF(biRows.All(r=>r.Generators.Count(g=>g.HeatingHeatKilowattHours>1e-8)<=1)&&Math.Abs(ba.AnnualGeneratorHeatKwh-ba.AnnualRoomHeatKwh-ba.AnnualDistributionLossKwh)<1e-6,"alternative generator dispatch exclusive and conservative");
Console.WriteLine(FormattableString.Invariant($"HF1 HP: room={ha.AnnualRoomHeatKwh:R}; electricity={hpRows.Sum(x=>x.CarrierInputKilowattHours):R}; environmental={hpRows.Sum(x=>x.EnvironmentalHeatKilowattHours):R}; lower-f0={lowRows.Skip(first.InitializationHours).Sum(x=>x.CarrierInputKwh):R}"));
Console.WriteLine(FormattableString.Invariant($"HF1 BIVALENT: room={ba.AnnualRoomHeatKwh:R}; electric={biRows.SelectMany(x=>x.Generators).Where(x=>x.Carrier==H5056EnergyCarrier.Electricity).Sum(x=>x.CarrierInputKilowattHours):R}; gas={biRows.SelectMany(x=>x.Generators).Where(x=>x.Carrier==H5056EnergyCarrier.NaturalGas).Sum(x=>x.CarrierInputKilowattHours):R}"));

var parallelResult=Calculate(VariantB2(bi with{OperatingMode="Parallel"},nativeCircuit));
var parAudit=parallelResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 parallel: "+string.Join(" || ",parallelResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
var parRows=parallelResult.SameHourGeneratorSourceEvidence!.Skip(first.InitializationHours).ToArray();
CheckHF(parAudit.AnnualHours==8760&&parRows.Any(r=>r.Generators.Count(g=>g.HeatingHeatKilowattHours>1e-8)==2)&&Math.Abs(parAudit.AnnualGeneratorHeatKwh-parAudit.AnnualRoomHeatKwh-parAudit.AnnualDistributionLossKwh)<1e-6,"parallel HP and gas may deliver same hour with one heat budget");
var partResult=Calculate(VariantB2(bi with{OperatingMode="PartParallel",HeatPumpCutoutTemperatureCelsius=-3},nativeCircuit));
var partAudit=partResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 part-parallel: "+string.Join(" || ",partResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
var partRows=partResult.SameHourGeneratorSourceEvidence!.Skip(first.InitializationHours).ToArray();
CheckHF(partAudit.AnnualHours==8760&&partRows.Where(r=>first.Boundary.OutdoorAirTemperatureCelsius[r.PreparedHour]<=-3).All(r=>r.Generators.Where(g=>g.Carrier==H5056EnergyCarrier.Electricity).All(g=>g.HeatingHeatKilowattHours==0))&&partRows.Any(r=>first.Boundary.OutdoorAirTemperatureCelsius[r.PreparedHour]<=-3&&r.Generators.Any(g=>g.Carrier==H5056EnergyCarrier.NaturalGas&&g.HeatingHeatKilowattHours>0)),"part-parallel cutout disables HP below threshold");
Console.WriteLine(FormattableString.Invariant($"HF1 PARALLEL: room={parAudit.AnnualRoomHeatKwh:R}; PARTPARALLEL: room={partAudit.AnnualRoomHeatKwh:R}"));
var warmFlow=Calculate(VariantB2(hp,nativeCircuit with{DesignSupplyTemperatureCelsius=55}));
var warmAudit=warmFlow.SameHourGeneratorSourceAudit??throw new Exception("HF1 flow held");
var warmRows=warmFlow.SameHourGeneratorSourceEvidence!.Skip(first.InitializationHours).SelectMany(r=>r.Generators).Where(g=>g.HeatingFullLoadCop.HasValue).ToArray();
var commonCop=hpRows.Where(g=>g.HeatingFullLoadCop.HasValue).Select(g=>g.HeatingFullLoadCop!.Value).Average();
CheckHF(warmRows.Average(g=>g.HeatingFullLoadCop!.Value)<commonCop&&warmAudit.AnnualRoomHeatKwh>0,"supply temperature affects hourly HP COP");
var circuitA=HourlyHeatingCircuitRuntime.Evaluate(nativeCircuit with{NonRecoverableDistributionUaWattsPerKelvin=.1},0,.2,1);
var circuitB=HourlyHeatingCircuitRuntime.Evaluate(nativeCircuit with{NonRecoverableDistributionUaWattsPerKelvin=.1,DesignReturnTemperatureCelsius=40},0,.2,1);
CheckHF(circuitB.NonRecoverableDistributionLossKilowattHours>circuitA.NonRecoverableDistributionLossKilowattHours,"return temperature consumes circuit property in existing operator");
var circuitC=HourlyHeatingCircuitRuntime.Evaluate(nativeCircuit with{NonRecoverableDistributionUaWattsPerKelvin=.1,EmitterExponent=2},0,.2,1);
CheckHF(circuitC.GeneratorRequiredSupplyTemperatureCelsius>circuitA.GeneratorRequiredSupplyTemperatureCelsius&&circuitC.NonRecoverableDistributionLossKilowattHours>circuitA.NonRecoverableDistributionLossKilowattHours,"emitter exponent consumes circuit property in existing operator");
var modulation=Calculate(VariantB2(commonGenerator with{MinimumContinuousModulationFraction=.25},nativeCircuit));
CheckHF(modulation.ThermalBalance is null&&modulation.Diagnostics.Any(d=>d.Message.Contains("requires its qualified hourly operator")),"unsupported modulation explicitly held, not silently ignored");
var badBuildingPlan=commonPlan with{Rows=commonPlan.Rows.Select(r=>r.ZoneId=="ZB"?r with{BuildingId="B2"}:r).ToArray()};
bool crossBuildingHeld=false;try{CanonicalHeating.Validate(badBuildingPlan);}catch(InvalidOperationException ex){crossBuildingHeld=ex.Message.Contains("one explicit building owner");}
CheckHF(crossBuildingHeld,"one circuit cannot silently span two building owners");

var independent=BuildModel();independent.ModelId="MODEL:REF15B2HF1:INDEPENDENT";
independent.Boundaries=independent.Boundaries.Where(b=>b.Condition==BoundaryConditionKind.Outdoors).ToArray();
var independentOriginal=BuildConstruction(independent,src);
var independentConstruction=independentOriginal with{OpaqueConstructions=independentOriginal.OpaqueConstructions.ToDictionary(x=>x.Key,x=>x.Value with{ThermalPerformance=Performance(1d/1.17d,src)}),WindowOverridesByOpeningId=null};
var independentDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,independent).WithInput(2,independentConstruction).WithInput(3,commonPlan with{ModelId=independent.ModelId});
new EpbModelComponent().TestSolve(independentDa);
var independentModel=(independentDa.Data.GetValueOrDefault(0) as EawModelGoo)?.Value??throw new Exception("HF1 independent no model");
var independentResult=Calculate(independentModel);
var ia=independentResult.SameHourGeneratorSourceAudit??throw new Exception("HF1 independent: "+string.Join(" || ",independentResult.Diagnostics.Select(d=>d.Code+":"+d.Message)));
CheckHF(independentModel.ResolvedEpbModel!.AnnexDInterfaces.Count==0&&independentResult.ThermalBalance!.Zones.Count==2&&ia.PhysicalHourReceipts==expected&&ia.PlantCount==1&&Math.Abs(ia.AnnualGeneratorHeatKwh-ia.AnnualRoomHeatKwh-ia.AnnualDistributionLossKwh)<1e-6,"thermally independent zones share exactly one generator budget without fake wall");
Console.WriteLine(FormattableString.Invariant($"HF1 INDEPENDENT: room={ia.AnnualRoomHeatKwh:R}; gas={ia.AnnualOtherCarrierKwh:R}"));
Console.WriteLine($"REF15B2HF1 CHECKS {hf}/{hf} PASS");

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

