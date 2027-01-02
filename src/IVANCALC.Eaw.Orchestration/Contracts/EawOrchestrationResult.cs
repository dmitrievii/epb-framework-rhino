using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Complete internal orchestration result. Detailed B 8110 stages are retained so existing
/// reports and validation tools remain unchanged while future H 505x module results can be
/// added here without changing the Grasshopper graph.
/// </summary>
public sealed class EawOrchestrationResult
{
    private readonly Dictionary<EawNormativeModule, EawModuleStatus> _moduleStatuses = new();

    public EawCalculationRequest Request { get; init; } = null!;
    public EawProject EffectiveProject { get; set; } = null!;
    public H5059LightingResult? H5059Lighting { get; set; }
    public H5056DhwPreBalanceResult? H5056DhwPreBalance { get; set; }
    /// <summary>Shared NWG building receipt; no statutory H5050 posting.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056NativeNwgUpstream.BuildingReceipt? GroupedNwgSettlement {get;internal set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056SharedMonthlyBuildingBalance.Result? SharedMonthlyHeb { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ScenarioResult? SharedMonthlyComparison {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056IndependentMonthlyPlantGroups.Receipt? IndependentMonthlyPlantSettlement {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050OrdinaryDistrictProduction.DistrictInlets? DistrictInlet {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5050OrdinaryDistrictProduction.StateReceipt>? OrdinaryDistrictStates {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedAllowableDesign.Receipt? OrdinaryDistrictAllowable {get;internal set;}
    public H5056HeatingPeriodResult? H5056HeatingPeriods { get; set; }
    // Runtime-only, independently prepared comparison period; never a statutory receipt.
    internal H5056HeatingPeriodResult? PreparedComparativeAirHeatingPeriods { get; set; }
    internal EawCalculationRequest? PreparedComparativeAirSourceInput { get; set; }
    public H5056HeatingDhwResult? H5056HeatingDhw { get; set; }
    /// <summary>Combined normative generator component receipt; not physical
    /// delivery per service and not a statutory H5050 admission.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056SharedHeatingGeneration.Receipt>? CommonMonthlyHeatingGeneration {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056AnnexCProjectClosure? AnnexCProjectClosure {get;set;}
    public H5056AnnexAResult? H5056AnnexASurfaceHeating { get; set; }
    public H5056AnnexBAbsorptionFeedbackResult? H5056AnnexBAbsorptionFeedback { get; set; }
    public H5057RltResult? H5057Rlt { get; set; }
    /// <summary>Physical owner air-side handoff; not final energy or a statutory posting.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5057OwnerMonthlyHandoff.Receipt? AhuMonthlyHandoff { get; internal set; }
    // Fresh runtime-only authority; never reconstructed from serialized diagnostics.
    [System.Text.Json.Serialization.JsonIgnore]
    internal H5057RltCalculator.SynchronizedSteamSource? VerifiedSynchronizedSteamSource {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057MixedNwgBoundary.Receipt? GroupedRltDiagnostic {get;internal set;}
    /// <summary>Shared reference VVS receipt; not a statutory carrier result.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057SharedVvsResult? SharedVvsCoupling {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058SharedCoolingReceipt? SharedCoolingAllocation {get;internal set;}
    /// <summary>Verified common H5058 component ledger; not a zone-exclusive
    /// result or a statutory carrier publication.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058CoolingCalculator.CommonRltSourceReceipt? CommonMonthlyCoolingGeneration {get;internal set;}

    /// <summary>Actual native common-equipment carrier calculation, not six-state admission.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ScenarioResult? CommonMonthlyActualEnergy {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5050ScenarioResult>? CommonMonthlyActualPair {get;internal set;}
    // Final per-state source assessment after the exact reference fan
    // classification. Never reconstructed from a comparative receipt.
    [System.Text.Json.Serialization.JsonIgnore]
    internal IReadOnlyList<H5050ScenarioResult>? CommonMonthlyPublishedActualPair {get;set;}
    public IReadOnlyDictionary<H5050ScenarioKind,H5058CoolingCoverageReceipt>? CommonMonthlyActualCoolingCoverage {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ScenarioResult? CommonMonthlyReferenceEnergy {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5050ScenarioResult>? CommonMonthlyReferencePair {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ApEquivalentServiceSettlement.NwgAnnualCoolingLimit? CommonMonthlyAnnualCoolingLimit {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedAllowableDesign.CommonMixedBenchmark? CommonMonthlyMixedReferenceBenchmark {get;internal set;}
    /// <summary>Independent B8110/H5050 building-demand baseline, never final energy or a plant receipt.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<H5050ScenarioKind,MonthlyDemandResult>? CommonMonthlyReferenceThermal {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5050SixStateProductionReceipt.ClosureFinding>? CommonMonthlyClosureFindings {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H505xSharedServiceHandoff.Receipt? SharedServiceHandoff {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H505xSharedRecoveryFeedback.Receipt? SharedRecoveryFeedback {get;internal set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057CoupledNightCalendar.Receipt? NightCalendarCoupling { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057H5058ApEquivalentBoundary.Receipt? ApEquivalentRltCoolingComparison { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ApEquivalentServiceSettlement.Receipt? ApEquivalentH5050Settlement { get; set; }
    /// <summary>Physical generator-only dispatch; not posted into H5056 or H5050.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050InstalledChpSelection.DispatchReceipt? InstalledChpDispatch { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050T59ApSelection.Receipt? InstalledT59ApCompatibility {get;internal set;}
    public H5058CoolingResult? H5058Cooling { get; set; }
    // Runtime evidence of the single H5050 commit, for every provider.
    // Retain the previous internal property name for the cold-Calculate evidence reader.
    [System.Text.Json.Serialization.JsonIgnore]
    internal MonthlyServiceGraph? InstalledServiceGraph {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    internal Dictionary<H5050ScenarioKind,string> ServiceHolds {get;}=new();
    [System.Text.Json.Serialization.JsonIgnore]
    public H5050NationalAssessment? NationalAssessment {get;internal set;}
    [System.Text.Json.Serialization.JsonIgnore]
    internal IReadOnlyList<MonthlyServiceConvergence> ConvergedServices {get;set;}=Array.Empty<MonthlyServiceConvergence>();
    [System.Text.Json.Serialization.JsonIgnore]
    internal IReadOnlyDictionary<H5050ScenarioKind,double>? LocalCarrierResiduals {get;private set;}
    /// <summary>Unified six-state view; no new calculation or admission.</summary>
    public H5050SixStateProductionReceipt SixStateProduction => H5050SixStateProductionReceipt.From(this);
    [System.Text.Json.Serialization.JsonInclude]
    public H5050Result? H5050FinalEnergy { get; private set; }

    // Single commit for each independently evaluated energy result. A second operator
    // cannot replace an already settled balance.
    internal void CommitFinalEnergy(H5050Result candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (H5050FinalEnergy is not null || Exception is not null)
            throw new InvalidOperationException("REF16A: competing H5050 result owner or failed calculation.");
        if (candidate.Scenarios.Select(x => x.Scenario).Distinct().Count() != candidate.Scenarios.Count)
            throw new InvalidOperationException("REF16A: duplicate H5050 state identity.");
        if(ServiceHolds.Count!=0&&(candidate.SourceSurfaceClosed||candidate.Requirements.Count!=0||
           candidate.Scenarios.Any(s=>ServiceHolds.ContainsKey(s.Scenario))||
           !Enum.GetValues<H5050ScenarioKind>().All(k=>ServiceHolds.ContainsKey(k)||candidate.Scenarios.Any(s=>s.Scenario==k))))
            throw new InvalidOperationException("Incomplete, overlapping or promoted monthly service partition.");
        // Every provider publishes through this boundary. Check the actual
        // monthly vectors, including the individual primary energy components.
        // Partial rosters are admissible, missing states are never synthesized.
        var residuals=new Dictionary<H5050ScenarioKind,double>();
        foreach(var state in candidate.Scenarios)
        {
            var area=state.GrossFloorAreaSquareMetres;
            if(!Enum.IsDefined(state.Scenario)||!double.IsFinite(area)||area<=0||
               !double.IsFinite(candidate.GrossFloorAreaSquareMetres)||
               Math.Abs(area-candidate.GrossFloorAreaSquareMetres)>1e-8)
                throw new InvalidOperationException("Invalid monthly scenario or inconsistent assessment area.");
            void Verify(string service,double[] vector,double annual)
            {
                if(vector.Length!=12||vector.Any(x=>!double.IsFinite(x))||!double.IsFinite(annual)||
                   Math.Abs(vector.Sum()/area-annual)>1e-8+1e-10*Math.Abs(annual))
                    throw new InvalidOperationException($"Monthly and annual {service} disagree for {state.Scenario}.");
            }
            Verify("HEB",state.HeatingEnergyDemand.ToArray(),state.HeatingDemandKilowattHoursPerSquareMetreYear);
            Verify("EEB",state.FinalEnergyDemand.ToArray(),state.FinalEnergyKilowattHoursPerSquareMetreYear);
            Verify("PEB",state.PrimaryEnergyDemand.ToArray(),state.PrimaryEnergyKilowattHoursPerSquareMetreYear);
            Verify("PEBnr",state.PrimaryEnergyNonRenewable.ToArray(),state.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear);
            Verify("PEBr",state.PrimaryEnergyRenewable.ToArray(),state.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear);
            Verify("CO2eq",state.CarbonDioxideEquivalentKilograms.ToArray(),state.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
            residuals.Add(state.Scenario,H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(state));
        }
        // Publish neither ledger nor evidence if any independent state fails.
        LocalCarrierResiduals=new System.Collections.ObjectModel.ReadOnlyDictionary<H5050ScenarioKind,double>(residuals);
        H5050FinalEnergy = candidate;
    }

    // Historical numerical admission is metadata only, not a second balance.
    internal void AttachFinalEnergyAdmission(H5050Result annotated)
    {
        var original = H5050FinalEnergy ?? throw new InvalidOperationException("REF16A: no committed H5050 result to annotate.");
        var withoutNewAdmissions = annotated with
        {
            ValidatedProduction = original.ValidatedProduction,
            BatchValidatedProduction = original.BatchValidatedProduction,
            ActualPairValidatedProduction = original.ActualPairValidatedProduction,
            CapacityHeldActualValidatedProduction = original.CapacityHeldActualValidatedProduction,
            NwgAnnualRequirementValidatedProduction = original.NwgAnnualRequirementValidatedProduction
        };
        if (withoutNewAdmissions != original)
            throw new InvalidOperationException("REF16A: admission cannot replace the H5050 balance or normative status.");
        H5050FinalEnergy = annotated;
    }
    /// <summary>Existing independent catalog calculation receipt; not a statutory H5050 result.
    /// Excluded from serialization because its ActualRun is this instance.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056InstalledCatalogMigration.Execution? InstalledCatalogExecution { get; internal set; }
    // The existing installed physical execution has a back-reference to this selected run.
    // Do not serialize cycles or reinterpret its independent state receipts as statutory.
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056InstalledPlantMigration.SixStateExecution? InstalledPhysicalSixStateExecution { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public EawReferenceCompatibleResult? InstalledPhysicalActual { get; internal set; }
    public H5050MaximumReferenceDiagnostic.Receipt? ReferenceComparison { get; set; }
    /// <summary>Common user-facing calculation receipt for explicitly selected comparison states.</summary>
    public EawReferenceCompatibleResult? GetReferenceCompatibleResult()=>InstalledCatalogExecution?.Actual??InstalledPhysicalActual??EawReferenceCompatibleResult.From(this);
    /// <summary>Additional physical hourly results; non-additive and non-certifying.
    /// Empty when no complete independent hourly evidence was provided.</summary>
    public IReadOnlyList<HourlyDispatchResult> HourlyWindPvChpElectricalDispatch { get; set; }
        = Array.Empty<HourlyDispatchResult>();
    /// <summary>Stage 7 non-additive physical reconciliation; no national energy credit.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage7PhysicalAudit"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage7PhysicalAudit")] public IntegratedPhysicalAuditResult? IntegratedPhysicalAudit { get; set; }
    /// <summary>Stage 7.2R1 one physical energy ledger with non-additive national indicators.</summary>
    public UnifiedComplementaryCalculation.Result? UnifiedComplementaryEnergyLedger { get; set; }
    /// <summary>Stage 7.2R4 physical pump ownership and native source verification.
    /// Non-additive audit; does not re-post electricity into H5050.</summary>
    public PumpOwnershipClosure.Result? PhysicalPumpOwnershipAudit { get; set; }
    /// <summary>Stage 7.2R6 source-driven pump ingress and native device evidence.
    /// This is non-posting and may be explicitly blocked in real projects.</summary>
    public NativePumpSourceClosure.Result? NativePumpSourceAudit { get; set; }
    /// <summary>R7: non-posting calculation from original hourly hydraulic
    /// operating points. Requires R6/R4/R5 and independently device-identified
    /// H5050 component equality before any production ownership claim.</summary>
    public NativeHourlyHydraulicAdapter.Output? NativeHourlyPumpHydraulicAudit { get; set; }
    /// <summary>R8 source-derived hydraulic states; incomplete input remains HOLD.</summary>
    public NativeHourlyHydraulicSolver.Output? NativeHourlyPumpSolverAudit {get;set;}
    /// <summary>R9 native-hourly circuit generation (non-posting and non-certifying).</summary>
    public NativeHourlyCircuitGenerator.Output? NativeHourlyCircuitGenerationAudit {get;set;}
    /// <summary>R13 generator / shared tank / circuit hourly first-law audit.
    /// Never creates national H5050 energy or certifies native full-service operation.</summary>
    public NativeHvacGraph.Result? NativeR13HvacGraphAudit {get;set;}
    /// <summary>R6 can only claim final imported-electricity ownership after
    /// the R4 source match AND the R5 whole-device H5050 reconciliation.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R6ProductionElectricalOwnershipClosed"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R6ProductionElectricalOwnershipClosed")] public bool ProductionElectricalOwnershipClosed =>
        NativePumpSourceAudit is {PumpSourceAndNativeMatched:true} &&
        PhysicalPumpOwnershipAudit?.PhysicalPumpsMatchedToNativeComponents==true &&
        ElectricDeviceOwnershipAudit?.AllImportedElectricityDeviceOwned==true;
    /// <summary>R9 production closure requires independent ISO 52016 zone re-solve
    /// including pump and pipe heat, and independently verified national service
    /// postings. The thermodynamic R9/R8/R7 operator alone is never sufficient.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R9ProductionH5050Closed"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R9ProductionH5050Closed")] public bool ProductionH5050CircuitOwnershipClosed =>
        NativeHourlyCircuitGenerationAudit?.Complete==true &&
        ProductionElectricalOwnershipClosed &&
        IntegratedPhysicalAudit?.SharedServiceIsoFeedbackIndependentlyVerified==true &&
        IntegratedPhysicalAudit?.AustrianServicePostingReconciled==true;
    /// <summary>Stage 7.2R5 conditional complete imported-electricity device
    /// provenance, source/exact proof, no additional H5050 posting.</summary>
    public CompleteElectricalDeviceOwnership.Result? ElectricDeviceOwnershipAudit { get; set; }
    public PreparedEawProject? Prepared { get; set; }
    public BuildingGeometryResult? Geometry { get; set; }
    public ClimateResult? Climate { get; set; }
    public TransmissionConductanceResult? Transmission { get; set; }
    public VentilationConductanceResult? Ventilation { get; set; }
    public MonthlyHeatLossResult? HeatTransfer { get; set; }
    public InternalHeatGainResult? InternalGains { get; set; }
    public SolarHeatGainResult? SolarGains { get; set; }
    public TotalHeatGainResult? TotalGains { get; set; }
    public ThermalStorageResult? ThermalStorage { get; set; }
    public MonthlyDemandResult? MonthlyDemand { get; set; }
    public ExternalCoolingDemandResult? ExternalCoolingDemand { get; set; }
    public B8110EnergyIndicatorResult? EnergyIndicators { get; set; }
    public List<Diagnostic> Diagnostics { get; } = new();
    public string Stage { get; set; } = "not started";
    public Exception? Exception { get; set; }
    public IReadOnlyDictionary<EawNormativeModule, EawModuleStatus> ModuleStatuses => _moduleStatuses;
    public bool Completed => MonthlyDemand is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error) && Exception is null;

    public void SetModuleStatus(EawNormativeModule module, EawModuleExecutionState state, string detail) =>
        _moduleStatuses[module] = new EawModuleStatus(module, state, detail);

    public void InitializeModuleStatuses()
    {
        SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Pending, "B 8110-5 / B 8110-6-1 production pipeline is active.");
        SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Pending, "H 5059-1 lighting pre-balance is integrated; legacy declared BelEB transfers remain a compatibility fallback.");
        SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw, EawModuleExecutionState.Pending, "H 5056-1 monthly system solver is integrated; alpha.9 hardens physical table/default inputs while H 5056-2 numerical acceptance remains independent.");
        SetModuleStatus(EawNormativeModule.H5057Rlt, EawModuleExecutionState.Pending, "H 5057 pre/post building-balance stages are internally integrated; H 5057-2 numerical acceptance remains independent.");
        SetModuleStatus(EawNormativeModule.H5058Cooling, EawModuleExecutionState.Pending, "H 5058 cooling-system final-energy stage is internally integrated; H 5058-2 numerical acceptance remains independent.");
        SetModuleStatus(EawNormativeModule.H5050FinalEnergy, EawModuleExecutionState.Pending, "H 5050-1 final-energy/primary-energy/CO2 aggregation is integrated after H 5056; H 5050-2 numerical acceptance is tracked independently.");
    }
}
