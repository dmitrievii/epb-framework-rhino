using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;
var src=new EpbSourceReference("WP05R4_TYPED_MODEL_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var building=BuildModel();
var construction=BuildConstruction(building,src);
var climate=BuildClimate(src);
EawUseContextDefinition Use(string id)
{
    if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))
        throw new InvalidOperationException("missing test operating source: "+id);
    return new EawUseContextDefinition(id,20,26,"MODEL:WP05R4",Array.Empty<string>(),op,opSource,false,false);
}
var uses=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){["ZA"]=Use("OFFICE"),["ZB"]=Use("EDUCATION")};
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){
["ZA"]=new("ZA",true,false,false,false,null,null,false,"MODEL:WP05R4",Array.Empty<string>()),
["ZB"]=new("ZB",true,false,false,false,null,null,false,"MODEL:WP05R4",Array.Empty<string>())},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,null,systems);
Console.WriteLine("Resolved="+resolved.IsResolved+" "+string.Join(";",resolved.Diagnostics.Where(x=>x.StartsWith("ERROR:"))));
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Console.WriteLine("Materialized="+mat.IsReady+" interfaces="+resolved.AnnexDInterfaces.Count+" "+string.Join(";",mat.Diagnostics.Where(x=>x.StartsWith("ERROR:"))));
foreach(var p in resolved.AnnexDInterfaces)
{
    var a=mat.InputsByZoneId[p.ZoneA].Elements.Single(e=>e.ElementId=="IZ:"+p.BoundaryIdsA.Single());
    var b=mat.InputsByZoneId[p.ZoneB].Elements.Single(e=>e.ElementId=="IZ:"+p.BoundaryIdsB.Single());
    Console.WriteLine($"Pair {p.PairId} A R={a.ComponentThermalResistanceSquareMetreKelvinPerWatt:R} C={a.ArealHeatCapacityJoulesPerSquareMetreKelvin:R} Kind={a.MassDistributionClass}; B R={b.ComponentThermalResistanceSquareMetreKelvinPerWatt:R} C={b.ArealHeatCapacityJoulesPerSquareMetreKelvin:R} Kind={b.MassDistributionClass}");
    var authored=construction.ResolveOpaque(EawConstructionRole.InternalWall,p.BoundaryIdsA.Single());
    var layers=EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(authored.Construction!,true);
    var stacked=Iso52016LayeredWallDiscretization.FromLayers(layers);
    Console.WriteLine($"Physical layer R={stacked.ComponentResistanceSquareMetreKelvinPerWatt:R} C={stacked.ArealHeatCapacityJoulesPerSquareMetreKelvin:R}");
    var ownership=new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>(StringComparer.Ordinal){
        [p.PairId]=new(p.PairId,layers,"MODEL:WP05R4:AUTHORED_A_TO_B")};
    // Provenance mismatch is a real negative test from the existing fixture.
    var mismatched=false;
    try { EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"WP05_R4_INVALID",approvedSharedWallLayers:ownership); }
    catch(InvalidOperationException e) when(e.Message.Contains("WP05-R2-LAYERED-RESISTANCE-MISMATCH")) { mismatched=true; }
    if(!mismatched)throw new InvalidOperationException("WP05-R4 TEST: conflicting U/layers must fail closed");
    Console.WriteLine("PASS frozen-model inconsistent U and physical layer R rejected");
    // Consistent physical construction must pass the SAME source-exact test.
    var corrected=construction with {OpaqueConstructions=construction.OpaqueConstructions.ToDictionary(
        x=>x.Key,x=>x.Value with {ThermalPerformance=Performance(1d/1.17d,src)})};
    var correctedResolved=EawResolvedEpbModelMaterializer.Create(corrected,climate,uses,null,null,systems);
    var correctedMat=EawIso52016HourlyMaterializer.Materialize(correctedResolved);
    if(!correctedMat.IsReady)throw new InvalidOperationException("WP05-R4 test: corrected model not ready");
    var correctedFace=correctedMat.InputsByZoneId[p.ZoneA].Elements.Single(e=>e.ElementId=="IZ:"+p.BoundaryIdsA.Single());
    Console.WriteLine($"Corrected physical R={stacked.ComponentResistanceSquareMetreKelvinPerWatt:R}, materialized R={correctedFace.ComponentThermalResistanceSquareMetreKelvinPerWatt:R}");
    var prepared=correctedMat.InputsByZoneId.Values.First();
    var en7=new Dictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>>(StringComparer.Ordinal);
    foreach(var (id,input) in correctedMat.InputsByZoneId)
    {
        var rows=Enumerable.Range(0,input.Boundary.Count).Select(h=>new En16798Part7Method1Expanded.Input(
            id,"SITE",h,1.2,293.15,input.Boundary.OutdoorAirTemperatureCelsius[h]+273.15,
            input.InitialStateTemperatureCelsius+273.15,1.2,1.2,3,
            new []{
                new En16798Part7Method1Expanded.PressurePath("IN:"+id,En16798Part7Method1Expanded.PathCategory.Leakage,1,.6,50,.65,"MODEL:PRESSURE_INPUT"),
                new En16798Part7Method1Expanded.PressurePath("OUT:"+id,En16798Part7Method1Expanded.PathCategory.Leakage,1,-.4,50,.65,"MODEL:PRESSURE_INPUT")
            },Array.Empty<En16798Part7Method1Expanded.WindowPath>(),Array.Empty<En16798Part7Method1Expanded.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray();
        en7.Add(id,rows);
    }
    var actual=EawIso52016HourlyExecutor.ExecuteWithTrace(correctedMat,"WP05_R4_TYPED",
        physicalAirflowByZoneId:en7,approvedSharedWallLayers:ownership);
    if(actual.ThermalBalance.Zones.Count!=2 || actual.PhysicalAirflowByZoneId?.Count!=2 ||
        actual.PhysicalAirflowByZoneId.Values.Any(x=>x.Count!=prepared.Boundary.Count))
        throw new InvalidOperationException("WP05-R4 TEST: actual airflow receipts missing");
    var metadata=actual.ThermalBalance.ZoneMetadataByZoneId;
    if(metadata is null || metadata.Count!=2 || !metadata.ContainsKey("ZA") || !metadata.ContainsKey("ZB"))
        throw new InvalidOperationException("WP05-R4 TEST: Zone Manager frozen per-zone metadata lost on multizone path");
    // R7 admission now runs the SAME typed frozen materialization via the
    // user-facing Stage-C coordinator, not an isolated test-only matrix call.
    var stageCModel=new EawModel("WP05 R7 Stage-C evidence","MODEL:WP05R7:STAGE_C",false)
    {
        ResolvedEpbModel=correctedResolved,
        NativeSharedWallLayersByPairId=ownership,
        NativeEn16798Part7PhysicalAirflowByZoneId=en7,
        AuthoringRoute="HOURLY_EPW"
    };
    var invalidLegacy=BuildingEnergyCalculationCoordinator.Execute(stageCModel with{
        NativeSharedWallLayersByPairId=new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>()});
    if(invalidLegacy.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Failed ||
       !invalidLegacy.Diagnostics.Entries.Any(x=>x.Message.Contains("WP05-R7-INTERZONE-ADMISSION-HOLD",StringComparison.Ordinal)))
        throw new InvalidOperationException("WP05-R7: legacy duplicated interzone thermal mass must be blocked at Stage-C");
    Console.WriteLine("WP05_R7_ADMISSION PASS: old zone-by-zone Annex-D thermal fallback is rejected at user-facing Stage-C");
    var stageC=BuildingEnergyCalculationCoordinator.Execute(stageCModel);
    if(stageC.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed ||
       stageC.Result.Data?.ThermalBalance is not { } stageThermal || stageThermal.Zones.Count!=2)
        throw new InvalidOperationException("WP05-R7-STAGEC: native Stage-C Calculate did not return complete two-zone thermal result: "+
            string.Join(";",stageC.Diagnostics.Entries.Select(x=>x.Message)));
    if(stageC.Result.Data.SourceClosure.IsClosed)
        throw new InvalidOperationException("WP05-R7-STAGEC: thermal preview cannot masquerade as H5050 production closure");
    // Reproduce the old Stage-C Grasshopper-stub signature. Its input #4 is
    // a technical Systems object, NOT a District Energy Monthly Receipt.
    // A production/canonical input must not use this compatibility bridge.
    var oldCanvas=new GH_TestDataAccess().WithInput(0,building).WithInput(1,corrected)
        .WithInput(2,climate).WithInput(3,new object[]{
            new EawZoneIndoorConditionsAssignment("ZA",uses["ZA"]),
            new EawZoneIndoorConditionsAssignment("ZB",uses["ZB"])})
        .WithInput(4,systems);
    new EpbModelComponent().TestSolve(oldCanvas);
    if(!oldCanvas.Data.TryGetValue(0,out var migratedRaw) || migratedRaw is not EawModelGoo)
        throw new InvalidOperationException("WP05-R7-LEGACY-RECEIPT: old five-wire fixture was not migrated without district receipt confusion");
    Console.WriteLine("WP05_R7_LEGACY_RECEIPT PASS: historical headless Systems on input #4 not mistaken for district meter receipt");
    Console.WriteLine("WP05_R7_STAGEC_TYPED_M2 PASS: native Stage-C Calculate 24h two-zone shared wall with source-exact physical ventilation; national H5050 explicitly not certified");
    Console.WriteLine("PASS frozen model zone identifiers and use metadata preserved in thermal result");
    Console.WriteLine("PASS real frozen-model multizone Calculate executor with source-exact EN16798-7 airflow and one common wall");
    Console.WriteLine("PASS consumed actual airflow receipts both zones on full fixture time axis");
    Console.WriteLine("WP05_R4_FROZEN_MODEL_GATE PASS");
}

BuildingModelSnapshot BuildModel()
{
    BoundaryRecord B(string id,string z,BoundaryConditionKind c,double area,double az,string adj="",string pair="")=>new()
    {
        BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision=id+"G",Role=BoundaryRole.Wall,Condition=c,
        ThermalTreatment=c==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,
        AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=90,AzimuthDegrees=az,MinimumElevationM=0,MaximumElevationM=3,
    };
    return new BuildingModelSnapshot
    {
        ModelId="P722_NATIVE",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=600,ZoneIds=new[]{"ZA","ZB"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZA","ZB"}}},
        Zones=new[]{
            new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100},
            new ZoneRecord{ZoneId="ZB",BuildingId="B",StoreyId="S",GeometryRevision="ZB",LevelIndex=0,ComponentIndex=1,VolumeM3=300,FloorAreaM2=100},
        },
        Boundaries=new[]{
            B("EXT-A","ZA",BoundaryConditionKind.Outdoors,20,180),
            B("AB-A","ZA",BoundaryConditionKind.AdjacentZone,12,90,"ZB","PAIR_AB"),
            B("EXT-B","ZB",BoundaryConditionKind.Outdoors,20,0),
            B("AB-B","ZB",BoundaryConditionKind.AdjacentZone,12,270,"ZA","PAIR_AB"),
        },
        SurfaceElements=new[]{
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180},
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-B",ParentBoundaryId="EXT-B",BuildingId="B",StoreyId="S",ZoneId="ZB",GeometryRevision="EXT-BG",SurfaceDomainId="SD-EXT-B",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=0},
        },Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new EawAssignedOpaqueConstruction(EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter});
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var s=Enumerable.Range(0,24).Select(i=>new EpbWeatherSample(start.AddHours(i),5+3*Math.Sin(i/24d*2*Math.PI),0.60,0,0,0,2,DayOfYear:1,ClockHour:i+1)).ToArray();
    return new EpbClimateDataset("P722_CLIMATE","CUSTOM",47,15,350,s,source,
        new EpbWeatherDatasetMetadata("P722 short fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Phase 7.22 native fixture"));
}

