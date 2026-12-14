namespace IVANCALC.Eaw.Core.Normative;

/// <summary>Machine-readable pointer to the exact normative source of a rule or result.</summary>
public sealed record NormReference(
    string DocumentId,
    string Edition,
    string Section,
    string? Equation = null,
    string? Table = null,
    string? Annex = null,
    string? Note = null);
