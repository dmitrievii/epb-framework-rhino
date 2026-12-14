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
        var states=Enum.GetValues<H5050ScenarioKind>().Select(kind=>
        {
            var zul=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
            var reference=kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate;
            energies.TryGetValue(kind,out var e);
            if(e is not null && (e.IsComplete || e.Scenario!=kind))throw new InvalidOperationException("REF13C shared state identity or admission mismatch.");
            var authority=zul?design?.Source:reference?plan.Source+"; independent reference ventilation; installed shared plant retained":plan.Source;
            var holds=e is not null?new[]{e.CompletenessNote}:new[]{zul?(hold??"Independent Zul energy unavailable."):"State not requested by the shared calculation."};
            return new H5050SixStateProductionReceipt.State(kind,e is null?"HOLD":"COMPARATIVE_ENERGY",authority,e,null,null,null,null,Array.AsReadOnly(holds));
        }).ToArray();
        var receipt=new H5050SixStateProductionReceipt("SharedMonthly",Array.AsReadOnly(states));
        if(design is not null)
        {
            energies.TryGetValue(H5050ScenarioKind.AllowableReferenceClimate,out var zul);
            receipt=receipt with { RkRequirement=new H5050ProductionRequirementBinding(
                request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding,
                OibCompliancePath.Path1DesignReferenceDemand,design.Iteration.TargetAnnualHeatingDemand,
                zul?.FinalEnergyKilowattHoursPerSquareMetreYear,zul?.PrimaryEnergyKilowattHoursPerSquareMetreYear,
                false,design.Source+"; engineering RK requirement only; "+(hold??"independent shared settlement"))};
        }
        return new(runs,design,hold,receipt);
    }
}
