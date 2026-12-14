using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;

var failures=new List<string>();
void Check(bool ok,string name,string detail=""){if(!ok)failures.Add($"{name}: {detail}");}
var document=new GH_Document();
var def=EawWorkflowBuilder.Resolve("HOURLY_BUILDING_SIMULATION");
var count=EawWorkflowBuilder.Create(def,document,new System.Drawing.PointF(0,0));
Check(count==def.Nodes.Count && document.Objects.Count==def.Nodes.Count,"Hourly task count",$"returned={count}; objects={document.Objects.Count}");
Check(def.Nodes.Count==10,"Hourly task expected shape",$"nodes={def.Nodes.Count}");
Check(document.Objects.OfType<ClimateComponent>().Count()==1,"Climate present");
Check(!document.Objects.OfType<OpaqueConstructionComponent>().Any(),"Hourly task uses Construction Set role presets instead of empty Opaque Construction nodes");
Check(document.Objects.OfType<WindowConstructionComponent>().Count()==1,"Window Construction present");
Check(!document.Objects.OfType<SoilComponent>().Any() && !document.Objects.OfType<GroundOverrideComponent>().Any(),"hourly task keeps Soil/Ground Override out of the public workflow; ground is derived inside EPB Model");
Check(document.Objects.OfType<ConstructionSetComponent>().Count()==1,"Construction Set present");
Check(document.Objects.OfType<ZoneManagerComponent>().Count()==1,"Zone Manager present");
Check(!document.Objects.OfType<SystemsComponent>().Any(),"Hourly task uses Zone Manager Systems > Default instead of a duplicate standalone Systems node");
Check(document.Objects.OfType<EpbModelComponent>().Count()==1,"EPB Model present");
Check(document.Objects.OfType<EawCalculateCompleteComponent>().Count()==1,"Calculate present");
Check(document.Objects.OfType<ThermalBalanceResultsComponent>().Count()==1,"Thermal Balance Reader present");
Check(document.Objects.OfType<EnergyChartsComponent>().Count()==1,"Energy Charts present");
Check(!document.Objects.OfType<EnergyViewSettingsComponent>().Any() && document.Objects.OfType<Energy3DViewerComponent>().Count()==1,"3D result path present");
Check(!document.Objects.OfType<ConstructionAssignmentComponent>().Any(),"legacy Construction Assignment absent");
Check(!document.Objects.OfType<ResolvedEpbModelComponent>().Any(),"legacy Resolved EPB Model absent");
Check(!document.Objects.OfType<HourlySystemContextComponent>().Any(),"legacy Systems Context absent");
Check(!document.Objects.OfType<EpbThermalBalanceComponent>().Any(),"legacy Thermal Balance absent");
var model=document.Objects.OfType<EpbModelComponent>().Single();
var manager=document.Objects.OfType<ZoneManagerComponent>().Single();
Check(model.Params.Input.Single(x=>x.Name=="Assignment Plan").Sources.Contains(manager.Params.Output.Single(x=>x.Name=="Assignment Plan")),"Zone Manager Assignment Plan -> EPB Model");
Check(model.Params.Input.Select(x=>x.Name).SequenceEqual(new[]{"Climate","Building Model","Constructions","Assignment Plan"}),"EPB Model exact Hotfix24 inputs",string.Join(",",model.Params.Input.Select(x=>x.Name)));
var calculate=document.Objects.OfType<EawCalculateCompleteComponent>().Single();
Check(calculate.Params.Input.Any(x=>x.Name=="Calculation Model"),"Calculate exposes Calculation Model selector");
if(failures.Count>0){Console.Error.WriteLine("HOURLY BUILDING SIMULATION WORKFLOW TEST FAILED\n"+string.Join("\n",failures));return 1;}
Console.WriteLine($"HOURLY BUILDING SIMULATION WORKFLOW PASS: {count} components / {def.Links.Count} links");
return 0;
