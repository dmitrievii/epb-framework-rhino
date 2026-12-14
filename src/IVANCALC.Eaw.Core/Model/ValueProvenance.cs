using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>Traceable origin of a prepared input value supplied to the EAW calculation boundary.</summary>
public sealed record ValueProvenance(
    EvidenceType EvidenceType,
    string SourceId,
    DocumentReferenceId? DocumentReferenceId = null,
    string? ProductIdentifier = null,
    string? TestStandard = null,
    string? TestCondition = null,
    string? Note = null);
