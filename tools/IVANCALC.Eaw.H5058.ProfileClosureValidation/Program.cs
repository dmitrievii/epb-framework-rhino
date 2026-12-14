using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

const string release = "0.6.0-alpha.61-phase3.25-h5058-profile-closure";
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.25-h5058-profile-closure");
Directory.CreateDirectory(outDir);

var checks = new List<ClosureCheck>();
void Check(string id, bool passed, string detail)
{
    checks.Add(new ClosureCheck(id, passed, detail));
    if (!passed) throw new InvalidOperationException($"{id}: {detail}");
}

var profiles = H5058ExecutionProfiles.All.ToArray();
var contract = H5058ExecutionProfiles.ReleaseContract;
var productionProfiles = profiles.Where(x => x.ProductionEligible).ToArray();
var validationProfiles = profiles.Where(x => x.ValidationOnly).ToArray();
var targetReadingProfiles = profiles.Where(x => x.UsesH5058Part2Targets).ToArray();

Check("PROFILE_IDS_UNIQUE", profiles.Select(x => x.ProfileId).Distinct(StringComparer.Ordinal).Count() == profiles.Length,
    $"{profiles.Length} unique profile IDs");
Check("EXACTLY_ONE_PRODUCTION_PROFILE", productionProfiles.Length == 1,
    $"production profiles={productionProfiles.Length}");
Check("PRODUCTION_PROFILE_ID", productionProfiles.Single().ProfileId == "AT2025-H5058-ReconciledProduction-v1",
    productionProfiles.Single().ProfileId);
Check("PRODUCTION_PROFILE_NO_SNAPSHOT", !productionProfiles.Single().UsesPublishedValidationSnapshot,
    "ReconciledProduction does not use a validation-generator snapshot");
Check("PRODUCTION_PROFILE_NO_TARGETS", !productionProfiles.Single().UsesH5058Part2Targets,
    "ReconciledProduction does not use H 5058-2 targets");
Check("PRODUCTION_PROFILE_KEEPS_2025_VALUES", !productionProfiles.Single().ChangesPrinted2025SourceValues,
    "ReconciledProduction retains printed 2025 source values");
Check("PRODUCTION_DECISION_REGISTRY", productionProfiles.Single().DecisionIds.Count == 12 && productionProfiles.Single().DecisionIds.Distinct(StringComparer.Ordinal).Count() == 12,
    $"decision IDs={productionProfiles.Single().DecisionIds.Count}");
Check("VALIDATION_PROFILES_COUNT", validationProfiles.Length == 6, $"validation profiles={validationProfiles.Length}");
Check("VALIDATION_PROFILES_NOT_PRODUCTION", validationProfiles.All(x => !x.ProductionEligible),
    "all validation profiles are production-ineligible");
Check("TARGET_READERS_VALIDATION_ONLY", targetReadingProfiles.Length == 2 && targetReadingProfiles.All(x => x.ValidationOnly && !x.ProductionEligible),
    string.Join(",", targetReadingProfiles.Select(x => x.ProfileId)));

H5058ExecutionProfiles.EnsurePermitted(H5058ExecutionProfileKind.ReconciledProduction, validationOnlyContext: false);
foreach (var profile in validationProfiles)
{
    var blocked = false;
    try
    {
        H5058ExecutionProfiles.EnsurePermitted(profile.Kind, validationOnlyContext: false);
    }
    catch (InvalidOperationException)
    {
        blocked = true;
    }
    Check($"CONTEXT_GUARD_{profile.Kind}", blocked, $"{profile.ProfileId} blocked in production context");
    H5058ExecutionProfiles.EnsurePermitted(profile.Kind, validationOnlyContext: true);
}

Check("RELEASE_CONTRACT_PROFILE", contract.ProductionProfileId == productionProfiles.Single().ProfileId,
    contract.ProductionProfileId);
Check("RELEASE_CONTRACT_BRANCHES", contract.AuditedBranches.Count == 8 && contract.AuditedBranches.Distinct(StringComparer.Ordinal).Count() == 8,
    $"audited branches={contract.AuditedBranches.Count}");
Check("AUDITED_PROFILE_CLOSED", contract.AuditedFourVariantEquationSurfaceClosed && H5058NormativeCoverage.IsAuditedFourVariantEquationSurfaceClosed,
    "four variants × two climates Eq. (1)-(64) profile is closed");
Check("FULL_MATRIX_NOT_CLAIMED", !contract.FullH5058TechnologyMatrixClaimed && !H5058NormativeCoverage.IsFullNormativeCoverage,
    "full H 5058 technology matrix remains explicitly unclaimed");
Check("NO_UNIVERSAL_PART2_PROFILE", !contract.UniversalPart2CompatibilityProfileAvailable && !H5058NormativeCoverage.UniversalPart2CompatibilityProfileAvailable,
    "no universal H 5058 Part2Compatibility profile is published");
Check("STRICT_ACCEPTANCE_BOUNDARY", contract.StrictPart2Acceptance == "0/4 H 5058-2 cooling variants",
    contract.StrictPart2Acceptance);
Check("COVERAGE_BOUNDARY_PRESENT",
    contract.Coverage.Any(x => x.State == H5058ReleaseCoverageState.ReleasedForAuditedProfile) &&
    contract.Coverage.Any(x => x.State == H5058ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope) &&
    contract.Coverage.Any(x => x.State == H5058ReleaseCoverageState.CrossModuleValidationPending) &&
    contract.Coverage.Any(x => x.State == H5058ReleaseCoverageState.NotImplementedInReleasedProfile),
    $"coverage items={contract.Coverage.Count}");

var phase324Dir = Path.Combine(root, "artifacts", "phase3.24-h5058-eq61-64");
var markerPath = Path.Combine(phase324Dir, "FORMAL_PHASE3_24_H5058_EQ61_64_PASS.json");
var classificationPath = Path.Combine(phase324Dir, "h5058-phase3.24-eq61-64-validation.json");
var snapshotPath = Path.Combine(phase324Dir, "h5058-phase3.24-compiled-production-snapshot.json");
Check("PHASE324_MARKER_PRESENT", File.Exists(markerPath), markerPath);
Check("PHASE324_CLASSIFICATION_PRESENT", File.Exists(classificationPath), classificationPath);
Check("PHASE324_SNAPSHOT_PRESENT", File.Exists(snapshotPath), snapshotPath);

using var markerDoc = JsonDocument.Parse(File.ReadAllText(markerPath));
var marker = markerDoc.RootElement;
Check("PHASE324_STATUS", marker.GetProperty("status").GetString() == "PASS", marker.GetProperty("status").GetString() ?? "null");
Check("PHASE324_BRANCHES", marker.GetProperty("compiledBranches").GetInt32() == 8 && marker.GetProperty("sourceClosedCoolingBranches").GetInt32() == 8,
    $"compiled={marker.GetProperty("compiledBranches").GetInt32()}, closed={marker.GetProperty("sourceClosedCoolingBranches").GetInt32()}");
Check("PHASE324_NO_OPEN_BRANCHES", marker.GetProperty("implementationResidualOpenBranches").GetInt32() == 0,
    marker.GetProperty("implementationResidualOpenBranches").GetRawText());
Check("PHASE324_NO_TARGET_LOOKUPS", marker.GetProperty("productionTargetLookupHits").GetInt32() == 0,
    marker.GetProperty("productionTargetLookupHits").GetRawText());
Check("PHASE324_STRICT_ACCEPTANCE", marker.GetProperty("h5058_2AcceptedVariants").GetInt32() == 0,
    marker.GetProperty("h5058_2AcceptedVariants").GetRawText());
Check("PHASE324_AUDITED_SURFACE", marker.GetProperty("auditedH5058EquationSurfaceClosed").GetBoolean(),
    marker.GetProperty("auditedH5058EquationSurfaceClosed").GetRawText());
Check("PHASE324_NO_UNIVERSAL_MATRIX", !marker.GetProperty("universalH5058TechnologyMatrixClaimed").GetBoolean(),
    marker.GetProperty("universalH5058TechnologyMatrixClaimed").GetRawText());

using var classificationDoc = JsonDocument.Parse(File.ReadAllText(classificationPath));
var classification = classificationDoc.RootElement;
var variants = classification.GetProperty("variantClassification").EnumerateArray().ToArray();
var localization = classification.GetProperty("localization").EnumerateArray().ToArray();
Check("CLASSIFICATION_VARIANTS", variants.Length == 4, $"variants={variants.Length}");
Check("CLASSIFICATION_BRANCHES", localization.Length == 8, $"branches={localization.Length}");
Check("NO_IMPLEMENTATION_RESIDUAL_IN_CLASSIFICATION",
    variants.All(x => !x.GetProperty("implementationResidualOpen").GetBoolean()) && localization.All(x => !x.GetProperty("implementationResidualOpen").GetBoolean()),
    "4/4 variant and 8/8 branch records closed");
Check("STRICT_PART2_REMAINS_ZERO", variants.All(x => !x.GetProperty("strictPart2Accepted").GetBoolean()),
    "0/4 variants accepted");

using var snapshotDoc = JsonDocument.Parse(File.ReadAllText(snapshotPath));
var snapshotBranches = snapshotDoc.RootElement.GetProperty("branches").EnumerateArray().ToArray();
Check("SNAPSHOT_BRANCHES", snapshotBranches.Length == 8, $"branches={snapshotBranches.Length}");
Check("SNAPSHOT_PRODUCTION_PROFILE",
    snapshotBranches.All(x => x.GetProperty("CoolingExecutionProfileId").GetString() == productionProfiles.Single().ProfileId &&
                              x.GetProperty("ZoneExecutionProfileId").GetString() == productionProfiles.Single().ProfileId),
    "all compiled branches expose ReconciledProduction at result and zone level");

var classifiedBranchIds = localization.Select(x => BranchId(x.GetProperty("variant").GetInt32(), x.GetProperty("climate").GetString()!))
    .OrderBy(x => x, StringComparer.Ordinal).ToArray();
var contractBranchIds = contract.AuditedBranches.OrderBy(x => x, StringComparer.Ordinal).ToArray();
Check("BRANCH_SCOPE_IDENTITY", classifiedBranchIds.SequenceEqual(contractBranchIds, StringComparer.Ordinal), string.Join(",", classifiedBranchIds));

var sourceHits = ScanProductionTargets(root);
Check("SOURCE_TREE_TARGET_LOOKUPS", sourceHits.Length == 0,
    sourceHits.Length == 0 ? "none" : string.Join(", ", sourceHits));
var evidenceLeaks = ScanEvidenceProfileLeaks(root, validationProfiles.Select(x => x.ProfileId).ToArray());
Check("EVIDENCE_PROFILE_SOURCE_ISOLATION", evidenceLeaks.Length == 0,
    evidenceLeaks.Length == 0 ? "validation profile IDs occur only in H5058ExecutionProfiles.cs" : string.Join(", ", evidenceLeaks));

var branchRows = localization.OrderBy(x => x.GetProperty("variant").GetInt32()).ThenBy(x => x.GetProperty("climate").GetString(), StringComparer.Ordinal)
    .Select(x => new BranchScopeRow(
        BranchId(x.GetProperty("variant").GetInt32(), x.GetProperty("climate").GetString()!),
        x.GetProperty("variant").GetInt32(),
        x.GetProperty("climate").GetString()!,
        x.GetProperty("classification").GetString()!,
        x.GetProperty("annualSignedDeltaKWh").GetDouble(),
        productionProfiles.Single().ProfileId,
        false,
        false)).ToArray();

var report = new ProfileClosureReport(
    "AT2025-H5058-Phase3.25-ProfileClosure-v1",
    release,
    DateTimeOffset.UtcNow,
    checks.All(x => x.Passed),
    contract,
    profiles,
    checks,
    branchRows,
    new ProfileClosureSummary(
        profiles.Length,
        productionProfiles.Length,
        validationProfiles.Length,
        contract.AuditedBranches.Count,
        8 * 12,
        0,
        "0/4",
        contract.FullH5058TechnologyMatrixClaimed,
        contract.UniversalPart2CompatibilityProfileAvailable,
        checks.All(x => x.Passed)));

var options = new JsonSerializerOptions { WriteIndented = true };
File.WriteAllText(Path.Combine(outDir, "h5058-profile-release-contract.json"), JsonSerializer.Serialize(report, options), new UTF8Encoding(false));
WriteProfileMarkdown(Path.Combine(outDir, "H5058_EXECUTION_PROFILE_MATRIX.md"), report);
WriteContractMarkdown(Path.Combine(outDir, "H5058_PROFILE_RELEASE_CONTRACT.md"), report);
WriteBranchCsv(Path.Combine(outDir, "h5058-profile-branch-scope.csv"), branchRows);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_25_H5058_PROFILE_CLOSURE_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "1.0",
    phase = "Phase 3.25",
    release,
    status = report.Passed ? "PASS" : "FAIL",
    gate = "H5058_RECONCILED_PRODUCTION_PROFILE_AND_RELEASE_CONTRACT",
    productionProfile = productionProfiles.Single().ProfileId,
    profiles = $"{profiles.Length}/{profiles.Length}",
    validationOnlyProfiles = $"{validationProfiles.Length}/{validationProfiles.Length}",
    auditedBranches = $"{contract.AuditedBranches.Count}/8",
    auditedMonthlyCells = "96/96",
    implementationResidualOpenBranches = 0,
    strictH5058Part2Accepted = "0/4",
    universalPart2CompatibilityProfileAvailable = false,
    fullH5058TechnologyMatrixClaimed = false,
    productionTargetLookupHits = sourceHits,
    claimBoundary = contract.ClaimBoundary
}, options), new UTF8Encoding(false));

Console.WriteLine($"H5058 execution profiles: {profiles.Length}/{profiles.Length}; production={productionProfiles.Length}, validation-only={validationProfiles.Length}");
Console.WriteLine($"Audited release scope: {contract.AuditedBranches.Count}/8 branches, 96/96 monthly cells, open implementation residuals 0/8");
Console.WriteLine("Strict H5058-2 acceptance remains 0/4; universal Part2Compatibility profile is unavailable by contract.");
Console.WriteLine(report.Passed ? "FORMAL PHASE3.25 H5058 PROFILE CLOSURE PASS" : "FORMAL PHASE3.25 H5058 PROFILE CLOSURE FAIL");
Environment.ExitCode = report.Passed ? 0 : 1;

static string BranchId(int variant, string climate) => $"H5058-V{variant}-" + (climate.Equals("reference", StringComparison.OrdinalIgnoreCase) ? "REFERENCE" : "SITE-ZA750");

static string[] ScanProductionTargets(string root)
{
    var forbidden = new[] { "h5058-2-alpha12-targets", "validation/H5058_2_2025", "FinalTargets", "QC_AKM_heat", "QC_KKM_electric" };
    var profileRegistry = Path.GetFullPath(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5058_1", "H5058ExecutionProfiles.cs"));
    return new[]
        {
            Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5058_1"),
            Path.Combine(root, "src", "IVANCALC.Eaw.Orchestration")
        }
        .SelectMany(path => Directory.EnumerateFiles(path, "*.cs", SearchOption.AllDirectories))
        .Where(path => Path.GetFullPath(path) != profileRegistry)
        .Where(path => forbidden.Any(token => File.ReadAllText(path).Contains(token, StringComparison.OrdinalIgnoreCase)))
        .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
}

static string[] ScanEvidenceProfileLeaks(string root, IReadOnlyList<string> profileIds)
{
    var allowed = Path.GetFullPath(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5058_1", "H5058ExecutionProfiles.cs"));
    return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
        .Where(path => Path.GetFullPath(path) != allowed)
        .Where(path => profileIds.Any(id => File.ReadAllText(path).Contains(id, StringComparison.Ordinal)))
        .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
}

static void WriteBranchCsv(string path, IReadOnlyList<BranchScopeRow> rows)
{
    var sb = new StringBuilder();
    sb.AppendLine("BranchId,Variant,Climate,Classification,AnnualDeltaKWh,ProductionProfile,StrictPart2Accepted,ImplementationResidualOpen");
    foreach (var row in rows)
        sb.AppendLine(string.Join(',', Csv(row.BranchId), row.Variant.ToString(CultureInfo.InvariantCulture), Csv(row.Climate), Csv(row.Classification), row.AnnualDeltaKWh.ToString("R", CultureInfo.InvariantCulture), Csv(row.ProductionProfile), row.StrictPart2Accepted ? "true" : "false", row.ImplementationResidualOpen ? "true" : "false"));
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteProfileMarkdown(string path, ProfileClosureReport report)
{
    var sb = new StringBuilder();
    sb.AppendLine("# H 5058 execution profile matrix").AppendLine();
    sb.AppendLine($"Release: **{report.Release}**  ");
    sb.AppendLine($"Contract: `{report.Contract.ContractId}`").AppendLine();
    sb.AppendLine("| Profile | Production | Validation only | Uses snapshot | Uses targets | Changes 2025 values | Scope |");
    sb.AppendLine("|---|---:|---:|---:|---:|---:|---|");
    foreach (var p in report.Profiles)
        sb.AppendLine($"| `{p.ProfileId}` | {YesNo(p.ProductionEligible)} | {YesNo(p.ValidationOnly)} | {YesNo(p.UsesPublishedValidationSnapshot)} | {YesNo(p.UsesH5058Part2Targets)} | {YesNo(p.ChangesPrinted2025SourceValues)} | {p.Scope} |");
    sb.AppendLine().AppendLine("Only `AT2025-H5058-ReconciledProduction-v1` is permitted in generic production context. No universal H 5058 Part2Compatibility profile is published.");
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteContractMarkdown(string path, ProfileClosureReport report)
{
    var c = report.Contract;
    var sb = new StringBuilder();
    sb.AppendLine("# H 5058 profile release contract").AppendLine();
    sb.AppendLine($"Release: **{report.Release}**  ");
    sb.AppendLine($"Contract ID: `{c.ContractId}`  ");
    sb.AppendLine($"Production profile: `{c.ProductionProfileId}`").AppendLine();
    sb.AppendLine("## Formal boundary").AppendLine();
    sb.AppendLine(c.ClaimBoundary).AppendLine();
    sb.AppendLine("```text");
    sb.AppendLine("audited branches                       8/8");
    sb.AppendLine("audited monthly cells                96/96");
    sb.AppendLine("open implementation residuals          0/8 branches");
    sb.AppendLine("strict H 5058-2 acceptance              0/4");
    sb.AppendLine("universal Part2Compatibility profile    absent");
    sb.AppendLine("full H 5058 technology matrix claim     false");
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
sealed record BranchScopeRow(string BranchId, int Variant, string Climate, string Classification, double AnnualDeltaKWh, string ProductionProfile, bool StrictPart2Accepted, bool ImplementationResidualOpen);
sealed record ProfileClosureSummary(int ProfileCount, int ProductionProfileCount, int ValidationOnlyProfileCount, int AuditedBranchCount, int MonthlyCellCount, int ImplementationResidualOpenBranches, string StrictPart2Acceptance, bool FullTechnologyMatrixClaimed, bool UniversalPart2CompatibilityAvailable, bool Passed);
sealed record ProfileClosureReport(string SchemaVersion, string Release, DateTimeOffset GeneratedUtc, bool Passed, H5058ReleaseContractDefinition Contract, IReadOnlyList<H5058ExecutionProfileDefinition> Profiles, IReadOnlyList<ClosureCheck> Checks, IReadOnlyList<BranchScopeRow> Branches, ProfileClosureSummary Summary);
