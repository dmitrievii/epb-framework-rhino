using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.EnergyIndicatorRunner <project.json> <reference|site> [--output <result.json>]");
    return 2;
}

try
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.GetFullPath(args[0])));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    if (!prepared.IsReadyForCalculation) return WriteDiagnostics(prepared.Validation.Diagnostics);

    var basis = args[1].Equals("reference", StringComparison.OrdinalIgnoreCase)
        ? ClimateBasis.Reference
        : args[1].Equals("site", StringComparison.OrdinalIgnoreCase)
            ? ClimateBasis.Site
            : throw new ArgumentException("Climate basis must be 'reference' or 'site'.");

    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var geometryCalculation = new B8110GeometryCalculator().Calculate(prepared);
    if (geometryCalculation.Result is null) return WriteDiagnostics(geometryCalculation.Diagnostics);
    var geometry = geometryCalculation.Result;
    var transmissionCalculation = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry);
    if (transmissionCalculation.Result is null) return WriteDiagnostics(transmissionCalculation.Diagnostics);
    var transmission = transmissionCalculation.Result;

    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
        basis,
        basis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
        basis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
        surfaces));

    var ventilationCalculation = new B8110VentilationConductanceCalculator(profiles).Calculate(prepared, geometry);
    if (ventilationCalculation.Result is null) return WriteDiagnostics(ventilationCalculation.Diagnostics);
    var ventilation = ventilationCalculation.Result;
    var heatLossCalculation = new B8110MonthlyHeatLossCalculator(profiles).Calculate(prepared, climate, transmission, ventilation);
    if (heatLossCalculation.Result is null) return WriteDiagnostics(heatLossCalculation.Diagnostics);
    var internalCalculation = new B8110InternalHeatGainCalculator(profiles).Calculate(prepared);
    if (internalCalculation.Result is null) return WriteDiagnostics(internalCalculation.Diagnostics);
    var solarCalculation = new B8110SolarHeatGainCalculator().Calculate(prepared, climate);
    if (solarCalculation.Result is null) return WriteDiagnostics(solarCalculation.Diagnostics);
    var totalGainCalculation = new B8110TotalHeatGainCalculator(profiles).Calculate(
        prepared,
        climate,
        transmission,
        internalCalculation.Result,
        solarCalculation.Result,
        new TotalHeatGainCalculationOptions(
            HeatingTransmissionGainPolicy.PrintedSignedEquationTerm,
            InternalGainScenarioBasis.ScenarioAdjusted,
            true));
    if (totalGainCalculation.Result is null) return WriteDiagnostics(totalGainCalculation.Diagnostics);
    var storageCalculation = new B8110ThermalStorageCalculator().Calculate(prepared, transmission, ventilation);
    if (storageCalculation.Result is null) return WriteDiagnostics(storageCalculation.Diagnostics);
    var monthlyCalculation = new B8110MonthlyDemandCalculator().Calculate(
        prepared,
        heatLossCalculation.Result,
        totalGainCalculation.Result,
        storageCalculation.Result,
        MonthlyDemandCalculationOptions.Default with
        {
            CoolingBalancePolicy = CoolingDemandBalancePolicy.Iso52016Reconciled,
        });
    if (monthlyCalculation.Result is null) return WriteDiagnostics(monthlyCalculation.Diagnostics);

    var externalCalculation = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(
        prepared,
        climate,
        geometry,
        transmission,
        solarCalculation.Result);
    if (externalCalculation.Result is null) return WriteDiagnostics(externalCalculation.Diagnostics);

    var indicatorCalculation = new B8110EnergyIndicatorCalculator().Calculate(
        prepared,
        geometry,
        transmission,
        monthlyCalculation.Result,
        externalCalculation.Result);
    if (indicatorCalculation.Result is null) return WriteDiagnostics(indicatorCalculation.Diagnostics);

    var payload = new
    {
        Indicators = indicatorCalculation.Result,
        MonthlyDemand = monthlyCalculation.Result,
        ExternalCoolingDemand = externalCalculation.Result,
        Diagnostics = indicatorCalculation.Diagnostics,
    };
    var json = JsonSerializer.Serialize(payload, EawJson.CreateOptions());
    var output = ReadOption("--output");
    if (output is null) Console.WriteLine(json);
    else File.WriteAllText(Path.GetFullPath(output), json + Environment.NewLine);
    return 0;
}
catch (Exception exception) when (exception is IOException or JsonException or ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine($"ERROR: {exception.Message}");
    return 2;
}

string? ReadOption(string name)
{
    var index = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    if (index < 0) return null;
    if (index + 1 >= args.Length) throw new ArgumentException($"Option '{name}' requires a value.");
    return args[index + 1];
}

static int WriteDiagnostics(IEnumerable<IVANCALC.Eaw.Core.Diagnostics.Diagnostic> diagnostics)
{
    foreach (var diagnostic in diagnostics)
        Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
    return 1;
}
