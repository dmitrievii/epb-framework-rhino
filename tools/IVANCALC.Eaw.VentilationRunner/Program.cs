using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.VentilationRunner <project.json> [result.json]");
    return 2;
}

var project = EawJson.DeserializeProject(File.ReadAllText(args[0]));
var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
var geometry = new B8110GeometryCalculator().Calculate(prepared);
if (geometry.Result is null)
{
    foreach (var diagnostic in geometry.Diagnostics) Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
    return 1;
}

var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var calculation = new B8110VentilationConductanceCalculator(profiles).Calculate(prepared, geometry.Result);
foreach (var diagnostic in calculation.Diagnostics) Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
if (calculation.Result is null) return 1;

var json = JsonSerializer.Serialize(calculation.Result, EawJson.CreateOptions());
if (args.Length == 2) File.WriteAllText(args[1], json);
else Console.WriteLine(json);
return 0;
