using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Normative.At2025.H5050_1;
public sealed record H5050ReferencePlantReceipt(string Status, string Detail)
{
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056CoupledPlant.Inlets? ConnectedInlets {get;init;}
 // Runtime-only technical metrics of the same independently evaluated plant.
 // Never populate the public wire receipt with a second additive energy ledger.
 [System.Text.Json.Serialization.JsonIgnore]
 public IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>? IndependentHeatingTechnology {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public IReadOnlyDictionary<string,IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>>? IndependentSystemFlows {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool IndependentHeatingPosted {get;init;}
 // Optional, non-posting counterfactual for qualification of the displaced
 // installed collector, buffer and backup on the allowable envelope.
 [System.Text.Json.Serialization.JsonIgnore]
 public Lazy<H5056CoupledPlant.Inlets>? InstalledProcessComparison {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public Lazy<H5056CoupledPlant.Inlets>? InstalledSolarComparison {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public IVANCALC.Eaw.Core.Calculation.Demand.MonthlyDemandResult? IndependentDemand {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056HeatingDhwResult? IndependentHeatingResult {get;init;}
 // Audit only: conditional equipment evidence must not imply ledger admission.
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056DhwLossDiagnostics? ConditionalDhwLossEvidence {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public IVANCALC.Eaw.Core.Model.EawProject? IndependentProject {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool IndependentCoolingExecuted {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingResult? IndependentCoolingResult {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056AnnexBAbsorptionFeedbackResult? IndependentAbsorption {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool IndependentPvExecuted {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool InstalledRenewablesExcluded {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool InstalledElectricityFactorsExcluded {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056SharedReferenceEquipment.OwnedWaterRecovery? OwnedWaterRecovery {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056SharedReferenceEquipment.OwnedWaterRecovery? SelectedWaterRecovery {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool IndependentNaturalAirProjected {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056HeatingPeriodResult? IndependentPeriods {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public IVANCALC.Eaw.Normative.At2025.H5057_1.H5057ZoneResult? IndependentFan {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056ReferenceAuxiliaryOwnership.AttributeAuthority? IndependentAuxiliaryAuthority {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public int IndependentRecoveryPasses {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public double? IndependentRecoveryResidualKwh {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public double? IndependentHeatingResidualKwh {get;init;}
 // Runtime evidence only; frozen historical receipts are unchanged.
 [System.Text.Json.Serialization.JsonIgnore]
 public bool FixedRkDesignRating {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public H5056SharedReferenceEquipment.ReferenceHeatPumpCapacityDesign? HeatPumpCapacityDesign {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public string? HeatPumpCapacityDesignHold {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public bool CapacitySizedExecution {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public double? PairedHeatPumpCapacityKw {get;init;}
 // Independent comparison of the same plant at the larger of the two
 // duty requirements. This technical check never posts carrier energy.
 [System.Text.Json.Serialization.JsonIgnore]
 public H5050ReferencePlantReceipt? CommonCapacityCheck {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public string? PairedHeatPumpCapacityHold {get;init;}
 [System.Text.Json.Serialization.JsonIgnore]
 public string? CapacitySizedExecutionHold {get;init;}
 public double? HeatingRatingKw {get;init;}
 public double? DhwRatingKw {get;init;}
 public double? CombinedRatingKw {get;init;}
 public double? StorageLitres {get;init;}
 public double? ReferenceAreaM2 {get;init;}
 public double[]? UsefulHeating {get;init;}
 public double[]? UsefulDhw {get;init;}
 public double[]? RecoverableDhw {get;init;}
 public double[]? PreviousRecoverableDhw {get;init;}
 public double[]? ElectricityHeating {get;init;}
 public double[]? ElectricityDhw {get;init;}
 public double[]? AuxiliaryHeating {get;init;}
 public double[]? AuxiliaryDhw {get;init;}
 public double[]? Heb {get;init;}
 public H5050ReferenceServicePair? ConditionalServicePair {get;init;}
 public string? OrdinarySolverHold {get;init;}
 public bool CrossClassDiagnostic {get;init;}
 public double? AllowableHeatingDenominatorKwh {get;init;}
 public IReadOnlyList<H5056CrossClassReceipt>? CrossClassCells {get;init;}
 public double[]? EnvironmentalHeating {get;init;}
 public double[]? EnvironmentalDhw {get;init;}
 public double[]? RequiredHeating {get;init;}
 public double? DistributionLengthM {get;init;}
 public double? RiserLengthM {get;init;}
 public double? BranchLengthM {get;init;}
 public double? ActualStorageLitres {get;init;}
 public string? ReferenceTechnology {get;init;}
 public string? RatingAuthority {get;init;}
 public bool? DhwCirculation {get;init;}
 public double? ActualHeatingBufferLitres {get;init;}
 public double? HeatingBufferLitres {get;init;}
 public double[]? RequiredDhw {get;init;}
 public double[]? FuelHeating {get;init;}
 public double[]? FuelDhw {get;init;}
 public double[]? DistrictHeating {get;init;}
 public double[]? DistrictDhw {get;init;}
 public double[]? JointOnlyHeb {get;init;}
 public double[]? JointOnlySourcePump {get;init;}
 public double[]? SourcePump {get;init;}
 public double[]? JointOnlyAuxHeating {get;init;}
 public double[]? GeneratorRatingsKw {get;init;}
 public double[]? GeneratorEta100 {get;init;}
 public double[]? GeneratorEta30 {get;init;}
 public bool AirSourceOwnershipWitness {get;init;}
 public string? ReferenceAuxiliaryPolicy {get;init;}
 public IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? ReferenceAuxiliaryMonths {get;init;}
 public double[]? HistoricalEq236Heb {get;init;}
 public double[]? HistoricalEq236DhwBlower {get;init;}
 public string? HistoricalEq236Hold {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eActualPreset"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eActualPreset")] public string? ActualAuxiliaryEquipmentPreset {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eReferencePreset"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eReferencePreset")] public string? ReferenceAuxiliaryEquipmentPreset {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eAuxiliaryAge"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eAuxiliaryAge")] public string? AuxiliaryAge {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eActualUnitCount"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eActualUnitCount")] public int? ActualUnitCount {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eReferenceUnitCount"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eReferenceUnitCount")] public int? ReferenceUnitCount {get;init;}
 public double[]? DistrictDesignRuntimeHeb {get;init;}
 public IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? DistrictDesignRuntimeMonths {get;init;}
 public string? DistrictDesignRuntimeHold {get;init;}
 public double[]? DistrictSeparatePumpHeb {get;init;}
 public IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? DistrictSeparatePumpMonths {get;init;}
 public string? DistrictSeparatePumpHold {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDistrictWitnesses"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDistrictWitnesses")] public IReadOnlyList<H5050DistrictHydraulicWitness>? DistrictWitnesses {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDhwStorageMeanC"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDhwStorageMeanC")] public double? ReferenceDhwStorageMeanC {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fMfhHeatPump"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fMfhHeatPump")] public bool ReferenceMfhHeatPump {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDirectHeatingApplies"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDirectHeatingApplies")] public bool? ReferenceDirectHeatingApplies {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDirectDhwApplies"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDirectDhwApplies")] public bool? ReferenceDirectDhwApplies {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fApplicableServiceAllowanceKwh"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fApplicableServiceAllowanceKwh")] public double? ApplicableServiceAllowanceKwh {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDhwService"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDhwService")] public H5050ReferenceElectricityExpenditureReceipt? ReferenceDhwService {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6gGasWitnesses"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6gGasWitnesses")] public IReadOnlyList<H5050GasAbsorptionWitness>? GasWitnesses {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6gMixedServiceWitnesses"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6gMixedServiceWitnesses")] public IReadOnlyList<H5050MixedServiceWitness>? MixedServiceWitnesses {get;init;}
 [global::System.Text.Json.Serialization.JsonPropertyName("Ref6gServiceScope"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6gServiceScope")] public string? ReferenceServiceScope {get;init;}
 // Independent heating/DHW only. Not a complete allowable EEB or a replacement for the installed ledger.
 public H5050EnergyCarrierLedger? ConditionalHeatingLedger {get;init;}
 public string? ConditionalHeatingLedgerHold {get;init;}
 [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
 public H5050ExecutedReferenceTopology? ExecutedTopology { get; init; }
 public bool NormativeAdmission => false;
}

public sealed record H5050DistrictHydraulicWitness(string Topology,string Status,string? Hold,double HeatingExchangerRatingKw,
 double[]? Heb,IReadOnlyList<H5056AuxiliaryEnergyMonthDiagnostic>? Months,double[]? RequiredHeating,double[]? RequiredDhw,double[]? DistrictHeating,double[]? DistrictDhw,double[]? AuxiliaryHeating,double[]? AuxiliaryDhw);

public sealed record H5050GasAbsorptionWitness(string Mode,string Status,string? Hold,double[]? RequiredHeating,double[]? RequiredDhw,
 double[]? GasHeating,double[]? GasDhw,double[]? EnvironmentalHeating,double[]? EnvironmentalDhw,double[]? LossHeating,double[]? LossDhw,
 double[]? AuxiliaryHeating,double[]? AuxiliaryDhw,double[]? Heb);
public sealed record H5050MixedServiceWitness(string Age,string Status,string? Hold,H5050ReferencePlantReceipt PelletPlant,
 double[]? HeatingFuel,double[]? HeatingAuxiliary,double[]? DhwElectricity,double[]? DhwAuxiliary,double[]? SelectedHeb);

/// <summary>Executed equipment evidence, not statutory qualification.</summary>
public sealed record H5050ExecutedReferenceTopology(string Clause, bool DefinedTopologyMatches,
    bool InheritedCirculationMatches, bool HeatingDaysSourceClosed, bool HeatingFractionSourceClosed,
    string? PeriodMapping, IReadOnlyList<string> OpenFindings, double DhwDistributionLengthM,
    double DhwRiserLengthM, double DhwBranchLengthM, double DhwStorageVolumeLitres,
    double DhwStorageMeanC, double FlowC, double ReturnC, bool OibBoilerCoefficientsUsed,
    IReadOnlyList<double?> AppliedHeatingFractions, IReadOnlyList<double?> AppliedHeatingDays);
