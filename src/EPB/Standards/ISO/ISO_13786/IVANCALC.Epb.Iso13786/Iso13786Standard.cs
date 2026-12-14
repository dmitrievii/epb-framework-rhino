using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso13786;

public static class Iso13786Standard
{
    public const string StandardId = "EN_ISO_13786";
    public const string Edition = "EN ISO 13786:2017 / ISO 13786:2017 corrected version 2018-03; ÖNORM national issue 2019-02-01";
    public const string SourceIssueFormula26 = "ISO13786-SRC-001";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Thermal performance of building components — Dynamic thermal characteristics — Calculation methods",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[] { new EpbModuleReference(EpbModule.M2Building, 9) },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(string? clause = null, string? equation = null, string? table = null, string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);
}
