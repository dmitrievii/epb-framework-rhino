using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using Execution = IVANCALC.Eaw.Orchestration.H5056InstalledCatalogMigration.Execution;

namespace IVANCALC.Eaw.Orchestration;

public sealed partial class At2025EawCalculationOrchestrator
{
    private enum MonthlyKernelScope { PreparedEquipment, IndependentBasis, BuildingDemand, HeatingPeriods, NativeFull }

    // Physical input recipes declare individual kernel jobs. The owner of the
    // transaction, not the recipe, invokes the building/service kernel. Execution
    // is synchronous, ordered and cancellation-aware; no worker or nested solver.
    private sealed class MonthlyKernelWork(EawCalculationRequest input,MonthlyKernelScope scope,
        IProgress<EawCalculationProgress>? progress=null)
    {
        internal EawCalculationRequest Input {get;}=input;
        internal MonthlyKernelScope Scope {get;}=scope;
        internal IProgress<EawCalculationProgress>? Progress {get;}=progress;
        private bool completed;
        private EawOrchestrationResult? result;
        private System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure;
        internal void Complete(EawOrchestrationResult value)
        {
            if(completed)throw new InvalidOperationException("Canonical monthly kernel work already completed.");
            result=value;completed=true;
        }
        internal void Fail(Exception error)
        {
            if(completed)throw new InvalidOperationException("Canonical monthly kernel work already completed.");
            failure=System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);completed=true;
        }
        internal EawOrchestrationResult Read()
        {
            if(!completed)throw new InvalidOperationException("Canonical monthly kernel work not executed.");
            failure?.Throw();return result!;
        }
    }

    private sealed class MonthlyPlan<T>(Func<MonthlyPlan<T>,IEnumerable<MonthlyKernelWork>> prepare)
    {
        private bool started,completed;
        private T? result;
        private System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure;
        internal void Complete(T value)
        {
            if(completed)throw new InvalidOperationException("Canonical monthly plan already completed.");
            result=value;completed=true;
        }
        internal IEnumerable<MonthlyKernelWork> Work()
        {
            if(started)throw new InvalidOperationException("Canonical monthly plan cannot be replayed.");
            started=true;
            using var enumerator=prepare(this).GetEnumerator();
            while(true)
            {
                MonthlyKernelWork? work=null;
                try {if(enumerator.MoveNext())work=enumerator.Current;}
                catch(Exception error){failure=System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);}
                if(work is null)break;
                yield return work;
            }
        }
        internal T Read()
        {
            failure?.Throw();
            if(!completed)throw new InvalidOperationException("Canonical monthly plan has no result.");
            return result!;
        }
    }

    private T ExecuteMonthlyTransaction<T>(MonthlyPlan<T> plan,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var executed=new HashSet<MonthlyKernelWork>();
        foreach(var work in plan.Work())
        {
            token.ThrowIfCancellationRequested();
            if(!executed.Add(work))throw new InvalidOperationException("Canonical monthly kernel work submitted twice.");
            try{work.Complete(ExecuteMonthlyInput(work.Input,work.Scope,token,work.Progress));}
            catch(Exception e){work.Fail(e);}
        }
        token.ThrowIfCancellationRequested();
        return plan.Read();
    }

    private EawOrchestrationResult ExecuteMonthlyInput(EawCalculationRequest input,MonthlyKernelScope scope,
        CancellationToken token,IProgress<EawCalculationProgress>? progress=null)
    {
        token.ThrowIfCancellationRequested();
        var run=scope switch
        {
            MonthlyKernelScope.NativeFull => CalculateCore(input,token,progress,true),
            MonthlyKernelScope.PreparedEquipment => ExecutePreparedMonthlyState(input,token,progress),
            MonthlyKernelScope.IndependentBasis => ExecuteIndependentMonthlyBasis(input,token,progress),
            MonthlyKernelScope.BuildingDemand when input.StopAfterBuildingDemandStage==11 => CalculateCore(input,token,progress,false),
            MonthlyKernelScope.HeatingPeriods => CalculateCore(input,token,progress,false,stopAfterHeatingPeriods:true),
            _ => throw new InvalidOperationException("Invalid canonical monthly input scope.")
        };
        token.ThrowIfCancellationRequested();
        if(!ReferenceEquals(run.Request,input))throw new InvalidOperationException("Canonical monthly input identity changed.");
        if(scope==MonthlyKernelScope.HeatingPeriods && (run.H5056HeatingDhw is not null || run.H5050FinalEnergy is not null))
            throw new InvalidOperationException("Heating-period preparation cannot settle equipment energy.");
        return run;
    }

    // One state lifecycle, independent of generator technology. The materializer
    // supplies the physical request and a recipe (one kernel job or a dependent
    // sequence). The executor owns state identity, source continuity, cancellation,
    // and capture of explicitly allowed holds. No route can substitute a result
    // from another state. Equipment settlement remains in the physical operator.
    private sealed record MonthlyStateInput(H5050ScenarioKind Kind,EawCalculationRequest? Input,Exception? PreparationFailure=null,bool IndependentBasis=false);
    private sealed record MonthlyStateRun(MonthlyStateInput Plan,EawOrchestrationResult? Run,Exception? Failure);

    private static MonthlyPlan<EawOrchestrationResult> KernelPlan(EawCalculationRequest input,MonthlyKernelScope scope,
        IProgress<EawCalculationProgress>? progress=null)
        =>new(p=>PlanKernel(input,scope,progress,p));

    private static IEnumerable<MonthlyKernelWork> PlanKernel(EawCalculationRequest input,MonthlyKernelScope scope,
        IProgress<EawCalculationProgress>? progress,MonthlyPlan<EawOrchestrationResult> output)
    {
        var work=new MonthlyKernelWork(input,scope,progress);
        yield return work;
        output.Complete(work.Read());
    }

    private static MonthlyPlan<IReadOnlyList<MonthlyStateRun>> StateSequencePlan(
        IReadOnlyList<MonthlyStateInput> states,H5050MonthlyStateSchedule.Batch batch,
        Func<EawCalculationRequest,MonthlyPlan<EawOrchestrationResult>> recipe,
        Func<EawOrchestrationResult,EawCalculationRequest?> sourceOf,bool retainHolds,CancellationToken token,
        Func<MonthlyStateRun,bool>? stopAfter=null)
        =>new(p=>PlanStateSequence(states,batch,recipe,sourceOf,retainHolds,token,p,stopAfter));

    private static IEnumerable<MonthlyKernelWork> PlanStateSequence(
        IReadOnlyList<MonthlyStateInput> states,H5050MonthlyStateSchedule.Batch batch,
        Func<EawCalculationRequest,MonthlyPlan<EawOrchestrationResult>> recipe,
        Func<EawOrchestrationResult,EawCalculationRequest?> sourceOf,bool retainHolds,CancellationToken token,
        MonthlyPlan<IReadOnlyList<MonthlyStateRun>> output,Func<MonthlyStateRun,bool>? stopAfter=null)
    {
        token.ThrowIfCancellationRequested();
        H5050MonthlyStateSchedule.ValidatePreparedWorkRoster(states.Select(s=>(s.Kind,s.Input?.ClimateBasis,s.PreparationFailure is not null,s.IndependentBasis)));
        var independentBasisBatch=new H5050MonthlyStateSchedule.Batch();
        var results=new List<MonthlyStateRun>(states.Count);
        foreach(var state in states)
        {
            (state.IndependentBasis?independentBasisBatch:batch).Claim(state.Kind,token);
            if(state.Input is not {} input)
            {
                if(!retainHolds)throw new InvalidOperationException("Required monthly state could not be materialized.",state.PreparationFailure);
                results.Add(new(state,null,null));
                if(stopAfter?.Invoke(results[^1])==true)break;
                continue;
            }
            var plan=recipe(input);
            foreach(var work in plan.Work())yield return work;
            try
            {
                var run=plan.Read();
                H5050MonthlyStateSchedule.VerifyPreparedSource(state.Kind,input,sourceOf(run),run.Request.ClimateBasis,run.Climate?.Basis,token);
                results.Add(new(state,run,null));
            }
            catch(Exception e) when(retainHolds&&(e is ArgumentException or InvalidOperationException))
            {
                token.ThrowIfCancellationRequested();
                results.Add(new(state,null,e));
            }
            if(stopAfter?.Invoke(results[^1])==true)break;
        }
        token.ThrowIfCancellationRequested();
        output.Complete(results.AsReadOnly());
    }

    private static MonthlyPlan<EawOrchestrationResult> SingleStatePlan(
        EawCalculationRequest input,H5050ScenarioKind kind,H5050MonthlyStateSchedule.Batch batch,
        Func<EawCalculationRequest,MonthlyPlan<EawOrchestrationResult>> recipe,
        Func<EawOrchestrationResult,EawCalculationRequest?> sourceOf,CancellationToken token)
        =>new(p=>PlanSingleState(input,kind,batch,recipe,sourceOf,token,p));

    private static IEnumerable<MonthlyKernelWork> PlanSingleState(
        EawCalculationRequest input,H5050ScenarioKind kind,H5050MonthlyStateSchedule.Batch batch,
        Func<EawCalculationRequest,MonthlyPlan<EawOrchestrationResult>> recipe,
        Func<EawOrchestrationResult,EawCalculationRequest?> sourceOf,CancellationToken token,MonthlyPlan<EawOrchestrationResult> output)
    {
        var sequence=StateSequencePlan(new[]{new MonthlyStateInput(kind,input)},batch,recipe,sourceOf,false,token);
        foreach(var work in sequence.Work())yield return work;
        output.Complete(sequence.Read().Single().Run!);
    }

    private static MonthlyPlan<EawOrchestrationResult> SingleKernelStatePlan(EawCalculationRequest input,
        H5050ScenarioKind kind,H5050MonthlyStateSchedule.Batch batch,MonthlyKernelScope scope,CancellationToken token,
        IProgress<EawCalculationProgress>? progress=null)
        =>SingleStatePlan(input,kind,batch,r=>KernelPlan(r,scope,progress),r=>r.Request,token);

    // Freeze the authored collection before assigning state identity. A kernel
    // must not replace the prepared request with a second equivalent snapshot.
    private static EawCalculationRequest FreezeMonthlyInput(EawCalculationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.IndependentMonthlyPlantGroups is {} groups
            ?request with{IndependentMonthlyPlantGroups=groups.Freeze()}:request;
    }

    // Shared and independent plant-set callers use the same transaction and
    // state lifecycle as local and district execution, rather than calling
    // the outer Calculate method independently for every climate.
    internal IReadOnlyList<EawOrchestrationResult> ExecuteInstalledStateSequence(EawCalculationRequest basis,
        bool includeReference,Func<EawOrchestrationResult,H5050ScenarioKind?> identify,string holdPrefix,
        CancellationToken token,IProgress<EawCalculationProgress>? progress)
        =>ExecuteMonthlyTransaction(new MonthlyPlan<IReadOnlyList<EawOrchestrationResult>>(
            p=>PlanInstalledStateSequence(FreezeMonthlyInput(basis),includeReference,identify,holdPrefix,token,progress,p)),token);

    private IEnumerable<MonthlyKernelWork> PlanInstalledStateSequence(EawCalculationRequest basis,
        bool includeReference,Func<EawOrchestrationResult,H5050ScenarioKind?> identify,string holdPrefix,
        CancellationToken token,IProgress<EawCalculationProgress>? progress,MonthlyPlan<IReadOnlyList<EawOrchestrationResult>> output)
    {
        // The entire installed state roster is prepared once. Each physical owner
        // supplies its kernel recipe; the common executor owns ordering and identity.
        var states=H5050MonthlyStateSchedule.InstalledStates(includeReference).Select(x=>x.Scenario).ToArray();
        var plan=InstalledPhysicalStatePlan(basis,states,new H5050MonthlyStateSchedule.Batch(),
            r=>new MonthlyPlan<EawOrchestrationResult>(p=>PrepareMonthlyCalculation(r,token,progress,true,p)),
            run=>identify(run),false,token);
        foreach(var work in plan.Work())yield return work;
        var runs=plan.Read();
        var rejected=runs.FirstOrDefault(r=>r.Run?.Exception is not null||r.Run is null||identify(r.Run) is null);
        if(rejected is not null)
            throw new InvalidOperationException(holdPrefix+": "+rejected.Plan.Kind+": "+
                (rejected.Run?.Exception?.Message??"incomplete physical settlement"),rejected.Run?.Exception);
        output.Complete(Array.AsReadOnly(runs.Select(r=>r.Run!).ToArray()));
    }

    // One prepared state sequence for native common, district and independent
    // building owners. The receipt selector authenticates the executed state's
    // identity; it is not allowed to choose a different solver or retry a state.
    private static MonthlyPlan<IReadOnlyList<MonthlyStateRun>> InstalledPhysicalStatePlan(
        EawCalculationRequest basis,IReadOnlyList<H5050ScenarioKind> states,H5050MonthlyStateSchedule.Batch batch,
        Func<EawCalculationRequest,MonthlyPlan<EawOrchestrationResult>> recipe,
        Func<EawOrchestrationResult,H5050ScenarioKind?> identify,bool retainIncomplete,CancellationToken token)
    {
        var prepared=states.Select(kind=>new MonthlyStateInput(kind,H5050MonthlyStateSchedule.MaterializeInstalled(basis,kind))).ToArray();
        bool Stop(MonthlyStateRun result)
        {
            if(result.Run is not {} run||run.Exception is not null||identify(run) is not {} actual)
                return !retainIncomplete;
            H5050MonthlyStateSchedule.Batch.Verify(result.Plan.Kind,actual,token);
            return false;
        }
        return StateSequencePlan(prepared,batch,recipe,r=>r.Request,false,token,Stop);
    }

    private static MonthlyPlan<IReadOnlyList<MonthlyStateRun>> NativeInstalledPhysicalStatePlan(
        EawCalculationRequest basis,IReadOnlyList<H5050ScenarioKind> states,H5050MonthlyStateSchedule.Batch batch,
        Func<EawOrchestrationResult,H5050ScenarioKind?> identify,bool retainIncomplete,CancellationToken token,
        IProgress<EawCalculationProgress>? progress)
        =>InstalledPhysicalStatePlan(basis,states,batch,r=>KernelPlan(r,MonthlyKernelScope.NativeFull,progress),identify,retainIncomplete,token);

    private static IEnumerable<MonthlyKernelWork> PlanCatalogState(
        EawCalculationRequest input,EawReferenceCompatibleState state,string label,H5050MonthlyStateSchedule.Batch batch,CancellationToken token,
        MonthlyPlan<(EawOrchestrationResult Run,EawReferenceCompatibleResult Receipt)> output)
    {
        var kind=H5050MonthlyStateSchedule.Identity(state,input.ClimateBasis);
        var plan=SingleKernelStatePlan(input,kind,batch,MonthlyKernelScope.PreparedEquipment,token);
        foreach(var work in plan.Work())yield return work;
        var run=plan.Read();
        var receipt=run.GetReferenceCompatibleResult()??throw new InvalidOperationException(label+": "+(run.Exception?.Message??string.Join("; ",run.Diagnostics.Select(x=>x.Message))),run.Exception);
        H5050MonthlyStateSchedule.Batch.Verify(kind,H5050MonthlyStateSchedule.Identity(receipt.State,receipt.ClimateBasis),token);
        output.Complete((run,receipt));
    }

    private static MonthlyPlan<(EawOrchestrationResult Run,EawReferenceCompatibleResult Receipt)> CatalogStatePlan(
        EawCalculationRequest input,EawReferenceCompatibleState state,string label,H5050MonthlyStateSchedule.Batch batch,CancellationToken token)
        => new(p=>PlanCatalogState(input,state,label,batch,token,p));
    private static IEnumerable<MonthlyKernelWork> PlanIndependentActualPair(EawCalculationRequest request,H5056InstalledCatalogInputs source,
        Execution primary,CancellationToken token,MonthlyPlan<Execution> output)
    {
        token.ThrowIfCancellationRequested();
        // The second climate consumes the same independently materialized RK design.
        var next=new MonthlyPlan<Execution>(p=>PlanCatalogClimate(request with {ClimateBasis=H5050MonthlyStateSchedule.Other(request.ClimateBasis)},source.Freeze(),token,primary.StateBatch,primary,p));
        foreach(var work in next.Work())yield return work;
        try
        {
            var other=next.Read();
            var paired=primary with {OtherActualOnly=other};
            _=paired.EnumerateStates();
            output.Complete(paired);
        }
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            // An unsupported second climate must not erase a valid first result.
            output.Complete(primary with {OtherActualHold=ex.Message});
        }
    }
    private static IEnumerable<MonthlyKernelWork> PlanMixedAllowable(EawCalculationRequest request,H5056InstalledCatalogInputs source,Execution execution,CancellationToken token,MonthlyPlan<Execution> output)
    {
        if(execution.ReferenceRun?.ReferenceComparison is not {MixedServiceComparison:not null} receipt ||
            execution.OtherClimate is not null || execution.Allowable.ComparativeH5050 is not null){output.Complete(execution);yield break;}
        var state=H5050CatalogComparisonEnergy.SettleMixedAllowable(receipt) ?? H5050CatalogComparisonEnergy.ValidatedMixedRkAccounting(receipt);
        // REF12H40: RK admission must not control whether independent SK is evaluated.
        // Both use the same independently materialized RK plant, but each has its own
        // load/interval admission. An overloaded RK ledger is never published.
        if(state is not null)
        {
            if(!state.HeatingEnergyDemand.ToArray().SequenceEqual(execution.Allowable.MonthlyHebKilowattHours))
                throw new InvalidOperationException("REF12H10 mixed HEB receipt mismatch");
            execution=execution with {Allowable=execution.Allowable with {ComparativeH5050=state}};
        }
        else if(H5050CatalogComparisonEnergy.MixedRkOverCapacityAccountingCandidate(receipt) is {} accounting)
        {
            if(accounting.IsComplete || !accounting.HeatingEnergyDemand.ToArray().SequenceEqual(execution.Allowable.MonthlyHebKilowattHours))
                throw new InvalidOperationException("REF12H40 invalid mixed RK accounting receipt");
            execution=execution with {MixedRkAccountingCandidate=accounting};
        }
        if(execution.OtherActualOnly is null || source.SiteTemperatureClasses is null){output.Complete(execution);yield break;}
        MonthlyPlan<EawOrchestrationResult>? basisPlan=null;
        try
        {
            var installed=request.HeatingDhwDefinitions.Single();
            var seed=new H5056HeatingDhwDefinition(installed.ZoneId,installed.Preset,source.SourceId+"; independent mixed SK basis") {DwellingUnitContext=installed.DwellingUnitContext};
            basisPlan=SingleKernelStatePlan(request with {ClimateBasis=ClimateBasis.Site,HeatingDhwDefinitions=new[]{seed}},
                H5050ScenarioKind.AllowableSiteClimate,new H5050MonthlyStateSchedule.Batch(),MonthlyKernelScope.IndependentBasis,token);
        }
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            execution.ActualRun.Diagnostics.Add(new Diagnostic("REF12H10_MIXED_ZUL_SK_HOLD",DiagnosticSeverity.Warning,ex.Message));
        }
        if(basisPlan is null){output.Complete(execution);yield break;}
        foreach(var work in basisPlan.Work())yield return work;
        try
        {
            var basis=basisPlan.Read();
            token.ThrowIfCancellationRequested();
            if(basis.Exception is not null || basis.H5050FinalEnergy is null)throw new InvalidOperationException("REF12H10 missing independent SK building basis");
            var site=execution.StateBatch.Evaluate(H5050ScenarioKind.AllowableSiteClimate,token,()=>H5050MaximumReferenceDiagnostic.CalculateMixedSite(basis,receipt,source.SiteTemperatureClasses),r=>r.Scenario.Scenario);
            var settled=H5050CatalogComparisonEnergy.SettleMixedAllowable(site);
            if(settled is null)
            {
                var cells=site.MixedServiceComparison!.ClimateIntervals.Cells;
                var hold=$"REF12H10 mixed SK interval exceeds declared capacity; overload cells={cells.Count(c=>c.OverCapacity)}; max FC={cells.Max(c=>c.FC):R}; frozen HP rating={site.MixedServiceComparison.DhwBenchmark.CombinedPowerKw:R} kW";
                execution.ActualRun.Diagnostics.Add(new Diagnostic("REF12H10_MIXED_ZUL_SK_HOLD",DiagnosticSeverity.Warning,hold));
                output.Complete(execution with {BlockedMixedSiteReceipt=site});yield break;
            }
            var result=new EawReferenceCompatibleResult(EawReferenceCompatibleState.Allowable,ClimateBasis.Site,source.SourceId,null,Array.AsReadOnly(site.ComparisonHeatingEnergyDemand),site.Scenario.GrossFloorAreaSquareMetres)
                {ComparativeH5050=site.SiteRating is null?settled:settled with {CompletenessNote=site.SiteRating.Authority},CalculationRoute=site.SiteRating is null?"Independent fixed mixed RK design evaluated at SK; comparative only":site.SiteRating.Authority};
            output.Complete(execution with {AllowableSite=result,SiteReferenceReceipt=site});
        }
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            execution.ActualRun.Diagnostics.Add(new Diagnostic("REF12H10_MIXED_ZUL_SK_HOLD",DiagnosticSeverity.Warning,ex.Message));
            output.Complete(execution);
        }
    }
    internal EawOrchestrationResult ExecuteCatalogActualServices(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token)
        => ExecuteMonthlyTransaction(new MonthlyPlan<EawOrchestrationResult>(p=>PlanCatalogActualServices(request,input,token,p)),token);
    private static IEnumerable<MonthlyKernelWork> PlanCatalogActualServices(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token,MonthlyPlan<EawOrchestrationResult> output)
    {
        var source=input.Freeze();
        if(!source.IncludeActualOnlyServices || source.ReferenceTemperatureClasses is not null || source.SiteTemperatureClasses is not null || source.LocalHeatPumpEquipment is not null ||
            request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null || !H5050CatalogComparisonEnergy.SupportsOfficeServices(request))
            throw new InvalidOperationException("REF9S: explicit compatible NWG district heat with typed RLT/cooling only.");
        var actual=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,request.ClimateBasis,source.SourceId,
            DesignOutdoorTemperatureCelsius:request.ClimateBasis==ClimateBasis.Site?source.SiteDesignOutdoorTemperatureCelsius:null)
            .ApplyTo(request with {CatalogActualServicesOnly=true});
        var kind=H5050MonthlyStateSchedule.InstalledIdentity(actual.ClimateBasis,false);
        var plan=SingleKernelStatePlan(actual,kind,new H5050MonthlyStateSchedule.Batch(),MonthlyKernelScope.PreparedEquipment,token);
        foreach(var work in plan.Work())yield return work;
        var run=plan.Read();
        token.ThrowIfCancellationRequested();
        if(run.Exception is not null || run.H5050FinalEnergy is not {Scenarios.Count:1} result || result.Scenarios.Single().IsComplete||result.Scenarios.Single().Scenario!=kind)
            throw new InvalidOperationException("REF9S actual services: "+(run.Exception?.Message??string.Join("; ",run.Diagnostics.Select(x=>x.Message))),run.Exception);
        output.Complete(run);
    }
    internal Execution ExecuteCatalogStates(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token)
        => ExecuteMonthlyTransaction(new MonthlyPlan<Execution>(p=>PlanCatalogStates(request,input,token,p)),token);
    private static IEnumerable<MonthlyKernelWork> PlanCatalogStates(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token,MonthlyPlan<Execution> output)
    {
        token.ThrowIfCancellationRequested();
        var source=input.Freeze();
        if(source.IncludeActualOnlyServices)throw new InvalidOperationException("REF9S: use actual service settlement, not the reference-pair route.");
        if(source.ElectricityMonthlyFactors is not null && !source.IncludeComparativeEnergy)
            throw new InvalidOperationException("REF12H36: declared monthly electricity factors require resolved PV energy ownership.");
        if(source.DeclaredElectricalStorage is not null && !source.IncludeComparativeEnergy)
            throw new InvalidOperationException("REF12F: declared storage requires resolved PV energy ownership.");
        var batch=new H5050MonthlyStateSchedule.Batch();
        if(source.IncludeAllClimateStates)
        {
            if(H5056ActualReferenceMethod.IsRoom(request.HeatingDhwDefinitions.Single()) || !H5050CatalogComparisonEnergy.SupportsReferenceVentilation(request)) throw new InvalidOperationException("REF9R six-state catalog topology not admitted");
            var single=source with {IncludeAllClimateStates=false};
            // Evaluate both climates in one schedule, carrying only the identical,
            // already materialized Zul RK state (never its actual or Ref results).
            Execution? rkDesign=null;
            var pair=new List<Execution>(2);
            foreach(var basis in H5050MonthlyStateSchedule.Climates(request.ClimateBasis))
            {
                var next=new MonthlyPlan<Execution>(p=>PlanCatalogClimate(request with {ClimateBasis=basis},single,token,batch,rkDesign,p));
                foreach(var work in next.Work())yield return work;
                var result=next.Read();
                rkDesign??=result;
                pair.Add(result);
            }
            var primary=pair[0];
            var other=pair[1];
            var rk=request.ClimateBasis==ClimateBasis.Reference?primary:other;
            if(rk.ReferenceRun?.ReferenceComparison is not {} fixedPlant || rk.Allowable.ComparativeH5050 is null ||
                !primary.Allowable.MonthlyHebKilowattHours.SequenceEqual(other.Allowable.MonthlyHebKilowattHours))
                throw new InvalidOperationException("REF9R independently executed fixed RK reference missing");
            var installed=request.HeatingDhwDefinitions.Single();
            var office=request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
            var siteSeed=new H5056HeatingDhwDefinition(installed.ZoneId,H5050ReferenceComparisonMethod.Seed(installed.Preset),source.SourceId+"; independent reference-family SK basis") {
                DwellingUnitContext=installed.DwellingUnitContext,
                DhwTopology=office?installed.DhwTopology:null,
                HeatingDistributionAuthoring=office?installed.HeatingDistributionAuthoring:null};
            // Zul's independent equipment seed does not own the installed LE fan.
            var siteProject=request.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural)?request.Project:request.Project with {VentilationDefinitions=request.Project.VentilationDefinitions.Select(v=>v with {
                Mode=VentilationMode.Natural,MechanicalVentilatedVolumeFraction=0,MechanicalAirFlowCubicMetresPerHour=null,
                HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null,HeatRecoveryDuctCorrectionFactor=1,
                GroundHeatExchangerEfficiencyHeating=0,GroundHeatExchangerEfficiencyCooling=0,NightVentilationAvailable=false,SummerBypassAvailable=false}).ToArray()};
            // An independently prepared thermal basis has its own lifecycle;
            // it is not the final Zul SK claim owned by the settlement batch.
            var skPlan=SingleKernelStatePlan(request with {Project=siteProject,ClimateBasis=ClimateBasis.Site,HeatingDhwDefinitions=new[]{siteSeed},RltDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>()},
                H5050ScenarioKind.AllowableSiteClimate,new H5050MonthlyStateSchedule.Batch(),MonthlyKernelScope.IndependentBasis,token);
            foreach(var work in skPlan.Work())yield return work;
            var skBasis=skPlan.Read();
            token.ThrowIfCancellationRequested();
            H5050MaximumReferenceDiagnostic.Receipt site;
            try { site=batch.Evaluate(H5050ScenarioKind.AllowableSiteClimate,token,()=>H5050MaximumReferenceDiagnostic.CalculateCatalogSite(skBasis,fixedPlant,source.SiteTemperatureClasses),r=>r.Scenario.Scenario); }
            catch(H5050CatalogSiteCapacityException ex)
            {
                token.ThrowIfCancellationRequested();
                // The validated operator rejected this particular state. Keep all other
                // computed states, but do not manufacture a sixth or statutory result.
                var five=new[]{primary.Actual,primary.ReferenceVentilation,primary.Allowable,other.Actual,other.ReferenceVentilation};
                if(five.Any(s=>s is null||s.StatutoryAdmission||s.ComparativeH5050 is not {IsComplete:false}) ||
                    five.Select(s=>s!.ComparativeH5050!.Scenario).Distinct().Count()!=5)throw;
                primary.ActualRun.Diagnostics.Add(new Diagnostic("REF11P_ZUL_SK_CAPACITY_HOLD",DiagnosticSeverity.Warning,ex.Message));
                output.Complete(primary with {OtherClimate=other,AllowableSiteCapacityHold=ex.Message,AllowableSiteThermalHold=ex.Thermal});yield break;
            }
            if(site.StatutoryAdmission||site.Scenario.IsComplete||!H5050MaximumReferenceDiagnostic.SiteDesignMatches(fixedPlant,site)||site.DeclaredReferenceHeatPumpRating!=fixedPlant.DeclaredReferenceHeatPumpRating||site.AllowableLt!=fixedPlant.AllowableLt||site.Scenario.Scenario!=IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind.AllowableSiteClimate)
                throw new InvalidOperationException("REF9R fixed reference design identity mismatch");
            var receipt=new EawReferenceCompatibleResult(EawReferenceCompatibleState.Allowable,ClimateBasis.Site,source.SourceId,null,Array.AsReadOnly(site.ComparisonHeatingEnergyDemand),site.Scenario.GrossFloorAreaSquareMetres)
                {ComparativeH5050=H5050CatalogComparisonEnergy.AllowableSite(skBasis,site,installed),CalculationRoute=site.SiteRating?.Authority??"Independent catalog RK design evaluated at SK; comparative only"};
            output.Complete(primary with {OtherClimate=other,AllowableSite=receipt,SiteReferenceReceipt=site});yield break;
        }
        var singlePlan=new MonthlyPlan<Execution>(p=>PlanCatalogClimate(request,source,token,batch,null,p));
        foreach(var work in singlePlan.Work())yield return work;
        output.Complete(singlePlan.Read());
    }

    private static IEnumerable<MonthlyKernelWork> PlanCatalogClimate(EawCalculationRequest request,H5056InstalledCatalogInputs source,CancellationToken token,
        H5050MonthlyStateSchedule.Batch batch,Execution? priorRkDesign,MonthlyPlan<Execution> output)
    {
        token.ThrowIfCancellationRequested();
        var prepared=H5056InstalledCatalogMigration.PrepareClimateInputs(request,source);
        var actual=prepared.Actual;
        var allowable=prepared.Allowable;
        var d=prepared.Installed;
        var actualPlan=CatalogStatePlan(actual,EawReferenceCompatibleState.Actual,"REF9C actual",batch,token);
        foreach(var work in actualPlan.Work())yield return work;
        var (run,a)=actualPlan.Read();
        // The prior result may be reused only for the exact same independent
        // materialized RK request. Compare newly created value objects and all
        // runtime-only authorities, rather than a case key or numerical outcome.
        EawOrchestrationResult referenceRun;
        EawReferenceCompatibleResult z;
        if(priorRkDesign is null)
        {
            var zulPlan=CatalogStatePlan(allowable,EawReferenceCompatibleState.Allowable,"REF9C allowable",batch,token);
            foreach(var work in zulPlan.Work())yield return work;
            (referenceRun,z)=zulPlan.Read();
        }
        else
        {
            referenceRun=priorRkDesign.ReferenceRun??throw new InvalidOperationException("REF16A HF1: missing independent RK design.");
            var previous=referenceRun.Request;
            if(previous.ClimateBasis!=ClimateBasis.Reference || referenceRun.Exception is not null ||
                !ReferenceEquals(previous.Project,allowable.Project) ||
                System.Text.Json.JsonSerializer.Serialize(previous.HeatingDhwDefinitions)!=System.Text.Json.JsonSerializer.Serialize(allowable.HeatingDhwDefinitions) ||
                System.Text.Json.JsonSerializer.Serialize(previous.ReferenceComparisonMethod)!=System.Text.Json.JsonSerializer.Serialize(allowable.ReferenceComparisonMethod) ||
                previous.RltDefinitions.Count!=0 || allowable.RltDefinitions.Count!=0 ||
                previous!=(allowable with {HeatingDhwDefinitions=previous.HeatingDhwDefinitions,ReferenceComparisonMethod=previous.ReferenceComparisonMethod,RltDefinitions=previous.RltDefinitions}))
                throw new InvalidOperationException("REF16A HF1: RK design request changed between climate states.");
            z=priorRkDesign.Allowable;
        }
        token.ThrowIfCancellationRequested();
        if(a.State!=EawReferenceCompatibleState.Actual || z.State!=EawReferenceCompatibleState.Allowable || a.StatutoryAdmission || z.StatutoryAdmission || a.GrossFloorAreaSquareMetres!=z.GrossFloorAreaSquareMetres)
            throw new InvalidOperationException("REF9C state receipt identity mismatch.");
        if(source.IncludeComparativeEnergy)
        {
            a=a with {ComparativeH5050=H5050CatalogComparisonEnergy.Actual(run)};
            if(priorRkDesign is null)z=z with {ComparativeH5050=H5050CatalogComparisonEnergy.Allowable(referenceRun,z,d)};
        }
        EawReferenceCompatibleResult? rv=null; EawOrchestrationResult? refRun=null; string? refHold=null;
        if(source.IncludeReferenceVentilation)
        {
            var refPlan=CatalogStatePlan(prepared.ReferenceVentilation!,EawReferenceCompatibleState.ReferenceVentilation,"REF9R independent reference ventilation",batch,token);
            foreach(var work in refPlan.Work())yield return work;
            try
            {
            (refRun,rv)=refPlan.Read();
            if(rv.State!=EawReferenceCompatibleState.ReferenceVentilation || rv.ClimateBasis!=a.ClimateBasis || rv.StatutoryAdmission || rv.GrossFloorAreaSquareMetres!=a.GrossFloorAreaSquareMetres)
                throw new InvalidOperationException("REF9R reference ventilation receipt mismatch");
            rv=rv with {ComparativeH5050=H5050CatalogComparisonEnergy.Actual(refRun)};
            }
            catch(Exception e) when(H5056ActualReferenceMethod.IsRoom(d) && (e is ArgumentException or InvalidOperationException or NotSupportedException))
            {token.ThrowIfCancellationRequested();rv=null;refRun=null;refHold=e.Message;}
        }
        if(source.DeclaredElectricalStorage is not null && (a.ComparativeH5050?.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false} ||
            rv is not null && rv.ComparativeH5050?.PhotovoltaicAllocation is not {ElectricalStoragePresent:true,BatteryDispatchSourceClosed:false}))
            throw new InvalidOperationException("REF11Q: declared battery must retain source-open dispatch status in installed states.");
        output.Complete(new(run,a,z){StateBatch=batch,ReferenceVentilation=rv,ReferenceVentilationRun=refRun,ReferenceVentilationHold=refHold,ReferenceRun=referenceRun,DeclaredElectricalStorage=source.DeclaredElectricalStorage});
    }
    internal EawHebStudyResult ExecuteHebStudy(EawHebStudy study,EawCalculationRequest basis,
        Action<EawReferenceCompatibleResult,EawOrchestrationResult,H5050MaximumReferenceDiagnostic.Receipt?>? onState,CancellationToken cancellationToken)
        => ExecuteMonthlyTransaction(new MonthlyPlan<EawHebStudyResult>(p=>PlanHebStudy(study,basis,onState,cancellationToken,p)),cancellationToken);

    private IEnumerable<MonthlyKernelWork> PlanHebStudy(EawHebStudy study,EawCalculationRequest basis,
        Action<EawReferenceCompatibleResult,EawOrchestrationResult,H5050MaximumReferenceDiagnostic.Receipt?>? onState,CancellationToken cancellationToken,MonthlyPlan<EawHebStudyResult> output)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var requests=study.Prepare(basis); // Validate every independent branch before running any.
        // The fixed Zul SK design depends on an independently prepared site
        // building basis. Identify that basis by its declared purpose, not by
        // the number of already executed results.
        var planned=requests.Select(request=>{
            var siteBasis=study.Mode==EawHebStudyMode.SixStateComparison&&request.ActualReferenceMethod is null&&request.ReferenceComparisonMethod is null;
            var kind=siteBasis?H5050ScenarioKind.AllowableSiteClimate:
                H5050MonthlyStateSchedule.Identity(EawReferenceCompatibleSettings.FromRequest(request).State!.Value,request.ClimateBasis);
            return (Request:request,Kind:kind,SiteBasis:siteBasis);
        }).ToArray();
        H5050MonthlyStateSchedule.ValidatePreparedRoster(planned.Select(x=>(x.Kind,(ClimateBasis?)x.Request.ClimateBasis,false)));
        var batch=new H5050MonthlyStateSchedule.Batch();
        var results=new List<EawReferenceCompatibleResult>();
        H5050MaximumReferenceDiagnostic.Receipt? referencePlant=null;
        H5050MaximumReferenceDiagnostic.PeriodReceipt? referencePeriod=null,sitePeriod=null;
        foreach(var state in planned)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request=state.Request;
            bool hp=H5056ActualReferenceMethod.IsPhysicalHeatPump(basis.HeatingDhwDefinitions.Single());
            EawOrchestrationResult run;
            if(state.SiteBasis)
            {
                var seed=hp?PhysicalHeatPumpBuildingBasis(request):request;
                var sitePlan=SingleStatePlan(seed,state.Kind,batch,
                    r=>new MonthlyPlan<EawOrchestrationResult>(p=>PrepareMonthlyCalculation(r,cancellationToken,null,false,p)),
                    r=>r.Request,cancellationToken);
                foreach(var work in sitePlan.Work())yield return work;
                run=sitePlan.Read();
            }
            else
            {
                var statePlan=SingleKernelStatePlan(request,state.Kind,batch,MonthlyKernelScope.PreparedEquipment,cancellationToken);
                foreach(var work in statePlan.Work())yield return work;
                run=statePlan.Read();
            }
            cancellationToken.ThrowIfCancellationRequested();
            if(state.SiteBasis)
            {
                if(run.Exception is not null || run.H5050FinalEnergy is null || referencePlant is null)
                    throw new InvalidOperationException("Six-state fixed reference plant/site building basis unavailable.",run.Exception);
                var site=hp?H5050MaximumReferenceDiagnostic.CalculatePhysicalHeatPump(run,study.Benchmark!.Value,referencePlant):H5050MaximumReferenceDiagnostic.CalculatePhysicalBoilerSite(run,referencePlant);
                sitePeriod=site.PhysicalReferenceTimebase;
                if(sitePeriod is null || referencePeriod is null || sitePeriod.ClimateBasis!=ClimateBasis.Site || referencePeriod.ClimateBasis!=ClimateBasis.Reference || sitePeriod.RetainPrintedHeatingFraction!=referencePeriod.RetainPrintedHeatingFraction) throw new InvalidOperationException("Inconsistent reference timebase policy");
                var scenario=H5050PhysicalBoilerComparisonEnergy.Check(site.Scenario,H5050PhysicalBoilerComparisonEnergy.Carrier(request.HeatingDhwDefinitions.Single()));
                if(site.Definition!=referencePlant.Definition || site.AllowableLt!=referencePlant.AllowableLt || site.CombinedPowerKw!=referencePlant.CombinedPowerKw)
                    throw new InvalidOperationException("Allowable site plant differs from RK design.");
                var siteReceipt=new EawReferenceCompatibleResult(EawReferenceCompatibleState.Allowable,ClimateBasis.Site,study.MethodSourceId,null,
                    Array.AsReadOnly(site.ComparisonHeatingEnergyDemand),scenario.GrossFloorAreaSquareMetres) {ComparativeH5050=scenario,CalculationRoute=hp?(site.InheritedHeatPumpRatingSource is not null?"Inherited installed thermal rating comparison; fixed RK design evaluated at SK; AP parity unqualified":"Independent air/water reference rating candidate; fixed RK design evaluated at SK; AP parity unqualified"):"Independent boiler reference plant; fixed RK design evaluated at SK; AP parity unqualified"};
                H5050MonthlyStateSchedule.Batch.Verify(state.Kind,H5050MonthlyStateSchedule.Identity(siteReceipt.State,siteReceipt.ClimateBasis),cancellationToken);
                results.Add(siteReceipt);
                onState?.Invoke(siteReceipt,run,site);
                continue;
            }
            var receipt=run.GetReferenceCompatibleResult()??throw new InvalidOperationException($"HEB study {request.ClimateBasis}: "+(run.Exception?.Message??string.Join("; ",run.Diagnostics.Select(x=>x.Message))));
            H5050MonthlyStateSchedule.Batch.Verify(state.Kind,H5050MonthlyStateSchedule.Identity(receipt.State,receipt.ClimateBasis),cancellationToken);
            results.Add(receipt);
            onState?.Invoke(receipt,run,receipt.State==EawReferenceCompatibleState.Allowable?run.ReferenceComparison:null);
            if(receipt.State==EawReferenceCompatibleState.Allowable) { referencePlant=run.ReferenceComparison;referencePeriod=referencePlant?.PhysicalReferenceTimebase; }
        }
        if(results.Any(x=>x.StatutoryAdmission || x.GrossFloorAreaSquareMetres!=results[0].GrossFloorAreaSquareMetres))
            throw new InvalidOperationException("HEB study admission/area mismatch.");
        if(study.Mode==EawHebStudyMode.SixStateComparison && (results.Count!=6 || results.Any(x=>x.ComparativeH5050 is null or {IsComplete:true}) ||
            results.Select(x=>x.ComparativeH5050!.Scenario).Distinct().Count()!=6)) throw new InvalidOperationException("Six-state comparison incomplete.");
        output.Complete(new EawHebStudyResult(study.Mode,study.Benchmark,results.AsReadOnly()) {AllowableDesignLtWattsPerKelvin=study.Mode==EawHebStudyMode.SixStateComparison?referencePlant?.AllowableLt:null,AllowableCombinedPowerKilowatts=study.Mode==EawHebStudyMode.SixStateComparison?referencePlant?.CombinedPowerKw:null,AllowableReferenceTimebase=referencePeriod,AllowableSiteTimebase=sitePeriod,HeatPumpRatingPolicy=study.HeatPumpRatingPolicy});
    }
    internal H5056InstalledPlantMigration.SixStateExecution? ExecutePhysicalSixState(EawCalculationRequest request,CancellationToken cancellationToken)
        => ExecuteMonthlyTransaction(new MonthlyPlan<H5056InstalledPlantMigration.SixStateExecution?>(p=>PlanPhysicalSixState(request,cancellationToken,p)),cancellationToken);

    private IEnumerable<MonthlyKernelWork> PlanPhysicalSixState(EawCalculationRequest request,CancellationToken cancellationToken,
        MonthlyPlan<H5056InstalledPlantMigration.SixStateExecution?> output)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if(!H5056InstalledPlantMigration.TrySelectSixStateStudy(request,out var study)){output.Complete(null);yield break;}
        EawOrchestrationResult? actual=null;
        var metrics=new Dictionary<H5050ScenarioKind,H5056InstalledPlantMigration.StateThermalMetrics>();
        var boundStates=new Dictionary<H5050ScenarioKind,H5050ScenarioResult>();
        H5050MaximumReferenceDiagnostic.Receipt? independentReference=null;
        void OnState(EawReferenceCompatibleResult receipt,EawOrchestrationResult run,H5050MaximumReferenceDiagnostic.Receipt? allowable)
        {
            if(receipt.State==EawReferenceCompatibleState.Actual && run.Request.ClimateBasis==request.ClimateBasis)actual=run;
            if(receipt.State==EawReferenceCompatibleState.Allowable && allowable is null)throw new InvalidOperationException("REF9B missing independent allowable plant.");
            var demand=allowable?.Demand??run.MonthlyDemand??throw new InvalidOperationException("REF9B missing state demand.");
            var heating=(allowable?.Heating??run.H5056HeatingDhw)?.Zones.Single()??throw new InvalidOperationException("REF9B missing state heating receipt.");
            var scenario=receipt.ComparativeH5050?.Scenario??throw new InvalidOperationException("REF9B missing state identity.");
            metrics.Add(scenario,new(Array.AsReadOnly(demand.HeatingDemand.ToArray()),Array.AsReadOnly(demand.CoolingDemand.ToArray()),Array.AsReadOnly(heating.HeatingTechnologyEnergyDemandKilowattHours.ToArray())));
            if(allowable is not null)
            {
                // The callback contains the receipt produced by THIS climate execution. Do not use the
                // legacy conditional candidate or substitute RK rows for SK.
                boundStates.Add(scenario,H5050ScenarioMaterializer.BindIndependentAllowable(receipt.ComparativeH5050!,allowable,
                    request.HeatingDhwDefinitions.Single(),request.Project.RegulatoryContext.BuildingCategory));
                if(scenario==H5050ScenarioKind.AllowableReferenceClimate)independentReference=allowable;
            }
        }
        var studyPlan=new MonthlyPlan<EawHebStudyResult>(p=>PlanHebStudy(study!,request,OnState,cancellationToken,p));
        foreach(var work in studyPlan.Work())yield return work;
        var result=studyPlan.Read();
        if(metrics.Count!=6 || boundStates.Count!=2 || independentReference is null)
            throw new InvalidOperationException("REF11W incomplete independent six-state settlement.");
        result=result with {States=Array.AsReadOnly(result.States.Select(x=>boundStates.TryGetValue(x.ComparativeH5050!.Scenario,out var state)
            ? x with {ComparativeH5050=state}:x).ToArray())};
        output.Complete(new(result,actual??throw new InvalidOperationException("REF9B selected actual run missing."),new System.Collections.ObjectModel.ReadOnlyDictionary<H5050ScenarioKind,H5056InstalledPlantMigration.StateThermalMetrics>(metrics)) {IndependentReference=independentReference});
    }


}
