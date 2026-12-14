using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Standards;

namespace IVANCALC.Epb.Iso52016Part3;

public static class Iso52016Part3Standard
{
    public const string StandardId = "EN_ISO_52016_3";
    public const string Edition = "ÖNORM EN ISO 52016-3:2024-05-15 + A1:2026-02-15 / EN ISO 52016-3:2023 + A1:2025 / ISO 52016-3:2023 + Amd 1:2025";
    public const string Amendment1SourceSha256 = "06c6b064985eef0a10eea76ed74baef967ebdf08b45fac7d1f078fbffa232d28";
    public const string IntegratedSourcePackageVersion = "v1.4_a1_2025_adaptive_product_state_automation_control_closure";
    public const string IntegratedSourcePackageSha256 = "PENDING_RELEASE_PACKAGE_HASH";
    public static EpbStandardDescriptor Descriptor { get; } = new(StandardId,
        "Energy performance of buildings — Energy needs for heating and cooling, internal temperatures and sensible and latent heat loads — Part 3: Calculation procedures regarding adaptive building envelope elements",
        EpbStandardKind.EuropeanStandard,Edition,
        new[]{new EpbModuleReference(EpbModule.M2Building,2),new EpbModuleReference(EpbModule.M2Building,3)},EpbStandardStatus.Integrated);
    public static EpbSourceReference Source(string? clause=null,string? equation=null,string? table=null,string? note=null)=>new(StandardId,Edition,clause,equation,table,null,EpbSourceEvidenceStatus.Normative,note);
}

public static class Iso52016Part3NormativeCoverage
{
    public const int EquationOrProcedureRows=32;
    public const int ImplementedRows=32;
    public const int TableRows=41;
    public const int ImplementedOrDataTables=34;
    public const int ExternalReferenceTables=2;
    public const int NoCodeTables=5;
    public const int UnresolvedRows=0;
    public const bool WorkedValidationExamplesAvailable=false;
    public const bool Amendment1Applied=true;
    public const string Amendment1Edition="ÖNORM EN ISO 52016-3/A1:2026-02-15";
    public const bool Tables7To18TypedMaterializersComplete=true;
    public const bool AutomaticControlSignalsComplete=true;
    public const bool NativePerformanceKpisComplete=true;
    public const bool NativeClause7QualityControlSupportComplete=true;
    public const bool DetailedMultiNodeZoneCouplingComplete=true;
    public const bool NativeAnnexCReferenceDataComplete=true;
    public const int AnnexC1PatternCount=8;
    public const int AnnexC2ToC8StateRowCount=322;
    public const int AnnexCStateExtensionDefinitionCount=8;
    public const int AvfTable34RuleCount=8;
    public const bool InteractivePart1SameHourFeedbackAvailable=true;
    public const bool A1TintMm1PreviousIntervalSemantics=true;
    public const bool IntegratedPredictiveReferenceAlgorithmAvailable=false;
    public const bool AvfM2_8PhysicsCouplingComplete=true;
    public const bool NativeIso52022AvfBridgeAvailable=true;
    public const bool AvfNativeNaturalBuoyancyBridgeAvailable=true;
    public const bool AvfNativeMechanicalFlowBridgeAvailable=true;
    public const bool AvfAirflowPressureBuoyancyCavitySolverComplete=false;
    public const bool AutomaticProductDataToStateCatalogComplete=true;
    public const bool Table18AutomaticProductStateSpaceComplete=true;
    public const bool Table18CompatibilityMatrixFailClosed=true;
    public const bool ExplicitReferenceToPhysicalStateMappingAvailable=true;
    public const bool DiscreteEnvironmentalStateSwitchingComplete=true;
    public const bool UserBehaviourApproach2ExternalProcedureAvailable=true;
    public const bool UserBehaviourApproach3WeightedCalculationAvailable=true;
    public const bool ExternalIntegratedControllerContractAvailable=true;
}
