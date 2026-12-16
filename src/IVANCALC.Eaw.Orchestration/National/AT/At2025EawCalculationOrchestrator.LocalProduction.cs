using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

public sealed partial class At2025EawCalculationOrchestrator
{
    // Technology operators supply service ledgers and their physical provenance.
    // Only the transaction may admit and publish energy or attach admission evidence.
    private sealed record LocalServices(EawOrchestrationResult Run,MonthlyEnergyBatch? Energy=null,
        H5056InstalledPhysicalSelection? Owner=null,EawCalculationRequest? Authored=null,
        bool LocalGas=false,string? AirSource=null,EawCalculationRequest? AutomaticAir=null);

    private static EawOrchestrationResult SettleLocalServices(LocalServices services,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var run=services.Run;
        if(services.Energy is {} batch)
        {
            if(run.LocalCarrierResiduals is not null||run.H5050FinalEnergy is not null||run.Exception is not null)
                throw new InvalidOperationException("Competing monthly transaction or failed physical preparation.");
            var states=batch.States.ToArray();
            token.ThrowIfCancellationRequested();
            if(states.Length==0)
            {
                foreach(var hold in batch.Holds)if(!run.Diagnostics.Contains(hold))run.Diagnostics.Add(hold);
            }
            else
            {
                H5050ComparativeResultPublisher.Publish(run,states,batch.Profile,batch.Holds,batch.Reference);
            }
        }
        if(run.InstalledCatalogExecution is {} execution)
        {
            if(services.LocalGas)H5050ValidatedProductionAdmission.AdmitLocalGas(execution);
            if(services.Owner is {} owner)H5050BatchValidatedProductionAdmission.AdmitProductionActual(owner,services.Authored!,execution);
        }
        if(services.AirSource is {} source)
            run.Diagnostics.Add(new Diagnostic("REF12F_PHYSICAL_AIR_SERVICE",DiagnosticSeverity.Warning,
                "AP-compatible physical air-service input: "+source+"; nonstatutory convention."));
        if(services.AutomaticAir is {} physical)
        {
            run.Diagnostics.Add(new Diagnostic("REF16B_PREPARED_AIR_COMPARATIVE",DiagnosticSeverity.Warning,
                "Physical air-service convention selected before calculation. Strict national admission remains withheld; comparative values only."));
            H5050NwgActualPairAdmission.Admit(physical,run);
            H5050NwgAnnualRequirementAdmission.Admit(physical,run);
        }
        return run;
    }

    // One source-selection boundary for all local monthly providers. The
    // input authorities remain readable for persisted models, but the outer
    // transaction sees one prepared recipe, never a sequence of fallback solvers.
    private MonthlyPlan<LocalServices>? ResolveLocalMonthlyProduction(
        EawCalculationRequest request,bool activateInstalledPlant,CancellationToken cancellationToken,
        IProgress<EawCalculationProgress>? progress,out MonthlyServiceGraph? network)
    {
        network=null;
        cancellationToken.ThrowIfCancellationRequested();
        if(request.InstalledT59ApSelection is {} fuelCell)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12H2: T59 requires the outer Calculate boundary.");
            if(fuelCell.InstalledPlant() is {} plant)
                request=MonthlyServiceGraph.Bind(request,out network,plant);
            var installedNetwork=network;
            return new(p=>PlanFuelCellProduction(request,fuelCell,installedNetwork,cancellationToken,p));
        }

        string? airServiceSource=request.InstalledAirServiceSelection?.SourceId;
        var nwgAllowableBenchmark=request.InstalledAirServiceSelection is {} importedAir
            ?H505xPhysicalInputBinding.ResolveAirBenchmark(request,importedAir.NwgAllowableHeatingBenchmark,importedAir.AllowablePlant):null;
        if(request.InstalledAirServiceSelection is {} air)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("REF12F: air services require the outer Calculate boundary.");
            request=H505xPhysicalInputBinding.ImportAirServices(request,air);
        }
        // Release one physical definition and one assessment context. A legacy
        // catalogue-only document can still supply context at this boundary.
        var physical=request.InstalledPhysicalSelection;
        var assessment=request.InstalledCatalogInputs;
        bool declaredLocalGas=false;
        if(physical is not null)
        {
            if(!activateInstalledPlant)throw new InvalidOperationException("Physical equipment requires the outer Calculate boundary.");
            physical=physical.Freeze();
            assessment=physical.ClimateAndAssessment;
            request=H505xPhysicalInputBinding.MaterializeLocalHeating(request,physical);
            request=MonthlyServiceGraph.Bind(request,out network,heatPump:assessment.LocalHeatPumpEquipment);
            if(assessment.LocalHeatPumpEquipment is {} equipment)
                assessment=assessment with {LocalHeatPumpEquipment=network.HeatPumpInputs(equipment)};
        }
        else if(activateInstalledPlant && assessment is null &&
                H505xPhysicalInputBinding.BindDeclaredLocalGas(request) is {} local)
        {
            declaredLocalGas=true;
            request=local;
            assessment=local.InstalledCatalogInputs;
        }
        if(assessment is not null)
        {
            var definitions=request with{InstalledCatalogInputs=null};
            return new(p=>PlanHeatingProduction(definitions,assessment,physical,declaredLocalGas,
                activateInstalledPlant,cancellationToken,p));
        }

        if((request.ComparativeReferencePlant is not null||request.ComparativeAllowablePlant is not null)&&!request.EnableApEquivalentH5050Settlement)
            throw new InvalidOperationException("REF11I independent comparison plants require explicit comparative settlement mode.");
        if(request.EnableApEquivalentH5050Settlement&&!request.EnableApEquivalentRltCoolingComparison)
            throw new InvalidOperationException("REF11H settlement requires explicit AP comparison mode.");
        if(request.EnableApEquivalentRltCoolingComparison)
            return new(p=>PlanBoundAirServices(request,airServiceSource,nwgAllowableBenchmark,null,cancellationToken,progress,p));
        if(activateInstalledPlant&&H5056InstalledPlantMigration.TryBind(request,out var installed))
            return new(p=>PlanPhysicalProduction(request,installed!,cancellationToken,progress,p));
        if(activateInstalledPlant&&H505xPhysicalInputBinding.CanBindOrdinaryAir(request))
        {
            request=MonthlyServiceGraph.Bind(request,out network);
            var autoPhysical=request with {Policies=request.Policies with {InternalGainTimeBasis=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours}};
            const string source="Automatic declared physical air services";
            var bound=H505xPhysicalInputBinding.BindOrdinaryAir(autoPhysical,source,out var benchmark);
            return new(p=>PlanBoundAirServices(bound,source,benchmark,autoPhysical,cancellationToken,progress,p));
        }
        return null;
    }

    private static IEnumerable<MonthlyKernelWork> PlanFuelCellProduction(EawCalculationRequest request,H5050T59ApSelection t59,MonthlyServiceGraph? installedNetwork,
        CancellationToken cancellationToken,MonthlyPlan<LocalServices> output)
    {
        var inputs=t59.PrepareThermalInputs(request);
        // Fuel-cell preparation owns only the two actual thermal bases;
        // independent physical carrier settlement still owns the six energy states.
        var thermalPlan=StateSequencePlan(inputs.Requests.Select(r=>new MonthlyStateInput(
            H5050MonthlyStateSchedule.InstalledIdentity(r.ClimateBasis,false),r)).ToArray(),new H5050MonthlyStateSchedule.Batch(),
            r=>KernelPlan(r,MonthlyKernelScope.HeatingPeriods),r=>r.Request,false,cancellationToken);
        foreach(var work in thermalPlan.Work())yield return work;
        var states=thermalPlan.Read().Select(r=>r.Run!).ToArray();
        var receipt=t59.Complete(inputs,Array.AsReadOnly(states),cancellationToken,installedNetwork);
        var thermalBasis=states.SingleOrDefault(basis=>basis.Request.ClimateBasis==request.ClimateBasis&&basis.Exception is null&&basis.Geometry is not null);
        if(H5050T59MonthlyCarrierSettlement.CompletePhysicalStates(receipt) is {} t59Physical && thermalBasis is {} thermal)
        {
            // Only independent geometry and climate cross the thermal boundary.
            var settled=new EawOrchestrationResult {Request=request,EffectiveProject=request.Project,Geometry=thermal.Geometry,Climate=thermal.Climate,
                Stage="Declared T59 monthly physical carrier settlement",InstalledT59ApCompatibility=receipt};
            settled.InitializeModuleStatuses();
            settled.SetModuleStatus(EawNormativeModule.B8110BuildingDemand,EawModuleExecutionState.Partial,"Historical AP-compatible thermal boundary; independent statutory closure pending.");
            settled.SetModuleStatus(EawNormativeModule.H5056HeatingAndDhw,EawModuleExecutionState.Partial,"Declared independent physical CHP, backup and DHW ledgers; no statutory claim.");
            output.Complete(new(settled,new(t59Physical,H5050T59MonthlyCarrierSettlement.ProductionProfileId,new[]{new Diagnostic("T59_PHYSICAL_MONTHLY_SOURCE_OPEN",DiagnosticSeverity.Warning,"All six declared monthly physical ledgers cover demand and conserve energy; thermal convention, reference equipment and carrier factors remain non-statutory.")})));yield break;
        }
        // The T59 operator already evaluated its independent building basis. Do not
        // fall back to the unsupported legacy fuel-cell preset or publish thermal preparation as energy.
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
        output.Complete(new(held));yield break;
    }

    private static IEnumerable<MonthlyKernelWork> PlanHeatingProduction(EawCalculationRequest request,H5056InstalledCatalogInputs input,
        H5056InstalledPhysicalSelection? batchPhysical,bool validatedAuthored,bool activateInstalledPlant,
        CancellationToken cancellationToken,MonthlyPlan<LocalServices> output)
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
        var clean=request;
        if(activateInstalledPlant)input=input.ResolveProductionDefault(clean);
        if(input.IncludeActualOnlyServices)
        {
            var actualOnly=new MonthlyPlan<EawOrchestrationResult>(p=>PlanCatalogActualServices(clean,input,cancellationToken,p));
            foreach(var work in actualOnly.Work())yield return work;
            output.Complete(new(actualOnly.Read()));yield break;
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
        var energy=H5056InstalledCatalogMigration.PrepareEnergy(execution);
        execution.ActualRun.InstalledCatalogExecution=execution;
        output.Complete(new(execution.ActualRun,energy,batchPhysical,clean,validatedAuthored));yield break;
    }

    private IEnumerable<MonthlyKernelWork> PlanPhysicalProduction(EawCalculationRequest request,EawCalculationRequest installed,
        CancellationToken cancellationToken,IProgress<EawCalculationProgress>? progress,MonthlyPlan<LocalServices> output)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var physicalPlan=new MonthlyPlan<H5056InstalledPlantMigration.SixStateExecution?>(p=>PlanPhysicalSixState(request,cancellationToken,p));
        foreach(var work in physicalPlan.Work())yield return work;
        var six=physicalPlan.Read();
        if(six is not null)
        {
            var run=six.SelectedActualRun;
            var actual=six.Study.States.Single(x=>x.State==EawReferenceCompatibleState.Actual && x.ClimateBasis==request.ClimateBasis);
            var energy=new MonthlyEnergyBatch(six.Study.States.Select(x=>x.ComparativeH5050!).ToArray(),
                "REF9B-InstalledPhysicalSixState-v1",Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),six.IndependentReference);
            run.InstalledPhysicalActual=actual;
            run.InstalledPhysicalSixStateExecution=six;
            output.Complete(new(run,energy));yield break;
        }
        // Existing-building/actual-only scope: do not invent a benchmark or missing states.
        var installedPlan=SingleKernelStatePlan(installed,H5050MonthlyStateSchedule.InstalledIdentity(installed.ClimateBasis,false),
            new H5050MonthlyStateSchedule.Batch(),MonthlyKernelScope.NativeFull,cancellationToken,progress);
        foreach(var work in installedPlan.Work())yield return work;
        var actualRun=installedPlan.Read();
        if(actualRun.Exception is not null){output.Complete(new(actualRun));yield break;}
        var receipt=actualRun.GetReferenceCompatibleResult()??throw new InvalidOperationException("REF11U installed physical actual receipt unavailable.");
        var single=new MonthlyEnergyBatch(new[]{receipt.ComparativeH5050??throw new InvalidOperationException("REF11U physical carrier ledger missing.")},
            "REF9-InstalledPhysicalActual-v1",Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
        actualRun.InstalledPhysicalActual=receipt;
        output.Complete(new(actualRun,single));yield break;
    }

}
