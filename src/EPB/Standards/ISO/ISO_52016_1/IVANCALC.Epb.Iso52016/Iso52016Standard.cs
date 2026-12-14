using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso52016;

public static class Iso52016Standard
{
    public const string StandardId = "EN_ISO_52016_1";
    public const string Edition = "ÖNORM EN ISO 52016-1:2018-02-01 / EN ISO 52016-1:2017 / ISO 52016-1:2017";
    public const string IntegratedSourcePackageVersion = "v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding";
    public const string IntegratedSourcePackageSha256 = "61def1d24212b6ffa632364c787a7983d4ad6b535887a871daa61128ed2c367e";
    public const string GenericCalculationReferenceStandardId = "EN_ISO_52017_1";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Energy performance of buildings — Energy needs for heating and cooling, internal temperatures and sensible and latent heat loads — Part 1: Calculation procedures",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[]
        {
            new EpbModuleReference(EpbModule.M2Building, 2),
            new EpbModuleReference(EpbModule.M2Building, 3),
            new EpbModuleReference(EpbModule.M2Building, 6),
            new EpbModuleReference(EpbModule.M3Heating, 3),
            new EpbModuleReference(EpbModule.M4Cooling, 3),
            new EpbModuleReference(EpbModule.M6Humidification, 3),
            new EpbModuleReference(EpbModule.M7Dehumidification, 3),
        },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(string? clause = null, string? equation = null, string? table = null, string? note = null,
        EpbSourceEvidenceStatus evidence = EpbSourceEvidenceStatus.Normative) =>
        new(StandardId, Edition, clause, equation, table, null, evidence, note);
}
