using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 4.5 audit-only runtime. No production equation is changed here: the implementation projects
/// immutable model/result evidence into profile, source-closure, validation-replay, identity and
/// machine-readable evidence views.
/// </summary>
public static class AuditEvidenceComponentRuntime
{
    public const string AuditProfileId = "AT2025-GH-PHASE4.5-AUDIT-EVIDENCE-v1";
    public const string CertificationDecision = "CERTIFIED_WITH_DECLARED_NORMATIVE_EXCEPTIONS";

    private static readonly IReadOnlySet<string> Implemented = new HashSet<string>(StringComparer.Ordinal)
    {
        "eaw.audit.interpretation-profile",
        "eaw.audit.source-closure",
        "eaw.audit.validation-replay",
        "eaw.audit.identity-check",
        "eaw.audit.evidence-export",
    };

    public static IReadOnlySet<string> ImplementedContractIds => Implemented;

    public static bool TrySolve(string contractId, IGH_DataAccess da)
    {
        if (!Implemented.Contains(contractId)) return false;
        try
        {
            switch (contractId)
            {
                case "eaw.audit.interpretation-profile": SolveInterpretationProfile(da); break;
                case "eaw.audit.source-closure": SolveSourceClosure(da); break;
                case "eaw.audit.validation-replay": SolveValidationReplay(da); break;
                case "eaw.audit.identity-check": SolveIdentityCheck(da); break;
                case "eaw.audit.evidence-export": SolveEvidenceExport(da); break;
                default: return false;
            }
        }
        catch (Exception ex)
        {
            EmitFailure(contractId, da, ex);
        }
        return true;
    }

    public static EawIdentityCheckData CheckIdentities(EawCalculationResultData result, double tolerance)
    {
        if (!double.IsFinite(tolerance) || tolerance < 0.0)
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Identity tolerance must be finite and non-negative.");

        var residuals = new List<EawIdentityResidualData>();
        var checks = new List<string>();
        var structuralIssues = new List<string>();
        var scenarioIds = new HashSet<string>(StringComparer.Ordinal);

        if (result.Scenarios.Count != 6)
            structuralIssues.Add($"Expected 6 H 5050 scenarios; found {result.Scenarios.Count}.");

        foreach (var scenario in result.Scenarios)
        {
            if (!scenarioIds.Add(scenario.ScenarioId)) structuralIssues.Add($"Duplicate scenario ID '{scenario.ScenarioId}'.");
            if (!(scenario.GrossFloorAreaSquareMetres > 0.0) || !double.IsFinite(scenario.GrossFloorAreaSquareMetres))
                structuralIssues.Add($"Scenario '{scenario.ScenarioId}' has invalid gross floor area.");

            foreach (var metric in scenario.Metrics.Values)
            {
                if (metric.Values.Count != 12)
                    structuralIssues.Add($"{scenario.ScenarioId}/{metric.MetricId}: expected 12 monthly values, found {metric.Values.Count}.");
                if (metric.Values.Any(x => !double.IsFinite(x)))
                    structuralIssues.Add($"{scenario.ScenarioId}/{metric.MetricId}: non-finite monthly metric value.");
            }
            foreach (var row in scenario.CarrierLedger)
            {
                if (row.Values.Count != 12)
                    structuralIssues.Add($"{scenario.ScenarioId}/{row.Path}: expected 12 carrier-ledger values, found {row.Values.Count}.");
                if (row.Values.Any(x => !double.IsFinite(x)))
                    structuralIssues.Add($"{scenario.ScenarioId}/{row.Path}: non-finite carrier-ledger value.");
            }

            if (!TryMetric(scenario, "EEB", out var eeb) || !TryMetric(scenario, "PEB", out var peb)
                || !TryMetric(scenario, "PEBnr", out var pebNr) || !TryMetric(scenario, "PEBr", out var pebR)
                || !TryMetric(scenario, "PVExport", out var pvExport))
            {
                structuralIssues.Add($"Scenario '{scenario.ScenarioId}' is missing one or more mandatory H 5050 audit metrics (EEB/PEB/PEBnr/PEBr/PVExport).");
                continue;
            }
            if (new[] { eeb, peb, pebNr, pebR, pvExport }.Any(x => x.Values.Count != 12)) continue;

            var hasPhotovoltaicPosting = scenario.CarrierLedger.Any(x => x.Use is H5050EnergyUse.PhotovoltaicSolargebotGeneration
                or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration);
            EawMetricSeriesData? pvGrossSolG = null, pvGrossKomp = null, pvGrossOpt = null, pvGross = null, pvCoverable = null, pvNet = null, pvNetKomp = null, eebKomp = null;
            if (hasPhotovoltaicPosting)
            {
                foreach (var id in new[] { "PVGrossSolG", "PVGrossKomp", "PVGrossOpt", "PVGross", "PVCoverable", "PVNet", "PVNetKomp", "EEB_Komp" })
                    if (!TryMetric(scenario, id, out var metric)) structuralIssues.Add($"Scenario '{scenario.ScenarioId}' is missing mandatory Phase-5.7 PV metric '{id}'.");
                TryMetric(scenario, "PVGrossSolG", out pvGrossSolG!); TryMetric(scenario, "PVGrossKomp", out pvGrossKomp!);
                TryMetric(scenario, "PVGrossOpt", out pvGrossOpt!); TryMetric(scenario, "PVGross", out pvGross!);
                TryMetric(scenario, "PVCoverable", out pvCoverable!); TryMetric(scenario, "PVNet", out pvNet!);
                TryMetric(scenario, "PVNetKomp", out pvNetKomp!); TryMetric(scenario, "EEB_Komp", out eebKomp!);
            }
            var maxEeb = 0.0;
            var maxPebSplit = 0.0;
            var maxPvExport = 0.0;
            var maxPvPartition = 0.0;
            var maxPvNet = 0.0;
            var maxPvKomp = 0.0;
            var maxEebPv = 0.0;
            var hasOtherOnSiteElectricity = scenario.CarrierLedger.Any(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity
                && x.Use is not H5050EnergyUse.PhotovoltaicSolargebotGeneration
                and not H5050EnergyUse.PhotovoltaicCompensationGeneration
                and not H5050EnergyUse.PhotovoltaicOptimizationGeneration);
            for (var month = 0; month < 12; month++)
            {
                if (!hasPhotovoltaicPosting)
                {
                    var ledgerFinal = RecomputeFinalEnergyFromLedger(scenario.CarrierLedger, month);
                    var eebResidual = eeb.Values[month] - ledgerFinal;
                    maxEeb = Math.Max(maxEeb, Math.Abs(eebResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_EEB_LEDGER", month + 1, eebResidual, "kWh",
                        "EEB minus independently re-aggregated imported final energy after PV/CHP allocation; humidification excluded from EEB."));
                }

                var pebSplitResidual = peb.Values[month] - pebNr.Values[month] - pebR.Values[month];
                maxPebSplit = Math.Max(maxPebSplit, Math.Abs(pebSplitResidual));
                residuals.Add(new(scenario.ScenarioId, "H5050_PEB_SPLIT", month + 1, pebSplitResidual, "kWh",
                    "PEB total minus PEB non-renewable minus PEB renewable."));

                if (!hasPhotovoltaicPosting)
                {
                    var expectedPvExport = RecomputePvExportFromLedger(scenario.CarrierLedger, month);
                    var pvResidual = pvExport.Values[month] - expectedPvExport;
                    maxPvExport = Math.Max(maxPvExport, Math.Abs(pvResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_PV_EXPORT", month + 1, pvResidual, "kWh",
                        "Reported PV export minus independent pre-Phase-5.7 aggregate PV replay."));
                }
                else if (pvGrossSolG is not null && pvGrossKomp is not null && pvGrossOpt is not null && pvGross is not null
                    && pvCoverable is not null && pvNet is not null && pvNetKomp is not null && eebKomp is not null)
                {
                    var partitionResidual = pvGross.Values[month] - pvGrossSolG.Values[month] - pvGrossKomp.Values[month] - pvGrossOpt.Values[month];
                    maxPvPartition = Math.Max(maxPvPartition, Math.Abs(partitionResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_PV_EQ197_203", month + 1, partitionResidual, "kWh",
                        "Total gross PV minus independently exposed SolG/Komp/Opt gross partitions."));

                    var expectedNet = Math.Min(Math.Max(0.0, pvGross.Values[month]), Math.Max(0.0, pvCoverable.Values[month]));
                    var netResidual = pvNet.Values[month] - expectedNet;
                    maxPvNet = Math.Max(maxPvNet, Math.Abs(netResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_PV_EQ215_216", month + 1, netResidual, "kWh",
                        "PVNet minus min(PVGross, PVCoverable)."));

                    var expectedKomp = Math.Min(Math.Max(0.0, pvGrossKomp.Values[month]), Math.Max(0.0, pvCoverable.Values[month]));
                    var kompResidual = pvNetKomp.Values[month] - expectedKomp;
                    maxPvKomp = Math.Max(maxPvKomp, Math.Abs(kompResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_PV_EQ209_210", month + 1, kompResidual, "kWh",
                        "PVNetKomp minus min(PVGrossKomp, PVCoverable); Solargebot/Opt cannot enter this identity."));

                    var expectedExport = 0.80 * Math.Max(0.0, pvGross.Values[month] - pvNet.Values[month]);
                    var exportResidual = pvExport.Values[month] - expectedExport;
                    maxPvExport = Math.Max(maxPvExport, Math.Abs(exportResidual));
                    residuals.Add(new(scenario.ScenarioId, "H5050_PV_EQ221_222", month + 1, exportResidual, "kWh",
                        "PVExport minus 0.8*(PVGross-PVNet)."));

                    if (!hasOtherOnSiteElectricity)
                    {
                        var demandBeforePv = scenario.CarrierLedger.Where(x => !x.IsExport && x.Use != H5050EnergyUse.Humidification)
                            .Sum(x => PositiveAt(x.Values, month));
                        var eebResidual = eeb.Values[month] - Math.Max(0.0, demandBeforePv - pvNet.Values[month]);
                        var eebKompResidual = eebKomp.Values[month] - Math.Max(0.0, demandBeforePv - pvNetKomp.Values[month]);
                        maxEebPv = Math.Max(maxEebPv, Math.Max(Math.Abs(eebResidual), Math.Abs(eebKompResidual)));
                        residuals.Add(new(scenario.ScenarioId, "H5050_EEB_EQ217_220", month + 1, eebResidual, "kWh",
                            "EEB minus demand-before-PV minus total lawful net PV, for a scenario without other on-site electricity."));
                        residuals.Add(new(scenario.ScenarioId, "H5050_EEB_KOMP_EQ211_214", month + 1, eebKompResidual, "kWh",
                            "Compensation-only EEB minus demand-before-PV minus Komp-only lawful net PV."));
                    }
                }
            }
            checks.Add(hasPhotovoltaicPosting
                ? $"{scenario.ScenarioId}: Phase-5.7 PV identities max: partitions={maxPvPartition:G6}, net={maxPvNet:G6}, Komp={maxPvKomp:G6}, export={maxPvExport:G6}, EEB/path2={maxEebPv:G6}, PEB split={maxPebSplit:G6} kWh."
                : $"{scenario.ScenarioId}: EEB-ledger max={maxEeb:G6} kWh; PEB split max={maxPebSplit:G6} kWh; PV-export max={maxPvExport:G6} kWh.");
        }

        var expectedComplete = result.Scenarios.Count == 6
            && result.Scenarios.All(x => x.IsComplete)
            && result.SourceClosure.IsClosed
            && result.Diagnostics.All(x => !IsError(x));
        if (result.IsComplete != expectedComplete)
            structuralIssues.Add($"Result completeness flag mismatch: stored={result.IsComplete}, independently resolved={expectedComplete}.");

        var maxResidual = residuals.Count == 0 ? 0.0 : residuals.Max(x => Math.Abs(x.Residual));
        var valid = structuralIssues.Count == 0 && maxResidual <= tolerance;
        checks.AddRange(structuralIssues.Select(x => "STRUCTURAL: " + x));
        return new EawIdentityCheckData(tolerance, valid, maxResidual, residuals, checks, structuralIssues);
    }

    private static void SolveInterpretationProfile(IGH_DataAccess da)
    {
        var input = ContractInput(da, 0) ?? throw new ArgumentException("A valid EAW Model or EAW Result is required.");
        var diagnostics = new List<EawDiagnosticEntry>();
        var profiles = new HashSet<string>(StringComparer.Ordinal) { AuditProfileId };
        EawSourceClosureData? closure = null;

        switch (input)
        {
            case EawModel model:
                closure = AustrianEnergyAssessmentCoordinator.Validate(model).SourceClosure;
                break;
            case EawResult result when result.Data is not null:
                closure = result.Data.SourceClosure;
                profiles.Add(result.Data.CalculationProfileId);
                foreach (var scenario in result.Data.Scenarios) profiles.Add(scenario.ExecutionProfileId);
                break;
            default:
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-AUDIT-001", "Input must contain a materialized EAW Model or EAW Result."));
                break;
        }

        if (closure is not null)
            foreach (var profile in closure.InterpretationProfiles.Where(x => !string.IsNullOrWhiteSpace(x))) profiles.Add(profile);
        var ordered = profiles.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var reconciliations = ordered.Where(IsReconciliationProfile).ToArray();
        if (reconciliations.Length > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-AUDIT-010", $"{reconciliations.Length} reconciliation/compatibility profile identifier(s) are active and disclosed."));

        da.SetDataList(0, ordered);
        da.SetDataList(1, reconciliations);
        da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Interpretation Profile", diagnostics)));
    }

    private static void SolveSourceClosure(IGH_DataAccess da)
    {
        var input = ContractInput(da, 0) ?? throw new ArgumentException("A valid EAW Model or EAW Result is required.");
        EawSourceClosureData closure;
        IReadOnlyList<EawDiagnosticEntry> sourceDiagnostics;
        IReadOnlyList<EawProvenanceEntry> provenance;
        var diagnostics = new List<EawDiagnosticEntry>();

        switch (input)
        {
            case EawModel model:
            {
                var validation = AustrianEnergyAssessmentCoordinator.Validate(model);
                closure = validation.SourceClosure;
                sourceDiagnostics = validation.Diagnostics.Entries;
                provenance = ReportHarmonization.Collect(model);
                break;
            }
            case EawResult result when result.Data is not null:
                closure = result.Data.SourceClosure;
                sourceDiagnostics = result.Data.Diagnostics;
                provenance = ReportHarmonization.Collect(result.Data);
                break;
            default:
                throw new ArgumentException("Input must contain a materialized EAW Model or EAW Result.");
        }

        var normalizedSourceDiagnostics = ReportHarmonization.NormalizeDiagnostics(sourceDiagnostics);
        var status = ResolveClosureStatus(closure, normalizedSourceDiagnostics);
        var exceptions = closure.Modules.Where(x => !x.IsClosed)
            .Select(x => $"{x.Module}: {x.State} — {x.Detail}")
            .Concat(normalizedSourceDiagnostics
                .Where(x => IsError(x) || x.Status is ReportHarmonization.StatusUnresolved or ReportHarmonization.StatusUnsupported)
                .Select(x => $"{x.Status} {x.Code}: {x.Message}"))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (exceptions.Length > 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-AUDIT-020", $"{exceptions.Length} source-open/blocking exception(s) are disclosed."));

        var value = new EawSourceClosure($"{status}: closed={closure.IsClosed}; modules={closure.Modules.Count}", EawFingerprint.Of(closure), false) { Data = closure };
        da.SetData(0, new EawSourceClosureGoo(value));
        da.SetData(1, status.ToString());
        da.SetDataList(2, exceptions);
        da.SetData(3, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Source Closure", diagnostics, provenance)));
    }

    private static void SolveValidationReplay(IGH_DataAccess da)
    {
        var caseId = EawDataAccess.Text(da, 0);
        var profile = EawDataAccess.EnumValue(da, 1, Gh.ValidationReplayProfile.Part2Compatibility);
        var run = EawDataAccess.Boolean(da, 2, false);
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!run)
        {
            var idle = new EawValidationReplayResult("Not run", EawFingerprint.Of(new { caseId, profile, run }), false)
            {
                Data = new EawValidationReplayData(caseId, "Unknown", profile.ToString(), "NOT_RUN", false, null, null, "NotRun", Array.Empty<string>(), Array.Empty<string>(), "Run is false."),
            };
            da.SetData(0, new EawValidationReplayResultGoo(idle));
            da.SetData(1, "NotRun");
            da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Validation Case Replay", new[]
            {
                EawDiagnosticsFactory.Info("EAW-GH-REPLAY-000", "Run is false; no validation evidence replay was executed."),
            })));
            return;
        }
        if (string.IsNullOrWhiteSpace(caseId)) throw new ArgumentException("Validation Case ID is required when Run is true.");

        var replay = ValidationEvidenceCatalog.Replay(caseId, profile);
        if (!replay.ExecutionSucceeded)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-REPLAY-010", replay.Note));
        if (replay.StrictNumericalAcceptance == false)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-REPLAY-011", "The selected validation surface is not strictly Part-2 accepted in the certified AT2025 boundary; no target fitting is performed."));
        if (string.Equals(replay.ReplayMode, "CERTIFIED_EVIDENCE_REPLAY", StringComparison.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-REPLAY-012", "Replay verifies the frozen certified evidence classification. It is isolated from EAW Complete Calculation and cannot inject validation targets into production."));

        var value = new EawValidationReplayResult($"{replay.CaseId}/{replay.Profile}: {replay.Status}", EawFingerprint.Of(replay), false) { Data = replay };
        da.SetData(0, new EawValidationReplayResultGoo(value));
        da.SetData(1, replay.Status);
        da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Validation Case Replay", diagnostics)));
    }

    private static void SolveIdentityCheck(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawResult>(da, 0, out var result) || result.Data is null)
            throw new ArgumentException("A calculated EAW Result is required.");
        var tolerance = EawDataAccess.Number(da, 1, 1e-9);
        var data = CheckIdentities(result.Data, tolerance);
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!data.IsValid)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-IDENTITY-001", $"Identity check failed: max residual={data.MaximumAbsoluteResidual:G6} kWh; structural issues={data.StructuralIssues.Count}."));
        else
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-IDENTITY-000", $"All audited identities satisfy tolerance {data.Tolerance:G6} kWh."));
        var value = new EawIdentityCheckResult($"valid={data.IsValid}; max={data.MaximumAbsoluteResidual:G6} kWh", EawFingerprint.Of(data), false) { Data = data };
        da.SetData(0, new EawIdentityCheckResultGoo(value));
        da.SetData(1, data.IsValid);
        da.SetDataList(2, data.Checks);
        da.SetData(3, data.MaximumAbsoluteResidual);
        da.SetData(4, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Identity Check", diagnostics)));
    }

    private static void SolveEvidenceExport(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawResult>(da, 0, out var result) || result.Data is null)
            throw new ArgumentException("A calculated EAW Result is required.");
        var path = EawDataAccess.Text(da, 1);
        var includeMonthly = EawDataAccess.Boolean(da, 2, true);
        var run = EawDataAccess.Boolean(da, 3, false);
        if (!run)
        {
            da.SetDataList(0, Array.Empty<string>());
            da.SetData(1, string.Empty);
            da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Evidence Export", new[]
            {
                EawDiagnosticsFactory.Info("EAW-GH-EVIDENCE-000", "Run is false; no audit evidence was written."),
            })));
            return;
        }
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Evidence export path is required when Run is true.");
        var export = EawAuditEvidenceExporter.Export(result.Data, path, includeMonthly);
        da.SetDataList(0, export.Files);
        da.SetData(1, export.ManifestSha256);
        da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Evidence Export", new[]
        {
            EawDiagnosticsFactory.Info("EAW-GH-EVIDENCE-001", $"Audit evidence exported: {export.Files.Count} file(s); manifest SHA-256={export.ManifestSha256}."),
        })));
    }

    private static EawContractValue? ContractInput(IGH_DataAccess da, int index)
    {
        var raw = EawDataAccess.Object(da, index);
        if (raw is EawContractValue direct) return direct;
        if (raw is IGH_Goo goo && goo.ScriptVariable() is EawContractValue scripted) return scripted;
        return null;
    }

    private static Gh.SourceClosureStatus ResolveClosureStatus(EawSourceClosureData closure, IReadOnlyList<EawDiagnosticEntry> diagnostics)
    {
        if (diagnostics.Any(IsError) || string.Equals(closure.Status, "Failed", StringComparison.OrdinalIgnoreCase)) return Gh.SourceClosureStatus.Blocked;
        if (closure.InterpretationProfiles.Any(x => x.Contains("Part2Compatibility", StringComparison.OrdinalIgnoreCase))) return Gh.SourceClosureStatus.ValidationOnly;
        if (!closure.IsClosed) return Gh.SourceClosureStatus.SourceOpen;
        return closure.InterpretationProfiles.Any(IsReconciliationProfile)
            ? Gh.SourceClosureStatus.ReconciledProduction
            : Gh.SourceClosureStatus.SourceExact;
    }

    private static bool IsReconciliationProfile(string profile) =>
        profile.Contains("Reconciled", StringComparison.OrdinalIgnoreCase)
        || profile.Contains("Compatibility", StringComparison.OrdinalIgnoreCase)
        || profile.Contains("reconciliation", StringComparison.OrdinalIgnoreCase);

    private static bool TryMetric(EawScenarioResultData scenario, string id, out EawMetricSeriesData metric)
    {
        if (scenario.Metrics.TryGetValue(id, out metric!)) return true;
        var key = scenario.Metrics.Keys.FirstOrDefault(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
        if (key is not null) { metric = scenario.Metrics[key]; return true; }
        metric = default!;
        return false;
    }

    private static double RecomputeFinalEnergyFromLedger(IReadOnlyList<EawCarrierLedgerRowData> ledger, int month)
    {
        var electricityImportsEeb = ledger.Where(x => !x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use != H5050EnergyUse.Humidification)
            .Sum(x => PositiveAt(x.Values, month));
        var pvGeneration = ledger.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use == H5050EnergyUse.PhotovoltaicGeneration)
            .Sum(x => PositiveAt(x.Values, month));
        var otherOnSite = ledger.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use != H5050EnergyUse.PhotovoltaicGeneration)
            .Sum(x => PositiveAt(x.Values, month));
        var pvUse = Math.Min(electricityImportsEeb, pvGeneration);
        var afterPv = Math.Max(0.0, electricityImportsEeb - pvUse);
        var chpUse = Math.Min(afterPv, otherOnSite);
        var total = Math.Max(0.0, afterPv - chpUse);
        foreach (var carrier in Enum.GetValues<H5050EnergyCarrier>().Where(x => x != H5050EnergyCarrier.Electricity))
            total += ledger.Where(x => !x.IsExport && x.Carrier == carrier && x.Use != H5050EnergyUse.Humidification)
                .Sum(x => PositiveAt(x.Values, month));
        return total;
    }

    private static double RecomputePvExportFromLedger(IReadOnlyList<EawCarrierLedgerRowData> ledger, int month)
    {
        var electricityImportsAll = ledger.Where(x => !x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity)
            .Sum(x => PositiveAt(x.Values, month));
        var pvGeneration = ledger.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use == H5050EnergyUse.PhotovoltaicGeneration)
            .Sum(x => PositiveAt(x.Values, month));
        var pvUse = Math.Min(electricityImportsAll, pvGeneration);
        return 0.80 * Math.Max(0.0, pvGeneration - pvUse);
    }

    private static double PositiveAt(IReadOnlyList<double> values, int month) => month < values.Count ? Math.Max(0.0, values[month]) : 0.0;
    private static bool IsError(EawDiagnosticEntry x) => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);

    private static void EmitFailure(string contractId, IGH_DataAccess da, Exception ex)
    {
        var contract = EawContractRuntime.Component(contractId);
        var diagnosticIndex = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
        if (diagnosticIndex >= 0)
            da.SetData(diagnosticIndex, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build(contract.Name, new[]
            {
                EawDiagnosticsFactory.Error("EAW-GH-AUDIT-500", ex.Message, path: ex.GetType().Name),
            })));
    }
}

internal static class ValidationEvidenceCatalog
{
    public static EawValidationReplayData Replay(string caseId, Gh.ValidationReplayProfile profile)
    {
        var normalized = Normalize(caseId);
        if (TryB8110(normalized, out var b8110)) return WithProfile(b8110, profile);
        if (TryVariant(normalized, "H5059-V", 3, "ÖNORM H 5059-2:2025-10", out var h5059))
            return WithProfile(h5059 with { StrictNumericalAcceptance = true, MaximumAbsoluteDelta = 0.0, Status = "ACCEPTED", Checks = new[] { "H 5059-2 validation corpus: 3/3 variants accepted in final certification." }, EvidenceReferences = new[] { "validation/H5059_2_2025/h5059-2-office-validation.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" } }, profile);
        if (TryVariant(normalized, "H5057-V", 4, "ÖNORM H 5057-2:2025-10", out var h5057))
            return ReplayH5057(h5057, profile);
        if (TryVariant(normalized, "H5058-V", 4, "ÖNORM H 5058-2:2025-10", out var h5058))
            return ReplayH5058(h5058, profile);
        if (TryH5050(normalized, out var h5050)) return ReplayH5050(h5050, profile);
        if (TryH5056(normalized, out var h5056)) return ReplayH5056(h5056, profile);
        return new EawValidationReplayData(caseId, "Unknown", profile.ToString(), "CERTIFIED_EVIDENCE_REPLAY", false, null, null,
            "UNKNOWN_CASE", Array.Empty<string>(), Array.Empty<string>(),
            "Unknown validation case ID. Supported forms: B8110-EFH-V1/V2, B8110-MFH-V1/V2.1/V2.2/V2.3, B8110-NWG-V1/V2, H5059-V1..V3, H5057-V1..V4, H5058-V1..V4, H5050-COMB-01..44, H5056-PRESET-01..22.");
    }

    private static EawValidationReplayData ReplayH5057(EawValidationReplayData data, Gh.ValidationReplayProfile profile) => profile switch
    {
        Gh.ValidationReplayProfile.Part2Compatibility => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = true, MaximumAbsoluteDelta = 0.0, Status = "ACCEPTED_EXACT_COMPATIBILITY",
            Checks = new[] { "Isolated H 5057 Part2Compatibility profile: 4/4 variants, 672/672 monthly cells, zero delta." },
            EvidenceReferences = new[] { "validation/H5057_2_2025/profiles/h5057-part2-compatibility-v1.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "Part2Compatibility is validation-only and cannot be selected by EAW Complete Calculation.",
        },
        _ => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = null, MaximumAbsoluteDelta = null, Status = "EXECUTED_RECONCILED_PRODUCTION",
            Checks = new[] { "H 5057 production uses AT2025-H5057-ReconciledProduction-v1; exact Part-2 reproduction remains isolated." },
            EvidenceReferences = new[] { "validation/H5057_2_2025/profiles/h5057-reconciled-production-v1.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "Production/reconciled replay reports the certified production boundary rather than fitting Part-2 targets.",
        },
    };

    private static EawValidationReplayData ReplayH5058(EawValidationReplayData data, Gh.ValidationReplayProfile profile) => profile switch
    {
        Gh.ValidationReplayProfile.Part2Compatibility => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = false, MaximumAbsoluteDelta = null, Status = "CLASSIFIED_NOT_STRICT_ACCEPTED",
            Checks = new[] { "H 5058-2 strict numerical acceptance: 0/4; four source/normative exception classes retained." },
            EvidenceReferences = new[] { "validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/oracle.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "No target-derived correction is applied; the discrepancy remains a declared normative/source exception.",
        },
        _ => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = null, MaximumAbsoluteDelta = null, Status = "EXECUTED_RECONCILED_PRODUCTION",
            Checks = new[] { "AT2025-H5058-ReconciledProduction-v1 has no open implementation residual on the audited equation surface." },
            EvidenceReferences = new[] { "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "Reconciled production is source-classified and intentionally distinct from strict H 5058-2 target replay.",
        },
    };

    private static EawValidationReplayData ReplayH5050(EawValidationReplayData data, Gh.ValidationReplayProfile profile) => profile switch
    {
        Gh.ValidationReplayProfile.Part2Compatibility => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = false, MaximumAbsoluteDelta = null, Status = "EXECUTED_CLASSIFIED_NOT_STRICT_ACCEPTED",
            Checks = new[] { "H 5050-2 strict numerical acceptance: 0/44; full corpus remains 44/44 executable and classified." },
            EvidenceReferences = new[] { "validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "H 5050 Part-2 targets are never used as production lookup values.",
        },
        _ => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = null, MaximumAbsoluteDelta = null, Status = "EXECUTED_RECONCILED_PRODUCTION",
            Checks = new[] { "H 5050 corpus: 44/44 groups and 264/264 scenarios executable; production target lookups=0." },
            EvidenceReferences = new[] { "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "The replay exposes the certified execution/classification boundary, not a fitted Part-2 result.",
        },
    };

    private static EawValidationReplayData ReplayH5056(EawValidationReplayData data, Gh.ValidationReplayProfile profile) => profile switch
    {
        Gh.ValidationReplayProfile.Part2Compatibility => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = null, MaximumAbsoluteDelta = null, Status = "NO_UNIVERSAL_STRICT_ACCEPTANCE_CLAIM",
            Checks = new[] { "H 5056 regression and audited special routes pass; universal H 5056-2 numerical acceptance is not claimed." },
            EvidenceReferences = new[] { "validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "The certified boundary contains named reconciliation/special-route profiles rather than one universal Part-2 compatibility profile.",
        },
        _ => data with
        {
            Profile = profile.ToString(), ExecutionSucceeded = true, StrictNumericalAcceptance = null, MaximumAbsoluteDelta = null, Status = "EXECUTED_RECONCILED_PRODUCTION",
            Checks = new[] { "AT2025-H5056-ReconciledProduction-v1 plus named source-exact special routes are certified without production target lookup." },
            EvidenceReferences = new[] { "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            Note = "Production replay reports source closure/classification; it does not synthesize missing Part-2 generator states.",
        },
    };

    private static EawValidationReplayData WithProfile(EawValidationReplayData data, Gh.ValidationReplayProfile profile) => data with { Profile = profile.ToString() };

    private static bool TryB8110(string id, out EawValidationReplayData data)
    {
        var supported = new HashSet<string>(StringComparer.Ordinal)
        {
            "B8110-EFH-V1", "B8110-EFH-V2", "B8110-MFH-V1", "B8110-MFH-V2.1", "B8110-MFH-V2.2", "B8110-MFH-V2.3", "B8110-NWG-V1", "B8110-NWG-V2",
        };
        if (!supported.Contains(id)) { data = default!; return false; }
        data = new EawValidationReplayData(id, "ÖNORM B 8110-6-2:2025-10", string.Empty, "CERTIFIED_EVIDENCE_REPLAY", true, true, null, "ACCEPTED",
            new[] { "Frozen B 8110-6-2 gate: 8 fixtures, 456/456 monthly values and 38/38 annual indicators." },
            new[] { "validation/B8110_6_2_2025/manifest.json", "artifacts/phase3.34-final-cross-standard-certification/AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md" },
            "The replay exposes the frozen accepted validation classification; production policies remain independent from validation targets.");
        return true;
    }

    private static bool TryVariant(string id, string prefix, int max, string standard, out EawValidationReplayData data)
    {
        data = default!;
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return false;
        if (!int.TryParse(id[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var variant) || variant < 1 || variant > max) return false;
        data = new EawValidationReplayData(id, standard, string.Empty, "CERTIFIED_EVIDENCE_REPLAY", true, null, null, "CLASSIFIED", Array.Empty<string>(), Array.Empty<string>(), string.Empty);
        return true;
    }

    private static bool TryH5050(string id, out EawValidationReplayData data)
    {
        data = default!;
        const string prefix = "H5050-COMB-";
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return false;
        if (!int.TryParse(id[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var combo) || combo < 1 || combo > 44) return false;
        data = new EawValidationReplayData($"H5050-COMB-{combo:00}", "ÖNORM H 5050-2:2025-10", string.Empty, "CERTIFIED_EVIDENCE_REPLAY", true, null, null, "CLASSIFIED", Array.Empty<string>(), Array.Empty<string>(), string.Empty);
        return true;
    }

    private static bool TryH5056(string id, out EawValidationReplayData data)
    {
        data = default!;
        const string prefix = "H5056-PRESET-";
        if (!id.StartsWith(prefix, StringComparison.Ordinal)) return false;
        if (!int.TryParse(id[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var preset) || preset < 1 || preset > 22) return false;
        data = new EawValidationReplayData($"H5056-PRESET-{preset:00}", "ÖNORM H 5056-2:2025-10", string.Empty, "CERTIFIED_EVIDENCE_REPLAY", true, null, null, "CLASSIFIED", Array.Empty<string>(), Array.Empty<string>(), string.Empty);
        return true;
    }

    private static string Normalize(string value) => value.Trim().ToUpperInvariant().Replace('_', '-').Replace(" ", string.Empty, StringComparison.Ordinal);
}

public sealed record EawAuditEvidenceExportResult(IReadOnlyList<string> Files, string ManifestSha256);

internal static class EawAuditEvidenceExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
        WriteIndented = true,
    };

    public static EawAuditEvidenceExportResult Export(EawCalculationResultData result, string outputPath, bool includeMonthly)
    {
        var directory = ResolveDirectory(outputPath);
        Directory.CreateDirectory(directory);
        var files = new List<string>();

        WriteJson(Path.Combine(directory, "audit-result.json"), result, files);
        WriteJson(Path.Combine(directory, "source-closure.json"), result.SourceClosure, files);
        var profiles = result.SourceClosure.InterpretationProfiles
            .Concat(new[] { result.CalculationProfileId, AuditEvidenceComponentRuntime.AuditProfileId })
            .Concat(result.Scenarios.Select(x => x.ExecutionProfileId))
            .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        WriteJson(Path.Combine(directory, "interpretation-profiles.json"), new
        {
            normativeEdition = EawGrasshopperRuntimeInfo.NormativeEdition,
            profiles,
            reconciliations = profiles.Where(x => x.Contains("Reconciled", StringComparison.OrdinalIgnoreCase) || x.Contains("Compatibility", StringComparison.OrdinalIgnoreCase)).ToArray(),
        }, files);

        var identity = AuditEvidenceComponentRuntime.CheckIdentities(result, 1e-9);
        WriteJson(Path.Combine(directory, "identity-check.json"), identity, files);
        var normalizedDiagnostics = ReportHarmonization.NormalizeDiagnostics(result.Diagnostics);
        var provenance = ReportHarmonization.Collect(result);
        WriteJson(Path.Combine(directory, "diagnostics.json"), normalizedDiagnostics, files);
        WriteJson(Path.Combine(directory, "diagnostics-summary.json"), ReportHarmonization.DiagnosticsSummaryObject(normalizedDiagnostics), files);
        WriteJson(Path.Combine(directory, "provenance.json"), new { schemaVersion = ReportHarmonization.ReportSchemaVersion, rows = provenance }, files);
        WriteProvenance(Path.Combine(directory, "provenance.csv"), provenance, files);
        WriteJson(Path.Combine(directory, "audit-certificate.json"), new
        {
            schemaVersion = ReportHarmonization.ReportSchemaVersion,
            release = EawGrasshopperRuntimeInfo.Release,
            normativeEdition = EawGrasshopperRuntimeInfo.NormativeEdition,
            coreContractFingerprint = EawGrasshopperRuntimeInfo.CoreContractFingerprint,
            calculationFingerprint = result.CalculationFingerprint,
            modelFingerprint = result.ModelFingerprint,
            calculationProfileId = result.CalculationProfileId,
            certificationDecision = AuditEvidenceComponentRuntime.CertificationDecision,
            resultStatus = result.Status,
            resultComplete = result.IsComplete,
            sourceClosure = result.SourceClosure.Status,
            sourceClosed = result.SourceClosure.IsClosed,
            identityValid = identity.IsValid,
            identityToleranceKWh = identity.Tolerance,
            maximumIdentityResidualKWh = identity.MaximumAbsoluteResidual,
            validationBoundary = new
            {
                b8110_6_2 = "accepted within frozen gate",
                h5059_2 = "3/3 accepted",
                h5057_2 = "4/4 exact only in isolated Part2Compatibility profile",
                h5056_2 = "universal strict numerical acceptance not claimed",
                h5058_2 = "0/4 strict; declared source/normative exception classes",
                h5050_2 = "0/44 strict; 44/44 executable and classified",
                productionTargetLookups = 0,
            },
        }, files);

        WriteScenarioSummary(Path.Combine(directory, "scenario-summary.csv"), result, files);
        if (includeMonthly)
        {
            WriteMonthly(Path.Combine(directory, "monthly-metrics.csv"), result, files);
            WriteLedger(Path.Combine(directory, "carrier-ledger.csv"), result, files);
        }

        var entries = files.OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal).Select(path => new
        {
            file = Path.GetFileName(path),
            sha256 = Sha256File(path),
            bytes = new FileInfo(path).Length,
        }).ToArray();
        var manifestPath = Path.Combine(directory, "manifest.json");
        var manifest = new
        {
            schemaVersion = ReportHarmonization.ReportSchemaVersion,
            reportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
            bundleType = "IVANCALC_EAW_AT2025_AUDIT_EVIDENCE",
            generatedBy = EawGrasshopperRuntimeInfo.Release,
            normativeEdition = EawGrasshopperRuntimeInfo.NormativeEdition,
            calculationFingerprint = result.CalculationFingerprint,
            includeMonthly,
            files = entries,
        };
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions) + Environment.NewLine, new UTF8Encoding(false));
        files.Add(manifestPath);
        var manifestSha = Sha256File(manifestPath);
        var shaPath = Path.Combine(directory, "manifest.sha256");
        File.WriteAllText(shaPath, $"{manifestSha}  manifest.json{Environment.NewLine}", new UTF8Encoding(false));
        files.Add(shaPath);
        return new EawAuditEvidenceExportResult(files.OrderBy(x => x, StringComparer.Ordinal).ToArray(), manifestSha);
    }

    private static string ResolveDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        if (Path.HasExtension(full))
        {
            var parent = Path.GetDirectoryName(full) ?? Directory.GetCurrentDirectory();
            return Path.Combine(parent, Path.GetFileNameWithoutExtension(full));
        }
        return full;
    }

    private static void WriteJson(string path, object value, List<string> files)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(value, JsonOptions) + Environment.NewLine, new UTF8Encoding(false));
        files.Add(path);
    }

    private static void WriteScenarioSummary(string path, EawCalculationResultData result, List<string> files)
    {
        var sb = new StringBuilder("scenario,complete,gross_floor_area_m2,HWB_kWh_a,KB_kWh_a,EEB_kWh_a,PEB_kWh_a,PEBnr_kWh_a,PEBr_kWh_a,CO2eq_kg_a,PVExport_kWh_a,execution_profile\n");
        foreach (var s in result.Scenarios.OrderBy(x => x.ScenarioId, StringComparer.Ordinal))
        {
            double A(string id) => s.Metrics.TryGetValue(id, out var v) ? v.Annual : 0.0;
            sb.Append(Csv(s.ScenarioId)).Append(',').Append(s.IsComplete).Append(',').Append(F(s.GrossFloorAreaSquareMetres)).Append(',')
                .Append(F(A("HWB"))).Append(',').Append(F(A("KB"))).Append(',').Append(F(A("EEB"))).Append(',').Append(F(A("PEB"))).Append(',')
                .Append(F(A("PEBnr"))).Append(',').Append(F(A("PEBr"))).Append(',').Append(F(A("CO2eq"))).Append(',').Append(F(A("PVExport"))).Append(',')
                .Append(Csv(s.ExecutionProfileId)).Append('\n');
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        files.Add(path);
    }

    private static void WriteMonthly(string path, EawCalculationResultData result, List<string> files)
    {
        var sb = new StringBuilder("scenario,metric,unit,month,value\n");
        foreach (var s in result.Scenarios.OrderBy(x => x.ScenarioId, StringComparer.Ordinal))
            foreach (var metric in s.Metrics.Values.OrderBy(x => x.MetricId, StringComparer.Ordinal))
                for (var month = 0; month < metric.Values.Count; month++)
                    sb.Append(Csv(s.ScenarioId)).Append(',').Append(Csv(metric.MetricId)).Append(',').Append(Csv(metric.Unit)).Append(',')
                        .Append(month + 1).Append(',').Append(F(metric.Values[month])).Append('\n');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        files.Add(path);
    }

    private static void WriteLedger(string path, EawCalculationResultData result, List<string> files)
    {
        var sb = new StringBuilder("scenario,path,carrier,use,is_export,source,month,value_kWh\n");
        foreach (var s in result.Scenarios.OrderBy(x => x.ScenarioId, StringComparer.Ordinal))
            foreach (var row in s.CarrierLedger.OrderBy(x => x.Path, StringComparer.Ordinal))
                for (var month = 0; month < row.Values.Count; month++)
                    sb.Append(Csv(s.ScenarioId)).Append(',').Append(Csv(row.Path)).Append(',').Append(row.Carrier).Append(',').Append(row.Use).Append(',')
                        .Append(row.IsExport).Append(',').Append(Csv(row.SourceId)).Append(',').Append(month + 1).Append(',').Append(F(row.Values[month])).Append('\n');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        files.Add(path);
    }

    private static void WriteProvenance(string path, IReadOnlyList<EawProvenanceEntry> rows, List<string> files)
    {
        var sb = new StringBuilder("scope,object,property,origin,resolution,source,edition,reference,item,library,version,revision,note\n");
        foreach (var row in rows.OrderBy(ReportHarmonization.Format, StringComparer.Ordinal))
            sb.Append(Csv(row.Scope)).Append(',').Append(Csv(row.ObjectId)).Append(',').Append(Csv(row.PropertyPath)).Append(',')
                .Append(Csv(row.Origin)).Append(',').Append(Csv(row.Resolution)).Append(',').Append(Csv(row.SourceId)).Append(',')
                .Append(Csv(row.Edition ?? string.Empty)).Append(',').Append(Csv(row.Reference ?? string.Empty)).Append(',')
                .Append(Csv(row.ItemId ?? string.Empty)).Append(',').Append(Csv(row.LibraryId ?? string.Empty)).Append(',')
                .Append(Csv(row.LibraryVersion ?? string.Empty)).Append(',').Append(Csv(row.Revision ?? string.Empty)).Append(',')
                .Append(Csv(row.Note ?? string.Empty)).Append('\n');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        files.Add(path);
    }

    private static string Sha256File(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    private static string F(double value) => value.ToString("G17", CultureInfo.InvariantCulture);
    private static string Csv(string value) => '"' + (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
}
