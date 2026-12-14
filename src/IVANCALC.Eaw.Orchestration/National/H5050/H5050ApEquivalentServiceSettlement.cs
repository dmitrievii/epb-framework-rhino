using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Explicit non-certifying settlement of independently executed AP-compatible actual states.
/// No reference/allowable state is populated from installed equipment; no statutory flags are promoted.
/// Useful energy remains separate from carrier rows. Cooling-period fan ownership is exclusive.</summary>
public static class H5050ApEquivalentServiceSettlement
{
    public sealed record MechanicalReferenceBoundary(double ThermalReferenceVolumeM3,double InstalledProcessVolumeM3,double ExpectedProcessVolumeM3,bool Eq9TracePresent);
    public sealed record State(H5050ScenarioKind Scenario, string Status, H5050EnergyCarrierLedger? Ledger,
        MonthlyValues<EnergyKWh>? HeatingConditioning, MonthlyValues<EnergyKWh>? HeatingCorrection,
        MonthlyValues<EnergyKWh>? CoolingFinalEnergy, MonthlyValues<EnergyKWh>? HeatingFan,
        MonthlyValues<EnergyKWh>? CoolingFan, MonthlyValues<EnergyKWh>? HumidificationFinalEnergy,
        IReadOnlyList<string> Blockers, IReadOnlyList<string> Assumptions)
    {
        public bool StatutoryAdmission => false;
        public bool CompleteBuildingSettlement => false;
        public H5056HeatingDhwResult? ComparativeHeating { get; init; }
        // Calculated indicators describe the posted ledger, not whole-building compliance.
        public H5050ScenarioResult? ComparativeLedgerIndicators { get; init; }
        // Energy of physically settled services when RLT-only cooling cannot cover all demand.
        // Never published as a complete building indicator or statutory certificate.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050ScenarioResult? SettledEquipmentIndicators { get; init; }
        public string? IndicatorHold { get; init; }
        public string? IndependentPlantSource { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MechanicalReferenceBoundary? MechanicalReference { get; init; }
        // Building-only certificate comparison, not the equipment heat demand and not a normative admission.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050BuildingDemandStateResult? CertificateThermalState { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050BuildingOnlyHeatingMonth>? CertificateHeatingBoundary { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050DistrictHeatingServiceReport.Row>? ActualServiceReport { get; init; }
        public MonthlyValues<EnergyKWh>? UsefulHeatingDemand { get; init; }
        public MonthlyValues<EnergyKWh>? UsefulCoolingDemand { get; init; }
        public H5056AnnexBAbsorptionFeedbackResult? ComparativeAbsorptionFeedback { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5058CoolingAllocationReceipt? CoolingAllocation { get; init; }
    }
    public sealed record NwgAnnualCoolingLimit(double DefaultCoolingDemand,double TechnologyFactor,double SpecificAnnualLimit,string Source);
    public sealed record NwgAllowableHeatingReceipt(H5050AllowableHwbDiagnostic.DesignBenchmark Benchmark,
        H5050MaximumReferenceDiagnostic.Receipt? ReferenceClimate,H5050MaximumReferenceDiagnostic.Receipt? SiteClimate,
        IReadOnlyList<string> Holds)
    {
        public bool CompleteAirServiceSettlement=>false;
        public NwgAnnualCoolingLimit? AnnualReferenceCoolingLimit {get;init;}
    }
    public sealed record NwgAnnualEq84(double HeatingIncludingHeatingFan,double AnnualCoolingLimit,double LightingBenchmarkComponent,double OperationalElectricity,double AnnualAllowableEeb,string Source)
    { public bool StatutoryAdmission=>false; }
    public sealed record NwgHeightCorrectedRequirement(double HeightFactor,double AllowableHwb,double HeatingIncludingHeatingFan,
        double CorrectedCoolingLimit,double CorrectedLightingComponent,double CorrectedOperationalElectricity,double AnnualAllowableEeb)
    { public bool StatutoryAdmission=>false; public string Source=>"H5050-2 section 6.1 Eq.1,3,4; independently calculated NWG B9 maximum-reference heating; annual RK only"; }
    // A heating-only independent reference plant, not the installed process-air comparator.
    public sealed record NwgIndependentHeatingRequirement(H5050MaximumReferenceDiagnostic.Receipt ReferenceClimate,
        H5050MaximumReferenceDiagnostic.Receipt SiteClimate)
    {
        public bool StatutoryAdmission=>false;
        public string Source=>"Existing H5056 NWG maximum-reference heating operator, independently materialized window-ventilated office basis; no installed RLT or cooling process energy.";
    }
    public sealed record NwgUnifiedAllowableReceipt(H5050MaximumReferenceDiagnostic.Receipt? ReferenceClimate,H5050MaximumReferenceDiagnostic.Receipt? SiteClimate,
        NwgAnnualEq84? AnnualReferenceRequirement,IReadOnlyList<string> Holds)
    { public bool StatutoryAdmission=>false;
      [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
      public NwgHeightCorrectedRequirement? HeightCorrectedRequirement {get;init;}
      [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
      public NwgIndependentHeatingRequirement? IndependentReferenceHeating {get;init;}
    }
    // Distinct from ordinary comparative building indicators. No coverage or statutory promotion.
    public sealed record EquipmentOnlyActualState(H5050ScenarioKind Scenario,H5050ScenarioResult Indicators,H5058CoolingAllocationReceipt CoolingAllocation);
    public sealed record EquipmentOnlyActualReceipt(H5050ValidatedProductionReceipt Admission,IReadOnlyList<EquipmentOnlyActualState> States)
    { public bool StatutoryAdmission=>false; public bool CompleteBuildingSettlement=>false; }
    public sealed record Receipt(IReadOnlyList<State> States)
    {
        public bool StatutoryAdmission => false;
        public bool CompleteSixStateSettlement => false;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public NwgAllowableHeatingReceipt? NwgAllowableHeating {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public NwgUnifiedAllowableReceipt? NwgUnifiedAllowable {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5050BuildingDemandStateResult>? NwgReferenceDemandStates {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<string>? NwgReferenceDemandHolds {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050NwgAnnualRequirementReceipt? AnnualRequirementAdmission {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public EquipmentOnlyActualReceipt? EquipmentOnlyActualAdmission {get;init;}
        public bool SixComparativeLedgersCalculated => States.Count==6 && States.All(x=>x.Ledger is not null);
    }

    // H5050-2:2026, 6.3.7, Tables 100–102 reports energy for an RLT-only
    // installation; H5058-2 cooling variant 2 does not require a fictitious static plant.
    // Publish the already settled equipment ledger, never a full-demand/compliance claim.
    internal static H5050ScenarioResult? CoveredEquipmentEnergy(State state)
    {
        if(state.SettledEquipmentIndicators is not {} e)return null;
        if(state.ComparativeLedgerIndicators is not null || state.StatutoryAdmission || state.CompleteBuildingSettlement ||
            e.IsComplete || e.Scenario!=state.Scenario || state.Ledger is null || !ReferenceEquals(e.Ledger,state.Ledger) ||
            state.ComparativeHeating is null || state.CoolingAllocation is not {UnallocatedKilowattHours:>1e-8} a ||
            a.Months.Count!=12 || state.CoolingFinalEnergy is null ||
            !state.Blockers.Any(b=>b=="H5058 unallocated useful cooling remains visible; no complete cooling coverage claim." || b=="Independent Zul cooling has unallocated useful demand."))
            throw new InvalidOperationException("Invalid RLT equipment settlement authority.");
        for(int i=0;i<12;i++)
        {
            var m=a.Months[i];
            if(m.Month!=i+1 || new[]{m.CorrectedDemand,m.RltRoom,m.StaticUseful,m.CoolingDays,m.Unallocated,m.ExcessRlt}.Any(v=>!double.IsFinite(v)||v<0) ||
                m.StaticUseful>1e-8 || Math.Abs(m.CorrectedDemand+m.ExcessRlt-m.RltRoom-m.StaticUseful-m.Unallocated)>1e-7*Math.Max(1,m.CorrectedDemand) ||
                Math.Abs(e.CoolingEnergyDemand[i]-state.CoolingFinalEnergy[i])>1e-8)
                throw new InvalidOperationException("RLT allocation or cooling energy does not reconcile.");
        }
        return e;
    }

    internal static void PublishComparativeEnergy(EawOrchestrationResult run,Receipt receipt)
    {
        var eligible=receipt.States.Where(x=>x.ComparativeLedgerIndicators is not null).ToArray();
        if(eligible.Any(x=>x.StatutoryAdmission||x.CompleteBuildingSettlement||x.SettledEquipmentIndicators is not null||
            x.CoolingAllocation is {UnallocatedKilowattHours:>1e-8}||x.Ledger is null||
            x.ComparativeLedgerIndicators!.Scenario!=x.Scenario||x.ComparativeLedgerIndicators.IsComplete))
            throw new InvalidOperationException("REF11T: incomplete or conflicting AP service ledger.");
        var equipment=receipt.States.Where(x=>x.SettledEquipmentIndicators is not null).Select(x=>CoveredEquipmentEnergy(x)!).ToArray();
        var holds=receipt.States.Where(x=>x.ComparativeLedgerIndicators is null).Select(x=>new Diagnostic(
            "REF11T_COMPARATIVE_STATE_HOLD",DiagnosticSeverity.Warning,$"{x.Scenario}: {string.Join("; ",x.Blockers.Concat(x.IndicatorHold is null?Array.Empty<string>():new[]{x.IndicatorHold}))}")).ToList();
        foreach(var x in receipt.States.Where(x=>x.SettledEquipmentIndicators is not null))
            holds.Add(new("REF16B_RLT_UNMET_COOLING",DiagnosticSeverity.Warning,$"{x.Scenario}: installed equipment energy only; unallocated corrected cooling {x.CoolingAllocation!.UnallocatedKilowattHours:R} kWh; no statutory admission."));
        if(eligible.Length+equipment.Length==0)foreach(var hold in holds)if(!run.Diagnostics.Contains(hold))run.Diagnostics.Add(hold);
        H5050ComparativeResultPublisher.Publish(run,eligible.Select(x=>x.ComparativeLedgerIndicators!).Concat(equipment).ToArray(),
            "REF11T-AP-ComparativeServices-v1",holds);
    }

    internal sealed record PlannedState(H5050ScenarioKind Kind,bool HeatingBasis,EawCalculationRequest? Input,Exception? Failure);
    internal sealed record PreparedInputs(EawCalculationRequest Original,bool TypedAirServices,
        H5050AllowableHwbDiagnostic.DesignBenchmark? Benchmark,NwgAnnualCoolingLimit? CoolingLimit,IReadOnlyList<PlannedState> States);
    internal sealed record PreparedRun(PlannedState Plan,EawOrchestrationResult? Run,Exception? Failure);

    internal static PreparedInputs PrepareInputs(EawCalculationRequest request,bool typedAirServices,
        H5050AllowableHwbDiagnostic.DesignBenchmark? nwgAllowableBenchmark)
    {
        // Never reuse a climate override or external service ownership in the other climate.
        if(request.ClimateOverride is not null || (request.SiteDesignTemperature is not null &&
            (!typedAirServices || request.ComparativeReferencePlant is not null || request.ComparativeAllowablePlant is not null)) ||
            request.ExternalSystemEnergy != new H5050ExternalSystemEnergy() || request.PhotovoltaicDefinitions.Count != 0 ||
            request.ExternalMonthlyConversionFactors.Count != 0 || request.NativeSolarThermalPostingsByClimate.Count != 0 ||
            request.NativeEn48HeatingCandidates.Count != 0 || request.NativeAhuElectricalPostings.Count != 0 ||
            request.UnifiedVentilationPostings.Count != 0 || request.NativeChpCandidates.Count != 0 ||
            request.NativeBoilerCandidates.Count != 0 || request.NativeHeatPumpCandidates.Count != 0 ||
            request.NativeSharedThermalServicePlansByClimate.Count != 0 || request.NativeUnifiedStorageEvidenceByClimate.Count != 0 ||
            request.NativeUnifiedStorageAtomicBindingsByClimate.Count != 0 || request.NativeUnifiedSharedPlantBindingsByClimate.Count != 0 ||
            request.NativeDistrictEnergyCandidates.Count != 0 || request.DistrictCoolingConversionApproval is not null)
            throw new InvalidOperationException("REF11H: independent comparison settlement cannot inherit competing service, climate, native generation or conversion authority.");
        var reference=request.ComparativeReferencePlant;
        var allowable=request.ComparativeAllowablePlant;
        if(reference is not null && allowable is not null && (ReferenceEquals(reference.Project,allowable.Project) ||
            StringComparer.Ordinal.Equals(reference.SourceId,allowable.SourceId)))
            throw new InvalidOperationException("REF11I: reference and allowable plants need separate input authorities.");
        if(nwgAllowableBenchmark is not null && (!typedAirServices || allowable is not null))
            throw new InvalidOperationException("REF12H11 competing allowable authority.");
        var states=new List<PlannedState>();
        void Add(H5050ScenarioKind kind,bool heatingBasis,Func<EawCalculationRequest> materialize)
        {
            try{states.Add(new(kind,heatingBasis,materialize(),null));}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){states.Add(new(kind,heatingBasis,null,e));}
        }
        var second=H5050MonthlyStateSchedule.Other(request.ClimateBasis);
        Add(H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,second),false,()=>request with {
            ClimateBasis=second,EnableApEquivalentH5050Settlement=false,ComparativeReferencePlant=null,ComparativeAllowablePlant=null});
        void AddPlant(H5050ComparativePlantDefinition? plant,EawReferenceCompatibleState state)
        {
            if(plant is null)return;
            foreach(var basis in H5050MonthlyStateSchedule.Climates())
                Add(H5050MonthlyStateSchedule.Identity(state,basis),false,()=>plant.Materialize(request,basis));
        }
        AddPlant(reference,EawReferenceCompatibleState.ReferenceVentilation);
        if(reference is null && typedAirServices && (request.RltDefinitions.Count==0 && request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural) ||
            request.RltDefinitions.Count==1 && request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Mechanical)))
        {
            foreach(var basis in H5050MonthlyStateSchedule.Climates())
                Add(H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.ReferenceVentilation,basis),false,()=>request with {
                    ClimateBasis=basis,ApNaturalReferenceVentilation=true,EnableApEquivalentH5050Settlement=false,ComparativeReferencePlant=null,ComparativeAllowablePlant=null});
        }
        AddPlant(allowable,EawReferenceCompatibleState.Allowable);
        var coolingLimit=nwgAllowableBenchmark is not null?ResolveCoolingLimit(request):null;
        if(coolingLimit is not null)
        {
            foreach(var basis in H5050MonthlyStateSchedule.Climates())
                Add(H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Allowable,basis),true,()=>PrepareIndependentHeatingSeed(request,basis));
        }
        return new(request,typedAirServices,nwgAllowableBenchmark,coolingLimit,states.AsReadOnly());
    }

    private static NwgAnnualCoolingLimit? ResolveCoolingLimit(EawCalculationRequest request)
    {
        NwgAnnualCoolingLimit? coolingLimit=null;
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        if(request.Project.UseZones.Count==1 && request.Project.UseZones.Single().ResolveUsageProfile(profiles).Id==new UsageProfileId("OFFICE") &&
           request.CoolingDefinitions.Count==0 && !request.Project.UseZones.Single().IsCooled)
            coolingLimit=new(50,0,0,"H5050-1:2025 section 8 Table 3 / Eq.82; annual RK only");
        else if(request.Project.UseZones.Count==1 && request.Project.UseZones.Single().ResolveUsageProfile(profiles).Id==new UsageProfileId("OFFICE") &&
           request.CoolingDefinitions.Count==1 && request.CoolingDefinitions.Single().GeneratorMachines is not {Count:>0})
        {
            var type=request.CoolingDefinitions.Single().SystemKind switch
            {
                H5058CoolingSystemKind.None => (OibReferenceCoolingType?)OibReferenceCoolingType.None,
                H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression => OibReferenceCoolingType.Compression,
                H5058CoolingSystemKind.AbsorptionActivatedSlab => OibReferenceCoolingType.Absorption,
                _=>null
            };
            if(type is {} t)
            {
                var factor=OibRl6_2025Requirements.ReferenceCoolingEnergyRatio(t);
                coolingLimit=new(50,factor,50*1.33*factor,"H5050-1:2025 section 8 Table 3 / Eq.82; annual RK only");
            }
        }
        return coolingLimit;
    }

    private static EawCalculationRequest PrepareIndependentHeatingSeed(EawCalculationRequest request,ClimateBasis basis)
    {
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var zone=request.Project.UseZones.Single();
        var profile=zone.ResolveUsageProfile(profiles);
        var natural=request.Project.VentilationDefinitions.Single() with {
            Mode=VentilationMode.Natural,HygienicAirChangeRatePerHour=profile.HygienicAirChangePerHour,
            MechanicalAirFlowCubicMetresPerHour=null,MechanicalVentilatedVolumeFraction=0,
            HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null,HeatRecoveryDuctCorrectionFactor=1,
            GroundHeatExchangerEfficiencyHeating=0,GroundHeatExchangerEfficiencyCooling=0,
            NightVentilationAvailable=false,SummerBypassAvailable=false};
        var independentProject=request.Project with {VentilationDefinitions=new[]{natural},
            UseZones=new[]{zone with {IsCooled=false}},ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        var seed=request with {Project=independentProject,ClimateBasis=ClimateBasis.Reference,
            PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(independentProject,null,null),
            RltDefinitions=Array.Empty<H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>(),
            ApNaturalReferenceVentilation=false,EnableApEquivalentH5050Settlement=false,
            ComparativeReferencePlant=null,ComparativeAllowablePlant=null};
        return seed with {ClimateBasis=basis};
    }

    // Settlement consumes exact prepared state records. It no longer controls a building
    // solver callback or starts an alternate six-state calculation.
    internal static Receipt Complete(PreparedInputs prepared,EawOrchestrationResult first,
        IReadOnlyList<PreparedRun> runs,CancellationToken token)
    {
        var request=prepared.Original;
        var typedAirServices=prepared.TypedAirServices;
        var nwgAllowableBenchmark=prepared.Benchmark;
        if(runs.Count!=prepared.States.Count || runs.Where((x,i)=>!ReferenceEquals(x.Plan,prepared.States[i])).Any())
            throw new InvalidOperationException("REF16A HF3: air-service state plan identity mismatch.");
        (EawCalculationRequest Input,EawOrchestrationResult Run) Get(H5050ScenarioKind kind,bool heatingBasis=false)
        {
            token.ThrowIfCancellationRequested();
            var evaluated=runs.Single(x=>x.Plan.Kind==kind&&x.Plan.HeatingBasis==heatingBasis);
            if(evaluated.Failure is {} failed)throw new InvalidOperationException(failed.Message,failed);
            if(evaluated.Plan.Failure is {} rejected)throw new InvalidOperationException(rejected.Message,rejected);
            if(evaluated.Plan.Input is not {} input || evaluated.Run is not {} run || run.Request.ClimateBasis!=input.ClimateBasis || !ReferenceEquals(run.PreparedComparativeAirSourceInput,input))
                throw new InvalidOperationException("REF16A HF3: missing or mismatched air-service state.");
            return (input,run);
        }
        token.ThrowIfCancellationRequested();
        var secondBasis=H5050MonthlyStateSchedule.Other(request.ClimateBasis);
        var other=Get(H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,secondBasis)).Run;
        var batch=new H5050MonthlyStateSchedule.Batch();
        State Own(H5050ScenarioKind kind,Func<State> executeState)=>batch.Evaluate(kind,token,executeState,r=>r.Scenario);
        H5050ScenarioKind Actual(ClimateBasis basis)=>H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.Actual,basis);
        var byState=new[]{Own(Actual(request.ClimateBasis),()=>Settle(request,first)),Own(Actual(secondBasis),()=>Settle(request with {ClimateBasis=secondBasis},other))}.ToDictionary(x=>x.Scenario);
        var reference=request.ComparativeReferencePlant;
        var allowable=request.ComparativeAllowablePlant;
        if(reference is not null && allowable is not null && (ReferenceEquals(reference.Project,allowable.Project) ||
            StringComparer.Ordinal.Equals(reference.SourceId,allowable.SourceId)))
            throw new InvalidOperationException("REF11I: reference and allowable plants need separate input authorities.");
        void ExecutePlant(H5050ComparativePlantDefinition? plant,bool isAllowable)
        {
            if(plant is null)return;
            foreach(var basis in H5050MonthlyStateSchedule.Climates())
            {
                token.ThrowIfCancellationRequested();
                var kind=H5050MonthlyStateSchedule.Identity(isAllowable?EawReferenceCompatibleState.Allowable:EawReferenceCompatibleState.ReferenceVentilation,basis);
                try
                {
                    byState.Add(kind,Own(kind,()=>
                    {
                        var (independent,result)=Get(kind);
                        return Settle(independent,result,kind) with {IndependentPlantSource=plant.SourceId};
                    }));
                }
                catch(ArgumentException e){byState.Add(kind,new State(kind,"REFERENCE_PLANT_HOLD",null,null,null,null,null,null,null,new[]{e.Message},Array.Empty<string>()));}
                catch(InvalidOperationException e){byState.Add(kind,new State(kind,"REFERENCE_PLANT_HOLD",null,null,null,null,null,null,null,new[]{e.Message},Array.Empty<string>()));}
            }
        }
        ExecutePlant(reference,false);
        // H5050 Ref changes thermal ventilation, not the installed cooling/heating plant.
        // For natural ventilation no mechanical process-air volume or fan ownership changes.
        // Explicit independently authored comparison plants retain priority.
        if(reference is null && typedAirServices && (request.RltDefinitions.Count==0 && request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural) ||
            request.RltDefinitions.Count==1 && request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Mechanical)))
        {
            foreach(var basis in H5050MonthlyStateSchedule.Climates())
            {
                token.ThrowIfCancellationRequested();
                var kind=H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleState.ReferenceVentilation,basis);
                try
                {
                    byState.Add(kind,Own(kind,()=>
                    {
                    var (independent,result)=Get(kind);
                    var settled=Settle(independent,result,kind) with {IndependentPlantSource=request.RltDefinitions.Count==0?"H5050 Eq.9 thermal reference; installed natural ventilation cooling/heating equipment":"H5050 Eq.9 thermal reference; separately resolved installed mechanical process equipment"};
                    if(request.RltDefinitions.Count!=0 && result.ApEquivalentRltCoolingComparison?.Rlt?.Zones.SingleOrDefault() is {} process && result.Ventilation is {} thermal)
                    {
                        var physical=result.EffectiveProject;
                        var expected=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(physical,physical.UseZones.Single());
                        var boundary=new MechanicalReferenceBoundary(thermal.Zones.Single().EffectiveAirVolumeCubicMetres,process.EffectiveAirVolumeCubicMetres,expected,thermal.Trace.Entries.Any(e=>e.StepId=="H5050_EQ9_REFERENCE_VENTILATION"));
                        if(!boundary.Eq9TracePresent || !double.IsFinite(expected)||expected<=0||Math.Abs(boundary.InstalledProcessVolumeM3-expected)>1e-8)
                            throw new InvalidOperationException("REF12H10 independent reference/process volume boundary mismatch");
                        settled=settled with {MechanicalReference=boundary};
                    }
                    else if(request.RltDefinitions.Count!=0 && (settled.ComparativeLedgerIndicators is not null || settled.SettledEquipmentIndicators is not null))
                        throw new InvalidOperationException("REF12H10 mechanical reference proof missing");
                    return settled;
                    }));
                }
                catch(ArgumentException e){byState.Add(kind,new State(kind,"REFERENCE_PLANT_HOLD",null,null,null,null,null,null,null,new[]{e.Message},Array.Empty<string>()));}
                catch(InvalidOperationException e){byState.Add(kind,new State(kind,"REFERENCE_PLANT_HOLD",null,null,null,null,null,null,null,new[]{e.Message},Array.Empty<string>()));}
            }
        }
        ExecutePlant(allowable,true);
        var states=Enum.GetValues<H5050ScenarioKind>().Select(kind=>byState.TryGetValue(kind,out var s)?s:
            new State(kind,"REFERENCE_PLANT_HOLD",null,null,null,null,null,null,null,
                new[]{"Independent reference ventilation, reference/allowable transmission and technical plant materialization required. Installed-state quantities cannot be reused."},Array.Empty<string>())).ToArray();
        NwgAllowableHeatingReceipt? nwg=null; NwgUnifiedAllowableReceipt? unified=null;
        if(nwgAllowableBenchmark is {} benchmark)
        {
            if(!typedAirServices || allowable is not null)throw new InvalidOperationException("REF12H11 competing allowable authority.");
            H5050MaximumReferenceDiagnostic.Receipt? rk=null,sk=null;
            var holds=new List<string>();
            try
            {
                token.ThrowIfCancellationRequested();
                rk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(request.ClimateBasis==ClimateBasis.Reference?first:other,benchmark);
                token.ThrowIfCancellationRequested();
                sk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(request.ClimateBasis==ClimateBasis.Site?first:other,benchmark,rk);
                if(rk.Definition!=sk.Definition || rk.AllowableLt!=sk.AllowableLt || rk.CombinedPowerKw!=sk.CombinedPowerKw ||
                    rk.StatutoryAdmission || sk.StatutoryAdmission || rk.Scenario.IsComplete || sk.Scenario.IsComplete)
                    throw new InvalidOperationException("REF12H11 independent fixed RK plant mismatch.");
            }
            catch(ArgumentException e){holds.Add(e.Message);sk=null;}
            catch(InvalidOperationException e){holds.Add(e.Message);sk=null;}
            holds.Add("Independent Zul RLT/cooling plant and coupled carrier ownership not established; heating/DHW/lighting/operational benchmark only, no whole-building energy posting.");
            // H 5050-1:2025 §8 Table 3 / Eq.82: an annual RK requirement, not a physical
            // carrier flow. Restrict to the explicitly identified single office profile and
            // single typed cooling plant; do not infer a mixed-technology factor or SK profile.
            var coolingLimit=prepared.CoolingLimit;
            nwg=new(benchmark,rk,sk,holds.AsReadOnly()){AnnualReferenceCoolingLimit=coolingLimit};
            // Preserve the H11 receipt. Execute the existing H5056 and H5057 operators
            // on a new allowable thermal state with Eq.9 reference ventilation.
            H5050MaximumReferenceDiagnostic.Receipt? urk=null,usk=null;
            NwgAnnualEq84? annual=null; NwgHeightCorrectedRequirement? heightCorrected=null; NwgIndependentHeatingRequirement? independentHeating=null;
            var unifiedHolds=new List<string>();
            try
            {
                token.ThrowIfCancellationRequested();
                urk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(request.ClimateBasis==ClimateBasis.Reference?first:other,benchmark,airRequest:request);
                token.ThrowIfCancellationRequested();
                usk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(request.ClimateBasis==ClimateBasis.Site?first:other,benchmark,urk,request);
                if(urk.Definition!=usk.Definition || urk.AllowableLt!=usk.AllowableLt || urk.CombinedPowerKw!=usk.CombinedPowerKw || urk.ReferenceLv!=usk.ReferenceLv)
                    throw new InvalidOperationException("REF12H12 fixed RK allowable plant mismatch.");
                foreach(var q in new[]{urk,usk})
                {
                    var state=Own(q.Scenario.Scenario,()=>SettleNwgAllowable(request,q));
                    states[Array.FindIndex(states,x=>x.Scenario==state.Scenario)]=state;
                    if(state.ComparativeLedgerIndicators is null)unifiedHolds.Add($"{state.Scenario}: {string.Join(";",state.Blockers)}");
                }
                if(coolingLimit is {} limit)
                {
                    // Separate the maximum-reference heating equipment from the installed
                    // RLT process comparison. Reuse the already recertified B9/REF7 operator
                    // on a newly calculated natural office ventilation basis (H5050-2 §6.1).
                    // No installed fan, humidification or cooling load is removed from the
                    // physical ledger; this is a different reference installation.
                    var heatingBasisRk=Get(H5050ScenarioKind.AllowableReferenceClimate,true).Run;
                    var heatingBasisSk=Get(H5050ScenarioKind.AllowableSiteClimate,true).Run;
                    var heatingRk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(heatingBasisRk,benchmark);
                    token.ThrowIfCancellationRequested();
                    var heatingSk=H5050MaximumReferenceDiagnostic.CalculateNwgAirBasis(heatingBasisSk,benchmark,heatingRk);
                    if(heatingRk.Definition!=heatingSk.Definition || heatingRk.AllowableLt!=heatingSk.AllowableLt ||
                        heatingRk.CombinedPowerKw!=heatingSk.CombinedPowerKw || heatingRk.NwgAir is not null || heatingSk.NwgAir is not null ||
                        heatingRk.StatutoryAdmission || heatingSk.StatutoryAdmission || heatingRk.Scenario.IsComplete || heatingSk.Scenario.IsComplete ||
                        Math.Abs(heatingRk.AllowableLt-urk.AllowableLt)>1e-8)
                        throw new InvalidOperationException("Independent NWG reference heating plant/envelope authority mismatch.");
                    independentHeating=new(heatingRk,heatingSk);
                    var area=heatingRk.Scenario.GrossFloorAreaSquareMetres;
                    var h=heatingRk.Scenario.HeatingEnergyDemand.AnnualSum/area;
                    // Use Eq.84 lighting factor and profile operational electricity from the independent run.
                    // Annual requirement arithmetic only: no allocation to month, SK or carrier.
                    var l=urk.Scenario.LightingEnergyDemand.AnnualSum/area;
                    var b=urk.Scenario.HouseholdOrOperationalElectricity.AnnualSum/area;
                    annual=new(h,limit.SpecificAnnualLimit,l,b,h+limit.SpecificAnnualLimit+l+b,
                        "H5050-1:2025 section 8 Eq.84 arithmetic; independent NWG B9 maximum-reference heating benchmark; nonstatutory");
                    var authority=urk.AllowableBenchmark!;
                    var f=authority.HeightFactor;
                    heightCorrected=new(f,authority.TargetHwb,h,limit.SpecificAnnualLimit*f,l*f,b*f,h+(limit.SpecificAnnualLimit+l+b)*f);
                }
            }
            catch(ArgumentException e){unifiedHolds.Add(e.Message);}
            catch(InvalidOperationException e){unifiedHolds.Add(e.Message);}
            unified=new(urk,usk,annual,unifiedHolds.AsReadOnly()){HeightCorrectedRequirement=heightCorrected,IndependentReferenceHeating=independentHeating};
        }
        // Keep the building-only reference authority distinct from the office/process equipment load.
        // Explicitly authored reference/allowable plants retain their own authority.
        var thermalStates=new List<H5050BuildingDemandStateResult>(); var thermalHolds=new List<string>();
        if(typedAirServices && reference is null && request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding)
        {
            foreach(var run in new[]{first,other})
            {
                token.ThrowIfCancellationRequested();
                var isRk=run.Request.ClimateBasis==ClimateBasis.Reference;
                void Bind(H5050ScenarioKind kind,double? lt)
                {
                    try { thermalStates.Add(H5050ScenarioMaterializer.EvaluateNwgReferenceDemand(run,kind,lt)); }
                    catch(ArgumentException e){thermalHolds.Add($"{kind}: {e.Message}");}
                    catch(InvalidOperationException e){thermalHolds.Add($"{kind}: {e.Message}");}
                }
                Bind(isRk?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate,null);
                if(allowable is null && unified?.ReferenceClimate is {} design)
                    Bind(isRk?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate,design.AllowableLt);
            }
        }
        // Attach the same independently evaluated building-demand object to the existing
        // H5050 result, without recalculating or altering any carrier vectors.
        foreach(var thermal in thermalStates)
        {
            var ix=Array.FindIndex(states,x=>x.Scenario==thermal.Scenario);
            var state=states[ix];
            if(state.ComparativeLedgerIndicators is {} indicators)
                states[ix]=state with {ComparativeLedgerIndicators=indicators with {BuildingDemandState=thermal}};
        }
        return new Receipt(states){NwgAllowableHeating=nwg,NwgUnifiedAllowable=unified,
            NwgReferenceDemandStates=thermalStates.Count>0?thermalStates.OrderBy(x=>x.Scenario).ToArray():null,
            NwgReferenceDemandHolds=thermalHolds.Count>0?thermalHolds.AsReadOnly():null};
    }

    private static State Settle(EawCalculationRequest request,EawOrchestrationResult run,H5050ScenarioKind? scenario=null)
    {
        var kind=scenario??(request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        var a=run.ApEquivalentRltCoolingComparison;
        var blockers=new List<string>();
        var assumptions=(a?.OpenAssumptions??Array.Empty<string>()).ToList();
        if(a?.State!="COMPARATIVE_ONLY" || run.Climate?.Basis!=request.ClimateBasis || run.Exception is not null || run.MonthlyDemand is null ||
            (request.RltDefinitions.Count>0 && a.Rlt is null) || (request.CoolingDefinitions.Count>0 && a.Cooling is null))
            return new(kind,"EQUIPMENT_HOLD",null,null,null,null,null,null,null,new[]{"Independent climate/equipment result missing or failed."}.Concat(a?.State=="EQUIPMENT_HOLD"?assumptions.TakeLast(1):Array.Empty<string>()).ToArray(),assumptions);
        try
        {
            var physical=run.EffectiveProject with {VentilationDefinitions=request.Project.VentilationDefinitions};
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var postings=new H5050MonthlyServiceSettlement();
            var rows=postings.Rows;
            var heatingFan=MonthlyValues<EnergyKWh>.Zero;
            var coolingFan=MonthlyValues<EnergyKWh>.Zero;
            var humid=MonthlyValues<EnergyKWh>.Zero;
            var heat=MonthlyValues<EnergyKWh>.Zero;
            var correction=MonthlyValues<EnergyKWh>.Zero;
            var qkeb=MonthlyValues<EnergyKWh>.Zero;
            void Add(H5050EnergyUse use,H5050EnergyCarrier carrier,MonthlyValues<EnergyKWh> values,string source)
            {
                postings.Post(use,carrier,values,source);
            }
            var actualNwg = kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate;
            actualNwg = actualNwg && physical.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
                physical.UseZones.Count==1 && request.HeatingDhwDefinitions.Count==1 && H5056ActualReferenceMethod.IsCoupledNwgSecondary(request.HeatingDhwDefinitions.Single());
            var rz=a.Rlt?.Zones.SingleOrDefault();
            if(rz is not null)
            {
                var d=request.RltDefinitions.Single(x=>x.VentilationId==rz.VentilationId);
                heat=rz.UsefulHeatingConditioning; correction=rz.AirHeatingDemandCorrection;
                heatingFan=rz.FanFinalEnergyHeating; coolingFan=rz.FanFinalEnergyCooling;
                Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,heatingFan,"REF11H comparative H5057 heating-period fan; not additionally in H5056");
                // No cooling system: cooling-period fan is still a ventilation service in this NWG comparison.
                if(actualNwg && heatingFan.AnnualSum>0)
                    postings.AnnotateLast(row=>row with {NativeAuxiliaryComponents=H5050NativeAuxiliaryProvenance.SingleAggregate("H5057",physical.UseZones.Single().Id.Value,"HEATING_PERIOD_AIR_TRANSPORT","VENTILATION",heatingFan,"H5057 heating-period fan; H5056 Eq.244")});
                if(a.Cooling is null)
                {
                    Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,coolingFan,"REF11H comparative H5057 cooling-period fan without H5058");
                    if(actualNwg && !physical.UseZones.Single().IsCooled && request.CoolingDefinitions.Count==0 && coolingFan.AnnualSum>0)
                        postings.AnnotateLast(row=>row with {UncooledNwgFanOutsideCertificateScope=true,
                            NativeAuxiliaryComponents=H5050NativeAuxiliaryProvenance.SingleAggregate("H5057",physical.UseZones.Single().Id.Value,"UNCOOLED_NWG_COOLING_AIR_TRANSPORT","VENTILATION",coolingFan,"H5057 physical fan; H5050 Eq.83 comparison, no installed cooling service")});
                }
                // AP KVS evaporative pump uses the ordinary full-flow usage calendar,
                // not the heating-only coil operating vector (zero in cooling months).
                // Scope limited to independently authored Actual NWG full-process KVS.
                double? fullProcessFlow=null;
                if(actualNwg && d.SystemKind==H5057SystemKind.ConstantVolumeProcess &&
                    d.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling &&
                    d.HumidifierKind==H5057HumidifierKind.Evaporative && d.Humidifier is {SourceInputsClosed:true})
                {
                    var ventilation=physical.VentilationDefinitions.Single(x=>x.Id==d.VentilationId);
                    fullProcessFlow=d.MaximumVolumeFlowCubicMetresPerHour??ventilation.MechanicalAirFlowCubicMetresPerHour;
                    if(fullProcessFlow is not double flow || !double.IsFinite(flow) || flow<=0)
                        throw new InvalidOperationException("REF12H34: evaporative full-process flow not physically resolved.");
                    assumptions.Add("REF12H34 AP KVS evaporative pump uses full ordinary usage calendar; H5056 Eq.258/260 and Table 61 unchanged; Actual comparative only.");
                }
                humid=CalculateHumidification(rz,d,Add,blockers,fullProcessFlow);
                if((heat.ToArray().Any(x=>Math.Abs(x)>1e-10)||correction.ToArray().Any(x=>Math.Abs(x)>1e-10)) && d.AirHeating is not {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true})
                    blockers.Add("H5056 air-heating useful input and Eq.104 correction retained; explicit indirect physical topology not available. No invented heater topology.");
                else if(heat.AnnualSum>0) assumptions.Add("H5056 indirect heating uses retained comparative characteristic heat; independent site-heating transfer not yet validated.");
            }
            // B8110 Part 2 distinguishes building-only Qh from QRH including recoverable DHW losses.
            // Reuse the existing building-only monthly operator on the SAME independent climate,
            // geometry and ventilation state. Keep the recovered-gain equipment state unchanged.
            H5050BuildingDemandStateResult? certificate=null;
            IReadOnlyList<H5050BuildingOnlyHeatingMonth>? certificateHeating=null;
            if((kind is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate) &&
                request.HeatingDhwDefinitions.Count==1 && H5056ActualReferenceMethod.IsCoupledNwgSecondary(request.HeatingDhwDefinitions.Single()) &&
                run.H5056DhwPreBalance is {Zones.Count:1} certPre && run.MonthlyDemand.Zones.Count==1 &&
                run.Transmission is not null && run.Ventilation is not null)
            {
                var demand=run.MonthlyDemand.Zones.Single(); var certificatePre=certPre.Zones.Single();
                if(demand.ZoneId!=certificatePre.ZoneId || run.MonthlyDemand.ClimateBasis!=request.ClimateBasis)
                    throw new InvalidOperationException("REF12H22 certificate thermal state identity mismatch.");
                var area=physical.Building.ConditionedGrossFloorAreaSquareMetres;
                var coolingDemand=physical.UseZones.Single().IsCooled?run.MonthlyDemand.CoolingDemand:a.CertificateCoolingPotential;
                if(area>0 && coolingDemand is not null)
                {
                    certificateHeating=Array.AsReadOnly(Enumerable.Range(0,12).Select(m=>H5050BuildingOnlyHeatingMonth.Calculate(m+1,
                        demand.HeatTransferHeating[m],demand.HeatGainsHeating[m]-certificatePre.RecoverableDhwLossesKilowattHours[m],demand.NumericalParameterHeating[m])).ToArray());
                    var heatingDemand=new MonthlyValues<EnergyKWh>(certificateHeating.Select(m=>m.UsefulHeatingKwh));
                    certificate=new H5050BuildingDemandStateResult(kind,heatingDemand,coolingDemand,heatingDemand.AnnualSum/area,
                        heatingDemand.AnnualSum/area,coolingDemand.AnnualSum/area,null,
                        run.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,run.Ventilation.TotalConductanceHeating[0],null,1,1,false,false,null,
                        "REF12H22 building-only HWB excludes recoverable DHW; KB thermal potential does not authorize an installed cooling service; comparative only.");
                }
            }
            H5056HeatingDhwResult? h5056=null;
            H5056AnnexBAbsorptionFeedbackResult? annexBFeedback=null;
            var cooling=a.Cooling;
            H5058CoolingAllocationReceipt? coolingAllocation=null;
            var heatDefinitions=request.HeatingDhwDefinitions;
            // No H5056 output from a partial fixture with unspecified physical air-heating ownership.
            if(heatDefinitions.Count==1 && run.H5056DhwPreBalance is {Zones.Count:1} pre &&
                !blockers.Any(x=>x.StartsWith("H5056 air-heating",StringComparison.Ordinal)))
            {
                try
                {
                    var periods=run.PreparedComparativeAirHeatingPeriods??throw new InvalidOperationException("REF16A HF3: common air heating-period preparation missing.");
                    var useSecondary = physical.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
                        H5056ActualReferenceMethod.IsCoupledNwgSecondary(heatDefinitions.Single());
                    // REF7 full-active-month compatibility was qualified for the storage-free
                    // office secondary exchanger without process-air heating. Do not extend
                    // that calendar replacement to a central indirect process-air heating service.
                    // Retain the already calculated H5056 source calendar for those actual
                    // states; REF12H33 derives a separate full-active-month AP balance
                    // fraction from its heating days, without replacing the source calendar.
                    var processAirHeating = heat.AnnualSum>1e-12 && request.RltDefinitions.Any(d=>
                        (d.SystemKind is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess) &&
                        d.AirHeating is {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,SourceInputsClosed:true});
                    if (actualNwg && useSecondary)
                    {
                        if (processAirHeating)
                        {
                            if(!periods.ExecutableHeatingPeriodClosed)
                                throw new InvalidOperationException("REF12H31: indirect process-air heating requires independently resolved H5056 heating period.");
                        }
                        else periods=new H5056ActualReferenceMethod("REF12H24 coupled NWG Actual service calendar").ApplyPeriod(periods,heatDefinitions.Single());
                    }
                    var context=useSecondary ? H5056ActualReferenceMethod.ResolveCoupledNwgSecondary(heatDefinitions.Single()) :
                        (H5056ExecutionContext.Production with {ValidationOnlyContext=true,SourceNote="REF11H non-certifying AP thermal/equipment handoff",ApEquivalentAirHeatingComparison=true}).Validate();
                    // H5057 AP comparison retains the Table 5 characteristic energy, even for RK.
                    // Convert only the H5056 heating handoff, once, on the independently executed climate.
                    // Eq.104, fans, cooling and the original H5057 receipt retain their own boundaries.
                    var heatingRlt=a.Rlt;
                    if (actualNwg && useSecondary && processAirHeating)
                    {
                        if (heatingRlt is null || rz is null || heatingRlt.ExecutionProfileId!="REF11F-AP-COMPARISON-NONPOSTING")
                            throw new InvalidOperationException("REF12H32: expected unconverted AP characteristic heating receipt.");
                        var indoor=physical.UseZones.Single().ResolveUsageProfile(profiles).HeatingSetpointCelsius;
                        var converted=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>
                        {
                            if (heat[m]==0) return 0d;
                            var c=H5057EquationKernel.SiteCharacteristicCandidate(m,indoor,
                                run.Climate.MonthlyOutdoorTemperatureCelsius[m],DateTime.DaysInMonth(2025,m+1),heat[m],0,0);
                            return c.SiteHeatingEnergy ?? throw new InvalidOperationException("REF12H32: active heating characteristic outside supported degree-hour domain.");
                        }));
                        context=(context with {ApProcessAirRecoveryCalendarComparison=true}).Validate();
                        heatingRlt=heatingRlt with {Zones=new[]{rz with {UsefulHeatingConditioning=converted,
                            CoverageNote=rz.CoverageNote+" REF12H32 climate-converted H5056-only heating handoff."}}};
                        assumptions.Remove("H5056 indirect heating uses retained comparative characteristic heat; independent site-heating transfer not yet validated.");
                        assumptions.Add("REF12H32: H5056 heating handoff uses independently climate-converted H5057 Table 5 characteristic; Eq.104 unchanged; comparative only.");
                    }
                    H5056HeatingDhwResult RunHeating(IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>>? additional=null) => new H5056HeatingDhwCalculator().CompleteSystemCalculation(
                        physical,heatDefinitions,pre,run.MonthlyDemand,run.Climate,profiles,periods,run.Transmission,run.Ventilation,
                        executionContext:context,rlt:heatingRlt,rltDefinitions:request.RltDefinitions,annexBAdditionalGenerationHeat:additional);
                    var baseline=RunHeating();
                    if(baseline.Zones.Count!=1 || baseline.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error) || baseline.Zones.Single().FinalBalance is null)
                        throw new InvalidOperationException("H5056 comparative physical system blocked: "+string.Join("; ",baseline.Diagnostics.Where(x=>x.Severity==DiagnosticSeverity.Error).Select(x=>x.Message)));
                    // For a shared absorption machine, use only the baseline H5056 ledger and
                    // attribute the second-pass increment to cooling. Never post second-pass fuel too.
                    if(cooling is not null && request.CoolingDefinitions.Any(d=>d.AnnexBSharedHeatGeneratorId is not null))
                    {
                        var cd=request.CoolingDefinitions.Single();var hd=heatDefinitions.Single();
                        if(hd.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator} ||
                            !StringComparer.Ordinal.Equals(cd.AnnexBSharedHeatGeneratorId,hd.DhwTopology.GeneratorPhysicalId))
                            throw new InvalidOperationException("H5056 Annex B shared heat generator identity does not match the physical heating owner.");
                        var extra=H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(cooling);
                        if(extra.Count>0)
                        {
                            var rerun=RunHeating(extra);
                            if(rerun.Zones.Count!=1 || rerun.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
                                throw new InvalidOperationException("H5056 Annex B comparative second pass failed.");
                            var annexB=H5056AnnexBAbsorptionFeedbackCalculator.Apply(baseline,rerun,cooling);
                            if(annexB.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)) throw new InvalidOperationException("H5056 Annex B comparative incremental loss did not close.");
                            cooling=annexB.Cooling;annexBFeedback=annexB.Feedback;
                        }
                    }
                    h5056=baseline;
                }
                catch(ArgumentException e){blockers.Add(e.Message);}
                catch(InvalidOperationException e){blockers.Add(e.Message);}
            }
            if(cooling is {} c)
            {
                if(c.Zones.Count!=1 || c.Zones.Single().Eq61To64 is not {} final || c.ResidentialFanOnly.Count!=0)
                    throw new InvalidOperationException("REF11H requires explicit NWG cooling component ledger, never aggregate fallback.");
                qkeb=c.TotalFinalEnergy;
                if(Enumerable.Range(0,12).Any(m=>Math.Abs(final.MonthlyAirTransportCoolingElectricity[m]-coolingFan[m])>1e-8))
                    throw new InvalidOperationException("REF11H cooling fan ownership mismatch H5057/H5058.");
                var transferred=new H5058CoolingCalculator().ToH5050Transfer(c);
                var carrierRows=transferred.CarrierResolvedFlows??Array.Empty<H5050MonthlyEnergyFlow>();
                if(Enumerable.Range(0,12).Any(m=>Math.Abs(carrierRows.Sum(x=>x.EnergyKilowattHours[m])-qkeb[m])>1e-8))
                    throw new InvalidOperationException("REF11H H5058 carrier settlement does not equal QKEB.");
                postings.PostRange(carrierRows.Select(x=>x with {SourceId="REF11H comparative: "+x.SourceId}));
                if(request.CoolingDefinitions.Any(d=>d.AnnexBSharedHeatGeneratorId is not null) && annexBFeedback is null)
                    blockers.Add("Shared absorption heat generation must be settled once with H5056 Annex B; standalone cooling rows are not building imports.");
                coolingAllocation=H5058CoolingAllocationReceipt.Create(c.Zones.Single());
                if(coolingAllocation.UnallocatedKilowattHours>1e-8)
                    blockers.Add("H5058 unallocated useful cooling remains visible; no complete cooling coverage claim.");
            }
            // Deliberately pass carrier rows only: generic CoolingFinalEnergy fallback would double-count fan-only months.
            var external=new H5050ExternalSystemEnergy(CarrierResolvedFlows:rows,
                HouseholdOrOperationalElectricity:new H5050OperationalElectricityCalculator().Calculate(physical,profiles));
            var diagnostics=new List<Diagnostic>();
            var weights=physical.UseZones.Single().ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray();
            var ledger=H5050MonthlyServiceSettlement.FromNative(physical,h5056,run.H5059Lighting,external,weights,diagnostics);
            if(h5056 is not null && diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            {
                blockers.Add("H5056 carrier ledger rejected: "+string.Join("; ",diagnostics.Select(x=>x.Message)));
                h5056=null;diagnostics.Clear();
                ledger=H5050MonthlyServiceSettlement.FromNative(physical,null,run.H5059Lighting,external,weights,diagnostics);
            }
            if(diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)) throw new InvalidOperationException(string.Join("; ",diagnostics.Select(x=>x.Message)));
            if(Enumerable.Range(0,12).Any(m=>Math.Abs(ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Sum(x=>x.EnergyKilowattHours[m])-heatingFan[m]-coolingFan[m])>1e-8))
                throw new InvalidOperationException("REF11H final fan ledger does not close.");
            if(h5056 is null) blockers.Add("H5056 heating/DHW generation is not settled in this service ledger.");
            // REF11J: reuse the national conversion kernel on the independently posted ledger.
            // Missing heating/cooling coverage remains explicit; no result can become statutory.
            IReadOnlyList<H5050DistrictHeatingServiceReport.Row>? serviceReport=null;
            H5050ScenarioResult? indicators=null;
            string? indicatorHold=null;
            H5050ScenarioResult? settledEquipment=null;
            var rltOnlyUncovered= h5056 is not null && blockers.Count==1 &&
                blockers[0]=="H5058 unallocated useful cooling remains visible; no complete cooling coverage claim." &&
                request.CoolingDefinitions.Count==1 && request.CoolingDefinitions[0].CoolingTopology==H5058CoolingTopology.RltOnly &&
                coolingAllocation is {UnallocatedKilowattHours:>1e-8};
            if(h5056 is null || blockers.Count!=0)
                indicatorHold="Missing service closure: "+string.Join("; ",blockers);
            if(h5056 is not null && (blockers.Count==0 || rltOnlyUncovered))
            {
                try
                {
                    // Eq.244: heating-period ventilation belongs to HEB, while the
                    // physical carrier row remains exclusively owned by Ventilation.
                    // The heating calculator above has not posted that fan separately.
                    var heb=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>h5056.Zones.Sum(z=>z.HeatingEnergyDemandKilowattHours[m])+heatingFan[m]));
                    MonthlyValues<EnergyKWh> SumUse(params H5050EnergyUse[] uses) => new(Enumerable.Range(0,12).Select(m=>ledger.Flows.Where(f=>!f.IsExport && uses.Contains(f.Use)).Sum(f=>f.EnergyKilowattHours[m])));
                    var input=new H5050ScenarioInput(kind,ledger,heb,qkeb,SumUse(H5050EnergyUse.Lighting),
                        SumUse(H5050EnergyUse.HouseholdElectricity,H5050EnergyUse.OperationalElectricity),
                        physical.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres),false,
                        rltOnlyUncovered?"RLT equipment energy only; unallocated cooling retained; no full-demand coverage or statutory admission.":"REF11J comparative ledger conversion only; annual catalog factors; no statutory limit, no fGEE.",certificate);
                    var converted=H5050MonthlyServiceSettlement.Calculate(input) with {
                        SystemFlowMetrics=H5050ScenarioMaterializer.BuildSystemFlowMetrics(run.MonthlyDemand,h5056,cooling)};
                    if(converted.IsComplete)throw new InvalidOperationException("Comparative indicator admission leak.");
                    if(actualNwg && certificate is not null)
                    {
                        serviceReport=H5050DistrictHeatingServiceReport.BuildNwgComparison(ledger);
                        for(int m=0;m<12;m++)
                        {
                            var scoped=serviceReport.Where(r=>r.Name!="technical_only_cooling_period_fan").ToArray();
                            var eeb=scoped.Where(r=>r.Name!="humidification").Sum(r=>r.Energy[m]);
                            if(Math.Abs(eeb-converted.FinalEnergyDemand[m])>1e-7*Math.Max(1,eeb) ||
                                Math.Abs(scoped.Sum(r=>r.Converted.PrimaryTotal[m])-converted.PrimaryEnergyDemand[m])>1e-7*Math.Max(1,converted.PrimaryEnergyDemand[m]))
                                throw new InvalidOperationException("NWG service projection/certificate settlement mismatch.");
                        }
                    }
                    if(rltOnlyUncovered)settledEquipment=converted;else indicators=converted;
                }
                catch(ArgumentException e){indicatorHold=e.Message;indicators=null;}
                catch(InvalidOperationException e){indicatorHold=e.Message;indicators=null;}
            }
            blockers.Add("Comparative state only; no whole-building statutory EEB, PEB, CO2 or fGEE.");
            return new State(kind,"PARTIAL_SERVICE_LEDGER",ledger,heat,correction,qkeb,heatingFan,coolingFan,humid,blockers,assumptions){ComparativeHeating=h5056,ComparativeAbsorptionFeedback=annexBFeedback,CoolingAllocation=coolingAllocation,CertificateThermalState=certificate,CertificateHeatingBoundary=certificateHeating,ActualServiceReport=serviceReport,UsefulHeatingDemand=run.MonthlyDemand.HeatingDemand,UsefulCoolingDemand=run.MonthlyDemand.CoolingDemand,ComparativeLedgerIndicators=indicators,SettledEquipmentIndicators=settledEquipment,IndicatorHold=indicatorHold};
        }
        catch(ArgumentException e){blockers.Add(e.Message);}
        catch(InvalidOperationException e){blockers.Add(e.Message);}
        return new(kind,"SETTLEMENT_HOLD",null,null,null,null,null,null,null,blockers,assumptions);
    }

    private static MonthlyValues<EnergyKWh> CalculateHumidification(H5057ZoneResult rz,H5057RltDefinition d,
        Action<H5050EnergyUse,H5050EnergyCarrier,MonthlyValues<EnergyKWh>,string> Add,List<string> blockers,double? fullProcessFlow=null)
    {
        var humid=MonthlyValues<EnergyKWh>.Zero;
        var h=d.Humidifier??H5057HumidifierDefinition.None;
        h.Validate();
        if(h.Kind!=H5057HumidifierKind.None && !h.SourceInputsClosed)
            blockers.Add("Humidifier physical technology source open; no final energy posted.");
        else if(h.Kind==H5057HumidifierKind.Steam)
        {
            var row=H5056HumidificationCatalog.ResolveTable62(h.SteamTechnology!.Value);
            humid=new(Enumerable.Range(0,12).Select(m=>H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(rz.UsefulHumidification[m],row.EndEnergyFactor)));
            H5050EnergyCarrier? carrier=row.Carrier switch {
                H5056HumidificationFinalEnergyCarrier.Electricity=>H5050EnergyCarrier.Electricity,
                H5056HumidificationFinalEnergyCarrier.GaseousFossil=>H5050EnergyCarrier.GaseousFossil,
                H5056HumidificationFinalEnergyCarrier.LiquidFossil=>H5050EnergyCarrier.LiquidFossil,_=>null};
            if(carrier is {} k) Add(H5050EnergyUse.Humidification,k,humid,"REF11H comparative Eq.259 / "+row.Source);
            else if(humid.AnnualSum>0) blockers.Add("District steam has no authoritative H5050 carrier mapping; retained unposted.");
        }
        else if(h.Kind==H5057HumidifierKind.Evaporative)
        {
            if(rz.EffectiveAirVolumeCubicMetres<=0 || rz.HeatingOperatingVolumeFlowCubicMetresPerHour.Count!=12 || rz.DailyRltRuntimeHours.Count!=12 || rz.MonthlyUsageDays.Count!=12)
                throw new InvalidOperationException("REF11H Eq.258 requires monthly flow and runtime and positive effective volume.");
            var row=H5056HumidificationCatalog.ResolveTable61(h.EvaporativeType!.Value,h.EvaporativeControl!.Value,h.HumiditySetpointGramsPerKilogram!.Value);
            humid=new(Enumerable.Range(0,12).Select(m=>H5056NormativeEquationKernel.Eq258EvaporativeHumidifierPumpEnergy(rz.EffectiveAirVolumeCubicMetres,(fullProcessFlow??rz.HeatingOperatingVolumeFlowCubicMetresPerHour[m])/rz.EffectiveAirVolumeCubicMetres,row.ElectricalSpecificPowerWattsPerCubicMetrePerHour,rz.DailyRltRuntimeHours[m],rz.MonthlyUsageDays[m],row.HumidificationFactor)));
            Add(H5050EnergyUse.Humidification,H5050EnergyCarrier.Electricity,humid,"REF11H comparative Eq.258/260 / "+row.Source);
        }
        return humid;
    }

    private static State SettleNwgAllowable(EawCalculationRequest request,H5050MaximumReferenceDiagnostic.Receipt q)
    {
        var kind=q.Scenario.Scenario; var evidence=q.NwgAir??throw new InvalidOperationException("REF12H12 missing independently calculated air evidence.");
        var postings=new H5050MonthlyServiceSettlement(q.CarrierLedger.Flows); var rows=postings.Rows; var blockers=new List<string>(); var zero=MonthlyValues<EnergyKWh>.Zero;
        var hfan=zero;var cfan=zero;var humid=zero;var heat=zero;var corr=zero;var keb=zero;
        if(rows.Any(f=>f.IsExport || f.Use is H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling or H5050EnergyUse.Humidification))
            throw new InvalidOperationException("REF12H12 competing air carrier owner.");
        void Add(H5050EnergyUse use,H5050EnergyCarrier carrier,MonthlyValues<EnergyKWh> values,string source)
        {
            postings.Post(use,carrier,values,source);
        }
        if(evidence.Rlt?.Zones.SingleOrDefault() is {} rz)
        {
            hfan=rz.FanFinalEnergyHeating;cfan=rz.FanFinalEnergyCooling;heat=rz.UsefulHeatingConditioning;corr=rz.AirHeatingDemandCorrection;
            Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,hfan,"REF12H12 Zul heating-period fan; H5056 Eq.244 owner");
            if(request.CoolingDefinitions.Count==0)Add(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,cfan,"REF12H12 Zul non-heating-period ventilation, no cooling plant");
            humid=CalculateHumidification(rz,request.RltDefinitions.Single(),Add,blockers);
        }
        H5058CoolingAllocationReceipt? allocation=null;
        if(request.CoolingDefinitions.Count>0)
        {
            if(evidence.Cooling is not {} cooling)blockers.Add(evidence.CoolingHold??"Independent cooling ledger absent.");
            else
            {
                if(cooling.Zones.Single().Eq61To64 is not {} final || cooling.ResidentialFanOnly.Count!=0 ||
                    Enumerable.Range(0,12).Any(m=>Math.Abs(final.MonthlyAirTransportCoolingElectricity[m]-cfan[m])>1e-8))
                    throw new InvalidOperationException("REF12H12 exclusive cooling fan ownership mismatch.");
                keb=cooling.TotalFinalEnergy;
                var carrierRows=new H5058CoolingCalculator().ToH5050Transfer(cooling).CarrierResolvedFlows??Array.Empty<H5050MonthlyEnergyFlow>();
                if(Enumerable.Range(0,12).Any(m=>Math.Abs(carrierRows.Sum(f=>f.EnergyKilowattHours[m])-keb[m])>1e-8))
                    throw new InvalidOperationException("REF12H12 cooling carrier mismatch.");
                postings.PostRange(carrierRows.Select(f=>f with {SourceId="REF12H12 Zul physical comparison: "+f.SourceId}));
                allocation=H5058CoolingAllocationReceipt.Create(cooling.Zones.Single());
                if(allocation.UnallocatedKilowattHours>1e-8)blockers.Add("Independent Zul cooling has unallocated useful demand.");
            }
        }
        var ledger=postings.Freeze(q.CarrierLedger);
        var rltOnlyUncovered=blockers.Count==1 && blockers[0]=="Independent Zul cooling has unallocated useful demand." &&
            request.CoolingDefinitions.Count==1 && request.CoolingDefinitions[0].CoolingTopology==H5058CoolingTopology.RltOnly &&
            allocation is {UnallocatedKilowattHours:>1e-8};
        if((blockers.Count==0 || rltOnlyUncovered) && Enumerable.Range(0,12).Any(m=>Math.Abs(rows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[m])-hfan[m]-cfan[m])>1e-8))
            throw new InvalidOperationException("REF12H12 ventilation carrier mismatch.");
        var heb=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>q.Scenario.HeatingEnergyDemand[m]+hfan[m]));
        H5050ScenarioResult? indicators=null,settledEquipment=null;
        if(blockers.Count==0 || rltOnlyUncovered)
        {
            var converted=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(kind,ledger,heb,keb,q.Scenario.LightingEnergyDemand,q.Scenario.HouseholdOrOperationalElectricity,
                q.Scenario.GrossFloorAreaSquareMetres,false,rltOnlyUncovered?"REF12H13 settled RLT equipment only; unallocated cooling retained; not whole-building EEB or statutory admission.":"REF12H12 independent physical allowable comparator; B9 benchmark, typed installed process equipment and declared cooling capacity; not Eq.84 or statutory admission."));
            converted=converted with {SystemFlowMetrics=H5050ScenarioMaterializer.BuildSystemFlowMetrics(q.Demand,q.Heating,evidence.Cooling)};
            if(converted.IsComplete)throw new InvalidOperationException("REF12H13 comparative admission leak.");
            if(rltOnlyUncovered)settledEquipment=converted;else indicators=converted;
        }
        blockers.Add("Physical comparison only, explicit B9 benchmark; Eq.84 separately annual; no statutory admission.");
        return new State(kind,"NWG_ALLOWABLE_PHYSICAL_COMPARISON",ledger,heat,corr,keb,hfan,cfan,humid,blockers.AsReadOnly(),evidence.Assumptions)
        {ComparativeHeating=q.Heating,ComparativeLedgerIndicators=indicators,SettledEquipmentIndicators=settledEquipment,CoolingAllocation=allocation,UsefulHeatingDemand=q.Demand.HeatingDemand,UsefulCoolingDemand=q.Demand.CoolingDemand,
         IndependentPlantSource="REF12H12 independently sized RK heating plant, fixed in SK; H5050 reference ventilation, declared process and cooling equipment"};
    }
}
