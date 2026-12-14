using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R6=IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R8=IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using R9=IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator;
using R10=IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;
using R11=IVANCALC.Eaw.Grasshopper.Runtime.NativeCoupledIterationRuntime;
int count=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
void Reject(string label,Action f,string code){try{f();throw new Exception("Missing rejection: "+label);}catch(InvalidOperationException e)when(e.Message.Contains(code,StringComparison.Ordinal)){Check(true,label);}}
const string topo="FROZEN:R11_ACTUAL_YEAR";
var source=new EpbSourceReference("R11_LIVE_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var baseModel=BuildModel();
var construction=BuildConstruction(baseModel,source);
var use=BuildUse();
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
  ["Z1"]=new("Z1",true,false,false,false,null,null,false,"fixture",Array.Empty<string>())
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(source,8760),use,null,null,systems);
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady,"real ISO fixture materialized");
var input=mat.InputsByZoneId["Z1"];
int start=input.InitializationHours, full=input.Boundary.Count;
var capacity=new Dictionary<string,EawHourlyEmitterCapacitySchedule>{
  ["Z1"]=new("Z1","PRODUCT:R11_FIXTURE",Enumerable.Repeat(50000d,full).ToArray(),new double[full])};
// Independent unmodified ISO execution supplies the fixed-point target in the
// fixture only. Real production must re-run emission and distribution as well.
var baseline=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"R11_BASELINE_FIXTURE",null,null,null,capacity);
var signed=baseline.ThermalBalance.Zones.Single().Hourly!.SignedLoadWatts.Skip(start)
    .Take(8760).Select(x=>x/1000d).ToArray();
Check(signed.All(x=>double.IsFinite(x)&&x>=0),"baseline heating is finite and nonnegative");
var pumps=new[]{new R6.FrozenPump("P1","HYDRAULIC_PUMP:P1","SYS",new[]{"C1"},
    new[]{R6.Service.Heating},"Z1",.001,10,.1,"FLUID", "H5056/P1/PHYSICAL",
    "ZONE_MANAGER:P1",topo,"ZONE_MANAGER:R11")};
var controls=new[]{new R8.PumpControl("P1",2,"H5056:VERIFIED_FACTOR",
    "HYDRAULIC_NETWORK:EXPLICIT_QUADRATIC_RESISTANCE","FLUID",
    "VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED",topo)};
var circuits=new[]{new R8.CircuitControl("P1","C1",10,1000,4200,
    "ZONE_MANAGER:EXPLICIT_DESIGN_DELTA_T")};
var routing=new[]{new R9.PumpRouting("P1","HYDRAULIC_NETWORK:SINGLE_LINE",null)};
var isoByClimate=new Dictionary<ClimateBasis,R11.ClimateExecutionInput>{
    [ClimateBasis.Site]=new(mat,Array.Empty<R10.ZonePartition>(),capacity),
    [ClimateBasis.Reference]=new(mat,Array.Empty<R10.ZonePartition>(),capacity)};
Dictionary<ClimateBasis,R9.SourceYear> Original(bool correct)
{
    return new[]{ClimateBasis.Site,ClimateBasis.Reference}.ToDictionary(c=>c,c=>new R9.SourceYear(
        2025,c,topo,Enumerable.Range(0,8760).Select(h=>new R9.OriginalCircuitHour(
            h,"C1",P.Service.Heating,"Z1","Z1",correct?signed[h]:0,0,0,
            "NATIVE_HOURLY:R11_INITIAL_INDEPENDENT_FIXTURE")).ToArray()));
}
R11.Result Run(bool correct,R11.INativeCircuitRecalculator? recalc=null,int limit=3)=>
    R11.Execute(pumps,controls,circuits,routing,Original(correct),isoByClimate,recalc,limit);
var converged=Run(true);
Check(converged.CoupledConverged&&converged.Iterations.Count==2,
    "real ISO executed once for SITE and REFERENCE; fixed point agreed");
Check(converged.ExecutedPhysicalPlans.Values.All(x=>x.IndependentIsoZoneHours!.Count==8760),
    "real executor zone receipts attached only after R10 verification");
Check(converged.VerifiedIsoResults.Values.All(x=>x.MaximumTerminalResidualKwh<1e-7),
    "strict R10 demand/delivery closure preserved");
Check(!converged.H5050ProductionClosed&&converged.NationalPostingStatus.Contains("HOLD"),
    "iterated physics does not fabricate H5050 national ownership");
var hold=Run(false);
Check(!hold.CoupledConverged&&hold.Blockers.Contains("NATIVE_EMISSION_DISTRIBUTION_RECALCULATOR_MISSING"),
    "unmatched real ISO cannot masquerade as completed coupling");
Check(hold.Iterations.All(x=>x.MaxAbsTerminalResidualKwh>0),"nonconvergence residual retained");
var repaired=Run(false,new FixtureRecalculator(),3);
Check(repaired.CoupledConverged&&repaired.Iterations.Count==4,
    "yearly fixed point reached after independently reauthored fixture source");
Check(repaired.Iterations[0].MaxAbsTerminalResidualKwh>
      repaired.Iterations[2].MaxAbsTerminalResidualKwh,
    "feedback reduces actual hourly terminal residual");
Reject("missing complete climate scenario rejected",()=>R11.Execute(pumps,controls,circuits,routing,
    new Dictionary<ClimateBasis,R9.SourceYear>{{ClimateBasis.Site,Original(true)[ClimateBasis.Site]}},
    isoByClimate,null),"SITE_REFERENCE_INPUTS_MISSING");
Reject("invalid iteration ceiling rejected",()=>Run(true,null,101),"ITERATION_LIMIT_INVALID");
Reject("attempt to reuse unchanged, non-converged source rejected",()=>Run(false,
    new UnchangedRecalculator()),"NONCONVERGED_SOURCE_NOT_RECALCULATED");
Reject("topology-changing source update rejected",()=>Run(false,
    new ChangedTopologyRecalculator()),"RECALCULATED_CIRCUIT_TOPOLOGY_CHANGED");
var capped=Run(false,new FixtureRecalculator(),1);
Check(!capped.CoupledConverged&&capped.Blockers.Contains("MAXIMUM_COUPLED_ITERATIONS_EXCEEDED"),
    "finite iteration cap yields HOLD");
Console.WriteLine($"Stage72R11 live ISO: {count}/{count} PASS");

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

// Fixtures are deliberately NOT a production implementation of native emission
// and distribution solvers; no R11 production/H5050 compliance claim follows.
sealed class FixtureRecalculator : R11.INativeCircuitRecalculator {
    public R9.SourceYear Recalculate(ClimateBasis c,int n,R9.SourceYear prior,
        IReadOnlyDictionary<string,IReadOnlyList<double>> observed) => prior with {
        Hours=prior.Hours.Select(h=>h with {TerminalUsefulKwh=Math.Max(0,observed[h.TerminalZoneId][h.HourIndex]),
            IndependentHourlySourceEvidence="NATIVE_HOURLY:R11_FIXTURE_REAUTHORED"}).ToArray()};
}
sealed class UnchangedRecalculator : R11.INativeCircuitRecalculator {
    public R9.SourceYear Recalculate(ClimateBasis c,int n,R9.SourceYear prior,
        IReadOnlyDictionary<string,IReadOnlyList<double>> observed)=>prior;
}
sealed class ChangedTopologyRecalculator : R11.INativeCircuitRecalculator {
    public R9.SourceYear Recalculate(ClimateBasis c,int n,R9.SourceYear prior,
        IReadOnlyDictionary<string,IReadOnlyList<double>> observed)=>prior with {
        Hours=prior.Hours.Select(h=>h with {CircuitId="CHANGED"}).ToArray()};
}
