using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>State inputs to a single local monthly settlement. No equipment
/// operator owns H5050 publication. Empty or partial results remain explicit.</summary>
internal sealed record MonthlyEnergyBatch(IReadOnlyList<H5050ScenarioResult> States,string Profile,
    IReadOnlyList<Diagnostic> Holds,H5050MaximumReferenceDiagnostic.Receipt? Reference=null);

/// <summary>One non-statutory publication boundary for independently settled comparisons.
/// Never re-solves, mixes or substitutes a scenario; missing energy stays missing.</summary>
internal static class H5050ComparativeResultPublisher
{
    internal static void Publish(EawOrchestrationResult run,IReadOnlyList<H5050ScenarioResult> results,
        string profileId,IReadOnlyList<Diagnostic> holds,H5050MaximumReferenceDiagnostic.Receipt? independentReference=null)
    {
        if(run.H5050FinalEnergy is not null || run.Exception is not null)
            throw new InvalidOperationException("REF11T: competing H5050 owner or failed actual run.");
        if(results.Count==0)return;
        var area=run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres;
        if(!double.IsFinite(area)||area<=0||string.IsNullOrWhiteSpace(profileId)||
            results.Select(x=>x.Scenario).Distinct().Count()!=results.Count||
            results.Any(x=>x.IsComplete||!Enum.IsDefined(x.Scenario)||!double.IsFinite(x.GrossFloorAreaSquareMetres)||
                Math.Abs(x.GrossFloorAreaSquareMetres-area)>1e-8||
                x.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))))
            throw new InvalidOperationException("REF11T: incompatible comparative ledger publication.");
        var diagnostics=new List<Diagnostic>{new("REF11T_COMPARATIVE_NONSTATUTORY",DiagnosticSeverity.Warning,
            "Independent comparative equipment ledgers; no statutory requirements or compliance admission. Missing states are not energy results.")};
        diagnostics.AddRange(holds);
        run.CommitFinalEnergy((independentReference is null ? null : H5050ScenarioMaterializer.MaterializeIndependentPlantSettlement(run,results,independentReference,profileId,diagnostics.AsReadOnly())) ?? new H5050Result(run.EffectiveProject.RegulatoryContext.BuildingCategory,area,
            run.Geometry?.CharacteristicLengthMetres??throw new InvalidOperationException("REF11T: geometry missing"),
            Array.AsReadOnly(results.OrderBy(x=>x.Scenario).ToArray()),Array.Empty<H5050RequirementResult>(),diagnostics.AsReadOnly(),false,false)
            {ExecutionProfileId=profileId});
        foreach(var d in diagnostics)if(!run.Diagnostics.Contains(d))run.Diagnostics.Add(d);
        run.SetModuleStatus(EawNormativeModule.H5050FinalEnergy,EawModuleExecutionState.Partial,
            $"REF11T: {results.Count} independently settled comparative energy states; no statutory admission.");
    }
}
