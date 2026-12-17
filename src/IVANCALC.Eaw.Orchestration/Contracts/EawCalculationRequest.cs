using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Frozen transport of the existing ordinary common heating network.
/// No monthly demand, operating hours, pump energy or source-closure flags.
/// The generator classification and zone definitions are independently bound
/// to the same installed source by the host.</summary>
public sealed record H5056CommonMonthlyHeatingSource(string ModelFingerprint,string GeneratorId,
    string PlantId,string PumpId,double PumpRatedKw,double MainMetres,double RiserMetres,
    IReadOnlyList<H5056CommonMonthlyHeatingSource.Destination> Destinations,
    string OperationAuthority,bool YearRoundAvailable,string SourceId)
{
    public sealed record Destination(ZoneId ZoneId,string CircuitId,double LocalMetres,
        double MainFraction,double RiserFraction,double PumpFraction);
}


/// <summary>Rhino-independent request boundary for the complete internal EAW calculation graph.</summary>
public sealed record EawCalculationRequest
{
    public EawProject Project { get; init; }

    // Only the graph binder may construct this transient local service input.
    [System.Text.Json.Serialization.JsonIgnore]
    internal MonthlyServiceGraph? NationalServices {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    internal MonthlyServiceGraph? InstalledServices {get;init;}
    /// <summary>Frozen Zone Manager graph transported to the native grouped H5056 evidence gate.
    /// Internal transport only, not a second project equipment input.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemModel? GroupedCanonicalGraph {get;init;}
    /// <summary>Internal explicit local-network evidence. No inference from physical hourly pump usage.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056CanonicalNwgNetwork.ExecutionEvidence? GroupedNwgNetworkEvidence {get;init;}
    /// <summary>Frozen actual grouped CAV heating source; no independent energy input.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056CommonMonthlyHeatingSource? CommonMonthlyHeatingSource {get;init;}


    /// <summary>Source-authored common pipe destinations, exchanger rating and district carrier.
    /// No default fractions or synthetic rating. The ordinary dispatcher selects the operator.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050OrdinaryDistrictProduction.Evidence? OrdinaryDistrictEvidence {get;init;}
    public ClimateBasis ClimateBasis { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056SharedMonthlyPlan? SharedMonthlyPlan { get; init; }
    /// <summary>Ephemeral upstream post-local-loss evidence only, not serialized or a user input.
    /// Source-open until the ordinary canonical monthly upstream owner supplies this ledger.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedHeatingGeneration.Source? SharedHeatingInletSource { get; init; }
    /// <summary>Ephemeral physical upstream contract; no monthly energy inputs or independent UI editor.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedHeatingUpstream.Source? SharedHeatingUpstreamSource { get; init; }
    /// <summary>Frozen ordinary physical source; monthly operating periods are bound only after B8110/H5057 coupling.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedHeatingUpstream.DeferredSource? SharedHeatingPhysicalSource { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056IndependentMonthlyPlantGroups? IndependentMonthlyPlantGroups { get; init; }
    /// <summary>Explicit comparison convention for actual combined boilers. Null is the unchanged printed-method path.
    /// The reference-compatible result is not posted into statutory H5050 until its authority is resolved.</summary>
    public H5056ActualReferenceMethod? ActualReferenceMethod { get; init; }
    /// <summary>Source-owned installed catalog comparison. Reuses the existing migration, not a normative override.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056InstalledCatalogInputs? InstalledCatalogInputs { get; init; }
    /// <summary>Source-owned physical equipment input from Zone Manager or the API.
    /// Resolved by Calculate; never a case or result selector.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056InstalledPhysicalSelection? InstalledPhysicalSelection { get; init; }
    /// <summary>Source-authored air-side equipment for the existing AP-compatible service convention.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050InstalledAirServiceSelection? InstalledAirServiceSelection { get; init; }
    /// <summary>Explicit physical hydrogen CHP operating schedules; never a T59 numerical or statutory override.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050InstalledChpSelection? InstalledChpSelection { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050T59ApSelection? InstalledT59ApSelection {get;init;}
    // Thermal-only loss network. It cannot own a generator or settle energy.
    internal H5056DhwLossInput? ThermalDhwNetwork {get;init;}
    public bool ComparisonReferenceVentilation { get; internal init; }
    // Internal Eq.9 transform for independently evaluated natural-ventilation NWG air-service Ref.
    internal bool ApNaturalReferenceVentilation { get; init; }
    // Internal opt-in, set only by the installed catalog actual-services owner.
    internal bool CatalogActualServicesOnly { get; init; }
    public H5050ReferenceComparisonMethod? ReferenceComparisonMethod { get; init; }
    public IReadOnlyList<OpaqueSolarGainInput> OpaqueSolarInputs { get; init; }
    public IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions { get; init; }
    public IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhwDefinitions { get; init; }
    public IReadOnlyList<H5057RltDefinition> RltDefinitions { get; init; }
    /// <summary>Explicitly enable independently iterated Eq. (5) night calendar. Comparative bounded prose is never statutory. Default retains prior behavior.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public H5057NightCalendarMode CoupledNightCalendar { get; init; }
    /// <summary>Explicit AP-equivalent comparison; never eligible for statutory posting.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnableApEquivalentRltCoolingComparison { get; init; }
    /// <summary>Independent RK/SK comparative service ledger, never a statutory or complete six-state settlement.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnableApEquivalentH5050Settlement { get; init; }
    /// <summary>Optional independently authored physical comparison plants. Null preserves reference/allowable HOLD.
    /// Not an automatic normative Ref/Zul materializer and never admitted for statutory posting.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? ComparativeReferencePlant { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? ComparativeAllowablePlant { get; init; }
    public IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions { get; init; }
    public IReadOnlyList<EawPhotovoltaicDefinition> PhotovoltaicDefinitions { get; init; }
    public EawPreBalanceTransfers PreBalanceTransfers { get; init; }
    public EawCalculationPolicies Policies { get; init; }
    public H5050ExternalSystemEnergy ExternalSystemEnergy { get; init; }
    /// <summary>Experimental national-only reference-coefficient materialization for supported conventional fixtures.
    /// Actual equipment states are unchanged; full reference topology/gain-state admission remains HOLD.</summary>
    public bool UseOibReferenceBoilerCoefficientsInAllowableScenarios { get; init; }

    /// <summary>Optional independent monthly conversion profiles for the national scenario
    /// materializer. Empty retains the historical annual reference route (or explicit
    /// source-open fallback for the monthly PV validation preset). Not physical inputs.</summary>
    public IReadOnlyList<H5050ConversionFactorProfile> ExternalMonthlyConversionFactors { get; init; }
        = Array.Empty<H5050ConversionFactorProfile>();
    /// <summary>Optional explicit climate package used by temporary/hourly bridges. When null, the AT climate service resolves from ClimateBasis and Project.Location.</summary>
    public ClimateResult? ClimateOverride { get; init; }
    /// <summary>Explicit physical site design outdoor temperature, bound to the resolved
    /// location and elevation. Does not replace the weather package or reference climate.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EawSiteDesignTemperature? SiteDesignTemperature { get; init; }
    /// <summary>Optional monthly useful heating/cooling need override for downstream H505x system calculations. B 8110 monthly heat-transfer/gain/storage state remains calculated and is retained for H 5056 period semantics.</summary>
    public EawMonthlyEnergyNeedOverride? MonthlyEnergyNeedOverride { get; init; }
    /// <summary>Optional verified same-scenario physical replacements. Default is EMPTY;
    /// never inferred from a generic H5056 fuel aggregate or boiler type.</summary>
    public IReadOnlyList<H5050NativeBoilerCandidate> NativeBoilerCandidates { get; init; }
        = Array.Empty<H5050NativeBoilerCandidate>();
    /// <summary>Ephemeral existing-hourly-dispatch HP energy candidates;
    ///  never user-authored normative energy or a second H5056 dispatch.</summary>
    public IReadOnlyList<H5050NativeHeatPumpCandidate> NativeHeatPumpCandidates { get; init; }
        = Array.Empty<H5050NativeHeatPumpCandidate>();
    /// <summary>Source-audited Stage-C physical pump candidate; only existing H5056 component may be claimed.</summary>
    public IReadOnlyList<H5050NativeAcceptedHydronicPumpCandidate> NativeAcceptedHydronicPumpCandidates { get; init; }
        = Array.Empty<H5050NativeAcceptedHydronicPumpCandidate>();
    public IReadOnlyList<H5050NativeAcceptedLuminaireCandidate> NativeAcceptedLuminaireCandidates { get; init; }
        = Array.Empty<H5050NativeAcceptedLuminaireCandidate>();
    /// <summary>Stage6B6 independently audited monthly shared-plant evidence. Must be
    /// derived from per-hour generator-to-zone allocation and the existing B3 dispatch;
    /// user-authored ratios and inferred Qh* allocations are not accepted.</summary>
    public IReadOnlyList<H5056SharedHeatPumpPlantEvidence> NativeSharedHeatPumpPlantEvidence { get; init; }
        = Array.Empty<H5056SharedHeatPumpPlantEvidence>();
    /// <summary>Stage6C4 explicit EN15316-4-3 solar collector -> EN15316-5 storage
    /// -> H5056 service-delivery receipts. Not inferred from collector geometry,
    /// not synthesized from energy demand, and never set by a legacy PV system.
    /// Zero entries preserve the existing production route.</summary>
    public IReadOnlyDictionary<ClimateBasis, IReadOnlyDictionary<ZoneId, H5056En15316Part43NativePosting.Posting>> NativeSolarThermalPostingsByClimate { get; init; }
        = new Dictionary<ClimateBasis, IReadOnlyDictionary<ZoneId, H5056En15316Part43NativePosting.Posting>>();

    /// <summary>Stage6D3 CHP co-product receipts produced by the EN 15316-4-4 numerical
    /// kernel and physical storage acceptance. Empty by default; NEVER user-authored
    /// aggregate CHP generation or a second automatic dispatch.</summary>
    public IReadOnlyList<H5050NativeChpCandidate> NativeChpCandidates { get; init; }
        = Array.Empty<H5050NativeChpCandidate>();

    /// <summary>Stage 6E.3: opt-in, independently sourced site/reference monthly district
    /// meter and EN15316-4-5 indicator receipts. Zero entries preserve all national results.
    /// Annual network factors are NOT national H5050 factor overrides.</summary>
    public IReadOnlyList<H5050NativeDistrictEnergyCandidate> NativeDistrictEnergyCandidates { get; init; }
        = Array.Empty<H5050NativeDistrictEnergyCandidate>();

    /// <summary>Optional externally confirmed, documented national decision for an individual
    /// district-cooling network. Never derived from supplier EN15316-4-5 factors or
    /// automatically accepted by entering arbitrary numbers in Zone Manager.</summary>
    public H5050DistrictCoolingConversionApproval? DistrictCoolingConversionApproval { get; init; }

    /// <summary>Stage 6F.3 source-exact EN15316-4-8 hourly candidates. Never user-entered annual fuel.
    /// Strict H5056 generator lineage and independent SITE/REFERENCE hourly runs are required.</summary>
    public IReadOnlyList<H5050NativeEn48HeatingCandidate> NativeEn48HeatingCandidates { get; init; }
        = Array.Empty<H5050NativeEn48HeatingCandidate>();

    /// <summary>Stage 6F.4R3: explicitly authorize EN48 hourly receipts to replace the
    /// source in the FIRST H5056 calculation of each REAL national scenario.
    /// Default false preserves pre-R3 audit-only behavior for older callers.
    /// The Rhino Calculate entrypoint opts in only with a complete frozen hourly pair.
    /// H5050 is then rebuilt from that H5056, never patched independently.</summary>
    public bool ActivateNativeEn48InNationalCalculate { get; init; } = false;

    /// <summary>Stage 7.2R1 one immutable EN15316 physical distribution/emission
    /// substrate per climate; applicable H505x indicators complement this same
    /// energy ledger and are never counted as a second physical output.
    /// No month-to-hour synthetic profiles or parallel engine selection.</summary>
    public IReadOnlyDictionary<ClimateBasis,SharedThermalServiceLedger.Plan>
        NativeSharedThermalServicePlansByClimate { get; init; }
        = new Dictionary<ClimateBasis,SharedThermalServiceLedger.Plan>();

    /// <summary>R13 optional exact frozen generator/storage/circuit graph. This is
    /// an independent physical audit, not a new calculation profile or H5050 posting.</summary>
    public NativeHvacGraph.FrozenGraph? NativeR13HvacGraph {get;init;}
    public IReadOnlyDictionary<ClimateBasis,NativeHvacGraph.SourceYear>
        NativeR13HvacSourceYears {get;init;}
        = new Dictionary<ClimateBasis,NativeHvacGraph.SourceYear>();

    /// <summary>R14 direct native source dispatch provenance/HOLD; never a national
    /// posting instruction. The Grasshopper adapter alone executes Stage H.</summary>
    public string? NativeR14DirectGenerationStatus {get;init;}
    public string? NativeR15SharedStorageDispatchStatus {get;init;}

    /// <summary>Stage 7.2R6 frozen Zone Manager physical pump equipment. Never
    /// derive identity from a H505x category or a design power.</summary>
    public IReadOnlyList<NativePumpSourceClosure.FrozenPump> NativeFrozenPumps { get; init; }
        = Array.Empty<NativePumpSourceClosure.FrozenPump>();

    /// <summary>Actual source-hourly hydraulic/meter outputs, both SITE and REFERENCE.
    /// Absence is a production blocker, never filled from monthly energy.</summary>
    public IReadOnlyList<NativePumpSourceClosure.HourlySource> NativePumpHourlySources { get; init; }
        = Array.Empty<NativePumpSourceClosure.HourlySource>();

    /// <summary>Stage 7.2R9: original independently calculated hourly emitter /
    /// distribution source rows for BOTH climate scenarios. Unlike R8, this
    /// source contract does not require the user to supply preallocated pump
    /// heat or precomputed source thermal energy. It does not synthesize loads.
    /// Mutually exclusive with supplied thermal plans and pump hourly sources.
    /// </summary>
    public IReadOnlyDictionary<ClimateBasis,NativeHourlyCircuitGenerator.SourceYear>
        NativeHourlyCircuitSourceYears {get;init;}
        = new Dictionary<ClimateBasis,NativeHourlyCircuitGenerator.SourceYear>();
    public IReadOnlyList<NativeHourlyCircuitGenerator.PumpRouting>
        NativeHourlyPumpThermalRoutings {get;init;}
        = Array.Empty<NativeHourlyCircuitGenerator.PumpRouting>();

    /// <summary>Stage 7.2R7: ORIGINAL solver hourly pressure, flow, duty, resolved
    /// national effort factor and physical motor/shaft heat destination. These
    /// come from an admitted native hydraulic solver, not H505x monthly totals.
    /// R7 produces R6 receipts using the existing effective R3 equations.
    /// Mutually exclusive with precomputed NativePumpHourlySources.</summary>
    public IReadOnlyList<NativeHourlyHydraulicAdapter.NativeOperatingPoint>
        NativeHourlyPumpOperatingPoints { get; init; }
        = Array.Empty<NativeHourlyHydraulicAdapter.NativeOperatingPoint>();

    /// <summary>R8 source-native hydraulic model frozen in Zone Manager. The solver
    /// requires genuine complete source-hourly thermal circuits for both climates.
    /// It does not manufacture missing H505x hourly receipts.</summary>
    public IReadOnlyList<NativeHourlyHydraulicSolver.PumpControl> NativePumpHydraulicControls {get;init;}
        = Array.Empty<NativeHourlyHydraulicSolver.PumpControl>();
    public IReadOnlyList<NativeHourlyHydraulicSolver.CircuitControl> NativeCircuitHydraulicControls {get;init;}
        = Array.Empty<NativeHourlyHydraulicSolver.CircuitControl>();

    /// <summary>Stage 7.2R4: frozen physical-pump-to-native H5050 component
    /// lineage. This is evidence only, never additional electrical demand.
    /// Empty unless independently verified device paths were supplied.</summary>
    public IReadOnlyList<PumpOwnershipClosure.FrozenNativeBinding>
        NativePumpH5050Bindings { get; init; }
        = Array.Empty<PumpOwnershipClosure.FrozenNativeBinding>();

    /// <summary>Stage 7.2R5 independent complete source/device lineage for every
    /// imported electric H5050 row. No default synthetic mappings or inferred
    /// DeviceIds. Requires R4 independently receipted physical pumps.</summary>
    public IReadOnlyList<CompleteElectricalDeviceOwnership.FrozenDeviceBinding>
        NativeElectricDeviceBindings { get; init; }
        = Array.Empty<CompleteElectricalDeviceOwnership.FrozenDeviceBinding>();

    /// <summary>Stage 6C.7 source-neutral physical storage evidence per climate and
    /// zone. A validated audit boundary, NOT automatically posted generation energy;
    /// H5056 source rows must first be atomically reconciled with this ledger.</summary>
    public IReadOnlyDictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>> NativeUnifiedStorageEvidenceByClimate { get; init; }
        = new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>>();

    /// <summary>Stage 6C.8: explicit, source-exact, opt-in atomic national posting.
    /// Zone Manager must supply the unique frozen plant/device identities; this is
    /// NOT inferred from a legacy H5056 mixed fuel aggregate.</summary>
    public IReadOnlyDictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,H5056UnifiedStorageAtomicBinding>>
        NativeUnifiedStorageAtomicBindingsByClimate { get; init; }
        = new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,H5056UnifiedStorageAtomicBinding>>();

    /// <summary>Stage 6C.9: source-verified shared heating/DHW physical plant
    /// accounting. The existing single-service Stage6C8 path is unchanged.
    /// A shared plant is not a service-fuel allocation and does not certify
    /// independent H5056 service-specific final-energy indicators.</summary>
    public IReadOnlyDictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,H5056UnifiedStorageAtomicBinding>>
        NativeUnifiedSharedPlantBindingsByClimate { get; init; }
        = new Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,H5056UnifiedStorageAtomicBinding>>();

    public IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence> ResolveUnifiedStorageEvidence(ClimateBasis basis)
    {
        if(NativeUnifiedStorageEvidenceByClimate is null)
            throw new InvalidOperationException("EN15316-5-6C7-CLIMATE: null frozen physical evidence map");
        if(NativeUnifiedStorageEvidenceByClimate.Count==0)
            return new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>();
        if(!NativeUnifiedStorageEvidenceByClimate.TryGetValue(basis,out var map) || map is null)
            throw new InvalidOperationException("EN15316-5-6C7-CLIMATE: no separate physical storage ledger for "+basis);
        foreach(var x in map)
        {
            if(x.Value is null || x.Key != x.Value.ZoneId || x.Value.ClimateBasis!=basis)
                throw new InvalidOperationException("EN15316-5-6C7-ZONE: climate/zone owner mismatch");
            x.Value.Validate();
        }
        return map;
    }

    /// <summary>Never carry site-climate solar energy over to reference climate.
    /// When any native solar evidence is supplied both physical climates require
    /// separately executed, climate-specific receipts. Benchmark/reference-ventilation
    /// states do not silently inherit the actual installed generation.</summary>
    public IReadOnlyDictionary<ZoneId, H5056En15316Part43NativePosting.Posting> ResolveNativeSolarThermalPostings(ClimateBasis basis)
    {
        if (NativeSolarThermalPostingsByClimate is null)
            throw new InvalidOperationException("EN43-6C4-CLIMATE: missing native solar climate map");
        if (NativeSolarThermalPostingsByClimate.Count == 0)
            return new Dictionary<ZoneId,H5056En15316Part43NativePosting.Posting>();
        if (!NativeSolarThermalPostingsByClimate.TryGetValue(basis,out var entries) || entries is null)
            throw new InvalidOperationException($"EN43-6C4-CLIMATE: no solar thermal physical receipts for {basis}; source climate cannot be recycled for a second climate scenario");
        return entries;
    }
    /// <summary>Stage 6G.3: native turbine + weather + frozen bus proofs for separate REAL
    /// reference/site climates. The national result is held until legal wind credit is sourced.</summary>
    public IReadOnlyList<WindElectricalCandidate> NativeWindElectricalCandidates { get; init; }
        = Array.Empty<WindElectricalCandidate>();
    public IReadOnlyList<ElectricalBusEvidence> NativeElectricalBusEvidence { get; init; }
        = Array.Empty<ElectricalBusEvidence>();
    /// <summary>Stage6G3R1 opt-in. Physically sourced 8760/8784 hourly PV/CHP/Wind
    /// and loads; never inferred from H5056 monthly sums. No national wind credit.</summary>
    public IReadOnlyList<HourlyBusInput> NativeHourlyElectricalBusEvidence { get; init; }
        = Array.Empty<HourlyBusInput>();

    /// <summary>Stage J.3: source-owned, scenario-specific physical AHU electrical
    /// receipts and exclusive frozen Zone Manager links. This is a replacement
    /// inside the one canonical H5050 calculation, never a second energy ledger.
    /// No data are inferred for the other climate or legal reference states.</summary>
    public IReadOnlyList<NativeAhuScenarioPosting> NativeAhuElectricalPostings { get; init; }
        = Array.Empty<NativeAhuScenarioPosting>();
    /// <summary>Single EN16798-5-1 physical air-transport calculation; H5057
    /// supplies national classification, not an independent fan electricity result.</summary>
    public IReadOnlyList<UnifiedVentilationScenarioPosting> UnifiedVentilationPostings { get; init; }
        = Array.Empty<UnifiedVentilationScenarioPosting>();

    public int StopAfterBuildingDemandStage { get; init; }

    public EawCalculationRequest(
        EawProject project,
        ClimateBasis climateBasis,
        IReadOnlyList<OpaqueSolarGainInput>? opaqueSolarInputs,
        EawPreBalanceTransfers? preBalanceTransfers,
        IReadOnlyList<EawLightingSystemDefinition>? lightingDefinitions,
        IReadOnlyList<H5056HeatingDhwDefinition>? heatingDhwDefinitions,
        EawCalculationPolicies policies,
        int stopAfterBuildingDemandStage = 12,
        H5050ExternalSystemEnergy? externalSystemEnergy = null,
        IReadOnlyList<H5057RltDefinition>? rltDefinitions = null,
        IReadOnlyList<H5058CoolingDefinition>? coolingDefinitions = null,
        IReadOnlyList<EawPhotovoltaicDefinition>? photovoltaicDefinitions = null,
        ClimateResult? climateOverride = null,
        EawMonthlyEnergyNeedOverride? monthlyEnergyNeedOverride = null)
    {
        Project = project ?? throw new ArgumentNullException(nameof(project));
        ClimateBasis = climateBasis;
        OpaqueSolarInputs = (opaqueSolarInputs ?? Array.Empty<OpaqueSolarGainInput>()).ToArray();
        LightingDefinitions = (lightingDefinitions ?? Array.Empty<EawLightingSystemDefinition>()).Select(x => x.Validate()).ToArray();
        HeatingDhwDefinitions = (heatingDhwDefinitions ?? Array.Empty<H5056HeatingDhwDefinition>()).ToArray();
        RltDefinitions = (rltDefinitions ?? Array.Empty<H5057RltDefinition>()).ToArray();
        CoolingDefinitions = (coolingDefinitions ?? Array.Empty<H5058CoolingDefinition>()).ToArray();
        PhotovoltaicDefinitions = (photovoltaicDefinitions ?? Array.Empty<EawPhotovoltaicDefinition>()).Select(x => x.Validate()).ToArray();
        PreBalanceTransfers = preBalanceTransfers ?? EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null);
        Policies = policies ?? throw new ArgumentNullException(nameof(policies));
        ExternalSystemEnergy = externalSystemEnergy ?? new H5050ExternalSystemEnergy();
        ClimateOverride = climateOverride;
        MonthlyEnergyNeedOverride = monthlyEnergyNeedOverride;
        StopAfterBuildingDemandStage = Math.Clamp(stopAfterBuildingDemandStage, 1, 12);
    }
}


/// <summary>Independent physical PV surface used by Phase 6.7. It is not an H 5056 legal SolG/Komp/Opt classification.</summary>
public sealed record EawPhotovoltaicSurfaceDefinition(
    ElementId SurfaceId,
    double AreaSquareMetres,
    double AzimuthDegrees,
    double TiltDegrees);

/// <summary>
/// Phase 6.7 independent on-site photovoltaic definition. Gross generation is source-backed by H 5056-1 Eq.(200),
/// Table 52 module efficiency and Table 53 system performance factor. Legal OIB/H5056 SolG/Komp/Opt classification
/// intentionally remains a separate advanced/compliance concern.
/// </summary>
public sealed record EawPhotovoltaicDefinition(
    IReadOnlyList<EawPhotovoltaicSurfaceDefinition> Surfaces,
    string TechnologyId,
    string InstallationTypeId,
    double ModuleEfficiency,
    double SystemPerformanceFactor,
    bool SourceInputsClosed,
    string SourceNote,
    double? DeclaredPeakPowerKilowatts = null)
{
    public double TotalAreaSquareMetres => Surfaces.Sum(x => x.AreaSquareMetres);
    public double TotalPeakPowerKilowatts => DeclaredPeakPowerKilowatts ?? (TotalAreaSquareMetres * ModuleEfficiency * 1.0);

    public EawPhotovoltaicDefinition Validate()
    {
        if (Surfaces is null || Surfaces.Count == 0) throw new ArgumentException("At least one PV surface is required.", nameof(Surfaces));
        if (Surfaces.Any(x => !double.IsFinite(x.AreaSquareMetres) || x.AreaSquareMetres <= 0.0 || !double.IsFinite(x.AzimuthDegrees) || !double.IsFinite(x.TiltDegrees) || x.TiltDegrees is < 0.0 or > 180.0))
            throw new ArgumentException("PV surfaces require positive finite area and finite orientation.", nameof(Surfaces));
        if (!double.IsFinite(ModuleEfficiency) || ModuleEfficiency is <= 0.0 or > 1.0) throw new ArgumentOutOfRangeException(nameof(ModuleEfficiency));
        if (!double.IsFinite(SystemPerformanceFactor) || SystemPerformanceFactor is <= 0.0 or > 1.0) throw new ArgumentOutOfRangeException(nameof(SystemPerformanceFactor));
        if (DeclaredPeakPowerKilowatts.HasValue && (!double.IsFinite(DeclaredPeakPowerKilowatts.Value) || DeclaredPeakPowerKilowatts.Value <= 0.0))
            throw new ArgumentOutOfRangeException(nameof(DeclaredPeakPowerKilowatts));
        return this;
    }
}


/// <summary>One zone row for a temporary monthly useful-energy override consumed only by downstream H505x system modules.</summary>
public sealed record EawMonthlyZoneEnergyNeedOverride(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> HeatingDemand,
    MonthlyValues<EnergyKWh> CoolingDemand);

/// <summary>
/// Explicit bridge contract: replaces only monthly useful heating/cooling demand after the ordinary B 8110 monthly building-balance stages.
/// It does not replace heat-transfer, gains, time constants or utilization-factor evidence and therefore cannot be represented as a native AT B 8110 demand certification.
/// </summary>
public sealed record EawMonthlyEnergyNeedOverride(
    string ProfileId,
    IReadOnlyList<EawMonthlyZoneEnergyNeedOverride> Zones,
    string Source,
    bool IsNormativeBuildingDemand = false)
{
    public EawMonthlyEnergyNeedOverride Validate(IReadOnlyCollection<ZoneId> expectedZones)
    {
        if (string.IsNullOrWhiteSpace(ProfileId)) throw new ArgumentException("ProfileId is required.", nameof(ProfileId));
        if (string.IsNullOrWhiteSpace(Source)) throw new ArgumentException("Source is required.", nameof(Source));
        if (Zones is null || Zones.Count == 0) throw new ArgumentException("At least one zone override is required.", nameof(Zones));
        var duplicate = Zones.GroupBy(x => x.ZoneId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) throw new InvalidOperationException($"Zone '{duplicate.Key.Value}' occurs more than once in monthly energy-need override.");
        var expected = expectedZones.OrderBy(x => x.Value, StringComparer.Ordinal).ToArray();
        var actual = Zones.Select(x => x.ZoneId).OrderBy(x => x.Value, StringComparer.Ordinal).ToArray();
        if (!expected.SequenceEqual(actual))
            throw new InvalidOperationException($"Monthly energy-need override zone ownership mismatch. Expected=[{string.Join(",", expected.Select(x=>x.Value))}]; actual=[{string.Join(",", actual.Select(x=>x.Value))}].");
        return this;
    }
}

/// <summary>Immutable handoff to the H5050 six-scenario materializer. Both the
/// hourly physical source and the frozen national component proof are mandatory.</summary>
public sealed record NativeAhuScenarioPosting(
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind Scenario,
    IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAhuAtomicPosting.ElectricalDeviceMonth> Devices,
    IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAhuAtomicPosting.FrozenNationalBinding> Bindings);

/// <summary>One completed AHU source year for one real climate, before H5050 conversion.</summary>
public sealed record UnifiedVentilationScenarioPosting(
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind Scenario,
    IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050UnifiedVentilationEnergy.Fan> Fans);
