using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso6946;

public static class Iso6946Standard
{
    public const string StandardId = "EN_ISO_6946";
    public const string Edition = "EN ISO 6946:2017 / ISO 6946:2017, corrected version 2021-12; ÖNORM national issue 2023-12-15";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Building components and building elements — Thermal resistance and thermal transmittance — Calculation methods",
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

public sealed class Iso6946DetailedMethodRequiredException : InvalidOperationException
{
    public string RequiredStandardId { get; }
    public Iso6946DetailedMethodRequiredException(string message, string requiredStandardId = "EN_ISO_10211") : base(message) => RequiredStandardId = requiredStandardId;
}

public sealed class Iso6946DependencyRequiredException : InvalidOperationException
{
    public string RequiredStandardId { get; }
    public Iso6946DependencyRequiredException(string requiredStandardId, string message) : base(message) => RequiredStandardId = requiredStandardId;
}
