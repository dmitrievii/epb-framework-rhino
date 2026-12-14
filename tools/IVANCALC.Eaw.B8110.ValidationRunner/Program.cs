using System.Security.Cryptography;
using System.Text.Json;

var fixtureDirectory = ReadOption("--fixtures") ?? throw new ArgumentException("--fixtures <directory> is required.");
var candidatePath = ReadOption("--candidate") ?? throw new ArgumentException("--candidate <file> is required.");
var reportPath = ReadOption("--report") ?? "b8110-6-2-validation-report.json";
fixtureDirectory = Path.GetFullPath(fixtureDirectory);
candidatePath = Path.GetFullPath(candidatePath);
reportPath = Path.GetFullPath(reportPath);
if (!File.Exists(candidatePath)) { Console.Error.WriteLine($"Candidate result bundle not found: {candidatePath}"); return 20; }

var expected = LoadExpected(fixtureDirectory);
using var candidateDoc = JsonDocument.Parse(File.ReadAllText(candidatePath));
var candidateRoot = candidateDoc.RootElement;
var diagnosticOnly = candidateRoot.TryGetProperty("diagnosticOnly", out var diagnostic) && diagnostic.ValueKind == JsonValueKind.True;
var externalTransferMode = candidateRoot.TryGetProperty("externalTransferMode", out var mode) ? mode.GetString() : "unspecified";
// An expressly labelled diagnostic candidate must never be admitted by a release gate.
diagnosticOnly |= externalTransferMode == "diagnostic-nwg-pre2025-insulation";
var candidateId = candidateRoot.TryGetProperty("candidateId", out var id) ? id.GetString() : Path.GetFileNameWithoutExtension(candidatePath);
var policySet = candidateRoot.TryGetProperty("policySet", out var ps) ? ps.Clone() : default;
var candidateCases = candidateRoot.GetProperty("cases").EnumerateArray()
    .ToDictionary(x => x.GetProperty("caseId").GetString()!, x => x.Clone(), StringComparer.Ordinal);

var comparisons = new List<object>();
var structuralFailures = 0;
var monthlyFailures = 0;
var annualFailures = 0;
var monthlyChecks = 0;
var annualChecks = 0;
var maxMonthlyAbsDelta = 0.0;
var maxAnnualAbsDelta = 0.0;
var scenarioCount = 0;

foreach (var c in candidateCases.Values)
{
    scenarioCount += c.GetProperty("heatingCases").GetArrayLength();
    if (c.TryGetProperty("coolingDemand", out var cooling) && cooling.ValueKind != JsonValueKind.Null) scenarioCount++;
    if (c.TryGetProperty("externalCoolingDemand", out var external) && external.ValueKind == JsonValueKind.Array) scenarioCount += external.GetArrayLength();
}

if (expected.Count != 8)
{
    structuralFailures++;
    comparisons.Add(new { quantity = "fixture-case-count", expected = 8, actual = expected.Count, status = "FAIL" });
}
if (candidateCases.Count != 8)
{
    structuralFailures++;
    comparisons.Add(new { quantity = "candidate-case-count", expected = 8, actual = candidateCases.Count, status = "FAIL" });
}
if (scenarioCount != 38)
{
    structuralFailures++;
    comparisons.Add(new { quantity = "candidate-scenario-count", expected = 38, actual = scenarioCount, status = "FAIL" });
}

foreach (var (caseId, fixture) in expected)
{
    if (!candidateCases.TryGetValue(caseId, out var candidateCase))
    {
        comparisons.Add(new { caseId, status = "FAIL", reason = "missing candidate case" });
        structuralFailures++;
        continue;
    }

    var expectedHeating = fixture.GetProperty("expected").GetProperty("heatingCases").EnumerateArray().ToArray();
    var actualHeating = candidateCase.GetProperty("heatingCases").EnumerateArray().ToDictionary(x => x.GetProperty("caseNumber").GetInt32());
    foreach (var e in expectedHeating)
    {
        var n = e.GetProperty("caseNumber").GetInt32();
        if (!actualHeating.TryGetValue(n, out var a))
        {
            comparisons.Add(new { caseId, quantity = $"heating-{n}", status = "FAIL", reason = "missing scenario" });
            structuralFailures++;
            continue;
        }
        monthlyFailures += CompareMonthly(caseId, $"heating-{n}", e.GetProperty("monthlyHeatingDemandKWh"), a.GetProperty("monthlyHeatingDemandKWh"), comparisons, ref monthlyChecks, ref maxMonthlyAbsDelta);
        annualFailures += CompareScalar(caseId, $"heating-{n}-annual", e.GetProperty("annualSpecificHeatingDemandKWhPerM2A").GetDouble(), a.GetProperty("annualSpecificHeatingDemandKWhPerM2A").GetDouble(), comparisons, ref annualChecks, ref maxAnnualAbsDelta);
    }

    var expRoot = fixture.GetProperty("expected");
    if (expRoot.TryGetProperty("coolingDemand", out var ec))
    {
        if (!candidateCase.TryGetProperty("coolingDemand", out var ac) || ac.ValueKind == JsonValueKind.Null)
        {
            comparisons.Add(new { caseId, quantity = "cooling", status = "FAIL", reason = "missing candidate cooling" });
            structuralFailures++;
        }
        else
        {
            monthlyFailures += CompareMonthly(caseId, "cooling", ec.GetProperty("monthlyCoolingDemandKWh"), ac.GetProperty("monthlyCoolingDemandKWh"), comparisons, ref monthlyChecks, ref maxMonthlyAbsDelta);
            annualFailures += CompareScalar(caseId, "cooling-annual", ec.GetProperty("annualSpecificCoolingDemandKWhPerM2A").GetDouble(), ac.GetProperty("annualSpecificCoolingDemandKWhPerM2A").GetDouble(), comparisons, ref annualChecks, ref maxAnnualAbsDelta);
        }
    }

    if (expRoot.TryGetProperty("externalCoolingDemand", out var ee))
    {
        if (!candidateCase.TryGetProperty("externalCoolingDemand", out var ae) || ae.ValueKind != JsonValueKind.Array)
        {
            comparisons.Add(new { caseId, quantity = "external-cooling", status = "FAIL", reason = "missing candidate external cooling" });
            structuralFailures++;
        }
        else
        {
            var actualExternal = ae.EnumerateArray().ToDictionary(x => x.GetProperty("climateBasis").GetString()!, StringComparer.Ordinal);
            foreach (var e in ee.EnumerateArray())
            {
                var basis = e.GetProperty("climateBasis").GetString()!;
                if (!actualExternal.TryGetValue(basis, out var a))
                {
                    comparisons.Add(new { caseId, quantity = $"external-{basis}", status = "FAIL", reason = "missing candidate external cooling" });
                    structuralFailures++;
                    continue;
                }
                monthlyFailures += CompareMonthly(caseId, $"external-{basis}", e.GetProperty("monthlyExternalCoolingDemandKWh"), a.GetProperty("monthlyExternalCoolingDemandKWh"), comparisons, ref monthlyChecks, ref maxMonthlyAbsDelta);
                annualFailures += CompareScalar(caseId, $"external-{basis}-annual", e.GetProperty("annualSpecificExternalCoolingDemandKWhPerM3A").GetDouble(), a.GetProperty("annualSpecificExternalCoolingDemandKWhPerM3A").GetDouble(), comparisons, ref annualChecks, ref maxAnnualAbsDelta);
            }
        }
    }
}

foreach (var extra in candidateCases.Keys.Except(expected.Keys, StringComparer.Ordinal))
{
    comparisons.Add(new { caseId = extra, status = "FAIL", reason = "unknown candidate case" });
    structuralFailures++;
}

if (monthlyChecks != 456)
{
    comparisons.Add(new { quantity = "monthly-check-count", expected = 456, actual = monthlyChecks, status = "FAIL" });
    structuralFailures++;
}
if (annualChecks != 38)
{
    comparisons.Add(new { quantity = "annual-check-count", expected = 38, actual = annualChecks, status = "FAIL" });
    structuralFailures++;
}

var failures = structuralFailures + monthlyFailures + annualFailures;
JsonElement? policySetForReport = policySet.ValueKind == JsonValueKind.Undefined ? null : policySet;
var report = new
{
    schemaVersion = "1.1.0",
    standard = "ÖNORM B 8110-6-2:2025-10",
    candidateId,
    candidateSha256 = Sha256(candidatePath),
    policySet = policySetForReport,
    caseCount = candidateCases.Count,
    scenarioCount,
    monthlyChecks,
    annualChecks,
    checks = monthlyChecks + annualChecks,
    structuralFailures,
    monthlyFailures,
    annualFailures,
    failures,
    maxMonthlyAbsDeltaKWh = maxMonthlyAbsDelta,
    maxAnnualAbsDelta = maxAnnualAbsDelta,
    status = failures == 0 ? "PASS" : "FAIL",
    diagnosticOnly,
    externalTransferMode,
    admission = failures != 0 ? "FAIL_NUMERICAL" : diagnosticOnly ? "HOLD_DIAGNOSTIC_ONLY" : externalTransferMode == "materialized-fixture-transfer" ? "NUMERICAL_FIXTURE_REPLAY_ONLY" : "NUMERICAL_PASS_SOURCE_ADMISSION_NOT_EVALUATED",
    comparisons,
};

Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
Console.WriteLine($"B 8110-6-2 validation: {report.status}; scenarios={scenarioCount}/38; monthly={monthlyChecks - monthlyFailures}/{monthlyChecks}; annual={annualChecks - annualFailures}/{annualChecks}; structuralFailures={structuralFailures}");
Console.WriteLine($"Admission: {report.admission}");
return failures != 0 ? 1 : diagnosticOnly ? 2 : 0;

string? ReadOption(string name)
{
    var i = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static Dictionary<string, JsonElement> LoadExpected(string dir)
{
    using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "manifest.json")));
    var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
    foreach (var id in manifest.RootElement.GetProperty("caseIds").EnumerateArray().Select(x => x.GetString()!))
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, id + ".json")));
        result.Add(id, fixture.RootElement.Clone());
    }
    return result;
}

static int CompareMonthly(
    string caseId,
    string quantity,
    JsonElement expected,
    JsonElement actual,
    List<object> output,
    ref int checks,
    ref double maxAbsDelta)
{
    var e = expected.EnumerateArray().Select(x => x.GetDouble()).ToArray();
    var a = actual.EnumerateArray().Select(x => x.GetDouble()).ToArray();
    if (a.Length != 12)
    {
        output.Add(new { caseId, quantity, status = "FAIL", reason = "candidate monthly vector length", actualLength = a.Length });
        return 1;
    }
    var failures = 0;
    for (var i = 0; i < 12; i++)
    {
        checks++;
        var delta = a[i] - e[i];
        maxAbsDelta = Math.Max(maxAbsDelta, Math.Abs(delta));
        var ok = DisplayedMatch(e[i], a[i]);
        if (!ok) failures++;
        output.Add(new { caseId, quantity, month = i + 1, expected = e[i], actual = a[i], delta, status = ok ? "PASS" : "FAIL" });
    }
    return failures;
}

static int CompareScalar(
    string caseId,
    string quantity,
    double expected,
    double actual,
    List<object> output,
    ref int checks,
    ref double maxAbsDelta)
{
    checks++;
    var delta = actual - expected;
    maxAbsDelta = Math.Max(maxAbsDelta, Math.Abs(delta));
    var ok = DisplayedMatch(expected, actual);
    output.Add(new { caseId, quantity, expected, actual, delta, status = ok ? "PASS" : "FAIL" });
    return ok ? 0 : 1;
}

// Published values are displayed to two decimals. Candidate values remain unrounded.
// A half-open upper bound avoids accepting a value that would round to the next display cell.
static bool DisplayedMatch(double displayed, double candidate) =>
    double.IsFinite(candidate) && candidate >= displayed - 0.0050001 && candidate < displayed + 0.0050001;

static string Sha256(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}
