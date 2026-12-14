using System.Drawing;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.BuildingCreator.Core;

var failures=new List<string>();
void Check(bool ok,string name,string detail=""){if(!ok)failures.Add(name+": "+detail);}
double[] V(double x)=>Enumerable.Repeat(x,12).ToArray();
EawZonePhysicalBalanceData Z(string id,double factor)=>new(
 ZoneId:id, ZoneName:id, GrossFloorAreaSquareMetres:100*factor, VolumeCubicMetres:300*factor,
 HeatingDemand:V(10*factor), CoolingDemand:V(2*factor),
 InternalGainsHeating:V(3), InternalGainsCooling:V(3), SolarGainsHeating:V(4), SolarGainsCooling:V(5),
 TotalGainsHeating:V(7), TotalGainsCooling:V(8), UtilizationFactorHeating:V(.7), UtilizationFactorCooling:V(.2), CoolingCorrectionFactor:V(.8),
 WallTransmissionHeating:V(.1), RoofTransmissionHeating:V(.15), GroundTransmissionHeating:V(.9), ExteriorFloorTransmissionHeating:V(0), TransparentTransmissionHeating:V(1), OtherOpaqueTransmissionHeating:V(.5), ThermalBridgeTransmissionHeating:V(.7), VentilationTransmissionHeating:V(.2), InfiltrationTransmissionHeating:V(.8),
 WallTransmissionCooling:V(.1), RoofTransmissionCooling:V(.15), GroundTransmissionCooling:V(.9), ExteriorFloorTransmissionCooling:V(0), TransparentTransmissionCooling:V(1), OtherOpaqueTransmissionCooling:V(.5), ThermalBridgeTransmissionCooling:V(.7), VentilationTransmissionCooling:V(.2), InfiltrationTransmissionCooling:V(.8));
var surfaces=new[]{
 new EawSurfacePhysicalBalanceData("S1","Z1","Wall",20,0,90,V(2),V(.5),V(0),V(.1)),
 new EawSurfacePhysicalBalanceData("S2","Z1","Window",5,90,90,V(1),V(.3),V(.8),V(1.2)),
 new EawSurfacePhysicalBalanceData("S3","Z2","Roof",30,0,0,V(3),V(.6),V(0),V(.2)),
};
var physical=new EawPhysicalAnalysisData(new[]{Z("Z1",1),Z("Z2",2)},Array.Empty<EawOrientationBucketData>(),0,0,"exact split","test"){Surfaces=surfaces};
var scenario=new EawScenarioResultData("Real_SK",H5050ScenarioKind.RealSiteClimate,true,"",300,new Dictionary<string,EawMetricSeriesData>(),Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),true,"test");
var data=new EawCalculationResultData("test","m","c","Completed",DateTimeOffset.UtcNow,true,false,"NonResidentialBuilding","NewBuilding",new[]{scenario},new EawSourceClosureData(true,"Complete",Array.Empty<EawModuleClosureData>(),Array.Empty<string>(),""),Array.Empty<EawDiagnosticEntry>(),"test"){PhysicalAnalysis=physical};
var result=new EawResult("test","fp",false){Data=data};

var model=new BuildingModelSnapshot
{
    ModelId="MODEL_VIEW", IsValid=true,
    Zones=new[]{
        new ZoneRecord{ZoneId="Z1",BuildingId="B",FloorAreaM2=100,VolumeM3=300},
        new ZoneRecord{ZoneId="Z2",BuildingId="B",FloorAreaM2=200,VolumeM3=600}},
    SurfaceElements=new[]{
        new SurfaceElementRecord{SurfaceElementId="S1",ZoneId="Z1",AreaM2=20},
        new SurfaceElementRecord{SurfaceElementId="S2",ZoneId="Z1",AreaM2=5},
        new SurfaceElementRecord{SurfaceElementId="S3",ZoneId="Z2",AreaM2=30}}
};

var zoneDa=ViewerData(model,new EawResultGoo(result),new EawEnergyViewSettings(DisplayMode:"Zone",Metric:"Heating demand",Period:"Annual",Month:1,Normalization:"Per floor area",RangeMode:"Auto",Palette:"Thermal",LegendSteps:7,ReversePalette:false,Transparency:.18,ShowLabels:true,ShowLegend:true,Preview:true));
new Energy3DViewerComponent().TestSolve(zoneDa);
Check(zoneDa.Data.TryGetValue(1,out var zid)&&Count(zid)==2,"zone IDs","Expected 2 values");
Check(zoneDa.Data.TryGetValue(2,out var zv)&&Count(zv)==2,"zone values","Expected 2 values");
Check(zoneDa.Data.TryGetValue(4,out var zl)&&Count(zl)==7,"legend steps","Expected 7 labels");
if(zv is System.Collections.IEnumerable ze){var vals=ze.Cast<object>().Select(Convert.ToDouble).ToArray();Check(vals.All(x=>Math.Abs(x-1.2)<1e-9),"zone normalization","Annual 120/100 and 240/200 = 1.2 kWh/(m2a)");}

var surfDa=ViewerData(model,new EawResultGoo(result),new EawEnergyViewSettings(DisplayMode:"Surface",Metric:"Transmission losses — heating",Period:"Monthly",Month:1,Normalization:"Per surface area",RangeMode:"Auto",Palette:"Diverging",LegendSteps:5,ReversePalette:false,Transparency:.1,ShowLabels:false,ShowLegend:true,Preview:true));
new Energy3DViewerComponent().TestSolve(surfDa);
Check(surfDa.Data.TryGetValue(1,out var sid)&&Count(sid)==3,"surface IDs","Expected 3 values");
Check(surfDa.Data.TryGetValue(2,out var sv)&&Count(sv)==3,"surface values","Expected 3 values");
Check(surfDa.Data.TryGetValue(4,out var sl)&&Count(sl)==5,"surface legend","Expected 5 labels");


var buildingDa=ViewerData(model,new EawResultGoo(result),new EawEnergyViewSettings(DisplayMode:"Building",Metric:"Heating demand",Period:"Annual",Month:1,Normalization:"Per floor area",RangeMode:"Auto",Palette:"Thermal",LegendSteps:6,ReversePalette:false,Transparency:.18,ShowLabels:false,ShowLegend:true,Preview:true));
new Energy3DViewerComponent().TestSolve(buildingDa);
Check(buildingDa.Data.TryGetValue(1,out var bid)&&Count(bid)==1,"building IDs","Expected one aggregate building value in stub mode");
if(buildingDa.Data.TryGetValue(2,out var bv) && bv is System.Collections.IEnumerable be){var vals=be.Cast<object>().Select(Convert.ToDouble).ToArray();Check(vals.Length==1&&Math.Abs(vals[0]-1.2)<1e-9,"building normalization","Annual (120+240)/(100+200) = 1.2 kWh/(m2a)");}

var workflowDoc=new GH_Document();
var atDef=EawWorkflowBuilder.Resolve("AT2025_ENERGIEAUSWEIS");
var count=EawWorkflowBuilder.Create(atDef,workflowDoc,new PointF(0,0));
Check(count==atDef.Nodes.Count,"workflow count",$"Expected {atDef.Nodes.Count}, got {count}");
Check(!workflowDoc.Objects.OfType<EawProfileZoneUseComponent>().Any(),"AT workflow no legacy Zone Use","Indoor Conditions owns use authoring.");
Check(!workflowDoc.Objects.OfType<EawCalculateValidateModelComponent>().Any(),"AT workflow no standalone Validate","Calculate performs route validation.");
Check(!workflowDoc.Objects.OfType<EawResultScenarioSelectorComponent>().Any(),"AT workflow no standalone Scenario Selector","Phase 6.11 moved scenario selection into Energy Charts for the quick AT workflow.");
Check(!workflowDoc.Objects.OfType<EawResultSummaryComponent>().Any(),"AT workflow no standalone Result Summary","Phase 6.10 moved Summary Indicators into Energy Charts; the manual Result Summary component remains independently available.");
Check(!workflowDoc.Objects.OfType<EawResultComplianceComponent>().Any(),"AT workflow no standalone Compliance","Compliance is exposed through the selected scenario / Summary Indicators instead of a duplicate quick-workflow branch.");
var atCharts=workflowDoc.Objects.OfType<EnergyChartsComponent>().SingleOrDefault();
Check(atCharts is not null,"AT workflow has Energy Charts","Charts own scenario selection and summary indicators in the current task workflow.");
if(atCharts is not null)
{
 Check(atCharts.Params.Input.Any(x=>x.Name=="Scenario"),"AT Charts owns Scenario selector","Expected Energy Charts Scenario input.");
 Check(atCharts.Params.Input.Single(x=>x.Name=="Result").Sources.Count==1,"AT Charts result link","Calculate Result must feed Energy Charts directly.");
}
var viewer=workflowDoc.Objects.OfType<Energy3DViewerComponent>().SingleOrDefault();
Check(viewer is not null,"workflow viewer","Energy 3D Viewer must be auto-created");
if(viewer is not null)
{
 Check(viewer.Params.Input.Count==17,"viewer integrated-settings contract",$"Expected 17 inputs (Model, Result + 15 integrated settings), got {viewer.Params.Input.Count}");
 Check(viewer.Params.Input[0].Sources.Count==1,"viewer model link","Zone Generator Building Model -> Viewer");
 Check(viewer.Params.Input[1].Sources.Count==1,"viewer result link","Calculate -> Viewer Result");
 Check(!viewer.Params.Input.Any(x=>x.Name=="View Settings"),"viewer legacy settings socket removed","Standalone View Settings is fully merged; no redundant socket remains.");
 Check(viewer.Params.Input.Any(x=>x.Name=="Display Mode") && viewer.Params.Input.Any(x=>x.Name=="Metric") && viewer.Params.Input.Any(x=>x.Name=="Preview"),"viewer owns integrated settings","Expected former View Settings controls directly on Energy 3D Viewer.");
 Check(!workflowDoc.Objects.OfType<EnergyViewSettingsComponent>().Any(),"workflow no standalone View Settings","Repair6 merged View Settings into Energy 3D Viewer; legacy component remains hidden for old .gh files only.");
}

if(failures.Count>0){Console.Error.WriteLine("PHASE 6.4 TESTS FAILED\n"+string.Join("\n",failures));return 1;}
Console.WriteLine("PHASE 6.4 3D ENERGY VISUALIZATION / DIAGNOSTIC VIEWER TESTS PASS");
Console.WriteLine("Zone annual/monthly maps=PASS; surface maps=PASS; legend=PASS; auto-workflow=PASS");
return 0;

static GH_TestDataAccess ViewerData(object model, object result, EawEnergyViewSettings settings)
{
    settings=settings.Normalize();
    var da=new GH_TestDataAccess().WithInput(0,model).WithInput(1,result)
        .WithInput(2,settings.DisplayMode).WithInput(3,settings.Metric).WithInput(4,settings.Period).WithInput(5,settings.Month)
        .WithInput(6,settings.Normalization).WithInput(7,settings.RangeMode).WithInput(10,settings.Palette).WithInput(11,settings.LegendSteps)
        .WithInput(12,settings.ReversePalette).WithInput(13,settings.Transparency).WithInput(14,settings.ShowLabels).WithInput(15,settings.ShowLegend).WithInput(16,settings.Preview);
    if(settings.LegendMinimum is { } min) da.WithInput(8,min);
    if(settings.LegendMaximum is { } max) da.WithInput(9,max);
    return da;
}

static int Count(object? o)=>o is System.Collections.IEnumerable e?e.Cast<object>().Count():0;
