#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Text.Json;
using System.Security.Cryptography;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using Rhino;
using Rhino.Geometry;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit, UI-thread-only validation action. No active canvas mutation or production dispatch changes.</summary>
public static class NativeWorkflow
{
    private static bool _running;
    private static readonly JsonSerializerOptions Json = new(){WriteIndented=true};
    public static void ExportCatalogue()
    {
        try { var path=ValidationCatalogue.NewEvidenceDirectory();ValidationCatalogue.Export(path);RhinoApp.WriteLine("REF16C catalogue (historical REF13Q-HF3 comparison inventory): "+path);System.Windows.Forms.MessageBox.Show(path,"Validation catalogue"); }
        catch(Exception ex){RhinoApp.WriteLine(ex.ToString());System.Windows.Forms.MessageBox.Show(ex.Message,"Catalogue export failed");}
    }
    public static void Run(bool selfTest)
    {
        if(_running)return;
        _running=true;
        var path=ValidationCatalogue.NewEvidenceDirectory();
        var evidence=new Dictionary<string,object?>{{"stage",ValidationCatalogue.NativeQualificationStage},{"status","FAIL"},{"scope",selfTest?"Managed golden replay and one native residential gas workflow":"Create one native residential gas example"},{"goldenFixtureStage",ValidationCatalogue.Stage},{"full44Replay",false},{"strictStatutoryAdmission",false}};
        GH_Document? document=null,reopened=null;
        try
        {
            Directory.CreateDirectory(path);
            var assembly=typeof(NativeWorkflow).Assembly;
            evidence["assembly"]=assembly.FullName;evidence["assemblySha256"]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))).ToLowerInvariant();
            evidence["rhinoVersion"]=RhinoApp.Version.ToString();evidence["runtime"]=Environment.Version.ToString();
            evidence["assemblyLocation"]=assembly.Location;
            if(selfTest){evidence["nativeHost"]=CheckHost();evidence["managedGoldenRegression"]=ValidationCatalogue.ReplayGas();}
            var rhino=RhinoDoc.ActiveDoc??throw new InvalidOperationException("Open a Rhino document first.");
            // Portable file contains metre coordinates and is only qualified in a metre document.
            if(rhino.ModelUnitSystem!=UnitSystem.Meters)throw new InvalidOperationException("Use a new Rhino document with metre units for this example. The current model is not modified.");
            evidence["unitSystem"]=rhino.ModelUnitSystem.ToString();
            using var cacheScope=EnergyAssessmentWorker.BeginValidationCacheIsolation();
            document=new GH_Document{Enabled=true};
            var zone=Add(document,new ZoneGeneratorComponent(),300,180);
            var climate=Add(document,new ClimateComponent(),300,620);
            var manager=Add(document,new ZoneManagerComponent(),710,180);
            var constructions=Add(document,new ConstructionSetComponent(),710,620);
            var model=Add(document,new EpbModelComponent(),1160,310);
            var calculate=Add(document,new EawCalculateCompleteComponent(),1520,310);
            var report=Add(document,new H5050ProductionReportComponent(),1910,310);
            var geometry=new Param_Brep();geometry.SetPersistentData(new GH_Brep(new BoundingBox(new Point3d(0,0,0),new Point3d(10,10,3)).ToBrep()));
            Source(document,geometry,zone,"Buildings","10 × 10 × 3 m test building",0,180);
            Text(document,zone,"WindowMode","Manual",0,250);
            Text(document,zone,"PreviewMode","Off",0,300);
            Text(document,manager,"Preview View","None",430,250);
            Text(document,zone,"ZoneMode","AutomaticFromBuildings",0,350);
            Bool(document,zone,"Run",true,0,400);
            Number(document,zone,"StoreyHeights",3,0,450);
            Text(document,climate,"Mode","AT_NORMATIVE",0,620);
            var kg=new Param_Integer();kg.SetPersistentData(new GH_Integer(ResidentialExample.CadastralCommunity));Source(document,kg,climate,"Cadastral Community","Cadastral Community",0,670);
            Number(document,climate,"Elevation",ResidentialExample.Elevation,0,720);
            // Explicit monthly equipment owns site NAT. Leave optional Climate NAT disconnected.
            var roles=new[]{EawConstructionRole.ExternalWall,EawConstructionRole.Roof,EawConstructionRole.GroundFloor,EawConstructionRole.GroundWall,EawConstructionRole.InternalWall,EawConstructionRole.InterzoneFloor,EawConstructionRole.FloorOverOutdoorAir,EawConstructionRole.FloorOverUnconditionedSpace};
            for(int i=0;i<roles.Length;i++)Text(document,constructions,constructions.Params.Input[i+1].Name,OpaquePresetLibrary.ForRole(roles[i])[1].Token,400,620+i*44);
            Bool(document,constructions,"QA Preview",false,400,1000);
            Link(zone,"Model",manager,"Building Model");Link(zone,"Model",constructions,"Building Model");Link(zone,"Model",model,"Building Model");Link(climate,"Climate",model,"Climate");Link(constructions,"Construction Context",model,"Constructions");Link(manager,"Assignment Plan",model,"Assignment Plan");Link(model,"EPB Model",calculate,"Model");Link(calculate,"Result",report,"Result");
            Text(document,calculate,"Calculation Model","MONTHLY",1200,520);
            Text(document,calculate,"Performance Mode","OFF",1200,620);
            var run=new Param_Boolean();run.SetPersistentData(new GH_Boolean(false));Source(document,run,calculate,"Run","Run Calculate",1200,570);
            document.NewSolution(true);
            evidence["initialPlan"]=Read<EawZoneAssignmentPlan>(manager,0).Rows.Select(x=>new{x.ZoneId,x.UseProfileId}).ToArray();
            manager.SetMode("Functional");manager.ActivateSet("Default");manager.SetProfile("WG_1_2");
            manager.SetMode("Systems");manager.ActivateSet("Default");manager.SetSystemService("Cooling","NOT_INSTALLED");manager.SetSystemService("Heating","NOT_INSTALLED");manager.SetSystemService("Ventilation","NATURAL");
            document.NewSolution(true);
            var plan=Read<EawZoneAssignmentPlan>(manager,0);
            if(plan.IsPlaceholder||plan.Rows.Count!=1||plan.Rows[0].UseProfileId!="WG_1_2")throw new InvalidOperationException("Single residential zone authoring did not resolve.");
            var selection=ResidentialExample.Equipment(plan);
            var saved=InstalledEquipmentAuthoring.Serialize(selection);
            manager.SetInstalledMonthlyEquipment(saved);
            document.NewSolution(true);
            var attached=Read<EawZoneAssignmentPlan>(manager,0);
            Require(attached.InstalledPhysicalSelection is not null,"Saved physical equipment not bound.");
            var originalModel=Read<EawModel>(model,0);
            ResidentialExample.RequireOwner(originalModel);
            evidence["designTemperatureOwnership"]=new{climate=originalModel.ClimateContext!.DeclaredSiteDesignTemperatureCelsius,equipment=originalModel.InstalledCatalogInputs!.SiteDesignOutdoorTemperatureCelsius,owner="Installed physical equipment"};
            evidence["authoredPlan"]=attached.Rows.Select(x=>new{x.ZoneId,x.UseProfileId}).ToArray();
            evidence["authoringDiagnostics"]=originalModel.AuthoringDiagnostics;
            evidence["physicalOwner"]=EawFingerprint.Of(attached.InstalledPhysicalSelection!);
            var archiveFile=Path.Combine(path,"ResidentialGas.gh");
            // Save with Run=false. No unexpected calculation is triggered merely by opening the example.
            Save(document,archiveFile);evidence["exampleFile"]=archiveFile;evidence["archiveSha256"]=HashFile(archiveFile);
            if(selfTest)
            {
                evidence["phase"]="first-calculation";
                run.SetPersistentData(new GH_Boolean(true));run.ExpireSolution(false);document.NewSolution(true);
                RequireNoErrors(document);
                var before=Read<EawResult>(calculate,0).Data??throw new InvalidOperationException("Calculate did not return data.");
                ResidentialExample.RequireCurrentResult(before,Read<EawModel>(model,0));
                var beforeReport=CheckReport(before,report);
                Require(!before.WasCacheHit,"Isolated first calculation reused a production cache entry.");
                evidence["firstCalculation"]=before.Status;
                File.WriteAllText(Path.Combine(path,"before-states.csv"),H5050ProductionReporting.StateCsv(beforeReport));
                File.WriteAllText(Path.Combine(path,"before-requirements.csv"),H5050ProductionReporting.RequirementCsv(beforeReport));
                // Reopen the Run=false archive; only the test explicitly activates the second calculation.
                evidence["phase"]="archive-reopen";
                var archive=new GH_Archive();Require(archive.ReadFromFile(archiveFile),"GH archive reopen failed.");
                reopened=new GH_Document{Enabled=true};Require(archive.ExtractObject(reopened,"Definition"),"GH archive extraction failed.");
                T Reopened<T>(Guid id) where T:class => reopened!.Objects.Single(x=>x.InstanceGuid==id) as T??throw new InvalidOperationException("Reopened object identity/type mismatch.");
                var rm=Reopened<ZoneManagerComponent>(manager.InstanceGuid);var rmodel=Reopened<EpbModelComponent>(model.InstanceGuid);var rc=Reopened<EawCalculateCompleteComponent>(calculate.InstanceGuid);var rr=Reopened<H5050ProductionReportComponent>(report.InstanceGuid);var rrun=Reopened<Param_Boolean>(run.InstanceGuid);
                reopened.NewSolution(true);
                var restoredPlan=Read<EawZoneAssignmentPlan>(rm,0);
                Require(restoredPlan.InstalledPhysicalSelection is not null&&EawFingerprint.Of(restoredPlan.InstalledPhysicalSelection)==(string)evidence["physicalOwner"]!,"Saved equipment changed after archive reopen.");
                ResidentialExample.RequireOwner(Read<EawModel>(rmodel,0));
                Require(Read<EawResult>(rc,0).Data?.Status=="NotRun","Reopened Run=false example unexpectedly calculated.");
                evidence["phase"]="reopened-calculation";
                rrun.SetPersistentData(new GH_Boolean(true));rrun.ExpireSolution(false);reopened.NewSolution(true);
                RequireNoErrors(reopened);
                var after=Read<EawResult>(rc,0).Data??throw new InvalidOperationException("Reopened Calculate returned no data.");
                ResidentialExample.RequireCurrentResult(after,Read<EawModel>(rmodel,0));
                var afterReport=CheckReport(after,rr);
                File.WriteAllText(Path.Combine(path,"after-states.csv"),H5050ProductionReporting.StateCsv(afterReport));
                File.WriteAllText(Path.Combine(path,"after-requirements.csv"),H5050ProductionReporting.RequirementCsv(afterReport));
                int count=0;
                foreach(var s in before.Scenarios){var t=after.Scenarios.Single(x=>x.CoreScenario==s.CoreScenario);Require(s.Metrics.Keys.ToHashSet().SetEquals(t.Metrics.Keys),"Metric keys changed after reopen.");foreach(var kv in s.Metrics){Require(kv.Value.Values.SequenceEqual(t.Metrics[kv.Key].Values),"Monthly series changed after reopen: "+kv.Key);count+=kv.Value.Values.Count;}}
                Require(H5050ProductionReporting.StateCsv(beforeReport)==H5050ProductionReporting.StateCsv(afterReport)&&H5050ProductionReporting.RequirementCsv(beforeReport)==H5050ProductionReporting.RequirementCsv(afterReport),"Report changed after reopen.");
                evidence["monthlyValuesIdentical"]=count;evidence["populatedArchiveRoundtrip"]="PASS";evidence["sixStates"]=6;evidence["reopenedCacheHit"]=after.WasCacheHit;evidence["nativeFreshCalculationAfterReopen"]=!after.WasCacheHit;
                Require(!after.WasCacheHit,"Reopened calculation reused cache; fresh calculation not qualified.");
                evidence["artifactHashes"]=new[]{"ResidentialGas.gh","before-states.csv","after-states.csv","before-requirements.csv","after-requirements.csv"}.ToDictionary(n=>n,n=>HashFile(Path.Combine(path,n)),StringComparer.Ordinal);
                evidence["phase"]="complete";evidence["status"]="PASS";
            }
            else evidence["status"]="EXAMPLE_CREATED_NOT_CALCULATED";
        }
        catch(Exception ex){evidence["exception"]=ex.ToString();}
        finally
        {
            try{if(document is not null)evidence["componentMessages"]=Messages(document);if(reopened is not null)evidence["reopenedComponentMessages"]=Messages(reopened);}
            catch(Exception ex){evidence["diagnosticError"]=ex.Message;}
            try{document?.Dispose();reopened?.Dispose();}catch(Exception ex){evidence["cleanupError"]=ex.Message;}
            try{Directory.CreateDirectory(path);File.WriteAllText(Path.Combine(path,"native-workflow.json"),JsonSerializer.Serialize(evidence,Json));}catch(Exception ex){RhinoApp.WriteLine("Evidence write failed: "+ex);}
            _running=false;
        }
        var message="REF16C: "+evidence["status"]+"\n"+path;RhinoApp.WriteLine(message);System.Windows.Forms.MessageBox.Show(message,"Production validation");
    }
    private static object CheckHost()
    {
        var a=typeof(NativeWorkflow).Assembly;
        Require(Environment.Version.Major>=8,"Rhino must use .NET 8 or later.");
        Require(!a.GetReferencedAssemblies().Any(x=>x.Name?.StartsWith("IVANCALC.",StringComparison.Ordinal)==true),"Native monolith references another IVANCALC assembly.");
        var canonical=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Grasshopper","Libraries","IVANCALC.Eaw","IVANCALC.Eaw.gha");
        Require(string.Equals(Path.GetFullPath(a.Location),Path.GetFullPath(canonical),StringComparison.OrdinalIgnoreCase),"Unexpected installed assembly path.");
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(a.Location)));
        Require(string.Equals(File.ReadAllText(canonical+".sha256").Trim(),digest,StringComparison.OrdinalIgnoreCase),"Installed checksum mismatch.");
        using var receipt=JsonDocument.Parse(File.ReadAllText(canonical+".build-perf.json"));
        Require(receipt.RootElement.GetProperty("stage").GetString()==ValidationCatalogue.NativeQualificationStage&&string.Equals(receipt.RootElement.GetProperty("sha256").GetString(),digest,StringComparison.OrdinalIgnoreCase),"REF16C build receipt mismatch.");
        Require(receipt.RootElement.GetProperty("candidateStatus").GetString()=="NATIVE_BUILD_AND_METADATA_PASS"&&receipt.RootElement.GetProperty("mode").GetString()=="Qualification","Native build qualification receipt missing.");
        var sourceHash=receipt.RootElement.GetProperty("sourceSha256").GetString();var rosterHash=receipt.RootElement.GetProperty("rosterSha256").GetString();
        Require(IsSha256(sourceHash)&&IsSha256(rosterHash),"Native build manifest hashes missing.");
        Require(AppDomain.CurrentDomain.GetAssemblies().Count(x=>x.GetName().Name==a.GetName().Name)==1,"Duplicate loaded EAW assembly.");
        using var locked=JsonDocument.Parse(ValidationCatalogue.Read("component-roster.json"));
        var expected=locked.RootElement.GetProperty("concreteComponentTypes").EnumerateArray().Select(e=>e.GetString()!.Replace("ZoneGeneratorWorkflowStubComponent","ZoneGeneratorComponent")).ToHashSet(StringComparer.Ordinal);
        var actual=a.GetTypes().Where(t=>!t.IsAbstract&&typeof(GH_Component).IsAssignableFrom(t)).ToArray();
        Require(expected.SetEquals(actual.Select(t=>t.FullName!)),"Native host type inventory mismatch.");
        var ids=new HashSet<Guid>();var errors=new List<string>();var count=0;
        foreach(var t in actual){
            if(t.FullName!.EndsWith(".ExternalSolarRadiationMissingComponent",StringComparison.Ordinal)){Require(!t.IsPublic&&t.GetConstructor(new[]{typeof(string)}) is not null&&t.GetConstructor(Type.EmptyTypes) is null,"Internal fallback contract mismatch.");continue;}
            try{var c=(GH_Component)(Activator.CreateInstance(t)??throw new InvalidOperationException("Instantiation failed."));Require(t.IsPublic&&ids.Add(c.ComponentGuid)&&global::Grasshopper.Instances.ComponentServer.EmitObjectProxy(c.ComponentGuid) is not null,"Missing proxy or duplicate GUID.");count++;}catch(Exception ex){errors.Add(t.FullName+": "+ex.Message);}
        }
        Require(errors.Count==0&&count==140,"Native component registration failed: "+string.Join("; ",errors));
        return new{status="PASS",types=actual.Length,registered=count,internalFallback=1,sourceSha256=sourceHash,rosterSha256=rosterHash};
    }
    private static string HashFile(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    private static bool IsSha256(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private static void RequireNoErrors(GH_Document d)
    {
        var errors=d.Objects.OfType<GH_Component>().SelectMany(c=>c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Select(m=>c.Name+": "+m)).ToArray();
        Require(errors.Length==0,"Current native component errors: "+string.Join("; ",errors));
    }
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    private static T Add<T>(GH_Document d,T c,float x,float y) where T:GH_Component{c.CreateAttributes();c.Attributes.Pivot=new PointF(x,y);d.AddObject(c,false);return c;}
    private static IGH_Param Port(IEnumerable<IGH_Param> ports,string name)=>ports.Single(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
    private static void Link(GH_Component a,string output,GH_Component b,string input)=>Port(b.Params.Input,input).AddSource(Port(a.Params.Output,output));
    private static void Source(GH_Document d,IGH_Param p,GH_Component c,string input,string name,float x,float y){p.Name=name;p.NickName=name;p.CreateAttributes();p.Attributes.Pivot=new PointF(x,y);d.AddObject(p,false);Port(c.Params.Input,input).AddSource(p);}
    private static void Text(GH_Document d,GH_Component c,string input,string value,float x,float y){var p=new Param_String();p.SetPersistentData(new GH_String(value));Source(d,p,c,input,input,x,y);}
    private static void Number(GH_Document d,GH_Component c,string input,double value,float x,float y){var p=new Param_Number();p.SetPersistentData(new GH_Number(value));Source(d,p,c,input,input,x,y);}
    private static void Bool(GH_Document d,GH_Component c,string input,bool value,float x,float y){var p=new Param_Boolean();p.SetPersistentData(new GH_Boolean(value));Source(d,p,c,input,input,x,y);}
    private static T Read<T>(GH_Component c,int index){var items=c.Params.Output[index].VolatileData.AllData(true).ToArray();if(items.Length==1){if(items[0] is T direct)return direct;if(items[0] is GH_ObjectWrapper w&&w.Value is T wrapped)return wrapped;if(items[0].ScriptVariable() is T value)return value;}throw new InvalidOperationException(c.Name+" output "+index+" missing expected "+typeof(T).Name+"; count="+items.Length);}
    private static H5050ProductionReporting.Report CheckReport(EawCalculationResultData data,H5050ProductionReportComponent component){Require(data.SixStateProduction is {AllSixPublished:true}&&data.Scenarios.Count==6,"Six full comparative states not produced: "+string.Join("; ",data.Diagnostics.Select(x=>x.Message)));Require(data.Scenarios.All(s=>!s.AutomaticCompliance&&new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq"}.All(k=>s.Metrics.TryGetValue(k,out var v)&&v.Values.Count==12&&v.Values.All(double.IsFinite))),"Missing/nonfinite required monthly indicators or unexpected compliance.");var r=Read<H5050ProductionReporting.Report>(component,0);Require(r.States.Count==6&&r.RkRequirement is not null&&r.States.All(s=>!s.AutomaticCompliance),"H5050 report missing state or independent requirement.");return r;}
    private static void Save(GH_Document doc,string file){var a=new GH_Archive();Require(a.AppendObject(doc,"Definition"),"GH archive append failed.");Require(a.WriteToFile(file,false,false),"GH archive write failed.");}
    private static object Messages(GH_Document d)=>d.Objects.OfType<GH_Component>().Select(c=>new{name=c.Name,errors=c.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToArray(),warnings=c.RuntimeMessages(GH_RuntimeMessageLevel.Warning).ToArray()}).ToArray();
}
#endif
