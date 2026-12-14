using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using System.Reflection;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Serialization;

var root=Path.GetFullPath(args[0]);
var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_NWG_V1","heating-1.json")));
if(args.Contains("--major-renovation"))p=p with {RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
var z=p.UseZones.Single();var zid=z.Id.Value;
var (snapshot,construction,declarations)=EnvelopeIntegration.Build(p,args.Contains("--historical-zero-opaque") ? "LIGHT" : null);
var loc=new At2025ClimateDataRepository().FindLocationsByName(p.Location.Municipality).Single(x=>x.ClimateRegionCode=="ZA" && p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);
var output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
var exact=args.Contains("--table42-physical");
var historical=exact || args.Contains("--historical-pipes");
var major=args.Contains("--major-renovation");
var declaredNat=args.Contains("--declared-nat");
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,loc.CadastralCommunityNumber).WithInput(3,p.Location.ElevationMetres);
if(declaredNat)climateDa.WithInput(5,-13.40);
new ClimateComponent().TestSolve(climateDa);
var declaredClimate=(IVANCALC.Eaw.BuildingIntegration.EawClimateContextDefinition)climateDa.Data[0]!;
var natInput=declaredNat?new EawSiteDesignTemperature(-13.40,loc.CadastralCommunityNumber,p.Location.ElevationMetres,declaredClimate.DeclaredSiteDesignTemperatureSource!):null;
int annualChecks=0, pairChecks=0, ref13cChecks=0;
void Check13c(bool ok,string name){if(!ok)throw new Exception("REF13C: "+name);ref13cChecks++;Console.WriteLine("PASS REF13C: "+name);}
void Check30(bool ok,string name){if(!ok)throw new Exception("REF12H30: "+name);pairChecks++;Console.WriteLine("PASS H30: "+name);}
void Check29(bool ok,string name){if(!ok)throw new Exception("REF12H29: "+name);annualChecks++;Console.WriteLine("PASS H29: "+name);}
var rows=new List<object>();int complete=0,passed=0,admissionChecks=0,referenceChecks=0,heatingChecks=0;
void Check28(bool ok,string name){if(!ok)throw new Exception("REF12H28: "+name);heatingChecks++;Console.WriteLine("PASS H28: "+name);}
void Check27(bool ok,string name){if(!ok)throw new Exception("REF12H27: "+name);referenceChecks++;Console.WriteLine("PASS H27: "+name);}
void Check26(bool ok,string name){if(!ok)throw new Exception("REF12H26: "+name);admissionChecks++;Console.WriteLine("PASS H26: "+name);}
foreach(var id in new[]{36,37,40,41,42,43}){
 try{
 var manager=new ZoneManagerComponent();
 EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);return da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new Exception("No assignment plan");}
 void Edit(string name,params object?[] values)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
 void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine($"PASS {id}: {name}");}
 _=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");
 Edit("SetSystemService","Heating","DISTRICT_HEATING");Edit("SetDhwOption","DhwMode","SHARED_HEATING");
 if(historical){Edit("SetHeatingPipeInsulation","EqualDiameterPre2025");Edit("SetHeatingBranchInsulation","OneThird");Edit("SetDhwOption","DhwInsulation","EqualDiameterPre2025");}

 if(exact){Edit("SetPhysicalServiceView","Heating");Edit("SetPhysicalOption","Control","MANUAL_VALVES");Edit("SetHeatingFittingsInsulated","False");}
 Edit("SetBuildingN50",.60);Edit("SetLightingMethod","Benchmark");Edit("SetLightingParameter","Luminaire","RasterPrismatic");Edit("SetLightingParameter","Lamp","LedUnspecified");Edit("SetLightingParameter","Occupancy","ManualOnOff");Edit("SetLightingParameter","Constant","NonDimmable");
 bool mechanical=id is 36 or 37 or 41 or 42;bool cooled=id>=40;bool night=id is 37 or 40 or 41 or 43;
 Edit("SetSystemService","Ventilation",mechanical?(id==36?"MECHANICAL_AIR_RENEWAL_NO_HR":"MECHANICAL_AIR_RENEWAL"):"NATURAL");
 Edit("SetNightVentilationAvailable",night);
 if(mechanical){
  Edit("SetVentilationSystemKind",id==36?H5057SystemKind.AirRenewal:id==41?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess);
  if(id==41)Edit("SetVentilationAirflow","CUSTOM",40000.0,1.0);
  Edit("SetVentilationHeatRecovery",id==36?"NONE":id==41?"HEAT_AND_MOISTURE":"SENSIBLE",id==36?0.0:id==37?.50:id==41?.73:.67,id==41?.50:0.0);
  Edit("SetVentilationAdvanced",false,id==37?.15:0.0,0.0);
  if(id!=36){
   Edit("SetVentilationAirTreatment",id==37?"HEATING":"HEATING_HUMIDIFICATION_COOLING",35.0,17.0);
   var humid=id==42?new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.HighPressure,H5057EvaporativeControlKind.SpeedControlled,6.0,SourceInputsClosed:true):new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true);
   Edit("SetVentilationEquipment",humid,new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true));
  }
 }
 Edit("SetSystemService","Cooling",id switch{40=>"AIR_COOLED_ROOM_COMPRESSION",41=>"WATER_COOLED_CENTRAL_COMPRESSION",42=>"RLT_PLUS_FANCOIL_COMPRESSION",43=>"ABSORPTION_ACTIVATED_SLAB",_=>"NOT_INSTALLED"});
 var initial=Solve();
 if(cooled){
  var eq=new EawCoolingPhysicalEquipment(200);
  if(id==41)eq=eq with{RltOnlyBranch=new(H5058RltCoolingMediumKind.ChilledWater6_12,H5058HumidityRequirement.WithTolerance,H5058AirDistributionKind.InsideConditionedInsulated,H5058DistributionLocation.InsideBuilding,true,new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None))};
  Edit("SetCoolingPhysicalEquipment",eq);
 }
 var plan=Solve();var systems=plan.Systems??throw new Exception("No systems: "+plan.Summary);
 var v=systems.Ventilation.Single().CoreVentilation??throw new Exception("No ventilation");
 Check(v.NightVentilationAvailable==night,"night ventilation physical input reaches definition");
 var profile=z.ResolveUsageProfile(new At2025UsageProfileService(new At2025ClimateDataRepository()));
 var expectedFlow=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(p,z)*(profile.RltAirChangePerHour??profile.HygienicAirChangePerHour);
 Check(mechanical ? Math.Abs(v.MechanicalAirFlowCubicMetresPerHour!.Value-(id==41?40000.0:expectedFlow))<1e-8 : v.MechanicalAirFlowCubicMetresPerHour is null,"automatic H5057 reference-volume flow or explicit custom flow or natural absence");

 Check(manager.Params.Input.Count==9&&!manager.Params.Input.Any(q=>q.Name.Contains("AP Air",StringComparison.Ordinal)),"ordinary nine inputs");
 var f=systems.ZoneManagerFinalDefinitions??throw new Exception("No frozen final definitions: "+plan.Summary);
 if(historical){
  var hd=f.HeatingDhw.Single();var pipes=hd.HeatingDistributionAuthoring;
  Check(pipes is {DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,BranchInsulation:H5056PipeInsulationRatio.OneThird},"REF7 declared historical main and independent branch insulation reaches H5056");
  Check(hd.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025}},"REF7 declared historical DHW insulation reaches H5056 with shared owner");
 }

 if(exact){var h=f.HeatingDhw.Single();var e=H5056ResolvedHeatingEquipment.Emission(h);var d=H5056ResolvedHeatingEquipment.Distribution(h);Check(e.RoomControlType==H5056RoomControlType.ManualValves && e.EmitterType==H5056EmitterType.RadiatorOrIndividualHeater,"Table42 physical manual control");Check(!d.DistributionFittingsInsulated&&!d.RiserFittingsInsulated&&!d.BranchFittingsInsulated,"Table42 physical uninsulated fittings");}
 if(id==41){var c=f.Cooling.Single();Check(c.CoolingTopology==H5058CoolingTopology.RltOnly&&c.StaticPumpCircuit is null&&c.StaticCoolingSystem==H5058StaticCoolingSystemKind.None&&c.RltPumpCircuit?.ConsumerHeatExchanger==H5058PumpComponent.None,"one RLT only cooling branch with no static owner");}
 if(cooled){
  var actual=f.Cooling.Single();Check(actual.NominalCoolingCapacityKilowatts==200,"physical capacity");
  // Test oracle only: the existing physical H5058 definition used by the execution census.
  var expected=MaterializeH5058Definition(id-39,z.Id);
  if(id==41){
   Check(expected.RltPumpCircuit?.ConsumerHeatExchanger==H5058PumpComponent.CentralAirCooler,"H34 standalone H5058 census input remains unchanged");
   expected=expected with {RltPumpCircuit=expected.RltPumpCircuit! with {ConsumerHeatExchanger=H5058PumpComponent.None}};
  }
  string Canon(H5058CoolingDefinition d)=>JsonSerializer.Serialize(d with{SourceId="",SourceNote="",CapacityResolutionSource="",StaticPumpCircuit=d.StaticPumpCircuit is {} sp?sp with{SourceNote=""}:null,RltPumpCircuit=d.RltPumpCircuit is {} rp?rp with{SourceNote=""}:null});
  Check(Canon(expected)==Canon(actual),"exact physical H5058 definition parity with existing census materialization and AP-declared RLT-only consumer exception (metadata excluded)");
 }
 if(id==43){
  var c=f.Cooling.Single();Check(c.StaticPumpCircuit?.ConsumerHeatExchanger==H5058PumpComponent.None,"original slab pump has no additional consumer exchanger");
  Check(c.FinalEnergyCarrier==H5050EnergyCarrier.DistrictHeatRenewable,"original independent absorption heat carrier preserved");
 }
 var project=p with {Location=p.Location with{CadastralCommunityNumber=loc.CadastralCommunityNumber},ExternalBalanceTransfers=ExternalBalanceTransfers.Empty,UseZones=new[]{z with{IsCooled=cooled}},VentilationDefinitions=new[]{v},AirTightnessDefinitions=p.AirTightnessDefinitions.Select(x=>x with{AirChangeRateAt50PascalPerHour=.60}).ToArray()};
 var lighting=systems.Lighting.Select(x=>x.Definition!).Where(x=>x!=null).ToArray();
 var model=new EawModel("Physical equipment replay with original geometry",plan.ValueFingerprint,false){CoreProject=project,ClimateBasis=ClimateBasis.Reference,AuthoringRoute="AT_NORMATIVE",ThermalBridgeMethod=ThermalBridgeCalculationMethod.TemporaryPercentageDefault,HeatingDhwDefinitions=f.HeatingDhw,RltDefinitions=f.Rlt,CoolingDefinitions=f.Cooling,LightingDefinitions=lighting,ClimateContext=declaredNat?declaredClimate:null};
 Probe.Check(plan,id.ToString(),output);
 var resolved=EnvelopeIntegration.Resolve(project,snapshot,construction,declarations,plan,climateDa);Console.WriteLine("EPB MODEL PASS "+id);
 EnvelopeIntegration.Direct(id+"--ordinary-editor",resolved,output);
 if(!args.Contains("--historical-zero-opaque")){
 var noOpaque=resolved with {OpaqueSolarInputs=Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),RegulatoryPartitions=resolved.RegulatoryPartitions.Select(part=>part with{OpaqueSolarInputs=Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>()}).ToArray(),ValueFingerprint=EawFingerprint.Of(new{resolved.ValueFingerprint,Diagnostic="no opaque solar input"})};
 EnvelopeIntegration.Direct(id+"--ordinary-editor",noOpaque,Path.Combine(output,"opaque-solar-isolation"));
 }
 model=model with{CoreProject=EnvelopeIntegration.WithResolvedEnvelope(project,resolved)};
 EnvelopeIntegration.AuditInputs(id.ToString(),resolved,model,output);
 var data=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(data);
 var result=((EawResultGoo)data.Data[0]!).Value.Data!;var receipt=result.SixStateProduction??throw new Exception("No receipt");
 var opt=new JsonSerializerOptions{WriteIndented=true,NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};Directory.CreateDirectory(Path.Combine(output,"receipts"));
 File.WriteAllText(Path.Combine(output,"receipts",$"{id}--ordinary-editor.receipt.json"),JsonSerializer.Serialize(new{Case=id.ToString(),Receipt=receipt,Status=result.Status},opt));Console.WriteLine("CALCULATE RECEIPT "+id+" "+receipt.States.Count);
 }catch(Exception e){Console.WriteLine("FAIL "+id+" "+e);}
}
static H5058CoolingDefinition MaterializeH5058Definition(int v,ZoneId z)=>v switch{1=>new(new[]{z},H5058CoolingSystemKind.AirCooledRoomCompression,"V1",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,RoomUnitKind:H5058RoomUnitKind.MultiSplit,PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,NominalCoolingCapacityKilowatts:200,BuildingUse:H5058BuildingUseKind.Office),2=>new(new[]{z},H5058CoolingSystemKind.WaterCooledCentralCompression,"V2",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R717,CompressorKind:H5058CompressorKind.Screw,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.ScrewSlideSingleStageV,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.RltOnly,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),3=>new(new[]{z},H5058CoolingSystemKind.RltPlusFanCoilCompression,"V3",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R407C,CompressorKind:H5058CompressorKind.PistonScroll,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C40_45,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.PistonScrollMultistageII,HeatRejectionKind:H5058HeatRejectionKind.Dry,CoolingTopology:H5058CoolingTopology.CombinedRltAndStatic,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,StaticCoolingSystem:H5058StaticCoolingSystemKind.ChilledWater6_12,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableDry,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CoolingCeilingOrConvector),RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),4=>new(new[]{z},H5058CoolingSystemKind.AbsorptionActivatedSlab,"V4",FinalEnergyCarrier:H5050EnergyCarrier.DistrictHeatRenewable,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C14_8,PartLoadControlKind:H5058PartLoadControlKind.LibrAbsorptionVII,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.ActivatedSlab18_20,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,AbsorptionHeatingMediumInletTemperature:H5058HeatingMediumInletTemperature.C80,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None)),_=>throw new ArgumentOutOfRangeException()};
