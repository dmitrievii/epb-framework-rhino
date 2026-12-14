using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 7.22 Stage-F report/provenance policy. It does not resolve missing physics or normative
/// mappings. It only projects already-owned evidence into one deterministic audit vocabulary.
/// </summary>
public static class ReportHarmonization
{
    public const string ReportSchemaVersion = "2.0";

    public const string StatusInfo = "INFO";
    public const string StatusWarning = "WARNING";
    public const string StatusFailed = "FAILED";
    public const string StatusUnresolved = "UNRESOLVED";
    public const string StatusUnsupported = "UNSUPPORTED";
    public const string StatusDeprecated = "DEPRECATED";

    public const string OriginSource = "SOURCE";
    public const string OriginDefault = "DEFAULT";
    public const string OriginOverride = "OVERRIDE";
    public const string OriginDerived = "DERIVED";
    public const string OriginValidation = "VALIDATION";

    public const string ResolutionResolved = "RESOLVED";
    public const string ResolutionUnresolved = "UNRESOLVED";

    public static IReadOnlyList<EawDiagnosticEntry> NormalizeDiagnostics(IEnumerable<EawDiagnosticEntry> entries) =>
        (entries ?? Array.Empty<EawDiagnosticEntry>())
            .Select(NormalizeDiagnostic)
            .OrderByDescending(x => SeverityRank(x.Severity))
            .ThenByDescending(x => StatusRank(x.Status))
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.Path, StringComparer.Ordinal)
            .ThenBy(x => x.Message, StringComparer.Ordinal)
            .ToArray();

    public static EawDiagnosticEntry NormalizeDiagnostic(EawDiagnosticEntry entry)
    {
        var status = string.IsNullOrWhiteSpace(entry.Status) ? InferStatus(entry) : entry.Status.Trim().ToUpperInvariant();
        var hint = string.IsNullOrWhiteSpace(entry.ResolutionHint) ? Hint(status) : entry.ResolutionHint;
        return entry with { Status = status, ResolutionHint = hint };
    }

    public static EawDiagnosticEntry Unresolved(string code, string message, string? objectId = null, string? path = null) =>
        new(code, "Warning", message, objectId, path) { Status = StatusUnresolved, ResolutionHint = Hint(StatusUnresolved) };

    public static EawDiagnosticEntry Unsupported(string code, string message, string? objectId = null, string? path = null, bool blocking = true) =>
        new(code, blocking ? "Error" : "Warning", message, objectId, path) { Status = StatusUnsupported, ResolutionHint = Hint(StatusUnsupported) };

    public static EawDiagnosticEntry Deprecated(string code, string message, string? objectId = null, string? path = null) =>
        new(code, "Warning", message, objectId, path) { Status = StatusDeprecated, ResolutionHint = Hint(StatusDeprecated) };

    public static string DiagnosticSummary(IReadOnlyList<EawDiagnosticEntry> entries)
    {
        var normalized = NormalizeDiagnostics(entries);
        var groups = normalized.GroupBy(x => x.Status, StringComparer.Ordinal)
            .OrderByDescending(g => StatusRank(g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key}×{g.Count()}")
            .ToArray();
        return groups.Length == 0 ? "states: none" : "states: " + string.Join(", ", groups);
    }

    public static string DeprecationMessage(string legacyConcept, string canonicalConcept) =>
        $"DEPRECATED compatibility route '{legacyConcept}'. Existing definitions remain load-compatible, but new authoring should use '{canonicalConcept}'. No legacy route is exposed as a production selector.";

    public static string CanonicalReplacement(string contractId) => contractId switch
    {
        "eaw.project.model" => "EPB Model",
        "eaw.geometry.zone" => "Zone Generator",
        "eaw.profile.occupancy" or "eaw.profile.use-context" => "Indoor Conditions",
        "eaw.system.presets" or "eaw.system.building-systems" => "Systems",
        "eaw.renewable.solar-thermal" => "Solar Thermal",
        "eaw.renewable.photovoltaic" => "Photovoltaic",
        "eaw.system.advanced.heating-system" => "Heating / DHW",
        "eaw.system.advanced.cooling-generator" => "Cooling Generator",
        "eaw.system.advanced.cooling-system" => "Cooling",
        _ => "current canonical Stage-F production workflow",
    };

    public static IReadOnlyList<EawProvenanceEntry> Collect(EawModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var rows = new List<EawProvenanceEntry>();
        var project = model.CoreProject;
        if (project is not null)
        {
            Add(rows, "Building", project.Building.Name, "BuildingDefinition", project.Building.Provenance);
            foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                Add(rows, "Use", zone.Id.Value, "UsageProfile", zone.Provenance, itemId: zone.UsageProfileId.Value);
            foreach (var item in project.OpaqueElements.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                Add(rows, "Envelope", item.Id.Value, "OpaqueElement", item.Provenance);
            foreach (var item in project.TransparentElements.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                Add(rows, "Envelope", item.Id.Value, "TransparentElement", item.Provenance);
            foreach (var item in project.LinearThermalBridges.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                Add(rows, "ThermalBridge", item.Id.Value, "Psi", item.Provenance);
            foreach (var item in project.PointThermalBridges.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                Add(rows, "ThermalBridge", item.Id.Value, "Chi", item.Provenance);
            rows.Add(new EawProvenanceEntry("RegulatoryContext", project.ProjectId.Value, "NormativeProfile",
                OriginSource, ResolutionResolved, project.RegulatoryContext.NormativeProfileId.Value)
            {
                Edition = project.RegulatoryContext.NormPackageEdition,
                Reference = project.RegulatoryContext.CountryCode + "/" + project.RegulatoryContext.BundeslandCode,
                Note = $"assessment={project.RegulatoryContext.AssessmentType}; category={project.RegulatoryContext.BuildingCategory}",
            });
        }

        if (model.ResolvedEpbModel is { } resolved)
        {
            rows.Add(FromSourceReference("Climate", resolved.Climate.Id, "Dataset", resolved.Climate.Provenance));
            foreach (var junction in resolved.AnnexDInterfaces.OrderBy(x => x.PairId, StringComparer.Ordinal))
                rows.Add(FromSourceReference("InterzoneCoupling", junction.PairId, "AnnexD", junction.Source));
        }

        if (model.Systems?.TechnicalSystemSelections is { } selections)
        {
            foreach (var selection in new[] { selections.Heating, selections.Cooling, selections.Ventilation, selections.Dhw })
            {
                var origin = selection.Mode == EawSubsystemAuthoringMode.Custom ? OriginOverride
                    : selection.Mode == EawSubsystemAuthoringMode.PresetReference ? OriginDefault : OriginSource;
                rows.Add(new EawProvenanceEntry("Systems", selection.Service, "Subsystem", origin, ResolutionResolved, selection.Source)
                {
                    ItemId = selection.PresetId ?? selection.CustomContractTypeId ?? "NOT_INSTALLED",
                    Note = selection.CustomFingerprint is null ? null : "customFingerprint=" + selection.CustomFingerprint,
                });
            }
        }

        if (model.SystemPresetManifest is { } manifest)
        {
            rows.Add(new EawProvenanceEntry("Systems", "PresetManifest", "Defaults", OriginDefault, ResolutionResolved, manifest.SourceNote)
            {
                ItemId = $"H={manifest.HeatingPresetId}; C={manifest.CoolingPresetId}; V={manifest.VentilationPresetId}; L={manifest.LightingTechnology}",
                Note = string.Join(" | ", manifest.DefaultAssumptions ?? Array.Empty<string>()),
            });
        }

        return Deduplicate(rows);
    }

    public static IReadOnlyList<EawProvenanceEntry> Collect(EawCalculationResultData result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Provenance.Count > 0) return Deduplicate(result.Provenance);
        var rows = new List<EawProvenanceEntry>();
        foreach (var profile in result.SourceClosure.InterpretationProfiles.OrderBy(x => x, StringComparer.Ordinal))
            rows.Add(new EawProvenanceEntry("Calculation", result.CalculationFingerprint, "InterpretationProfile", OriginSource, ResolutionResolved, profile));
        foreach (var scenario in result.Scenarios.OrderBy(x => x.ScenarioId, StringComparer.Ordinal))
        {
            rows.Add(new EawProvenanceEntry("Scenario", scenario.ScenarioId, "ExecutionProfile", OriginSource, scenario.IsComplete ? ResolutionResolved : ResolutionUnresolved, scenario.ExecutionProfileId));
            foreach (var carrier in scenario.CarrierLedger.OrderBy(x => x.Path, StringComparer.Ordinal))
                rows.Add(new EawProvenanceEntry("CarrierLedger", scenario.ScenarioId, carrier.Path, OriginDerived, ResolutionResolved, carrier.SourceId)
                {
                    ItemId = $"{carrier.Carrier}/{carrier.Use}",
                });
        }
        return Deduplicate(rows);
    }

    public static EawProvenanceEntry FromSourceReference(string scope, string objectId, string propertyPath, EpbSourceReference source)
    {
        var origin = source.EvidenceStatus switch
        {
            EpbSourceEvidenceStatus.InformativeDefault or EpbSourceEvidenceStatus.NationalTemplate => OriginDefault,
            EpbSourceEvidenceStatus.Derived => OriginDerived,
            EpbSourceEvidenceStatus.ValidationFixture or EpbSourceEvidenceStatus.ReverseEngineered => OriginValidation,
            EpbSourceEvidenceStatus.DeclaredProductData or EpbSourceEvidenceStatus.ExternalMeasuredData => OriginSource,
            _ => OriginSource,
        };
        var reference = string.Join("; ", new[]
        {
            source.Clause is null ? null : "clause=" + source.Clause,
            source.Equation is null ? null : "eq=" + source.Equation,
            source.Table is null ? null : "table=" + source.Table,
            source.NationalAnnex is null ? null : "annex=" + source.NationalAnnex,
        }.Where(x => x is not null));
        return new EawProvenanceEntry(scope, objectId, propertyPath, origin, ResolutionResolved, source.StandardId)
        {
            Edition = source.Edition,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference,
            Note = source.Note,
        };
    }

    public static string Format(EawProvenanceEntry row)
    {
        static string V(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
        return string.Join(" | ", new[]
        {
            $"scope={V(row.Scope)}", $"object={V(row.ObjectId)}", $"property={V(row.PropertyPath)}",
            $"origin={V(row.Origin)}", $"resolution={V(row.Resolution)}", $"source={V(row.SourceId)}",
            $"edition={V(row.Edition)}", $"reference={V(row.Reference)}", $"item={V(row.ItemId)}",
            $"library={V(row.LibraryId)}", $"version={V(row.LibraryVersion)}", $"revision={V(row.Revision)}", $"note={V(row.Note)}",
        });
    }

    public static object DiagnosticsSummaryObject(IReadOnlyList<EawDiagnosticEntry> entries)
    {
        var normalized = NormalizeDiagnostics(entries);
        return new
        {
            schemaVersion = ReportSchemaVersion,
            total = normalized.Count,
            errors = normalized.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)),
            warnings = normalized.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase)),
            states = normalized.GroupBy(x => x.Status, StringComparer.Ordinal).OrderBy(x => x.Key, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal),
            topCodes = normalized.GroupBy(x => x.Code, StringComparer.Ordinal).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).Take(20)
                .Select(x => new { code = x.Key, count = x.Count(), status = x.Select(y => y.Status).Distinct(StringComparer.Ordinal).OrderBy(y => y, StringComparer.Ordinal).ToArray() }).ToArray(),
        };
    }

    private static void Add(List<EawProvenanceEntry> rows, string scope, string objectId, string propertyPath, ValueProvenance? source, string? itemId = null)
    {
        if (source is null)
        {
            rows.Add(new EawProvenanceEntry(scope, objectId, propertyPath, OriginDerived, ResolutionUnresolved, "UNSPECIFIED")
            {
                ItemId = itemId,
                Note = "Prepared object has no ValueProvenance token; F2 reports the gap and does not infer a source.",
            });
            return;
        }
        var origin = ResolveOrigin(source);
        rows.Add(new EawProvenanceEntry(scope, objectId, propertyPath, origin, ResolutionResolved, source.SourceId)
        {
            Reference = source.DocumentReferenceId?.Value,
            ItemId = itemId ?? source.ProductIdentifier,
            Note = Join(source.TestStandard, source.TestCondition, source.Note),
        });
    }

    private static string ResolveOrigin(ValueProvenance p)
    {
        if (p.EvidenceType == EvidenceType.NormativeDefault) return OriginDefault;
        var token = (p.SourceId ?? string.Empty).ToUpperInvariant();
        if (token.Contains("OVERRIDE", StringComparison.Ordinal) || token.Contains("PROJECT_", StringComparison.Ordinal)) return OriginOverride;
        return p.EvidenceType switch
        {
            EvidenceType.UserDeclared or EvidenceType.DesignValue or EvidenceType.Measured or EvidenceType.AccreditedTestReport => OriginSource,
            _ => OriginSource,
        };
    }

    private static IReadOnlyList<EawProvenanceEntry> Deduplicate(IEnumerable<EawProvenanceEntry> rows) =>
        rows.GroupBy(Format, StringComparer.Ordinal).Select(x => x.First())
            .OrderBy(x => x.Scope, StringComparer.Ordinal).ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal).ThenBy(x => x.SourceId, StringComparer.Ordinal).ToArray();

    private static string InferStatus(EawDiagnosticEntry entry)
    {
        var text = (entry.Code + " " + entry.Message).ToUpperInvariant();
        if (text.Contains("DEPRECATED", StringComparison.Ordinal) || text.Contains("COMPATIBILITY SHIM", StringComparison.Ordinal)) return StatusDeprecated;
        if (text.Contains("UNSUPPORTED", StringComparison.Ordinal) || text.Contains("NOT SUPPORTED", StringComparison.Ordinal) || text.Contains("CANNOT SOLVE", StringComparison.Ordinal)) return StatusUnsupported;
        if (text.Contains("UNRESOLVED", StringComparison.Ordinal) || text.Contains("NOT RESOLVED", StringComparison.Ordinal) || text.Contains("SOURCE-OPEN", StringComparison.Ordinal) || text.Contains("SOURCE OPEN", StringComparison.Ordinal) || text.Contains("PENDING", StringComparison.Ordinal)) return StatusUnresolved;
        if (string.Equals(entry.Severity, "Error", StringComparison.OrdinalIgnoreCase)) return StatusFailed;
        if (string.Equals(entry.Severity, "Warning", StringComparison.OrdinalIgnoreCase)) return StatusWarning;
        return StatusInfo;
    }

    private static string Hint(string status) => status switch
    {
        StatusUnresolved => "Provide the missing source-backed input or explicit override and rerun. Empty override remains AUTO; no numerical fallback is synthesized.",
        StatusUnsupported => "Use a supported source-closed route or provide the missing normative/physics source. The calculation remains fail-closed.",
        StatusDeprecated => "Replace this compatibility route with the named canonical production component. Existing GUIDs remain load-compatible.",
        StatusFailed => "Correct the reported invalid input, topology or ownership conflict and rerun.",
        _ => string.Empty,
    };

    private static int SeverityRank(string severity) => severity.ToUpperInvariant() switch { "ERROR" => 3, "WARNING" => 2, _ => 1 };
    private static int StatusRank(string status) => status switch { StatusFailed => 6, StatusUnsupported => 5, StatusUnresolved => 4, StatusDeprecated => 3, StatusWarning => 2, _ => 1 };
    private static string? Join(params string?[] values)
    {
        var parts = values.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).ToArray();
        return parts.Length == 0 ? null : string.Join(" | ", parts);
    }
}
