using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso52010;

public static class Iso52010Standard
{
    public const string StandardId = "EN_ISO_52010_1";
    public const string Edition = "EN ISO 52010-1:2017 / ISO 52010-1:2017; ÖNORM issue 2018-02-01";

    public const string SourceIssuePerezK = "ISO52010-SRC-001";
    public const string SourceIssueEquationReferences = "ISO52010-SRC-002";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Energy performance of buildings — External climatic conditions — Part 1: Conversion of climatic data for energy calculations",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[] { new EpbModuleReference(EpbModule.M1Overarching, 13) },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(
        string? clause = null,
        string? equation = null,
        string? table = null,
        string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);
}
