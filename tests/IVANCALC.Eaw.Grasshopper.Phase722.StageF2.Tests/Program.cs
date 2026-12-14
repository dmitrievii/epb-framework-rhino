using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Normative;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var n=0; void R(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);n++;}
R(ReportHarmonization.ReportSchemaVersion=="2.0","schema version");
var raw=new[]{
    EawDiagnosticsFactory.Warning("TEST-UNRESOLVED","SOURCE-OPEN: product mapping unresolved."),
    EawDiagnosticsFactory.Error("TEST-UNSUPPORTED","This route is unsupported for hybrid airflow."),
    EawDiagnosticsFactory.Warning("TEST-DEPRECATED","DEPRECATED compatibility shim."),
    EawDiagnosticsFactory.Info("TEST-INFO","resolved informational row")
};
var normalized=ReportHarmonization.NormalizeDiagnostics(raw);
R(normalized.Count==4,"normalization count");
R(normalized.Single(x=>x.Code=="TEST-UNRESOLVED").Status==ReportHarmonization.StatusUnresolved,"unresolved state");
R(!string.IsNullOrWhiteSpace(normalized.Single(x=>x.Code=="TEST-UNRESOLVED").ResolutionHint),"unresolved hint");
R(normalized.Single(x=>x.Code=="TEST-UNSUPPORTED").Status==ReportHarmonization.StatusUnsupported,"unsupported state");
R(normalized.Single(x=>x.Code=="TEST-DEPRECATED").Status==ReportHarmonization.StatusDeprecated,"deprecated state");
R(normalized.Single(x=>x.Code=="TEST-INFO").Status==ReportHarmonization.StatusInfo,"info state");
R(ReportHarmonization.DiagnosticSummary(normalized).Contains("UNRESOLVED×1",StringComparison.Ordinal),"semantic summary");

var core=new Diagnostic("NORM-1",DiagnosticSeverity.Warning,"normative warning","OBJ","Path",
    new NormReference("EN ISO 52016-3","2017","6.5.2","(12)","34","C","test note"));
var converted=EawDiagnosticsFactory.FromCore(core);
R(converted.NormativeReference?.Contains("EN ISO 52016-3",StringComparison.Ordinal)==true,"normative document retained");
R(converted.NormativeReference?.Contains("table=34",StringComparison.Ordinal)==true,"normative table retained");
R(converted.NormativeReference?.Contains("annex=C",StringComparison.Ordinal)==true,"normative annex retained");

var provenance=new EawProvenanceEntry("Envelope","W1","U","DEFAULT","RESOLVED","EN ISO 6946")
{
    Edition="2023", Reference="clause=6; table=B.1", ItemId="WALL-01", LibraryId="AT2025", LibraryVersion="2026.08", Revision="3", Note="normative default"
};
var formatted=ReportHarmonization.Format(provenance);
foreach(var token in new[]{"scope=Envelope","object=W1","property=U","origin=DEFAULT","resolution=RESOLVED","source=EN ISO 6946","edition=2023","reference=clause=6; table=B.1","item=WALL-01","library=AT2025","version=2026.08","revision=3"})
    R(formatted.Contains(token,StringComparison.Ordinal),"provenance token "+token);

var bundle=EawDiagnosticsFactory.Build("F2",raw,new[]{provenance});
R(bundle.ReportSchemaVersion=="2.0","diagnostics report schema");
R(bundle.Provenance.Count==1,"diagnostics provenance attached");
R(bundle.Entries.All(x=>!string.IsNullOrWhiteSpace(x.Status)),"diagnostics states materialized");
R(bundle.Summary.Contains("states:",StringComparison.Ordinal),"diagnostics summary states");
R(!bundle.HasErrors==false,"error retained");

var closure=new EawSourceClosureData(true,"Complete",Array.Empty<EawModuleClosureData>(),new[]{"AT2025-H5057-ReconciledProduction-v1"},"source-closed");
var result=new EawCalculationResultData("test","model","calc","Completed",DateTimeOffset.UnixEpoch,true,false,"Residential","NewBuilding",Array.Empty<EawScenarioResultData>(),closure,normalized,"profile");
var fallback=ReportHarmonization.Collect(result);
R(fallback.Count==1,"result fallback provenance count");
R(fallback[0].SourceId=="AT2025-H5057-ReconciledProduction-v1","result profile provenance");
var explicitResult=result with { Provenance=new[]{provenance} };
R(ReportHarmonization.Collect(explicitResult).Single().SourceId=="EN ISO 6946","explicit result provenance wins");

var dep=ReportHarmonization.DeprecationMessage("Weather Data","Climate");
R(dep.Contains("DEPRECATED",StringComparison.Ordinal)&&dep.Contains("Climate",StringComparison.Ordinal),"deprecation message");
R(ReportHarmonization.CanonicalReplacement("eaw.system.building-systems")=="Systems","canonical replacement systems");
R(ReportHarmonization.CanonicalReplacement("unknown").Contains("production workflow",StringComparison.Ordinal),"canonical replacement fallback");
Console.WriteLine($"STAGE F F2 REPORTS / PROVENANCE / DIAGNOSTICS TESTS PASS: {n} checks");
