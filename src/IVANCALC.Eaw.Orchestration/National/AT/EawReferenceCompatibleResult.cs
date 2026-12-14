using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Orchestration;

public enum EawReferenceCompatibleState { Actual, Allowable, ReferenceVentilation }

/// <summary>One non-statutory result contract for the two reference-compatible calculation states.
/// No H5050 statutory reporting or substitute final-energy carrier ledger is implied.</summary>
public sealed record EawReferenceCompatibleResult(EawReferenceCompatibleState State,ClimateBasis ClimateBasis,
    string MethodSourceId,string? ClimateSourceId,IReadOnlyList<double> MonthlyHebKilowattHours,
    double GrossFloorAreaSquareMetres)
{
    public bool StatutoryAdmission=>false;
    public H5050ScenarioResult? ComparativeH5050 { get; init; }
    public string CalculationRoute { get; init; } = "Historical-reference-compatible";
    public double AnnualHebKilowattHours=>MonthlyHebKilowattHours.Sum();
    public double AnnualHebSpecific=>AnnualHebKilowattHours/GrossFloorAreaSquareMetres;
    public static EawReferenceCompatibleResult? From(EawOrchestrationResult run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var r=run.Request;
        if(run.Exception is not null || r.Project.UseZones.Count!=1 || (r.ActualReferenceMethod is null)==(r.ReferenceComparisonMethod is null))return null;
        var area=r.Project.UseZones.Single().ConditionedGrossFloorAreaSquareMetres;
        if(!double.IsFinite(area)||area<=0)return null;
        double[] heb;string source;string? climate;EawReferenceCompatibleState state;
        if(r.ActualReferenceMethod is {} actual)
        {
            var z=run.H5056HeatingDhw?.Zones.SingleOrDefault();
            if(z is null || z.ExecutionProfileId!=H5056ActualReferenceMethod.ProfileId || run.H5050FinalEnergy is not null || z.Readiness.NormativelyClosed || z.CompleteHeatingEnergyDemandCalculated || z.ValidationCaseNumericallyAccepted)return null;
            state=r.ComparisonReferenceVentilation?EawReferenceCompatibleState.ReferenceVentilation:EawReferenceCompatibleState.Actual;source=actual.SourceId;climate=actual.ClimateClasses?.SourceId;heb=z.HeatingEnergyDemandKilowattHours.ToArray();
        }
        else
        {
            var m=r.ReferenceComparisonMethod!;var v=run.ReferenceComparison;
            if(v is null || v.StatutoryAdmission || v.Scenario.IsComplete)return null;
            state=EawReferenceCompatibleState.Allowable;source=m.SourceId;climate=m.ClimateClasses?.SourceId;heb=v.ComparisonHeatingEnergyDemand;
        }
        if(heb.Length!=12||heb.Any(x=>!double.IsFinite(x)))return null;
        bool physical=H5056ActualReferenceMethod.IsPhysicalActualPlant(r.HeatingDhwDefinitions.Single());
        var comparison=physical ? (state!=EawReferenceCompatibleState.Allowable ? H5050PhysicalBoilerComparisonEnergy.Calculate(run) : H5050PhysicalBoilerComparisonEnergy.Check(run.ReferenceComparison!.Scenario,H5050PhysicalBoilerComparisonEnergy.Carrier(r.HeatingDhwDefinitions.Single()))) : null;
        return new(state,r.ClimateBasis,source,climate,Array.AsReadOnly(heb.ToArray()),area) { ComparativeH5050=comparison,
            CalculationRoute=H5056ActualReferenceMethod.IsPhysicalHeatPump(r.HeatingDhwDefinitions.Single()) ? (state==EawReferenceCompatibleState.Allowable?(run.ReferenceComparison?.InheritedHeatPumpRatingSource is not null?"Inherited installed thermal rating comparison; AP parity unqualified":"Independent air/water reference rating candidate; AP parity unqualified"):$"Physical shared HP; native climate; Table44={r.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices!.PartLoadPolicy}; source auxiliary={(r.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices!.SourceAuxiliary is null?"undeclared legacy boundary":"explicit COP boundary")}; AP parity unqualified"+(r.HeatingDhwDefinitions.Single().PhysicalHeatPumpServices!.RuntimePolicy==H5056HeatPumpRuntimePolicy.ReconciledModulatingAvailableDuration?"; REF7N shared modulation reconciliation":"")) : physical ? (state!=EawReferenceCompatibleState.Allowable ? "Physical boiler generator; comparative period/shared auxiliary; AP parity unqualified" : "Independent boiler reference projection; AP parity unqualified") : "Historical-reference-compatible" };
    }
}
