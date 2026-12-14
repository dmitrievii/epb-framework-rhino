using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R10=IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;
int count=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label); count++; Console.WriteLine("PASS "+label);}
const string topo="FROZEN:R10_LIVE_ISO";
var source=new EpbSourceReference("R10_LIVE_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var baseModel=BuildModel();
var construction=BuildConstruction(baseModel,source);
var use=BuildUse();
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
  ["Z1"]=new("Z1",true,false,false,false,null,null,false,"fixture",Array.Empty<string>())
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(source,8760),use,null,null,systems);
Check(resolved.IsResolved,"fixture resolves");
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady && mat.InputsByZoneId["Z1"].AnnualHours==8760,"ISO model contains 8760 source hours");
var input=mat.InputsByZoneId["Z1"];
int start=input.InitializationHours, full=input.Boundary.Count;
var capacities=new Dictionary<string,EawHourlyEmitterCapacitySchedule>(StringComparer.Ordinal){
  ["Z1"]=new("Z1","PRODUCT:R10_TEST_CAPACITY",Enumerable.Repeat(50000d,full).ToArray(),
    new double[full])
};
// Independent fixture: run ISO 52016 with a separate, known 1W pipe heat source.
// The R10 replay must reproduce this ACTUAL engine result, not an invented array.
var conv=new double[full];
for(int i=start;i<full;i++)conv[i]=1.0;
var manualInput=input with {Boundary=input.Boundary with{
  AdditionalSystemConvectiveHeatWatts=Array.AsReadOnly(conv),
  AdditionalSystemRadiantHeatWatts=Array.AsReadOnly(new double[full])}};
manualInput.Validate();
var manualMat=mat with{InputsByZoneId=new Dictionary<string,Iso52016HourlySolverInput>{{"Z1",manualInput}}};
var manual=EawIso52016HourlyExecutor.ExecuteWithTrace(manualMat,"R10_ACTUAL_FIXTURE",null,null,null,capacities);
var actual=manual.ThermalBalance.Zones.Single().Hourly!.SignedLoadWatts.Skip(start).Take(8760).Select(x=>x/1000d).ToArray();
Check(actual.Length==8760 && actual.All(x=>double.IsFinite(x)&&x>=0),"source ISO thermal delivery nonnegative");
var circuit=Enumerable.Range(0,8760).Select(i=>new P.Hour(i,"HEAT","HEATING"=="HEATING"?P.Service.Heating:P.Service.Cooling,
  "Z1","Z1","PUMP",actual[i]+.001,actual[i],.001,.001,0,0,0,"NATIVE_HOURLY:R10_LIVE",null)).ToArray();
var plan=new P.Plan(2025,IVANCALC.Eaw.Core.Model.ClimateBasis.Site,topo,circuit);
var partition=new[]{new R10.ZonePartition("Z1",1,"ZONE_MANAGER:FIXTURE_EXPLICIT_CONVECTIVE")};
var replay=PostPumpIsoExecutionRuntime.Execute(plan,mat,partition,capacities);
Check(replay.Verified.IndependentZoneReceipts.Count==8760,"R10 executed and verified entire ISO year");
Check(replay.Verified.MaximumTerminalResidualKwh<1e-8,"actual ISO delivery agrees with R9 source plan");
Check(Math.Abs(replay.Verified.AnnualInjectedZoneHeatKwh-8.760)<1e-8,"1W for 8760h gives 8.760kWh zone gain");
Check(replay.ExecutedIso.ThermalBalance.Zones.Single().Hourly is not null,"real hourly ISO output exposed");
Check(P.Audit(replay.IndependentlyReplayedPlan).IndependentlyVerifiedIsoFeedback,"native thermal ledger accepts actual execution");
try{
  var wrong=circuit.ToArray(); wrong[400]=wrong[400] with {TerminalUsefulKwh=wrong[400].TerminalUsefulKwh+.5,
    SourceThermalKwh=wrong[400].SourceThermalKwh+.5};
  PostPumpIsoExecutionRuntime.Execute(plan with{Circuits=wrong},mat,partition,capacities);
  throw new Exception("unmatched terminal SHOULD HAVE BEEN REJECTED");
}catch(InvalidOperationException e) when(e.Message.Contains("ISO_DELIVERY_DIFFERS_FROM_PHYSICAL_CIRCUITS",StringComparison.Ordinal)){
  Check(true,"mismatched dynamic thermal duty rejected");
}
Console.WriteLine($"R10 LIVE ISO: {count}/{count} PASS");

static BuildingModelSnapshot BuildModel()
{
    var wall=new BoundaryRecord
    {
        BoundaryId="EXT",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="G",Role=BoundaryRole.Wall,
        Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,
        GrossAreaM2=20,OpeningAreaM2=2,NetOpaqueAreaM2=18,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3,
        OpeningIds=new[]{"O1"}
    };
    var opening=new OpeningRecord
    {
        OpeningId="O1",SourceOpeningId="O1",SourceAreaM2=2,BuildingId="B",StoreyId="S",ZoneId="Z1",HostBoundaryId="EXT",
        GeometryRevision="OG",AreaM2=2,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D
    };
    return new BuildingModelSnapshot
    {
        ModelId="E2_MODEL",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=150,ZoneIds=new[]{"Z1"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1"}}},
        Zones=new[]{new ZoneRecord{ZoneId="Z1",BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,VolumeM3=150,FloorAreaM2=50}},
        Boundaries=new[]{wall},Openings=new[]{opening},SurfaceElements=Array.Empty<SurfaceElementRecord>(),Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
        {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var opaque=new EpbOpaqueConstruction("C","wall",new IEpbConstructionLayer[]{layer},source);
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,0.33,0.50,2.0,0,2.0);
    var perf=new EpbConstructionThermalPerformance("FIX",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
    var assigned=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",opaque,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,1.2,null,null,1.1,1.3,0.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var window=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,0.55,0.65,0.8,"Outdoors",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{assigned},window);
}

static EawUseContextDefinition BuildUse()
{
    if(!EawHourlyOperatingProfileResolver.TryResolveDefault("WG_1_2",out var op,out var source))throw new InvalidOperationException("No WG_1_2 operating profile.");
    return new EawUseContextDefinition("WG_1_2",20,26,"fixture",Array.Empty<string>(),op,source,false,false);
}

static EpbClimateDataset BuildClimate(EpbSourceReference source,int hours)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,hours).Select(i=>
    {
        var ts=start.AddHours(i);return new EpbWeatherSample(ts,5,0.60,0,0,0,2,DayOfYear:ts.DayOfYear,ClockHour:ts.Hour+1);
    }).ToArray();
    return new EpbClimateDataset($"E2_{hours}","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("E2 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Stage E E2 automatic runtime fixture"));
}
