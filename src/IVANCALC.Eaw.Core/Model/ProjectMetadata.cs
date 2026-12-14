using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>Traceable document used to prepare one or more EAW input values.</summary>
public sealed record InputDocumentReference(
    DocumentReferenceId Id,
    string Title,
    InputDocumentKind Kind,
    string? Revision = null,
    DateOnly? DocumentDate = null,
    string? LocationOrUri = null,
    string? Sha256 = null);

/// <summary>Non-physical project metadata retained in serialized calculation evidence.</summary>
public sealed record ProjectMetadata
{
    public string ProjectName { get; init; }
    public string? ProjectNumber { get; init; }
    public string? PreparedBy { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public IReadOnlyList<InputDocumentReference> InputDocuments { get; init; }
    public string? Notes { get; init; }

    public ProjectMetadata(
        string projectName,
        string? projectNumber,
        string? preparedBy,
        DateTimeOffset createdAtUtc,
        IReadOnlyList<InputDocumentReference>? inputDocuments = null,
        string? notes = null)
    {
        ProjectName = projectName;
        ProjectNumber = projectNumber;
        PreparedBy = preparedBy;
        CreatedAtUtc = createdAtUtc;
        InputDocuments = (inputDocuments ?? Array.Empty<InputDocumentReference>()).ToArray();
        Notes = notes;
    }
}
