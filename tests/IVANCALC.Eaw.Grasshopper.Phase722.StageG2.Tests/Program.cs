using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var failures=new List<string>();var checks=0;
void Check(bool ok,string name,string detail=""){checks++;if(ok)Console.WriteLine($"PASS {name}");else failures.Add($"FAIL {name}: {detail}");}
void Component(GH_Component c,string name,int inputs,int outputs){Check(c.Name==name,$"{name} name",c.Name);Check(c.Category=="EAW"&&c.SubCategory=="03 Assignments",$"{name} palette",$"{c.Category}/{c.SubCategory}");Check(c.Exposure==GH_Exposure.primary,$"{name} primary");Check(c.Params.Input.Count==inputs,$"{name} inputs",c.Params.Input.Count.ToString());Check(c.Params.Output.Count==outputs,$"{name} outputs",c.Params.Output.Count.ToString());}

Component(new WindowManagerComponent(),"Window Manager",5,5);
Component(new WindowSetComponent(),"Window Set",4,5);
Component(new WindowOverrideComponent(),"Window Override",6,3);
Component(new OpaqueManagerComponent(),"Opaque Manager",5,5);
Component(new OpaqueSetComponent(),"Opaque Set",4,5);
Component(new OpaqueOverrideComponent(),"Opaque Override",4,2);
var constructionSetComponent=new ConstructionSetComponent();
Check(constructionSetComponent.Params.Input.Count==15,"Construction Set exposes addressed envelope override inputs",constructionSetComponent.Params.Input.Count.ToString());
Check(constructionSetComponent.Params.Input[12].Name=="Opaque Overrides"&&constructionSetComponent.Params.Input[13].Name=="Window Overrides","Construction Set override input names");

var model=BuildModel();

var winSetDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,"SOUTH_BLINDS").WithInput(2,new object[]{"W02"});
new WindowSetComponent().TestSolve(winSetDa);
var winSet=(EawWindowSet)winSetDa.Data[0]!;
Check(winSet.OpeningIds.SequenceEqual(new[]{"W02"}),"Window Set resolves stable OpeningId");
Check(winSet.Windows.Single().ZoneId=="Z01","Window Set preserves analytical zone ownership");
Check(Math.Abs(winSet.Windows.Single().WidthMetres!.Value-1.0)<1e-12&&Math.Abs(winSet.Windows.Single().HeightMetres!.Value-2.0)<1e-12,"Window Set preserves analytical opening width/height without native geometry registry");
var allWinSetDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,"ALL_WINDOWS");
new WindowSetComponent().TestSolve(allWinSetDa);
var allWinSet=(EawWindowSet)allWinSetDa.Data[0]!;
Check(allWinSet.OpeningIds.Count==0,
    "Window Set empty selector resolves zero analytical windows",string.Join(",",allWinSet.OpeningIds));
var invertedAllWinSetDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,"ALL_WINDOWS").WithInput(3,true);
new WindowSetComponent().TestSolve(invertedAllWinSetDa);
var invertedAllWinSet=(EawWindowSet)invertedAllWinSetDa.Data[0]!;
Check(invertedAllWinSet.OpeningIds.Count==3&&invertedAllWinSet.OpeningIds.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"W01","W02","W03"}),
    "Window Set explicitly selects all analytical windows only via Invert=true on an empty selection",string.Join(",",invertedAllWinSet.OpeningIds));

var opaqueSetDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,"OLD_WALL").WithInput(2,new object[]{"B-WALL"});
new OpaqueSetComponent().TestSolve(opaqueSetDa);
var opaqueSet=(EawOpaqueSet)opaqueSetDa.Data[0]!;
Check(opaqueSet.BoundaryIds.SequenceEqual(new[]{"B-WALL"}),"Opaque Set resolves stable BoundaryId");
Check(opaqueSet.Surfaces.Single().Role==BoundaryRole.Wall,"Opaque Set keeps analytical role");

var source=new EpbSourceReference("STAGE_G2_FIXTURE",null,EvidenceStatus:EpbSourceEvidenceStatus.Derived);
var wallDefault=Opaque("Wall Default",0.30,source);
var wallOld=Opaque("Wall Old",1.20,source);
var roofDefault=Opaque("Roof Default",0.20,source);
var windowDefault=Window("Window New",1.0,0.55,source);
var windowOld=Window("Window Old",2.5,0.62,source);
var fixedShade=new EawFixedShading("Declared shading H=.8 C=.7","FS",false){Data=new EawFixedShadingData("DECLARED",0,0,0,0.8,0.7){NormativeFactorResolutionReady=true,FactorResolutionStatus="DECLARED"}};
var solar=new EawSolarProtection("External blind automatic gTot=.20","SP",false){Data=new EawSolarProtectionData("AUTOMATIC","EXTERNAL_BLIND","","",0.20,IVANCALC.Eaw.Core.Model.ShadingControlMode.NormativeAutomatic){PropertySource="TEST",UsesDefaultProperties=false}};

var woDa=new GH_TestDataAccess().WithInput(0,winSet).WithInput(1,windowOld).WithInput(2,fixedShade).WithInput(3,solar).WithInput(4,10).WithInput(5,true);
new WindowOverrideComponent().TestSolve(woDa);
var windowOverride=(EawWindowOverride)woDa.Data[0]!;
Check(windowOverride.AdaptiveElementIds.SequenceEqual(new[]{"WIN:W02"}),"Window Override exports ISO 52016-1/Part3 target IDs");
Check(((IEnumerable<object?>)woDa.Data[1]!).Select(x=>x?.ToString()).Contains("WIN:W02"),"Window Override target list output");

var ooDa=new GH_TestDataAccess().WithInput(0,opaqueSet).WithInput(1,wallOld).WithInput(2,5).WithInput(3,true);
new OpaqueOverrideComponent().TestSolve(ooDa);
var opaqueOverride=(EawOpaqueOverride)ooDa.Data[0]!;
Check(opaqueOverride.Target.BoundaryIds.Single()=="B-WALL","Opaque Override remains boundary-addressed");

var csDa=new GH_TestDataAccess()
    .WithInput(0,model)
    .WithInput(1,wallDefault)
    .WithInput(2,roofDefault)
    .WithInput(9,windowDefault)
    .WithInput(12,opaqueOverride)
    .WithInput(13,windowOverride);
constructionSetComponent.TestSolve(csDa);
var assignment=(EawConstructionAssignment)csDa.Data[0]!;
Check(assignment.ResolvedOpaqueOverridesByBoundaryId.Count==1,"Construction Context materializes one addressed opaque override");
Check(assignment.ResolvedWindowOverridesByOpeningId.Count==1,"Construction Context materializes one addressed window override");
Check(assignment.ResolveOpaque(EawConstructionRole.ExternalWall,"B-WALL").ShortName=="Wall Old","selected wall gets override construction");
Check(assignment.ResolveOpaque(EawConstructionRole.Roof,"B-ROOF").ShortName=="Roof Default","unselected roof inherits Construction Set default");
Check(assignment.ResolveWindow("W02").ShortName=="Window Old","selected window gets override construction");
Check(assignment.ResolveWindow("W01").ShortName=="Window New","unselected window inherits default construction");
var resolvedWindowOv=assignment.WindowOverride("W02")!;
Check(Math.Abs(resolvedWindowOv.FixedShadingFactorHeating!.Value-0.8)<1e-12&&Math.Abs(resolvedWindowOv.FixedShadingFactorCooling!.Value-0.7)<1e-12,"declared fixed-shading factors remain opening-owned");
Check(resolvedWindowOv.SolarProtectionType=="EXTERNAL_BLIND"&&resolvedWindowOv.SolarProtectionControl=="AUTOMATIC","solar-protection authoring remains opening-owned");
Check(((string)csDa.Data[3]!).Contains("Opaque addressed overrides: 1")&&((string)csDa.Data[3]!).Contains("Window addressed overrides: 1"),"Construction Set report exposes addressed overrides");

// Direct core conflict semantics: equal-priority contradictory assignments fail closed.
var wallRole=EawResolvedEpbModelMaterializer.ResolveRole(model.Boundaries.Single(x=>x.BoundaryId=="B-WALL"));
var aw1=AssignedOpaque(wallOld,wallRole,"OLD-A");
var aw2=AssignedOpaque(Opaque("Wall Different",0.80,source),wallRole,"OLD-B");
var conflict=false;
try{_=ConstructionAssignmentMaterializer.Create(model,new[]{AssignedOpaque(wallDefault,EawConstructionRole.ExternalWall,"WALL"),AssignedOpaque(roofDefault,EawConstructionRole.Roof,"ROOF")},AssignedWindow(windowDefault),opaqueOverrides:new[]{new EawOpaqueEnvelopeOverride("B-WALL",aw1,2),new EawOpaqueEnvelopeOverride("B-WALL",aw2,2)});}catch(InvalidOperationException){conflict=true;}
Check(conflict,"equal-priority contradictory opaque overrides fail closed");

var high=ConstructionAssignmentMaterializer.Create(model,new[]{AssignedOpaque(wallDefault,EawConstructionRole.ExternalWall,"WALL"),AssignedOpaque(roofDefault,EawConstructionRole.Roof,"ROOF")},AssignedWindow(windowDefault),opaqueOverrides:new[]{new EawOpaqueEnvelopeOverride("B-WALL",aw1,1),new EawOpaqueEnvelopeOverride("B-WALL",aw2,2)});
Check(high.ResolveOpaque(EawConstructionRole.ExternalWall,"B-WALL").ShortName=="OLD-B","higher-priority opaque override wins deterministically");

if(failures.Count>0){foreach(var f in failures)Console.Error.WriteLine(f);Environment.Exit(1);}Console.WriteLine($"STAGE G G2 ENVELOPE MANAGERS / OVERRIDES PASS: {checks} checks");

static BuildingModelSnapshot BuildModel()=>new()
{
    ModelId="G2-MODEL",IsValid=true,
    Zones=new[]{new ZoneRecord{ZoneId="Z01",BuildingId="B1",StoreyId="S1",ExternalKey="Office 01",LevelIndex=0,ComponentIndex=0,FloorAreaM2=30,VolumeM3=90,BoundaryIds=new[]{"B-WALL","B-ROOF"},OpeningIds=new[]{"W01","W02","W03"}}},
    Boundaries=new[]{
        new BoundaryRecord{BoundaryId="B-WALL",BuildingId="B1",StoreyId="S1",ZoneId="Z01",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=30,OpeningAreaM2=6,NetOpaqueAreaM2=24,TiltDegrees=90,AzimuthDegrees=180,PrimaryOrientation=OrientationSector.S,OpeningIds=new[]{"W01","W02","W03"},SurfaceElementIds=new[]{"SE-WALL"}},
        new BoundaryRecord{BoundaryId="B-ROOF",BuildingId="B1",StoreyId="S1",ZoneId="Z01",Role=BoundaryRole.Roof,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=30,OpeningAreaM2=0,NetOpaqueAreaM2=30,TiltDegrees=0,AzimuthDegrees=0,PrimaryOrientation=OrientationSector.Horizontal,SurfaceElementIds=new[]{"SE-ROOF"}}
    },
    Openings=new[]{
        new OpeningRecord{OpeningId="W01",BuildingId="B1",StoreyId="S1",ZoneId="Z01",HostBoundaryId="B-WALL",SurfaceElementId="SE-W01",AreaM2=2,TiltDegrees=90,AzimuthDegrees=180},
        new OpeningRecord{OpeningId="W02",BuildingId="B1",StoreyId="S1",ZoneId="Z01",HostBoundaryId="B-WALL",SurfaceElementId="SE-W02",AreaM2=2,WidthM=1.0,HeightM=2.0,TiltDegrees=90,AzimuthDegrees=180},
        new OpeningRecord{OpeningId="W03",BuildingId="B1",StoreyId="S1",ZoneId="Z01",HostBoundaryId="B-WALL",SurfaceElementId="SE-W03",AreaM2=2,TiltDegrees=90,AzimuthDegrees=180}
    },Validation=Array.Empty<ValidationMessage>()
};

static EawOpaqueConstruction Opaque(string name,double u,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer(name+"-L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source){DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction(name,name,new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(u,source);var k=0.20*1800*900;
    var mass=new EawMassDistributionResolution("D",Iso52016MassDistributionClass.D,"TEST",k,0.20,-1,"N/A",0,0,0,1,"fixture");
    var d=new EawOpaqueConstructionData(name,"TEST",Array.Empty<EawMaterialLayerData>(),u,"TEST",0.20){EpbConstruction=c,EpbThermalPerformance=perf,ThermalTransmittanceSourceKind=EpbThermalTransmittanceSourceKind.ProjectOverride,MassDistribution=mass,ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin=k,HeatCapacitySource="TEST",SupportsIso52016HourlyOpaqueRoute=true};
    return new EawOpaqueConstruction(name,EawFingerprint.Of(new{name,u}),false){Data=d};
}
static EawWindowConstruction Window(string name,double u,double g,EpbSourceReference source)
{
    var perf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,u,null,null,u,u,0.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var d=new EawWindowConstructionData(name,"TEST",u,g,0.70,0.70,"TEST"){EpbThermalPerformance=perf,ThermalTransmittanceSourceKind=EpbThermalTransmittanceSourceKind.ProjectOverride};
    return new EawWindowConstruction(name,EawFingerprint.Of(new{name,u,g}),false){Data=d};
}
static EawAssignedOpaqueConstruction AssignedOpaque(EawOpaqueConstruction c,EawConstructionRole role,string shortName)
{
    var d=c.Data!;return new(role,shortName,d.EpbConstruction,d.EpbThermalPerformance!,d.MassDistribution!.ResolvedClass,EawLayerAuthoringDirection.ExteriorToInterior,d.SurfaceColourClass,d.SolarAbsorptance,role==EawConstructionRole.Roof?"Outdoors":"Outdoors",d.EpbThermalPerformance!.Source,d.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin,d.HeatCapacitySource);
}
static EawAssignedWindowConstruction AssignedWindow(EawWindowConstruction w){var d=w.Data!;return new(EawConstructionRole.Window,d.Name,d.EpbThermalPerformance!,d.SolarEnergyTransmittance,d.VisibleTransmittance,d.EffectiveGlazingFraction,"Outdoors",d.EpbThermalPerformance!.Source);}
static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source){var rc=1.0/u-0.17;var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,rc,1.0/u,u,0,u);return new EpbConstructionThermalPerformance("FIX",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<string>());}
