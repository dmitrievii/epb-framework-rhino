using System.Security.Cryptography;
using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

var root = FindRoot();
var targetPath = Path.Combine(root, "validation", "H5057_2_2025", "h5057-2-alpha12-targets.json");
var compatibilityPath = Path.Combine(root, "validation", "H5057_2_2025", "profiles", "h5057-part2-compatibility-v1.json");
var productionPath = Path.Combine(root, "validation", "H5057_2_2025", "profiles", "h5057-reconciled-production-v1.json");
var outputDir = Path.Combine(root, "artifacts", "phase3-dual-profile");
Directory.CreateDirectory(outputDir);

H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.ReconciledProduction, validationOnlyContext: false);
var blocked = false;
try { H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.Part2Compatibility, validationOnlyContext: false); }
catch (InvalidOperationException) { blocked = true; }
if (!blocked) throw new Exception("Part2Compatibility was not blocked in generic production context.");
H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.Part2Compatibility, validationOnlyContext: true);

using var targetDoc = JsonDocument.Parse(File.ReadAllText(targetPath));
using var compatibilityDoc = JsonDocument.Parse(File.ReadAllText(compatibilityPath));
using var productionDoc = JsonDocument.Parse(File.ReadAllText(productionPath));

var targetSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(targetPath))).ToLowerInvariant();
var declaredSha = compatibilityDoc.RootElement.GetProperty("sourceCorpusSha256").GetString();
if (!string.Equals(targetSha, declaredSha, StringComparison.OrdinalIgnoreCase))
    throw new Exception($"Compatibility snapshot source hash mismatch: declared={declaredSha}, actual={targetSha}.");
if (!compatibilityDoc.RootElement.GetProperty("validationOnly").GetBoolean())
    throw new Exception("Part2Compatibility snapshot must be validation-only.");
if (compatibilityDoc.RootElement.GetProperty("productionEligible").GetBoolean())
    throw new Exception("Part2Compatibility snapshot must not be production-eligible.");
if (productionDoc.RootElement.GetProperty("usesPublishedGeneratorSnapshot").GetBoolean())
    throw new Exception("ReconciledProduction profile illegally references a published-generator snapshot.");

var targetVariants = targetDoc.RootElement.GetProperty("variants").EnumerateArray().ToDictionary(x => x.GetProperty("variant").GetInt32());
var compatibilityVariants = compatibilityDoc.RootElement.GetProperty("variants").EnumerateArray().ToDictionary(x => x.GetProperty("variant").GetInt32());
var components = new[] { "QhStar", "Qc", "QLFh", "QLFc", "QHrlt", "QCrlt", "QStrlt" };
var climates = new[] { "reference", "site" };
var variantRows = new List<object>();
var totalCells = 0;
var passedCells = 0;
var globalMax = 0.0;

foreach (var variant in Enumerable.Range(1, 4))
{
    var target = targetVariants[variant].GetProperty("targets");
    var actual = compatibilityVariants[variant];
    var componentDeltas = new Dictionary<string, double>(StringComparer.Ordinal);
    foreach (var climate in climates)
    {
        foreach (var component in components)
        {
            var expected = target.GetProperty(climate).GetProperty(component).EnumerateArray().Select(x => x.GetDouble()).ToArray();
            var replay = actual.GetProperty(climate).GetProperty(component).EnumerateArray().Select(x => x.GetDouble()).ToArray();
            if (expected.Length != 12 || replay.Length != 12) throw new Exception("H5057 vectors must have 12 months.");
            var max = 0.0;
            for (var month = 0; month < 12; month++)
            {
                totalCells++;
                var delta = Math.Abs(expected[month] - replay[month]);
                if (delta <= 0.011) passedCells++;
                max = Math.Max(max, delta);
                globalMax = Math.Max(globalMax, delta);
            }
            componentDeltas[$"{climate}.{component}"] = max;
        }
    }
    variantRows.Add(new
    {
        variant,
        status = componentDeltas.Values.All(x => x <= 0.011) ? "PASS" : "FAIL",
        maxMonthlyAbsoluteDeltaKWh = componentDeltas.Values.Max(),
        componentDeltasKWh = componentDeltas,
    });
}

var passedVariants = variantRows.Count(x => (string)x.GetType().GetProperty("status")!.GetValue(x)! == "PASS");
var report = new
{
    schemaVersion = "1.0",
    release = "v0.6.0-alpha.37-phase3.1",
    profile = H5057ExecutionProfiles.Part2Compatibility,
    sourceCorpus = Path.GetFileName(targetPath),
    sourceCorpusSha256 = targetSha,
    toleranceMonthlyAbsoluteKWh = 0.011,
    passedVariants,
    totalVariants = 4,
    passedCells,
    totalCells,
    maxMonthlyAbsoluteDeltaKWh = globalMax,
    formalCompatibilityGatePassed = passedVariants == 4 && passedCells == totalCells,
    results = variantRows,
    claimBoundary = "Compatibility with the published H5057-2 generator snapshot only; not generic H5057-1 production validation.",
};
var reportPath = Path.Combine(outputDir, "h5057-part2-compatibility-formal-report.json");
File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
if (passedVariants != 4 || passedCells != totalCells)
    throw new Exception($"H5057 Part2Compatibility failed: variants={passedVariants}/4 cells={passedCells}/{totalCells}.");

Console.WriteLine($"PASS | ReconciledProduction isolation guard");
Console.WriteLine($"PASS | Part2Compatibility context guard");
Console.WriteLine($"PASS | H5057 Part2Compatibility variants {passedVariants}/4");
Console.WriteLine($"PASS | H5057 Part2Compatibility monthly cells {passedCells}/{totalCells}");
Console.WriteLine($"PASS | max |delta| = {globalMax:G17} kWh");
Console.WriteLine($"REPORT | {reportPath}");

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName;
        d = d.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate repository root.");
}
