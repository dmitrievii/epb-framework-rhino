using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Physical RLT/cooling input to Calculate for the existing AP-compatible convention.
/// No result vectors or statutory override. Building, heating and lighting remain request-owned.</summary>
public sealed record H5050InstalledAirServiceSelection(string SourceId,
    IReadOnlyList<H5057RltDefinition> RltDefinitions,
    IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? ReferencePlant {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? AllowablePlant {get;init;}

    // Explicit benchmark selection; result is not a full air-service allowance.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark {get;init;}

    // REF12H13: ordinary typed NWG requests use the same assessment mapping
    // as the existing physical heating selection. Explicit comparator overrides
    // remain non-certifying; an independently authored allowable plant wins.
    internal H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveAllowableBenchmark(EawCalculationRequest request)
        =>ResolveBenchmark(request,NwgAllowableHeatingBenchmark,AllowablePlant);

    private static H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveBenchmark(EawCalculationRequest request,
        H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark,H5050ComparativePlantDefinition? AllowablePlant)
    {
        if(NwgAllowableHeatingBenchmark is not null) return NwgAllowableHeatingBenchmark;
        if(AllowablePlant is not null || request.HeatingDhwDefinitions.Count!=1 ||
            !H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(request.HeatingDhwDefinitions[0]))
            return null;
        return request.Project.RegulatoryContext.AssessmentType switch
        {
            AssessmentType.NewBuilding => H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation => H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _ => null
        };
    }

    /// <summary>Pre-execution comparative selection for the supported physical component scope.
    /// Physical topology only; no source text, case key, expected value or user convention flag.
    /// This does not confer national admission. Competing owners keep their original route.</summary>
    // A common physical fan or upstream heating source belongs to the shared
    // H505x handoff, not to the existing single-zone AirServices convention.
    // Reject even if a caller has marked the branch as source-closed.
    private static bool HasSharedPhysicalAuthority(EawCalculationRequest request) =>
        request.SharedHeatingInletSource is not null || request.SharedHeatingUpstreamSource is not null ||
        request.SharedHeatingPhysicalSource is not null || request.IndependentMonthlyPlantGroups is not null ||
        request.SharedMonthlyPlan is not null || request.GroupedNwgNetworkEvidence is not null ||
        request.RltDefinitions.Any(d=>d.SharedFanOwner is not null);

    public static bool CanAutoBind(EawCalculationRequest r)
    {
        if(HasSharedPhysicalAuthority(r) || r.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            r.Project.UseZones.Count!=1 || r.Project.VentilationDefinitions.Count!=1 ||
            r.HeatingDhwDefinitions.Count!=1 || r.LightingDefinitions.Count!=1 ||
            !H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(r.HeatingDhwDefinitions[0]) ||
            r.RltDefinitions.Count+r.CoolingDefinitions.Count==0 ||
            r.InstalledAirServiceSelection is not null || r.InstalledCatalogInputs is not null || r.InstalledPhysicalSelection is not null ||
            r.InstalledChpSelection is not null || r.InstalledT59ApSelection is not null || r.SharedMonthlyPlan is not null ||
            r.EnableApEquivalentRltCoolingComparison || r.EnableApEquivalentH5050Settlement ||
            r.ComparativeReferencePlant is not null || r.ComparativeAllowablePlant is not null ||
            r.ActualReferenceMethod is not null || r.ReferenceComparisonMethod is not null || r.ComparisonReferenceVentilation || r.CatalogActualServicesOnly ||
            r.CoupledNightCalendar!=H5057NightCalendarMode.Disabled || r.MonthlyEnergyNeedOverride is not null || r.StopAfterBuildingDemandStage!=12 ||
            r.ClimateOverride is not null || r.UseOibReferenceBoilerCoefficientsInAllowableScenarios ||
            r.Project.ExternalBalanceTransfers.ZoneTransfers.Count!=0 || r.PreBalanceTransfers.RltAirChangeTransfers.Count!=0 ||
            r.ExternalSystemEnergy!=new IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ExternalSystemEnergy() ||
            r.PhotovoltaicDefinitions.Count!=0 || r.ExternalMonthlyConversionFactors.Count!=0 || r.DistrictCoolingConversionApproval is not null ||
            r.ActivateNativeEn48InNationalCalculate || r.NativeEn48HeatingCandidates.Count!=0 || r.NativeDistrictEnergyCandidates.Count!=0 ||
            r.NativeBoilerCandidates.Count!=0 || r.NativeHeatPumpCandidates.Count!=0 || r.NativeChpCandidates.Count!=0 ||
            r.NativeAcceptedHydronicPumpCandidates.Count!=0 || r.NativeAcceptedLuminaireCandidates.Count!=0 || r.NativeSharedHeatPumpPlantEvidence.Count!=0 ||
            r.NativeSolarThermalPostingsByClimate.Count!=0 || r.NativeAhuElectricalPostings.Count!=0 || r.UnifiedVentilationPostings.Count!=0 ||
            r.NativeSharedThermalServicePlansByClimate.Count!=0 || r.NativeUnifiedStorageEvidenceByClimate.Count!=0 ||
            r.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0 || r.NativeUnifiedSharedPlantBindingsByClimate.Count!=0 ||
            r.NativeR13HvacGraph is not null || r.NativeR13HvacSourceYears.Count!=0 || r.NativeR14DirectGenerationStatus is not null || r.NativeR15SharedStorageDispatchStatus is not null ||
            r.NativeFrozenPumps.Count!=0 || r.NativePumpHourlySources.Count!=0 || r.NativeHourlyCircuitSourceYears.Count!=0 ||
            r.NativeHourlyPumpThermalRoutings.Count!=0 || r.NativeHourlyPumpOperatingPoints.Count!=0 || r.NativePumpHydraulicControls.Count!=0 ||
            r.NativeCircuitHydraulicControls.Count!=0 || r.NativePumpH5050Bindings.Count!=0 || r.NativeElectricDeviceBindings.Count!=0 ||
            r.NativeWindElectricalCandidates.Count!=0 || r.NativeElectricalBusEvidence.Count!=0 || r.NativeHourlyElectricalBusEvidence.Count!=0)
            return false;
        // A comparative convention must not displace a source-closed or independently
        // authored physical heating generator. The known source-open district preset
        // is the only eligible heating authority, even when native coverage expands.
        var heating=r.HeatingDhwDefinitions.Single();
        if(H5056ConventionalGeneratorSourceSemantics.SourceSemanticsClosedForPreset(heating.Preset) ||
            heating.NativeGeneratorIdentity is not null ||
            heating.GeneratorClassification is {IndependentProductionGenerator:true} ||
            heating.GeneratorClassification is {} generator &&
                (generator.GeneratorKind!=H5056GeneratorKind.DistrictHeating || generator.Fuel!=H5056EnergyCarrier.DistrictHeat)) return false;
        var z=r.Project.UseZones.Single(); var v=r.Project.VentilationDefinitions.Single();
        if(r.HeatingDhwDefinitions[0].ZoneId!=z.Id || v.ZoneIds.Count!=1 || v.ZoneIds[0]!=z.Id ||
            r.CoolingDefinitions.Count>1 || z.IsCooled!=(r.CoolingDefinitions.Count==1) ||
            r.CoolingDefinitions.Any(d=>!d.SourceInputsClosed || d.ZoneIds.Count!=1 || d.ZoneIds[0]!=z.Id || d.AnnexBSharedHeatGeneratorId is not null)) return false;
        if(v.Mode==VentilationMode.Natural)return r.RltDefinitions.Count==0;
        if(v.Mode!=VentilationMode.Mechanical || v.MechanicalVentilatedVolumeFraction!=1 || r.RltDefinitions.Count!=1)return false;
        var d=r.RltDefinitions[0];
        return d.VentilationId==v.Id && d.SourceInputsClosed && d.MonthlyNightVentilationDays is null &&
            d.MonthlyProcessCharacteristics is null && !d.IsCoupledNightCalendar && !d.IsComparativeNightCalendar;
    }

    /// <summary>Bind the already authored physical air equipment without a second copy of
    /// its parameters, fixture identifiers, or a numerical target. The caller must explicitly
    /// select the existing AP-compatible (non-certifying) convention.</summary>
    public static EawCalculationRequest FromAuthoredRequest(EawCalculationRequest request,string sourceId)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(HasSharedPhysicalAuthority(request) || request.InstalledAirServiceSelection is not null || string.IsNullOrWhiteSpace(sourceId))
            throw new InvalidOperationException("REF12H14: one explicit air-service source authority required.");
        var selection=new H5050InstalledAirServiceSelection(sourceId,
            Array.AsReadOnly(request.RltDefinitions.ToArray()),Array.AsReadOnly(request.CoolingDefinitions.ToArray()));
        return request with {InstalledAirServiceSelection=selection,
            RltDefinitions=Array.Empty<H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>()};
    }

    internal EawCalculationRequest Bind(EawCalculationRequest request)
    {
        if(request.RltDefinitions.Count!=0||request.CoolingDefinitions.Count!=0)
            throw new InvalidOperationException("Competing installed and project air service definitions.");
        return BindServices(request,SourceId,RltDefinitions,CoolingDefinitions,ReferencePlant,AllowablePlant,NwgAllowableHeatingBenchmark);
    }

    internal static EawCalculationRequest BindAuthored(EawCalculationRequest request,string source,
        out H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark)
    {
        if(!CanAutoBind(request))throw new InvalidOperationException("Physical air-service ownership unresolved.");
        benchmark=ResolveBenchmark(request,null,null);
        return BindServices(request,source,request.RltDefinitions,request.CoolingDefinitions,null,null,null);
    }

    private static EawCalculationRequest BindServices(EawCalculationRequest request,string SourceId,
        IReadOnlyList<H5057RltDefinition> RltDefinitions,IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions,
        H5050ComparativePlantDefinition? ReferencePlant,H5050ComparativePlantDefinition? AllowablePlant,
        H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark)
    {
        if(HasSharedPhysicalAuthority(request) || string.IsNullOrWhiteSpace(SourceId) || RltDefinitions is null || CoolingDefinitions is null ||
            RltDefinitions.Count+CoolingDefinitions.Count==0 ||
            request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            request.Project.UseZones.Count!=1 || request.Project.VentilationDefinitions.Count!=1 ||
            request.HeatingDhwDefinitions.Count!=1 || request.LightingDefinitions.Count!=1 ||
            request.InstalledPhysicalSelection is not null || request.InstalledCatalogInputs is not null ||
            request.EnableApEquivalentRltCoolingComparison || request.EnableApEquivalentH5050Settlement ||
            request.ComparativeReferencePlant is not null || request.ComparativeAllowablePlant is not null ||
            request.Project.ExternalBalanceTransfers.ZoneTransfers.Count!=0 ||
            request.PreBalanceTransfers.RltAirChangeTransfers.Count!=0 ||
            RltDefinitions.Any(d=>d.SharedFanOwner is not null || !d.SourceInputsClosed || d.MonthlyNightVentilationDays is not null ||
                d.MonthlyProcessCharacteristics is not null || d.IsCoupledNightCalendar || d.IsComparativeNightCalendar) ||
            CoolingDefinitions.Any(d=>!d.SourceInputsClosed))
            throw new InvalidOperationException("REF12F: exclusive, independently declared physical air services and AP-compatible source required.");
        if(NwgAllowableHeatingBenchmark is {} benchmark && (!Enum.IsDefined(benchmark) || AllowablePlant is not null ||
            !H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(request.HeatingDhwDefinitions.Single())))
            throw new InvalidOperationException("REF12H11: explicit existing NWG district heating benchmark and exclusive allowable authority required.");
        var z=request.Project.UseZones.Single();
        if(z.IsCooled!=(CoolingDefinitions.Count==1) || CoolingDefinitions.Count>1 ||
            CoolingDefinitions.Any(d=>d.ZoneIds.Count!=1 || d.ZoneIds[0]!=z.Id))
            throw new InvalidOperationException("REF12F: cooling/heating service ownership mismatch.");
        if(ReferencePlant is not null && (StringComparer.Ordinal.Equals(ReferencePlant.SourceId,SourceId)||ReferenceEquals(ReferencePlant.Project,request.Project)) ||
            AllowablePlant is not null && (StringComparer.Ordinal.Equals(AllowablePlant.SourceId,SourceId)||ReferenceEquals(AllowablePlant.Project,request.Project)) ||
            ReferencePlant is not null && AllowablePlant is not null && (StringComparer.Ordinal.Equals(ReferencePlant.SourceId,AllowablePlant.SourceId)||ReferenceEquals(ReferencePlant.Project,AllowablePlant.Project)))
            throw new InvalidOperationException("REF12G: independently authored reference/allowable project and source owners required.");
        var bound=request with {InstalledAirServiceSelection=null,
            ComparativeReferencePlant=ReferencePlant,ComparativeAllowablePlant=AllowablePlant,
            RltDefinitions=Array.AsReadOnly(RltDefinitions.ToArray()),CoolingDefinitions=Array.AsReadOnly(CoolingDefinitions.ToArray()),
            EnableApEquivalentRltCoolingComparison=true,EnableApEquivalentH5050Settlement=true};
        _=H505xPhysicalInputBinding.RequireLocalHeating(bound);
        return bound;
    }
}
