using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Orchestration;

/// <summary>Explicit comparison input; no oracle values, fixture IDs, file paths or environment switches.</summary>
public sealed record EawReferenceCompatibleSettings(
    EawReferenceCompatibleState? State, ClimateBasis? ClimateBasis, string MethodSourceId,
    H5050AllowableHwbDiagnostic.DesignBenchmark? Benchmark = null,
    double? DesignOutdoorTemperatureCelsius = null,
    H5056ComparisonClimateClasses? ClimateClasses = null,
    H5056LocalHeatPumpEquipment? LocalHeatPumpEquipment = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public H5050HeatPumpRatingPolicy HeatPumpRatingPolicy {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RetainPrintedReferenceHeatingFraction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050DeclaredReferenceHeatPumpRating? DeclaredReferenceHeatPumpRating {get;init;}
    public static EawReferenceCompatibleSettings FromRequest(EawCalculationRequest request)
    {
        if ((request.ActualReferenceMethod is null)==(request.ReferenceComparisonMethod is null))
            throw new InvalidOperationException("Select exactly one comparison state.");
        if(request.ActualReferenceMethod is {} a)
            return new(request.ComparisonReferenceVentilation?EawReferenceCompatibleState.ReferenceVentilation:EawReferenceCompatibleState.Actual,request.ClimateBasis,a.SourceId,null,a.DesignOutdoorTemperatureCelsius,a.ClimateClasses,a.LocalHeatPumpEquipment);
        var r=request.ReferenceComparisonMethod!;
        return new(EawReferenceCompatibleState.Allowable,request.ClimateBasis,r.SourceId,r.Benchmark,null,r.ClimateClasses){RetainPrintedReferenceHeatingFraction=r.RetainPrintedReferenceHeatingFraction,HeatPumpRatingPolicy=r.HeatPumpRatingPolicy,DeclaredReferenceHeatPumpRating=r.DeclaredReferenceHeatPumpRating};
    }
    internal static EawCalculationPolicies ResolveOperatingPolicies(EawCalculationRequest request,H5056HeatingDhwDefinition installed)
    {
        // NWG secondary district comparison uses calendar-hour internal gains in both states.
        var policies=request.Policies;
        if(request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
           H5056ResolvedHeatingEquipment.TryGeneration(installed,out var row) && row.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary)
            policies=policies with {InternalGainTimeBasis=MonthlyTimeBasisPolicy.CalendarMonthHours};
        return policies;
    }

    public EawCalculationRequest ApplyTo(EawCalculationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (State is not (EawReferenceCompatibleState.Actual or EawReferenceCompatibleState.ReferenceVentilation or EawReferenceCompatibleState.Allowable) || ClimateBasis is null || !Enum.IsDefined(ClimateBasis.Value) ||
            string.IsNullOrWhiteSpace(MethodSourceId) || request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null ||
            request.ClimateOverride is not null ||
            request.UseOibReferenceBoilerCoefficientsInAllowableScenarios)
            throw new InvalidOperationException("REF7E: explicit state, climate, method source and one matching authored zone/plant are required; no competing method or climate override.");
        var installed=H505xPhysicalInputBinding.RequireLocalHeating(request);
        var classes=ClimateClasses;
        if(classes is not null){classes.RequireBasis(ClimateBasis.Value);classes=classes with {Hours=classes.CopyHours()};}
        // Numerical and graph materialization consume the same bound equipment rows.
        var policies=ResolveOperatingPolicies(request,installed);
        if(State is EawReferenceCompatibleState.Actual or EawReferenceCompatibleState.ReferenceVentilation)
        {
            if(HeatPumpRatingPolicy!=H5050HeatPumpRatingPolicy.ComparativeBuildingSizing || RetainPrintedReferenceHeatingFraction || DeclaredReferenceHeatPumpRating is not null || Benchmark is not null || H5056ActualReferenceMethod.IsElectricalHeatPump(request.HeatingDhwDefinitions.Single())!=(LocalHeatPumpEquipment is not null))
                throw new InvalidOperationException("REF7E: actual systems may not specify an allowable benchmark; local electrical HP requires explicit equipment ratings.");
            var method=new H5056ActualReferenceMethod(MethodSourceId,DesignOutdoorTemperatureCelsius,classes){LocalHeatPumpEquipment=LocalHeatPumpEquipment};
            var next=request with {ClimateBasis=ClimateBasis.Value,ActualReferenceMethod=method,Policies=policies,ComparisonReferenceVentilation=State==EawReferenceCompatibleState.ReferenceVentilation};
            EawReferenceCompatibleRequestGuard.Validate(next);
            H5056ActualReferenceIntegration.Resolve(next);
            return next;
        }
        if(Benchmark is null || !Enum.IsDefined(Benchmark.Value) || DesignOutdoorTemperatureCelsius is not null || LocalHeatPumpEquipment is not null)
            throw new InvalidOperationException("REF7E: allowable comparison requires explicit benchmark; installed HP ratings/design temperature cannot be inherited.");
        var reference=new H5050ReferenceComparisonMethod(Benchmark.Value,MethodSourceId,classes){RetainPrintedReferenceHeatingFraction=RetainPrintedReferenceHeatingFraction,HeatPumpRatingPolicy=HeatPumpRatingPolicy,DeclaredReferenceHeatPumpRating=DeclaredReferenceHeatPumpRating};
        var target=request with {ClimateBasis=ClimateBasis.Value,ReferenceComparisonMethod=reference,Policies=policies};
        EawReferenceCompatibleRequestGuard.Validate(target);
        reference.Validate(target);
        return target;
    }
}
