using System.Text.Json;

var root = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
var fixtureDirectory = Path.Combine(root, "validation", "B8110_6_2_2025");
var manifestPath = Path.Combine(fixtureDirectory, "manifest.json");
if (!File.Exists(manifestPath)) return Fail($"Manifest not found: {manifestPath}");
using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
var caseIds = manifest.RootElement.GetProperty("caseIds").EnumerateArray().Select(x => x.GetString()!).ToArray();
if (caseIds.Length != 8 || caseIds.Distinct(StringComparer.Ordinal).Count() != 8) return Fail("Expected eight unique fixture case IDs.");

var heatingVectors = 0;
var coolingVectors = 0;
var externalVectors = 0;
var monthlyValues = 0;
var annualValues = 0;
foreach (var caseId in caseIds)
{
    var path = Path.Combine(fixtureDirectory, caseId + ".json");
    if (!File.Exists(path)) return Fail($"Missing fixture {caseId}.");
    using var fixture = JsonDocument.Parse(File.ReadAllText(path));
    var rootElement = fixture.RootElement;
    if (rootElement.GetProperty("caseId").GetString() != caseId) return Fail($"Case ID mismatch in {caseId}.");
    var area = rootElement.GetProperty("inputContract").GetProperty("conditionedGrossFloorAreaSquareMetres").GetDouble();
    var volume = rootElement.GetProperty("inputContract").GetProperty("conditionedGrossVolumeCubicMetres").GetDouble();
    var heatingCases = rootElement.GetProperty("expected").GetProperty("heatingCases").EnumerateArray().ToArray();
    if (heatingCases.Length != 4) return Fail($"{caseId}: expected four heating cases.");
    for (var i = 0; i < heatingCases.Length; i++)
    {
        if (heatingCases[i].GetProperty("caseNumber").GetInt32() != i + 1) return Fail($"{caseId}: heating numbering.");
        var values = ReadMonthly(heatingCases[i], "monthlyHeatingDemandKWh", caseId);
        var annual = heatingCases[i].GetProperty("annualSpecificHeatingDemandKWhPerM2A").GetDouble();
        if (Math.Abs(values.Sum() / area - annual) > 0.011) return Fail($"{caseId}/H{i + 1}: rounded annual closure.");
        heatingVectors++; monthlyValues += 12; annualValues++;
    }
    var expected = rootElement.GetProperty("expected");
    if (expected.TryGetProperty("coolingDemand", out var cooling))
    {
        var values = ReadMonthly(cooling, "monthlyCoolingDemandKWh", caseId);
        var annual = cooling.GetProperty("annualSpecificCoolingDemandKWhPerM2A").GetDouble();
        if (Math.Abs(values.Sum() / area - annual) > 0.011) return Fail($"{caseId}/cooling: rounded annual closure.");
        coolingVectors++; monthlyValues += 12; annualValues++;
    }
    if (expected.TryGetProperty("externalCoolingDemand", out var external))
    {
        var items = external.EnumerateArray().ToArray();
        if (items.Length != 2) return Fail($"{caseId}: expected RK and SK external-cooling vectors.");
        foreach (var item in items)
        {
            var values = ReadMonthly(item, "monthlyExternalCoolingDemandKWh", caseId);
            var annual = item.GetProperty("annualSpecificExternalCoolingDemandKWhPerM3A").GetDouble();
            if (Math.Abs(values.Sum() / volume - annual) > 0.011) return Fail($"{caseId}/external: rounded annual closure.");
            externalVectors++; monthlyValues += 12; annualValues++;
        }
    }
}
if ((heatingVectors, coolingVectors, externalVectors, monthlyValues, annualValues) != (32, 2, 4, 456, 38))
    return Fail("Coverage counters do not match the normative fixture contract.");

Console.WriteLine("B 8110-6-2 validation fixture tests PASS");
Console.WriteLine("8 fixtures; 456 monthly values; 38 annual indicators.");
return 0;

static double[] ReadMonthly(JsonElement element, string property, string caseId)
{
    var values = element.GetProperty(property).EnumerateArray().Select(x => x.GetDouble()).ToArray();
    if (values.Length != 12 || values.Any(x => !double.IsFinite(x) || x < 0.0)) throw new InvalidDataException($"{caseId}/{property}: invalid monthly vector.");
    return values;
}

static int Fail(string message)
{
    Console.Error.WriteLine("FAIL: " + message);
    return 1;
}
