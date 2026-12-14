using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Core.Diagnostics;

public enum DiagnosticSeverity { Information, Warning, Error }

/// <summary>Stable, structured diagnostic suitable for Grasshopper, CLI and audit reports.</summary>
public sealed record Diagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    string? ObjectId = null,
    string? PropertyPath = null,
    NormReference? NormReference = null);

public sealed record ValidationResult
{
    public IReadOnlyList<Diagnostic> Diagnostics { get; }
    public IReadOnlyList<Diagnostic> Errors { get; }
    public IReadOnlyList<Diagnostic> Warnings { get; }
    public IReadOnlyList<Diagnostic> Information { get; }
    public bool IsValid => Errors.Count == 0;

    public ValidationResult(IReadOnlyList<Diagnostic>? diagnostics)
    {
        Diagnostics = (diagnostics ?? Array.Empty<Diagnostic>())
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
        Errors = Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).ToArray();
        Warnings = Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Warning).ToArray();
        Information = Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Information).ToArray();
    }
}
