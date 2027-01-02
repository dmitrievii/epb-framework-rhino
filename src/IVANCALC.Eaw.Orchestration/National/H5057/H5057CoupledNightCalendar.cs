using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Orchestration;

public enum H5057NightCalendarMode { Disabled, StrictPrintedAndProseAgreement, ComparativeBoundedProse }

/// <summary>Iterate B8110 with the same night schedule that drives H5057. For uncooled buildings
/// only a private stage-11 counterfactual supplies the cooling potential; the real service contract
/// is preserved. No reference output, target values, or bypass of the H5057 source gate.</summary>
public static class H5057CoupledNightCalendar
{
    public sealed record Iteration(int Index,double[] InputDays,double[] AvailableDays,double[] CoolingPotential,
        double[] CandidateDays,double ResidualDays,string SourceState);
    public sealed record Receipt(string State,bool Converged,bool UsedUncooledPotential,
        bool ComparativeOnly,IReadOnlyList<Iteration> Iterations,IReadOnlyList<double>? AppliedDays);
    public sealed record Resolution(EawCalculationRequest? MaterializedRequest,Receipt Evidence);
    public static Resolution Resolve(EawCalculationRequest request,Func<EawCalculationRequest,EawOrchestrationResult> execute,
        CancellationToken cancellationToken=default,int maxIterations=80,double toleranceDays=1e-8)
    {
        ArgumentNullException.ThrowIfNull(request);ArgumentNullException.ThrowIfNull(execute);
        if(maxIterations<1 || !double.IsFinite(toleranceDays)||toleranceDays<=0||toleranceDays>1e-8)
            throw new ArgumentException("Invalid night convergence policy.");
        var trace=new List<Iteration>();
        bool virtualCooling=false;
        bool comparative=request.CoupledNightCalendar==H5057NightCalendarMode.ComparativeBoundedProse;
        Resolution Hold(string reason)=>new(null,new(reason,false,virtualCooling,comparative||virtualCooling,trace.AsReadOnly(),null));
        if(request.CoupledNightCalendar is not (H5057NightCalendarMode.StrictPrintedAndProseAgreement or H5057NightCalendarMode.ComparativeBoundedProse))
            return Hold("MODE_NOT_ENABLED");
        if(request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            request.Project.UseZones.Count!=1 || request.Project.VentilationDefinitions.Count!=1 || request.RltDefinitions.Count!=1 ||
            request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0 || request.MonthlyEnergyNeedOverride is not null ||
            request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null || request.ComparisonReferenceVentilation ||
            request.SharedMonthlyPlan is not null || request.StopAfterBuildingDemandStage!=12)
            return Hold("UNSUPPORTED_OR_COMPETING_SOURCE");
        var zone=request.Project.UseZones.Single();var vent=request.Project.VentilationDefinitions.Single();var d=request.RltDefinitions.Single();
        if(vent.Id!=d.VentilationId||vent.ZoneIds.Count!=1||vent.ZoneIds[0]!=zone.Id||!vent.NightVentilationAvailable||
            vent.Mode!=VentilationMode.Mechanical||vent.MechanicalVentilatedVolumeFraction!=1||!d.SourceInputsClosed||
            d.MonthlyNightVentilationDays is not null||d.UseDeclaredNightBuildingTransfer||d.IsCoupledNightCalendar||d.IsComparativeNightCalendar)
            return Hold("UNSUPPORTED_OR_DECLARED_CALENDAR");
        if(d.SystemKind==H5057SystemKind.VariableVolumeProcess)return Hold("VVS_REQUIRES_INDEPENDENT_FLOW_AND_CHARACTERISTICS");
        virtualCooling=!zone.IsCooled;
        if(virtualCooling && (!comparative||request.CoolingDefinitions.Count!=0))return Hold("UNCOOLED_POTENTIAL_REQUIRES_COMPARATIVE_MODE");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var potentialProject=virtualCooling?request.Project with {UseZones=new[]{zone with {IsCooled=true}}}:request.Project;
        var baseline=request with {CoupledNightCalendar=H5057NightCalendarMode.Disabled};
        var demandStageRequest=baseline with {Project=potentialProject,StopAfterBuildingDemandStage=11};
        var days=new double[12];
        for(int i=1;i<=maxIterations;i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var typed=d with {UseDeclaredNightBuildingTransfer=true,MonthlyNightVentilationDays=days,IsCoupledNightCalendar=true,IsComparativeNightCalendar=comparative};
            var run=execute(demandStageRequest with {RltDefinitions=new[]{typed}});
            if(run.Exception is not null||run.MonthlyDemand is null||run.Climate is null||run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
                return Hold("UPSTREAM_BALANCE_FAILED: "+(run.Exception?.Message??string.Join(";",run.Diagnostics.Where(x=>x.Severity==DiagnosticSeverity.Error).Select(x=>x.Code))));
            var period=new H5056HeatingPeriodCalculator().Calculate(potentialProject,run.H5056DhwPreBalance,run.MonthlyDemand,run.Climate);
            var schedule=H5056H5057PeriodCoupling.BuildSchedules(potentialProject,period,profiles).Single();
            if(!schedule.SourceInputsClosed||schedule.HeatingDays is null)return Hold("HEATING_PERIOD_SOURCE_OPEN");
            var available=schedule.CalendarDays.Zip(schedule.HeatingDays,(a,b)=>a-b).ToArray();
            var q=run.MonthlyDemand.Zones.Single().CoolingDemand.ToArray();
            var strict=H5057NightCalendarBoundary.Resolve(q,available,schedule.CalendarDays);
            var candidate=comparative?H5057NightCalendarBoundary.Compare(q,available,schedule.CalendarDays).BoundedProseDays:
                strict.State=="CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE"?strict.CandidateDays:null;
            if(candidate is null)return Hold(strict.State);
            var residual=MonthlyHeatRecovery.MaximumChange(days,candidate.ToArray());
            trace.Add(new(i,days.ToArray(),available,q,candidate.ToArray(),residual,strict.State));
            if(residual<=toleranceDays)
            {
                // Reuse the actually evaluated calendar rather than an unevaluated last candidate.
                H5057NightCalendarBoundary.ValidateDeclared(days,available,schedule.CalendarDays);
                return new(baseline with {RltDefinitions=new[]{typed}},new(virtualCooling?"CONVERGED_POTENTIAL_COMPARATIVE_HOLD":comparative?"CONVERGED_COMPARATIVE_SOURCE_GATE_RETAINED":"CONVERGED_STRICT_CANDIDATE",true,virtualCooling,comparative,trace.AsReadOnly(),Array.AsReadOnly(days)));
            }
            // Relax only the next iterate and respect currently available days. No clipping in strict source resolution.
            days=days.Zip(candidate,(a,b)=>(a+b)*0.5).Select((v,m)=>Math.Min(v,available[m])).ToArray();
        }
        return Hold("ITERATION_LIMIT_NO_CALENDAR_APPLIED");
    }
}
