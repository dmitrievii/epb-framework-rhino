using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: IVANCALC.Eaw.InternalGainRunner <project.json> [--beleb <kWh/m2a>] [--mu <0..1>] [--multiplier-audit] [--exclude-dhw] [--output <result.json>]");
    return 2;
}

var projectPath = Path.GetFullPath(args[0]);
var beleb = ReadDouble("--beleb");
var mu = ReadDouble("--mu") ?? 1.0;
var output = ReadText("--output");
var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
var lighting = beleb.HasValue
    ? project.UseZones.Select(z => new ZoneAnnualLightingEnergyInput(z.Id, beleb.Value, mu, "cli-prepared-lighting")).ToArray()
    : Array.Empty<ZoneAnnualLightingEnergyInput>();
var options = new InternalHeatGainCalculationOptions(
    args.Contains("--multiplier-audit", StringComparer.OrdinalIgnoreCase)
        ? LightingRoomLoadFactorPolicy.MultiplierAuditOnly
        : LightingRoomLoadFactorPolicy.PrintedDenominator,
    !args.Contains("--exclude-dhw", StringComparer.OrdinalIgnoreCase),
    true);
var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var calculation = new B8110InternalHeatGainCalculator(profiles).Calculate(prepared, lighting, options);
foreach (var diagnostic in calculation.Diagnostics)
    Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
if (calculation.Result is null) return 1;
var json = JsonSerializer.Serialize(calculation.Result, new JsonSerializerOptions { WriteIndented = true });
if (output is null) Console.WriteLine(json); else File.WriteAllText(Path.GetFullPath(output), json + Environment.NewLine);
return 0;

double? ReadDouble(string name)
{
    var i = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    if (i < 0) return null;
    if (i + 1 >= args.Length || !double.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
        throw new ArgumentException($"{name} requires an invariant-culture numeric value.");
    return value;
}
string? ReadText(string name)
{
    var i = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
