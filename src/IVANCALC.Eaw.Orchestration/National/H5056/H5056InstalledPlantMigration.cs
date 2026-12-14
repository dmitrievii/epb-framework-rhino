using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF9 first migration lane: select the existing Unified actual operator from
/// installed equipment and its owned services, not a validation fixture or output target.
/// The result remains a non-statutory physical actual receipt until national integration.
/// Other production owners retain their existing route.</summary>
public static class H5056InstalledPlantMigration
{
    public static bool TryBind(EawCalculationRequest request, out EawCalculationRequest? bound)
    {
        ArgumentNullException.ThrowIfNull(request);
        bound=null;
        if(request.InstalledCatalogInputs is not null || request.SharedMonthlyPlan is not null || request.ActualReferenceMethod is not null || request.ReferenceComparisonMethod is not null ||
            request.EnableApEquivalentRltCoolingComparison || request.EnableApEquivalentH5050Settlement || request.ComparativeReferencePlant is not null || request.ComparativeAllowablePlant is not null ||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled || request.CatalogActualServicesOnly ||
            request.NativeR14DirectGenerationStatus is not null || request.NativeR15SharedStorageDispatchStatus is not null ||
            request.ComparisonReferenceVentilation || request.Project.UseZones.Count!=1 || request.HeatingDhwDefinitions.Count!=1 ||
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse ||
            request.Project.UseZones.Any(z=>z.IsCooled) || request.Project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural) ||
            request.RltDefinitions.Count!=0 || request.CoolingDefinitions.Count!=0 || request.PhotovoltaicDefinitions.Count!=0 ||
            request.ClimateOverride is not null || request.SiteDesignTemperature is not null || request.MonthlyEnergyNeedOverride is not null ||
            request.NativeSolarThermalPostingsByClimate.Count!=0 || request.UseOibReferenceBoilerCoefficientsInAllowableScenarios ||
            request.ExternalSystemEnergy!=new H5050ExternalSystemEnergy() || request.ExternalMonthlyConversionFactors.Count!=0 || request.DistrictCoolingConversionApproval is not null)
            return false;
        var d=request.HeatingDhwDefinitions.Single();
        if(d.AnnexCProjectPlant is not null || d.ZoneId!=request.Project.UseZones.Single().Id ||
            !H5056ActualReferenceMethod.IsPhysicalActualPlant(d))return false;
        // REF7's ownership guard is reused: never suppress competing native energy postings.
        var candidate=request with {ActualReferenceMethod=new H5056ActualReferenceMethod("REF9 installed physical plant")};
        try { EawReferenceCompatibleRequestGuard.Validate(candidate); }
        catch(InvalidOperationException) { return false; }
        bound=candidate;
        return true;
    }

    /// <summary>REF9B: select existing six-state operators using the authored assessment.
    /// Existing buildings retain the actual-only lane. All results remain comparative.</summary>
    public static bool TrySelectSixStateStudy(EawCalculationRequest request,out EawHebStudy? study)
    {
        study=null;
        if(!TryBind(request,out _)) return false;
        var benchmark=request.Project.RegulatoryContext.AssessmentType switch
        {
            AssessmentType.NewBuilding => H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation => H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _ => (H5050AllowableHwbDiagnostic.DesignBenchmark?)null
        };
        if(benchmark is null)return false;
        var d=request.HeatingDhwDefinitions.Single();
        var hp=H5056ActualReferenceMethod.IsPhysicalHeatPump(d);
        if(d.PhysicalHeatPumpServices?.EffectiveBackup is {CompareAgainstMonovalentReference:false})return false;
        var candidate=new EawHebStudy(EawHebStudyMode.SixStateComparison,
            "REF9B installed physical six-state comparative benchmark: "+benchmark,benchmark)
        {RetainPrintedReferenceHeatingFraction=hp};
        _=candidate.Prepare(request);
        study=candidate;
        return true;
    }

    public sealed record StateThermalMetrics(IReadOnlyList<double> HeatingDemand,IReadOnlyList<double> CoolingDemand,IReadOnlyList<double> HeatingTechnologyEnergy);
    public sealed record SixStateExecution(EawHebStudyResult Study,EawOrchestrationResult SelectedActualRun,IReadOnlyDictionary<H5050ScenarioKind,StateThermalMetrics> StateMetrics)
    {
        // Retain the actual RK design receipt for common national aggregation. It is not a second posting.
        internal H5050MaximumReferenceDiagnostic.Receipt? IndependentReference { get; init; }
    }

    public static SixStateExecution? CalculateSixState(EawCalculationRequest request,CancellationToken cancellationToken=default)
        => new At2025EawCalculationOrchestrator().ExecutePhysicalSixState(request,cancellationToken);

    public static EawOrchestrationResult? Calculate(EawCalculationRequest request,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return TryBind(request,out var bound)?new At2025EawCalculationOrchestrator().Calculate(bound!,cancellationToken):null;
    }
}
