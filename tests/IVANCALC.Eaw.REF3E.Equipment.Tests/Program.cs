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
void Reject(Action a,string label){try{a();throw new Exception("Not rejected: "+label);}catch(InvalidOperationException){Check(true,label);}}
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
var ref3eManifest=CrossMethod.Capture([ref3eDef]);
var ref3eJson=CrossMethod.Save(ref3eManifest);var ref3eLoaded=CrossMethod.Read(ref3eJson);
Check(CrossMethod.Save(ref3eLoaded)==ref3eJson&&!ref3eJson.Contains("NominalPower",StringComparison.Ordinal)&&!ref3eJson.Contains("VolumeLitres",StringComparison.Ordinal),"REF3E persisted links contain no duplicated ratings or volume");
EquipmentAdmission.Snapshot Ref3eSnapshot(PhysicalGenerator generator,PhysicalStorageUnit tank,PhysicalStorageUnit? buffer=null) {
 var plant=GenerationPlantValidator.ReadAndValidate(GenerationPlantValidator.ToJson(Plant(GeneratorArrangement.Independent,generator)));
 var tanks=StorageValidator.ReadAndValidate(StorageValidator.Save(new(buffer is null?[tank]:[tank,buffer],"Persisted synthetic tank registry")));
 return EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P",plant)],tanks,[],[],"accepted");
}
var ref3eSnap=Ref3eSnapshot(ref3eBoiler,ref3eTank);
var ref3eCandidate=CrossMethod.Project(ref3eSnap,ref3eSnap.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded).Single();
Check(ref3eCandidate.Receipts.Count==2&&ref3eCandidate.Issues.Count==0&&ref3eCandidate.Candidate.Overrides!.NominalHeatingPowerKilowatts==20&&ref3eCandidate.Candidate.GeneratorClassification!.Section18BoilerSelector!.NominalPowerKilowatts==20,"REF3E installed boiler nameplate projected to both monthly rating fields");
Check(ref3eCandidate.Candidate.DhwTopology!.LossInput.StorageVolumeLitres==200&&ref3eCandidate.Candidate.StorageTopology.Single().VolumeLitres==200&&ref3eCandidate.Candidate.DhwTopology.LossInput.StorageLocation==NN.H5056PipeLocation.Conditioned,"REF3E installed cylinder volume/location projected to monthly loss input and topology");
Check(!ref3eCandidate.CalculationAdmitted&&!ref3eSnap.CanUseAcceptedCalculation&&ref3eDef.GeneratorClassification!.NominalPowerKilowatts==12&&ref3eDef.DhwTopology!.LossInput.StorageVolumeLitres==100,"REF3E projection leaves accepted-only gate and original inputs unchanged");
var ref3eEdited=Ref3eSnapshot(ref3eBoiler with {InstalledBoilerSource=ref3eBoiler.InstalledBoilerSource! with {NominalPowerKilowatts=30,ConstructionYear=2015},HeatingPerformance=ref3eBoiler.HeatingPerformance! with {ConstantCapacityKw=30}},ref3eTank with {VolumeLitres=350});
var ref3eChanged=CrossMethod.Project(ref3eEdited,ref3eEdited.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded).Single();
Check(ref3eChanged.Candidate.Overrides!.NominalHeatingPowerKilowatts==30&&ref3eChanged.Candidate.GeneratorClassification!.ConstructionYear==2015&&ref3eChanged.Candidate.DhwTopology!.LossInput.StorageVolumeLitres==350,"REF3E same persisted references see changed physical ratings and tank volume");
Check(ref3eEdited.Plants.Single().Plant.Generators.Single().HeatingPerformance!.ConstantCapacityKw==30&&Math.Abs(ref3eEdited.Storage!.Units.Single().CapacityKwhPerK-350*.001163)<1e-10,"REF3E native payload sees edited capacity and physical thermal inventory");
var ref3eDays=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
NN.H5056DhwLossDiagnostics Ref3eLoss(NN.H5056HeatingDhwDefinition d)=>NN.H5056DhwLossCalculator.Calculate(d.Preset,d.DhwTopology!.LossInput,192,153.6,ref3eDays,24,Enumerable.Repeat(0d,12).ToArray(),20);
var ref3eLossA=Ref3eLoss(ref3eCandidate.Candidate);var ref3eLossB=Ref3eLoss(ref3eChanged.Candidate);
Check(ref3eLossA.StorageVolumePerSystemLitres==200&&ref3eLossB.StorageVolumePerSystemLitres==350&&ref3eLossB.StorageLosses.AnnualSum>ref3eLossA.StorageLosses.AnnualSum,"REF3E actual monthly DHW loss operator receives edited tank parameters");
Reject(()=>CrossMethod.Project(ref3eSnap,ref3eSnap.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded with {Links=[ref3eLoaded.Links[0] with {HeatingGeneratorId="foreign"}]}),"REF3E stale persisted reference rejected");
Reject(()=>CrossMethod.Project(ref3eSnap with {Storage=ref3eEdited.Storage},ref3eSnap.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded),"REF3E changed in-place snapshot rejected");
var ref3eShared=ref3eDef with {ZoneId=new("Z2"),NativeGeneratorIdentity=ref3eDef.NativeGeneratorIdentity! with {ZoneId=new("Z2")}};
var ref3eBlocked=CrossMethod.Project(ref3eSnap,ref3eSnap.CanonicalDraft!.Model!,[ref3eDef,ref3eShared],CrossMethod.Capture([ref3eDef,ref3eShared]));
Check(ref3eBlocked.All(x=>x.Receipts.Count==0&&x.Issues.Count>0),"REF3E shared plant and cylinder not duplicated across monthly zones");
var ref3eWrongFuel=ref3eDef with {GeneratorClassification=ref3eDef.GeneratorClassification! with {Fuel=NN.H5056EnergyCarrier.HeatingOil},NativeGeneratorIdentity=ref3eDef.NativeGeneratorIdentity! with {Carrier=NN.H5056EnergyCarrier.HeatingOil}};
Check(!CrossMethod.Project(ref3eSnap,ref3eSnap.CanonicalDraft!.Model!,[ref3eWrongFuel],CrossMethod.Capture([ref3eWrongFuel])).Single().Receipts.Any(r=>r.Unit=="kW"),"REF3E incompatible carrier blocks nameplate projection");
var ref3eUnknownLocation=Ref3eSnapshot(ref3eBoiler,ref3eTank with {Location="Unspecified"});
Check(!CrossMethod.Project(ref3eUnknownLocation,ref3eUnknownLocation.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded).Single().Receipts.Any(r=>r.Unit=="L"),"REF3E unknown tank location not guessed");
var ref3eBufferDef=ref3eDef with {HeatingStorageAuthoring=new(ExplicitVolumeLitres:100,Location:NN.H5056PipeLocation.Conditioned){PhysicalStorageId="ST"}};
var ref3eBufferSnap=Ref3eSnapshot(ref3eBoiler,ref3eTank,ref3eHeatingTank);
var ref3eBuffer=CrossMethod.Project(ref3eBufferSnap,ref3eBufferSnap.CanonicalDraft!.Model!,[ref3eBufferDef],CrossMethod.Capture([ref3eBufferDef])).Single();
Check(ref3eBuffer.Candidate.HeatingStorageAuthoring!.ExplicitVolumeLitres==500&&ref3eBuffer.Issues.Any(x=>x.Contains("loss catalog")),"REF3E heating buffer geometry projected but unsupported national loss route held");
var unknownFuel=Ref3eSnapshot(ref3eBoiler with {InstalledBoilerSource=ref3eBoiler.InstalledBoilerSource! with {ExactFuelCarrierId=null}},ref3eTank);
Check(!CrossMethod.Project(unknownFuel,unknownFuel.CanonicalDraft!.Model!,[ref3eDef],ref3eLoaded).Single().Receipts.Any(r=>r.Unit=="kW"),"REF3E broad fuel class alone cannot identify purchased carrier");
Console.WriteLine($"REF3E annual DHW storage losses kWh: {ref3eLossA.StorageLosses.AnnualSum:R} -> {ref3eLossB.StorageLosses.AnnualSum:R}");
Console.WriteLine("REF3E projection checks completed");

var run=EquipmentAdmission.DispatchDraft(ref3eSnap,1,5,[new("H1",GeneratorService.Heating,5,35),new("D",GeneratorService.Dhw,2.5,60)]);
var unit=run.Plants.Single().Generation.Units.Single();
Check(unit.ServiceCarrier.HasValue&&unit.CarrierInputKwh>0,"REF3E real generator dispatcher produced service decomposition");

var state=H5.Initialize(ref3eSnap);
var stateJson=System.Text.Json.JsonSerializer.Serialize(state).Replace("\"NextHour\":0","\"NextHour\":1");
var next=System.Text.Json.JsonSerializer.Deserialize<H5.State>(stateJson)!;
var receipt=new Coupler.Hour(run,[],[],[],new Dictionary<string,StorageResearchHour.Result>());
var trial=new H5.Trial(state,next,[new(1,receipt,null,[])],new Dictionary<string,double>(),0);
var post=new Energy.Posting(0,Energy.Kind.Carrier,"carrier/FuelLHV:Gaseous","generator/B",unit.CarrierInputKwh);
var ledger=new Energy.Hour(0,ref3eSnap.Fingerprint,[post,new(0,Energy.Kind.Carrier,"carrier/Electricity","pump/P",.2)],new Dictionary<string,double>{{"FuelLHV:Gaseous",unit.CarrierInputKwh},{"Electricity",.2}},new Dictionary<string,double>(),new Dictionary<string,double>(),0,0);
var traced=ServiceTrace.Hour(trial,ledger).Single();
Check(traced.HasDecomposition&&Math.Abs(traced.TotalKwh-unit.CarrierInputKwh)<1e-10&&Math.Abs(traced.HeatingKwh-unit.ServiceCarrier!.Value.HeatingKwh)<1e-10&&Math.Abs(traced.DhwKwh-unit.ServiceCarrier.Value.DhwKwh)<1e-10,"REF3E trace uses actual conversion and only existing generator purchase");
H5.Trial WithUnit(GeneratorUnitHour u)=>trial with {Steps=[trial.Steps[0] with {Sequential=receipt with {Generation=run with {Plants=[run.Plants[0] with {Generation=run.Plants[0].Generation with {Units=[u]}}]}}}]};
var legacy=ServiceTrace.Hour(WithUnit(unit with {ServiceCarrier=null}),ledger).Single();
Check(!legacy.HasDecomposition&&legacy.UnresolvedKwh==unit.CarrierInputKwh&&legacy.HeatingKwh==0,"REF3E legacy service amounts stay unresolved");
Reject(()=>ServiceTrace.Hour(WithUnit(unit with {ServiceCarrier=unit.ServiceCarrier!.Value with {HeatingKwh=unit.ServiceCarrier.Value.HeatingKwh+1}}),ledger).ToArray(),"REF3E broken source decomposition rejected");
Reject(()=>ServiceTrace.Hour(trial,ledger with {Postings=[post,post]}).ToArray(),"REF3E duplicate carrier posting rejected");
Reject(()=>ServiceTrace.Hour(trial,ledger with {Postings=[]}).ToArray(),"REF3E missing carrier posting rejected");
Reject(()=>ServiceTrace.Hour(trial,ledger with {Fingerprint="foreign"}).ToArray(),"REF3E foreign trace hour rejected");
var clock=new[]{new Export.Clock(0,new DateTimeOffset(2025,1,1,1,0,0,TimeSpan.Zero),new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero),false)};
var monthly=ServiceTrace.Monthly([traced],clock).Single();
Check(monthly.SourceMonth=="2025-01"&&monthly.TotalKwh==traced.TotalKwh&&monthly.UnresolvedReceipts==0,"REF3E monthly conversion trace preserves source calendar and amount");
Check(ServiceTrace.Monthly([legacy],clock).Single().UnresolvedReceipts==1,"REF3E incomplete decomposition counted separately");
Check(ServiceTrace.Monthly([traced with {Initialization=true}],[clock[0] with {Initialization=true}]).Count==0,"REF3E initialization excluded from monthly trace");
Reject(()=>ServiceTrace.Monthly([traced with {TotalKwh=traced.TotalKwh+1}],clock),"REF3E invalid monthly trace sum rejected");
Console.WriteLine($"REF3E FINAL {n}/{n} PASS");
