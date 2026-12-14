using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso10077;

public static class Iso10077Standard
{
    public const string StandardId = "EN_ISO_10077_1";
    public const string Edition = "EN ISO 10077-1:2017 / ISO 10077-1:2017 corrected version 2020-02; ÖNORM issue 2020-11-01";
    public const string DetailedFrameStandardId = "EN_ISO_10077_2";
    public const string DetailedFrameEdition = "EN ISO 10077-2:2017 / ISO 10077-2:2017; ÖNORM issue 2018-02-01";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Thermal performance of windows, doors and shutters — Calculation of thermal transmittance — Part 1: General",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[] { new EpbModuleReference(EpbModule.M2Building, 5) },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(
        string? clause = null,
        string? equation = null,
        string? table = null,
        string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);

    public static EpbSourceReference Tr52022Source(string? table = null, string? note = null) =>
        new("ISO_TR_52022_2", "CEN ISO/TR 52022-2:2017", Table: table,
            EvidenceStatus: EpbSourceEvidenceStatus.Derived,
            Note: string.IsNullOrWhiteSpace(note) ? "Informative technical-report data; not a normative provision." : note);

    public static EpbSourceReference ExternalPart2Source(string? note = null) =>
        new(DetailedFrameStandardId, DetailedFrameEdition, EvidenceStatus: EpbSourceEvidenceStatus.ExternalMeasuredData,
            Note: note ?? "Externally supplied detailed frame/edge result. No ISO 10077-2 two-dimensional solver is implemented in Phase 7.2.");
}

public sealed class Iso10077DetailedMethodRequiredException : InvalidOperationException
{
    public string RequiredStandardId { get; }
    public Iso10077DetailedMethodRequiredException(string message, string requiredStandardId = Iso10077Standard.DetailedFrameStandardId) : base(message) => RequiredStandardId = requiredStandardId;
}
