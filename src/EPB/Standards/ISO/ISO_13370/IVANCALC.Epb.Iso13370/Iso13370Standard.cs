using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso13370;

public static class Iso13370Standard
{
    public const string StandardId = "EN_ISO_13370";
    public const string Edition = "EN ISO 13370:2017 / ISO 13370:2017; ÖNORM national issue 2018-02-01";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Thermal performance of buildings — Heat transfer via the ground — Calculation methods",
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
}

public sealed class Iso13370DependencyRequiredException : InvalidOperationException
{
    public string RequiredStandardId { get; }
    public Iso13370DependencyRequiredException(string requiredStandardId, string message) : base(message) => RequiredStandardId = requiredStandardId;
}
