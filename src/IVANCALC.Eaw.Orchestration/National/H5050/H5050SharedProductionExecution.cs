using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Orchestration;

/// <summary>Paired shared-plant execution. Ref uses reference ventilation and installed plant;
/// Zul uses a separately materialized plant. No new equations or statutory promotion.</summary>
public sealed record H5050SharedProductionExecution(IReadOnlyList<EawOrchestrationResult> Runs,
    H5050SharedAllowableDesign.Receipt? Allowable, string? DesignHold, H5050SixStateProductionReceipt SixState)
{
    public static H5050SharedProductionExecution Calculate(EawCalculationRequest request,
        CancellationToken token=default,IProgress<EawCalculationProgress>? progress=null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var plan=request.SharedMonthlyPlan??throw new InvalidOperationException("REF13C: shared plant required.");
        var runs=H5056SharedMonthlyPlan.CalculateClimateStates(request,token,progress);
        H5050SharedAllowableDesign.Receipt? design=null;
        string? hold=null;
        if(plan.RequestsAllowableDesign(request.Project.RegulatoryContext.AssessmentType))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                design=H5050SharedAllowableDesign.Calculate(
                    runs.Single(r=>r.SharedMonthlyComparison!.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate),
                    runs.Single(r=>r.SharedMonthlyComparison!.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate));
                hold=design.EnergyHold;
            }
            catch(InvalidOperationException ex){hold=ex.Message;}
        }
        else hold="Independent allowable design not requested or unsupported by this shared assessment.";
        var energies=runs.Select(r=>r.SharedMonthlyComparison!).ToDictionary(s=>s.Scenario);
        if(design?.FullReferenceEnergyAvailable==true)
        {
            energies.Add(H5050ScenarioKind.AllowableReferenceClimate,design.ReferenceEnergy!.Scenario);
            energies.Add(H5050ScenarioKind.AllowableSiteClimate,design.SiteEnergy!.Scenario);
        }
        var receipt=H5050SixStateProductionReceipt.FromComparativeStates("SharedMonthly",energies,
            (kind,e)=>kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate
                ?design?.Source:kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate
                ?plan.Source+"; independent reference ventilation; installed shared plant retained":plan.Source,
            (kind,e)=>e?.CompletenessNote??(kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate
                ?hold??"Independent Zul energy unavailable.":"State not requested by the shared calculation."),
            "REF13C shared state identity or admission mismatch.");
        if(design is not null)
        {
            energies.TryGetValue(H5050ScenarioKind.AllowableReferenceClimate,out var zul);
            receipt=receipt with { RkRequirement=H5050SixStateProductionReceipt.ComparativeRkRequirement(
                request,design.Iteration.TargetAnnualHeatingDemand,zul,
                design.Source+"; engineering RK requirement only; "+(hold??"independent shared settlement"))};
        }
        return new(runs,design,hold,receipt);
    }
}
