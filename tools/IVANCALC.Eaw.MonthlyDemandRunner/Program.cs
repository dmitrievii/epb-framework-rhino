using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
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
    PrintUsage();
    return 2;
}

try
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.GetFullPath(args[0])));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    if (!prepared.IsReadyForCalculation) return WriteDiagnostics(prepared.Validation.Diagnostics);

    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var geometry = new B8110GeometryCalculator().Calculate(prepared);
    if (geometry.Result is null) return WriteDiagnostics(geometry.Diagnostics);
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry.Result);
    if (transmission.Result is null) return WriteDiagnostics(transmission.Diagnostics);
    var ventilation = new B8110VentilationConductanceCalculator(profiles).Calculate(prepared, geometry.Result);
    if (ventilation.Result is null) return WriteDiagnostics(ventilation.Diagnostics);

    var basis = args[1].Equals("reference", StringComparison.OrdinalIgnoreCase)
        ? ClimateBasis.Reference
        : args[1].Equals("site", StringComparison.OrdinalIgnoreCase)
            ? ClimateBasis.Site
            : throw new ArgumentException("Climate basis must be 'reference' or 'site'.");
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
        basis,
        basis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
        basis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
        surfaces));

    RequireAtMostOne("--positive-heating-loss", "--literal-equation48");
    RequireAtMostOne("--positive-transmission-gain-audit", "--exclude-transmission-gain-audit");
    RequireAtMostOne("--validation-candidate-cooling", "--absolute-printed-cooling-audit");

    var heatLossPolicy = HasFlag("--positive-heating-loss")
        ? HeatingTransmissionBranchPolicy.PositiveLossOnly
        : HasFlag("--literal-equation48")
            ? HeatingTransmissionBranchPolicy.LiteralPrintedCondition
            : HeatingTransmissionBranchPolicy.SignedEquationAllMonths;
    var heatLosses = new B8110MonthlyHeatLossCalculator(profiles).Calculate(
        prepared,
        climate,
        transmission.Result,
        ventilation.Result,
        new MonthlyHeatLossCalculationOptions(heatLossPolicy, true));
    if (heatLosses.Result is null) return WriteDiagnostics(heatLosses.Diagnostics);

    var internalGains = new B8110InternalHeatGainCalculator(profiles).Calculate(prepared);
    if (internalGains.Result is null) return WriteDiagnostics(internalGains.Diagnostics);
    var solarGains = new B8110SolarHeatGainCalculator().Calculate(prepared, climate);
    if (solarGains.Result is null) return WriteDiagnostics(solarGains.Diagnostics);
    var gainPolicy = HasFlag("--positive-transmission-gain-audit")
        ? HeatingTransmissionGainPolicy.PositiveMagnitudeAuditOnly
        : HasFlag("--exclude-transmission-gain-audit")
            ? HeatingTransmissionGainPolicy.ExcludeTransmissionGainAuditOnly
            : HeatingTransmissionGainPolicy.PrintedSignedEquationTerm;
    var internalBasis = HasFlag("--normative-internal-gains")
        ? InternalGainScenarioBasis.NormativeOnly
        : InternalGainScenarioBasis.ScenarioAdjusted;
    var totalGains = new B8110TotalHeatGainCalculator(profiles).Calculate(
        prepared,
        climate,
        transmission.Result,
        internalGains.Result,
        solarGains.Result,
        new TotalHeatGainCalculationOptions(gainPolicy, internalBasis, true));
    if (totalGains.Result is null) return WriteDiagnostics(totalGains.Diagnostics);

    var storage = new B8110ThermalStorageCalculator().Calculate(
        prepared, transmission.Result, ventilation.Result, ThermalStorageCalculationOptions.Default);
    if (storage.Result is null) return WriteDiagnostics(storage.Diagnostics);

    var coolingPolicy = HasFlag("--validation-candidate-cooling")
        ? CoolingDemandBalancePolicy.Iso52016Reconciled
        : HasFlag("--absolute-printed-cooling-audit")
            ? CoolingDemandBalancePolicy.AbsolutePrintedMagnitudeAuditOnly
            : CoolingDemandBalancePolicy.PrintedLossMinusUtilizedGains;
    var equation95Policy = HasFlag("--equation95-zero-limit-audit")
        ? Equation95ZeroPolicy.ZeroDemandLimitAuditOnly
        : Equation95ZeroPolicy.RejectUndefined;
    var options = new MonthlyDemandCalculationOptions(coolingPolicy, equation95Policy, true, 1e-12);
    var calculation = new B8110MonthlyDemandCalculator().Calculate(
        prepared, heatLosses.Result, totalGains.Result, storage.Result, options);
    foreach (var diagnostic in calculation.Diagnostics)
        Console.Error.WriteLine($"{diagnostic.Severity}: {diagnostic.Code} {diagnostic.Message}");
    if (calculation.Result is null) return 1;

    var json = JsonSerializer.Serialize(calculation.Result, EawJson.CreateOptions());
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

bool HasFlag(string value) => args.Any(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));

void RequireAtMostOne(params string[] optionNames)
{
    var selected = optionNames.Where(HasFlag).ToArray();
    if (selected.Length > 1)
        throw new ArgumentException($"Options {string.Join(", ", selected)} are mutually exclusive.");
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

static void PrintUsage()
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.MonthlyDemandRunner <project.json> <reference|site>");
    Console.Error.WriteLine("       [--positive-heating-loss|--literal-equation48]");
    Console.Error.WriteLine("       [--normative-internal-gains]");
    Console.Error.WriteLine("       [--positive-transmission-gain-audit|--exclude-transmission-gain-audit]");
    Console.Error.WriteLine("       [--validation-candidate-cooling|--absolute-printed-cooling-audit]");
    Console.Error.WriteLine("       [--equation95-zero-limit-audit]");
    Console.Error.WriteLine("       [--output <result.json>]");
}
