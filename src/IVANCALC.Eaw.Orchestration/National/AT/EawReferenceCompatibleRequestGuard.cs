using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Orchestration;

internal static class EawReferenceCompatibleRequestGuard
{
    private static bool H5056_1PhysicalBoiler(EawCalculationRequest r)=>IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ActualReferenceMethod.IsPhysicalActualPlant(r.HeatingDhwDefinitions.Single());
    public static void Validate(EawCalculationRequest r,bool verifiedCommonReferenceReplay=false)
    {
        if(verifiedCommonReferenceReplay)
        {
            // Only the native orchestrator, after its exclusive common-owner
            // request validation, can select this internal component replay.
            // This does not admit a source-closed or statutory H5050 state.
            if(!r.ComparisonReferenceVentilation||r.CommonMonthlyHeatingSource is null||
                r.GroupedCanonicalGraph is null||r.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding||
                r.ActualReferenceMethod is not null||r.ReferenceComparisonMethod is not null||
                r.OrdinaryDistrictEvidence is not null||r.IndependentMonthlyPlantGroups is not null||r.SharedMonthlyPlan is not null)
                throw new InvalidOperationException("Common reference ventilation replay requires the validated exclusive NWG owner.");
        }
        else if(r.ComparisonReferenceVentilation && r.OrdinaryDistrictEvidence is not null)
            H5050OrdinaryDistrictProduction.Validate(r);
        else if(r.ComparisonReferenceVentilation && r.IndependentMonthlyPlantGroups is {} groups)
        {
            // REF14B6 narrow additional owner: same independently validated group topology,
            // natural ventilation, residential heating+DHW and no competing comparison method.
            groups.ValidateTopology(r.Project.UseZones.Select(z=>z.Id));
            if(r.SharedMonthlyPlan is not null||r.ActualReferenceMethod is not null||r.ReferenceComparisonMethod is not null||
                r.HeatingDhwDefinitions.Count!=0||r.RltDefinitions.Count!=0||r.CoolingDefinitions.Count!=0||
                r.Project.RegulatoryContext.BuildingCategory is not (BuildingCategory.SingleFamilyHouse or BuildingCategory.MultiFamilyHouse)||
                r.Project.VentilationDefinitions.Any(x=>x.Mode!=VentilationMode.Natural))
                throw new InvalidOperationException("REF14B6: independent reference ventilation requires exclusive residential physical plant groups and natural ventilation.");
        }
        else if(r.ComparisonReferenceVentilation && r.SharedMonthlyPlan is not {CalculateBothActualClimates:true,IncludeReferenceVentilation:true} && !(r.ActualReferenceMethod is not null && H5050CatalogComparisonEnergy.SupportsReferenceVentilation(r)) && (r.ActualReferenceMethod is null || r.ReferenceComparisonMethod is not null ||
            r.HeatingDhwDefinitions.Count!=1 || !H5056_1PhysicalBoiler(r) || r.RltDefinitions.Count!=0 ||
            r.Project.VentilationDefinitions.Any(x=>x.Mode!=IVANCALC.Eaw.Core.Model.VentilationMode.Natural)))
            throw new InvalidOperationException("Reference ventilation comparison currently requires physical EFH plant and natural ventilation.");
        bool annexC=r.HeatingDhwDefinitions.Any(d=>d.AnnexCProjectPlant is not null);
        if(annexC && (r.ActualReferenceMethod is not null || r.ReferenceComparisonMethod is not null || r.NativeSolarThermalPostingsByClimate.Count!=0))
            throw new InvalidOperationException("REF8D: project Annex C cannot be inherited by a comparison/reference or competing solar route.");
        if(r.ActualReferenceMethod is null && r.ReferenceComparisonMethod is null && !annexC)return;
        if(r.ActualReferenceMethod is not null && r.ReferenceComparisonMethod is not null)
            throw new InvalidOperationException("REF7D: select exactly one actual or allowable comparison state.");
        if(r.NativeSolarThermalPostingsByClimate.Count!=0)
        {
            if(r.ActualReferenceMethod is null || r.ReferenceComparisonMethod is not null || r.HeatingDhwDefinitions.Count!=1 ||
                r.Project.UseZones.Count!=1 || !H5056ActualReferenceMethod.IsPhysicalHeatPump(r.HeatingDhwDefinitions.Single()) ||
                r.NativeSolarThermalPostingsByClimate.Count!=2)
                throw new InvalidOperationException("REF7Q: settled separate solar receipts currently cover physical HP Real/Ref only, not allowable reference.");
            var d=r.HeatingDhwDefinitions.Single();
            var rk=r.ResolveNativeSolarThermalPostings(ClimateBasis.Reference);var sk=r.ResolveNativeSolarThermalPostings(ClimateBasis.Site);
            if(rk.Count!=1 || sk.Count!=1 || !rk.TryGetValue(d.ZoneId,out var pRk) || !sk.TryGetValue(d.ZoneId,out var pSk) || ReferenceEquals(pRk,pSk))
                throw new InvalidOperationException("REF7Q: separately settled RK/SK receipts for the same zone required.");
            _=H5056PhysicalSolarIntegration.ValidateSeparateStorage(d,pRk);
            _=H5056PhysicalSolarIntegration.ValidateSeparateStorage(d,pSk);
            var topologyRk=pRk.Settlements.Select(x=>(x.Source.DeviceId,x.StorageOwnerId,x.Source.Method)).Distinct().ToHashSet();
            if(!topologyRk.SetEquals(pSk.Settlements.Select(x=>(x.Source.DeviceId,x.StorageOwnerId,x.Source.Method))))
                throw new InvalidOperationException("REF7Q: same installed solar topology required across climates.");
        }
        if(r.StopAfterBuildingDemandStage!=12 || r.MonthlyEnergyNeedOverride is not null || r.ActivateNativeEn48InNationalCalculate ||
            r.NativeBoilerCandidates.Count!=0 || r.NativeHeatPumpCandidates.Count!=0 || r.NativeAcceptedHydronicPumpCandidates.Count!=0 ||
            r.NativeAcceptedLuminaireCandidates.Count!=0 || r.NativeSharedHeatPumpPlantEvidence.Count!=0 ||
            r.NativeChpCandidates.Count!=0 || r.NativeDistrictEnergyCandidates.Count!=0 || r.NativeEn48HeatingCandidates.Count!=0 ||
            r.NativeSharedThermalServicePlansByClimate.Count!=0 || r.NativeR13HvacGraph is not null || r.NativeR13HvacSourceYears.Count!=0 ||
            r.NativeFrozenPumps.Count!=0 || r.NativePumpHourlySources.Count!=0 || r.NativeHourlyCircuitSourceYears.Count!=0 ||
            r.NativeHourlyPumpThermalRoutings.Count!=0 || r.NativeHourlyPumpOperatingPoints.Count!=0 || r.NativePumpHydraulicControls.Count!=0 ||
            r.NativeCircuitHydraulicControls.Count!=0 || r.NativePumpH5050Bindings.Count!=0 || r.NativeElectricDeviceBindings.Count!=0 ||
            r.NativeUnifiedStorageEvidenceByClimate.Count!=0 || r.NativeUnifiedStorageAtomicBindingsByClimate.Count!=0 || r.NativeUnifiedSharedPlantBindingsByClimate.Count!=0 ||
            r.NativeWindElectricalCandidates.Count!=0 || r.NativeElectricalBusEvidence.Count!=0 || r.NativeHourlyElectricalBusEvidence.Count!=0 ||
            r.NativeAhuElectricalPostings.Count!=0 || r.UnifiedVentilationPostings.Count!=0)
            throw new InvalidOperationException("REF7D: reference-compatible calculation must not inherit competing native physical postings.");
    }
}
