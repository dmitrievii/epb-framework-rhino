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
using R12=IVANCALC.Eaw.Grasshopper.Runtime.ProductionNativeCircuitRecalculator;
using R12Auto=IVANCALC.Eaw.Grasshopper.Runtime.AutomaticHeatingCalculateRuntime;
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

// R12: real, source-bounded emission + native nonrecoverable-UA distribution.
var frozenCircuit=new IVANCALC.Eaw.Grasshopper.Goo.EawResolvedHourlyHeatingCircuit(
    20,-12,15,55,45,1.3,12,5,"ZONE_MANAGER:R12_HEATING_CURVE");
var r12inputs=new[]{ClimateBasis.Site,ClimateBasis.Reference}.ToDictionary(c=>c,c=>(IReadOnlyList<R12.CircuitYearInput>)new[]{
    new R12.CircuitYearInput("C1","Z1",frozenCircuit,
        Enumerable.Repeat(5d,8760).ToArray(),Enumerable.Repeat(50d,8760).ToArray(),
        "PRODUCT:R12_INDEPENDENT_TERMINAL_AVAILABILITY","CLIMATE:R12_FIXTURE",topo)});
var nativeRecalc=new R12(r12inputs);
var observedBaseline=new Dictionary<string,IReadOnlyList<double>>{{"Z1",signed}};
var recon=nativeRecalc.Recalculate(ClimateBasis.Site,1,Original(false)[ClimateBasis.Site],observedBaseline);
Check(recon.Hours.Count==8760&&recon.Hours.Any(x=>x.TerminalUsefulKwh>0),
    "R12 actual EN2 emission delivery recalculated for full year");
Check(recon.Hours.All(h=>h.TerminalUsefulKwh<=50 && h.DistributionExchangeKwh>=0 &&
    h.DistributionExchangeInZoneKwh==0 && h.IndependentHourlySourceEvidence.Contains("R12_EN15316_2")),
    "native heating curve and external UA give nonnegative independently sourced loss");
Check(recon.Hours.Where(h=>h.TerminalUsefulKwh>0).All(h=>h.DistributionExchangeKwh>0),
    "physical circuit losses re-executed only when terminal runs");
var cappedInputs=r12inputs.ToDictionary(k=>k.Key,k=>(IReadOnlyList<R12.CircuitYearInput>)k.Value.Select(v=>v with {
    IndependentlyAvailableTerminalHeatingKwh=Enumerable.Repeat(.05d,8760).ToArray()}).ToArray());
var cappedNative=new R12(cappedInputs).Recalculate(ClimateBasis.Site,1,Original(false)[ClimateBasis.Site],observedBaseline);
Check(cappedNative.Hours.All(h=>h.TerminalUsefulKwh<=.05+1e-10),
    "native emitter available heat bounds delivery, not substituted by ideal demand");
var zero=new R12(r12inputs).Recalculate(ClimateBasis.Site,1,Original(false)[ClimateBasis.Site],
    new Dictionary<string,IReadOnlyList<double>>{{"Z1",new double[8760]}});
Check(zero.Hours.All(h=>h.TerminalUsefulKwh==0 && h.DistributionExchangeKwh==0),
    "no fabricated standby pipe heat or circulation at zero delivered heat");
Reject("R12 cooling or signed negative terminal hours fail closed",()=>nativeRecalc.Recalculate(
    ClimateBasis.Site,1,Original(false)[ClimateBasis.Site],
    new Dictionary<string,IReadOnlyList<double>>{{"Z1",Enumerable.Repeat(-.01d,8760).ToArray()}}),
    "COOLING_OR_NONFINITE_DEMAND_UNSUPPORTED");
Reject("R12 incomplete year source blocked",()=>new R12(r12inputs.ToDictionary(k=>k.Key,
    k=>(IReadOnlyList<R12.CircuitYearInput>)k.Value.Select(x=>x with {
        IndependentlyAvailableTerminalHeatingKwh=new double[8759]}).ToArray())),
    "COMPLETE_INDEPENDENT_HOURLY_SOURCE_REQUIRED");
Reject("R12 missing explicit pipe loss boundary blocked",()=>new R12(r12inputs.ToDictionary(k=>k.Key,
    k=>(IReadOnlyList<R12.CircuitYearInput>)k.Value.Select(x=>x with {
        FrozenHeatingCircuit=frozenCircuit with {NonRecoverableDistributionUaWattsPerKelvin=null,
            DistributionLossEnvironmentTemperatureCelsius=null}}).ToArray())),
    "NONRECOVERABLE_PIPE_BOUNDARY_UNRESOLVED");
Reject("R12 zone mismatch blocked",()=>nativeRecalc.Recalculate(ClimateBasis.Site,1,
    Original(false)[ClimateBasis.Site], new Dictionary<string,IReadOnlyList<double>>{{"WRONG",signed}}),
    "ISO_ZONE_CIRCUIT_SET_MISMATCH");
Reject("R12 topology change blocked",()=>nativeRecalc.Recalculate(ClimateBasis.Site,1,
    Original(false)[ClimateBasis.Site] with{FrozenTopologyEvidence="MISMATCH"},observedBaseline),
    "FROZEN_TOPOLOGY_OR_TIME_AXIS_MISMATCH");
var leapInput=new[]{ClimateBasis.Site,ClimateBasis.Reference}.ToDictionary(c=>c,c=>(IReadOnlyList<R12.CircuitYearInput>)new[]{
    r12inputs[c][0] with{OutdoorTemperatureCelsius=Enumerable.Repeat(5d,8784).ToArray(),
        IndependentlyAvailableTerminalHeatingKwh=Enumerable.Repeat(50d,8784).ToArray()}});
var leapYear=new R9.SourceYear(2024,ClimateBasis.Site,topo,
    Enumerable.Range(0,8784).Select(h=>new R9.OriginalCircuitHour(h,"C1",P.Service.Heating,
        "Z1","Z1",0,0,0,"NATIVE_HOURLY:R12_LEAP_BASELINE")).ToArray());
var leap=new R12(leapInput).Recalculate(ClimateBasis.Site,1,leapYear,
    new Dictionary<string,IReadOnlyList<double>>{{"Z1",Enumerable.Repeat(.6d,8784).ToArray()}});
Check(leap.Hours.Count==8784 && leap.Hours.Sum(h=>h.TerminalUsefulKwh)>5000,
    "R12 full leap-year emissions + pipe losses 8784h");
Reject("R12 zone/circuit sharing without physical ownership blocked",()=>new R12(r12inputs.ToDictionary(k=>k.Key,
    k=>(IReadOnlyList<R12.CircuitYearInput>)new[]{k.Value[0],k.Value[0] with{CircuitId="C2"}})),
    "CIRCUIT_ZONE_OWNERSHIP_NOT_ONE_TO_ONE");
// Automatic first pass invokes real ISO baseline then native EN2/H5056 and R11.
var automatic=R12Auto.Execute(2025,topo,pumps,controls,circuits,routing,r12inputs,isoByClimate,3);
Check(automatic.Iteration is not null&&automatic.Iteration.Iterations.Count>=2,
    "R12 automatic entry executed a REAL ISO baseline and R11 coupling");
Check(!automatic.H5050ProductionClosed && automatic.PostingStatus.Contains("HOLD"),
    "R12 heating-only auto coupling never falsely certifies H5050/all-service posting");
Reject("R12 auto SITE/REFERENCE mismatch blocked",()=>R12Auto.Execute(2025,topo,
    pumps,controls,circuits,routing,new Dictionary<ClimateBasis,IReadOnlyList<R12.CircuitYearInput>>{
        [ClimateBasis.Site]=r12inputs[ClimateBasis.Site]},isoByClimate,2),"SITE_REFERENCE_REQUIRED");

Reject("R12 auto rejects weather detached from executed ISO",()=>R12Auto.Execute(
    2025,topo,pumps,controls,circuits,routing,r12inputs.ToDictionary(k=>k.Key,
        k=>(IReadOnlyList<R12.CircuitYearInput>)k.Value.Select(x=>x with{
            OutdoorTemperatureCelsius=Enumerable.Repeat(6d,8760).ToArray()}).ToArray()),
    isoByClimate,2),"HOURLY_CLIMATE_OR_TERMINAL_CAPACITY_NOT_SOURCE_MATCHED");
Reject("R12 auto rejects mismatch between independent supply and ISO terminal power",()=>R12Auto.Execute(
    2025,topo,pumps,controls,circuits,routing,cappedInputs,isoByClimate,2),
    "HOURLY_CLIMATE_OR_TERMINAL_CAPACITY_NOT_SOURCE_MATCHED");

var held=R12Auto.TryExecute(2025,topo,pumps,controls,circuits,routing,
    cappedInputs,isoByClimate,2);
Check(!held.NativeHeatingConverged && held.Iteration is null &&
    held.Blockers.Any(x=>x.Contains("HOURLY_CLIMATE_OR_TERMINAL_CAPACITY_NOT_SOURCE_MATCHED")) &&
    !held.H5050ProductionClosed,
    "production admission returns explicit HOLD on missing source exactness");
Console.WriteLine($"Stage72R12 production heating: {count}/{count} PASS");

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
