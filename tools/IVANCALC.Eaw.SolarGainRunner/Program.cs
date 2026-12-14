using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Serialization;

if (args.Length == 0)
{
    PrintUsage();
    return 2;
}

try
{
    var projectPath = Path.GetFullPath(args[0]);
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);

    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();

    var basis = HasFlag("--site") ? ClimateBasis.Site : ClimateBasis.Reference;
    var climateRequest = new ClimateServiceRequest(
        basis,
        basis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
        basis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
        surfaces);
    var climate = new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(climateRequest);

    var method = ResolvePermanentShadingMethod();
    var detailed = ReadJsonArray<DetailedPermanentShadingInput>(ReadOption("--detailed-input"));
    var opaque = ReadJsonArray<OpaqueSolarGainInput>(ReadOption("--opaque-input"));
    var additional = ReadJsonArray<ZoneAdditionalSolarGainTransfer>(ReadOption("--additional-input"));

    if (method == PermanentShadingFactorMethod.DetailedTables12To14 && detailed.Count == 0)
        throw new ArgumentException("--detailed requires --detailed-input <file.json>.");

    var options = new SolarHeatGainCalculationOptions(
        method,
        IncludeOpaqueCoolingGains: !HasFlag("--exclude-opaque"),
        IncludeAdditionalTransfers: !HasFlag("--exclude-additional"),
        RequireClimateSurfaceForEveryOutdoorTransparentElement: !HasFlag("--allow-missing-surface"));

    var calculation = new B8110SolarHeatGainCalculator().Calculate(
        prepared,
        climate,
        detailed,
        opaque,
        additional,
        options);

    foreach (var diagnostic in calculation.Diagnostics)
        Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");

    if (calculation.Result is null)
        return 1;

    var json = JsonSerializer.Serialize(calculation.Result, EawJson.CreateOptions());
    var output = ReadOption("--output");
    if (output is null)
        Console.WriteLine(json);
    else
        File.WriteAllText(Path.GetFullPath(output), json + Environment.NewLine);
    return 0;
}
catch (Exception exception) when (exception is IOException or JsonException or ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine($"ERROR: {exception.Message}");
    return 2;
}

PermanentShadingFactorMethod ResolvePermanentShadingMethod()
{
    var selected = new[] { "--prepared", "--detailed", "--simplified" }.Where(HasFlag).ToArray();
    if (selected.Length > 1)
        throw new ArgumentException("Select only one permanent-shading method.");
    if (selected.Contains("--detailed", StringComparer.OrdinalIgnoreCase))
        return PermanentShadingFactorMethod.DetailedTables12To14;
    if (selected.Contains("--simplified", StringComparer.OrdinalIgnoreCase))
        return PermanentShadingFactorMethod.SimplifiedSection93122;
    return PermanentShadingFactorMethod.PreparedProjectFactors;
}

IReadOnlyList<T> ReadJsonArray<T>(string? path)
{
    if (path is null)
        return Array.Empty<T>();
    var value = JsonSerializer.Deserialize<T[]>(File.ReadAllText(Path.GetFullPath(path)), EawJson.CreateOptions());
    return value ?? throw new JsonException($"Input file '{path}' contains JSON null.");
}

bool HasFlag(string name) => args.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));

string? ReadOption(string name)
{
    var index = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    if (index < 0)
        return null;
    if (index + 1 >= args.Length)
        throw new ArgumentException($"Option '{name}' requires a value.");
    return args[index + 1];
}

void PrintUsage()
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.SolarGainRunner <project.json> [--reference|--site]");
    Console.Error.WriteLine("       [--prepared|--detailed|--simplified] [--detailed-input <file.json>]");
    Console.Error.WriteLine("       [--opaque-input <file.json>] [--additional-input <file.json>]");
    Console.Error.WriteLine("       [--exclude-opaque] [--exclude-additional] [--allow-missing-surface]");
    Console.Error.WriteLine("       [--output <result.json>]");
}
