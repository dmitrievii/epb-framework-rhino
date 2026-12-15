using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Central Rhino-independent OIB-Richtlinie 6:2025 calculation orchestrator.
/// Stage 3 executes ÖNORM H 5059-1 lighting and the ÖNORM H 5056-1 DHW pre-balance before the
/// B 8110 building-demand sequence, then hands useful space-heating demand back to H 5056.
/// Future H 505x modules plug into the same class and exchange typed data internally; no transport
/// or pre/postprocessor components are required on the GH canvas.
/// </summary>
public sealed partial class At2025EawCalculationOrchestrator
{
    internal static EawCalculationRequest PhysicalHeatPumpBuildingBasis(EawCalculationRequest request)
    {
        var d=request.HeatingDhwDefinitions.Single();
        if(!H5056ActualReferenceMethod.IsPhysicalHeatPump(d))throw new InvalidOperationException("REF7L requires explicitly authored installed HP");
        return request with {ReferenceComparisonMethod=null,ActualReferenceMethod=null,HeatingDhwDefinitions=new[]{new H5056HeatingDhwDefinition(d.ZoneId,H5056HeatingDhwPreset.EfhGroundwaterHeatPump,"REF7L reference building basis only")}};
    }

    public EawOrchestrationResult Calculate(
        EawCalculationRequest request,
        CancellationToken cancellationToken = default,
        IProgress<EawCalculationProgress>? progress = null)
        => ExecuteMonthlyTransaction(new MonthlyPlan<EawOrchestrationResult>(p=>PrepareMonthlyCalculation(request,cancellationToken,progress,true,p)),cancellationToken);

    /// <summary>Internal-stage/downstream monthly basis only. Suppresses automatic physical
    /// installed-plant migration, not explicit source-owned requests or any safety gate.
    /// Reference-plant sizing must use this basis rather than recurse into its own six-state result.</summary>
    public EawOrchestrationResult CalculateMonthlyBasis(EawCalculationRequest request,
        CancellationToken cancellationToken=default,IProgress<EawCalculationProgress>? progress=null)
        => ExecuteMonthlyTransaction(new MonthlyPlan<EawOrchestrationResult>(p=>PrepareMonthlyCalculation(request,cancellationToken,progress,false,p)),cancellationToken);

    /// <summary>Execute an already materialized Actual, Ref or Zul comparison state through
    /// the existing thermal/service kernel without re-entering installed-plant selection.</summary>
    internal EawOrchestrationResult ExecutePreparedMonthlyState(EawCalculationRequest request,
        CancellationToken cancellationToken=default, IProgress<EawCalculationProgress>? progress=null)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if ((request.ActualReferenceMethod is null)==(request.ReferenceComparisonMethod is null) ||
            request.InstalledCatalogInputs is not null || request.InstalledPhysicalSelection is not null ||
            request.InstalledAirServiceSelection is not null || request.InstalledT59ApSelection is not null ||
            request.InstalledChpSelection is not null || request.SharedMonthlyPlan is not null ||
            request.IndependentMonthlyPlantGroups is not null || request.OrdinaryDistrictEvidence is not null || request.GroupedCanonicalGraph is not null ||
            request.GroupedNwgNetworkEvidence is not null || request.EnableApEquivalentRltCoolingComparison ||
            request.EnableApEquivalentH5050Settlement || request.ComparativeReferencePlant is not null ||
            request.ComparativeAllowablePlant is not null || request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled)
            throw new InvalidOperationException("REF16A: materialized monthly state requires one exclusive calculation authority.");
        EawReferenceCompatibleRequestGuard.Validate(request);
        return CalculateCore(request,cancellationToken,progress,true);
    }

    internal EawOrchestrationResult ExecuteIndependentMonthlyBasis(EawCalculationRequest request,
        CancellationToken cancellationToken=default, IProgress<EawCalculationProgress>? progress=null,
        bool materializeAnnexCNationalPair=true)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if(request.InstalledCatalogInputs is not null || request.InstalledPhysicalSelection is not null ||
            request.InstalledAirServiceSelection is not null || request.InstalledT59ApSelection is not null ||
            request.InstalledChpSelection is not null || request.SharedMonthlyPlan is not null ||
            request.IndependentMonthlyPlantGroups is not null || request.OrdinaryDistrictEvidence is not null || request.GroupedCanonicalGraph is not null ||
            request.GroupedNwgNetworkEvidence is not null || request.EnableApEquivalentRltCoolingComparison ||
            request.EnableApEquivalentH5050Settlement || request.ComparativeReferencePlant is not null ||
            request.ComparativeAllowablePlant is not null || request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled ||
            request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null)
            throw new InvalidOperationException("REF16A HF1: independent monthly basis must not re-enter installed equipment selection.");
        // Do not silently skip an owner that the legacy outer call would have selected.
        if(H5056InstalledCatalogMigration.BindDeclaredLocalGas(request) is not null ||
           H5056InstalledPlantMigration.TryBind(request,out _) || H5050InstalledAirServiceSelection.CanAutoBind(request))
            throw new InvalidOperationException("REF16A HF1: independent seed contains an automatically selectable installed plant; materialize its independent basis first.");
        return CalculateCore(request,cancellationToken,progress,materializeAnnexCNationalPair);
    }

    // Normalize source-owned input contracts and declare individual kernel jobs.
    // The production transaction owns every submitted state; recipes do not call Calculate.
    private IEnumerable<MonthlyKernelWork> PrepareMonthlyCalculation(EawCalculationRequest request,
        CancellationToken cancellationToken,IProgress<EawCalculationProgress>? progress,bool activateInstalledPlant,MonthlyPlan<EawOrchestrationResult> output)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(request.CommonMonthlyHeatingSource is not null)
        {
            ValidateNativeCommonMonthlyRequest(request);
            // Use the ordinary native kernel; never select the catalogue/AP or
            // exclusive-zone generation owner for the same shared equipment.
            var commonRuns=new List<EawOrchestrationResult>();
            foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
            {
                cancellationToken.ThrowIfCancellationRequested();
                var nativeCommonWork=new MonthlyKernelWork(request with{ClimateBasis=basis},MonthlyKernelScope.NativeFull,progress);
                yield return nativeCommonWork;
                var commonRun=nativeCommonWork.Read();
                if(commonRun.Exception is not null||commonRun.CommonMonthlyActualEnergy is null)
                {output.Complete(commonRun);yield break;}
                commonRuns.Add(commonRun);
            }
            var commonSelected=commonRuns.Single(r=>r.Request.ClimateBasis==request.ClimateBasis);
            var rkCommon=commonRuns.Single(r=>r.Request.ClimateBasis==ClimateBasis.Reference);
            var skCommon=commonRuns.Single(r=>r.Request.ClimateBasis==ClimateBasis.Site);
            commonSelected.CommonMonthlyActualPair=Array.AsReadOnly(commonRuns.Select(r=>r.CommonMonthlyActualEnergy!).ToArray());
            commonSelected.CommonMonthlyActualCoolingCoverage=commonRuns.ToDictionary(r=>r.CommonMonthlyActualEnergy!.Scenario,
                r=>(r.CommonMonthlyCoolingGeneration??throw new InvalidOperationException("Missing actual cooling receipt")).Coverage);
            // H5050 §7.4.2 / Eq58–67: the reference-ventilation technical
            // calculation retains the physical usage/gain basis, not the
            // §7.2.7 residential analogue used above for the HWB target.
            // Recompute the installed common network under the reference
            // conductance in both climates. The independent normative DHW
            // and Zul plant remain separate source gates.
            var refCandidates=new List<H5050ScenarioResult>();
            var refRuns=new List<EawOrchestrationResult>();
            foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
            {
                cancellationToken.ThrowIfCancellationRequested();
                var refWork=new MonthlyKernelWork(request with{ClimateBasis=basis,ComparisonReferenceVentilation=true},MonthlyKernelScope.NativeFull,progress);
                yield return refWork;
                var refRun=refWork.Read();
                var expected=basis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate;
                if(refRun.Exception is not null||refRun.CommonMonthlyReferenceEnergy is not {} refEnergy||refEnergy.Scenario!=expected||refEnergy.IsComplete)
                {
                    commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-REF-SERVICE-HOLD",DiagnosticSeverity.Error,
                        basis+" / "+refRun.Stage+": "+refRun.Exception?.Message+" "+string.Join("; ",refRun.Diagnostics.Select(d=>d.Code+":"+d.Message))));
                    continue;
                }
                refCandidates.Add(refEnergy);
                refRuns.Add(refRun);
            }
            commonSelected.CommonMonthlyReferencePair=Array.AsReadOnly(refCandidates.ToArray());
            if(refRuns.Count==2)
            {
                try
                {
                    commonSelected.CommonMonthlyMixedReferenceBenchmark=H5050SharedAllowableDesign.CalculateCommonMixedHeatingBenchmark(
                        rkCommon,skCommon,refRuns.Single(r=>r.Request.ClimateBasis==ClimateBasis.Reference),
                        refRuns.Single(r=>r.Request.ClimateBasis==ClimateBasis.Site));
                    commonSelected.CommonMonthlyReferenceThermal=commonSelected.CommonMonthlyMixedReferenceBenchmark.ReferenceThermal;
                    foreach(var failure in commonSelected.CommonMonthlyMixedReferenceBenchmark.ExecutionFailures)
                        commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-DEPENDENCY-HOLD",DiagnosticSeverity.Error,failure.Boundary+": "+failure.Reason));
                }
                catch(InvalidOperationException ex)
                {
                    commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-MIXED-REFERENCE-HOLD",DiagnosticSeverity.Error,ex.Message));
                }
                catch(ArgumentException ex)
                {
                    commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-MIXED-REFERENCE-HOLD",DiagnosticSeverity.Error,ex.Message));
                }
            }
            // H5050 §8 Table 3 and Eq82: annual RK cooling requirement,
            // not a fabricated monthly or SK carrier ledger. M01 has one
            // compression machine and OFFICE throughout the served roster.
            var referenceProfiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            commonSelected.CommonMonthlyAnnualCoolingLimit=H5050AnnualOfficeRequirement.ResolveCoolingLimit(request.Project,request.CoolingDefinitions);
            // Annual Eq84 requirement is a different quantity from the
            // monthly installed-air comparator. Use independent RH/TW costs
            // and the established NWG annual lighting and BSB conventions.
            if(commonSelected.CommonMonthlyMixedReferenceBenchmark is {ReferenceMixedHeating:{ } mixedRk,ReferenceAllowable:{ } allowableRk} mixed&&
                commonSelected.CommonMonthlyAnnualCoolingLimit is {} annualLimit)
            {
                var area=request.Project.Building.ConditionedGrossFloorAreaSquareMetres;
                var light=request.Project.UseZones.Sum(z=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*
                    H5059LightingCatalog.BenchmarkBelEb(z.ResolveUsageProfile(referenceProfiles).Id)*z.ConditionedGrossFloorAreaSquareMetres)/area;
                var bsb=new H5050OperationalElectricityCalculator().Calculate(request.Project,referenceProfiles).AnnualSum/area;
                var heat=(mixedRk.AnnualHeatingEnergyDemand+allowableRk.HeatingFan.AnnualSum)/area;
                if(new[]{heat,light,bsb,annualLimit.SpecificAnnualLimit}.All(v=>double.IsFinite(v)&&v>=0))
                    commonSelected.CommonMonthlyMixedReferenceBenchmark=mixed with{AnnualReferenceRequirement=H5050AnnualOfficeRequirement.Calculate(
                        heat,annualLimit,light,bsb,
                        "H5050-1 §8 Eq84 independent annual RK heating benchmark including heating-period fans, lighting, BSB and cooling limit; no monthly or SK Eq82 allocation; comparative only")};
            }
            // Publish the exact completed engineering calculation transaction
            // once. Source-open equipment and normative limit holds remain in
            // diagnostics and IsComplete; no statutory claim follows from posting.
            if(commonSelected.CommonMonthlyMixedReferenceBenchmark is {IndependentReference:not null,
                ReferenceAllowable:not null,SiteAllowable:not null,ReferenceFan:not null,SiteFan:not null,
                AnnualReferenceRequirement:not null}&&commonSelected.CommonMonthlyReferenceThermal is {Count:4})
            {
                try
                {
                    commonSelected.CommitFinalEnergy(H5050CommonMonthlyPublication.Build(commonSelected,commonRuns));
                    commonSelected.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                        "Six independent energy ledgers committed; each Actual source chain assessed separately from Ref/Zul and annual requirement admission.");
                }
                catch(InvalidOperationException ex)
                {
                    commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-PUBLICATION-HOLD",DiagnosticSeverity.Error,ex.Message));
                }
            }
            // Replace the component's generic transaction hold with all
            // applicable, independently identified authorities. Do not lose
            // the individual native module diagnostics or change a closure flag.
            commonSelected.CommonMonthlyClosureFindings=H5050CommonMonthlyPublication.AssessClosure(commonSelected,commonRuns);
            if(commonSelected.CommonMonthlyClosureFindings.Any(f=>f.BlocksSourceClosure))
            {
                commonSelected.Diagnostics.RemoveAll(d=>d.Code=="EAW-COMMON-MONTHLY-SETTLEMENT-HOLD");
                var engineeringVerified=commonSelected.Exception is null &&
                    !commonSelected.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error) &&
                    commonSelected.SixStateProduction.EngineeringCalculationVerified==true;
                foreach(var finding in commonSelected.CommonMonthlyClosureFindings.Where(f=>f.BlocksSourceClosure))
                    commonSelected.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-"+finding.Code.Replace('_','-'),
                        engineeringVerified?DiagnosticSeverity.Warning:DiagnosticSeverity.Error,(finding.Scenario?.ToString()??"Transaction")+" / "+finding.Authority+": "+finding.Detail));
            }
            output.Complete(commonSelected);yield break;
        }
        // REF18D HF3: resolve supported automatic defaults in the ordinary MONTHLY
        // transaction before selecting the existing shared equipment owner.
        if(activateInstalledPlant&&request.OrdinaryDistrictEvidence is null&&H5050OrdinaryDistrictProduction.TryMaterializeDefault(request) is {} automaticDistrict)
            request=request with{OrdinaryDistrictEvidence=automaticDistrict};
        // REF13A: one explicit installed-plant authority at the outer boundary.
        // Nested physical CHP evidence belongs to T59, not a second request owner.
        var owners=new object?[]{request.InstalledT59ApSelection,request.InstalledChpSelection,
            request.InstalledAirServiceSelection,request.InstalledPhysicalSelection,
            request.InstalledCatalogInputs,request.SharedMonthlyPlan,request.IndependentMonthlyPlantGroups,request.OrdinaryDistrictEvidence};
        if(request.GroupedNwgNetworkEvidence is not null && (request.GroupedCanonicalGraph is null||owners.Any(x=>x is not null)||request.NativeEn48HeatingCandidates.Count!=0||request.ActivateNativeEn48InNationalCalculate||request.NativeBoilerCandidates.Count!=0||request.NativeHeatPumpCandidates.Count!=0||request.NativeDistrictEnergyCandidates.Count!=0||request.NativeSharedThermalServicePlansByClimate.Count!=0))
            throw new InvalidOperationException("EAW-HF8-SOURCE-HOLD: grouped NWG evidence cannot compete with another generation authority.");
        if(owners.Count(x=>x is not null)>1)
            throw new InvalidOperationException("REF13A: competing installed plant authorities; exactly one owner per production request.");
        if(request.OrdinaryDistrictEvidence is {} districtEvidence)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF18B-HF3-HOLD: shared district equipment requires ordinary native MONTHLY Calculate.");
            request=request with{OrdinaryDistrictEvidence=districtEvidence.Freeze()};
            H5050OrdinaryDistrictProduction.Validate(request);
            var runs=new List<EawOrchestrationResult>();
            var districtBatch=new H5050MonthlyStateSchedule.Batch();
            foreach(var (basis,reference,kind) in H5050MonthlyStateSchedule.InstalledStates(true))
            {
                districtBatch.Claim(kind,cancellationToken);
                var work=new MonthlyKernelWork(request with{ClimateBasis=basis,ComparisonReferenceVentilation=reference},MonthlyKernelScope.NativeFull,progress);
                yield return work;
                var run=work.Read();
                if(run.Exception is not null || run.OrdinaryDistrictStates is not {Count:1})
                { output.Complete(run);yield break; }
                H5050MonthlyStateSchedule.Batch.Verify(kind,run.OrdinaryDistrictStates.Single().Energy.Scenario,cancellationToken);
                runs.Add(run);
            }
            var selected=runs.Single(r=>r.Request.ClimateBasis==request.ClimateBasis&&!r.Request.ComparisonReferenceVentilation);
            var allDistrictStates=Array.AsReadOnly(runs.SelectMany(r=>r.OrdinaryDistrictStates!).ToArray());
            if(H5050OrdinaryDistrictProduction.IsDefaultNwgDx(request))
            {
                var machines=allDistrictStates.Select(x=>x.SharedCooling?.Generation.Machines.Single()??throw new InvalidOperationException("HF5 missing common DX owner")).ToArray();
                if(machines.Select(x=>x.Id).Distinct().Count()!=1||machines.Any(x=>Math.Abs(x.NominalCoolingCapacityKilowatts-machines[0].NominalCoolingCapacityKilowatts)>1e-8))
                    throw new InvalidOperationException("HF5: installed DX owner or Annex A rating changed between independent climate/ventilation states.");
            }
            var energies=allDistrictStates.Select(s=>s.Energy).ToList();
            var holds=new List<Diagnostic>();
            if(districtEvidence.Physical.AutomaticSymmetricDefault)holds.Add(new("REF18D_HF3_SYMMETRIC_DEFAULT",DiagnosticSeverity.Warning,"Comparative symmetric normative equivalent pipe model; conditioned common heat assigned to identical modeled zone shares, not as-built pipe destinations. Existing Eq76 design-equivalent pump sizing is used independently per thermal state. Author physical evidence to replace this default."));
            try {
                var zul=H5050SharedAllowableDesign.CalculateOrdinaryDistrict(runs.Single(r=>r.Request.ClimateBasis==ClimateBasis.Reference&&r.Request.ComparisonReferenceVentilation),runs.Single(r=>r.Request.ClimateBasis==ClimateBasis.Site&&r.Request.ComparisonReferenceVentilation),runs.Single(r=>r.Request.ClimateBasis==ClimateBasis.Reference&&!r.Request.ComparisonReferenceVentilation),runs.Single(r=>r.Request.ClimateBasis==ClimateBasis.Site&&!r.Request.ComparisonReferenceVentilation));
                selected.OrdinaryDistrictAllowable=zul;
                if(zul.ReferenceEnergy is {} zr&&zul.SiteEnergy is {} zs){energies.Add(zr.Scenario);energies.Add(zs.Scenario);}
                else holds.Add(new("REF18B_HF4_ZUL_HOLD",DiagnosticSeverity.Warning,zul.EnergyHold??"Independent district reference pair incomplete."));
            }catch(InvalidOperationException ex){holds.Add(new("REF18B_HF4_ZUL_HOLD",DiagnosticSeverity.Warning,ex.Message));}
            catch(ArgumentException ex){holds.Add(new("REF18B_HF4_ZUL_HOLD",DiagnosticSeverity.Warning,ex.Message));}
            selected.OrdinaryDistrictStates=allDistrictStates;
            H5050ComparativeResultPublisher.Publish(selected,energies,"REF18B-HF4-OrdinaryDistrictComparative-v1",holds);
            output.Complete(selected);yield break;
        }
        if(request.IndependentMonthlyPlantGroups is {} groups)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF14B5-HOLD: independent groups require the outer Calculate boundary.");
            if(request.ActualReferenceMethod is not null||request.ReferenceComparisonMethod is not null||request.SiteDesignTemperature is not null||request.ClimateOverride is not null||request.StopAfterBuildingDemandStage!=12)
                throw new InvalidOperationException("REF14B5-HOLD: complete native monthly climate and exclusive physical authority required.");
            var groupWork=new MonthlyKernelWork(request with{IndependentMonthlyPlantGroups=groups.Freeze()},MonthlyKernelScope.NativeFull,progress);
            yield return groupWork;
            output.Complete(groupWork.Read());yield break;
        }
        // Recovered AP convention. Never reinterpret compatibility subtotals as statutory fuel flows.
        if(request.InstalledT59ApSelection is {} t59)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12H2: T59 requires the outer Calculate boundary.");
            var inputs=t59.PrepareThermalInputs(request);
            // Fuel-cell preparation owns only the two actual thermal bases;
            // independent physical carrier settlement still owns the six energy states.
            var thermalPlan=StateSequencePlan(inputs.Requests.Select(r=>new MonthlyStateInput(
                H5050MonthlyStateSchedule.InstalledIdentity(r.ClimateBasis,false),r)).ToArray(),new H5050MonthlyStateSchedule.Batch(),
                r=>KernelPlan(r,MonthlyKernelScope.HeatingPeriods),r=>r.Request,false,cancellationToken);
            foreach(var work in thermalPlan.Work())yield return work;
            var states=thermalPlan.Read().Select(r=>r.Run!).ToArray();
            var receipt=t59.Complete(inputs,Array.AsReadOnly(states),cancellationToken);
            var thermalBasis=states.SingleOrDefault(basis=>basis.Request.ClimateBasis==request.ClimateBasis&&basis.Exception is null&&basis.Geometry is not null);
            if(H5050T59MonthlyCarrierSettlement.CompletePhysicalStates(receipt) is {} t59Physical && thermalBasis is {} thermal)
            {
                // The gas scaffold provides geometry/climate only; no gas plant ledger or AP witness is copied.
                var settled=new EawOrchestrationResult {Request=request,EffectiveProject=request.Project,Geometry=thermal.Geometry,Climate=thermal.Climate,
                    Stage="Declared T59 monthly physical carrier settlement",InstalledT59ApCompatibility=receipt};
                settled.InitializeModuleStatuses();
                settled.SetModuleStatus(EawNormativeModule.B8110BuildingDemand,EawModuleExecutionState.Partial,"Historical AP-compatible thermal boundary; independent statutory closure pending.");
                settled.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"Declared independent physical CHP, backup and DHW ledgers; no statutory claim.");
                H5050ComparativeResultPublisher.Publish(settled,t59Physical,H5050T59MonthlyCarrierSettlement.ProductionProfileId,new[]{new Diagnostic("T59_PHYSICAL_MONTHLY_SOURCE_OPEN",DiagnosticSeverity.Warning,"All six declared monthly physical ledgers cover demand and conserve energy; thermal convention, reference equipment and carrier factors remain non-statutory.")});
                output.Complete(settled);yield break;
            }
            // The T59 operator already evaluated its independent building basis. Do not
            // fall back to the unsupported legacy fuel-cell preset or publish gas-scaffold energy.
            var held=new EawOrchestrationResult {Request=request,EffectiveProject=request.Project,
                Geometry=thermalBasis?.Geometry,Climate=thermalBasis?.Climate,
                Stage="T59 monthly carrier settlement held",InstalledT59ApCompatibility=receipt};
            held.InitializeModuleStatuses();
            held.SetModuleStatus(EawNormativeModule.B8110BuildingDemand,EawModuleExecutionState.Partial,
                "Independent thermal basis evaluated; statutory closure pending.");
            held.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,
                "Declared T59 physical carrier coverage incomplete; no substitute equipment calculation.");
            held.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                "Incomplete physical state set; H5050 publication withheld.");
            held.Diagnostics.Add(new Diagnostic("REF12H2_T59_AP_COMPATIBILITY_ONLY",DiagnosticSeverity.Warning,receipt.CarrierHold));
            output.Complete(held);yield break;
        }
        // REF12G: invoke the existing physical CHP kernel, without enabling the
        // blocked T59 normative operator or injecting generator quantities into H5050.
        if(request.InstalledChpSelection is {} chp)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12G: CHP schedules require the outer Calculate boundary.");
            var receipt=chp.Calculate(request,cancellationToken);
            var chpWork=new MonthlyKernelWork(request with {InstalledChpSelection=null},MonthlyKernelScope.NativeFull,progress);
            yield return chpWork;
            var physicalRun=chpWork.Read();
            physicalRun.InstalledChpDispatch=receipt;
            physicalRun.Diagnostics.Add(new Diagnostic("REF12G_CHP_EQUIPMENT_ONLY",DiagnosticSeverity.Warning,
                "Independent hydrogen CHP physical dispatch only; T59 auxiliary, backup, load and national settlement remain on hold."));
            output.Complete(physicalRun);yield break;
        }
        // REF12F: source-owned air services use the ordinary outer Calculate boundary.
        var airServiceSource=request.InstalledAirServiceSelection?.SourceId;
        var nwgAllowableBenchmark=request.InstalledAirServiceSelection?.ResolveAllowableBenchmark(request);
        if(request.InstalledAirServiceSelection is {} airServices)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12F: air services require the outer Calculate boundary.");
            request=airServices.Bind(request);
        }
        // REF12E: the typed Zone Manager input is resolved at the ordinary kernel boundary.
        // Clear it before recursive calls; an explicit comparative owner cannot coexist.
        var batchPhysical=activateInstalledPlant ? request.InstalledPhysicalSelection : null;
        if(request.InstalledPhysicalSelection is {} physical)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12E: physical selection requires the outer Calculate boundary.");
            request=H5056InstalledCatalogMigration.BindPhysicalSelection(request,physical);
        }
        // Preserve the distinction between an automatically resolved authored plant and
        // an explicitly requested comparative/catalogue calculation.
        var validatedAuthoredBinding=activateInstalledPlant && request.InstalledCatalogInputs is null
            ? H5056InstalledCatalogMigration.BindDeclaredLocalGas(request) : null;
        request=validatedAuthoredBinding??request;
        if(request.InstalledCatalogInputs is {} input)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null || request.ComparisonReferenceVentilation || request.CatalogActualServicesOnly ||
                request.EnableApEquivalentRltCoolingComparison || request.EnableApEquivalentH5050Settlement || request.ComparativeReferencePlant is not null || request.ComparativeAllowablePlant is not null ||
                request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled || request.SharedMonthlyPlan is not null || request.MonthlyEnergyNeedOverride is not null ||
                request.StopAfterBuildingDemandStage!=12 || request.ActivateNativeEn48InNationalCalculate || request.NativeEn48HeatingCandidates.Count!=0 ||
                request.NativeBoilerCandidates.Count!=0 || request.NativeHeatPumpCandidates.Count!=0 || request.NativeChpCandidates.Count!=0 ||
                request.NativeDistrictEnergyCandidates.Count!=0 || request.NativeAhuElectricalPostings.Count!=0 || request.UnifiedVentilationPostings.Count!=0 ||
                request.NativeSharedThermalServicePlansByClimate.Count!=0 || request.NativeUnifiedStorageEvidenceByClimate.Count!=0 || request.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0 || request.NativeUnifiedSharedPlantBindingsByClimate.Count!=0)
                throw new InvalidOperationException("Installed catalog comparison requires exclusive source ownership; competing calculation requests are not suppressed.");
            var clean=request with {InstalledCatalogInputs=null};
            if(activateInstalledPlant)input=input.ResolveProductionDefault(clean);
            if(input.IncludeActualOnlyServices)
            {
                var actualOnly=new MonthlyPlan<EawOrchestrationResult>(p=>PlanCatalogActualServices(clean,input,cancellationToken,p));
                foreach(var work in actualOnly.Work())yield return work;
                output.Complete(actualOnly.Read());yield break;
            }
            var catalogPlan=new MonthlyPlan<H5056InstalledCatalogMigration.Execution>(p=>PlanCatalogStates(clean,input,cancellationToken,p));
            foreach(var work in catalogPlan.Work())yield return work;
            var execution=catalogPlan.Read();
            // Partial physical families retain independently evaluated Actual in both climates.
            if(batchPhysical is not null && !batchPhysical.ClimateAndAssessment.LegacyHebOnly &&
                !batchPhysical.ClimateAndAssessment.IncludeComparativeEnergy &&
                !batchPhysical.ClimateAndAssessment.IncludeReferenceVentilation &&
                !batchPhysical.ClimateAndAssessment.IncludeAllClimateStates &&
                !input.IncludeAllClimateStates && execution.Actual.ComparativeH5050 is not null &&
                execution.Allowable.ComparativeH5050 is null)
            {
                var pairPlan=new MonthlyPlan<H5056InstalledCatalogMigration.Execution>(p=>PlanIndependentActualPair(clean,input,execution,cancellationToken,p));
                foreach(var work in pairPlan.Work())yield return work;
                execution=pairPlan.Read();
            }
            if(input.IncludeComparativeEnergy)
            {
                var mixedPlan=new MonthlyPlan<H5056InstalledCatalogMigration.Execution>(p=>PlanMixedAllowable(clean,input,execution,cancellationToken,p));
                foreach(var work in mixedPlan.Work())yield return work;
                execution=mixedPlan.Read();
            }
            // Publish at the outer boundary only, after all independent calculations finish.
            // Internal comparative operators must not observe another H5050 owner.
            H5056InstalledCatalogMigration.PublishComparativeEnergy(execution);
            execution.ActualRun.InstalledCatalogExecution=execution;
            if(validatedAuthoredBinding is not null)
                H5050ValidatedProductionAdmission.AdmitLocalGas(execution);
            if(batchPhysical is not null)
            {
                H5050BatchValidatedProductionAdmission.AdmitProductionActual(batchPhysical,clean,execution);
            }
            output.Complete(execution.ActualRun);yield break;
        }
        if((request.ComparativeReferencePlant is not null || request.ComparativeAllowablePlant is not null) && !request.EnableApEquivalentH5050Settlement)
            throw new InvalidOperationException("REF11I independent comparison plants require explicit comparative settlement mode.");
        if(request.EnableApEquivalentH5050Settlement && !request.EnableApEquivalentRltCoolingComparison)
            throw new InvalidOperationException("REF11H settlement requires explicit AP comparison mode.");
        if(request.EnableApEquivalentRltCoolingComparison)
        {
            var airPlan=new MonthlyPlan<EawOrchestrationResult>(p=>PlanBoundAirServices(request,airServiceSource,nwgAllowableBenchmark,cancellationToken,progress,p));
            foreach(var work in airPlan.Work())yield return work;
            output.Complete(airPlan.Read());yield break;
        }
        if(activateInstalledPlant && H5056InstalledPlantMigration.TryBind(request,out var installed))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var physicalPlan=new MonthlyPlan<H5056InstalledPlantMigration.SixStateExecution?>(p=>PlanPhysicalSixState(request,cancellationToken,p));
            foreach(var work in physicalPlan.Work())yield return work;
            var six=physicalPlan.Read();
            if(six is not null)
            {
                var run=six.SelectedActualRun;
                var actual=six.Study.States.Single(x=>x.State==EawReferenceCompatibleState.Actual && x.ClimateBasis==request.ClimateBasis);
                H5050ComparativeResultPublisher.Publish(run,six.Study.States.Select(x=>x.ComparativeH5050!).ToArray(),
                    "REF9B-InstalledPhysicalSixState-v1",Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),six.IndependentReference);
                run.InstalledPhysicalActual=actual;
                run.InstalledPhysicalSixStateExecution=six;
                output.Complete(run);yield break;
            }
            // Existing-building/actual-only scope: do not invent a benchmark or missing states.
            var installedWork=new MonthlyKernelWork(installed!,MonthlyKernelScope.NativeFull,progress);
            yield return installedWork;
            var actualRun=installedWork.Read();
            if(actualRun.Exception is not null){output.Complete(actualRun);yield break;}
            var receipt=actualRun.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF11U installed physical actual receipt unavailable.");
            H5050ComparativeResultPublisher.Publish(actualRun,new[]{receipt.ComparativeH5050??throw new InvalidOperationException("REF11U physical carrier ledger missing.")},
                "REF9-InstalledPhysicalActual-v1",Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            actualRun.InstalledPhysicalActual=receipt;
            output.Complete(actualRun);yield break;
        }
        // Select the existing source-scoped air-service convention from the physical inputs
        // before any kernel execution. A failed native result must never authorize a different
        // calculation convention. CanAutoBind excludes independently declared native owners.
        if(activateInstalledPlant && H5050InstalledAirServiceSelection.CanAutoBind(request))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var autoPhysical=request with {Policies=request.Policies with {InternalGainTimeBasis=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours}};
            var selected=H5050InstalledAirServiceSelection.FromAuthoredRequest(autoPhysical,"Automatic declared physical air services");
            var owner=selected.InstalledAirServiceSelection!;
            var airPlan=new MonthlyPlan<EawOrchestrationResult>(p=>PlanBoundAirServices(owner.Bind(selected),owner.SourceId,
                owner.ResolveAllowableBenchmark(selected),cancellationToken,progress,p));
            foreach(var work in airPlan.Work())yield return work;
            var comparison=airPlan.Read();
            comparison.Diagnostics.Add(new Diagnostic("REF16B_PREPARED_AIR_COMPARATIVE",DiagnosticSeverity.Warning,
                "Physical air-service convention selected before calculation. Strict national admission remains withheld; comparative values only."));
            H5050NwgActualPairAdmission.Admit(autoPhysical,comparison);
            H5050NwgAnnualRequirementAdmission.Admit(autoPhysical,comparison);
            output.Complete(comparison);yield break;
        }
        if(request.CoupledNightCalendar==H5057NightCalendarMode.Disabled)
        {
            var nativeWork=new MonthlyKernelWork(request,MonthlyKernelScope.NativeFull,progress);
            yield return nativeWork;
            output.Complete(nativeWork.Read());yield break;
        }
        var baseline=request with {CoupledNightCalendar=H5057NightCalendarMode.Disabled};
        var resolution=H5057CoupledNightCalendar.Resolve(request,
            r=>CalculateCore(r,cancellationToken,null,false),cancellationToken);
        var nightWork=new MonthlyKernelWork(resolution.MaterializedRequest??baseline,MonthlyKernelScope.NativeFull,progress);
        yield return nightWork;
        var result=nightWork.Read();
        result.NightCalendarCoupling=resolution.Evidence;
        output.Complete(result);
    }

    // Existing frozen air-service operator, after physical ownership has been resolved.
    // Both explicit and automatic binding use this same execution boundary; no outer re-entry.
    private static IEnumerable<MonthlyKernelWork> PlanAirComparison(EawCalculationRequest request,
        CancellationToken token,IProgress<EawCalculationProgress>? progress,MonthlyPlan<EawOrchestrationResult> output)
    {
        var inputs=H5057H5058ApEquivalentBoundary.PrepareThermalInputs(request);
        var thermalWork=new MonthlyKernelWork(inputs.Thermal,MonthlyKernelScope.BuildingDemand,progress);
        yield return thermalWork;
        var thermal=thermalWork.Read();
        H5056HeatingPeriodResult? periods=null;
        EawOrchestrationResult? potential=null;
        Exception? preparationError=null;
        EawCalculationRequest? potentialInput=null;
        if(H5057H5058ApEquivalentBoundary.HasThermalResult(thermal))
        {
            try
            {
                token.ThrowIfCancellationRequested();
                periods=CalculatePreparedHeatingPeriods(thermal);
                potentialInput=H5057H5058ApEquivalentBoundary.PrepareCoolingPotential(inputs,thermal);
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){preparationError=e;}
        }
        if(potentialInput is not null)
        {
            var potentialWork=new MonthlyKernelWork(potentialInput,MonthlyKernelScope.BuildingDemand,progress);
            yield return potentialWork;
            try{potential=potentialWork.Read();}
            catch(Exception e) when(e is ArgumentException or InvalidOperationException){preparationError=e;}
        }
        output.Complete(H5057H5058ApEquivalentBoundary.Complete(inputs,thermal,periods,potential,preparationError,token));
    }

    private static IEnumerable<MonthlyKernelWork> PlanBoundAirServices(EawCalculationRequest request,string? airServiceSource,
        H5050AllowableHwbDiagnostic.DesignBenchmark? nwgAllowableBenchmark,
        CancellationToken cancellationToken,IProgress<EawCalculationProgress>? progress,MonthlyPlan<EawOrchestrationResult> output)
    {
        MonthlyPlan<EawOrchestrationResult> AirRecipe(EawCalculationRequest r)
            =>new(p=>PlanAirComparison(r,cancellationToken,progress,p));
        EawCalculationRequest? AirSource(EawOrchestrationResult r)=>r.PreparedComparativeAirSourceInput;
        // The provisional installed-capacity evaluation is not the final
        // physical state claim. For an SK request the RK design and a fixed
        // capacity SK re-evaluation are distinct engineering prerequisites.
        var provisionalBatch=new H5050MonthlyStateSchedule.Batch();
        var firstInput=request with {EnableApEquivalentH5050Settlement=false,ComparativeReferencePlant=null,ComparativeAllowablePlant=null};
        var selectedKind=H5050MonthlyStateSchedule.InstalledIdentity(request.ClimateBasis,request.ApNaturalReferenceVentilation);
        var firstPlan=SingleStatePlan(firstInput,selectedKind,provisionalBatch,AirRecipe,AirSource,cancellationToken);
        foreach(var work in firstPlan.Work())yield return work;
        var comparison=firstPlan.Read();
        if(request.EnableApEquivalentH5050Settlement)
        {
            // The existing comparative Ref/Zul operator retains the installed cooling
            // machine. Resolve its Annex A rating once on the Actual RK design, not on
            // each altered ventilation/climate. Scope deliberately restricted to single
            // static DX, with no competing independent reference/allowable plant owner.
            if(airServiceSource is not null && request.ComparativeReferencePlant is null && request.ComparativeAllowablePlant is null &&
                request.CoolingDefinitions.Count==1 && request.CoolingDefinitions[0] is {CapacityResolutionMode:H5058CoolingCapacityResolutionMode.AnnexAAuto,
                SystemKind:H5058CoolingSystemKind.AirCooledRoomCompression,StaticCoolingSystem:H5058StaticCoolingSystemKind.DirectExpansion,
                CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,GeneratorMachines:null,AnnexBSharedHeatGeneratorId:null})
            {
                var rk=comparison;
                if(request.ClimateBasis!=ClimateBasis.Reference)
                {
                    var rkPlan=SingleStatePlan(request with {ClimateBasis=ClimateBasis.Reference,EnableApEquivalentH5050Settlement=false},
                        H5050MonthlyStateSchedule.InstalledIdentity(ClimateBasis.Reference,request.ApNaturalReferenceVentilation),
                        provisionalBatch,AirRecipe,AirSource,cancellationToken);
                    foreach(var work in rkPlan.Work())yield return work;
                    rk=rkPlan.Read();
                }
                if(rk.ApEquivalentRltCoolingComparison is {State:"COMPARATIVE_ONLY",ResolvedAutoCooling.Count:1} sizing &&
                    sizing.Cooling?.Zones.Count==1 && sizing.ResolvedAutoCooling[0].NominalCoolingCapacityKilowatts is double kw && double.IsFinite(kw) && kw>0)
                {
                    var fixedCooling=sizing.ResolvedAutoCooling[0] with {CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared};
                    request=request with {CoolingDefinitions=new[]{fixedCooling}};
                    if(request.ClimateBasis!=ClimateBasis.Reference)
                    {
                        var fixedPlan=SingleStatePlan(request with {EnableApEquivalentH5050Settlement=false},selectedKind,
                            new H5050MonthlyStateSchedule.Batch(),AirRecipe,AirSource,cancellationToken);
                        foreach(var work in fixedPlan.Work())yield return work;
                        comparison=fixedPlan.Read();
                    }
                    comparison.Diagnostics.Add(new Diagnostic("REF14C9_DX_RK_DESIGN_FIXED",DiagnosticSeverity.Information,
                        $"Actual RK Annex A installed DX design capacity {kw:R} kW is fixed across comparative states. Zul heating plant independently sized; installed cooling comparator retained, not an independently authorized statutory Zul cooling plant. {fixedCooling.CapacityResolutionSource}"));
                }
            }
            var plan=H5050ApEquivalentServiceSettlement.PrepareInputs(request,airServiceSource is not null,nwgAllowableBenchmark);
            var finalBatch=new H5050MonthlyStateSchedule.Batch();
            finalBatch.Claim(H5050MonthlyStateSchedule.InstalledIdentity(request.ClimateBasis,false),cancellationToken);
            var prepared=StateSequencePlan(plan.States.Select(r=>new MonthlyStateInput(r.Kind,r.Input,r.Failure)).ToArray(),
                finalBatch,AirRecipe,AirSource,true,cancellationToken);
            foreach(var work in prepared.Work())yield return work;
            var evaluated=prepared.Read();
            var runs=Array.AsReadOnly(evaluated.Select((r,i)=>new H5050ApEquivalentServiceSettlement.PreparedRun(
                plan.States[i],r.Run,r.Failure)).ToArray());
            var receipt=H5050ApEquivalentServiceSettlement.Complete(plan,comparison,runs,cancellationToken);
            H5050ApEquivalentServiceSettlement.PublishComparativeEnergy(comparison,receipt);
            comparison.ApEquivalentH5050Settlement=receipt;
            if(airServiceSource is not null)
                comparison.Diagnostics.Add(new Diagnostic("REF12F_PHYSICAL_AIR_SERVICE",DiagnosticSeverity.Warning,
                    "AP-compatible physical air-service input: "+airServiceSource+"; nonstatutory convention."));
        }
        output.Complete(comparison);
    }

    private static void ValidateNativeCommonMonthlyRequest(EawCalculationRequest request,bool internalReferenceReplay=false)
    {
        if(request.CommonMonthlyHeatingSource is null||request.GroupedCanonicalGraph is null||
            request.GroupedNwgNetworkEvidence is not null||request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding||
            request.StopAfterBuildingDemandStage!=12||request.ClimateOverride is not null||request.MonthlyEnergyNeedOverride is not null||
            (request.ComparisonReferenceVentilation&&!internalReferenceReplay)||request.ApNaturalReferenceVentilation||
            request.ActualReferenceMethod is not null||request.ReferenceComparisonMethod is not null||
            request.InstalledCatalogInputs is not null||request.InstalledPhysicalSelection is not null||
            request.InstalledAirServiceSelection is not null||request.InstalledT59ApSelection is not null||request.InstalledChpSelection is not null||
            request.OrdinaryDistrictEvidence is not null||request.SharedMonthlyPlan is not null||request.IndependentMonthlyPlantGroups is not null||
            request.SharedHeatingPhysicalSource is not null||request.SharedHeatingUpstreamSource is not null||request.SharedHeatingInletSource is not null||
            request.EnableApEquivalentRltCoolingComparison||request.EnableApEquivalentH5050Settlement||
            request.ComparativeReferencePlant is not null||request.ComparativeAllowablePlant is not null||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled||
            request.NativeEn48HeatingCandidates.Count!=0||request.ActivateNativeEn48InNationalCalculate||
            request.NativeBoilerCandidates.Count!=0||request.NativeHeatPumpCandidates.Count!=0||
            request.NativeDistrictEnergyCandidates.Count!=0||request.NativeSharedThermalServicePlansByClimate.Count!=0||
            request.NativeAhuElectricalPostings.Count!=0||request.UnifiedVentilationPostings.Count!=0||
            request.PhotovoltaicDefinitions.Count!=0||request.NativeSolarThermalPostingsByClimate.Count!=0||
            request.RltDefinitions.Count!=request.Project.UseZones.Count||
            request.RltDefinitions.Any(d=>d.SharedFanOwner is null||d.SourceInputsClosed||!d.UseLoadResolvedKvsCharacteristics||!d.UseCatalogSiteClimateConversion)||
            request.HeatingDhwDefinitions.Count!=request.Project.UseZones.Count||
            request.HeatingDhwDefinitions.Any(d=>d.DhwTopology?.GeneratorConnection!=H5056DhwGeneratorConnection.IndependentDirectElectric)||
            request.CoolingDefinitions.Count!=1||request.CoolingDefinitions[0].CoolingTopology!=H5058CoolingTopology.RltOnly)
            throw new InvalidOperationException("EAW-COMMON-MONTHLY-SCOPE-HOLD: complete exclusive source-authored native synchronized steam CAV equipment required.");
    }

    private EawOrchestrationResult CalculateCore(EawCalculationRequest request,
        CancellationToken cancellationToken, IProgress<EawCalculationProgress>? progress,
        bool materializeAnnexCNationalPair, bool mixedRltThermalReplay = false, bool stopAfterHeatingPeriods = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(mixedRltThermalReplay&&request.StopAfterBuildingDemandStage!=11)
            throw new InvalidOperationException("EAW-HF12-REPLAY-HOLD: internal mixed replay must stop at B8110 stage 11.");
        if (request.HeatingDhwDefinitions.Any(d => d.UseOibReferenceBoilerCoefficients))
            throw new InvalidOperationException("EAW-H5056-REFERENCE-SCOPE: reference coefficient overlays may only be selected by the national allowable scenario materializer, not installed equipment definitions.");
        const int totalStages = 20;
        var completedStages = 0;
        var outcome = new EawOrchestrationResult { Request = request, EffectiveProject = request.Project };
        outcome.InitializeModuleStatuses();

        void EnterStage(string stage)
        {
            cancellationToken.ThrowIfCancellationRequested();
            outcome.Stage = stage;
            progress?.Report(EawCalculationProgress.Create(stage, completedStages++, totalStages));
        }

        try
        {
            request.SiteDesignTemperature?.ValidateForLocation(request.Project.Location);
            if(!request.CatalogActualServicesOnly && request.CoolingDefinitions.Any(c=>c.AnnexBSharedHeatGeneratorId is not null))
                throw new InvalidOperationException("REF9T: shared heat-generator identity is currently comparative Actual services only.");
            if (request.SiteDesignTemperature is not null && (request.ClimateOverride is not null ||
                request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null))
                throw new InvalidOperationException("EAW-SITE-NAT: conflicting climate/comparison authority.");
            // Validate the exclusive common owner before admitting its internal
            // reference-ventilation replay to the legacy compatibility guard.
            if(request.CommonMonthlyHeatingSource is not null)ValidateNativeCommonMonthlyRequest(request,internalReferenceReplay:true);
            EawReferenceCompatibleRequestGuard.Validate(request,
                verifiedCommonReferenceReplay:request.CommonMonthlyHeatingSource is not null&&request.ComparisonReferenceVentilation);
            request.ReferenceComparisonMethod?.Validate(request);
            if(request.ReferenceComparisonMethod is {} hpReference && H5056ActualReferenceMethod.IsPhysicalHeatPump(request.HeatingDhwDefinitions.Single()))
            {
                // The seed supplies only building/reference-demand inputs to the independent projection.
                // No installed or seed generator energy is posted as an allowable result.
                var seedRun=ExecuteIndependentMonthlyBasis(PhysicalHeatPumpBuildingBasis(request),cancellationToken,progress);
                if(seedRun.Exception is not null || seedRun.H5050FinalEnergy is null)
                    throw new InvalidOperationException("REF7L independent reference building basis unavailable",seedRun.Exception);
                outcome.ReferenceComparison=H5050MaximumReferenceDiagnostic.CalculatePhysicalHeatPump(seedRun,hpReference.Benchmark,inheritedRating:hpReference.HeatPumpRatingPolicy==H5050HeatPumpRatingPolicy.InheritDeclaredNominalThermalRating ? request.HeatingDhwDefinitions.Single().GeneratorClassification!.NominalPowerKilowatts : null);
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"Independent air/water reference sizing candidate; no statutory posting.");
                return outcome;
            }
            if(request.ReferenceComparisonMethod is {} physicalReference && H5056ActualReferenceMethod.IsPhysicalComparisonPlant(request.HeatingDhwDefinitions.Single()))
            {
                // The actual project is evaluated unchanged. Reference equipment is constructed
                // only inside the independent projection, never as an installed-equipment seed.
                var actualRun=CalculateCore(request with {ReferenceComparisonMethod=null},cancellationToken,progress,true);
                if(actualRun.Exception is not null || actualRun.H5050FinalEnergy is null)
                    throw new InvalidOperationException("REF7G physical building reference basis unavailable",actualRun.Exception);
                outcome.ReferenceComparison=physicalReference.Calculate(actualRun);
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"Independent physical-boiler reference comparison only; no statutory posting.");
                return outcome;
            }
            if(request.ReferenceComparisonMethod is {} refMethod && H5050ReferenceComparisonMethod.Seed(request.HeatingDhwDefinitions.Single().Preset) is var seed && seed!=request.HeatingDhwDefinitions.Single().Preset)
            {
                var d=request.HeatingDhwDefinitions.Single();
                var seedDefinition=new H5056HeatingDhwDefinition(d.ZoneId,seed,"REF7B independent reference-family seed; not installed equipment");
                var seedRun=ExecuteIndependentMonthlyBasis(request with {ReferenceComparisonMethod=null,HeatingDhwDefinitions=new[]{seedDefinition}},cancellationToken,progress);
                if(seedRun.Exception is not null || seedRun.H5050FinalEnergy is null) throw new InvalidOperationException("REF7B independent reference seed unavailable",seedRun.Exception);
                outcome.ReferenceComparison=refMethod.Calculate(seedRun);
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"Independent reference comparison only; no statutory posting or installed equipment result.");
                return outcome;
            }
            var actualReferenceContext = H5056ActualReferenceIntegration.Resolve(request);
            var repository = new At2025ClimateDataRepository();
            var profiles = new At2025UsageProfileService(repository);

            EnterStage("H 5059 Lighting pre-balance");
            var transfers = ResolveLightingPreBalanceTransfers(request, outcome, profiles);
            if (transfers is null) return MarkLightingFailure(outcome);

            EnterStage("H 5056 DHW pre-balance");
            H5056OrdinarySharedDistrictSettlement.Prepared? ordinaryDistrict=null;
            H5056SharedMonthlyPlan.Prepared? sharedMonthly=null;
            IReadOnlyList<H5056SharedMonthlyPlan.Prepared>? independentGroups=null;
            if(request.CommonMonthlyHeatingSource is not null)
            {
                // Local point-of-use DHW has its own exclusive generator, not the
                // common heating owner's zone-loop prebalance. Validate the real
                // device and its losses before the B8110 heat-gain calculation.
                var graph=request.GroupedCanonicalGraph!;
                var commonMonthlySurfaces=request.Project.TransparentElements.Where(x=>x.BoundaryType==BoundaryType.OutdoorAir)
                    .Select(x=>new SurfaceOrientation(x.Id,x.AzimuthDegrees,x.TiltDegrees)).ToArray();
                outcome.Climate=new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(request.ClimateBasis,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.CadastralCommunityNumber:null,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.ElevationMetres:null,commonMonthlySurfaces));
                if(request.SiteDesignTemperature is {} design)outcome.Climate=design.Apply(outcome.Climate);
                var inputs=request.Project.UseZones.Select(z=>{
                    var d=request.HeatingDhwDefinitions.Single(x=>x.ZoneId==z.Id);
                    var id=d.DhwTopology!.GeneratorPhysicalId!;
                    var circuit=graph.Circuits.Single(c=>c.Services==IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService.DomesticHotWater&&
                        c.ScopeReferenceId==id&&c.DetailedModelId==z.Id.Value);
                    return new H5056LocalElectricDhw.Input(z,z.ResolveUsageProfile(profiles),d,
                        B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(z.ConditionedGrossFloorAreaSquareMetres),
                        new(z.Id,id,circuit.Id,d.DhwTopology.SourceId));
                }).ToArray();
                var water=H5056LocalElectricDhw.Calculate(graph,inputs,outcome.Climate.MonthlyOutdoorTemperatureCelsius.ToArray());
                outcome.H5056DhwPreBalance=new H5056DhwPreBalanceResult(water.Select(w=>w.PreBalance).ToArray(),[]);
                var byZone=transfers.ExternalBalanceTransfers.ZoneTransfers.ToDictionary(x=>x.ZoneId,x=>x);
                foreach(var z in outcome.H5056DhwPreBalance.Zones)
                    byZone[z.ZoneId]=new ZoneExternalBalanceTransfer(z.ZoneId,z.RecoverableDhwLossesKilowattHours,
                        byZone.TryGetValue(z.ZoneId,out var previous)?previous.LightingHeatGains:MonthlyValues<EnergyKWh>.Zero,z.SourceId);
                transfers=new EawPreBalanceTransfers(transfers.LightingInputs,transfers.RltAirChangeTransfers,
                    new ExternalBalanceTransfers(byZone.Values.OrderBy(x=>x.ZoneId.Value,StringComparer.Ordinal).ToArray()));
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,
                    "Exact local DHW devices and recoverable losses resolved before building demand.");
            }
            else if(request.OrdinaryDistrictEvidence is {} evidence)
            {
                H5050OrdinaryDistrictProduction.Validate(request);
                var sharedSurfaces=request.Project.TransparentElements.Where(x=>x.BoundaryType==BoundaryType.OutdoorAir)
                    .Select(x=>new SurfaceOrientation(x.Id,x.AzimuthDegrees,x.TiltDegrees)).ToArray();
                outcome.Climate=new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(request.ClimateBasis,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.CadastralCommunityNumber:null,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.ElevationMetres:null,sharedSurfaces));
                ordinaryDistrict=H5056OrdinarySharedDistrictSettlement.Prepare(request.Project,request.HeatingDhwDefinitions,profiles,outcome.Climate,evidence.Physical);
                outcome.H5056DhwPreBalance=ordinaryDistrict.Transfer;
                var postings=outcome.H5056DhwPreBalance.Zones.Select(z=>new ZoneExternalBalanceTransfer(z.ZoneId,z.RecoverableDhwLossesKilowattHours,MonthlyValues<EnergyKWh>.Zero,z.SourceId)).ToArray();
                transfers=new EawPreBalanceTransfers(transfers.LightingInputs,transfers.RltAirChangeTransfers,new ExternalBalanceTransfers(postings));
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"REF18B HF3: one common district DHW boundary.");
            }
            else if(request.SharedMonthlyPlan is not null||request.IndependentMonthlyPlantGroups is not null)
            {
                // Resolve the same climate source before B8110 for shared DHW losses;
                // retain the exact instance for the later thermal balance.
                if(request.ClimateOverride is not null || request.SiteDesignTemperature is not null || request.StopAfterBuildingDemandStage!=12)
                    throw new InvalidOperationException("REF9L-HOLD: native monthly climate and complete thermal pipeline required.");
                var sharedSurfaces=request.Project.TransparentElements.Where(x=>x.BoundaryType==BoundaryType.OutdoorAir)
                    .Select(x=>new SurfaceOrientation(x.Id,x.AzimuthDegrees,x.TiltDegrees)).ToArray();
                outcome.Climate=new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(request.ClimateBasis,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.CadastralCommunityNumber:null,
                    request.ClimateBasis==ClimateBasis.Site?request.Project.Location.ElevationMetres:null,sharedSurfaces));
                var plants=H5056SharedMonthlyPlan.PreparePlantSet(request,profiles,outcome.Climate);
                if(request.IndependentMonthlyPlantGroups is not null)
                {
                    independentGroups=plants;
                    outcome.H5056DhwPreBalance=new H5056DhwPreBalanceResult(plants.SelectMany(g=>g.PreBalance.Transfer.Zones).ToArray(),plants.SelectMany(g=>g.PreBalance.Transfer.Diagnostics).ToArray());
                }
                else
                {
                    sharedMonthly=plants.Single();
                    outcome.H5056DhwPreBalance=sharedMonthly.PreBalance.Transfer;
                }
                var byZone=transfers.ExternalBalanceTransfers.ZoneTransfers.ToDictionary(x=>x.ZoneId,x=>x);
                foreach(var z in outcome.H5056DhwPreBalance.Zones)
                    byZone[z.ZoneId]=new ZoneExternalBalanceTransfer(z.ZoneId,z.RecoverableDhwLossesKilowattHours,
                        byZone.TryGetValue(z.ZoneId,out var previous)?previous.LightingHeatGains:MonthlyValues<EnergyKWh>.Zero,z.SourceId);
                transfers=new EawPreBalanceTransfers(transfers.LightingInputs,transfers.RltAirChangeTransfers,
                    new ExternalBalanceTransfers(byZone.Values.OrderBy(x=>x.ZoneId.Value,StringComparer.Ordinal).ToArray()));
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"REF9L common DHW pre-balance; no duplicate zone equipment.");
            }
            else transfers = ResolveH5056PreBalanceTransfers(request, outcome, profiles, transfers, mixedRltThermalReplay);
            if (transfers is null) return MarkH5056Failure(outcome);

            EnterStage("H 5057 RLT pre-balance");
            transfers = ResolveH5057PreBalanceTransfers(request, outcome, profiles, transfers);
            if (transfers is null) return MarkH5057Failure(outcome);
            // REF11A: preserve the physical pre-balance receipt for independent H5050 states.
            var h5057PreBalanceForScenarios = outcome.H5057Rlt;

            var project = request.Project with { ExternalBalanceTransfers = transfers.ExternalBalanceTransfers };
            outcome.EffectiveProject = project;

            EnterStage("01 Input preparation");
            var rltVentilationIds = transfers.RltAirChangeTransfers
                .Select(x => x.VentilationId)
                .ToHashSet();
            var unresolvedNonResidentialMechanicalDefinitions = project.VentilationDefinitions
                .Where(x => x.Mode != VentilationMode.Natural
                            && (!x.MechanicalAirFlowCubicMetresPerHour.HasValue
                                || !double.IsFinite(x.MechanicalAirFlowCubicMetresPerHour.Value)
                                || x.MechanicalAirFlowCubicMetresPerHour.Value <= 0.0))
                .ToArray();
            var h5057ResolvesEveryMissingNonResidentialMechanicalAirflow =
                project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                && unresolvedNonResidentialMechanicalDefinitions.Length > 0
                && unresolvedNonResidentialMechanicalDefinitions.All(x => rltVentilationIds.Contains(x.Id));
            var validationOptions = new EawProjectValidationOptions(
                AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: h5057ResolvesEveryMissingNonResidentialMechanicalAirflow);
            var prepared = EawProjectPreparationService.Prepare(project, validationOptions);
            outcome.Prepared = prepared;
            outcome.Diagnostics.AddRange(prepared.Validation.Diagnostics);
            if (!prepared.IsReadyForCalculation || ShouldStop(request, 1)) return MarkPartial(outcome);

            EnterStage("02 Geometry");
            var geometryCalc = new B8110GeometryCalculator().Calculate(prepared);
            outcome.Diagnostics.AddRange(geometryCalc.Diagnostics);
            outcome.Geometry = geometryCalc.Result;
            if (outcome.Geometry is null || ShouldStop(request, 2)) return MarkPartial(outcome);

            EnterStage("03 Climate");
            var surfaces = H5056RenewableSpecialRoutes.EnsureSouth45Surface(
                project.TransparentElements
                    .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
                    .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
                    .Concat(request.PhotovoltaicDefinitions.SelectMany(x => x.Surfaces)
                        .Select(x => new SurfaceOrientation(x.SurfaceId, x.AzimuthDegrees, x.TiltDegrees))),
                request.HeatingDhwDefinitions);
            if (sharedMonthly is not null || independentGroups is not null || ordinaryDistrict is not null || request.CommonMonthlyHeatingSource is not null) { /* Exact climate already resolved for DHW. */ }
            else if (request.ClimateOverride is not null)
            {
                outcome.Climate = request.ClimateOverride;
                outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                    "EAW-ORCH-CLIMATE-OVERRIDE",
                    IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                    $"Explicit climate override '{request.ClimateOverride.Provenance.PackageRelease}' is active. The AT climate service was bypassed; normative status follows the override provenance."));
            }
            else
            {
                outcome.Climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
                    request.ClimateBasis,
                    request.ClimateBasis == ClimateBasis.Site ? project.Location.CadastralCommunityNumber : null,
                    request.ClimateBasis == ClimateBasis.Site ? project.Location.ElevationMetres : null,
                    surfaces));
                if (request.SiteDesignTemperature is { } design)
                    outcome.Climate = design.Apply(outcome.Climate);
            }
            if (ShouldStop(request, 3)) return MarkPartial(outcome);

            EnterStage("04 Transmission");
            var transmissionOptions = new TransmissionCalculationOptions(
                TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
                request.Policies.ThermalBridgeMethod,
                request.Policies.NegativeLinearBridgePolicy);
            var transmissionCalc = new B8110TransmissionConductanceCalculator().Calculate(prepared, outcome.Geometry!, transmissionOptions);
            outcome.Diagnostics.AddRange(transmissionCalc.Diagnostics);
            outcome.Transmission = transmissionCalc.Result;
            if (outcome.Transmission is null || ShouldStop(request, 4)) return MarkPartial(outcome);

            EnterStage("05 Ventilation");
            var ventilationOptions = new VentilationCalculationOptions(nonResidentialRltTransfers: transfers.RltAirChangeTransfers);
            var ventilationCalc = new B8110VentilationConductanceCalculator(profiles).Calculate(prepared, outcome.Geometry!, ventilationOptions);
            outcome.Diagnostics.AddRange(ventilationCalc.Diagnostics);
            outcome.Ventilation = ventilationCalc.Result;
            if (outcome.Ventilation is null || ShouldStop(request, 5)) return MarkPartial(outcome);
            var installedVentilation=outcome.Ventilation;
            if(request.ComparisonReferenceVentilation || request.ApNaturalReferenceVentilation)
                outcome.Ventilation=H5050ReferenceVentilationCalculator.Resolve(outcome.Ventilation,project,profiles,project.RegulatoryContext.BuildingCategory);

            EnterStage("06 Monthly heat transfer");
            var heatTransferCalc = new B8110MonthlyHeatLossCalculator(profiles).Calculate(
                prepared, outcome.Climate!, outcome.Transmission!, outcome.Ventilation!,
                new MonthlyHeatLossCalculationOptions(request.Policies.HeatingTransmissionPolicy, true));
            outcome.Diagnostics.AddRange(heatTransferCalc.Diagnostics);
            outcome.HeatTransfer = heatTransferCalc.Result;
            if (outcome.HeatTransfer is not null)
            {
                var annexA = H5056AnnexASurfaceHeatingCoupling.Apply(outcome.HeatTransfer, outcome.Transmission!, outcome.Climate!, request.HeatingDhwDefinitions);
                outcome.HeatTransfer = annexA.HeatTransfer;
                outcome.H5056AnnexASurfaceHeating = annexA.AnnexA;
                outcome.Diagnostics.AddRange(annexA.Diagnostics);
            }
            if (outcome.HeatTransfer is null || ShouldStop(request, 6)) return MarkPartial(outcome);

            EnterStage("07 Internal heat gains");
            var internalCalc = new B8110InternalHeatGainCalculator(profiles).Calculate(
                prepared, transfers.LightingInputs,
                new InternalHeatGainCalculationOptions(request.Policies.LightingRoomLoadFactorPolicy, true, true, request.Policies.InternalGainTimeBasis));
            outcome.Diagnostics.AddRange(internalCalc.Diagnostics);
            outcome.InternalGains = internalCalc.Result;
            if (outcome.InternalGains is null || ShouldStop(request, 7)) return MarkPartial(outcome);

            EnterStage("08 Solar heat gains");
            var solarCalc = new B8110SolarHeatGainCalculator().Calculate(
                prepared, outcome.Climate!, opaqueSolarInputs: request.OpaqueSolarInputs);
            outcome.Diagnostics.AddRange(solarCalc.Diagnostics);
            outcome.SolarGains = solarCalc.Result;
            if (outcome.SolarGains is null || ShouldStop(request, 8)) return MarkPartial(outcome);

            EnterStage("09 Total heat gains");
            var totalCalc = new B8110TotalHeatGainCalculator(profiles).Calculate(
                prepared, outcome.Climate!, outcome.Transmission!, outcome.InternalGains!, outcome.SolarGains!,
                new TotalHeatGainCalculationOptions(request.Policies.ReversedFlowGainPolicy, request.Policies.InternalGainBasis, true));
            outcome.Diagnostics.AddRange(totalCalc.Diagnostics);
            outcome.TotalGains = totalCalc.Result;
            if (outcome.TotalGains is null || ShouldStop(request, 9)) return MarkPartial(outcome);

            EnterStage("10 Thermal storage");
            var storageCalc = new B8110ThermalStorageCalculator().Calculate(prepared, outcome.Transmission!, outcome.Ventilation!);
            outcome.Diagnostics.AddRange(storageCalc.Diagnostics);
            outcome.ThermalStorage = storageCalc.Result;
            if (outcome.ThermalStorage is null || ShouldStop(request, 10)) return MarkPartial(outcome);

            EnterStage("11 Monthly demand");
            var monthlyOptions = new MonthlyDemandCalculationOptions(
                request.Policies.CoolingBalancePolicy,
                request.Policies.ZeroGainRatioPolicy,
                true,
                1e-12);
            var monthlyCalc = new B8110MonthlyDemandCalculator().Calculate(
                prepared, outcome.HeatTransfer!, outcome.TotalGains!, outcome.ThermalStorage!, monthlyOptions);
            outcome.Diagnostics.AddRange(monthlyCalc.Diagnostics);
            outcome.MonthlyDemand = monthlyCalc.Result;
            if (outcome.MonthlyDemand is not null && request.MonthlyEnergyNeedOverride is not null)
                outcome.MonthlyDemand = ApplyMonthlyEnergyNeedOverride(outcome.MonthlyDemand, project, request.MonthlyEnergyNeedOverride, outcome.Diagnostics);
            if (outcome.MonthlyDemand is null || ShouldStop(request, 11)) return MarkPartial(outcome);

            EnterStage("12 Energy indicators");
            if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
            {
                var externalOptions = new ExternalCoolingDemandCalculationOptions(
                    request.Policies.CoolingBalancePolicy,
                    request.Policies.ZeroGainRatioPolicy,
                    true,
                    1e-12,
                    ExternalCoolingScenarioDefinition.Normative,
                    AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: h5057ResolvesEveryMissingNonResidentialMechanicalAirflow);
                var externalCalc = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(
                    prepared, outcome.Climate!, outcome.Geometry!, outcome.Transmission!, outcome.SolarGains!, externalOptions);
                outcome.Diagnostics.AddRange(externalCalc.Diagnostics);
                outcome.ExternalCoolingDemand = externalCalc.Result;
                if (outcome.ExternalCoolingDemand is null) return MarkPartial(outcome);

                var indicatorCalc = new B8110EnergyIndicatorCalculator().Calculate(
                    prepared, outcome.Geometry!, outcome.Transmission!, outcome.MonthlyDemand!, outcome.ExternalCoolingDemand!);
                outcome.Diagnostics.AddRange(indicatorCalc.Diagnostics);
                outcome.EnergyIndicators = indicatorCalc.Result;
            }

            var hasErrors = outcome.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
            outcome.SetModuleStatus(
                EawNormativeModule.B8110BuildingDemand,
                hasErrors ? EawModuleExecutionState.Failed : EawModuleExecutionState.Completed,
                hasErrors ? "B 8110 pipeline completed with validation/calculation errors." : "B 8110-5 / B 8110-6-1 pipeline completed.");

            if (!hasErrors && outcome.MonthlyDemand is not null && outcome.Climate is not null)
            {
                EnterStage("H 5056 heating-period materialization");
                var h5056Periods = CalculatePreparedHeatingPeriods(outcome);
                outcome.H5056HeatingPeriods = request.ActualReferenceMethod?.ApplyPeriod(h5056Periods,request.HeatingDhwDefinitions.Single()) ?? h5056Periods;
                outcome.Diagnostics.AddRange(h5056Periods.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
            }

            // Thermal-only consumers own no generation or final-energy ledger.
            if(stopAfterHeatingPeriods) return MarkPartial(outcome);

            if(ordinaryDistrict is not null)
            {
                EnterStage("H 5056 ordinary common district settlement");
                if(hasErrors||outcome.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error)||outcome.H5056HeatingPeriods is null)
                    throw new InvalidOperationException("REF18B-HF3-HOLD: complete thermal and period inputs required.");
                var installedStorage=outcome.ThermalStorage;
                if(H5050OrdinaryDistrictProduction.IsDefaultNwgDx(request)&&request.ComparisonReferenceVentilation)
                {
                    var sizeStorage=new B8110ThermalStorageCalculator().Calculate(prepared,outcome.Transmission!,installedVentilation!);
                    if(sizeStorage.Result is null||sizeStorage.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))throw new InvalidOperationException("HF5: installed thermal storage basis unresolved");
                    installedStorage=sizeStorage.Result;
                }
                outcome.OrdinaryDistrictStates=Array.AsReadOnly(new[]{H5050OrdinaryDistrictProduction.Complete(outcome,ordinaryDistrict,profiles,installedVentilation,installedStorage)});
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"REF18B HF3: shared generator, distribution and auxiliaries settled once; explicit physical evidence.");
                return outcome;
            }
            if(independentGroups is not null)
            {
                EnterStage("H 5056 independent monthly plant group settlement");
                if(hasErrors||outcome.H5056HeatingPeriods is null)throw new InvalidOperationException("REF14B5-HOLD: complete thermal balance and heating period required.");
                outcome.IndependentMonthlyPlantSettlement=H5056IndependentMonthlyPlantGroups.Complete(independentGroups,outcome,profiles);
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,request.ComparisonReferenceVentilation?"Independent plant groups settled once with reference ventilation; comparative Ref only.":"Independent plant groups settled once; comparative Actual only.");
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,request.ComparisonReferenceVentilation?"Independent comparative Ref carrier ledger; no Zul or statutory posting.":"Mixed carrier comparative Actual; no statutory posting.");
                return outcome;
            }
            if(sharedMonthly is not null)
            {
                EnterStage("H 5056 shared monthly building settlement");
                if(hasErrors || outcome.H5056HeatingPeriods is null)
                    throw new InvalidOperationException("REF9L-HOLD: complete thermal balance and heating period required.");
                outcome.SharedMonthlyHeb=H5056SharedMonthlyPlan.CompletePlantSet(new[]{sharedMonthly},outcome.H5056HeatingPeriods).Single();
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"REF9L calculated shared actual HEB; statutory and H5050 state admission not established.");
                if(sharedMonthly.Plan.FuelCarrier is not null)
                    outcome.SharedMonthlyComparison=H5050PhysicalBoilerComparisonEnergy.CalculateShared(outcome,profiles);
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,outcome.SharedMonthlyComparison is null?"REF9L shared actual HEB only; national six-state ledger not integrated.":"REF9M comparative carrier ledger; no allowable or statutory posting.");
                return outcome;
            }

            if(request.CommonMonthlyHeatingSource is not null)
            {
                if(hasErrors||outcome.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error)||
                    outcome.H5056HeatingPeriods is null||outcome.H5057Rlt is null||outcome.MonthlyDemand is null||outcome.Climate is null)
                    throw new InvalidOperationException("EAW-COMMON-MONTHLY-THERMAL-HOLD: complete native building demand and heating periods required.");
                EnterStage("H 5057 synchronized steam CAV source and physical owner settlement");
                var verified=new H5057RltCalculator().CompleteSynchronizedSteamPostBalance(project,request.RltDefinitions,
                    outcome.H5057Rlt,outcome.MonthlyDemand,outcome.Climate,profiles,outcome.H5056HeatingPeriods);
                _=H5057OwnerMonthlyHandoff.BindCalculatedSynchronizedSteam(outcome,verified);
                outcome.Diagnostics.AddRange(verified.Result.Diagnostics.Where(d=>!outcome.Diagnostics.Contains(d)));
                outcome.SetModuleStatus(EawNormativeModule.H5057Rlt,EawModuleExecutionState.Completed,
                    "Native synchronized steam CAV air-side component source and physical owner balance verified.");
                EnterStage("H 5056 common monthly gas, local electric DHW and steam settlement");
                var scenario=request.ComparisonReferenceVentilation
                    ?(request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
                    :(request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
                var heating=H5056MonthlyHeatingGroups.CalculateR2FromCalculatedState(outcome,profiles,scenario);
                outcome.H5056HeatingDhw=heating.Result;
                outcome.CommonMonthlyHeatingGeneration=heating.Heating.Groups.Select(g=>g.Generation).ToArray();
                var signedDifferences=heating.Heating.Groups.SelectMany(g=>g.Upstream.Zones)
                    .SelectMany(z=>z.Months.Where(m=>m.ZoneResidual< -1e-8).Select(m=>FormattableString.Invariant(
                        $"{z.ZoneId}/month={m.MonthNumber}: Eq74={m.PreparedCombined:R}, Eq188={m.AhuPrepared:R}, signed balance={m.ZoneResidual:R}"))).ToArray();
                if(signedDifferences.Length>0)
                    outcome.Diagnostics.Add(new Diagnostic("EAW-H5056-COMBINED-HEAT-ALLOCATION",DiagnosticSeverity.Warning,
                        "One common boiler uses Eq74 once. Eq188 is a non-additive reference, not a physical service delivery. Signed differences retained: "+string.Join("; ",signedDifferences)));
                outcome.Diagnostics.AddRange(heating.Result.Diagnostics.Where(d=>!outcome.Diagnostics.Contains(d)));
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,
                    "Calculated native grouped heating component ledger. Recovery and national source admission remain independently required.");
                EnterStage("H 5058 common RLT-only cooling component settlement");
                var cooling=H5058CommonRltLiveBoundary.CalculateNativeComponent(outcome);
                if(!cooling.SourceInputsClosed||cooling.StatutoryAdmission)
                    throw new InvalidOperationException("EAW-COMMON-MONTHLY-COOLING-HOLD: incomplete common cooling component receipt.");
                outcome.CommonMonthlyCoolingGeneration=cooling;
                outcome.Diagnostics.AddRange(cooling.Diagnostics.Where(d=>!outcome.Diagnostics.Contains(d)));
                outcome.SetModuleStatus(EawNormativeModule.H5058Cooling,EawModuleExecutionState.Partial,
                    "Native common compressor, rejection, pump and cooling-period fan component ledger verified; final state admission remains independent.");
                EnterStage(request.ComparisonReferenceVentilation?"H 5050 native reference-ventilation installed-equipment comparison":"H 5050 native Actual carrier settlement");
                var waterHeat=heating.Result;
                var bsb=new H5050OperationalElectricityCalculator().Calculate(project,profiles);
                var carrierDiagnostics=new List<Diagnostic>();
                var baseLedger=H5050EnergyFlowFactory.Build(project,waterHeat,outcome.H5059Lighting,
                    new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:bsb,NwgBsbSourceClosed:true),
                    new double[]{31,28,31,30,31,30,31,31,30,31,30,31},carrierDiagnostics);
                if(carrierDiagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error))
                    throw new InvalidOperationException("H5050 common Actual base ledger: "+string.Join("; ",carrierDiagnostics.Select(d=>d.Code+":"+d.Message)));
                var contribution=H5058CommonRltLiveBoundary.AppendNativeComponentContribution(outcome,baseLedger.Flows);
                var ledger=baseLedger with{Flows=contribution.Flows};
                MonthlyValues<EnergyKWh> Vector(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
                var heb=Vector(m=>waterHeat.Zones.Sum(z=>z.HeatingEnergyDemandKilowattHours[m]));
                var keb=cooling.Final.MonthlyCoolingEnergyDemand;
                var lighting=Vector(m=>outcome.H5059Lighting?.Zones.Sum(z=>z.MonthlyLightingEnergyKilowattHours[m])??0);
                var candidateNote=request.ComparisonReferenceVentilation
                    ?"Reference-ventilation technical comparison on the installed common equipment with physical OFFICE gains; independent normative DHW and Zul equipment not admitted."
                    :"Calculated common Actual H5056/H5057/H5058/H5059/BSB carrier accounting; recovery and independent Ref/Zul admission remain open.";
                // The actual building-demand and technical-state indicators
                // already exist in the upstream solvers. Materialize them at
                // the same carrier boundary, not from final-energy defaults.
                var demand=outcome.MonthlyDemand!;
                var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
                var buildingState=new H5050BuildingDemandStateResult(scenario,demand.HeatingDemand,demand.CoolingDemand,
                    demand.AnnualHeatingDemandKilowattHours/area,demand.AnnualHeatingDemandKilowattHours/area,
                    demand.AnnualCoolingDemandKilowattHours/area,
                    outcome.ExternalCoolingDemand is {} externalDemand?
                        externalDemand.AnnualCoolingDemandKilowattHours/project.Building.ConditionedGrossVolumeCubicMetres:null,
                    outcome.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin,
                    outcome.Ventilation!.TotalConductanceHeating[0],null,1,1,false,true,null,
                    "Native independently calculated physical OFFICE building demand; installed-equipment reference replay is not the NWG residential analogue.");
                var technicalState=new H5050TechnicalEnergyStateResult(heb,
                    Vector(m=>waterHeat.Zones.Sum(z=>z.HeatingTechnologyEnergyDemandKilowattHours[m])),
                    keb,keb,lighting,Vector(m=>waterHeat.Zones.Sum(z=>z.Ledger.HumidificationFinalEnergyElectricity[m])));
                var metrics=H5050ScenarioMaterializer.BuildSystemFlowMetrics(demand,waterHeat,null)
                    .ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.Ordinal);
                metrics["SYS.COOLING.CORRECTED"]=Vector(m=>cooling.Branches.Sum(b=>b.Ledger.CorrectedCoolingDemand[m]));
                metrics["SYS.COOLING.RLT_ROOM_USEFUL"]=Vector(m=>cooling.Branches.Sum(b=>b.Ledger.RltRoomCooling[m]));
                metrics["SYS.COOLING.STATIC_USEFUL"]=Vector(m=>cooling.Branches.Sum(b=>b.Ledger.StaticUsefulCooling[m]));
                metrics["SYS.COOLING.UNALLOCATED"]=Vector(m=>cooling.Branches.Sum(b=>b.Ledger.UnallocatedCorrectedCooling[m]));
                var energy=new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(scenario,ledger,heb,keb,lighting,bsb,
                    area,false,candidateNote,buildingState,technicalState){SystemFlowMetrics=metrics});
                static bool CloseEnergy(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-10*Math.Abs(b);
                var boiler=outcome.CommonMonthlyHeatingGeneration!.Single();
                for(int m=0;m<12;m++)
                {
                    double Service(H5050EnergyUse use)=>ledger.Flows.Where(f=>f.Use==use&&!f.IsExport).Sum(f=>f.EnergyKilowattHours[m]);
                    var steam=waterHeat.Zones.Sum(z=>z.Ledger.HumidificationFinalEnergyElectricity[m]);
                    var imports=ledger.Flows.Where(f=>!f.IsExport).ToArray();
                    if(ledger.Flows.Any(f=>f.IsExport||f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))||
                        !CloseEnergy(Service(H5050EnergyUse.SpaceHeating),boiler.GasFuel[m])||
                        !CloseEnergy(Service(H5050EnergyUse.DomesticHotWater),waterHeat.Zones.Sum(z=>z.Ledger.GenerationFinalEnergyElectricityDhw[m]))||
                        !CloseEnergy(Service(H5050EnergyUse.HeatingAuxiliary),waterHeat.Zones.Sum(z=>z.Ledger.AuxiliaryEnergyHeating[m]+z.Ledger.AuxiliaryEnergyDhw[m]-z.Ledger.VentilationFanAuxiliaryElectricity[m]))||
                        !CloseEnergy(Service(H5050EnergyUse.Ventilation),outcome.H5057Rlt!.FanFinalEnergyHeating[m]+outcome.H5057Rlt.FanFinalEnergyCooling[m])||
                        !CloseEnergy(Service(H5050EnergyUse.Humidification),steam)||
                        !CloseEnergy(Service(H5050EnergyUse.Cooling),cooling.ServiceEnergy.CoolingElectricity[m])||
                        !CloseEnergy(Service(H5050EnergyUse.Lighting),lighting[m])||!CloseEnergy(Service(H5050EnergyUse.OperationalElectricity),bsb[m])||
                        !CloseEnergy(energy.FinalEnergyDemand[m],heb[m]+keb[m]+lighting[m]+bsb[m])||
                        !CloseEnergy(energy.FinalEnergyDemand[m],imports.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[m]))||
                        !CloseEnergy(energy.PrimaryEnergyDemand[m],imports.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal)))
                        throw new InvalidOperationException($"H5050 common Actual service/carrier conservation failed: {scenario}, month {m+1}");
                }
                if(request.ComparisonReferenceVentilation)outcome.CommonMonthlyReferenceEnergy=energy;
                else outcome.CommonMonthlyActualEnergy=energy;
                outcome.Diagnostics.AddRange(carrierDiagnostics.Where(d=>!outcome.Diagnostics.Contains(d)));
                // Do not call the old exclusive-zone or AP route, or infer
                // complete H5050 admission from component receipts.
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                    "Common monthly heating, ventilation and cooling components calculated; independent state and recovery closure not established.");
                outcome.Diagnostics.Add(new Diagnostic("EAW-COMMON-MONTHLY-SETTLEMENT-HOLD",DiagnosticSeverity.Error,
                    "Native H5057, H5056 and H5058 component calculations executed; complete recovery and independent H5050 six-state admission required."));
                return outcome;
            }

            if (!hasErrors && outcome.H5057Rlt is not null)
            {
                EnterStage("H 5057 RLT post-balance");
                var periodSchedules = actualReferenceContext is not null && !request.CatalogActualServicesOnly
                    ? H5056ActualReferenceIntegration.FanSchedules(outcome,profiles)
                    : outcome.H5056HeatingPeriods is null ? null
                    : H5056H5057PeriodCoupling.BuildSchedules(project, outcome.H5056HeatingPeriods, profiles, request.RltDefinitions);
                if(request.CatalogActualServicesOnly && periodSchedules is not null)
                {
                    foreach(var rd in request.RltDefinitions)
                    {
                        var ventilationDefinition=project.VentilationDefinitions.Single(v=>v.Id==rd.VentilationId);
                        if(!ventilationDefinition.NightVentilationAvailable)continue;
                        foreach(var servedZoneId in ventilationDefinition.ZoneIds)
                        {
                        var period=periodSchedules.SingleOrDefault(p=>p.ZoneId==servedZoneId);
                        if(period is not {SourceInputsClosed:true,HeatingDays:not null})continue;
                        var available=period.CalendarDays.Zip(period.HeatingDays,(d,h)=>d-h).ToArray();
                        if(rd.MonthlyNightVentilationDays is {} days)H5057NightCalendarBoundary.ValidateDeclared(days,available,period.CalendarDays);
                        else
                        {
                            var night=H5057NightCalendarBoundary.Resolve(outcome.MonthlyDemand!.Zones.Single(z=>z.ZoneId==period.ZoneId).CoolingDemand.ToArray(),available,period.CalendarDays);
                            outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic("REF9T_RLT_NIGHT_CALENDAR_OPEN",IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                                $"Eq.(5) candidate: {night.State}; annual demand={night.AnnualDemand:R} kWh; eligible demand={night.EligibleDemand:R} kWh. No candidate inserted into completed prebalance.",period.ZoneId.Value));
                        }
                        }
                    }
                }
                var h5057 = new H5057RltCalculator().CompletePostBalance(
                    project, request.RltDefinitions, outcome.H5057Rlt, outcome.MonthlyDemand!, outcome.Climate!, profiles, periodSchedules);
                outcome.H5057Rlt = h5057;
                outcome.Diagnostics.AddRange(h5057.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                var h5057Errors = h5057.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
                outcome.SetModuleStatus(EawNormativeModule.H5057Rlt,
                    h5057Errors ? EawModuleExecutionState.Failed : h5057.SourceSurfaceClosed ? EawModuleExecutionState.Completed : EawModuleExecutionState.Partial,
                    h5057Errors ? "H 5057 post-balance failed." : H5057NormativeCoverage.ClaimBoundary);
            }

            if(request.GroupedNwgNetworkEvidence is {} nwgEvidence)
            {
                if(outcome.Diagnostics.Any(d=>d.Code=="EAW-HF11-AHU-PREBALANCE-ONLY"))
                {
                    EnterStage("H 5057 grouped NWG non-posting service boundary");
                    if(!hasErrors&&outcome.H5057Rlt is not null&&outcome.H5056HeatingPeriods is not null&&outcome.MonthlyDemand is not null&&outcome.Climate is not null)
                        {
                        outcome.AhuMonthlyHandoff=H5057OwnerMonthlyHandoff.Calculate(request,outcome.H5057Rlt);
                        outcome.GroupedRltDiagnostic=H5057MixedNwgBoundary.Build(request,outcome);
                        // The callback cannot execute beyond B8110 stage 11. It is private to this
                        // already validated grouped route and retains its exact common DHW evidence.
                        outcome.GroupedRltDiagnostic=outcome.GroupedRltDiagnostic with {
                            CoupledVvs=H5057MixedVvsCoupling.Run(request,outcome,
                                r=>CalculateCore(r,cancellationToken,null,false,true),cancellationToken),
                            HistoricalRecovery=H5057HistoricalValidationRecovery.Recover(request,
                                r=>CalculateCore(r,cancellationToken,null,false,true),cancellationToken)};
                    }
                    outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"Common AHU service boundaries remain source-open; no shared generation assessed.");
                    outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"Non-posting mixed RLT diagnostic; no statutory energy.");
                    outcome.Diagnostics.Add(new Diagnostic("EAW-HF11-MIXED-RLT-HOLD",DiagnosticSeverity.Error,"Common AHU source closure required before shared generator or H5050 execution."));
                    return outcome;
                }
                EnterStage("H 5056 grouped NWG graph-bound building settlement");
                if(hasErrors||outcome.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error)||outcome.H5056DhwPreBalance is not {IsCalculated:true}||outcome.H5056HeatingPeriods is null||outcome.MonthlyDemand is null||outcome.Transmission is null||outcome.Ventilation is null||outcome.Climate is null)
                    throw new InvalidOperationException("EAW-HF8-THERMAL-HOLD: complete original thermal, period and local prebalance receipts required.");
                var nativeInputs=project.UseZones.Select(zone=>new H5056NativeNwgUpstream.ZoneInput(zone,zone.ResolveUsageProfile(profiles),
                    request.HeatingDhwDefinitions.Single(d=>d.ZoneId==zone.Id),outcome.H5056DhwPreBalance.Zones.Single(z=>z.ZoneId==zone.Id),
                    outcome.MonthlyDemand.Zones.Single(z=>z.ZoneId==zone.Id),outcome.H5056HeatingPeriods.Zones.Single(z=>z.ZoneId==zone.Id),
                    outcome.Transmission.Zones.Single(z=>z.ZoneId==zone.Id).TotalTransmissionConductanceHeatingWattsPerKelvin,
                    outcome.Ventilation.Zones.Single(z=>z.ZoneId==zone.Id).TotalConductanceHeating,null,null)).ToArray();
                outcome.GroupedNwgSettlement=H5056CanonicalNwgNetwork.Calculate(request.GroupedCanonicalGraph!,nativeInputs,outcome.Climate,nwgEvidence);
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"Graph-bound native shared NWG local-network settlement; no statutory admission.");
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"Shared NWG component receipt only. H5050 carrier mapping and recovery feedback remain open.");
                return outcome;
            }

            // Shared H5057 fan candidates are diagnostic only. Never hand source-open
            // common equipment to downstream heating, cooling or carrier settlement.
            if(request.RltDefinitions.Any(d=>d.SharedFanOwner is not null))
            {
                // Inner coupled solves stop at stage 11. Never overwrite the uncoupled
                // building result or post provisional service energy to H505x.
                if(!hasErrors&&request.RltDefinitions.Count>=2&&request.RltDefinitions.All(d=>d.SharedFanOwner is not null&&d.SystemKind==H5057SystemKind.VariableVolumeProcess))
                {
                    try
                    {
                        outcome.SharedVvsCoupling=H5057VvsCoupledDiagnostic.RunSharedReference(request,cancellationToken:cancellationToken);
                        var shared=outcome.SharedVvsCoupling;
                        if(request.CoolingDefinitions.Count>0)
                        {
                            try
                            {
                                outcome.SharedCoolingAllocation=H5058SharedRltBinding.Calculate(request,shared,outcome.H5057Rlt!);
                                outcome.SetModuleStatus(EawNormativeModule.H5058Cooling,EawModuleExecutionState.Partial,
                                    outcome.SharedCoolingAllocation.Auxiliary is null ? "Common H5058 Eq.1-25 on converged reference loads; auxiliaries and final posting held." : "Common H5058 Eq.1-64 candidate; period, capacity and final posting held.");
                            }
                            catch(ArgumentException ex){outcome.Diagnostics.Add(new Diagnostic("HF2B_SHARED_COOLING_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                            catch(InvalidOperationException ex){outcome.Diagnostics.Add(new Diagnostic("HF2B_SHARED_COOLING_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                        }
                        outcome.SharedServiceHandoff=H505xSharedServiceHandoff.Build(request,shared,outcome.H5057Rlt!,outcome.SharedCoolingAllocation);
                        // Automatically evaluate the separate equipment-gain fixed point only from
                        // an exclusive source-derived deferred installation. Preserve baseline H505x
                        // and the mandatory downstream gate; never substitute this comparison.
                        if(request.SharedHeatingPhysicalSource is not null && outcome.SharedServiceHandoff.UpstreamHeating is {PartitionCompatible:true} recoverySeed)
                        {
                            try
                            {
                                outcome.SharedRecoveryFeedback=H505xSharedRecoveryFeedback.Calculate(request,outcome.H5057Rlt!,recoverySeed,cancellationToken);
                                outcome.Diagnostics.Add(new Diagnostic("HF6_SHARED_RECOVERY_COMPARISON_HOLD",DiagnosticSeverity.Warning,string.Join("; ",outcome.SharedRecoveryFeedback.Blockers)));
                            }
                            catch(ArgumentException ex){outcome.Diagnostics.Add(new Diagnostic("HF6_SHARED_RECOVERY_SOURCE_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                            catch(InvalidOperationException ex){outcome.Diagnostics.Add(new Diagnostic("HF6_SHARED_RECOVERY_SOURCE_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                        }

                        outcome.Diagnostics.Add(new Diagnostic("HF2C_SHARED_SETTLEMENT_HOLD",DiagnosticSeverity.Warning,
                            string.Join("; ",outcome.SharedServiceHandoff.Blockers)));
                        outcome.Diagnostics.Add(new Diagnostic("HF3_HF2_SHARED_VVS_NONPOSTING",DiagnosticSeverity.Warning,
                            $"Shared VVS reference receipt: converged={shared.Converged}; periodLoadsCompatible={shared.PeriodLoadsCompatible}; treatmentAvailable={shared.TreatmentMonths is not null}. Original fixed-flow postbalance remains comparison only; H5056/H5058/H5050 posting held."));
                    }
                    catch(ArgumentException ex){outcome.Diagnostics.Add(new Diagnostic("HF3_HF2_SHARED_VVS_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                    catch(InvalidOperationException ex){outcome.Diagnostics.Add(new Diagnostic("HF3_HF2_SHARED_VVS_INPUT_HOLD",DiagnosticSeverity.Warning,ex.Message));}
                }
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                    "HF2A HF1 common fan candidate; shared air treatment and statutory carrier settlement remain open.");
                outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic("HF2A_HF1_DOWNSTREAM_HOLD",
                    IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error,
                    "Common RLT fan candidate is non-posting; downstream statutory equipment settlement blocked."));
                return outcome;
            }

            // Derived calendars belong to this independently solved thermal state only.
            // Do not hand a comparative potential or a state-specific calendar to the six-state
            // materializer as an installed calendar. Strict state-specific H5050 wiring is open.
            if(request.RltDefinitions.Any(d=>d.IsCoupledNightCalendar||d.IsComparativeNightCalendar))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                    "REF11C coupled night actual-state calculation; independent H5050 climate/reference calendar materialization not yet admitted.");
                outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic("REF11C_NIGHT_STATE_SCOPE_HOLD",
                    IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                    "State-specific coupled night calendar retained at the H5057 boundary; no downstream statutory or comparative energy posting from source-open calendar."));
                return outcome;
            }

            if(actualReferenceContext?.HourlyDiagnosticSolar==true)
                actualReferenceContext=(actualReferenceContext with {SolarFanOperatingDays=H5050IndependentHeatingMonthDiagnostic.Calculate(outcome,profiles).Zones.Single().CalendarHeatingDays}).Validate();
            if(actualReferenceContext is not null && H5056ActualReferenceMethod.IsInfrared(request.HeatingDhwDefinitions.Single()))
            {
                var zone=project.UseZones.Single(); var lc=outcome.Geometry!.CharacteristicLengthMetres;
                var annual=outcome.H5056HeatingPeriods!.Zones.Single().Months.Sum(m=>m.UsefulHeatingDemandForMonthStateKilowattHours)/project.Building.ConditionedGrossFloorAreaSquareMetres;
                if(zone.ConstructionMassClass!=ConstructionMassClass.Light || lc<=0 || annual>10*(1+3/lc)) throw new InvalidOperationException("REF7B: Table38 first band/light construction required.");
                actualReferenceContext=(actualReferenceContext with {DiagnosticInfraredCorrectionFactor=0.93}).Validate();
            }
            if (!hasErrors && outcome.H5056DhwPreBalance is { Zones.Count: > 0 })
            {
                EnterStage("H 5056 Heating & DHW systems");
                var nativeScenario=request.ClimateBasis==ClimateBasis.Site
                    ? H5050ScenarioKind.RealSiteClimate : H5050ScenarioKind.RealReferenceClimate;
                var physicalStorage=request.ActivateNativeEn48InNationalCalculate
                    ? request.ResolveUnifiedStorageEvidence(request.ClimateBasis) : null;
                var nationalDefinitions=request.ActivateNativeEn48InNationalCalculate
                    ? request.HeatingDhwDefinitions.Select(x=>x with {
                        ReconcilePositiveH5050DemandWithZeroHeatingFraction=true }).ToArray()
                    : request.HeatingDhwDefinitions;
                var nativeSources=H5056En48Activation.Resolve(
                    request.ActivateNativeEn48InNationalCalculate,
                    request.NativeEn48HeatingCandidates,nativeScenario,nationalDefinitions,
                    outcome.H5056DhwPreBalance,request,physicalStorage);
                var h5056 = new H5056HeatingDhwCalculator().CompleteSystemCalculation(
                    project, nationalDefinitions, outcome.H5056DhwPreBalance, outcome.MonthlyDemand!, H5056ActualReferenceIntegration.HeatingClimate(outcome.Climate!,request.ActualReferenceMethod), profiles,
                    outcome.H5056HeatingPeriods, outcome.Transmission, outcome.Ventilation,
                    rlt: outcome.H5057Rlt, rltDefinitions: request.RltDefinitions,
                    renewablePostings: request.ResolveNativeSolarThermalPostings(request.ClimateBasis),
                    en48GenerationSources:nativeSources, executionContext:actualReferenceContext);
                if(nationalDefinitions.Any(d=>d.AnnexCProjectPlant is not null))
                    h5056=H5056AnnexCProjectIntegration.Close(outcome,profiles,actualReferenceContext!,h5056,cancellationToken);
                if(actualReferenceContext?.DiagnosticContinuousTwoPipe==true)
                    h5056=H5056ActualReferenceIntegration.CloseTwoPipe(outcome,profiles,actualReferenceContext,h5056,cancellationToken);
                h5056 = H5056RltCoupling.Apply(h5056, outcome.H5057Rlt, request.RltDefinitions);
                H5056En48Activation.VerifyH5056(h5056,nativeSources);
                if(actualReferenceContext is not null && outcome.AnnexCProjectClosure is null)
                    h5056=h5056 with {Zones=h5056.Zones.Select(z=>z with {ExecutionProfileId=H5056ActualReferenceMethod.ProfileId,
                        CompleteHeatingEnergyDemandCalculated=false, ValidationCaseNumericallyAccepted=false, Readiness=z.Readiness.WithRuntimeEvidence(false,true)}).ToArray()};
                if(actualReferenceContext is not null && H5056ActualReferenceMethod.UsesLocalServiceCalendar(request.HeatingDhwDefinitions.Single()) && h5056.Zones.Count==1)
                    outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic("REF7C_COMPARISON_INTERNAL_FAN_POSTING", IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                        "Reference-compatible local service calculation includes its historical fan electricity within H5056 auxiliary energy. No independent H5057 fan claim or additional fan posting is admitted."));
                outcome.H5056HeatingDhw = h5056;
                outcome.Diagnostics.AddRange(h5056.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                var h5056Errors = h5056.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
                outcome.SetModuleStatus(
                    EawNormativeModule.H5056HeatingAndDhw,
                    h5056Errors ? EawModuleExecutionState.Failed :
                    h5056.CompleteHeatingEnergyDemandCalculated ? EawModuleExecutionState.Completed : EawModuleExecutionState.Partial,
                    h5056Errors
                        ? "H 5056-1 full system calculation failed."
                        : h5056.H5056_2NumericallyAccepted
                            ? "H 5056-1 source calculation completed and the selected H 5056-2 validation cases are numerically accepted."
                            : "H 5056-1 source calculation completed. H 5056-2 numerical acceptance remains an independent release gate and is not inferred from source coverage.");
            }

            if(outcome.AnnexCProjectClosure is not null)
            {
                var plant = request.HeatingDhwDefinitions.Single().AnnexCProjectPlant!;
                if (!materializeAnnexCNationalPair || plant.NationalSupplyClass is null)
                {
                    outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                        "REF8D coupled Annex C project HEB comparison; no statutory H5050 posting.");
                    return outcome;
                }
                EnterStage("H 5050 Annex C actual RK/SK posting");
                // Re-run the same installed physical plant from the original project for the
                // other climate. Never inherit the converged recovery transfer of this run.
                var otherBasis = request.ClimateBasis == ClimateBasis.Reference ? ClimateBasis.Site : ClimateBasis.Reference;
                var other = CalculateCore(request with {ClimateBasis=otherBasis}, cancellationToken, null, false);
                if (other.Exception is not null || other.AnnexCProjectClosure is null)
                    throw new InvalidOperationException("REF8E: independent second-climate calculation failed.",other.Exception);
                outcome.CommitFinalEnergy(H5050ScenarioMaterializer.MaterializeAnnexCActualPair(outcome,other,profiles));
                outcome.Diagnostics.AddRange(outcome.H5050FinalEnergy!.Diagnostics);
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                    "REF8E: both actual states posted; independent reference ventilation/allowable states and statutory admission remain open.");
                return outcome;
            }
            if (actualReferenceContext is not null && !request.CatalogActualServicesOnly)
            {
                // No statutory national aggregate may silently mix the comparison convention with a printed-method scenario set.
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
                    "REF7 actual H5056 comparison computed; H5050 statutory posting is not admitted.");
                outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic("REF7_ACTUAL_COMPARISON_NONSTATUTORY",
                    IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,"Reference-compatible H5056 method; not an approved replacement of printed Eq.62-63 or a statutory H5050 result."));
                return outcome;
            }
            if (!hasErrors && outcome.Geometry is not null && outcome.MonthlyDemand is not null)
            {
                EnterStage("H 5058 Cooling systems");
                var coolingCapacity = new H5058AnnexACapacityResolver().Resolve(
                    project, request.CoolingDefinitions, outcome.Transmission!, outcome.Ventilation!, outcome.ThermalStorage!, H5057H5058ApEquivalentBoundary.LightingForCapacity(request,outcome.H5059Lighting), profiles);
                outcome.Diagnostics.AddRange(coolingCapacity.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                var h5058 = new H5058CoolingCalculator().Calculate(project, coolingCapacity.ResolvedDefinitions, outcome.MonthlyDemand, outcome.H5057Rlt, outcome.H5056HeatingDhw);
                var annexBAdditional = H5056AnnexBAbsorptionFeedbackCalculator.BuildAdditionalGenerationHeat(h5058);
                if (annexBAdditional.Count > 0 && request.ActivateNativeEn48InNationalCalculate &&
                    request.NativeEn48HeatingCandidates.Any(c => c.Scenario == (request.ClimateBasis == ClimateBasis.Site
                        ? H5050ScenarioKind.RealSiteClimate : H5050ScenarioKind.RealReferenceClimate)))
                    throw new InvalidOperationException("EN48-6F4R3-ABSORPTION_FEEDBACK_HOLD: must replay H5056 with the same source and complete cooling generation coupling");
                if (annexBAdditional.Count > 0 && (outcome.H5056HeatingDhw is null || outcome.H5056DhwPreBalance is not { Zones.Count: > 0 }))
                    throw new InvalidOperationException("EAW-H5056-ANNEXB-001: absorption feedback requires a baseline H5056 calculation.");
                if (annexBAdditional.Count > 0 && outcome.H5056HeatingDhw is not null && outcome.H5056DhwPreBalance is { Zones.Count: > 0 })
                {
                    var annexBRerun = new H5056HeatingDhwCalculator().CompleteSystemCalculation(
                        project, request.HeatingDhwDefinitions, outcome.H5056DhwPreBalance, outcome.MonthlyDemand!, H5056ActualReferenceIntegration.HeatingClimate(outcome.Climate!,request.ActualReferenceMethod), profiles,
                        outcome.H5056HeatingPeriods, outcome.Transmission, outcome.Ventilation,
                        rlt: outcome.H5057Rlt, rltDefinitions: request.RltDefinitions,
                        annexBAdditionalGenerationHeat: annexBAdditional, executionContext:request.CatalogActualServicesOnly?actualReferenceContext:null,
                        renewablePostings: request.ResolveNativeSolarThermalPostings(request.ClimateBasis));
                    annexBRerun = H5056RltCoupling.Apply(annexBRerun, outcome.H5057Rlt, request.RltDefinitions);
                    if(request.CatalogActualServicesOnly && (annexBRerun.Zones.Count!=1 || annexBRerun.Diagnostics.Any(x=>x.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)))
                        throw new InvalidOperationException("REF9T: same-context Annex B second pass failed: "+string.Join("; ",annexBRerun.Diagnostics.Select(x=>x.Message)));
                    var annexB = H5056AnnexBAbsorptionFeedbackCalculator.Apply(outcome.H5056HeatingDhw, annexBRerun, h5058);
                    outcome.H5056AnnexBAbsorptionFeedback = annexB.Feedback;
                    h5058 = annexB.Cooling;
                    outcome.Diagnostics.AddRange(annexB.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                }
                outcome.H5058Cooling = h5058;
                outcome.Diagnostics.AddRange(h5058.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                var h5058Errors = h5058.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
                outcome.SetModuleStatus(EawNormativeModule.H5058Cooling,
                    h5058Errors ? EawModuleExecutionState.Failed : h5058.SourceSurfaceClosed ? EawModuleExecutionState.Completed : EawModuleExecutionState.Partial,
                    h5058Errors ? "H 5058 cooling-system calculation failed." : H5058NormativeCoverage.ClaimBoundary);

                if(request.CatalogActualServicesOnly)
                {
                    EnterStage("H 5050 actual service comparison");
                    if(annexBAdditional.Count>0 && outcome.H5056AnnexBAbsorptionFeedback is not {Applies:true})throw new InvalidOperationException("REF9T: shared absorption feedback receipt missing.");
                    var scenario=H5050CatalogComparisonEnergy.Actual(outcome);
                    outcome.CommitFinalEnergy(new H5050Result(project.RegulatoryContext.BuildingCategory,project.Building.ConditionedGrossFloorAreaSquareMetres,
                        outcome.Geometry.CharacteristicLengthMetres,new[]{scenario},Array.Empty<H5050RequirementResult>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),false,false)
                        {ExecutionProfileId=H5050CatalogComparisonEnergy.OfficeServicesProfileId});
                    outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,"REF9S comparative actual services; no independent Ref/Zul or statutory admission.");
                    return outcome;
                }
                EnterStage("H 5050 six-scenario final aggregation");
                var originalH5050 = new H5050ScenarioMaterializer().Materialize(
                    request, project, outcome.Geometry, outcome.H5059Lighting,
                    outcome.H5056DhwPreBalance, h5057PreBalanceForScenarios, profiles, repository, coolingCapacity.ResolvedDefinitions);
                // PV/storage alone must not require a fictitious wind turbine. Keep the
                // statutory OIB ledger unchanged; publish the separate physical dispatch.
                var pvBatteryOnly = request.NativeWindElectricalCandidates.Count == 0 && request.NativeHourlyElectricalBusEvidence.Count > 0;
                var h5050 = pvBatteryOnly ? originalH5050 : UnifiedWindPvChpElectricalBus.Apply(originalH5050,
                    request.NativeWindElectricalCandidates, request.NativeElectricalBusEvidence,
                    request.NativeHourlyElectricalBusEvidence);
                if (pvBatteryOnly)
                    outcome.HourlyWindPvChpElectricalDispatch = H5050NativePvBatteryDispatch.Calculate(h5050,
                        request.NativeElectricalBusEvidence,request.NativeHourlyElectricalBusEvidence);
                else if (request.NativeHourlyElectricalBusEvidence.Count > 0)
                {
                    // Stage6G3 must have first bound monthly EN410, H5056 PV/CHP and
                    // the SITE/REFERENCE bus. R1 then checks true hourly dispatch.
                    outcome.HourlyWindPvChpElectricalDispatch = request.NativeHourlyElectricalBusEvidence
                        .Select(hourly =>
                        {
                            var scenario = h5050.Scenarios.Single(x => x.Scenario == hourly.Scenario);
                            var bound = scenario.UnifiedWindPvChpPhysicalBus
                                ?? throw new InvalidOperationException("EN410-6G3R1-BUS_MISSING");
                            var meter = request.NativeElectricalBusEvidence.Single(x => x.Scenario == hourly.Scenario).BoundaryMeterMonths;
                            return HourlyElectricalDispatch.Calculate(bound, hourly, meter);
                        }).ToArray();
                }
                // Stage 7.2R6: frozen physical pumps + actual source-hour outputs.
                // Fail closed if Zone Manager hardware exists without source runs.
                // Never synthesize hourly H505x data from annual/monthly inputs.
                var effectiveThermalPlans=request.NativeSharedThermalServicePlansByClimate;
                var effectivePumpBindings=request.NativePumpH5050Bindings;
                var effectivePumpSourceHours=request.NativePumpHourlySources;
                var sourceOperatingPoints=request.NativeHourlyPumpOperatingPoints;
                if(request.NativeHourlyCircuitSourceYears.Count>0 ||
                    request.NativeHourlyPumpThermalRoutings.Count>0)
                {
                    if(effectiveThermalPlans.Count>0 || sourceOperatingPoints.Count>0 ||
                        effectivePumpSourceHours.Count>0)
                        throw new InvalidOperationException("EN15316-STAGE72R9-MULTIPLE_HOURLY_THERMAL_SOURCE_OWNERS");
                    outcome.NativeHourlyCircuitGenerationAudit=
                        NativeHourlyCircuitGenerator.Generate(
                            request.NativeFrozenPumps,request.NativePumpHydraulicControls,
                            request.NativeCircuitHydraulicControls,
                            request.NativeHourlyPumpThermalRoutings,
                            request.NativeHourlyCircuitSourceYears);
                    if(outcome.NativeHourlyCircuitGenerationAudit.Complete)
                    {
                        effectiveThermalPlans=outcome.NativeHourlyCircuitGenerationAudit.Plans;
                        sourceOperatingPoints=outcome.NativeHourlyCircuitGenerationAudit.HydraulicOperatingPoints;
                    }
                }
                if(outcome.NativeHourlyCircuitGenerationAudit is null &&
                    (request.NativePumpHydraulicControls.Count>0 ||
                    request.NativeCircuitHydraulicControls.Count>0))
                {
                    if(sourceOperatingPoints.Count>0 || effectivePumpSourceHours.Count>0)
                        throw new InvalidOperationException("EN15316-STAGE72R8-MULTIPLE_PUMP_SOURCE_OWNERS");
                    outcome.NativeHourlyPumpSolverAudit=NativeHourlyHydraulicSolver.Solve(
                        request.NativeFrozenPumps,request.NativePumpHydraulicControls,
                        request.NativeCircuitHydraulicControls,effectiveThermalPlans);
                    sourceOperatingPoints=outcome.NativeHourlyPumpSolverAudit.Points;
                }
                if(sourceOperatingPoints.Count>0)
                {
                    if(effectivePumpSourceHours.Count>0)
                        throw new InvalidOperationException("EN15316-STAGE72R7-DUPLICATE_HOURLY_PUMP_SOURCE_OWNER");
                    outcome.NativeHourlyPumpHydraulicAudit=NativeHourlyHydraulicAdapter.Produce(
                        request.NativeFrozenPumps,sourceOperatingPoints,
                        effectiveThermalPlans);
                    effectivePumpSourceHours=outcome.NativeHourlyPumpHydraulicAudit.Sources;
                }
                if(request.NativeFrozenPumps.Count>0 || effectivePumpSourceHours.Count>0)
                {
                    outcome.NativePumpSourceAudit=NativePumpSourceClosure.Bind(
                        request.NativeFrozenPumps,effectivePumpSourceHours,
                        effectiveThermalPlans,h5050);
                    if(outcome.NativePumpSourceAudit.SourceHourlyClosure)
                    {
                        effectiveThermalPlans=outcome.NativePumpSourceAudit.SourceDrivenPlans;
                        // Do not overwrite independently provided bindings or add
                        // native H5050 electric demand. Exact native source evidence
                        // is required before automatic identity admission.
                        if(effectivePumpBindings.Count==0)
                            effectivePumpBindings=outcome.NativePumpSourceAudit.NativeBindings;
                        else if(outcome.NativePumpSourceAudit.NativeBindings.Count>0)
                            throw new InvalidOperationException("EN15316-STAGE72R6-AMBIGUOUS_PUMP_BINDING_OWNER");
                    }
                }
                // R13: source-exact shared generator/storage graph; may be selected
                // by standard Calculate, but NEVER synthesizes generator/storage
                // hours from monthly H5056 or posts energy a second time.
                if(request.NativeR13HvacGraph is not null || request.NativeR13HvacSourceYears.Count>0)
                {
                    outcome.NativeR13HvacGraphAudit=NativeHvacGraph.TryAudit(
                        request.NativeR13HvacGraph,request.NativeR13HvacSourceYears,
                        effectiveThermalPlans);
                    if(!outcome.NativeR13HvacGraphAudit.PhysicalGraphClosed)
                        outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                            "EN15316-STAGE72R13-GRAPH-HOLD",
                            IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                            "Frozen hourly HVAC graph not physically closed: "+
                                string.Join("; ",outcome.NativeR13HvacGraphAudit.Blockers)));
                }
                if(request.NativeR14DirectGenerationStatus is { } nativeR14Status)
                {
                    // Physical dispatch is NOT a national H5050 fuel/electric posting.
                    outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                        "EN15316-STAGE72R14-PRODUCTION-H5050-HOLD",
                        IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                        "Native direct source generation: "+nativeR14Status));
                }
                if(request.NativeR15SharedStorageDispatchStatus is { } storageStatus)
                {
                    outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                        "EN15316-STAGE72R15-STORAGE-H5050-HOLD",
                        IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                        "Native shared generator-storage physical dispatch (non-posting): "+storageStatus));
                }
                // Audit executed source-specific heat/cold/electrical evidence before
                // publishing H5050. This does not post energy or confer approval.
                if (request.NativeUnifiedStorageEvidenceByClimate.Count>0 ||
                    outcome.HourlyWindPvChpElectricalDispatch.Count>0 ||
                    effectiveThermalPlans.Count>0)
                    outcome.IntegratedPhysicalAudit = IntegratedPhysicalClosureAudit.Audit(
                        request.NativeUnifiedStorageEvidenceByClimate,
                        outcome.HourlyWindPvChpElectricalDispatch,
                        effectiveThermalPlans);
                if (effectiveThermalPlans.Count>0)
                    outcome.UnifiedComplementaryEnergyLedger = UnifiedComplementaryCalculation.Bind(
                        outcome.IntegratedPhysicalAudit ?? throw new InvalidOperationException("EN15316-STAGE72R1-AUDIT_MISSING"),
                        effectiveThermalPlans,
                        outcome.H5056HeatingDhw,outcome.H5058Cooling,h5050,request.ClimateBasis);
                if(effectivePumpBindings.Count>0 &&
                    effectiveThermalPlans.Count==0)
                    throw new InvalidOperationException("EN15316-STAGE72R4-PUMP_BINDINGS_WITHOUT_PHYSICAL_PLANS");
                if (effectiveThermalPlans.Count>0)
                    outcome.PhysicalPumpOwnershipAudit = PumpOwnershipClosure.Audit(
                        outcome.IntegratedPhysicalAudit ?? throw new InvalidOperationException("EN15316-STAGE72R4-AUDIT_MISSING"),
                        h5050,effectivePumpBindings);
                // Combine native verified pump identities with independently
                // supplied non-pump device bindings. Never manufacture a fan or
                // generator-auxiliary DeviceId from an aggregate national row.
                var r6Devices=outcome.NativePumpSourceAudit is {SourceHourlyClosure:true}
                    ? outcome.NativePumpSourceAudit.NativeBindings.Select(x=>
                        new CompleteElectricalDeviceOwnership.FrozenDeviceBinding(
                            x.Climate,x.PumpId,
                            CompleteElectricalDeviceOwnership.ElectricalDeviceKind.Pump,
                            x.NativeSourceComponentPath,x.FrozenTopologyEvidence,
                            x.IndependentDeviceIdentityEvidence)).ToArray()
                    : Array.Empty<CompleteElectricalDeviceOwnership.FrozenDeviceBinding>();
                var explicitDevices=request.NativeElectricDeviceBindings;
                if(r6Devices.Length>0 || explicitDevices.Count>0)
                {
                    if(outcome.IntegratedPhysicalAudit is null)
                        throw new InvalidOperationException("EN15316-STAGE72R5-NO_PHYSICAL_PUMP_PLAN");
                    var autoByKey=r6Devices.ToDictionary(x=>(x.Climate,x.DeviceId));
                    foreach(var x in explicitDevices)
                        if(autoByKey.TryGetValue((x.Climate,x.DeviceId),out var known) && x!=known)
                            throw new InvalidOperationException("EN15316-STAGE72R6-NATIVE_PUMP_BINDING_CONFLICT");
                    var allDevices=r6Devices.Concat(explicitDevices.Where(x=>
                        !autoByKey.ContainsKey((x.Climate,x.DeviceId)))).ToArray();
                    outcome.ElectricDeviceOwnershipAudit=CompleteElectricalDeviceOwnership.Audit(
                        outcome.IntegratedPhysicalAudit,outcome.PhysicalPumpOwnershipAudit,h5050,allDevices);
                }
                outcome.CommitFinalEnergy(h5050);
                outcome.Diagnostics.AddRange(h5050.Diagnostics.Where(x => !outcome.Diagnostics.Contains(x)));
                // A native H5050 numerical result may exist while the OPTIONAL
                // author-declared R6 pump topology lacks verified hourly sources.
                // Expose that as an explicit certification hold, never silently
                // upgrade the existing national totals to device-complete proof.
                var r13ProductionHold=(request.NativeR13HvacGraph is not null ||
                    request.NativeR13HvacSourceYears.Count>0 ||
                    request.NativeR14DirectGenerationStatus is not null ||
                    request.NativeR15SharedStorageDispatchStatus is not null);
                // Even a source-closed R13 graph is not proof of an automatically
                // recomputed native ISO/H5050 result: no silent promotion.
                var r6ProductionHold=(request.NativeHourlyCircuitSourceYears.Count>0 ||
                    request.NativeHourlyPumpThermalRoutings.Count>0 ||
                    request.NativeFrozenPumps.Count>0 ||
                    request.NativePumpHourlySources.Count>0 ||
                    request.NativeHourlyPumpOperatingPoints.Count>0 ||
                    request.NativePumpHydraulicControls.Count>0 ||
                    request.NativeCircuitHydraulicControls.Count>0) &&
                    !(outcome.ProductionElectricalOwnershipClosed &&
                        (outcome.NativeHourlyCircuitGenerationAudit is null ||
                            outcome.ProductionH5050CircuitOwnershipClosed));
                if(r6ProductionHold)
                {
                    var r9Additional=outcome.NativeHourlyCircuitGenerationAudit is {Complete:true}
                        ? new[]{
                            outcome.IntegratedPhysicalAudit?.SharedServiceIsoFeedbackIndependentlyVerified==true
                                ? null : "R9_ISO_52016_POST_PUMP_FEEDBACK_NOT_REPLAYED",
                            outcome.IntegratedPhysicalAudit?.AustrianServicePostingReconciled==true
                                ? null : "R9_NATIONAL_SERVICE_POSTING_NOT_VERIFIED"
                          }.Where(x=>x is not null).Select(x=>x!).ToArray()
                        : Array.Empty<string>();
                    var reasons=(outcome.NativePumpSourceAudit?.Blockers ??
                        (IReadOnlyList<string>)new[]{"R6_SOURCE_AUDIT_NOT_EXECUTED"})
                        .Concat(outcome.NativeHourlyPumpSolverAudit?.Blockers ?? Array.Empty<string>())
                        .Concat(outcome.NativeHourlyCircuitGenerationAudit?.Blockers ?? Array.Empty<string>())
                        .Concat(r9Additional)
                        .Distinct(StringComparer.Ordinal).ToArray();
                    var r4=outcome.PhysicalPumpOwnershipAudit?.Blockers ??
                        (IReadOnlyList<string>)Array.Empty<string>();
                    var r5=outcome.ElectricDeviceOwnershipAudit?.Blockers ??
                        (IReadOnlyList<string>)new[]{"R5_COMPLETE_ELECTRIC_DEVICE_AUDIT_MISSING"};
                    outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                        "EN15316-STAGE72R6-PRODUCTION-H5050-HOLD",
                        IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                        "Native pump evidence was requested, but full H5050 device ownership " +
                        "is not independently verified: " +
                        string.Join("; ",reasons.Concat(r4).Concat(r5).Distinct(StringComparer.Ordinal))));
                }
                if(r13ProductionHold && outcome.NativeR13HvacGraphAudit?.PhysicalGraphClosed==true)
                    outcome.Diagnostics.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
                        "EN15316-STAGE72R13-PRODUCTION-H5050-HOLD",
                        IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
                        "R13 source-exact graph passed first-law auditing; it does not execute the entire native HVAC graph or authorise extra H5050 postings."));
                var h5050Errors = h5050.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
                outcome.SetModuleStatus(
                    EawNormativeModule.H5050FinalEnergy,
                    h5050Errors ? EawModuleExecutionState.Failed :
                    (r6ProductionHold || r13ProductionHold) ? EawModuleExecutionState.Partial :
                    h5050.Scenarios.All(x => x.IsComplete) ? EawModuleExecutionState.Completed : EawModuleExecutionState.Partial,
                    h5050Errors
                        ? "H 5050-1 final aggregation failed."
                        : r13ProductionHold
                            ? "R13 physical graph optionally audited; native all-service dispatch, ISO feedback and H5050 posting remain HOLD."
                        : r6ProductionHold
                            ? "H5050 numerical totals preserved; physical pump production ownership HOLD: independent R6/R4/R5 evidence incomplete."
                        : h5050.H5050_2NumericallyAccepted
                            ? "H 5050-1 calculation completed and H 5050-2 is numerically accepted."
                            : "H 5050-1 final/primary-energy and CO2 calculation completed with H 5057/H 5058/BSB internal integration; H 5050-2 numerical acceptance remains an independent compiled-validation gate.");
            }
            if(request.ReferenceComparisonMethod is {} referenceMethod && outcome.H5050FinalEnergy is not null)
                outcome.ReferenceComparison=referenceMethod.Calculate(outcome);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(EawCalculationProgress.Create("Completed", totalStages, totalStages));
            return outcome;
        }
        catch (OperationCanceledException)
        {
            outcome.Stage = "Cancelled";
            progress?.Report(EawCalculationProgress.Create("Cancelled", completedStages, totalStages));
            throw;
        }
        catch (Exception ex)
        {
            outcome.Exception = ex;
            if (outcome.Stage.StartsWith("H 5059", StringComparison.Ordinal))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
                outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed, "B 8110 building demand was not started because H 5059 failed.");
            }
            else if (outcome.Stage.StartsWith("H 5050", StringComparison.Ordinal))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5050FinalEnergy, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
            }
            else if (outcome.Stage.StartsWith("H 5058", StringComparison.Ordinal))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5058Cooling, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
            }
            else if (outcome.Stage.StartsWith("H 5057", StringComparison.Ordinal))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5057Rlt, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
                if (outcome.MonthlyDemand is null)
                    outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed, "B 8110 building demand was not started because the H 5057 pre-balance failed.");
            }
            else if (outcome.Stage.StartsWith("H 5056", StringComparison.Ordinal))
            {
                outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
                if (outcome.MonthlyDemand is null)
                    outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed, "B 8110 building demand was not started because the H 5056 pre-balance failed.");
            }
            else
            {
                outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed, $"Failure at {outcome.Stage}: {ex.Message}");
            }
            return outcome;
        }
    }

    private static EawPreBalanceTransfers? ResolveLightingPreBalanceTransfers(
        EawCalculationRequest request,
        EawOrchestrationResult outcome,
        IUsageProfileService profiles)
    {
        var hasNonResidential = request.Project.UseZones.Any(z => z.ResolveUsageProfile(profiles).Group == UsageProfileGroup.NonResidential);
        if (!hasNonResidential)
        {
            outcome.H5059Lighting = new H5059LightingResult(Array.Empty<H5059ZoneLightingResult>(), 0.0, Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Completed, "H 5059 lighting is not applicable to the residential-only project branch.");
            return request.PreBalanceTransfers;
        }

        if (request.LightingDefinitions.Count == 0)
        {
            if (request.PreBalanceTransfers.LightingInputs.Count > 0)
            {
                // Annual BelEB compatibility input takes precedence over any stale prepared monthly lighting
                // gains for the same zones. Keeping both would trip EAW-IGAIN-011 and, more importantly,
                // would be a double-counting risk. DHW transfers are preserved unchanged.
                var normalizedExternal = WithoutLegacyLightingGains(
                    request.PreBalanceTransfers.ExternalBalanceTransfers,
                    request.PreBalanceTransfers.LightingInputs.Select(x => x.ZoneId));
                outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Partial,
                    "No H 5059 definition was supplied; using the legacy declared BelEB compatibility transfer. Prepared monthly lighting gains for the same zones are suppressed to prevent double counting.");
                return new EawPreBalanceTransfers(
                    request.PreBalanceTransfers.LightingInputs,
                    request.PreBalanceTransfers.RltAirChangeTransfers,
                    normalizedExternal);
            }

            if (HasPreparedMonthlyLightingCoverage(request.Project, profiles, request.PreBalanceTransfers.ExternalBalanceTransfers))
            {
                // Historical B 8110 validation/project contracts can already contain the prepared monthly
                // cooling-case lighting term in ExternalBalanceTransfers. This is a supported compatibility
                // input of B8110InternalHeatGainCalculator and must not be rejected merely because a typed
                // H 5059 definition was not supplied. No conversion from oracle outputs is performed here.
                outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Partial,
                    "No H 5059 definition was supplied; using source-identified prepared monthly lighting-gain compatibility transfers already present in the project.");
                return request.PreBalanceTransfers;
            }

            var missing = new H5059LightingCalculator().Calculate(request.Project, Array.Empty<H5059LightingDefinition>(), profiles);
            outcome.H5059Lighting = missing;
            outcome.Diagnostics.AddRange(missing.Diagnostics);
            outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Failed,
                "H 5059 pre-balance failed because one or more non-residential zones have neither an EAW Lighting definition nor a complete prepared monthly lighting compatibility transfer.");
            return null;
        }

        var definitions = request.LightingDefinitions.Select(x => x.H5059).ToArray();
        var lighting = new H5059LightingCalculator().Calculate(request.Project, definitions, profiles);
        outcome.H5059Lighting = lighting;
        outcome.Diagnostics.AddRange(lighting.Diagnostics);
        if (!lighting.IsCalculated)
        {
            outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Failed,
                "H 5059-1 lighting pre-balance contains validation/calculation errors.");
            return null;
        }

        var b8110Lighting = new List<ZoneAnnualLightingEnergyInput>();
        foreach (var zoneResult in lighting.Zones)
        {
            var zoneDefinitions = request.LightingDefinitions.Where(x => x.H5059.ZoneId == zoneResult.ZoneId).ToArray();
            if (zoneDefinitions.Length != zoneResult.Segments.Count)
                throw new InvalidOperationException($"H 5059 segment/definition count mismatch for zone '{zoneResult.ZoneId.Value}'.");

            var equivalentDenominator = 0.0;
            for (var i = 0; i < zoneDefinitions.Length; i++)
                equivalentDenominator += zoneResult.Segments[i].WeightedBelEbContributionKilowattHoursPerSquareMetreYear /
                    zoneDefinitions[i].B8110RoomLoadFactor;
            var effectiveMu = zoneResult.BelEbKilowattHoursPerSquareMetreYear <= 0.0 || equivalentDenominator <= 0.0
                ? 1.0
                : zoneResult.BelEbKilowattHoursPerSquareMetreYear / equivalentDenominator;

            b8110Lighting.Add(new ZoneAnnualLightingEnergyInput(
                zoneResult.ZoneId,
                zoneResult.BelEbKilowattHoursPerSquareMetreYear,
                effectiveMu,
                "ÖNORM H 5059-1:2025-10 via EAW orchestration"));
        }

        outcome.SetModuleStatus(EawNormativeModule.H5059Lighting, EawModuleExecutionState.Completed,
            $"H 5059-1 calculated {lighting.Zones.Count} non-residential zone(s); annual lighting energy = {lighting.AnnualLightingEnergyKilowattHours:0.###} kWh/a.");

        // A typed H 5059 result supersedes historical prepared monthly lighting gains for the same zones.
        // Clear only the lighting term; recoverable DHW losses remain part of the external balance transfer.
        var typedExternal = WithoutLegacyLightingGains(
            request.PreBalanceTransfers.ExternalBalanceTransfers,
            b8110Lighting.Select(x => x.ZoneId));

        return new EawPreBalanceTransfers(
            b8110Lighting,
            request.PreBalanceTransfers.RltAirChangeTransfers,
            typedExternal);
    }

    private static bool HasPreparedMonthlyLightingCoverage(
        EawProject project,
        IUsageProfileService profiles,
        ExternalBalanceTransfers external)
    {
        var required = project.UseZones
            .Where(z => z.ResolveUsageProfile(profiles).Group == UsageProfileGroup.NonResidential)
            .Select(z => z.Id)
            .ToArray();
        if (required.Length == 0) return true;

        var byZone = external.ZoneTransfers
            .GroupBy(x => x.ZoneId)
            .ToDictionary(x => x.Key, x => x.ToArray());

        foreach (var zoneId in required)
        {
            if (!byZone.TryGetValue(zoneId, out var rows) || rows.Length != 1) return false;
            var row = rows[0];
            var lighting = row.LightingHeatGains.ToArray();
            if (string.IsNullOrWhiteSpace(row.SourceId) ||
                lighting.Any(x => !double.IsFinite(x) || x < 0.0) ||
                !lighting.Any(x => x > 1e-12))
                return false;
        }
        return true;
    }

    private static ExternalBalanceTransfers WithoutLegacyLightingGains(
        ExternalBalanceTransfers external,
        IEnumerable<ZoneId> zones)
    {
        var ids = zones.ToHashSet();
        if (ids.Count == 0) return external;
        return new ExternalBalanceTransfers(external.ZoneTransfers.Select(x =>
            ids.Contains(x.ZoneId)
                ? x with { LightingHeatGains = MonthlyValues<EnergyKWh>.Zero }
                : x).ToArray());
    }

    private static EawPreBalanceTransfers? ResolveH5056PreBalanceTransfers(
        EawCalculationRequest request,
        EawOrchestrationResult outcome,
        IUsageProfileService profiles,
        EawPreBalanceTransfers transfers, bool mixedRltThermalReplay = false)
    {
        if (request.HeatingDhwDefinitions.Count == 0)
        {
            outcome.H5056DhwPreBalance = new H5056DhwPreBalanceResult(
                Array.Empty<H5056ZonePreBalanceResult>(),
                Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            outcome.SetModuleStatus(
                EawNormativeModule.H5056HeatingAndDhw,
                EawModuleExecutionState.Partial,
                transfers.ExternalBalanceTransfers.ZoneTransfers.Count > 0
                    ? "No EAW Heating & DHW definition was supplied; using legacy recoverable-DHW compatibility transfers for the B 8110 pre-balance."
                    : "No EAW Heating & DHW definition was supplied. H 5056 system calculation is not executed; B 8110 useful-demand calculation remains available.");
            return transfers;
        }

        H5056DhwPreBalanceResult pre;
        if(request.GroupedNwgNetworkEvidence is {} evidence)
        {
            if(request.GroupedCanonicalGraph is {} evidenceGraph)
            {
                var findings=H5056CanonicalNwgNetwork.InspectExecution(evidenceGraph,request.HeatingDhwDefinitions,evidence);
                if(findings.Count>0 && findings.All(f=>f.Code=="EAW-HF8-SHARED-CIRCUIT") &&
                    (H5057MixedNwgBoundary.IsDiagnosticScope(request) ||
                     (mixedRltThermalReplay && request.StopAfterBuildingDemandStage==11 &&
                      request.ClimateBasis==ClimateBasis.Reference && request.ClimateOverride is null && request.MonthlyEnergyNeedOverride is null &&
                      H5057MixedNwgBoundary.IsDiagnosticScope(request with{StopAfterBuildingDemandStage=12,
                          PreBalanceTransfers=request.PreBalanceTransfers with{RltAirChangeTransfers=Array.Empty<NonResidentialRltAirChangeTransfer>()}}))))
                {
                    // Validate every local network before proceeding. No shared generator is evaluated.
                    pre=H5056CanonicalNwgNetwork.PrepareForAhuDiagnostic(request.Project,evidenceGraph,request.HeatingDhwDefinitions,profiles,evidence);
                    foreach(var finding in findings) outcome.Diagnostics.Add(new Diagnostic(finding.Code,DiagnosticSeverity.Warning,finding.Detail,finding.ZoneId));
                    outcome.Diagnostics.Add(new Diagnostic("EAW-HF11-AHU-PREBALANCE-ONLY",DiagnosticSeverity.Warning,"Native DHW prebalance admitted for RLT diagnostics only; common AHU generation boundaries remain open."));
                    goto PreBalanceReady;
                }
                foreach(var finding in findings) outcome.Diagnostics.Add(new Diagnostic(finding.Code,DiagnosticSeverity.Error,finding.Detail,finding.ZoneId));
                if(findings.Count!=0)throw new InvalidOperationException("EAW-HF10-EVIDENCE-HOLD: authored evidence does not close the canonical network.");
            }
            // Positive route is limited to resolved independent local networks. Other shared
            // topologies still use the existing protected path. Never post this receipt to H5050.
            if(request.GroupedCanonicalGraph is null||request.RltDefinitions.Count!=0||request.Project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural)||
               request.ActualReferenceMethod is not null||request.ReferenceComparisonMethod is not null||request.MonthlyEnergyNeedOverride is not null||request.ClimateOverride is not null||request.StopAfterBuildingDemandStage!=12||
               request.InstalledPhysicalSelection is not null||request.InstalledCatalogInputs is not null||request.SharedMonthlyPlan is not null||request.IndependentMonthlyPlantGroups is not null||request.SharedHeatingPhysicalSource is not null||request.SharedHeatingInletSource is not null||request.SharedHeatingUpstreamSource is not null||request.CoolingDefinitions.Count!=0)
                throw new InvalidOperationException("EAW-HF8-SCOPE: complete native monthly NWG independent local networks; no competing plant, mechanical RLT, cooling or bridge override admitted.");
            pre=H5056CanonicalNwgNetwork.Prepare(request.Project,request.GroupedCanonicalGraph,request.HeatingDhwDefinitions,profiles,evidence);
        }
        else
        {
            if(request.GroupedCanonicalGraph is {} groupedGraph)
                foreach(var finding in H5056CanonicalNwgNetwork.Inspect(groupedGraph,request.HeatingDhwDefinitions))
                    outcome.Diagnostics.Add(new Diagnostic(finding.Code,DiagnosticSeverity.Error,finding.Detail,finding.ZoneId));
            pre=new H5056HeatingDhwCalculator().CalculatePreBalance(request.Project,request.HeatingDhwDefinitions,profiles,H5056ActualReferenceIntegration.Resolve(request));
        }
        PreBalanceReady:
        outcome.H5056DhwPreBalance = pre;
        outcome.Diagnostics.AddRange(pre.Diagnostics);
        if (!pre.IsCalculated)
        {
            outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw, EawModuleExecutionState.Failed,
                "H 5056-1 DHW pre-balance contains validation/calculation errors.");
            return null;
        }

        var existing = transfers.ExternalBalanceTransfers.ZoneTransfers.ToDictionary(x => x.ZoneId, x => x);
        foreach (var zone in pre.Zones)
        {
            var lighting = existing.TryGetValue(zone.ZoneId, out var old)
                ? old.LightingHeatGains
                : MonthlyValues<EnergyKWh>.Zero;
            existing[zone.ZoneId] = new ZoneExternalBalanceTransfer(
                zone.ZoneId,
                zone.RecoverableDhwLossesKilowattHours,
                lighting,
                $"ÖNORM H 5056-1:2025-10 Eq. (21) via {zone.Preset}");
        }

        outcome.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw, EawModuleExecutionState.Partial,
            $"H 5056-1 pre-balance calculated for {pre.Zones.Count} zone(s): Qtw={pre.AnnualUsefulDhwHeatDemandKilowattHours:0.###} kWh/a; recoverable QTW,beh={pre.AnnualRecoverableDhwLossesKilowattHours:0.###} kWh/a. Complete HEB is emitted only for branches whose exact 2025 defaults and H 5056-2 numerical acceptance are both closed; other branches remain fail-closed.");

        return new EawPreBalanceTransfers(
            transfers.LightingInputs,
            transfers.RltAirChangeTransfers,
            new ExternalBalanceTransfers(existing.Values.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray()));
    }

    private static EawPreBalanceTransfers? ResolveH5057PreBalanceTransfers(
        EawCalculationRequest request,
        EawOrchestrationResult outcome,
        IUsageProfileService profiles,
        EawPreBalanceTransfers transfers)
    {
        var pre = new H5057RltCalculator().CalculatePreBalance(
            request.Project, request.RltDefinitions, profiles, transfers.RltAirChangeTransfers);
        outcome.H5057Rlt = pre;
        outcome.Diagnostics.AddRange(pre.Diagnostics);
        if (!pre.IsCalculated)
        {
            outcome.SetModuleStatus(EawNormativeModule.H5057Rlt, EawModuleExecutionState.Failed,
                "H 5057-1 pre-balance could not materialize the required non-residential RLT air-change transfer.");
            return null;
        }
        var applicable = request.Project.VentilationDefinitions.Any(x => x.Mode != VentilationMode.Natural);
        outcome.SetModuleStatus(EawNormativeModule.H5057Rlt,
            applicable ? EawModuleExecutionState.Partial : EawModuleExecutionState.Completed,
            applicable
                ? $"H 5057-1 pre-balance materialized {pre.AirChangeTransfers.Count} RLT transfer(s); post-balance fan/conditioning energy follows after B 8110."
                : "H 5057 RLT is not applicable to the current natural ventilation branch.");
        return new EawPreBalanceTransfers(transfers.LightingInputs, pre.AirChangeTransfers, transfers.ExternalBalanceTransfers);
    }

    private static EawOrchestrationResult MarkLightingFailure(EawOrchestrationResult outcome)
    {
        outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed,
            "B 8110 building demand was not started because the H 5059 pre-balance failed.");
        return outcome;
    }

    private static EawOrchestrationResult MarkH5056Failure(EawOrchestrationResult outcome)
    {
        outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed,
            "B 8110 building demand was not started because the H 5056 DHW pre-balance failed.");
        return outcome;
    }

    private static EawOrchestrationResult MarkH5057Failure(EawOrchestrationResult outcome)
    {
        outcome.SetModuleStatus(EawNormativeModule.B8110BuildingDemand, EawModuleExecutionState.Failed,
            "B 8110 building demand was not started because the H 5057 RLT pre-balance failed.");
        return outcome;
    }

    internal static MonthlyDemandResult ApplyMonthlyEnergyNeedOverride(
        MonthlyDemandResult baseline,
        EawProject project,
        EawMonthlyEnergyNeedOverride bridge,
        List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>? diagnostics = null)
    {
        bridge.Validate(project.UseZones.Select(x => x.Id).ToArray());
        var byZone = bridge.Zones.ToDictionary(x => x.ZoneId);
        var zones = baseline.Zones.Select(zone =>
        {
            var replacement = byZone[zone.ZoneId];
            return zone with
            {
                HeatingDemand = replacement.HeatingDemand,
                CoolingDemand = replacement.CoolingDemand,
                AnnualHeatingDemandKilowattHours = replacement.HeatingDemand.AnnualSum,
                AnnualCoolingDemandKilowattHours = replacement.CoolingDemand.AnnualSum,
                HeatingBranchByMonth = Enumerable.Repeat($"OVERRIDE:{bridge.ProfileId}", 12).ToArray(),
                CoolingBranchByMonth = Enumerable.Repeat($"OVERRIDE:{bridge.ProfileId}", 12).ToArray(),
            };
        }).ToArray();
        var heating = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12).Select(m => zones.Sum(z => z.HeatingDemand[m])));
        var cooling = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12).Select(m => zones.Sum(z => z.CoolingDemand[m])));
        diagnostics?.Add(new IVANCALC.Eaw.Core.Diagnostics.Diagnostic(
            "EAW-ORCH-DEMAND-OVERRIDE",
            bridge.IsNormativeBuildingDemand ? IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Information : IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Warning,
            $"Monthly useful heating/cooling demand was replaced after the B 8110 monthly balance by '{bridge.ProfileId}'. Heat-transfer, gains, time constants and utilization-factor evidence remain from the monthly B 8110 spine. Source: {bridge.Source}."));
        return baseline with
        {
            HeatingDemand = heating,
            CoolingDemand = cooling,
            AnnualHeatingDemandKilowattHours = heating.AnnualSum,
            AnnualCoolingDemandKilowattHours = cooling.AnnualSum,
            Zones = zones,
        };
    }

    private static H5056HeatingPeriodResult CalculatePreparedHeatingPeriods(EawOrchestrationResult state)
    {
        if(state.MonthlyDemand is null || state.Climate is null || state.MonthlyDemand.ClimateBasis!=state.Climate.Basis)
            throw new InvalidOperationException("REF16A HF3: monthly thermal and climate identity required for heating-period preparation.");
        return new H5056HeatingPeriodCalculator().Calculate(state.EffectiveProject,state.H5056DhwPreBalance,state.MonthlyDemand,state.Climate);
    }

    private static bool ShouldStop(EawCalculationRequest request, int stage) => request.StopAfterBuildingDemandStage <= stage;

    private static EawOrchestrationResult MarkPartial(EawOrchestrationResult outcome)
    {
        var failed = outcome.Exception is not null || outcome.Diagnostics.Any(x => x.Severity == IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error);
        outcome.SetModuleStatus(
            EawNormativeModule.B8110BuildingDemand,
            failed ? EawModuleExecutionState.Failed : EawModuleExecutionState.Partial,
            failed ? $"B 8110 pipeline stopped with errors at {outcome.Stage}." : $"B 8110 pipeline intentionally stopped after {outcome.Stage}.");
        return outcome;
    }
}
