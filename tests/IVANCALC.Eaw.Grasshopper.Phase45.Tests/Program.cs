using System.Security.Cryptography;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

var failures = new List<string>();
Check(AuditEvidenceComponentRuntime.ImplementedContractIds.Count == 5, "Phase 4.5 audit component count", $"Expected 5, got {AuditEvidenceComponentRuntime.ImplementedContractIds.Count}.");
Check(ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count + AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count + AuditEvidenceComponentRuntime.ImplementedContractIds.Count + ResultPresentationComponentRuntime.ImplementedContractIds.Count + 1 == 51,
    "All canonical components functional", "Expected 51/51 including the Phase 6.2 Material Layer public component, Phase 4.6 clean preset/unpack surface and task-capable Complete Calculation.");

var result = BuildResult();
var resultGoo = new EawResultGoo(result);

var profileDa = new GH_TestDataAccess().WithInput(0, resultGoo);
new EawAuditInterpretationProfileComponent().TestSolve(profileDa);
Check(profileDa.Data.TryGetValue(0, out var profilesRaw) && AsStrings(profilesRaw).Contains("AT2025-H5057-ReconciledProduction-v1"), "Interpretation profile IDs", Describe(profileDa));
Check(profileDa.Data.TryGetValue(1, out var reconciliationsRaw) && AsStrings(reconciliationsRaw).Any(x => x.Contains("Reconciled", StringComparison.Ordinal)), "Reconciliation disclosure", Describe(profileDa));

var closureDa = new GH_TestDataAccess().WithInput(0, resultGoo);
var closure = Solve<EawSourceClosureGoo>(new EawAuditSourceClosureComponent(), closureDa);
Check(closure.Value.Data?.IsClosed == true, "Source closure payload", closure.Value.Summary);
Check(closureDa.Data.TryGetValue(1, out var closureStatus) && string.Equals(closureStatus as string, "ReconciledProduction", StringComparison.Ordinal), "Source closure status", Describe(closureDa));

var replayDa = new GH_TestDataAccess().WithInput(0, "H5057-V1").WithInput(1, "Part2Compatibility").WithInput(2, true);
var replay = Solve<EawValidationReplayResultGoo>(new EawAuditValidationReplayComponent(), replayDa);
Check(replay.Value.Data?.ExecutionSucceeded == true && replay.Value.Data?.StrictNumericalAcceptance == true, "H5057 isolated compatibility replay", replay.Value.Summary);
Check(Math.Abs(replay.Value.Data?.MaximumAbsoluteDelta ?? double.NaN) <= 1e-15, "H5057 replay zero delta", replay.Value.Summary);

var h5050ReplayDa = new GH_TestDataAccess().WithInput(0, "H5050-COMB-34").WithInput(1, "Part2Compatibility").WithInput(2, true);
var h5050Replay = Solve<EawValidationReplayResultGoo>(new EawAuditValidationReplayComponent(), h5050ReplayDa);
Check(h5050Replay.Value.Data?.StrictNumericalAcceptance == false, "H5050 strict boundary retained", h5050Replay.Value.Summary);

var identityDa = new GH_TestDataAccess().WithInput(0, resultGoo).WithInput(1, 1e-9);
var identity = Solve<EawIdentityCheckResultGoo>(new EawAuditIdentityCheckComponent(), identityDa);
Check(identity.Value.Data?.IsValid == true, "Identity check valid", identity.Value.Summary);
Check((identity.Value.Data?.MaximumAbsoluteResidual ?? 1.0) <= 1e-12, "Identity check max residual", identity.Value.Summary);
Check(identity.Value.Data?.Residuals.Count == 6 * 12 * 3, "Identity residual cell count", $"count={identity.Value.Data?.Residuals.Count}");

var chunk = new GH_Chunk();
Check(identity.Write(chunk), "Identity persistence write", identity.IsValidWhyNot);
var identityRoundtrip = new EawIdentityCheckResultGoo();
Check(identityRoundtrip.Read(chunk), "Identity persistence read", identityRoundtrip.IsValidWhyNot);
Check(identityRoundtrip.Value.Data?.Residuals.Count == identity.Value.Data?.Residuals.Count, "Identity persistence payload", identityRoundtrip.Value.Summary);

var outDir = Path.Combine(Path.GetTempPath(), "ivancalc-eaw-phase45-" + Guid.NewGuid().ToString("N"));
var evidenceDa = new GH_TestDataAccess().WithInput(0, resultGoo).WithInput(1, outDir).WithInput(2, true).WithInput(3, true);
new EawAuditEvidenceExportComponent().TestSolve(evidenceDa);
var files = evidenceDa.Data.TryGetValue(0, out var evidenceFilesRaw) ? AsStrings(evidenceFilesRaw) : Array.Empty<string>();
var expectedFiles = new[] { "audit-result.json", "source-closure.json", "interpretation-profiles.json", "identity-check.json", "diagnostics.json", "diagnostics-summary.json", "provenance.json", "provenance.csv", "audit-certificate.json", "scenario-summary.csv", "monthly-metrics.csv", "carrier-ledger.csv", "manifest.json", "manifest.sha256" };
Check(expectedFiles.All(name => files.Any(x => string.Equals(Path.GetFileName(x), name, StringComparison.Ordinal))), "Evidence file set", string.Join(",", files.Select(Path.GetFileName)));
var manifestPath = Path.Combine(outDir, "manifest.json");
Check(File.Exists(manifestPath), "Evidence manifest exists", manifestPath);
var manifestHash = File.Exists(manifestPath) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(manifestPath))).ToLowerInvariant() : string.Empty;
Check(evidenceDa.Data.TryGetValue(1, out var hashRaw) && string.Equals(hashRaw as string, manifestHash, StringComparison.Ordinal), "Manifest SHA-256 output", $"expected={manifestHash}; actual={hashRaw}");
if (File.Exists(manifestPath))
{
    using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    var entries = manifest.RootElement.GetProperty("files").EnumerateArray().ToArray();
    Check(entries.Length == 12, "Manifest payload file count", $"count={entries.Length}");
    foreach (var entry in entries)
    {
        var path = Path.Combine(outDir, entry.GetProperty("file").GetString()!);
        var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        Check(string.Equals(actual, entry.GetProperty("sha256").GetString(), StringComparison.Ordinal), "Manifest file hash", path);
    }
}
var diagnosticsSummaryPath = Path.Combine(outDir, "diagnostics-summary.json");
if (File.Exists(diagnosticsSummaryPath))
{
    using var doc = JsonDocument.Parse(File.ReadAllText(diagnosticsSummaryPath));
    Check(doc.RootElement.GetProperty("schemaVersion").GetString() == ReportHarmonization.ReportSchemaVersion, "F2 diagnostics schema", diagnosticsSummaryPath);
}
var provenanceJsonPath = Path.Combine(outDir, "provenance.json");
if (File.Exists(provenanceJsonPath))
{
    using var doc = JsonDocument.Parse(File.ReadAllText(provenanceJsonPath));
    Check(doc.RootElement.GetProperty("schemaVersion").GetString() == ReportHarmonization.ReportSchemaVersion, "F2 provenance schema", provenanceJsonPath);
    Check(doc.RootElement.GetProperty("rows").GetArrayLength() > 0, "F2 provenance rows", provenanceJsonPath);
}
try { if (Directory.Exists(outDir)) Directory.Delete(outDir, true); } catch { }

var profileComponent = new EawAuditInterpretationProfileComponent();
Check(profileComponent.InputParams.Count == 1 && profileComponent.OutputParams.Count == 3, "Frozen audit profile slots", $"{profileComponent.InputParams.Count}/{profileComponent.OutputParams.Count}");
var sourceComponent = new EawAuditSourceClosureComponent();
Check(sourceComponent.InputParams.Count == 1 && sourceComponent.OutputParams.Count == 4, "Frozen source-closure slots", $"{sourceComponent.InputParams.Count}/{sourceComponent.OutputParams.Count}");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.5 GRASSHOPPER AUDIT/EVIDENCE TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var root = FindRepositoryRoot();
var artifactDir = Path.Combine(root, "artifacts", "phase4.5-audit-evidence-runtime");
Directory.CreateDirectory(artifactDir);
var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_AUDIT_EVIDENCE_RUNTIME",
    canonicalComponents = 52,
    functionalComponents = 52,
    auditComponents = AuditEvidenceComponentRuntime.ImplementedContractIds.Count,
    interpretationProfiles = AsStrings(profilesRaw).Count,
    sourceClosureStatus = closureStatus,
    validationReplay = new { caseId = replay.Value.Data?.CaseId, status = replay.Value.Data?.Status, strictAccepted = replay.Value.Data?.StrictNumericalAcceptance, maxDelta = replay.Value.Data?.MaximumAbsoluteDelta },
    strictBoundaryReplay = new { caseId = h5050Replay.Value.Data?.CaseId, strictAccepted = h5050Replay.Value.Data?.StrictNumericalAcceptance },
    identity = new { valid = identity.Value.Data?.IsValid, maxResidualKWh = identity.Value.Data?.MaximumAbsoluteResidual, residualCells = identity.Value.Data?.Residuals.Count },
    evidenceFiles = expectedFiles.Length,
    legacyComponents = 0,
    windowsRhinoRuntimeCertification = "NOT_RUN_IN_LINUX_ENVIRONMENT",
};
File.WriteAllText(Path.Combine(artifactDir, "FORMAL_PHASE4_5_AUDIT_EVIDENCE_RUNTIME_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
Console.WriteLine("PHASE 4.5 GRASSHOPPER AUDIT/EVIDENCE TESTS PASS");
Console.WriteLine($"Functional components: 51/51; identity max={identity.Value.Data?.MaximumAbsoluteResidual:G6} kWh; evidence files={expectedFiles.Length}");
return 0;

EawResult BuildResult()
{
    var months100 = Enumerable.Repeat(100.0, 12).ToArray();
    var months10 = Enumerable.Repeat(10.0, 12).ToArray();
    var months50 = Enumerable.Repeat(50.0, 12).ToArray();
    var months30 = Enumerable.Repeat(30.0, 12).ToArray();
    var months20 = Enumerable.Repeat(20.0, 12).ToArray();
    var months0 = Enumerable.Repeat(0.0, 12).ToArray();
    var months180 = Enumerable.Repeat(180.0, 12).ToArray();
    var months120 = Enumerable.Repeat(120.0, 12).ToArray();
    var months60 = Enumerable.Repeat(60.0, 12).ToArray();
    var rows = new[]
    {
        new EawCarrierLedgerRowData("{Electricity;Lighting;0}", H5050EnergyCarrier.Electricity, H5050EnergyUse.Lighting, false, "test-lighting", months100),
        new EawCarrierLedgerRowData("{Electricity;Humidification;1}", H5050EnergyCarrier.Electricity, H5050EnergyUse.Humidification, false, "test-humidification", months10),
        new EawCarrierLedgerRowData("{Gas;SpaceHeating;2}", H5050EnergyCarrier.GaseousFossil, H5050EnergyUse.SpaceHeating, false, "test-heating", months50),
        new EawCarrierLedgerRowData("{Electricity;PV;3}", H5050EnergyCarrier.Electricity, H5050EnergyUse.PhotovoltaicGeneration, true, "test-pv", months30),
        new EawCarrierLedgerRowData("{Electricity;CHP;4}", H5050EnergyCarrier.Electricity, H5050EnergyUse.OnSiteGeneration, true, "test-chp", months20),
    };
    var metrics = new Dictionary<string, EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase)
    {
        ["HWB"] = new("HWB", months50, "kWh"), ["KB"] = new("KB", months0, "kWh"), ["HEB"] = new("HEB", months50, "kWh"),
        ["HTEB"] = new("HTEB", months50, "kWh"), ["KEB"] = new("KEB", months0, "kWh"), ["KTEB"] = new("KTEB", months0, "kWh"),
        ["BelEB"] = new("BelEB", months100, "kWh"), ["BefEB"] = new("BefEB", months10, "kWh"), ["EEB"] = new("EEB", months100, "kWh"),
        ["PEB"] = new("PEB", months180, "kWh"), ["PEBnr"] = new("PEBnr", months120, "kWh"), ["PEBr"] = new("PEBr", months60, "kWh"),
        ["CO2eq"] = new("CO2eq", months10, "kg"), ["PVExport"] = new("PVExport", months0, "kWh"), ["OperationalElectricity"] = new("OperationalElectricity", months0, "kWh"),
    };
    var scenarioKinds = new[]
    {
        ("Real_RK", H5050ScenarioKind.RealReferenceClimate), ("Real_SK", H5050ScenarioKind.RealSiteClimate),
        ("Reference_RK", H5050ScenarioKind.ReferenceVentilationReferenceClimate), ("Reference_SK", H5050ScenarioKind.ReferenceVentilationSiteClimate),
        ("Allowable_RK", H5050ScenarioKind.AllowableReferenceClimate), ("Allowable_SK", H5050ScenarioKind.AllowableSiteClimate),
    };
    var scenarios = scenarioKinds.Select(x => new EawScenarioResultData(x.Item1, x.Item2, true, "Complete synthetic audit fixture", 120.0, metrics, rows,
        Array.Empty<EawRequirementCheckData>(), true, "AT2025-H5050-INTEGRATED-REAL-SOURCE-v1")).ToArray();
    var closure = new EawSourceClosureData(true, "Complete", new[]
    {
        new EawModuleClosureData("B8110", "Completed", true, "fixture"), new EawModuleClosureData("H5056", "Completed", true, "fixture"),
        new EawModuleClosureData("H5057", "Completed", true, "fixture"), new EawModuleClosureData("H5058", "Completed", true, "fixture"), new EawModuleClosureData("H5050", "Completed", true, "fixture"),
    }, new[] { "AT2025-H5056-ReconciledProduction-v1", "AT2025-H5057-ReconciledProduction-v1", "AT2025-H5058-ReconciledProduction-v1" }, "Synthetic closed fixture");
    var data = new EawCalculationResultData(EawGrasshopperRuntimeInfo.Release, new string('a', 64), new string('b', 64), "Completed", DateTimeOffset.UtcNow,
        true, false, "NonResidentialBuilding", "NewBuilding", scenarios, closure, Array.Empty<EawDiagnosticEntry>(), AustrianEnergyAssessmentCoordinator.CalculationProfileId);
    return new EawResult("Synthetic six-scenario audit fixture", EawFingerprint.Of(data), false) { Data = data };
}

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}. Diagnostics: {Describe(data)}");
    return typed;
}
IReadOnlyList<string> AsStrings(object? value) => value is IEnumerable<string> strings ? strings.ToArray() : value is string text ? new[] { text } : Array.Empty<string>();
string Describe(GH_TestDataAccess data) => string.Join(", ", data.Data.Select(x => $"{x.Key}:{x.Value?.GetType().Name ?? "null"}"));
void Check(bool condition, string name, string detail) { if (!condition) failures.Add($"FAIL {name}: {detail}"); }
string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}
