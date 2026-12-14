using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

var pass=0;
void R(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS | "+name);pass++;}
void T<T>(Action action,string name) where T:Exception {try{action();}catch(T ex){Console.WriteLine($"PASS | {name} | {ex.Message}");pass++;return;}throw new Exception($"FAIL expected {typeof(T).Name}: {name}");}

var source=new EpbSourceReference("STAGE_E_E2_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"Automatic runtime signal ownership regression");
var model=BuildModel();
var construction=BuildConstruction(model,source);
var use=BuildUse();
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["Z1"]=new("Z1",true,false,false,false,null,null,false,"fixture",Array.Empty<string>())
},Array.Empty<string>());

var settings=new Iso52016Part3AdaptiveControlSettings(
    Iso52016Part3ControlType.Automatic,
    "external_or_integrated_roller_or_chromogenic",
    "residential",
    "ExRoChr-AUT-RES",
    Iso52016Part3AdaptiveElementModel.Simplified,
    true,1,1,22,24);
var stateTable=Iso52016Part3AdaptiveReferenceData.ResolveStateTable(settings.ElementFamily,settings.SpaceCategory);
var bindings=Iso52016Part3AdaptiveReferenceData.AnnexC2ToC8StatePositions
    .Where(x=>x.TableNumber==stateTable&&x.ControlMode=="automated")
    .Select(x=>new Iso52016Part3AdaptiveStateBinding(
        "WIN:O1",x.StateNumber,x.StateExtensionNumber,
        new Iso52016Part3State($"S{x.StateNumber}_{x.StateExtensionNumber}",1.2,Math.Clamp(0.55-0.01*x.StateNumber,0.1,0.55),0.6,"fixture")))
    .ToArray();
var catalog=new Iso52016Part3AdaptiveStateCatalog(bindings);
var control=new EawAdaptiveControlDefinition(
    "CTRL:Z1:O1","WIN:O1",settings,catalog,null,
    Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,
    "ISO 52016-3 A1 Annex C; fixture");
control.Validate();
R(control.RestrictToElement().SimplifiedStateCatalog!.ElementIds.SequenceEqual(new[]{"WIN:O1"}),"control catalog restricted to one physical element");

// Short fixtures deliberately do not receive invented prior-24h state.
var shortResolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(source,24),use,null,null,systems);
R(shortResolved.IsResolved,"short fixture resolved before adaptive execution");
var shortMaterialized=EawIso52016HourlyMaterializer.Materialize(shortResolved);
R(shortMaterialized.ResolvedModel.IsResolved&&shortMaterialized.InputsByZoneId["Z1"].InitializationHours==0,"short fixture has no implicit initialization");
T<InvalidOperationException>(()=>EawIso52016HourlyExecutor.Execute(shortMaterialized,"E2-SHORT",new[]{control}),"<24 initialization fails closed");

// Annual source gets the existing 744 h initialization. The first 24 h are base ISO 52016-1,
// then the controller owns its own rolling history and automatic signals for the same-hour Part1<->Part3 loop.
var annualResolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(source,8760),use,null,null,systems);
R(annualResolved.IsResolved,"annual fixture resolved");
var annualMaterialized=EawIso52016HourlyMaterializer.Materialize(annualResolved);
R(annualMaterialized.InputsByZoneId["Z1"].InitializationHours==744,"annual fixture prepends 744 initialization hours");
R(annualMaterialized.SolarHeightDegrees.Count==annualMaterialized.InputsByZoneId["Z1"].Boundary.Count,"solar-height signal time base matches ISO 52016 boundary");
var result=EawIso52016HourlyExecutor.Execute(annualMaterialized,"E2-AUTO",new[]{control});
R(result.Zones.Count==1&&result.Zones[0].Hourly is not null,"automatic adaptive runtime returns normal typed hourly M2 result");
R(result.Diagnostics.Any(x=>x.StartsWith("STAGE_E_E2_CONTROL_OWNERSHIP:Z1",StringComparison.Ordinal)),"runtime records automatic control ownership");
var diag=result.Diagnostics.Single(x=>x.StartsWith("STAGE_E_E2_AUTOMATIC_SIGNALS:Z1:CTRL:Z1:O1",StringComparison.Ordinal));
R(diag.Contains("bootstrap-hours=24",StringComparison.Ordinal),"exact first 24 h bootstrap uses completed solver history");
R(diag.Contains("controlled-hours=9480",StringComparison.Ordinal),"remaining initialization+annual hours controlled without user signal arrays");
R(diag.Contains("DAYL=LX",StringComparison.Ordinal),"missing desk illuminance remains source-closed DAYL=LX");
R(diag.Contains("TINT/HFLOW same-hour solver-coupled",StringComparison.Ordinal),"TINT/HFLOW remain same-hour solver-coupled");
R(!result.Diagnostics.Any(x=>x.Contains("OCC-SLP",StringComparison.Ordinal)),"runtime does not invent occupied-sleeping mode from scalar occupancy factor");

Console.WriteLine($"STAGE E E2 AUTOMATIC RUNTIME SIGNAL TESTS PASS: {pass} checks");
return 0;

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
