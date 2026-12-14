using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso13790;

/// <summary>
/// ISO 13790:2008 legacy normative owner. The Phase 7.15 alpha.2 promotion is reconciled against
/// the user-supplied primary ISO 13790:2008(E) PDF. ISO 13790 remains a superseded legacy/reference
/// route and is not an AT2025 certification method.
/// </summary>
public static class Iso13790Standard
{
    public const string StandardId = "ISO_13790_2008";
    public const string Edition = "ISO 13790:2008(E), Second edition 2008-03-01";
    public const string IntegratedSourcePackageVersion = "v0.21_model_documentation_and_input_schemas";
    public const string IntegratedSourcePackageSha256 = "087481d7993d0529af765b7c4673189d0f26c30311b87c32b0d5e9b7b3104b82";
    public const string PrimaryStandardPdfSha256 = "7d5e89990dd6e8d42673053eb9280d4ea131e26dd05c91e1f5570997f972feb8";
    public const bool PrimaryStandardPdfReconciled = true;
    public const string PrimarySourceGate = "PASS_WITH_CLASSIFIED_SOURCE_ISSUE_ISO13790_SRC_001";
    public const string SourceIssueEq71Eq72 = "ISO13790-SRC-001";

    public static EpbStandardDescriptor Descriptor { get; } = new(
        StandardId,
        "Energy performance of buildings — Calculation of energy use for space heating and cooling",
        EpbStandardKind.LegacyStandard,
        Edition,
        new[]{new EpbModuleReference(EpbModule.M2Building,2),new EpbModuleReference(EpbModule.M2Building,3)},
        EpbStandardStatus.LegacyReference);

    /// <summary>
    /// Primary-source provenance after equation/table reconciliation. For Eq. (71)/(72), callers should
    /// also surface ISO13790-SRC-001: the printed RHS is malformed while the surrounding normative prose
    /// explicitly requires linear interpolation between occupied and unoccupied results.
    /// </summary>
    public static EpbSourceReference Source(string? clause=null,string? equation=null,string? table=null,string? note=null) =>
        new(StandardId,Edition,clause,equation,table,null,EpbSourceEvidenceStatus.Normative,
            string.Join("; ",new[]{"Primary ISO 13790:2008(E) PDF reconciled in Phase 7.15 alpha.2; legacy/superseded reference only",note}.Where(x=>!string.IsNullOrWhiteSpace(x))));
}

public static class Iso13790NormativeCoverage
{
    public const int FrozenAuditEquationRows = 153;
    public const int FrozenAuditImplementedEquationRows = 153;
    public const int FrozenAuditTableRows = 35;
    public const int FrozenAuditImplementedOrReferenceTables = 33;
    public const int FrozenAuditNoCodeTables = 2;
    public const int FrozenAuditUnresolvedRows = 0;
    public const int PrimaryPdfPages = 172;
    public const int PrimaryPdfEquationReferencesMatched = 153;
    public const int PrimaryPdfEquationPageMismatches = 0;
    public const int PrimaryPdfTableReferencesMatched = 35;
    public const int PrimaryPdfTablePageMismatches = 0;
    public const int ClassifiedPrimarySourceIssues = 1;
    public const int NativeMainTextEquationNumbers = 78;
    public const int NativeAnnexCFiveR1CEquationNumbers = 13;
    public const bool MonthlyLegacyCompatibilityRouteIntegrated = true;
    public const bool SimpleHourlyFiveR1CRouteIntegrated = true;
    public const bool PrimaryPdfEquationCensusVerified = true;
    public const bool WholeStandardNormativelyCertified = false;
    public const bool LegalCertification = false;
}

public static class Iso13790ValidationClaims
{
    public const int FrozenPythonTestsPassed = 169;
    public const bool AnnexJMonthlyArithmeticImplemented = true;
    public const bool En15265Case6ClimateFilePresentInFrozenPackage = true;
    public const bool LegacyFiveR1CIsAt2025CertificationRoute = false;
    public const bool PrimaryPdfReconciliationPass = true;
    public const bool SourceIssueEq71Eq72OfficialCorrigendumClaimed = false;
}

/// <summary>Primary-source discrepancy register for ISO 13790:2008.</summary>
public static class Iso13790SourceIssues
{
    public const string Eq71Eq72Id = Iso13790Standard.SourceIssueEq71Eq72;
    public const string Eq71Eq72Disposition =
        "Printed Eq. (71)/(72) RHS is typographically malformed; production legacy oracle follows the immediately preceding normative instruction to linearly interpolate occupied and unoccupied results according to the unoccupied time fraction. No official corrigendum is claimed.";
}
