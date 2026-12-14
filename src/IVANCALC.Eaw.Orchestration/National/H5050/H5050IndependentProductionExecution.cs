using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Four independently evaluated installed-group states plus an independently sized
/// whole-building allowable thermal design. A common homogeneous-carrier reference plant
/// uses the existing REF9P comparative topology; mixed-carrier plant authority is held.
/// No hourly synthesis, installed-rating reuse, or statutory admission.</summary>
public sealed record H5050IndependentProductionExecution(
    IReadOnlyList<EawOrchestrationResult> ActualRuns,
    IReadOnlyList<EawOrchestrationResult> ReferenceRuns,
    H5050SharedAllowableDesign.ThermalDesign? Thermal,
    H5050SharedAllowableDesign.Receipt? Allowable,
    H5050SixStateProductionReceipt SixState)
{
    public static H5050IndependentProductionExecution Calculate(EawCalculationRequest request,
        CancellationToken token=default,IProgress<EawCalculationProgress>? progress=null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var groups=request.IndependentMonthlyPlantGroups?.Freeze()??throw new InvalidOperationException("REF14B6: independent groups required.");
        var basis=request with{IndependentMonthlyPlantGroups=groups,ComparisonReferenceVentilation=false};
        var actual=H5056IndependentMonthlyPlantGroups.CalculateActualPair(basis,token,progress);
        var reference=new List<EawOrchestrationResult>();
        var holds=new Dictionary<H5050ScenarioKind,string>();
        var energies=actual.Select(r=>r.IndependentMonthlyPlantSettlement!.Actual).ToDictionary(e=>e.Scenario);
        foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            token.ThrowIfCancellationRequested();
            var kind=climate==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate;
            try
            {
                var run=new At2025EawCalculationOrchestrator().Calculate(basis with{ClimateBasis=climate,ComparisonReferenceVentilation=true},token,progress);
                var energy=run.IndependentMonthlyPlantSettlement?.Actual;
                if(run.Exception is not null||energy is null||energy.Scenario!=kind||energy.IsComplete)
                    throw new InvalidOperationException(run.Exception?.Message??"Incomplete independent reference-ventilation settlement.");
                energies.Add(kind,energy);reference.Add(run);
            }
            catch(InvalidOperationException ex){holds.Add(kind,ex.Message);}
        }
        token.ThrowIfCancellationRequested();
        H5050SharedAllowableDesign.ThermalDesign? thermal=null;
        H5050SharedAllowableDesign.Receipt? allowable=null;
        string? zulHold=null;
        if(reference.Count==2)
        {
            try
            {
                (thermal,allowable,zulHold)=H5050SharedAllowableDesign.CalculateIndependent(reference[0],reference[1]);
                if(allowable?.FullReferenceEnergyAvailable==true)
                {
                    energies.Add(H5050ScenarioKind.AllowableReferenceClimate,allowable.ReferenceEnergy!.Scenario);
                    energies.Add(H5050ScenarioKind.AllowableSiteClimate,allowable.SiteEnergy!.Scenario);
                }
            }
            catch(InvalidOperationException ex){zulHold=ex.Message;}
        }
        else zulHold="Paired independent reference ventilation unavailable.";
        var states=Enum.GetValues<H5050ScenarioKind>().Select(kind=>
        {
            var zul=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
            var r=kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate;
            energies.TryGetValue(kind,out var e);
            if(e is not null&&(e.Scenario!=kind||e.IsComplete))throw new InvalidOperationException("REF14B6 invalid state identity/admission.");
            var authority=zul?(allowable?.Source??(thermal is null?null:"Independent allowable building demand only")):r?"Independent reference ventilation; installed groups retained":"Independent physical groups";
            var note=e?.CompletenessNote??(zul?zulHold:holds.GetValueOrDefault(kind))??"Independent state not admitted.";
            return new H5050SixStateProductionReceipt.State(kind,e is null?"HOLD":"COMPARATIVE_ENERGY",authority,e,null,null,null,null,new[]{note});
        }).ToArray();
        var report=new H5050SixStateProductionReceipt("IndependentMonthlyGroups",Array.AsReadOnly(states));
        if(thermal is not null)
        {
            energies.TryGetValue(H5050ScenarioKind.AllowableReferenceClimate,out var e);
            report=report with{RkRequirement=new(request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding,
                OibCompliancePath.Path1DesignReferenceDemand,thermal.Iteration.TargetAnnualHeatingDemand,e?.FinalEnergyKilowattHoursPerSquareMetreYear,e?.PrimaryEnergyKilowattHoursPerSquareMetreYear,false,
                "REF14B6 independent comparative RK demand; "+(zulHold??allowable?.Source??"thermal only"))};
        }
        return new(actual,reference.AsReadOnly(),thermal,allowable,report);
    }
}
