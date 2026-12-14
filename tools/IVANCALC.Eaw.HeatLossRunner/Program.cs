using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.HeatLossRunner <project.json> <reference|site> [result.json]");
    return 2;
}

try
{
    var project = EawJson.DeserializeProject(File.ReadAllText(args[0]));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var geometry = new B8110GeometryCalculator().Calculate(prepared);
    if (geometry.Result is null) return WriteFailure(geometry.Diagnostics);

    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry.Result);
    if (transmission.Result is null) return WriteFailure(transmission.Diagnostics);

    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var ventilation = new B8110VentilationConductanceCalculator(profiles).Calculate(prepared, geometry.Result);
    if (ventilation.Result is null) return WriteFailure(ventilation.Diagnostics);

    var basis = args[1].Equals("reference", StringComparison.OrdinalIgnoreCase)
        ? ClimateBasis.Reference
        : args[1].Equals("site", StringComparison.OrdinalIgnoreCase)
            ? ClimateBasis.Site
            : throw new ArgumentException("Climate basis must be 'reference' or 'site'.");
    var climateRequest = basis == ClimateBasis.Reference
        ? new ClimateServiceRequest(basis, null, null)
        : new ClimateServiceRequest(
            basis,
            project.Location.CadastralCommunityNumber,
            project.Location.ElevationMetres);
    var climate = new At2025ClimateService(repository).Resolve(climateRequest);

    var calculation = new B8110MonthlyHeatLossCalculator(profiles).Calculate(
        prepared,
        climate,
        transmission.Result,
        ventilation.Result,
        MonthlyHeatLossCalculationOptions.Default);
    foreach (var diagnostic in calculation.Diagnostics)
        Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
    if (calculation.Result is null) return 1;

    var json = JsonSerializer.Serialize(calculation.Result, EawJson.CreateOptions());
    if (args.Length == 3) File.WriteAllText(args[2], json);
    else Console.WriteLine(json);
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    return 3;
}

static int WriteFailure(IEnumerable<IVANCALC.Eaw.Core.Diagnostics.Diagnostic> diagnostics)
{
    foreach (var diagnostic in diagnostics)
        Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
    return 1;
}
