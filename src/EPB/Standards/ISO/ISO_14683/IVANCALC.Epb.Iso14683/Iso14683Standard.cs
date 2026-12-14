using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso14683;

public static class Iso14683Standard
{
    public const string StandardId = "EN_ISO_14683";
    public const string Edition = "EN ISO 14683:2017 / ISO 14683:2017; ÖNORM national issue 2018-02-01";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Thermal bridges in building construction — Linear thermal transmittance — Simplified methods and default values",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[] { new EpbModuleReference(EpbModule.M2Building, 5) },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(string? clause = null, string? equation = null, string? table = null, string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);
}
