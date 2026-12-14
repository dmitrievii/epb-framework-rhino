using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;

var failures = new List<string>();
var checks = 0;
void Check(bool ok, string name, string? detail=null){checks++; if(!ok) failures.Add($"{name}: {detail}");}

var defs=EawWorkflowBuilder.Definitions;
Check(defs.Count==8,"eight task workflows",$"count={defs.Count}");
Check(defs.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==defs.Count,"workflow ids unique");
Check(defs.All(x=>EawWorkflowBuilder.Validate(x).IsValid),"all structural definitions valid",string.Join(" | ",defs.Select(x=>$"{x.Id}:{string.Join(';',EawWorkflowBuilder.Validate(x).Errors)}")));
Check(defs.All(x=>!x.Name.Contains("Advanced",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("Hourly Full",StringComparison.OrdinalIgnoreCase)&&!x.Name.Equals("Standard",StringComparison.OrdinalIgnoreCase)),"legacy selector names absent");
try{EawWorkflowBuilder.Resolve("Advanced"); failures.Add("Advanced selector should be rejected");}catch(ArgumentException){checks++;}
try{EawWorkflowBuilder.Resolve("Hourly Full"); failures.Add("Hourly Full selector should be rejected");}catch(ArgumentException){checks++;}
try{EawWorkflowBuilder.Resolve("Standard"); failures.Add("Standard selector should be rejected");}catch(ArgumentException){checks++;}

foreach (var workflowId in new[] { "AT2025_ENERGIEAUSWEIS", "HOURLY_BUILDING_SIMULATION" })
{
    var workflow = EawWorkflowBuilder.Resolve(workflowId);
    Check(workflow.Nodes.Any(n => n.Key == "export" && n.ComponentId == "eaw.result.export.v3" && n.Terminal),
        $"{workflowId} owns a new Result Export terminal");
    Check(workflow.Links.Any(l => l.From == "model" && l.Output == "EPB Model" && l.To == "export" && l.Input == "Model")
          && workflow.Links.Any(l => l.From == "calculate" && l.Output == "Result" && l.To == "export" && l.Input == "Result"),
        $"{workflowId} wires Result and original Model into export");
    Check(!workflow.Nodes.Any(n => n.ComponentId.Contains("trace-settings", StringComparison.OrdinalIgnoreCase)),
        $"{workflowId} does not auto-create Trace Settings");
}
var externalDef=EawWorkflowBuilder.Resolve("EXTERNAL_RAYTRACING");
Check(externalDef.Nodes.Any(x=>x.Key=="external-solar"&&x.ComponentId=="external.ivancalc-solar-radiation"),"EXTERNAL_RAYTRACING owns optional cross-library Solar Radiation node");
Check(externalDef.Links.Any(x=>x.From=="exchange"&&x.Output=="Targets"&&x.To=="external-solar"&&x.Input=="targets"),"EXTERNAL_RAYTRACING wires exchange Targets to Solar Radiation targets");
Check(externalDef.Links.Any(x=>x.From=="exchange"&&x.Output=="Context"&&x.To=="external-solar"&&x.Input=="context"),"EXTERNAL_RAYTRACING wires exchange Context to Solar Radiation context");
Check(externalDef.Links.Any(x=>x.From=="external-solar"&&x.Output=="results"&&x.To=="solar"&&x.Input=="External Results"),"EXTERNAL_RAYTRACING wires external results directly to Solar Irradiation");
Check(externalDef.Links.Any(x=>x.From=="constructions"&&x.Output=="Construction Context"&&x.To=="exchange"&&x.Input=="Construction Context"),"EXTERNAL_RAYTRACING supplies construction-owned parametric shading to exchange placement");

foreach(var def in defs)
{
    var doc=new GH_Document();
    try
    {
        var count=EawWorkflowBuilder.Create(def,doc,new System.Drawing.PointF(0,0));
        Check(count==def.Nodes.Count,$"{def.Id} count",$"returned={count}; expected={def.Nodes.Count}");
        Check(doc.Objects.Count==def.Nodes.Count,$"{def.Id} document object count",$"objects={doc.Objects.Count}");
        Check(doc.Objects.OfType<GH_Component>().All(x=>x.Exposure!=GH_Exposure.hidden),$"{def.Id} no hidden components");
        Check(!doc.Objects.OfType<EawProjectLocationComponent>().Any(),$"{def.Id} no Project Location compatibility component");
        Check(!doc.Objects.OfType<EawProjectModelComponent>().Any(),$"{def.Id} no Project Model compatibility component");
        Check(!doc.Objects.OfType<ConstructionAssignmentComponent>().Any(),$"{def.Id} no Construction Assignment compatibility component");
        Check(!doc.Objects.OfType<ResolvedEpbModelComponent>().Any(),$"{def.Id} no Resolved EPB Model compatibility component");
        Check(!doc.Objects.OfType<HourlySystemContextComponent>().Any(),$"{def.Id} no Systems Context compatibility component");
        Check(!doc.Objects.OfType<EpbThermalBalanceComponent>().Any(),$"{def.Id} no Thermal Balance compatibility component");
        foreach(var link in def.Links)
        {
            var fromNode=def.Nodes.Single(x=>x.Key==link.From);
            var toNode=def.Nodes.Single(x=>x.Key==link.To);
            var from=doc.Objects.OfType<GH_Component>().Single(x=>x.Attributes?.Pivot.X==fromNode.X && x.Attributes?.Pivot.Y==fromNode.Y);
            var to=doc.Objects.OfType<GH_Component>().Single(x=>x.Attributes?.Pivot.X==toNode.X && x.Attributes?.Pivot.Y==toNode.Y);
            var output=from.Params.Output.FirstOrDefault(x=>string.Equals(x.Name,link.Output,StringComparison.OrdinalIgnoreCase)||string.Equals(x.NickName,link.Output,StringComparison.OrdinalIgnoreCase));
            var input=to.Params.Input.FirstOrDefault(x=>string.Equals(x.Name,link.Input,StringComparison.OrdinalIgnoreCase)||string.Equals(x.NickName,link.Input,StringComparison.OrdinalIgnoreCase));
            Check(output is not null && input is not null && input.Sources.Contains(output),$"{def.Id} wire {link.From}.{link.Output}->{link.To}.{link.Input}");
        }
    }
    catch(Exception ex){failures.Add($"{def.Id} creation threw: {ex}");}
}


foreach(var def in defs)
{
    var component=new EawCreateWorkflowComponent();
    var da=new GH_TestDataAccess().WithInput(0,true).WithInput(1,def.Id);
    component.TestSolve(da);
    var outputCount=da.Data.TryGetValue(1,out var countObj) && countObj is int c ? c : -1;
    Check(outputCount==def.Nodes.Count,$"{def.Id} component output count",$"output={outputCount} expected={def.Nodes.Count}");
    var report=da.Data.TryGetValue(0,out var reportObj) ? reportObj?.ToString() ?? string.Empty : string.Empty;
    Check(report.Contains(def.Name,StringComparison.Ordinal),$"{def.Id} component report names workflow",report);
}

var at = EawWorkflowBuilder.Resolve("AT2025_ENERGIEAUSWEIS");
Check(at.Nodes.Any(n=>n.Key=="h5050"&&n.Terminal)&&at.Links.Any(l=>l.From=="calculate"&&l.To=="h5050"&&l.Input=="Result"),"HF2 H5050 Results permanently wired in AT2025 workflow");
using(var catalogue=System.Text.Json.JsonDocument.Parse(IVANCALC.Eaw.Grasshopper.Runtime.ValidationCatalogue.Read("catalogue.json")))
{
    var rows=catalogue.RootElement.GetProperty("cases").EnumerateArray().ToArray();
    Check(rows.Length==44&&rows.Select(x=>x.GetProperty("case").GetString()).Distinct().Count()==44,"HF2 embedded historical catalogue: 44 unique cases");
}
var validation=IVANCALC.Eaw.Grasshopper.Runtime.ValidationCatalogue.ReplayGas();
Check(validation.Status=="PASS"&&validation.Values==864&&validation.States==12,"HF2 embedded managed gas golden regression",System.Text.Json.JsonSerializer.Serialize(validation));
Console.WriteLine("HF2_GOLDEN "+System.Text.Json.JsonSerializer.Serialize(validation));
var exportDir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"IVANCALC_HF2_TEST_"+Guid.NewGuid().ToString("N"));
try{IVANCALC.Eaw.Grasshopper.Runtime.ValidationCatalogue.Export(exportDir);Check(File.Exists(Path.Combine(exportDir,"264-state-production-qualification.csv"))&&File.ReadLines(Path.Combine(exportDir,"264-state-production-qualification.csv")).Count()==265,"HF2 export preserves 264 state rows");}
finally{Directory.Delete(exportDir,true);}
try{IVANCALC.Eaw.Grasshopper.Runtime.ValidationCatalogue.Read("../secret");failures.Add("HF2 path escape allowed");}catch(ArgumentException){checks++;}

if(failures.Count>0){Console.Error.WriteLine("WORKFLOW TASK TESTS FAILED\n"+string.Join("\n",failures));return 1;}
Console.WriteLine($"WORKFLOW TASK TESTS PASS {checks}/{checks}");
foreach(var d in defs) Console.WriteLine($"{d.Id}: {d.Nodes.Count} nodes / {d.Links.Count} links");
return 0;
