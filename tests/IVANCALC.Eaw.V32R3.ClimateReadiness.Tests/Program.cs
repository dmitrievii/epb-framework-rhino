using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var pass=0;
void R(bool condition,string name)
{
    if(!condition) throw new InvalidOperationException("FAIL: "+name);
    Console.WriteLine("PASS | "+name); pass++;
}
var evidence=new EpbSourceReference("V32R3_CLIMATE_READINESS","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var model=BuildModel();
var construction=BuildConstruction(model,evidence);
var use=BuildUse();
var climate=BuildClimate(evidence,8760);
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{["Z1"]=new("Z1",true,false,false,false,null,null,false,"fixture",Array.Empty<string>())}, Array.Empty<string>());
var result=EawResolvedEpbModelMaterializer.Create(construction,climate,use,null,null,systems);
R(result.MonthlyAtBridgeReady,"valid EPW model monthly ready");
R(result.MonthlyReadinessBlockers.Count == 0,"valid EPW model has zero blockers");
R(result.IsResolved,"native EPW model with explicit profile resolved");
model.IsValid=false;
var bad=EawResolvedEpbModelMaterializer.Create(construction,climate,use,null,null,systems);
R(!bad.MonthlyAtBridgeReady,"BuildingModel invalid keeps EPW fail closed");
R(bad.MonthlyReadinessBlockers.Any(x=>x.StartsWith("BUILDING_MODEL_INVALID:",StringComparison.Ordinal)),"Building Model status diagnosed explicitly");
R(bad.MonthlyReadinessBlockers.Any(x=>x.StartsWith("BUILDING_MODEL_VALIDATION_UNREPORTED:",StringComparison.Ordinal)),"invalid model with no underlying error detected");
model.IsValid=true;
var withValidation=BuildModel();
withValidation.IsValid=false;
withValidation.Validation=new[]{new ValidationMessage(ValidationSeverity.Error,"TEST_TOPOLOGY","bad edge","Z1")};
var diagnosed=EawResolvedEpbModelMaterializer.Create(BuildConstruction(withValidation,evidence),climate,use,null,null,systems);
R(diagnosed.MonthlyReadinessBlockers.Any(x=>x.Contains("code=TEST_TOPOLOGY",StringComparison.Ordinal) && x.Contains("entity=Z1",StringComparison.Ordinal)),"source BuildingCreator code and zone emitted");
R(!diagnosed.MonthlyReadinessBlockers.Any(x=>x.StartsWith("BUILDING_MODEL_VALIDATION_UNREPORTED:",StringComparison.Ordinal)),"no false missing-validation diagnostic");
var badOwner=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{["Z1"]=new("Z1",true,false,false,true,0d,null,false,"fixture",Array.Empty<string>())}, Array.Empty<string>());
var invalidSystems=EawResolvedEpbModelMaterializer.Create(construction,climate,use,null,null,badOwner);
R(!invalidSystems.MonthlyAtBridgeReady,"invalid mechanical ventilation keeps EPW fail closed");
R(invalidSystems.MonthlyReadinessBlockers.Any(x=>x.Contains("zone=Z1; MECHANICAL_DESIGN_AIRFLOW_MISSING_OR_NONPOSITIVE",StringComparison.Ordinal)),"invalid zone and ventilation parameter diagnosed");
var absentOwner=EawResolvedEpbModelMaterializer.Create(construction,climate,use,null,null,
    new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(),Array.Empty<string>()));
R(absentOwner.MonthlyReadinessBlockers.Any(x=>x.Contains("SYSTEM_OWNER_MISSING: zone=Z1",StringComparison.Ordinal)),"missing zone system ownership diagnosed");
var profileAbsent=use with {OperatingProfile=null,OperatingProfileSource=null};
var monthlyOnly=EawResolvedEpbModelMaterializer.Create(construction,climate,profileAbsent,null,null,systems);
R(monthlyOnly.MonthlyAtBridgeReady,"hourly operating profile is not monthly readiness prerequisite");
R(monthlyOnly.MonthlyReadinessBlockers.Count==0,"missing hourly schedule does not generate false monthly blockers");
R(!monthlyOnly.IsResolved,"hourly profile still gates ISO52016");
Console.WriteLine($"V3.2R3 CLIMATE READINESS TESTS PASS: {pass}");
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
