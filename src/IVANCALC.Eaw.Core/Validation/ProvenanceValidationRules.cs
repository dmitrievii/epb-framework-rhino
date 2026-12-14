using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

internal static class ProvenanceValidationRules
{
    public static void Validate(
        ProjectValidationContext c,
        ValueProvenance? provenance,
        string? objectId,
        string path,
        EvidenceType? declaredEvidenceType)
    {
        var requiresMeasured = declaredEvidenceType is EvidenceType.Measured or EvidenceType.AccreditedTestReport;
        if (provenance is null)
        {
            if (c.Options.RequireProvenanceForAllPreparedValues || (c.Options.RequireProvenanceForMeasuredValues && requiresMeasured))
                c.Error("EAW-PROV-001", "Required value provenance is missing.", objectId, path);
            return;
        }

        c.RequireText(provenance.SourceId, "EAW-PROV-002", "Provenance source identifier is required.", objectId, path + ".sourceId");
        if (declaredEvidenceType.HasValue && provenance.EvidenceType != declaredEvidenceType.Value)
            c.Error("EAW-PROV-003", $"Provenance evidence type '{provenance.EvidenceType}' does not match declared evidence type '{declaredEvidenceType.Value}'.", objectId, path + ".evidenceType");
        if (provenance.DocumentReferenceId is { } documentId && !c.InputDocumentIds.Contains(documentId.Value))
            c.Error("EAW-PROV-004", $"Provenance references unknown input document '{documentId.Value}'.", objectId, path + ".documentReferenceId");
    }
}
