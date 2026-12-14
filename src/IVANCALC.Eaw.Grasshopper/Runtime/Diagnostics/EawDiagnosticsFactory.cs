using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class EawDiagnosticsFactory
{
    public static EawDiagnosticEntry Info(string code, string message, string? objectId = null, string? path = null) =>
        new(code, "Information", message, objectId, path);

    public static EawDiagnosticEntry Warning(string code, string message, string? objectId = null, string? path = null) =>
        new(code, "Warning", message, objectId, path);

    public static EawDiagnosticEntry Error(string code, string message, string? objectId = null, string? path = null) =>
        new(code, "Error", message, objectId, path);

    public static EawDiagnosticEntry FromCore(Diagnostic d) =>
        new(d.Code, d.Severity.ToString(), d.Message, d.ObjectId, d.PropertyPath)
        {
            NormativeReference = d.NormReference is null ? null : string.Join(" | ", new[]
            {
                d.NormReference.DocumentId,
                "edition=" + d.NormReference.Edition,
                "section=" + d.NormReference.Section,
                d.NormReference.Equation is null ? null : "equation=" + d.NormReference.Equation,
                d.NormReference.Table is null ? null : "table=" + d.NormReference.Table,
                d.NormReference.Annex is null ? null : "annex=" + d.NormReference.Annex,
                d.NormReference.Note,
            }.Where(x => !string.IsNullOrWhiteSpace(x)))
        };

    public static EawDiagnostics Build(string scope, IEnumerable<EawDiagnosticEntry> entries, IEnumerable<EawProvenanceEntry>? provenance = null)
    {
        var materialized = ReportHarmonization.NormalizeDiagnostics(entries);
        var provenanceRows = (provenance ?? Array.Empty<EawProvenanceEntry>()).OrderBy(ReportHarmonization.Format, StringComparer.Ordinal).ToArray();
        var errors = materialized.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
        var warnings = materialized.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
        var summary = $"{scope}: {errors} error(s), {warnings} warning(s), {materialized.Count - errors - warnings} information item(s).";
        if (errors > 0 || warnings > 0)
        {
            var top = materialized
                .Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase))
                .GroupBy(x => x.Code, StringComparer.Ordinal)
                .Select(g => new { Code = g.Key, Count = g.Count(), Errors = g.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)) })
                .OrderByDescending(x => x.Errors)
                .ThenByDescending(x => x.Count)
                .ThenBy(x => x.Code, StringComparer.Ordinal)
                .Take(6)
                .Select(x => $"{x.Code}×{x.Count}");
            summary += " Top: " + string.Join(", ", top) + ".";
            var first = materialized.FirstOrDefault(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase))
                        ?? materialized.FirstOrDefault(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
            if(first is not null)
            {
                var message=(first.Message??string.Empty).Replace("\r"," ").Replace("\n"," ").Trim();
                if(message.Length>260)message=message[..257]+"...";
                summary += $" First: [{first.Code}] {message}.";
            }
        }
        summary += " " + ReportHarmonization.DiagnosticSummary(materialized) + ".";
        return new EawDiagnostics(summary, EawFingerprint.Of(new { diagnostics = materialized, provenance = provenanceRows }), false)
        {
            Entries = materialized,
            Provenance = provenanceRows,
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
    }
}

