namespace IVANCALC.Epb.Iso52016;

/// <summary>Frozen v0.96 audit inventory summary imported from the standalone ISO 52016-1 package.</summary>
public static class Iso52016NormativeCoverage
{
    public const int EquationFormulaProcedureRows = 608;
    public const int ImplementedRows = 598;
    public const int ImplementedAsDataRows = 5;
    public const int ExternalReferenceRequiredRows = 5;
    public const int UnresolvedRows = 0;
    public const int TableRows = 151;
    public const int ImplementedOrReferenceDataTables = 138;
    public const int ValidationOnlyTables = 13;
    public const int UnresolvedTables = 0;

    public static IReadOnlyList<string> ExternalReferenceRequired { get; } = new[]
    {
        "ISO52016_PROC_E35_SPECIAL_ELEMENTS",
        "ISO52016_PROC_F4_METHOD2",
        "ISO52016_PROC_G_PRODUCT_PROPERTY_ROUTES",
        "ISO52016_PROC_G_METHOD_A_STEP2_CORRECTION_FACTORS",
        "ISO52016_PROC_6510_SUPPLY_MOISTURE_DEPENDENCY",
    };
}

public static class Iso52016ValidationClaims
{
    public const bool Best600CachedXlsmHourlyEquivalence = true;
    public const bool Best600CachedXlsmMonthlyEquivalence = true;
    public const bool Best940CachedXlsmHourlyEquivalence = true;
    public const bool Best940CachedXlsmMonthlyEquivalence = true;
    public const bool Best900Clause72Pass = false;
    public const bool Best640Clause72Pass = false;
    public const bool FinalMultiCaseClause72Validation = false;
    public const bool WholeStandardFullyValidated = false;
    public const bool LegalCertification = false;
}

/// <summary>
/// Phase 7.11 validation-closure classification. "Closure" means every currently available
/// validation route has an explicit evidence/disposition status; it does not mean a blanket Clause 7.2 pass.
/// </summary>
public static class Iso52016ValidationClosure
{
    public const string Best600 = "CACHED_XLSM_EQUIVALENCE_PASS_BASIS_NOT_IDENTICAL_TO_PRINTED_2017_TABLES";
    public const string Best940 = "CACHED_XLSM_EQUIVALENCE_PASS_BASIS_NOT_IDENTICAL_TO_PRINTED_2017_TABLES";
    public const string Best900 = "PRINTED_CLAUSE72_REFERENCE_SOURCE_ISSUE_CLASSIFIED_NO_PASS_CLAIM";
    public const string Best640 = "CURRENT_RAW_WORKBOOK_NOT_AVAILABLE_NO_PASS_CLAIM";
    public const string MonthlyMethod = "EQUATION_LEVEL_AND_AT2025_RAW_REPLAY_PASS";
    public const bool At2025SharedMonthlyRawReplayPass = true;
    public const bool AllAvailableValidationRoutesClassified = true;
    public const bool FinalClause72PassClaimAllowed = false;
}
