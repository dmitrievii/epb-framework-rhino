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
if(args.Contains("--local")){LocalPlantTests.Run(root,args[1],args[2]);return;}
var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_NWG_V1","heating-1.json")));
if(args.Contains("--major-renovation"))p=p with {RegulatoryContext=p.RegulatoryContext with {AssessmentType=AssessmentType.MajorRenovation}};
var z=p.UseZones.Single();var zid=z.Id.Value;
var snapshot=new BuildingModelSnapshot{ModelId="REF12H19-PORT",IsValid=true,
    Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=z.ConditionedGrossVolumeCubicMetres,ZoneIds=new[]{zid}}},
    Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{zid}}},
    Zones=new[]{new ZoneRecord{ZoneId=zid,BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}},
    Boundaries=new[]{new BoundaryRecord{BoundaryId="PORT-ONLY",BuildingId="B",StoreyId="S",ZoneId=zid,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}}};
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
 _=Solve();typeof(ZoneManagerComponent).GetField("_activeSystemSetName",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(manager,null);
 NormativeVentilationDraft ahu=new(){SystemTypeId=mechanical?(id==36?NormativeVentilationDraft.SystemTypeIdChoice.MECHANICAL_AIR_RENEWAL_NO_HR:NormativeVentilationDraft.SystemTypeIdChoice.MECHANICAL_AIR_RENEWAL):NormativeVentilationDraft.SystemTypeIdChoice.NATURAL,NightVentilationAvailable=night};
 if(mechanical){
  ahu.SystemKind=id==36?H5057SystemKind.AirRenewal:id==41?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess;
  if(id==41){ahu.AirflowMode=NormativeVentilationDraft.AirflowModeChoice.CUSTOM;ahu.DesignAirFlowCubicMetresPerHour=40000;}
  ahu.HeatRecoveryMode=id==36?NormativeVentilationDraft.HeatRecoveryModeChoice.NONE:id==41?NormativeVentilationDraft.HeatRecoveryModeChoice.HEAT_AND_MOISTURE:NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE;
  ahu.HeatRecoveryTemperatureEfficiency=id==36?0.0:id==37?.50:id==41?.73:.67;ahu.HeatRecoveryMoistureEfficiency=id==41?.50:0.0;ahu.SummerBypassAvailable=false;ahu.GroundHeatExchangerEfficiencyHeating=id==37?.15:0.0;
  if(id!=36){ahu.AirTreatmentMode=id==37?NormativeVentilationDraft.AirTreatmentModeChoice.HEATING:NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING;ahu.HeatingSupplyTemperatureLimitCelsius=35;ahu.CoolingSupplyTemperatureLimitCelsius=17;
   ahu.Humidifier=new HumidifierDraft(id==42?new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.HighPressure,H5057EvaporativeControlKind.SpeedControlled,6.0,SourceInputsClosed:true):new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true)).Build();
   ahu.AirHeating=new AirHeaterDraft(new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true)).Build();
  }
 }
 Edit("SaveBuildingAhu",ahu);_=Solve();
 var cd=new CoolingDraft{SystemType=id switch{40=>CoolingDraft.Technology.AIR_COOLED_ROOM_COMPRESSION,41=>CoolingDraft.Technology.WATER_COOLED_CENTRAL_COMPRESSION,42=>CoolingDraft.Technology.RLT_PLUS_FANCOIL_COMPRESSION,43=>CoolingDraft.Technology.ABSORPTION_ACTIVATED_SLAB,_=>CoolingDraft.Technology.NOT_INSTALLED}};
 Edit("SaveBuildingCooling",cd);var initial=Solve();
 if(cooled){cd.NominalCapacityKilowatts=200;
  if(id==41){var branch=new RltBranchDraft(null){Installed=true,Medium=H5058RltCoolingMediumKind.ChilledWater6_12,HumidityRequirement=H5058HumidityRequirement.WithTolerance,AirDistribution=H5058AirDistributionKind.InsideConditionedInsulated,DistributionLocation=H5058DistributionLocation.InsideBuilding,HeatRecoveryPresent=true,GeneratorHeatExchanger=H5058PumpComponent.PlateEvaporator,ControlValve=H5058PumpValveKind.ThrottleOnOff,ConsumerHeatExchanger=H5058PumpComponent.None};cd.Existing=new EawCoolingPhysicalEquipment{RltOnlyBranch=branch.Build()};}
  Edit("SaveBuildingCooling",cd);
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
 var hd20=f.HeatingDhw.Single();
 Check(H5056ActualReferenceMethod.IsCoupledNwgSecondary(hd20),"automatic shared secondary exchanger topology selected");
 Check(!H5056ActualReferenceMethod.IsCoupledNwgSecondary(hd20 with {Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:100)}),"explicit rating not overwritten");
 Check(!H5056ActualReferenceMethod.IsCoupledNwgSecondary(hd20 with {DhwTopology=hd20.DhwTopology! with {GeneratorConnection=H5056DhwGeneratorConnection.IndependentDirectElectric}}),"independent DHW excluded");
 Check(!H5056ActualReferenceMethod.IsCoupledNwgSecondary(hd20 with {GeneratorClassification=hd20.GeneratorClassification! with {IndependentProductionGenerator=true}}),"independent generator excluded");
 var ctx20=H5056ActualReferenceMethod.ResolveCoupledNwgSecondary(hd20);
 Check(ctx20.ValidationOnlyContext && ctx20.DiagnosticSharedSecondaryExchangerPump && ctx20.DiagnosticOfficeMaximumExchangerRating && ctx20.ApEquivalentAirHeatingComparison,"existing B7D/H/I context remains noncertifying");
 bool refused=false;try{(ctx20 with {ValidationOnlyContext=false}).Validate();}catch(InvalidOperationException){refused=true;}
 Check(refused,"statutory context promotion refused");
 var req20=new EawCalculationRequest(project,ClimateBasis.Reference,model.OpaqueSolarInputs,null,lighting,f.HeatingDhw,EawCalculationPolicies.Production(model.ThermalBridgeMethod),12,null,f.Rlt,f.Cooling){SiteDesignTemperature=natInput};
 var candidates = new List<object>();
 foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
 foreach(var time in new[]{MonthlyTimeBasisPolicy.CalendarMonthHours,MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours}){
  var cr=req20 with {ClimateBasis=basis,StopAfterBuildingDemandStage=11,Policies=req20.Policies with {InternalGainTimeBasis=time}};
  var rr=new At2025EawCalculationOrchestrator().Calculate(cr);
  candidates.Add(new {Climate=basis.ToString(),Time=time.ToString(),Stage=rr.Stage,Error=rr.Exception?.Message,Area=project.Building.ConditionedGrossFloorAreaSquareMetres,Heating=rr.MonthlyDemand?.HeatingDemand.ToArray(),Cooling=rr.MonthlyDemand?.CoolingDemand.ToArray(),DhwRecovery=rr.H5056DhwPreBalance?.AnnualRecoverableDhwLossesKilowattHours,Diagnostics=rr.Diagnostics.Where(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error).Select(x=>x.Message)});
 }
 File.WriteAllText(Path.Combine(output,$"{id}-certificate-candidates.json"),JsonSerializer.Serialize(candidates,new JsonSerializerOptions{WriteIndented=true}));
 var run20=new At2025EawCalculationOrchestrator().Calculate(req20);
 var expectedPair=exact&&declaredNat&&(id==36||id==37||id==40||id==42);
 var pair30=run20.H5050FinalEnergy?.ActualPairValidatedProduction;
 Check26((pair30 is not null)==expectedPair,"only qualified physical equipment promoted "+id);
 if(id==36||id==37||id==40||id==42){
    Check30((pair30 is not null)==expectedPair,"correct engineering scope "+id);
    if(expectedPair){
        Check30(pair30!.ExecutedStates.SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),"only Actual states "+id);
        Check30(run20.H5050FinalEnergy is {SourceSurfaceClosed:false,H5050_2NumericallyAccepted:false,ValidatedProduction:null,BatchValidatedProduction:null,Requirements.Count:0} && pair30.StrictSourceHolds.Contains("H5050_REF_ZUL_ENERGY_STATES_OPEN"),"no statutory/Ref/Zul promotion "+id);
        var altSite=new At2025EawCalculationOrchestrator().Calculate(req20 with {ClimateBasis=ClimateBasis.Site});
        Check30(altSite.H5050FinalEnergy?.ActualPairValidatedProduction is {} other && JsonSerializer.Serialize(other)==JsonSerializer.Serialize(pair30),"SK entrypoint same admission "+id);
        Check30(altSite.H5050FinalEnergy!.Scenarios.All(st=>st.FinalEnergyDemand.ToArray().SequenceEqual(run20.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==st.Scenario).FinalEnergyDemand.ToArray())),"SK entrypoint preserves vectors "+id);
        var explicitComparison=new At2025EawCalculationOrchestrator().Calculate(H5050InstalledAirServiceSelection.FromAuthoredRequest(req20,"Explicit comparison negative test"));
        Check30(explicitComparison.H5050FinalEnergy?.ActualPairValidatedProduction is null,"explicit comparator not admitted "+id);
        var otherPhysical=id is 36 or 37 or 42?req20 with {RltDefinitions=new[]{req20.RltDefinitions.Single() with {SupplySpecificFanPowerWattsPerCubicMetrePerSecond=999}}}:req20 with {CoolingDefinitions=new[]{req20.CoolingDefinitions.Single() with {RoomUnitKind=H5058RoomUnitKind.Unspecified}}};
        var changedRun=new At2025EawCalculationOrchestrator().Calculate(otherPhysical);
        Check30(changedRun.H5050FinalEnergy?.ActualPairValidatedProduction is null,"changed physical equipment not admitted "+id);
        var changedHeat=req20.HeatingDhwDefinitions.Single() with {HeatingEmissionAuthoring=req20.HeatingDhwDefinitions.Single().HeatingEmissionAuthoring! with {RoomControlType=H5056RoomControlType.NoControl}};
        Check30(new At2025EawCalculationOrchestrator().Calculate(req20 with{HeatingDhwDefinitions=new[]{changedHeat}}).H5050FinalEnergy?.ActualPairValidatedProduction is null,"changed heat control not admitted "+id);
        File.WriteAllText(Path.Combine(output,$"{id}-actual-pair-admission.json"),JsonSerializer.Serialize(pair30,new JsonSerializerOptions{WriteIndented=true}));
    }
 }
 if(id==41){
    var equipment=run20.ApEquivalentH5050Settlement?.EquipmentOnlyActualAdmission;
    Check30((equipment is not null)==(exact&&declaredNat),"RLT-only separate engineering equipment receipt");
    if(equipment is not null){
        Check30(!equipment.StatutoryAdmission&&!equipment.CompleteBuildingSettlement&&equipment.States.Count==2&&equipment.States.All(x=>!x.Indicators.IsComplete&&x.CoolingAllocation.UnallocatedKilowattHours>0)&&run20.H5050FinalEnergy is null,"RLT-only no building publication; uncovered cooling retained");
        var alt=new At2025EawCalculationOrchestrator().Calculate(req20 with{ClimateBasis=ClimateBasis.Site});
        Check30(JsonSerializer.Serialize(alt.ApEquivalentH5050Settlement?.EquipmentOnlyActualAdmission)==JsonSerializer.Serialize(equipment),"RLT-only SK entrypoint parity");
        var explicitRun=new At2025EawCalculationOrchestrator().Calculate(H5050InstalledAirServiceSelection.FromAuthoredRequest(req20,"Explicit comparison negative test"));
        Check30(explicitRun.ApEquivalentH5050Settlement?.EquipmentOnlyActualAdmission is null,"RLT-only explicit comparison not admitted");
        var changed=req20.CoolingDefinitions.Single();
        changed=changed with{RltPumpCircuit=changed.RltPumpCircuit! with{ConsumerHeatExchanger=H5058PumpComponent.CentralAirCooler}};
        var changedRun=new At2025EawCalculationOrchestrator().Calculate(req20 with{CoolingDefinitions=new[]{changed}});
        Check30(changedRun.ApEquivalentH5050Settlement?.EquipmentOnlyActualAdmission is null,"RLT-only changed pump not admitted");
        File.WriteAllText(Path.Combine(output,"41-equipment-only-actual-admission.json"),JsonSerializer.Serialize(equipment,new JsonSerializerOptions{WriteIndented=true}));
    }
 }
 if(declaredNat && id is 41 or 42){
  foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site}){
   var trace=new At2025EawCalculationOrchestrator().Calculate(req20 with {ClimateBasis=basis,EnableApEquivalentRltCoolingComparison=true,Policies=req20.Policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours}});
   Check(trace.ApEquivalentRltCoolingComparison is {State:"COMPARATIVE_ONLY",Rlt:not null,Cooling:not null},"H34 independent RLT/cooling component trace "+id+" "+basis);
   File.WriteAllText(Path.Combine(output,$"{id}-{basis}-component-trace.json"),JsonSerializer.Serialize(trace.ApEquivalentRltCoolingComparison,new JsonSerializerOptions{WriteIndented=true}));
  }
 }
 var receipt20=run20.ApEquivalentH5050Settlement??throw new Exception("Missing automatic settlement");
 var inventory=run20.SixStateProduction;
 if(inventory.States.Count!=6 || inventory.AllSixSourceClosed || inventory.States.Any(x=>x.PublishedEnergy is null&&x.Holds.Count==0))throw new Exception("H39 invalid NWG six-state inventory");
 File.WriteAllText(Path.Combine(output,$"{id}-h39-inventory.json"),JsonSerializer.Serialize(inventory,new JsonSerializerOptions{WriteIndented=true}));
 var td=receipt20.NwgReferenceDemandStates??throw new Exception("Missing independent thermal authority");
 Check27(td.Count==4 && receipt20.NwgReferenceDemandHolds is null && td.All(t=>t.IsNwgResidentialAnalogue&&!t.GainStateSourceResolved && t.RawHeatingDemand.ToArray().All(double.IsFinite)),"four independent building-only reference states "+id);
 var rkRef=td.Single(t=>t.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate);var skRef=td.Single(t=>t.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate);
 var rkZul=td.Single(t=>t.Scenario==H5050ScenarioKind.AllowableReferenceClimate);var skZul=td.Single(t=>t.Scenario==H5050ScenarioKind.AllowableSiteClimate);
 var design=receipt20.NwgUnifiedAllowable!;var annual=design.AnnualReferenceRequirement!;var corrected=design.HeightCorrectedRequirement!;
 bool Near(double a,double b,double tol=1e-8)=>Math.Abs(a-b)<=tol;
 Check27(rkRef.TransmissionConductanceHeatingWattsPerKelvin==skRef.TransmissionConductanceHeatingWattsPerKelvin && rkRef.VentilationConductanceHeatingWattsPerKelvin==skRef.VentilationConductanceHeatingWattsPerKelvin && !rkRef.RawHeatingDemand.ToArray().SequenceEqual(skRef.RawHeatingDemand.ToArray()),"fixed Ref envelope independent climate vectors "+id);
 Check27(Near(rkZul.TransmissionConductanceHeatingWattsPerKelvin,design.ReferenceClimate!.AllowableLt)&&Near(skZul.TransmissionConductanceHeatingWattsPerKelvin,design.SiteClimate!.AllowableLt)&&Near(rkZul.RawHeatingDemandKilowattHoursPerSquareMetreYear,corrected.AllowableHwb,.01),"fixed RK Zul envelope converges to declared benchmark "+id);
 Check27(Near(corrected.HeightFactor,project.Building.ConditionedGrossVolumeCubicMetres/project.Building.ConditionedGrossFloorAreaSquareMetres/3)&&Near(corrected.CorrectedCoolingLimit,annual.AnnualCoolingLimit*corrected.HeightFactor)&&Near(corrected.CorrectedLightingComponent,annual.LightingBenchmarkComponent*corrected.HeightFactor)&&Near(corrected.CorrectedOperationalElectricity,annual.OperationalElectricity*corrected.HeightFactor)&&Near(corrected.AnnualAllowableEeb,corrected.HeatingIncludingHeatingFan+corrected.CorrectedCoolingLimit+corrected.CorrectedLightingComponent+corrected.CorrectedOperationalElectricity)&&!corrected.StatutoryAdmission,"separate annual height corrected Eq4 and no statutory promotion "+id);
 Check27(td.All(t=>Near(t.RawHeatingDemandKilowattHoursPerSquareMetreYear,t.RawHeatingDemand.AnnualSum/project.Building.ConditionedGrossFloorAreaSquareMetres)&&Near(t.H5050ReferenceHeatingDemandKilowattHoursPerSquareMetreYear,t.RawHeatingDemandKilowattHoursPerSquareMetreYear*t.ComputedReferenceHeightFactor)),"raw and normalized values retained separately "+id);
 Check27(td.All(t=>receipt20.States.Single(s=>s.Scenario==t.Scenario).ComparativeLedgerIndicators is not {} q || ReferenceEquals(q.BuildingDemandState,t)),"same reference demand attached to existing H5050 comparison result "+id);
 var independent=design.IndependentReferenceHeating??throw new Exception("Missing independent HEBmax plant");
 var hrk=independent.ReferenceClimate;var hsk=independent.SiteClimate;
 Check28(!independent.StatutoryAdmission&&!hrk.StatutoryAdmission&&!hsk.StatutoryAdmission&&!hrk.Scenario.IsComplete&&!hsk.Scenario.IsComplete,"separate non-certifying heating requirement "+id);
 Check28(hrk.Definition==hsk.Definition&&hrk.AllowableLt==hsk.AllowableLt&&hrk.ReferenceLv==hsk.ReferenceLv&&hrk.CombinedPowerKw==hsk.CombinedPowerKw,"fixed RK reference heating equipment in SK "+id);
 Check28(!ReferenceEquals(hrk.Heating,hsk.Heating)&&!ReferenceEquals(hrk.Demand,hsk.Demand)&&!hrk.Scenario.HeatingEnergyDemand.ToArray().SequenceEqual(hsk.Scenario.HeatingEnergyDemand.ToArray()),"independent monthly RK/SK heat vectors "+id);
 Check28(Near(hrk.AllowableLt,rkZul.TransmissionConductanceHeatingWattsPerKelvin)&&Near(hsk.AllowableLt,skZul.TransmissionConductanceHeatingWattsPerKelvin),"reference heating envelope identical to independent Zul design "+id);
 Check28(new[]{hrk,hsk}.All(q=>q.NwgAir is null && q.CarrierLedger.Flows.All(f=>f.Use is not (H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling or H5050EnergyUse.Humidification))),"no inherited installed process air or cooling ownership "+id);
 Check28(Near(annual.HeatingIncludingHeatingFan,hrk.Scenario.HeatingEnergyDemand.AnnualSum/hrk.Scenario.GrossFloorAreaSquareMetres)&&Near(corrected.HeatingIncludingHeatingFan,annual.HeatingIncludingHeatingFan),"annual requirements consume independently calculated heating "+id);
 Check28(new[]{hrk,hsk}.All(q=>Enumerable.Range(0,12).All(m=>Near(q.Scenario.FinalEnergyDemand[m],q.CarrierLedger.Flows.Sum(f=>f.EnergyKilowattHours[m]),1e-6))),"independent reference heating carrier closure "+id);


 if(declaredNat){
    Check29(receipt20.States.Where(st=>st.Scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate).All(st=>st.ComparativeHeating!.Zones.Single().HeatingDistribution!.Months.All(m=>m.NormalOutdoorTemperatureCelsius==-13.4)),"declared NAT passed to independent SK heating "+id);
    Check29(receipt20.States.Where(st=>st.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.ReferenceVentilationReferenceClimate).All(st=>st.ComparativeHeating!.Zones.Single().HeatingDistribution!.Months.All(m=>m.NormalOutdoorTemperatureCelsius==declaredClimate.ReferenceMonthlyAt2025!.NormalOutdoorTemperatureCelsius)),"RK NAT not overridden "+id);
 }
 var requirementAdmission=receipt20.AnnualRequirementAdmission;
 Check29((requirementAdmission is not null)==(major&&exact),"ordinary core annual admission matches qualified scope "+id);
 Check29(run20.H5050FinalEnergy is null || run20.H5050FinalEnergy.NwgAnnualRequirementValidatedProduction==requirementAdmission,"same annual admission in core result when available "+id);
 if(requirementAdmission is not null){
    Check29(!requirementAdmission.StatutoryAdmission && requirementAdmission.RequirementBasis==H5050ScenarioKind.AllowableReferenceClimate && Near(requirementAdmission.AnnualAllowableEeb,corrected.AnnualAllowableEeb)&&Near(requirementAdmission.AllowableHwb,corrected.AllowableHwb)&&Near(requirementAdmission.AchievedHwb,rkZul.RawHeatingDemandKilowattHoursPerSquareMetreYear)&&Near(requirementAdmission.HeatingIncludingHeatingFan,annual.HeatingIncludingHeatingFan),"annual-only independent values and provenance "+id);
    Check29(requirementAdmission.StrictSourceHolds.Contains("H5050_REF_ZUL_ENERGY_STATES_OPEN")&&requirementAdmission.StrictSourceHolds.Contains("H5050_STRICT_SOURCE_CLOSURE_OPEN")&&run20.H5050FinalEnergy?.Requirements.Count is null or 0,"no compliance, no monthly Zul promotion "+id);
 }
 Check(run20.Exception is null && !receipt20.StatutoryAdmission && !receipt20.CompleteSixStateSettlement,"ordinary core Calculate retains no statutory admission");
 foreach(var st in receipt20.States){
  bool actual=st.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;
  Check((st.CertificateThermalState is not null)==actual,"certificate thermal authority only on independent Actual state "+st.Scenario);
  if(!actual)continue;
  var calendar=st.ComparativeHeating?.Zones.Single().HeatingPeriod??throw new Exception("Missing H5056 calendar");
  var processAir=id is 37 or 41 or 42;
  Check(processAir ? calendar.ExecutableHeatingPeriodClosed && calendar.MappingState!=H5056ActualReferenceMethod.PeriodMapping && calendar.Months.All(m=>m.HeatingFraction>=0 && m.HeatingFraction<=1) : calendar.MappingState==H5056ActualReferenceMethod.PeriodMapping && !calendar.HeatingFractionSourceClosed && calendar.Months.All(m=>m.HeatingFraction==(m.HeatingDays>0?1d:0d)),"H31: independent process calendar or qualified REF7 nonprocess calendar "+st.Scenario);
  var c=st.CertificateThermalState!; var indicator=st.ComparativeLedgerIndicators??st.SettledEquipmentIndicators??throw new Exception("Missing indicator: "+string.Join(";",st.Blockers)+" "+st.IndicatorHold);
  var report=st.ActualServiceReport??throw new Exception("Missing native service report");
  var scoped=report.Where(r=>r.Name!="technical_only_cooling_period_fan").ToArray();
  for(int m=0;m<12;m++){
   bool Close(double a,double b)=>Math.Abs(a-b)<1e-6;
   if(!Close(report.Sum(r=>r.Energy[m]),st.Ledger!.Flows.Sum(r=>r.EnergyKilowattHours[m])) ||
      !Close(scoped.Where(r=>r.Name!="humidification").Sum(r=>r.Energy[m]),indicator.FinalEnergyDemand[m]) ||
      !Close(scoped.Sum(r=>r.Converted.PrimaryTotal[m]),indicator.PrimaryEnergyDemand[m]) ||
      !Close(scoped.Sum(r=>r.Converted.PrimaryNonRenewable[m]),indicator.PrimaryEnergyNonRenewable[m]) ||
      !Close(scoped.Sum(r=>r.Converted.PrimaryRenewable[m]),indicator.PrimaryEnergyRenewable[m]) ||
      !Close(scoped.Sum(r=>r.Converted.CarbonDioxideEquivalentKilograms[m]),indicator.CarbonDioxideEquivalentKilograms[m]) ||
      !Close(report.Where(r=>r.Name=="technical_only_cooling_period_fan").Sum(r=>r.Energy[m]),cooled?0:st.CoolingFan![m]))
      throw new Exception("Monthly service ownership closure failed "+st.Scenario+" month "+(m+1));
  }
  Check(true,"12 monthly native service projections conserve physical imports and all certificate indicators "+st.Scenario);
  Check(cooled ? !st.Ledger!.Flows.Any(f=>f.UncooledNwgFanOutsideCertificateScope) : !st.Ledger!.Flows.Any(f=>f.Use==H5050EnergyUse.Cooling),"physical cooling authority preserved "+st.Scenario);
  if(st.Ledger!.Flows.Any(f=>f.UncooledNwgFanOutsideCertificateScope)){
    var input=new H5050ScenarioInput(st.Scenario,st.Ledger,indicator.HeatingEnergyDemand,indicator.CoolingEnergyDemand,indicator.LightingEnergyDemand,indicator.HouseholdOrOperationalElectricity,indicator.GrossFloorAreaSquareMetres,true,"negative admission test",c);
    bool held=false;try{_=new H5050ScenarioCalculator().Calculate(input);}catch(InvalidOperationException){held=true;}
    Check(held,"source-closed admission rejects comparative uncooled scope "+st.Scenario);
  }
  Check(c.Scenario==st.Scenario && !c.GainStateSourceResolved && indicator.BuildingDemandState==c && !indicator.IsComplete,"certificate state typed binding without source/admission promotion "+st.Scenario);
  Check(st.CertificateHeatingBoundary is {Count:12} && c.RawHeatingDemand.ToArray().SequenceEqual(st.CertificateHeatingBoundary.Select(x=>x.UsefulHeatingKwh)),"12 monthly building-only values "+st.Scenario);
  Check(c.RawHeatingDemand.AnnualSum>st.UsefulHeatingDemand!.AnnualSum && c.RawHeatingDemand.ToArray().Zip(st.UsefulHeatingDemand.ToArray(),(a,b)=>a>=b-1e-8).All(x=>x),"equipment recovery not reported as building-only HWB "+st.Scenario);
  Check(cooled?c.RawCoolingDemand.ToArray().SequenceEqual(st.UsefulCoolingDemand!.ToArray()):c.RawCoolingDemand.AnnualSum>0 && st.UsefulCoolingDemand!.AnnualSum==0 && !st.Ledger!.Flows.Any(x=>x.Use==H5050EnergyUse.Cooling),"thermal KB potential never creates an active cooling service "+st.Scenario);
 }
 foreach(var state in receipt20.States.Where(x=>x.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate))){
  var h=state.ComparativeHeating?.Zones.Single()??throw new Exception("No heating ledger "+state.Scenario);
  Check(h.AuxiliaryEnergy?.Source.Contains("B7H validation-only shared-pump",StringComparison.Ordinal)==true && !h.ValidationCaseNumericallyAccepted && !h.CompleteHeatingEnergyDemandCalculated,"B7H executed "+state.Scenario);
  Check(h.AuxiliaryEnergy!.DhwHeatExchangerAuxiliary.AnnualSum==0 && h.FinalBalance!.DhwHeatExchangerAuxiliaryRecoveryKilowattHours.AnnualSum==0,"no duplicate exchanger pump or recovery "+state.Scenario);
  var air=h.AirHeating!; var indicator=state.ComparativeLedgerIndicators??state.SettledEquipmentIndicators??throw new Exception("No settled ledger");
  for(int m=0;m<12;m++){
   bool Close(double a,double b)=>Math.Abs(a-b)<1e-7;
   var expectedHeat=state.HeatingConditioning![m];
   if(id is 37 or 41 or 42 && state.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate && expectedHeat>0)
   {
    var hm=h.HeatingPeriod!.Months[m];
    expectedHeat=H5057EquationKernel.SiteCharacteristicCandidate(m,20,hm.MonthlyMeanOutdoorTemperatureCelsius,hm.CalendarDays,expectedHeat,0,0).SiteHeatingEnergy!.Value;
   }
   if(!Close(air.UsefulAirHeating[m],expectedHeat) || !Close(air.AirHeatingCorrection[m],state.HeatingCorrection![m]) ||
      !Close(air.IndirectSupply[m],air.UsefulAirHeating[m]+air.EmissionLoss[m]+air.DistributionLoss[m]+air.TransferLoss[m]) ||
      !Close(h.Ledger.AirHeatingLosses[m],air.TotalLoss[m]) || !Close(h.Ledger.AirHeatingIndirectSupply[m],air.IndirectSupply[m]) ||
      !Close(indicator.HeatingEnergyDemand[m],h.HeatingEnergyDemandKilowattHours[m]+state.HeatingFan![m]) ||
      !Close(state.Ledger!.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Sum(x=>x.EnergyKilowattHours[m]),state.HeatingFan![m]+state.CoolingFan![m]) ||
      !Close(h.HeatingGeneration!.Months[m].RequiredCombinedKilowattHours,h.HeatingGeneration.Months[m].RequiredHeatingKilowattHours+h.HeatingGeneration.Months[m].RequiredDhwKilowattHours))
        throw new Exception("Monthly coupled heat/fan ownership failed "+state.Scenario+" month "+(m+1));
  }
  Check(true,"12 monthly heat, HEB, fan and generator ownership checks "+state.Scenario);
 }
 File.WriteAllText(Path.Combine(output,$"{id}-coupled-receipt.json"),JsonSerializer.Serialize(receipt20,new JsonSerializerOptions{WriteIndented=true}));
 var data=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(data);
 var result=(data.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
 if(result?.SixStateProduction is not {} ghInventory||ghInventory.States.Count!=6||ghInventory.AllSixSourceClosed||!ghInventory.States.Select(x=>x.Status).SequenceEqual(inventory.States.Select(x=>x.Status)))throw new Exception("REF12H39 GH independent state receipt mismatch "+id);
 var states=result?.Scenarios.Select(s=>new{Scenario=s.CoreScenario.ToString(),s.IsComplete,s.AutomaticCompliance,s.ExecutionProfileId,Area=s.GrossFloorAreaSquareMetres,EEB=s.Metrics.TryGetValue("EEB",out var ee)?(double?)ee.Values.Sum()/s.GrossFloorAreaSquareMetres:null,Metrics=s.Metrics,Ledger=s.CarrierLedger}).ToArray();
 File.WriteAllText(Path.Combine(output,$"{id}-definitions.json"),JsonSerializer.Serialize(new{Ventilation=v,Heating=f.HeatingDhw,Rlt=f.Rlt,Cooling=f.Cooling,Lighting=lighting},new JsonSerializerOptions{WriteIndented=true}));
 if(result is null || result.Status!="Partial" || result.SourceClosure.IsClosed || result.IsComplete ||
    states is null || states.Length!=(id==41?0:6) || result.Scenarios.Any(st=>st.IsComplete||st.AutomaticCompliance||st.RequirementChecks.Count!=0))
     throw new Exception("Unexpected comparative publication or false statutory admission");
 Check30(JsonSerializer.Serialize(result!.EquipmentOnlyActualAdmission)==JsonSerializer.Serialize(receipt20.EquipmentOnlyActualAdmission),"GH separate equipment receipt mirrors core "+id);
 Check30(JsonSerializer.Serialize(result!.ActualPairValidatedProduction)==JsonSerializer.Serialize(pair30),"GH receipt matches core "+id);
 Check29(result!.NwgIndependentComparison is {} bound29 && JsonSerializer.Serialize(bound29.AnnualRequirementAdmission)==JsonSerializer.Serialize(requirementAdmission),"GH annual receipt mirrors core even with held Actual "+id);
 Check13c(JsonSerializer.Serialize(ghInventory.RkRequirement)==JsonSerializer.Serialize(inventory.RkRequirement),"REF13C GH common requirement equals core "+id);
 Check13c(requirementAdmission is null ? ghInventory.RkRequirement is null : ghInventory.RkRequirement is {Basis:H5050ScenarioKind.AllowableReferenceClimate,NormativeLimitAvailable:false,FgeeApplicable:false,AllowablePeb:null} rq && Near(rq.AllowableHwb,requirementAdmission.AllowableHwb)&&rq.AllowableEeb is double eeReq&&Near(eeReq,requirementAdmission.AnnualAllowableEeb),"REF13C only admitted annual RK NWG requirement; no synthetic PEB "+id);
 if(major&&exact)File.WriteAllText(Path.Combine(output,$"{id}-annual-requirement-admission.json"),JsonSerializer.Serialize(requirementAdmission,new JsonSerializerOptions{WriteIndented=true}));
 if(id!=41){
  Check27(result!.NwgIndependentComparison is {ReferenceDemandStates.Count:4,HeightCorrectedRequirement.StatutoryAdmission:false},"GH typed reference authority "+id);
  Check28(result!.NwgIndependentComparison is {ReferenceHeatingDesign:not null,ReferenceHeatingRkSpecific:not null,ReferenceHeatingSkSpecific:not null} data28 && Near(data28.ReferenceHeatingDesign.CombinedPowerKw,hrk.CombinedPowerKw)&&Near(data28.ReferenceHeatingRkSpecific.Value,annual.HeatingIncludingHeatingFan)&&Near(data28.ReferenceHeatingSkSpecific.Value,hsk.Scenario.HeatingEnergyDemand.AnnualSum/hsk.Scenario.GrossFloorAreaSquareMetres),"GH publishes independent reference heating evidence "+id);

  Check27(td.All(t=>result.Scenarios.Single(s=>s.CoreScenario==t.Scenario).Metrics["HWB"].Values.SequenceEqual(t.RawHeatingDemand.ToArray())),"GH raw reference state binding "+id);
  Check27(new[]{rkRef,skRef}.All(t=>result.Scenarios.Single(s=>s.CoreScenario==t.Scenario).Metrics["HWBRefNormalized"].Values.SequenceEqual(t.RawHeatingDemand.ToArray().Select(v=>v*t.ComputedReferenceHeightFactor))),"GH distinct normalized reference metric "+id);
 }
 foreach(var st in receipt20.States.Where(x=>x.CertificateThermalState is not null && x.ComparativeLedgerIndicators is not null)){
  var mapped=result!.Scenarios.Single(x=>x.CoreScenario==st.Scenario);
  Check(mapped.Metrics["HWB"].Values.SequenceEqual(st.CertificateThermalState!.RawHeatingDemand.ToArray()) && mapped.Metrics["KB"].Values.SequenceEqual(st.CertificateThermalState.RawCoolingDemand.ToArray()),"ordinary GH Calculate reports certificate thermal values "+st.Scenario);
 }
 if(id==43){
  var eq=new EawCoolingPhysicalEquipment(200){AbsorptionHeatCarrier=H5050EnergyCarrier.DistrictHeatChp};
  Check(JsonSerializer.Deserialize<EawCoolingPhysicalEquipment>(JsonSerializer.Serialize(eq))==eq,"physical carrier JSON round trip");
  void Reject(Action a,string name){try{a();}catch(ArgumentException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("invalid carrier accepted");}
  Reject(()=>new EawCoolingPhysicalEquipment(200){AbsorptionHeatCarrier=H5050EnergyCarrier.DistrictCoolingUnrated}.Validate(),"purchased cooling rejected as absorption heat source");
  Reject(()=>eq.Apply(f.Cooling.Single() with{SystemKind=H5058CoolingSystemKind.AirCooledRoomCompression}),"absorption override on compressor rejected");
  Reject(()=>eq.Apply(f.Cooling.Single() with{AnnexBSharedHeatGeneratorId="SHARED"}),"shared owner cannot be silently reclassified");
  cd.AbsorptionHeatCarrier=eq.AbsorptionHeatCarrier;cd.AbsorptionDirectElectricEfficiency=eq.AbsorptionDirectElectricEfficiency;Edit("SaveBuildingCooling",cd);var alternate=Solve();var ac=alternate.Systems!.ZoneManagerFinalDefinitions!.Cooling.Single();
  Check(ac.FinalEnergyCarrier==H5050EnergyCarrier.DistrictHeatChp && ac.StaticPumpCircuit==f.Cooling.Single().StaticPumpCircuit && ac.AnnexBSharedHeatGeneratorId is null,"declared external heat carrier reaches frozen definition without changing pump or owner");
  Check(alternate.ValueFingerprint!=plan.ValueFingerprint,"carrier invalidates configuration fingerprint");
  var ad=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model with{CoolingDefinitions=new[]{ac}})).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(ad);
  var ar=(ad.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
  File.WriteAllText(Path.Combine(output,"43-alternate-carrier.json"),JsonSerializer.Serialize(ar?.Scenarios.Select(st=>new{Scenario=st.CoreScenario.ToString(),st.Metrics,Ledger=st.CarrierLedger,st.IsComplete,st.AutomaticCompliance}),new JsonSerializerOptions{WriteIndented=true}));
  Check(ar is not null && ar.Scenarios.Count==6 && ar.Scenarios.All(st=>!st.IsComplete&&!st.AutomaticCompliance),"independent alternative carrier reaches six comparative scenarios only");
  foreach(var st in ar!.Scenarios){var original=result!.Scenarios.Single(x=>x.CoreScenario==st.CoreScenario);var oldHeat=original.CarrierLedger.Where(x=>x.Use==H5050EnergyUse.Cooling&&x.Carrier==H5050EnergyCarrier.DistrictHeatRenewable).Sum(x=>x.Annual);var newHeat=st.CarrierLedger.Where(x=>x.Use==H5050EnergyUse.Cooling&&x.Carrier==H5050EnergyCarrier.DistrictHeatChp).Sum(x=>x.Annual);Check(oldHeat>0&&Math.Abs(oldHeat-newHeat)<1e-6&&Math.Abs(original.Metrics["EEB"].Values.Sum()-st.Metrics["EEB"].Values.Sum())<1e-6,"unchanged cooling heat and EEB with explicitly changed carrier "+st.CoreScenario);}
  Reject(()=>new EawCoolingPhysicalEquipment(200){AbsorptionHeatCarrier=H5050EnergyCarrier.Electricity}.Validate(),"undeclared electrical heater rejected");
  Reject(()=>new EawCoolingPhysicalEquipment(200){AbsorptionHeatCarrier=H5050EnergyCarrier.Electricity,AbsorptionDirectElectricEfficiency=.9}.Validate(),"unsupported nonunit heater efficiency rejected");
  var direct = eq with {AbsorptionHeatCarrier=H5050EnergyCarrier.Electricity,AbsorptionDirectElectricEfficiency=1.0};
  Check(JsonSerializer.Deserialize<EawCoolingPhysicalEquipment>(JsonSerializer.Serialize(direct))==direct,"direct electric 100% physical source persists");
  Reject(()=>direct.Apply(f.Cooling.Single() with{AnnexBSharedHeatGeneratorId="SHARED"}),"direct electric cannot silently replace shared heat source");
  cd.AbsorptionHeatCarrier=direct.AbsorptionHeatCarrier;cd.AbsorptionDirectElectricEfficiency=direct.AbsorptionDirectElectricEfficiency;Edit("SaveBuildingCooling",cd);var electricPlan=Solve();var ec=electricPlan.Systems!.ZoneManagerFinalDefinitions!.Cooling.Single();
  Check(ec.FinalEnergyCarrier==H5050EnergyCarrier.Electricity && ec.SystemKind==f.Cooling.Single().SystemKind && ec.StaticPumpCircuit==f.Cooling.Single().StaticPumpCircuit && ec.AnnexBSharedHeatGeneratorId is null,"direct electric source only, absorption topology unchanged");
  Check(electricPlan.ValueFingerprint!=plan.ValueFingerprint,"electric source invalidates fingerprint");
  var electricRequest=req20 with {CoolingDefinitions=new[]{ec}};
  var electricRun=new At2025EawCalculationOrchestrator().Calculate(electricRequest);
  var electricReceipt=electricRun.ApEquivalentH5050Settlement??throw new Exception("electric heat source settlement unavailable");
  var admitted=electricRun.H5050FinalEnergy?.ActualPairValidatedProduction;
  Check26((admitted is not null)==exact,"only the previously verified physical topology receives a scoped operator receipt");
  if(exact){
    Check26(admitted!.ExecutedStates.SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),"exactly two Actual states admitted");
    Check26(admitted.StrictSourceHolds.Contains("H5050_REF_ZUL_ENERGY_STATES_OPEN") && admitted.StrictSourceHolds.Contains("H5050_STRICT_SOURCE_CLOSURE_OPEN"),"strict and Ref/Zul holds preserved");
    Check26(electricRun.H5050FinalEnergy is {SourceSurfaceClosed:false,H5050_2NumericallyAccepted:false,ValidatedProduction:null,BatchValidatedProduction:null,Requirements.Count:0},"no statutory or batch promotion");
    var pairSite=new At2025EawCalculationOrchestrator().Calculate(electricRequest with {ClimateBasis=ClimateBasis.Site});
    Check29(JsonSerializer.Serialize(pairSite.ApEquivalentH5050Settlement?.AnnualRequirementAdmission)==JsonSerializer.Serialize(electricReceipt.AnnualRequirementAdmission),"annual receipt independent of starting climate");
    Check26(pairSite.H5050FinalEnergy?.ActualPairValidatedProduction is {} siteReceipt && siteReceipt.ExecutedStates.SequenceEqual(admitted.ExecutedStates),"independent SK entrypoint gives same admission");
    Check26(pairSite.H5050FinalEnergy!.Scenarios.All(st=>st.FinalEnergyDemand.ToArray().SequenceEqual(electricRun.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==st.Scenario).FinalEnergyDemand.ToArray())),"SK entrypoint preserves all six calculated energy vectors");
    var explicitComparison=new At2025EawCalculationOrchestrator().Calculate(H5050InstalledAirServiceSelection.FromAuthoredRequest(electricRequest,"Explicit comparison test"));
    Check29(explicitComparison.ApEquivalentH5050Settlement?.AnnualRequirementAdmission is null,"explicit comparator not admitted");
    Check26(explicitComparison.H5050FinalEnergy?.ActualPairValidatedProduction is null,"explicit comparative request is not admitted");
    var changed= electricRequest.HeatingDhwDefinitions.Single() with {HeatingEmissionAuthoring=electricRequest.HeatingDhwDefinitions.Single().HeatingEmissionAuthoring! with {RoomControlType=H5056RoomControlType.NoControl}};
    var otherControl=new At2025EawCalculationOrchestrator().Calculate(electricRequest with {HeatingDhwDefinitions=new[]{changed}});
    Check29(otherControl.ApEquivalentH5050Settlement?.AnnualRequirementAdmission is null,"changed heating control not admitted");
    Check26(otherControl.H5050FinalEnergy?.ActualPairValidatedProduction is null,"changed heating control not admitted");
    var changedCooling=ec with {StaticPumpCircuit=ec.StaticPumpCircuit! with {DeclaredNominalElectricalPowerKilowatts=1}};
    var otherPump=new At2025EawCalculationOrchestrator().Calculate(electricRequest with {CoolingDefinitions=new[]{changedCooling}});
    Check26(otherPump.H5050FinalEnergy?.ActualPairValidatedProduction is null,"unqualified pump input not admitted");
    var zul=electricReceipt.NwgUnifiedAllowable??throw new Exception("missing independent Zul evidence");
    var rk=zul.ReferenceClimate!;var sk=zul.SiteClimate!;
    Check26(rk is not null && sk is not null && !ReferenceEquals(rk.Demand,sk.Demand) && !ReferenceEquals(rk.Heating,sk.Heating) && rk.Definition==sk.Definition && rk.CombinedPowerKw==sk.CombinedPowerKw && rk.AllowableLt==sk.AllowableLt,"Zul SK independently executed with fixed RK design");
    Check26(zul.AnnualReferenceRequirement is {StatutoryAdmission:false} && !zul.StatutoryAdmission,"Eq84 remains independent nonstatutory annual arithmetic");
    Check26(electricReceipt.States.Where(st=>st.Scenario is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)).All(st=>st.IndependentPlantSource is not null && !st.StatutoryAdmission && !st.CompleteBuildingSettlement),"Ref/Zul retain independent comparative provenance");
    File.WriteAllText(Path.Combine(output,"43-actual-pair-admission.json"),JsonSerializer.Serialize(admitted,new JsonSerializerOptions{WriteIndented=true}));
  }
  File.WriteAllText(Path.Combine(output,"43-direct-electric-receipt.json"),JsonSerializer.Serialize(electricReceipt,new JsonSerializerOptions{WriteIndented=true}));
  var ed=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model with{CoolingDefinitions=new[]{ec}})).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(ed);
  var er=(ed.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
  Check29((electricReceipt.AnnualRequirementAdmission is not null)==(major&&exact)&&JsonSerializer.Serialize(er?.NwgIndependentComparison?.AnnualRequirementAdmission)==JsonSerializer.Serialize(electricReceipt.AnnualRequirementAdmission),"annual admission invariant under independent absorption carrier choice; GH binding");
  Check26((er?.ActualPairValidatedProduction is not null)==exact,"GH worker exposes scoped admission without changing status");
  var refData=er?.NwgIndependentComparison;
  Check26(refData is {StatutoryAdmission:false,States.Count:4} && refData.States.All(st=>st.ComparativeEnergyCalculated && st.PlantSource is not null),"GH worker preserves independent Ref/Zul provenance, not admitted by Actual receipt");
  Check26(refData!.ReferenceClimateDesign is not null && refData.ReferenceClimateDesign==refData.SiteClimateDesign && refData.AnnualReferenceRequirement is {StatutoryAdmission:false},"GH exposes fixed independent design and separate annual RK requirement without posting");
  File.WriteAllText(Path.Combine(output,"43-independent-ref-zul-binding.json"),JsonSerializer.Serialize(refData,new JsonSerializerOptions{WriteIndented=true}));
  Check(er is not null && er.Scenarios.Count==6 && er.Scenarios.All(st=>!st.IsComplete&&!st.AutomaticCompliance),"direct electric source six comparative states only");
  foreach(var st in er!.Scenarios){var original=result!.Scenarios.Single(x=>x.CoreScenario==st.CoreScenario);
   for(int m=0;m<12;m++){
    var heat=original.CarrierLedger.Where(x=>x.Use==H5050EnergyUse.Cooling&&x.Carrier==H5050EnergyCarrier.DistrictHeatRenewable).Sum(x=>x.Values[m]);
    if(Math.Abs(st.Metrics["EEB"].Values[m]-original.Metrics["EEB"].Values[m])>1e-6 || Math.Abs(st.Metrics["KEB"].Values[m]-original.Metrics["KEB"].Values[m])>1e-6 ||
       Math.Abs(st.Metrics["PEB"].Values[m]-original.Metrics["PEB"].Values[m]-.16*heat)>1e-6 ||
       Math.Abs(st.Metrics["PEBnr"].Values[m]-original.Metrics["PEBnr"].Values[m]-.36*heat)>1e-6 ||
       Math.Abs(st.Metrics["PEBr"].Values[m]-original.Metrics["PEBr"].Values[m]+.20*heat)>1e-6 ||
       Math.Abs(st.Metrics["CO2eq"].Values[m]-original.Metrics["CO2eq"].Values[m]-.049*heat)>1e-6)
      throw new Exception("direct electric monthly conversion identity failed "+st.CoreScenario+" "+m);
   }
   Check(true,"12 month direct electric source conversion and energy invariance "+st.CoreScenario);
  }
  File.WriteAllText(Path.Combine(output,"43-direct-electric.json"),JsonSerializer.Serialize(er.Scenarios.Select(st=>new{Scenario=st.CoreScenario.ToString(),st.Metrics,Ledger=st.CarrierLedger,st.IsComplete,st.AutomaticCompliance}),new JsonSerializerOptions{WriteIndented=true}));
  cd.AbsorptionHeatCarrier=null;cd.AbsorptionDirectElectricEfficiency=null;Edit("SaveBuildingCooling",cd);Check(Solve().Systems!.ZoneManagerFinalDefinitions!.Cooling.Single().FinalEnergyCarrier==H5050EnergyCarrier.DistrictHeatRenewable,"reset restores original heat carrier");
 }
 var row=new{id,Status=result.Status,FullStates=states.Length,SourceClosed=result.SourceClosure.IsClosed,States=states,Diagnostics=result.Diagnostics.Select(d=>d.Message),RawOutput=data.Data.GetValueOrDefault(1)?.ToString()};rows.Add(row);complete+=states?.Length??0;
 Console.WriteLine($"REPLAY {id}: {result?.Status} {states?.Length??0} states");
 }catch(Exception e){rows.Add(new{id,Error=e.ToString()});Console.WriteLine($"FAIL {id}: {e}");}
 File.WriteAllText(Path.Combine(output,"physical-replay.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
}
Console.WriteLine($"REF12H25 physical checks {passed}; reported scenario count {complete}; see per-case diagnostics (not normative admission)");

Console.WriteLine($"H30 pair checks {pairChecks}");
if(pairChecks!=17+(exact&&declaredNat?32:0))throw new Exception("H30 pair coverage incomplete");
Console.WriteLine($"H26 admission checks {admissionChecks}");
Console.WriteLine($"H27 reference checks {referenceChecks}");
Console.WriteLine($"H28 reference heating checks {heatingChecks}");
Console.WriteLine($"H29 annual requirement checks {annualChecks}");
if(annualChecks!=(major&&exact?34:exact?22:19)+(declaredNat?12:0))throw new Exception("H29 annual scope coverage incomplete");
Console.WriteLine($"REF13C NWG requirement binding {ref13cChecks}/12");
if(ref13cChecks!=12)throw new Exception("REF13C NWG scope coverage incomplete");
if(heatingChecks!=47)throw new Exception("H28 independent heating coverage incomplete");
if(referenceChecks!=51)throw new Exception("H27 reference coverage incomplete");
if(admissionChecks!=(exact?21:10)||passed!=(historical?169:157)+122+12+13+(exact?12:0)+1+(declaredNat?4:0)||complete!=30||rows.Count!=6)throw new Exception("REF12H25 replay regression failed");

// Unmodified test oracle copied from ExecutionCensusValidation; no production dispatch by case.
static H5058CoolingDefinition MaterializeH5058Definition(int v,ZoneId z)=>v switch{1=>new(new[]{z},H5058CoolingSystemKind.AirCooledRoomCompression,"V1",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,RoomUnitKind:H5058RoomUnitKind.MultiSplit,PartLoadControlKind:H5058PartLoadControlKind.OnOffSingleZoneD,RoomFanKind:H5058RoomFanKind.ChilledWaterFanCoil6C,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,NominalCoolingCapacityKilowatts:200,BuildingUse:H5058BuildingUseKind.Office),2=>new(new[]{z},H5058CoolingSystemKind.WaterCooledCentralCompression,"V2",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R717,CompressorKind:H5058CompressorKind.Screw,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.ScrewSlideSingleStageV,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.RltOnly,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),3=>new(new[]{z},H5058CoolingSystemKind.RltPlusFanCoilCompression,"V3",FinalEnergyCarrier:H5050EnergyCarrier.Electricity,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,Refrigerant:H5058Refrigerant.R407C,CompressorKind:H5058CompressorKind.PistonScroll,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C40_45,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.PistonScrollMultistageII,HeatRejectionKind:H5058HeatRejectionKind.Dry,CoolingTopology:H5058CoolingTopology.CombinedRltAndStatic,AirDistributionKind:H5058AirDistributionKind.InsideConditionedInsulated,RltCoolingMedium:H5058RltCoolingMediumKind.ChilledWater6_12,RltHumidityRequirement:H5058HumidityRequirement.WithTolerance,RltDistributionLocation:H5058DistributionLocation.InsideBuilding,StaticCoolingSystem:H5058StaticCoolingSystemKind.ChilledWater6_12,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableDry,BuildingUse:H5058BuildingUseKind.Office,RltHeatRecoveryPresent:true,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CoolingCeilingOrConvector),RltPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler)),4=>new(new[]{z},H5058CoolingSystemKind.AbsorptionActivatedSlab,"V4",FinalEnergyCarrier:H5050EnergyCarrier.DistrictHeatRenewable,SourceInputsClosed:true,UseNormativeGenerationDefaults:true,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C27_33,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C14_8,PartLoadControlKind:H5058PartLoadControlKind.LibrAbsorptionVII,HeatRejectionKind:H5058HeatRejectionKind.EvaporativeClosed,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.ActivatedSlab18_20,NominalCoolingCapacityKilowatts:200,CoolingWaterOperation:H5058CoolingWaterOperationKind.VariableEvaporative,BuildingUse:H5058BuildingUseKind.Office,AbsorptionHeatingMediumInletTemperature:H5058HeatingMediumInletTemperature.C80,StaticPumpCircuit:new(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.None)),_=>throw new ArgumentOutOfRangeException()};
