using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

// Expected wire names are the frozen CLEAN C call-site catalogue, not computed from the new assembly.
using var doc = JsonDocument.Parse(File.ReadAllText(args[0]));
var rows=doc.RootElement.EnumerateArray().ToArray();
var names=new HashSet<string>(StringComparer.Ordinal);var wires=new HashSet<string>(StringComparer.Ordinal);
int checks=0;
void Need(bool c,string name){if(!c)throw new InvalidOperationException(name);checks++;}
foreach(var row in rows){
    var wire=row.GetProperty("wireCode").GetString()!;
    var semantic=row.GetProperty("semanticName").GetString()!;
    Need(names.Add(semantic),"Duplicate semantic name: "+semantic);
    Need(wires.Add(wire),"Duplicate wire code: "+wire);
    var field=typeof(DiagnosticCodes).GetField(semantic, BindingFlags.Public|BindingFlags.Static);
    Need(field is not null && field.IsLiteral && Equals(field.GetRawConstantValue(),wire),"Wire constant mismatch: "+wire);
    Need(DiagnosticCodes.SemanticName(wire)==semantic,"Semantic lookup: "+wire);
    var resolved=(string)field!.GetRawConstantValue()!;
    Need(EawDiagnosticsFactory.Info(wire,"test","owner","path")==EawDiagnosticsFactory.Info(resolved,"test","owner","path"),"Information receipt changed: "+wire);
    Need(EawDiagnosticsFactory.Warning(wire,"test")==EawDiagnosticsFactory.Warning(resolved,"test"),"Warning receipt changed: "+wire);
    Need(EawDiagnosticsFactory.Error(wire,"test")==EawDiagnosticsFactory.Error(resolved,"test"),"Error receipt changed: "+wire);
}
Need(rows.Length==258,"Frozen catalogue count");
Need(DiagnosticCodes.SemanticName(DiagnosticCodes.NationalDiagnosticPrefix+"Example/Code")=="NationalDiagnosticPrefix/Example/Code","Dynamic prefix");
Need(DiagnosticCodes.SemanticName("UNREGISTERED-123")=="UNREGISTERED-123","Unknown code passthrough");
Need(DiagnosticCodes.IsVentilationAuthoringCode(DiagnosticCodes.VentilationAuthoringCoverageInvalid),"Ventilation family member");
Need(DiagnosticCodes.IsVentilationAuthoringCode("EAW-STAGEG-VENT-UNKNOWN"),"Ventilation future family member");
Need(!DiagnosticCodes.IsVentilationAuthoringCode(DiagnosticCodes.CalculationFailed),"Ventilation family false positive");
Console.WriteLine(JsonSerializer.Serialize(new{status="PASS",codes=rows.Length,checks}));
