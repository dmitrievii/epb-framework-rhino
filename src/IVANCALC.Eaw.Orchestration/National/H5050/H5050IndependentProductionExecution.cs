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
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedReferenceSettlement.IndependentHeatPumpPair? ReferenceHeatPump {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedReferenceSettlement.IndependentHeatPumpPair? AllowableHeatPump {get;init;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedAllowableDesign.AllocatedPair? AllocatedReference {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedAllowableDesign.AllocatedPair? AllocatedAllowable {get;init;}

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
        var referenceBatch=new H5050MonthlyStateSchedule.Batch();
        foreach(var climate in H5050MonthlyStateSchedule.Climates())
        {
            var kind=H5050MonthlyStateSchedule.InstalledIdentity(climate,true);
            referenceBatch.Claim(kind,token);
            try
            {
                var run=new At2025EawCalculationOrchestrator().Calculate(basis with{ClimateBasis=climate,ComparisonReferenceVentilation=true},token,progress);
                var energy=run.IndependentMonthlyPlantSettlement?.Actual;
                if(run.Exception is not null||energy is null||energy.Scenario!=kind||energy.IsComplete)
                    throw new InvalidOperationException(run.Exception?.Message??"Incomplete independent reference-ventilation settlement.");
                H5050MonthlyStateSchedule.Batch.Verify(kind,energy.Scenario,token);
                energies.Add(kind,energy);reference.Add(run);
            }
            catch(InvalidOperationException ex){holds.Add(kind,ex.Message);}
        }
        token.ThrowIfCancellationRequested();
        H5050SharedAllowableDesign.ThermalDesign? thermal=null;
        H5050SharedAllowableDesign.Receipt? allowable=null;
        string? zulHold=null;
        H5050SharedReferenceSettlement.IndependentHeatPumpPair? refHp=null,zulHp=null;
        var allocated=groups.UseServiceOwnedReferenceAllocation;
        H5050SharedAllowableDesign.AllocatedPair? refAllocated=null,zulAllocated=null;
        var independentHp=!allocated&&H5050SharedAllowableDesign.UsesIndependentHeatPumpReference(groups);
        if(independentHp||allocated)
        {
            // Installed reference-ventilation runs are thermal evidence, not
            // an independent reference HP energy result. Do not retain them
            // as Ref if independent equipment materialization fails.
            energies.Remove(H5050ScenarioKind.ReferenceVentilationReferenceClimate);
            energies.Remove(H5050ScenarioKind.ReferenceVentilationSiteClimate);
        }
        if(reference.Count==2)
        {
            try
            {
                if(allocated)
                {
                    (thermal,refAllocated,zulAllocated,var allocationHold,zulHold)=H5050SharedAllowableDesign.CalculateAllocated(reference[0],reference[1]);
                    if(refAllocated is not null)
                    {
                        energies.Add(H5050ScenarioKind.ReferenceVentilationReferenceClimate,refAllocated.Reference.Scenario);
                        energies.Add(H5050ScenarioKind.ReferenceVentilationSiteClimate,refAllocated.Site.Scenario);
                    }
                    else
                    {
                        holds[H5050ScenarioKind.ReferenceVentilationReferenceClimate]=allocationHold??"Allocated reference unavailable.";
                        holds[H5050ScenarioKind.ReferenceVentilationSiteClimate]=allocationHold??"Allocated reference unavailable.";
                    }
                    if(zulAllocated is not null)
                    {
                        energies.Add(H5050ScenarioKind.AllowableReferenceClimate,zulAllocated.Reference.Scenario);
                        energies.Add(H5050ScenarioKind.AllowableSiteClimate,zulAllocated.Site.Scenario);
                    }
                }
                else if(independentHp)
                {
                    (thermal,refHp,zulHp,var refHold,zulHold)=H5050SharedAllowableDesign.CalculateIndependentHeatPump(reference[0],reference[1]);
                    if(refHp is not null)
                    {
                        energies.Add(H5050ScenarioKind.ReferenceVentilationReferenceClimate,refHp.Reference.Scenario);
                        energies.Add(H5050ScenarioKind.ReferenceVentilationSiteClimate,refHp.Site.Scenario);
                    }
                    else
                    {
                        holds[H5050ScenarioKind.ReferenceVentilationReferenceClimate]=refHold??"Independent HP reference unavailable.";
                        holds[H5050ScenarioKind.ReferenceVentilationSiteClimate]=refHold??"Independent HP reference unavailable.";
                    }
                    if(zulHp is not null)
                    {
                        energies.Add(H5050ScenarioKind.AllowableReferenceClimate,zulHp.Reference.Scenario);
                        energies.Add(H5050ScenarioKind.AllowableSiteClimate,zulHp.Site.Scenario);
                    }
                }
                else (thermal,allowable,zulHold)=H5050SharedAllowableDesign.CalculateIndependent(reference[0],reference[1]);
                if(allowable?.FullReferenceEnergyAvailable==true)
                {
                    energies.Add(H5050ScenarioKind.AllowableReferenceClimate,allowable.ReferenceEnergy!.Scenario);
                    energies.Add(H5050ScenarioKind.AllowableSiteClimate,allowable.SiteEnergy!.Scenario);
                }
            }
            catch(InvalidOperationException ex){zulHold=ex.Message;}
        }
        else zulHold="Paired independent reference ventilation unavailable.";
        var report=H5050SixStateProductionReceipt.FromComparativeStates("IndependentMonthlyGroups",energies,
            (kind,e)=>kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate
                ?zulAllocated?.Source??zulHp?.Source??allowable?.Source??(thermal is null?null:"Independent allowable building demand only")
                :kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate
                ?refAllocated?.Source??refHp?.Source??(independentHp||allocated?"Independent reference not admitted":"Independent reference ventilation; installed groups retained"):"Independent physical groups",
            (kind,e)=>e?.CompletenessNote??(kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate
                ?zulHold:holds.GetValueOrDefault(kind))??"Independent state not admitted.",
            "REF14B6 invalid state identity/admission.");
        if(independentHp)
        {
            report=report with{States=Array.AsReadOnly(report.States.Select(state=>state.Scenario switch{
                H5050ScenarioKind.ReferenceVentilationReferenceClimate=>state with{PublishedReferenceHeatPumpSizing=refHp?.Reference.Energy.SizingEvidence},
                H5050ScenarioKind.ReferenceVentilationSiteClimate=>state with{PublishedReferenceHeatPumpSizing=refHp?.Site.Energy.SizingEvidence},
                H5050ScenarioKind.AllowableReferenceClimate=>state with{PublishedReferenceHeatPumpSizing=zulHp?.Reference.Energy.SizingEvidence},
                H5050ScenarioKind.AllowableSiteClimate=>state with{PublishedReferenceHeatPumpSizing=zulHp?.Site.Energy.SizingEvidence},
                _=>state}).ToArray())};
        }
        if(thermal is not null)
        {
            energies.TryGetValue(H5050ScenarioKind.AllowableReferenceClimate,out var e);
            report=report with{RkRequirement=H5050SixStateProductionReceipt.ComparativeRkRequirement(
                request,thermal.Iteration.TargetAnnualHeatingDemand,e,
                "REF14B6 independent comparative RK demand; "+(zulHold??zulAllocated?.Source??zulHp?.Source??allowable?.Source??"thermal only"))};
        }
        return new(actual,reference.AsReadOnly(),thermal,allowable,report){ReferenceHeatPump=refHp,AllowableHeatPump=zulHp,AllocatedReference=refAllocated,AllocatedAllowable=zulAllocated};
    }
}
