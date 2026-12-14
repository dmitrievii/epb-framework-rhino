using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

internal static class ProjectRootValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        var p = c.Project;
        c.RequireText(p.SchemaVersion.Value, "EAW-SCHEMA-001", "Project schema version is required.", null, "schemaVersion");
        if (!string.IsNullOrWhiteSpace(p.SchemaVersion.Value) && !EawProjectSchema.IsSupported(p.SchemaVersion))
            c.Error("EAW-SCHEMA-002", $"Unsupported project schema version '{p.SchemaVersion.Value}'.", null, "schemaVersion");

        c.RequireText(p.ProjectId.Value, "EAW-CORE-001", "Project identifier is required.", null, "projectId");
        var metadata = p.Metadata;
        if (metadata is null)
        {
            c.Error("EAW-META-001", "Project metadata is required.", null, "metadata");
        }
        else
        {
            c.RequireText(metadata.ProjectName, "EAW-META-002", "Project name is required.", null, "metadata.projectName");
            if (metadata.CreatedAtUtc == default)
                c.Error("EAW-META-003", "Project creation timestamp is required.", null, "metadata.createdAtUtc");
            foreach (var document in metadata.InputDocuments)
            {
                var id = document.Id.Value;
                c.RequireText(id, "EAW-META-010", "Input document identifier is required.", id, "metadata.inputDocuments[].id");
                if (!string.IsNullOrWhiteSpace(id) && !c.InputDocumentIds.Add(id))
                    c.Error("EAW-META-011", $"Duplicate input document identifier '{id}'.", id, "metadata.inputDocuments[].id");
                c.RequireText(document.Title, "EAW-META-012", $"Input document '{id}' title is required.", id, "metadata.inputDocuments[].title");
                if (document.Sha256 is { Length: > 0 } hash && !IsSha256(hash))
                    c.Error("EAW-META-013", $"Input document '{id}' SHA-256 must contain exactly 64 hexadecimal characters.", id, "metadata.inputDocuments[].sha256");
            }
        }

        var r = p.RegulatoryContext;
        if (r is null)
        {
            c.Error("EAW-REG-001", "Regulatory context is required.", null, "regulatoryContext");
            return;
        }

        c.RequireText(r.CountryCode, "EAW-REG-002", "Country code is required.", null, "regulatoryContext.countryCode");
        if (!string.IsNullOrWhiteSpace(r.CountryCode) && (r.CountryCode.Length != 2 || !r.CountryCode.All(char.IsLetter)))
            c.Error("EAW-REG-003", "Country code must be a two-letter code.", null, "regulatoryContext.countryCode");
        c.RequireText(r.BundeslandCode, "EAW-REG-004", "Bundesland code is required.", null, "regulatoryContext.bundeslandCode");
        c.RequireText(r.NormativeProfileId.Value, "EAW-REG-005", "Normative profile identifier is required.", null, "regulatoryContext.normativeProfileId");
        c.RequireText(r.NormPackageEdition, "EAW-REG-006", "Normative package edition is required.", null, "regulatoryContext.normPackageEdition");
        if (r.AssessmentDate.Year is < 2000 or > 2100)
            c.Error("EAW-REG-007", "Assessment date is outside the supported evidence range 2000..2100.", null, "regulatoryContext.assessmentDate");
    }

    private static bool IsSha256(string value) =>
        value.Length == 64 && value.All(Uri.IsHexDigit);
}
