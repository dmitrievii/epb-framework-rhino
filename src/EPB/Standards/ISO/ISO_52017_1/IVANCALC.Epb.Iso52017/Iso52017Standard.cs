using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso52017;

public static class Iso52017Standard
{
    public const string StandardId = "EN_ISO_52017_1";
    public const string Edition = "ÖNORM EN ISO 52017-1:2018-02-01 / EN ISO 52017-1:2017 / ISO 52017-1:2017";
    public const string IntegratedSourcePackageVersion = "v1.0_final_audit_validated";
    public const string IntegratedSourcePackageSha256 = "e071788c27dcb64094d706bd8856ebf157520afad741060809e96269577c7c81";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Energy performance of buildings — Sensible and latent heat loads and internal temperatures — Part 1: Generic calculation procedures",
        EpbStandardKind.EuropeanStandard,
        Edition,
        new[]
        {
            new EpbModuleReference(EpbModule.M2Building,2), new EpbModuleReference(EpbModule.M2Building,3),
            new EpbModuleReference(EpbModule.M3Heating,3), new EpbModuleReference(EpbModule.M4Cooling,3),
            new EpbModuleReference(EpbModule.M6Humidification,3), new EpbModuleReference(EpbModule.M7Dehumidification,3),
        },
        EpbStandardStatus.Integrated);

    public static EpbSourceReference Source(string? clause=null,string? equation=null,string? table=null,string? note=null) =>
        new(StandardId,Edition,clause,equation,table,null,EpbSourceEvidenceStatus.Normative,note);
}

public static class Iso52017NormativeCoverage
{
    public const int FormulaRows = 34;
    public const int ImplementedFormulaRows = 34;
    public const int TableRows = 7;
    public const int ImplementedOrReferenceTables = 7;
    public const int UnresolvedRows = 0;
    public const bool BestestExternalReferenceRequired = true;
    public const bool LegalCertification = false;
}
