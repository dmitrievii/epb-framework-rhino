namespace IVANCALC.Epb.Core.Provenance;

public enum EpbSourceEvidenceStatus
{
    Normative,
    NationallyDetermined,
    ValidationFixture,
    ReverseEngineered,
    Derived,
    DeclaredProductData,
    ExternalMeasuredData,
    InformativeDefault,
    NationalTemplate,
    ExternalDependency,
}

/// <summary>Traceability token attached to normative or derived quantities.</summary>
public sealed record EpbSourceReference(
    string StandardId,
    string? Edition,
    string? Clause = null,
    string? Equation = null,
    string? Table = null,
    string? NationalAnnex = null,
    EpbSourceEvidenceStatus EvidenceStatus = EpbSourceEvidenceStatus.Normative,
    string? Note = null);
