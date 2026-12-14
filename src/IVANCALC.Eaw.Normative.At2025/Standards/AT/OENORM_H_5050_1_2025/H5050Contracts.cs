using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Energy-carrier rows used by OIB-Richtlinie 6:2025 section 7.</summary>
public enum H5050EnergyCarrier
{
    SolidFossil,
    LiquidFossil,
    GaseousFossil,
    Hydrogen,
    SolidBiogenic,
    Electricity,
    DistrictHeatRenewable,
    DistrictHeatNonRenewable,
    DistrictHeatChp,
    WasteHeat,
    /// <summary>Physical imported chilled energy from an external district-cooling network.
    /// NOT an OIB-RL6:2025 section 7 conversion-factor class. National primary-energy
    /// and CO2eq conversion requires a verified, documented authority decision.</summary>
    DistrictCoolingUnrated,
}

/// <summary>Final-energy uses separated before conversion-factor aggregation.</summary>
public enum H5050EnergyUse
{
    SpaceHeating,
    DomesticHotWater,
    HeatingAuxiliary,
    Cooling,
    Ventilation,
    Lighting,
    Humidification,
    HouseholdElectricity,
    OperationalElectricity,
    OnSiteGeneration,
    PhotovoltaicGeneration, // legacy aggregate identifier; Phase 5.7 production uses the three explicit rows below.
    PhotovoltaicSolargebotGeneration,
    PhotovoltaicCompensationGeneration,
    PhotovoltaicOptimizationGeneration,
    PhotovoltaicTechnicalGeneration, // Phase 6.7 independent physical on-site PV; excluded from legal SolG/Komp/Opt credit.
    Export,
    /// <summary>Undivided physical plant input serving both heating and DHW.
    /// Never represents a fictitious fuel allocation to either service.</summary>
    SharedHeatingDhwPlant,
}

public enum H5050ScenarioKind
{
    RealReferenceClimate,
    ReferenceVentilationReferenceClimate,
    AllowableReferenceClimate,
    RealSiteClimate,
    ReferenceVentilationSiteClimate,
    AllowableSiteClimate,
}

public enum OibBuildingMeasure
{
    NewBuilding,
    MajorRenovation,
}

public enum OibCompliancePath
{
    Path1DesignReferenceDemand,
    Path2CompensatedMaximumDemand,
}

/// <summary>Annual primary-energy and equivalent-CO2 conversion factors.</summary>
public sealed record H5050ConversionFactors(
    double PrimaryTotal,
    double PrimaryNonRenewable,
    double PrimaryRenewable,
    double CarbonDioxideEquivalentGramsPerKilowattHour,
    string Source);

/// <summary>One monthly final-energy flow entering the H 5050 aggregation boundary.</summary>
public sealed record H5050MonthlyEnergyFlow(
    H5050EnergyUse Use,
    H5050EnergyCarrier Carrier,
    MonthlyValues<EnergyKWh> EnergyKilowattHours,
    string SourceId,
    bool IsExport = false)
{
    /// <summary>Source-native, non-additive component disaggregation. These components
    /// are NOT extra final-energy rows and do not assert an individual physical device.</summary>
    public IReadOnlyList<H5050NativeAuxiliaryComponent> NativeAuxiliaryComponents { get; init; }
        = Array.Empty<H5050NativeAuxiliaryComponent>();
    /// <summary>H5056's source-exact GENERATOR component, never an additional energy row.
    /// Identity is verified only when the frozen topology has a single source generator.
    /// Native amounts are copied directly from H5056 and preserve the original H5050 total.</summary>
    public IReadOnlyList<H5050NativeGeneratorComponent> NativeGeneratorComponents { get; init; }
        = Array.Empty<H5050NativeGeneratorComponent>();
    public IReadOnlyList<H5050NativeLightingComponent> NativeLightingComponents { get; init; }
        = Array.Empty<H5050NativeLightingComponent>();
    /// <summary>Source H5056 use-zone identity, never reconstructed from a preset name.</summary>
    public string NativeSourceZoneId {get;init;}=string.Empty;
    /// <summary>H5050-1 residential Eqs.78–81, 86–89: cooling-period fan stays in technical carrier ledger, not residential EEB/PEB.</summary>
    public bool ResidentialCoolingFanOutsideNormativeScope { get; init; }
    /// <summary>Uncooled NWG certificate comparison: cooling-period fan retained in technical imports.
    /// Not a source-closed normative admission.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UncooledNwgFanOutsideCertificateScope { get; init; }
}

/// <summary>One calculated normative auxiliary component within its parent H5050 carrier row.
/// The source module and unique source path are immutable; a component is NOT a physical
/// device ID. Device identity must be established separately by frozen Zone Manager evidence.</summary>
public sealed record H5050NativeAuxiliaryComponent(
    string SourceComponentPath, string Owner, MonthlyValues<EnergyKWh> MonthlyKilowattHours,
    string NormativeSource, bool IsSingleDeviceVerified = false)
{
    /// <summary>Source-backed canonical physical equipment identity. An H505x category
    /// path is not itself a DeviceId. Empty in existing normative aggregation until
    /// the source solver and frozen equipment graph establish this identity.</summary>
    public string PhysicalDeviceId { get; init; } = string.Empty;
    /// <summary>Frozen independent lineage for that device, not a derived percentage
    /// or a display label. R5 will not certify components lacking this information.</summary>
    public string FrozenDeviceEvidence { get; init; } = string.Empty;
}


/// <summary>Non-additive H5059 zone/segment provenance; not a physical luminaire
/// until independently frozen hardware ID and accepted annual hours match.</summary>
public sealed record H5050NativeLightingComponent(
    string ZoneId,string H5059SegmentSourceId,bool SingleH5059Segment,
    MonthlyValues<EnergyKWh> MonthlyKilowattHours)
{
    public string PhysicalDeviceId {get;init;}=string.Empty;
    public bool IsSingleDeviceVerified {get;init;}
    public string FrozenDeviceEvidence {get;init;}=string.Empty;
    public string PhysicalReceiptSha256 {get;init;}=string.Empty;
}

public sealed record H5050NativeGeneratorComponent(
    string SourceComponentPath, string SystemId, string GeneratorId, string ZoneId,
    H5050EnergyUse Service, H5050EnergyCarrier Carrier,
    MonthlyValues<EnergyKWh> MonthlyKilowattHours, string NormativeSource,
    bool SingleGeneratorTopologyVerified, bool H5056NormativeSourceClosed);

/// <summary>Carrier-resolved energy ledger. All values are unrounded.</summary>
public sealed record H5050SharedHeatingDhwPlantEvidence(
    string StorageId, string ZoneId, string ScenarioId,
    MonthlyValues<EnergyKWh> DeliveredHeating,
    MonthlyValues<EnergyKWh> DeliveredDhw,
    MonthlyValues<EnergyKWh> StorageLoss,
    MonthlyValues<EnergyKWh> StoredEnergyChange,
    MonthlyValues<EnergyKWh> SolarAccepted,
    MonthlyValues<EnergyKWh> EnvironmentalHeat,
    MonthlyValues<EnergyKWh> GenerationLoss,
    MonthlyValues<EnergyKWh> PumpElectricity,
    IReadOnlyList<string> SourceDeviceIds,
    string FrozenTopologyEvidence,
    bool NormativeServiceCarrierSplitClosed);

/// <summary>Non-additive, source-traceable EN 15316-4-5 supplier indicator and delivery proof.
/// Never contributes energy to the national H5050 final-energy sum.</summary>
public sealed record H5050DistrictEnergyBoundaryEvidence(
    string DistrictEnergySystemId,string SupplierId,string DistrictNetworkBoundaryId,
    string BuildingDeliveryMeterId,string SystemSetId,string ZoneId,H5050ScenarioKind Scenario,
    string DeliveredCarrier,IReadOnlyList<H5050DistrictEnergySupplierIndicator> SupplierMonthlyIndicators,
    MonthlyValues<EnergyKWh> BuildingMeterKilowattHours,string NationalCarrierSelectionReference,string Status)
{
    public IReadOnlyList<string> MonthPeriodKeys { get; init; } = Array.Empty<string>();
}

public sealed record H5050DistrictEnergySupplierIndicator(
    double NonRenewablePrimaryFactor,double RenewablePrimaryFactor,double TotalPrimaryFactor,
    double KgCo2PerKilowattHour,double? RenewableEnergyRatio,double? WasteHeatRatio,
    double? CogeneratedHeatRatio,string CalculationBoundary);

public sealed record H5050EnergyCarrierLedger(IReadOnlyList<H5050MonthlyEnergyFlow> Flows)
{
    /// <summary>Non-additive physical service and device receipts. The undivided plant
    /// carrier flows are already included in Flows; do not add these again.</summary>
    public IReadOnlyList<H5050SharedHeatingDhwPlantEvidence> SharedHeatingDhwPlantEvidence { get; init; }
        = Array.Empty<H5050SharedHeatingDhwPlantEvidence>();
    /// <summary>EN15316-4-5 supplier evidence; non-additive, never changes national H5050 energy rows.</summary>
    public IReadOnlyList<H5050DistrictEnergyBoundaryEvidence> DistrictEnergyBoundaryEvidence { get; init; }
        = Array.Empty<H5050DistrictEnergyBoundaryEvidence>();
    public static H5050EnergyCarrierLedger Empty { get; } = new(Array.Empty<H5050MonthlyEnergyFlow>());
    public double AnnualImportedKilowattHours => Flows.Where(x => !x.IsExport).Sum(x => x.EnergyKilowattHours.AnnualSum);
    public double AnnualExportedKilowattHours => Flows.Where(x => x.IsExport).Sum(x => x.EnergyKilowattHours.AnnualSum);

    /// <summary>OIB RL6:2025 monthly maximum coverable share used by H 5056 Eq.(207)/(208).</summary>
    public double? PhotovoltaicMaximumCoverageFraction { get; init; }
    public bool PhotovoltaicElectricalStoragePresent { get; init; }
    public bool PhotovoltaicAllocationSourceClosed { get; init; } = true;
    public string PhotovoltaicAllocationSourceNote { get; init; } = string.Empty;
}


/// <summary>
/// Carrier conversion profile. Annual OIB factors are represented by a constant profile; the optional
/// monthly H 5050 route supplies twelve independently sourced rows without changing the public GH API.
/// </summary>
public sealed record H5050ConversionFactorProfile(
    H5050EnergyCarrier Carrier,
    IReadOnlyList<H5050ConversionFactors> MonthlyFactors,
    string Source)
{
    public H5050ConversionFactors this[int month] => MonthlyFactors[month];
    public static H5050ConversionFactorProfile Constant(H5050EnergyCarrier carrier, H5050ConversionFactors factors) =>
        new(carrier, Enumerable.Repeat(factors, 12).ToArray(), factors.Source);
}

/// <summary>
/// B 8110/H 5050 foundational building-demand state retained separately from technical-system HEB.
/// RawHeatingDemand is the monthly B 8110 useful-heating result. For NWG reference states the raw
/// series is the value compared directly with B 8110-6-2 Fall 2; H5050ReferenceHeatingDemand applies
/// the separate §7.2.7 factor 3/(V/BGF) only for downstream H 5050 requirement/reporting use.
/// </summary>
public sealed record H5050BuildingDemandStateResult(
    H5050ScenarioKind Scenario,
    MonthlyValues<EnergyKWh> RawHeatingDemand,
    MonthlyValues<EnergyKWh> RawCoolingDemand,
    double RawHeatingDemandKilowattHoursPerSquareMetreYear,
    double H5050ReferenceHeatingDemandKilowattHoursPerSquareMetreYear,
    double RawCoolingDemandKilowattHoursPerSquareMetreYear,
    double? ExternalCoolingDemandKilowattHoursPerCubicMetreYear,
    double TransmissionConductanceHeatingWattsPerKelvin,
    double VentilationConductanceHeatingWattsPerKelvin,
    UsageProfileId? ReferenceUsageProfileId,
    double ComputedReferenceHeightFactor,
    double AllowableBenchmarkHeightFactor,
    bool IsNwgResidentialAnalogue,
    bool GainStateSourceResolved,
    string? GainStateInterpretationId,
    string SourceNote);

public sealed record H5050TechnicalEnergyStateResult(
    MonthlyValues<EnergyKWh> HeatingEnergyDemand,
    MonthlyValues<EnergyKWh> HeatingTechnologyEnergyDemand,
    MonthlyValues<EnergyKWh> CoolingEnergyDemand,
    MonthlyValues<EnergyKWh> CoolingTechnologyEnergyDemand,
    MonthlyValues<EnergyKWh> LightingEnergyDemand,
    MonthlyValues<EnergyKWh> HumidificationEnergyDemand);

/// <summary>
/// Fully materialized input to one H 5050 scenario. Materialization belongs to orchestration; the
/// H 5050 calculator itself remains a pure carrier aggregation and indicator kernel.
/// </summary>
public sealed record H5050ScenarioInput(
    H5050ScenarioKind Scenario,
    H5050EnergyCarrierLedger Ledger,
    MonthlyValues<EnergyKWh> HeatingEnergyDemand,
    MonthlyValues<EnergyKWh> CoolingEnergyDemand,
    MonthlyValues<EnergyKWh> LightingEnergyDemand,
    MonthlyValues<EnergyKWh> HouseholdOrOperationalElectricity,
    double GrossFloorAreaSquareMetres,
    bool SourceInputsClosed,
    string SourceNote,
    H5050BuildingDemandStateResult? BuildingDemandState = null,
    H5050TechnicalEnergyStateResult? TechnicalEnergyState = null)
{
    public At2025CalculationStateIdentity StateIdentity => H5050ScenarioIdentity.Describe(Scenario);
    /// <summary>Audit-only upstream H5056/H5058 system-flow series retained for transparent result charts. They do not alter H5050 carrier arithmetic.</summary>
    public IReadOnlyDictionary<string, MonthlyValues<EnergyKWh>> SystemFlowMetrics { get; init; } = new Dictionary<string, MonthlyValues<EnergyKWh>>(StringComparer.Ordinal);
    /// <summary>Only an independently confirmed national authority decision can activate district cooling conversion.</summary>
    public H5050DistrictCoolingConversionApproval? DistrictCoolingConversionApproval { get; init; }
    public H5050ReferenceRequirementBoundary? ReferenceRequirementBoundary { get; init; }
    [Obsolete("H 5050 specific indicators are normalized by conditioned BGF, not B 8110 reference floor area BF.")]
    [System.Text.Json.Serialization.JsonIgnore]
    public double ReferenceFloorAreaSquareMetres => GrossFloorAreaSquareMetres;
}

/// <summary>Optional upstream final-energy series from H 5057/H 5058 or another validated solver.</summary>
public sealed record H5050ExternalSystemEnergy(
    MonthlyValues<EnergyKWh>? CoolingFinalEnergy = null,
    H5050EnergyCarrier CoolingCarrier = H5050EnergyCarrier.Electricity,
    MonthlyValues<EnergyKWh>? VentilationFinalEnergy = null,
    H5050EnergyCarrier VentilationCarrier = H5050EnergyCarrier.Electricity,
    MonthlyValues<EnergyKWh>? HumidificationFinalEnergy = null,
    H5050EnergyCarrier HumidificationCarrier = H5050EnergyCarrier.Electricity,
    MonthlyValues<EnergyKWh>? HouseholdOrOperationalElectricity = null,
    IReadOnlyList<H5050MonthlyEnergyFlow>? CarrierResolvedFlows = null,
    bool H5057FinalEnergyIntegrated = false,
    bool H5058FinalEnergyIntegrated = false,
    bool NwgBsbSourceClosed = false);


/// <summary>Phase 5.7 materialization of H 5056-1 Eq.(197)-(222) at the H 5050 demand boundary.</summary>
public sealed record H5050PhotovoltaicAllocationResult(
    MonthlyValues<EnergyKWh> GrossSolargebot,
    MonthlyValues<EnergyKWh> GrossCompensation,
    MonthlyValues<EnergyKWh> GrossOptimization,
    MonthlyValues<EnergyKWh> GrossTotal,
    MonthlyValues<EnergyKWh> MaximumCoverableDemand,
    MonthlyValues<EnergyKWh> NetPhotovoltaicTotal,
    MonthlyValues<EnergyKWh> NetPhotovoltaicCompensation,
    MonthlyValues<EnergyKWh> StorageCharge,
    MonthlyValues<EnergyKWh> StorageDischarge,
    MonthlyValues<EnergyKWh> Export,
    double MaximumCoverageFraction,
    bool ElectricalStoragePresent,
    bool BatteryDispatchSourceClosed,
    bool SourceClosed,
    string SourceNote);

/// <summary>Monthly energy indicators for one H 5050 scenario.</summary>
public sealed record H5050ScenarioResult(
    H5050ScenarioKind Scenario,
    MonthlyValues<EnergyKWh> HeatingEnergyDemand,
    MonthlyValues<EnergyKWh> CoolingEnergyDemand,
    MonthlyValues<EnergyKWh> LightingEnergyDemand,
    MonthlyValues<EnergyKWh> HouseholdOrOperationalElectricity,
    MonthlyValues<EnergyKWh> FinalEnergyDemand,
    MonthlyValues<EnergyKWh> PrimaryEnergyDemand,
    MonthlyValues<EnergyKWh> PrimaryEnergyNonRenewable,
    MonthlyValues<EnergyKWh> PrimaryEnergyRenewable,
    MonthlyValues<EnergyKWh> CarbonDioxideEquivalentKilograms,
    double GrossFloorAreaSquareMetres,
    double HeatingDemandKilowattHoursPerSquareMetreYear,
    double FinalEnergyKilowattHoursPerSquareMetreYear,
    double PrimaryEnergyKilowattHoursPerSquareMetreYear,
    double PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,
    double PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,
    double CarbonDioxideEquivalentKilogramsPerSquareMetreYear,
    double PhotovoltaicExportKilowattHoursPerYear,
    H5050EnergyCarrierLedger Ledger,
    bool IsComplete,
    string CompletenessNote,
    H5050BuildingDemandStateResult? BuildingDemandState = null,
    H5050TechnicalEnergyStateResult? TechnicalEnergyState = null)
{
    public At2025CalculationStateIdentity StateIdentity => H5050ScenarioIdentity.Describe(Scenario);
    /// <summary>Scenario-specific upstream technical-system ledger copied from the materialized H5056/H5058 state for transparent reporting.</summary>
    public IReadOnlyDictionary<string, MonthlyValues<EnergyKWh>> SystemFlowMetrics { get; init; } = new Dictionary<string, MonthlyValues<EnergyKWh>>(StringComparer.Ordinal);
    public MonthlyValues<EnergyKWh> PhotovoltaicExport { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public H5050PhotovoltaicAllocationResult? PhotovoltaicAllocation { get; init; }
    public H5050ReferenceRequirementBoundary? ReferenceRequirementBoundary { get; init; }
    public H5050OnSiteElectricityAllocationResult? OnSiteElectricityAllocation { get; init; }
    /// <summary>Stage 6G.3 non-additive physical Wind+PV+CHP bus.
    /// Never used as H5050 PV credit / fuel correction without national source approval.</summary>
    public H5050UnifiedPhysicalBusResult? UnifiedWindPvChpPhysicalBus { get; init; }
    public MonthlyValues<EnergyKWh> TechnicalOnSiteElectricityExport { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh>? ChpTechnicalExport { get; init; }
    public MonthlyValues<EnergyKWh>? PhotovoltaicTechnicalExport { get; init; }
    public MonthlyValues<EnergyKWh>? PhotovoltaicTechnicalSelfUse { get; init; }
    public MonthlyValues<EnergyKWh> TechnicalGridElectricityImport { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> TechnicalOperationalCarbonDioxideEquivalentKilograms { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public double TechnicalOperationalCarbonDioxideEquivalentKilogramsPerSquareMetreYear { get; init; }
    public MonthlyValues<EnergyKWh> CompensationOnlyFinalEnergyDemand { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> CompensationOnlyPrimaryEnergyDemand { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public double CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear { get; init; }
    public double CompensationOnlyPrimaryEnergyKilowattHoursPerSquareMetreYear { get; init; }
    public string ExecutionProfileId { get; init; } = H5050IntegratedGateProfile.ProductionProfileId;
    [Obsolete("H 5050 specific indicators are normalized by conditioned BGF, not B 8110 reference floor area BF.")]
    [System.Text.Json.Serialization.JsonIgnore]
    public double ReferenceFloorAreaSquareMetres => GrossFloorAreaSquareMetres;
}

public sealed record H5050RequirementResult(
    OibBuildingMeasure Measure,
    OibCompliancePath Path,
    double AllowableReferenceHeatingDemandKilowattHoursPerSquareMetreYear,
    double AllowableExternalCoolingDemandKilowattHoursPerCubicMetreYear,
    double AllowableFinalEnergyKilowattHoursPerSquareMetreYear,
    double AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear,
    bool HeatingDemandCompliant,
    bool ExternalCoolingDemandCompliant,
    bool FinalEnergyCompliant,
    bool PrimaryEnergyCompliant,
    bool IsCompliant,
    string Source)
{
    /// <summary>Legacy numeric limits are provisional unless this flag is true.</summary>
    public bool NormativeLimitAvailable { get; init; }
    public double? NormativeAllowableFinalEnergy => NormativeLimitAvailable ? AllowableFinalEnergyKilowattHoursPerSquareMetreYear : null;
    public double? NormativeAllowablePrimaryEnergy => NormativeLimitAvailable ? AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear : null;
    public H5050ReferenceRequirementBoundary? ReferenceRequirementBoundary { get; init; }
}

/// <summary>Scoped admission of a previously numerically validated operator for engineering use.
/// Not a certificate, normative source closure, or a validation of an arbitrary building.</summary>
public sealed record H5050ValidatedProductionReceipt(string OperatorScope, string EvidenceRevision,
    IReadOnlyList<H5050ScenarioKind> ExecutedStates, IReadOnlyList<string> StrictSourceHolds);

/// <summary>Engineering admission of the independently regression-qualified annual RK requirement only.
/// No monthly scenario, compliance determination or statutory source closure is admitted.</summary>
public sealed record H5050NwgAnnualRequirementReceipt(string OperatorScope,string EvidenceRevision,
    double AllowableHwb,double AchievedHwb,double HeatingIncludingHeatingFan,double AnnualAllowableEeb,
    IReadOnlyList<string> StrictSourceHolds)
{
    public H5050ScenarioKind RequirementBasis => H5050ScenarioKind.AllowableReferenceClimate;
    public bool StatutoryAdmission => false;
}

/// <summary>Complete H 5050-1 result. H 5050 is internal to EAW Complete Calculation.</summary>
public sealed record H5050Result(
    BuildingCategory BuildingCategory,
    double GrossFloorAreaSquareMetres,
    double CharacteristicLengthMetres,
    IReadOnlyList<H5050ScenarioResult> Scenarios,
    IReadOnlyList<H5050RequirementResult> Requirements,
    IReadOnlyList<Diagnostic> Diagnostics,
    bool SourceSurfaceClosed,
    bool H5050_2NumericallyAccepted)
{
    [Obsolete("H 5050 specific indicators are normalized by conditioned BGF, not B 8110 reference floor area BF.")]
    [System.Text.Json.Serialization.JsonIgnore]
    public double ReferenceFloorAreaSquareMetres => GrossFloorAreaSquareMetres;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ValidatedProductionReceipt? ValidatedProduction { get; init; }
    /// <summary>REF12E: independently regression-qualified numerical operator execution.
    /// Not the REF12D AP physical-reference audit, not a statutory limit or certificate.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ValidatedProductionReceipt? BatchValidatedProduction { get; init; }
    /// <summary>REF12H7: scoped independent Actual RK/SK engineering admission only.
    /// Neither Ref/Zul nor statutory compliance are admitted by this receipt.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ValidatedProductionReceipt? ActualPairValidatedProduction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ValidatedProductionReceipt? CapacityHeldActualValidatedProduction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050NwgAnnualRequirementReceipt? NwgAnnualRequirementValidatedProduction { get; init; }
    public bool IsCalculated => Scenarios.Count > 0 && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
    public H5050ScenarioResult? RealReferenceClimate => Scenarios.FirstOrDefault(x => x.Scenario == H5050ScenarioKind.RealReferenceClimate);
    public H5050ScenarioResult? RealSiteClimate => Scenarios.FirstOrDefault(x => x.Scenario == H5050ScenarioKind.RealSiteClimate);
    public string ExecutionProfileId { get; init; } = H5050IntegratedGateProfile.ProductionProfileId;
}

/// <summary>Non-additive physical bus, not an OIB / H5050 credit or generator carrier row.</summary>
public sealed record H5050UnifiedPhysicalBusMonth(
    string YearMonth, double DemandKilowattHours,
    double WindGrossKilowattHours, double PvGrossKilowattHours, double ChpGrossKilowattHours,
    double TotalGenerationKilowattHours,
    double? MeasuredDirectUseKilowattHours, double? MeasuredGridImportKilowattHours,
    double? MeasuredExportKilowattHours,
    double MaximumPossibleDirectUseKilowattHours,
    double MinimumPossibleGridImportKilowattHours,
    double MinimumPossibleExportKilowattHours);

public sealed record H5050UnifiedPhysicalBusResult(
    string ElectricalBusId, H5050ScenarioKind Scenario,
    IReadOnlyList<string> TurbineIds, IReadOnlyList<string> PvDeviceIds,
    IReadOnlyList<string> ChpDeviceIds, IReadOnlyList<H5050UnifiedPhysicalBusMonth> Months,
    bool MeteredPhysicalClosure, bool H5050WindLegalCreditAuthorized,
    string Status);
