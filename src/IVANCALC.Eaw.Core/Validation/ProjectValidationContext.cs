using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

internal sealed class ProjectValidationContext
{
    public EawProject Project { get; }
    public EawProjectValidationOptions Options { get; }
    public List<Diagnostic> Diagnostics { get; } = new();
    public HashSet<string> ZoneIds { get; } = new(StringComparer.Ordinal);
    public HashSet<string> InputDocumentIds { get; } = new(StringComparer.Ordinal);

    public ProjectValidationContext(EawProject project, EawProjectValidationOptions options)
    {
        Project = project;
        Options = options;
    }

    public void Error(string code, string message, string? objectId = null, string? path = null) =>
        Diagnostics.Add(new Diagnostic(code, DiagnosticSeverity.Error, message, objectId, path));

    public void Warning(string code, string message, string? objectId = null, string? path = null) =>
        Diagnostics.Add(new Diagnostic(code, DiagnosticSeverity.Warning, message, objectId, path));

    public void Info(string code, string message, string? objectId = null, string? path = null) =>
        Diagnostics.Add(new Diagnostic(code, DiagnosticSeverity.Information, message, objectId, path));

    public static bool IsFinite(double value) => double.IsFinite(value);

    public void RequireText(string? value, string code, string message, string? objectId, string path)
    {
        if (string.IsNullOrWhiteSpace(value)) Error(code, message, objectId, path);
    }

    public void RequirePositive(double value, string code, string message, string? objectId, string path)
    {
        if (!double.IsFinite(value) || value <= 0.0) Error(code, message, objectId, path);
    }

    public void RequireNonNegative(double value, string code, string message, string? objectId, string path)
    {
        if (!double.IsFinite(value) || value < 0.0) Error(code, message, objectId, path);
    }

    public void RequireFinite(double value, string code, string message, string? objectId, string path)
    {
        if (!double.IsFinite(value)) Error(code, message, objectId, path);
    }

    public void RequireRange(double value, double minimum, double maximum, string code, string message, string? objectId, string path)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum) Error(code, message, objectId, path);
    }

    public bool RequireKnownZone(string zoneId, string objectId, string path)
    {
        if (ZoneIds.Contains(zoneId)) return true;
        Error("EAW-ZONE-010", $"Object '{objectId}' references unknown zone '{zoneId}'.", objectId, path);
        return false;
    }

    public bool ApproximatelyEqual(double actual, double expected, double absoluteTolerance)
    {
        var tolerance = Math.Max(absoluteTolerance, Math.Abs(expected) * Options.AggregateRelativeTolerance);
        return double.IsFinite(actual) && double.IsFinite(expected) && Math.Abs(actual - expected) <= tolerance;
    }
}
