using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.En16798;

public static class En16798Standard
{
    public const string StandardId = "EN_16798_1";
    public const string Edition = "EN 16798-1:2019; ÖNORM EN 16798-1 consolidated edition 2024-03-01 incl. Austrian national amendment 2023";
    public const string SourceIssueAnnexCXlsmOfficeSingle = "EN16798-SRC-001";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Energy performance of buildings — Ventilation for buildings — Part 1: Indoor environmental input parameters — Module M1-6",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[] { new EpbModuleReference(EpbModule.M1Overarching, 6) },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(
        string? clause = null,
        string? equation = null,
        string? table = null,
        string? nationalAnnex = null,
        string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, nationalAnnex, evidence, note);

    public static EpbSourceReference AnnexB(string table, string? note = null) =>
        Source("Annex B", table: table, note: note, evidence: EpbSourceEvidenceStatus.InformativeDefault);

    public static EpbSourceReference AnnexC(string? note = null) =>
        Source("Annex C", note: note, evidence: EpbSourceEvidenceStatus.InformativeDefault);
}
