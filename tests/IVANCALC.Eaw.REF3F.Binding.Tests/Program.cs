using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
using MonthlyBinding=IVANCALC.Eaw.Grasshopper.Runtime.Generation.MonthlyEquipmentBinding;
using NN=IVANCALC.Eaw.Normative.At2025.H5056_1;
using CrossMethod=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CrossMethodEquipmentProjection;
using ServiceTrace=IVANCALC.Eaw.Grasshopper.Runtime.Generation.GeneratorServiceTrace;
using Energy=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
using Coupler=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StorageCoupler;
using Export=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using IVANCALC.Eaw.Core.Primitives;
var n=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine($"PASS {++n}: {label}");}
void Reject(Action a,string label){try{a();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Not rejected: "+label);}
void Near(double a,double b,string label)=>Check(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))),label);
PhysicalGenerationPlant Plant(GeneratorArrangement a,params PhysicalGenerator[] units)=>new(units,a,GeneratorDispatchStrategy.CapacityBased,"Test");
var authoredGraph=new MultiEmitterAuthoring.Graph([new("H1","H1","Heating",35,25)],[new("RAD","S1","Heating","RADIATOR","H1",2000,75,65,20,1.3,.7,Hysteresis:1)]);
var authoredProjection=MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1")]);
var tank=new PhysicalStorageUnit("ST",StorageKind.HeatingBuffer,StorageService.Heating,500,1,.001163,0,20,10,90,40,55,3,30,30,"Test") {ChargingGeneratorIds=["B"],DischargeCircuitIds=["H1"],ChargeControl=StorageChargeControl.ExternalRequest};
// REF3E: persisted references are ID-only, and the same registry is reloaded after a physical edit.
var ref3eBoiler=new PhysicalGenerator("B",GeneratorTechnology.Boiler,GeneratorService.Heating|GeneratorService.Dhw,new(GeneratorPerformanceMethod.Constant,20,.9,null,GeneratorEnergyBoundary.FuelLowerHeatingValue,"Synthetic operating capacity"),null){HeatingCircuitIds=["H1"],DhwStorageId="D",InstalledBoilerSource=new("Gaseous","LowTemperature",2000,20,null,"Synthetic declared nameplate"){ExactFuelCarrierId="NaturalGas"}};
var ref3eTank=tank with {Kind=StorageKind.DhwCylinder,Services=StorageService.Dhw,DischargeCircuitIds=[],InitialCelsius=60,ChargeTargetCelsius=65};
ref3eTank=ref3eTank with {Id="D",ChargingGeneratorIds=["B"],Location="Conditioned",VolumeLitres=200};
var ref3eHeatingTank=tank with {ChargingGeneratorIds=["B"],Location="Conditioned",VolumeLitres=500};
var ref3eDef=new NN.H5056HeatingDhwDefinition(new("Z1"),NN.H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,"Synthetic cross-method") {
 NativeGeneratorIdentity=new("P","B",new("Z1"),NN.H5056GeneratorKind.Boiler,NN.H5056EnergyCarrier.NaturalGas,true,true,"ZONE_MANAGER: explicit test identity"),
 GeneratorClassification=new(NN.H5056GeneratorKind.Boiler,NN.H5056EnergyCarrier.NaturalGas,"gas-lt",null,12){IndependentProductionGenerator=true,Section18BoilerFamily=NN.H5056Section18BoilerFamily.LowTemperature,ConstructionYear=1998},
 DhwTopology=new(NN.H5056DhwLossCatalog.Resolve(NN.H5056HeatingDhwPreset.EfhPelletLowTemperature70_55) with {StorageVolumeLitres=100,SystemUnitCount=1,StorageType=NN.H5056DhwStorageType.IndirectPost1994},NN.H5056DhwGeneratorConnection.SharedHeatingGenerator,"B","Explicit DHW test"),
 StorageTopology=[new(NN.H5056StorageServiceRole.DomesticHotWater,"indirect",100,"Unconditioned","Fixture"){PhysicalStorageId="D"}]};
// The building geometry and usage fixture is unchanged. Only the equipment is synthetic.
var root=Path.GetFullPath(args[0]);
var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-3.json")));
var repo=new At2025ClimateDataRepository();
if(!project.Location.CadastralCommunityNumber.HasValue){var loc=repo.FindLocationsByName(project.Location.Municipality).Single(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres&&project.Location.ElevationMetres<=x.ElevationMaximumMetres);project=project with {Location=project.Location with {CadastralCommunityNumber=loc.CadastralCommunityNumber}};}
var def=ref3eDef with {Overrides=new(HeatingFlowTemperatureCelsius:35,HeatingReturnTemperatureCelsius:25),SourceId="Synthetic REF3F installed boiler"};
var manifest=CrossMethod.Read(CrossMethod.Save(CrossMethod.Capture([def])));
EquipmentAdmission.Snapshot Snapshot(PhysicalGenerator g,PhysicalStorageUnit t,MultiEmitterAuthoring.Graph? graph=null,MultiEmitterAuthoring.Projection? projection=null){
 var plant=GenerationPlantValidator.ReadAndValidate(GenerationPlantValidator.ToJson(Plant(GeneratorArrangement.Independent,g)));
 var tanks=StorageValidator.ReadAndValidate(StorageValidator.Save(new([t],"Persisted synthetic tank registry")));
 return EquipmentAdmission.Inspect(graph??authoredGraph,projection??authoredProjection,[new("P",plant)],tanks,[],[],"accepted");
}
var a=Snapshot(ref3eBoiler,ref3eTank);
var b=Snapshot(ref3eBoiler with {InstalledBoilerSource=ref3eBoiler.InstalledBoilerSource! with {NominalPowerKilowatts=30},HeatingPerformance=ref3eBoiler.HeatingPerformance! with {ConstantCapacityKw=30}},ref3eTank);
var c=Snapshot(ref3eBoiler,ref3eTank with {VolumeLitres=350});
var request=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
var orchestrator=new At2025EawCalculationOrchestrator();
NN.H5056ZoneHeatingDhwSystemResult Run(EquipmentAdmission.Snapshot snap,ClimateBasis basis,double rating,double volume){
 var prepared=MonthlyBinding.Prepare(snap,request with {ClimateBasis=basis},manifest);
 Check(!prepared.StatutoryAdmission&&!snap.CanUseAcceptedCalculation&&prepared.RegistryFingerprint==snap.Fingerprint&&prepared.Parameters.Count==2,"guarded candidate uses current registry without changing accepted gate");
 var result=orchestrator.Calculate(prepared.Request);
 var zone=result.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new Exception($"No H5056 result at {result.Stage}: {result.Exception}; "+string.Join(";",result.Diagnostics));
 var gen=zone.HeatingGeneration??throw new Exception("No generator diagnostics: "+zone.CoverageNote);
 Check(gen.SystemUnitCount==1&&gen.Months.Count==12,"single generator all 12 months");
 for(int i=0;i<12;i++){
  var m=gen.Months[i];
  Near(m.NominalPowerPerSystemKilowatts,rating,"monthly conversion uses installed rating");
  Near(m.DhwCyclingStorageVolumePerSystemLitres,volume,"Eq53 consumes installed tank volume");
  Check(m.Eq114SourceStatus==NN.H5056Eq114SourceStatus.SourceExactStorageTemperatureTable16,"Eq114 uses stored temperature route");
  Near(m.CombinedLossAllocationIdentityDeltaKilowattHours,0,"combined generator allocation closes");
  Near(zone.Ledger.GenerationFinalEnergyGaseousHeating[i]+zone.Ledger.GenerationFinalEnergyGaseousDhw[i]+zone.Ledger.AuxiliaryEnergyHeating[i]+zone.Ledger.AuxiliaryEnergyDhw[i],zone.HeatingEnergyDemandKilowattHours[i],"H5056 carrier plus auxiliary conservation");
 }
 var scenario=result.H5050FinalEnergy?.Scenarios.SingleOrDefault(s=>s.Scenario==(basis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate));
 if(scenario is null)throw new Exception("No H5050 actual state: "+result.Exception+" "+string.Join(";",result.Diagnostics));
 for(int i=0;i<12;i++){
  double Flow(H5050EnergyUse use,H5050EnergyCarrier carrier)=>scenario.Ledger.Flows.Where(f=>!f.IsExport&&f.Use==use&&f.Carrier==carrier).Sum(f=>f.EnergyKilowattHours[i]);
  Near(Flow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil),zone.Ledger.GenerationFinalEnergyGaseousHeating[i],"H5050 heating gas from H5056");
  Near(Flow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.GaseousFossil),zone.Ledger.GenerationFinalEnergyGaseousDhw[i],"H5050 DHW gas from H5056");
  Near(Flow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity),zone.Ledger.AuxiliaryEnergyHeating[i]+zone.Ledger.AuxiliaryEnergyDhw[i],"H5050 shared auxiliary conservation");
 }
 Console.WriteLine($"RESULT,{basis},{rating},{volume},{zone.HeatingEnergyDemandKilowattHours.AnnualSum:R},{zone.Ledger.DhwStorageLosses.AnnualSum:R},{zone.Ledger.HeatingGenerationLosses.AnnualSum:R},{zone.Ledger.DhwGenerationLosses.AnnualSum:R},{gen.Months[0].DhwStorageBridgeMinutes:R},{zone.CompleteHeatingEnergyDemandCalculated},{scenario.IsComplete}");
 return zone;
}
foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site}){
 var x=Run(a,basis,20,200);var y=Run(b,basis,30,200);var z=Run(c,basis,20,350);
 Check(Math.Abs(x.HeatingGeneration!.Months[0].RuntimeHours-y.HeatingGeneration!.Months[0].RuntimeHours)>1e-5,"rating-only edit changes monthly runtime");
 Check(z.Ledger.DhwStorageLosses.AnnualSum>x.Ledger.DhwStorageLosses.AnnualSum&&z.HeatingGeneration!.Months[0].DhwStorageBridgeMinutes>x.HeatingGeneration!.Months[0].DhwStorageBridgeMinutes,"tank-only edit changes loss and cycling bridge");
}
Reject(()=>MonthlyBinding.Prepare(a,request with {HeatingDhwDefinitions=[def with {NativeGeneratorIdentity=def.NativeGeneratorIdentity! with {SystemId="foreign"}}]},manifest),"foreign plant ID rejected");
Reject(()=>MonthlyBinding.Prepare(a,request with {HeatingDhwDefinitions=[def with {Overrides=new(HeatingFlowTemperatureCelsius:70,HeatingReturnTemperatureCelsius:55)}]},manifest),"competing circuit temperatures rejected");
Reject(()=>MonthlyBinding.Prepare(a,request with {HeatingDhwDefinitions=[def,def]},manifest),"duplicate monthly zone rows rejected");
Reject(()=>MonthlyBinding.Prepare(a,request,manifest with {Links=[manifest.Links[0] with {HeatingGeneratorId="other"}]}),"stale reference rejected");
Reject(()=>MonthlyBinding.Prepare(a with {Storage=c.Storage},request,manifest),"mutated snapshot rejected");
Reject(()=>MonthlyBinding.Prepare(Snapshot(ref3eBoiler with {InstalledBoilerSource=ref3eBoiler.InstalledBoilerSource! with {ExactFuelCarrierId=null}},ref3eTank),request,manifest),"ambiguous fuel rejected");
// Independently exercise native multi-zone shared capacity at actual source dispatch.
var multiGraph=new MultiEmitterAuthoring.Graph([..authoredGraph.Circuits,new("H2","H2","Heating",35,25)],[..authoredGraph.Terminals,authoredGraph.Terminals[0] with {Id="RAD2",SetId="S2",CircuitId="H2"}]);
var multiProjection=MultiEmitterAuthoring.Resolve(multiGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S2")]);
var shared=Snapshot(ref3eBoiler with {HeatingCircuitIds=["H1","H2"]},ref3eTank,multiGraph,multiProjection);
Reject(()=>MonthlyBinding.Prepare(shared,request,manifest),"shared two-zone graph is not silently projected to one zone");
var switchable=Snapshot(ref3eBoiler with {HeatingCircuitIds=["H1","H2"],AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Synthetic test: switching permitted"},ref3eTank,multiGraph,multiProjection);
foreach(var canSwitch in new[]{false,true})
foreach(var duration in new[]{0.25,1.0,2.0})
foreach(var (h1,h2,dhw) in new[]{(5d,5d,2d),(12d,12d,5d),(0d,18d,10d),(5d,5d,0d),(12d,12d,0d),(0d,0d,0d)}){
 var hour=EquipmentAdmission.DispatchDraft(canSwitch?switchable:shared,duration,5,[new("H1",GeneratorService.Heating,h1,35),new("H2",GeneratorService.Heating,h2,35),new("D",GeneratorService.Dhw,dhw,60)]);
 var unit=hour.Plants.Single().Generation.Units.Single();
 Check(unit.Id=="B","one shared physical generator");
 var supplied=hour.Circuits.Sum(r=>r.Generators.Sum(g=>g.DeliveredKwh));var unmet=hour.Circuits.Sum(r=>r.UnmetKwh);
 Near(supplied+unmet,(h1+h2+dhw)*duration,"shared demand closes");
 Near(supplied,unit.HeatingKwh+unit.DhwKwh,"shared generator delivery closes");
 Near(unit.DhwKwh,Math.Min(20,dhw)*duration,"DHW priority delivery");
 Near(unit.HeatingKwh,(canSwitch||dhw==0?Math.Min(h1+h2,Math.Max(0,20-dhw)):0)*duration,"expected heating delivery with explicit switching policy");
 Check(supplied<=20*duration+1e-8,"shared nameplate not duplicated");
 Near(unit.CarrierInputKwh*0.9,supplied,"shared generator conversion closes");
 foreach(var r in hour.Circuits)Near(r.DemandKwh,r.UnmetKwh+r.Generators.Sum(g=>g.DeliveredKwh),"each circuit closes");
 var f=hour.Circuits.SelectMany(r=>r.Generators).Sum(g=>g.CapacityFraction);Check(f<=1+1e-8,"shared capacity fraction <=1");
 Console.WriteLine($"SHARED,{canSwitch},{duration},{h1},{h2},{dhw},{supplied:R},{unmet:R},{unit.CarrierInputKwh:R}");
}
Console.WriteLine($"REF3F FINAL {n}/{n} PASS");
