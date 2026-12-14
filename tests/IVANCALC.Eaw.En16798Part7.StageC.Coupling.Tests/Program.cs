using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using P=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;

int tests=0;
void Check(bool ok, string title) { if(!ok)throw new Exception("FAIL: "+title); tests++; }
void Close(double a,double b,double rel,string title)=> Check(Math.Abs(a-b)<=rel*Math.Max(1,Math.Abs(b)),title+$" ({a} != {b})");
void Reject(Action work,string title)
{bool blocked=false;try{work();}catch(InvalidOperationException){blocked=true;}catch(ArgumentException){blocked=true;}Check(blocked,title);}
P.Input Frame(int hour,string scenario="SITE",double temperatureC=5d)=>new(
    "Z1",scenario,hour,1.204,293.15,temperatureC+273.15,293.15,
    1.204,1.204,0d,
    new[]{new P.PressurePath("LEAK-1",P.PathCategory.Leakage,0d,0d,80d,.65,"EN16798-7:EQ62:FIXTURE"),
          new P.PressurePath("OPEN-2",P.PathCategory.VentilationOpening,0d,0d,80d,.65,"EN16798-7:EQ59:FIXTURE")},
    Array.Empty<P.WindowPath>(),Array.Empty<P.MechanicalPath>(),-100d,100d,1e-7,1e-12,128);
// Stronger wind pressure is explicit physical source. Both paths have independent IDs.
P.Input WindFrame(int hour,string scenario="SITE") => Frame(hour,scenario) with {
    PressurePaths=new[]{new P.PressurePath("LEAK-1",P.PathCategory.Leakage,0d,0d,80d,.65,"SOURCE:EN16798-7:LEAK"),
        new P.PressurePath("OPEN-2",P.PathCategory.VentilationOpening,0d,0.4,80d,.65,"SOURCE:EN16798-7:OPEN")},
    SiteWindSpeedMS=4d};
var physical=C.SolveHour(WindFrame(0),20d,5d,5d);
Check(physical.Airflow.Receipts.Count==2,"source physical paths retained");
Check(Math.Abs(physical.Airflow.ResidualKgH)<1e-7,"Eq67 residual");
Check(physical.Airflow.Receipts.Count(x=>x.SignedMassKgH>0)==1,"uncontrolled inflow");
Check(physical.Airflow.Receipts.Count(x=>x.SignedMassKgH<0)==1,"uncontrolled outflow");
Close(physical.MechanicalHWattsPerKelvin,0d,1e-12,"no mechanical heat transfer");
Close(physical.UncontrolledHWattsPerKelvin,physical.Airflow.Receipts.Where(x=>x.SignedMassKgH>0).Sum(x=>x.SignedMassKgH)*1005/3600,1e-10,"physical H");
Close(physical.EquivalentSupplyTemperatureC,5d,1e-12,"no false heat recovery");
Close(physical.SensibleWatts(20d),physical.EquivalentHWattsPerKelvin*(physical.EquivalentSupplyTemperatureC-20d),1e-10,"equivalent sensible ISO boundary");
Reject(()=>C.SolveHour(WindFrame(0),20d,6d,6d),"mismatching weather blocked");
var mechanicallySupplied=WindFrame(0) with { PrescribedPaths = new[] {
 new P.MechanicalPath("SUPPLY",P.PathCategory.MechanicalSupply,60d,"SOURCE:MECH"),
 new P.MechanicalPath("EXTRACT",P.PathCategory.MechanicalExtract,-60d,"SOURCE:MECH")}};
var mixed=C.SolveHour(mechanicallySupplied,20d,5d,17d);
Check(mixed.MechanicalHWattsPerKelvin>0 && mixed.UncontrolledHWattsPerKelvin>0,"mechanical and infiltration independent");
Close(mixed.EquivalentHWattsPerKelvin,mixed.MechanicalHWattsPerKelvin+mixed.UncontrolledHWattsPerKelvin,1e-12,"H is additive");
Close(mixed.SensibleWatts(20d),mixed.MechanicalHWattsPerKelvin*(17d-20d)+mixed.UncontrolledHWattsPerKelvin*(5d-20d),1e-12,"heat recovery affects only mechanical supply");
Reject(()=>C.SolveHour(mechanicallySupplied with { PrescribedPaths=new[]{
new P.MechanicalPath("UNVERIFIED",P.PathCategory.ExternalIndependentlyVerified,20,"MISSING_SOURCE_TEMP")}},20d,5d,5d),"unknown inbound temperature HOLD");

// The physical flow is executed inside the actual annual ISO 52016 solver.
var src=new EpbSourceReference("STAGE_C_LIVE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var model=BuildModel();var construction=BuildConstruction(model,src);var use=BuildUse();
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
 ["Z1"]=new("Z1",true,false,false,false,null,null,false,"physical air-source fixture",Array.Empty<string>())},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(src,8760),use,null,null,systems);
Check(resolved.IsResolved,"annual ISO model resolves");
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady,"annual ISO materialization ready");
int n=mat.InputsByZoneId["Z1"].Boundary.Count;
var frames=Enumerable.Range(0,n).Select(i=>WindFrame(i,"SITE")).ToArray();
var plan=new Dictionary<string,IReadOnlyList<P.Input>>(StringComparer.Ordinal){{"Z1",frames}};
var outdoors=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal){{"Z1",mat.InputsByZoneId["Z1"].Boundary.OutdoorAirTemperatureCelsius}};
C.ValidateYear(plan,new[]{"Z1"},n,outdoors);
Reject(()=>C.ValidateYear(new Dictionary<string,IReadOnlyList<P.Input>>{{"Z1",frames[..^1]}},new[]{"Z1"},n,outdoors),"missing initialization or annual hour blocked");
Reject(()=>C.ValidateYear(new Dictionary<string,IReadOnlyList<P.Input>>{{"Z1",frames.Select((f,i)=> i==10?f with{Scenario="REFERENCE"}:f).ToArray()}},new[]{"Z1"},n,outdoors),"SITE and REFERENCE mixing blocked");
Reject(()=>C.ValidateYear(new Dictionary<string,IReadOnlyList<P.Input>>{{"Z1",frames.Select((f,i)=> i==10?f with{OutdoorTemperatureK=310d}:f).ToArray()}},new[]{"Z1"},n,outdoors),"weather mismatch blocked");
var baseline=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"EN16798_STAGE_C_BASELINE");
var executed=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"EN16798_STAGE_C_ACTUAL",null,null,null,null,plan);
Check(executed.PhysicalAirflowByZoneId is not null,"physical airflow receipts exposed");
var receipts=executed.PhysicalAirflowByZoneId!["Z1"];
Check(receipts.Count==n,"all actual hourly paths captured incl initialization");
Check(receipts.All(x=>x.Airflow.Receipts.Count==2 && Math.Abs(x.Airflow.ResidualKgH)<1e-6),"physical annual mass closure");
var oldH=baseline.ThermalBalance.Zones.Single().AnnualHeatingNeedKilowattHours;
var newH=executed.ThermalBalance.Zones.Single().AnnualHeatingNeedKilowattHours;
Check(Math.Abs(newH-oldH)>1d,"actual-airflow boundary alters REAL annual ISO 52016 delivery");
Check(executed.ThermalBalance.Diagnostics.Any(x=>x.Contains("EN16798_7_ACTUAL_AIRFLOW_COUPLING",StringComparison.Ordinal)),"coupling provenance exposed");
var future=Enumerable.Range(0,8784).Select(i=>WindFrame(i,"REFERENCE")).ToArray();
C.ValidateYear(new Dictionary<string,IReadOnlyList<P.Input>>{{"Z1",future}},new[]{"Z1"},8784,
 new Dictionary<string,IReadOnlyList<double>>{{"Z1",Enumerable.Repeat(5d,8784).ToArray()}});
Check(true,"8784h physical source complete");
Console.WriteLine($"STAGE C ACTUAL EN 16798-7 -> ISO 52016: {tests}/{tests} PASS; annual heating baseline={oldH:0.###} kWh, physical={newH:0.###} kWh");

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
