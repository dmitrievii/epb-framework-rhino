using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

const string release = "0.6.0-alpha.54-phase3.18-h5056-profile-closure";
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.18-h5056-profile-closure");
Directory.CreateDirectory(outDir);

var checks = new List<ClosureCheck>();
void Check(string id, bool passed, string detail)
{
    checks.Add(new ClosureCheck(id, passed, detail));
    if (!passed) throw new InvalidOperationException($"{id}: {detail}");
}

var profiles = H5056ExecutionProfiles.All.ToArray();
var contract = H5056ExecutionProfiles.ReleaseContract;
var productionProfiles = profiles.Where(x => x.ProductionEligible).ToArray();
var validationProfiles = profiles.Where(x => x.ValidationOnly).ToArray();

Check("PROFILE_IDS_UNIQUE", profiles.Select(x => x.ProfileId).Distinct(StringComparer.Ordinal).Count() == profiles.Length,
    $"{profiles.Length} unique profile IDs");
Check("EXACTLY_ONE_PRODUCTION_PROFILE", productionProfiles.Length == 1,
    $"production profiles={productionProfiles.Length}");
Check("PRODUCTION_PROFILE_ID", productionProfiles.Single().ProfileId == "AT2025-H5056-ReconciledProduction-v1",
    productionProfiles.Single().ProfileId);
Check("PRODUCTION_PROFILE_NO_SNAPSHOT", !productionProfiles.Single().UsesPublishedGeneratorSnapshot,
    "ReconciledProduction does not use a published-generator snapshot");
Check("PRODUCTION_PROFILE_NO_TARGETS", !productionProfiles.Single().UsesH5056Part2Targets,
    "ReconciledProduction does not use H 5056-2 targets");
Check("PRODUCTION_PROFILE_KEEPS_2025_VALUES", !productionProfiles.Single().ChangesPrinted2025SourceValues,
    "ReconciledProduction retains printed 2025 source values");
Check("PRODUCTION_DECISION_REGISTRY", productionProfiles.Single().DecisionIds.Count == 19 && productionProfiles.Single().DecisionIds.Distinct(StringComparer.Ordinal).Count() == 19,
    $"decision IDs={productionProfiles.Single().DecisionIds.Count}");
Check("VALIDATION_PROFILES_COUNT", validationProfiles.Length == 5, $"validation profiles={validationProfiles.Length}");
Check("VALIDATION_PROFILES_NOT_PRODUCTION", validationProfiles.All(x => !x.ProductionEligible),
    "all validation profiles are production-ineligible");
Check("ONLY_FORENSIC_PROFILE_READS_TARGETS", profiles.Count(x => x.UsesH5056Part2Targets) == 1 && H5056ExecutionProfiles.TargetImpliedHiddenStateDiagnostics.UsesH5056Part2Targets,
    H5056ExecutionProfiles.TargetImpliedHiddenStateDiagnostics.ProfileId);

H5056ExecutionProfiles.EnsurePermitted(H5056ExecutionProfileKind.ReconciledProduction, validationOnlyContext: false);
foreach (var profile in validationProfiles)
{
    var blocked = false;
    try
    {
        H5056ExecutionProfiles.EnsurePermitted(profile.Kind, validationOnlyContext: false);
    }
    catch (InvalidOperationException)
    {
        blocked = true;
    }
    Check($"CONTEXT_GUARD_{profile.Kind}", blocked, $"{profile.ProfileId} blocked in production context");
    H5056ExecutionProfiles.EnsurePermitted(profile.Kind, validationOnlyContext: true);
}

Check("RELEASE_CONTRACT_PROFILE", contract.ProductionProfileId == productionProfiles.Single().ProfileId,
    contract.ProductionProfileId);
Check("RELEASE_CONTRACT_CASES", contract.AuditedCases.Count == 10 && contract.AuditedCases.Distinct(StringComparer.Ordinal).Count() == 10,
    $"audited cases={contract.AuditedCases.Count}");
Check("AUDITED_PROFILE_CLOSED", contract.AuditedHeatingDhwProfileClosed && H5056NormativeCoverage.IsAuditedHeatingDhwReleaseProfileClosed,
    "ten-case audited heating/DHW profile is closed");
Check("FULL_SURFACE_NOT_CLAIMED", !contract.FullH5056TechnologySurfaceClaimed && !H5056NormativeCoverage.IsFullNormativeCoverage,
    "full H 5056 technology surface remains explicitly unclaimed");
Check("NO_UNIVERSAL_PART2_PROFILE", !contract.UniversalPart2CompatibilityProfileAvailable,
    "no universal H 5056 Part2Compatibility profile is published");
Check("STRICT_ACCEPTANCE_BOUNDARY", contract.StrictPart2Acceptance == "0/10 audited READY_REAL_RK cases",
    contract.StrictPart2Acceptance);
Check("COVERAGE_BOUNDARY_PRESENT", contract.Coverage.Any(x => x.State == H5056ReleaseCoverageState.ReleasedForAuditedProfile)
    && contract.Coverage.Any(x => x.State == H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope)
    && contract.Coverage.Any(x => x.State == H5056ReleaseCoverageState.CrossModuleValidationPending),
    $"coverage items={contract.Coverage.Count}");

var phase317Dir = Path.Combine(root, "artifacts", "phase3.17-h5056-final-residual-classification");
var markerPath = Path.Combine(phase317Dir, "FORMAL_PHASE3_17_H5056_FINAL_RESIDUAL_CLASSIFICATION_PASS.json");
var classificationPath = Path.Combine(phase317Dir, "h5056-final-residual-classification.json");
Check("PHASE317_MARKER_PRESENT", File.Exists(markerPath), markerPath);
Check("PHASE317_CLASSIFICATION_PRESENT", File.Exists(classificationPath), classificationPath);

using var markerDoc = JsonDocument.Parse(File.ReadAllText(markerPath));
var marker = markerDoc.RootElement;
Check("PHASE317_STATUS", marker.GetProperty("status").GetString() == "PASS", marker.GetProperty("status").GetString() ?? "null");
Check("PHASE317_NO_OPEN_CASES", marker.GetProperty("implementationResidualOpenCases").GetInt32() == 0,
    marker.GetProperty("implementationResidualOpenCases").GetRawText());
Check("PHASE317_NO_OPEN_CELLS", marker.GetProperty("implementationResidualOpenCells").GetInt32() == 0,
    marker.GetProperty("implementationResidualOpenCells").GetRawText());
Check("PHASE317_NO_TARGET_LOOKUPS", marker.GetProperty("productionTargetLookupHits").GetArrayLength() == 0,
    marker.GetProperty("productionTargetLookupHits").GetRawText());
Check("PHASE317_STRICT_ACCEPTANCE", marker.GetProperty("strictH5056Part2Accepted").GetString() == "0/10",
    marker.GetProperty("strictH5056Part2Accepted").GetString() ?? "null");

using var classificationDoc = JsonDocument.Parse(File.ReadAllText(classificationPath));
var classification = classificationDoc.RootElement;
var cases = classification.GetProperty("Cases").EnumerateArray().ToArray();
var monthly = classification.GetProperty("Monthly").EnumerateArray().ToArray();
Check("CLASSIFICATION_CASES", cases.Length == 10, $"cases={cases.Length}");
Check("CLASSIFICATION_MONTHS", monthly.Length == 120, $"monthly cells={monthly.Length}");
var classifiedIds = cases.Select(x => x.GetProperty("CaseId").GetString()!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
var contractIds = contract.AuditedCases.OrderBy(x => x, StringComparer.Ordinal).ToArray();
Check("CASE_SCOPE_IDENTITY", classifiedIds.SequenceEqual(contractIds, StringComparer.Ordinal), string.Join(",", classifiedIds));
Check("NO_IMPLEMENTATION_RESIDUAL_IN_CLASSIFICATION", cases.All(x => !x.GetProperty("ImplementationResidualOpen").GetBoolean()),
    "10/10 case records closed");

var sourceHits = ScanProductionTargets(root);
Check("SOURCE_TREE_TARGET_LOOKUPS", sourceHits.Length == 0,
    sourceHits.Length == 0 ? "none" : string.Join(", ", sourceHits));
var evidenceLeaks = ScanEvidenceProfileLeaks(root, validationProfiles.Select(x => x.ProfileId).ToArray());
Check("EVIDENCE_PROFILE_SOURCE_ISOLATION", evidenceLeaks.Length == 0,
    evidenceLeaks.Length == 0 ? "validation profile IDs occur only in H5056ExecutionProfiles.cs" : string.Join(", ", evidenceLeaks));

var caseRows = cases.Select(x => new CaseScopeRow(
    x.GetProperty("CaseId").GetString()!,
    x.GetProperty("Preset").GetString()!,
    x.GetProperty("PrimaryDisposition").GetString()!,
    x.GetProperty("GoverningMonth").GetInt32(),
    x.GetProperty("GoverningDeltaKWh").GetDouble(),
    productionProfiles.Single().ProfileId,
    false)).ToArray();

var report = new ProfileClosureReport(
    "AT2025-H5056-Phase3.18-ProfileClosure-v1",
    release,
    DateTimeOffset.UtcNow,
    checks.All(x => x.Passed),
    contract,
    profiles,
    checks,
    caseRows,
    new ProfileClosureSummary(
        profiles.Length,
        productionProfiles.Length,
        validationProfiles.Length,
        contract.AuditedCases.Count,
        120,
        0,
        0,
        "0/10",
        contract.FullH5056TechnologySurfaceClaimed,
        contract.UniversalPart2CompatibilityProfileAvailable,
        checks.All(x => x.Passed)));

var options = new JsonSerializerOptions { WriteIndented = true };
File.WriteAllText(Path.Combine(outDir, "h5056-profile-release-contract.json"), JsonSerializer.Serialize(report, options), new UTF8Encoding(false));
WriteProfileMarkdown(Path.Combine(outDir, "H5056_EXECUTION_PROFILE_MATRIX.md"), report);
WriteContractMarkdown(Path.Combine(outDir, "H5056_PROFILE_RELEASE_CONTRACT.md"), report);
WriteCaseCsv(Path.Combine(outDir, "h5056-profile-case-scope.csv"), caseRows);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_18_H5056_PROFILE_CLOSURE_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "1.0",
    phase = "Phase 3.18",
    release,
    status = report.Passed ? "PASS" : "FAIL",
    gate = "H5056_RECONCILED_PRODUCTION_PROFILE_AND_RELEASE_CONTRACT",
    productionProfile = productionProfiles.Single().ProfileId,
    profiles = $"{profiles.Length}/{profiles.Length}",
    validationOnlyProfiles = $"{validationProfiles.Length}/{validationProfiles.Length}",
    auditedCases = $"{contract.AuditedCases.Count}/10",
    monthlyCells = "120/120",
    implementationResidualOpenCases = 0,
    implementationResidualOpenCells = 0,
    strictH5056Part2Accepted = "0/10",
    universalPart2CompatibilityProfileAvailable = false,
    fullH5056TechnologySurfaceClaimed = false,
    productionTargetLookupHits = sourceHits,
    claimBoundary = contract.ClaimBoundary
}, options), new UTF8Encoding(false));

Console.WriteLine($"H5056 execution profiles: {profiles.Length}/{profiles.Length}; production={productionProfiles.Length}, validation-only={validationProfiles.Length}");
Console.WriteLine($"Audited release scope: {contract.AuditedCases.Count}/10 cases, 120/120 monthly cells, open implementation residuals 0/10 and 0/120");
Console.WriteLine("Strict H5056-2 acceptance remains 0/10; universal Part2Compatibility profile is unavailable by contract.");
Console.WriteLine(report.Passed ? "FORMAL PHASE3.18 H5056 PROFILE CLOSURE PASS" : "FORMAL PHASE3.18 H5056 PROFILE CLOSURE FAIL");
Environment.ExitCode = report.Passed ? 0 : 1;

static string[] ScanProductionTargets(string root)
{
    var forbidden = new[] { "H5056_2_2025", "expectedMonthlyHEB", "h5056-2-numerical-closure-corpus", "PublishedTarget", "TargetHeb" };
    return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
        .Where(path => forbidden.Any(token => File.ReadAllText(path).Contains(token, StringComparison.OrdinalIgnoreCase)))
        .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
}

static string[] ScanEvidenceProfileLeaks(string root, IReadOnlyList<string> profileIds)
{
    var allowed = Path.GetFullPath(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5056_1", "H5056ExecutionProfiles.cs"));
    return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
        .Where(path => Path.GetFullPath(path) != allowed)
        .Where(path => profileIds.Any(id => File.ReadAllText(path).Contains(id, StringComparison.Ordinal)))
        .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
}

static void WriteCaseCsv(string path, IReadOnlyList<CaseScopeRow> rows)
{
    var sb = new StringBuilder();
    sb.AppendLine("CaseId,Preset,PrimaryDisposition,GoverningMonth,GoverningDeltaKWh,ProductionProfile,StrictPart2Accepted");
    foreach (var row in rows)
        sb.AppendLine(string.Join(',', Csv(row.CaseId), Csv(row.Preset), Csv(row.PrimaryDisposition), row.GoverningMonth.ToString(CultureInfo.InvariantCulture), row.GoverningDeltaKWh.ToString("R", CultureInfo.InvariantCulture), Csv(row.ProductionProfile), row.StrictPart2Accepted ? "true" : "false"));
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteProfileMarkdown(string path, ProfileClosureReport report)
{
    var sb = new StringBuilder();
    sb.AppendLine("# H 5056 execution profile matrix").AppendLine();
    sb.AppendLine($"Release: **{report.Release}**  ");
    sb.AppendLine($"Contract: `{report.Contract.ContractId}`").AppendLine();
    sb.AppendLine("| Profile | Production | Validation only | Uses snapshot | Uses targets | Changes 2025 values | Scope |");
    sb.AppendLine("|---|---:|---:|---:|---:|---:|---|");
    foreach (var p in report.Profiles)
        sb.AppendLine($"| `{p.ProfileId}` | {YesNo(p.ProductionEligible)} | {YesNo(p.ValidationOnly)} | {YesNo(p.UsesPublishedGeneratorSnapshot)} | {YesNo(p.UsesH5056Part2Targets)} | {YesNo(p.ChangesPrinted2025SourceValues)} | {p.Scope} |");
    sb.AppendLine().AppendLine("Only `AT2025-H5056-ReconciledProduction-v1` is permitted in generic production context. No universal H 5056 Part2Compatibility profile is published.");
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteContractMarkdown(string path, ProfileClosureReport report)
{
    var c = report.Contract;
    var sb = new StringBuilder();
    sb.AppendLine("# H 5056 profile release contract").AppendLine();
    sb.AppendLine($"Release: **{report.Release}**  ");
    sb.AppendLine($"Contract ID: `{c.ContractId}`  ");
    sb.AppendLine($"Production profile: `{c.ProductionProfileId}`").AppendLine();
    sb.AppendLine("## Formal boundary").AppendLine();
    sb.AppendLine(c.ClaimBoundary).AppendLine();
    sb.AppendLine("```text");
    sb.AppendLine("audited cases                         10/10");
    sb.AppendLine("audited monthly cells               120/120");
    sb.AppendLine("open implementation residuals          0/10 cases");
    sb.AppendLine("open implementation residual cells     0/120");
    sb.AppendLine("strict H 5056-2 acceptance              0/10");
    sb.AppendLine("universal Part2Compatibility profile    absent");
    sb.AppendLine("full H 5056 technology surface claim    false");
    sb.AppendLine("```").AppendLine();
    sb.AppendLine("## Coverage").AppendLine();
    sb.AppendLine("| Section | Topic | Release state | Boundary |");
    sb.AppendLine("|---|---|---|---|");
    foreach (var item in c.Coverage)
        sb.AppendLine($"| {item.Section} | {item.Topic} | `{item.State}` | {item.ScopeBoundary} |");
    sb.AppendLine().AppendLine("## Gate checks").AppendLine();
    foreach (var check in report.Checks)
        sb.AppendLine($"- `{check.Id}`: {(check.Passed ? "PASS" : "FAIL")} — {check.Detail}");
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static string Csv(string value) => '"' + value.Replace("\"", "\"\"") + '"';
static string YesNo(bool value) => value ? "yes" : "no";
static string FindRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
    return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
}

sealed record ClosureCheck(string Id, bool Passed, string Detail);
sealed record CaseScopeRow(string CaseId, string Preset, string PrimaryDisposition, int GoverningMonth, double GoverningDeltaKWh, string ProductionProfile, bool StrictPart2Accepted);
sealed record ProfileClosureSummary(int ProfileCount, int ProductionProfileCount, int ValidationOnlyProfileCount, int AuditedCaseCount, int MonthlyCellCount, int ImplementationResidualOpenCases, int ImplementationResidualOpenCells, string StrictPart2Acceptance, bool FullTechnologySurfaceClaimed, bool UniversalPart2CompatibilityAvailable, bool Passed);
sealed record ProfileClosureReport(string SchemaVersion, string Release, DateTimeOffset GeneratedUtc, bool Passed, H5056ReleaseContractDefinition Contract, IReadOnlyList<H5056ExecutionProfileDefinition> Profiles, IReadOnlyList<ClosureCheck> Checks, IReadOnlyList<CaseScopeRow> Cases, ProfileClosureSummary Summary);
