using System.Text.Json;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Serialization;

if (args.Length == 0 || args.Contains("--help", StringComparer.OrdinalIgnoreCase))
{
    Console.WriteLine("Usage: IVANCALC.Eaw.ProjectValidator <project.json> [--strict] [--normalized-output <path>] [--diagnostics-json <path>]");
    return 0;
}

var inputPath = Path.GetFullPath(args[0]);
if (!File.Exists(inputPath))
{
    Console.Error.WriteLine($"ERROR: Project file not found: {inputPath}");
    return 2;
}

string? normalizedOutput = null;
string? diagnosticsOutput = null;
for (var i = 1; i < args.Length; i++)
{
    if (args[i].Equals("--normalized-output", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        normalizedOutput = Path.GetFullPath(args[++i]);
    else if (args[i].Equals("--diagnostics-json", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
        diagnosticsOutput = Path.GetFullPath(args[++i]);
}

try
{
    var project = EawJson.DeserializeProject(await File.ReadAllTextAsync(inputPath));
    var options = args.Contains("--strict", StringComparer.OrdinalIgnoreCase)
        ? EawProjectValidationOptions.Strict
        : new EawProjectValidationOptions();
    var prepared = EawProjectPreparationService.Prepare(project, options);

    foreach (var diagnostic in prepared.Validation.Diagnostics)
        Console.WriteLine($"{diagnostic.Severity,-11} {diagnostic.Code} {diagnostic.PropertyPath}: {diagnostic.Message}");

    Console.WriteLine($"Validation: {(prepared.Validation.IsValid ? "PASS" : "FAIL")}; errors={prepared.Validation.Errors.Count}; warnings={prepared.Validation.Warnings.Count}; information={prepared.Validation.Information.Count}");
    Console.WriteLine($"Canonical project SHA-256: {EawJson.ComputeCanonicalProjectSha256(prepared.Project)}");

    if (normalizedOutput is not null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(normalizedOutput) ?? ".");
        await File.WriteAllTextAsync(normalizedOutput, EawJson.SerializeProject(prepared.Project));
    }
    if (diagnosticsOutput is not null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(diagnosticsOutput) ?? ".");
        await File.WriteAllTextAsync(diagnosticsOutput, JsonSerializer.Serialize(prepared.Validation, EawJson.CreateOptions()));
    }
    return prepared.Validation.IsValid ? 0 : 1;
}
catch (Exception exception)
{
    Console.Error.WriteLine("ERROR: " + exception.Message);
    return 2;
}
