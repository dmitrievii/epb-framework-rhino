namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

public static class H5058NormativeCoverage
{
    public const int ValidationVariantCount = 4;
    public static bool IsIntegrationSurfaceClosed => true;
    public static bool IsWaterCooledEerTableClosed => true;
    public static bool IsAirCooledEerTableClosed => true;
    public static bool IsRoomUnitEerTableClosed => true;
    public static bool IsHeatRejectionDefaultTableClosed => true;
    public static bool IsRoomFanDefaultTableClosed => true;
    public static bool IsPumpComponentPressureTableClosed => true;
    public static bool IsCoolingPeriod2025RouteClosed => true;
    public static bool IsEq1To18SourceRouteClosed => true;
    public static bool IsLegacyTenBinPartLoadCatalogPresent => H5058PartLoadCatalog.BinCount == 10;
    public static bool IsDirectAnnualPartLoadTablesClosed => true;
    public static bool IsEq19To25SourceRouteClosed => true;
    public static bool IsEq26To31SourceRouteClosed => true;
    public static bool IsEq32To60SourceRouteClosed => true;
    public static bool IsEq61To64SourceRouteClosed => true;
    public static bool IsFullPartLoadMatrixClosed => IsDirectAnnualPartLoadTablesClosed;

    /// <summary>Compatibility alias retained for existing callers; means the eight-branch audited Eq. (1)-(64) surface.</summary>
    public static bool IsFullSourceSurfaceClosed => IsAuditedFourVariantEquationSurfaceClosed;
    public static bool IsAuditedFourVariantEquationSurfaceClosed => H5058ExecutionProfiles.ReleaseContract.AuditedFourVariantEquationSurfaceClosed;
    public static bool IsReleasedProductionProfileClosed => IsAuditedFourVariantEquationSurfaceClosed;
    public static bool IsFullNormativeCoverage => false;
    public static bool IsNumericallyAccepted => false;
    public static bool UniversalPart2CompatibilityProfileAvailable => H5058ExecutionProfiles.ReleaseContract.UniversalPart2CompatibilityProfileAvailable;
    public static string ClaimBoundary => H5058ExecutionProfiles.ReleaseContract.ClaimBoundary;
}
