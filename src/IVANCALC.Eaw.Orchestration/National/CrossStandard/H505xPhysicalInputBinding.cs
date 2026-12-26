using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Bind the existing physical provider definitions to the project zone and
/// ventilation roster before monthly materialization. No second equipment registry,
/// invented generator identity, energy allocation, preset selection or admission.
/// Multiple zone circuits and cooling paths remain legal at this structural boundary;
/// the numerical operator separately owns allocation and technology applicability.</summary>
internal static class H505xPhysicalInputBinding
{
    // One assessment mapping shared by declared heating, ordinary gas and air-service materialization.
    internal static H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveAssessmentBenchmark(EawProject project)
        =>project.RegulatoryContext.AssessmentType switch
        {
            AssessmentType.NewBuilding=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _=>null
        };

    /// <summary>Resolve the existing typed physical input without selecting a validation case.
    /// The caller's climate/assessment input is explicit and must agree with the project.
    /// This does not promote a comparative operator to ValidatedProduction.</summary>
    internal static EawCalculationRequest MaterializeLocalHeating(EawCalculationRequest request,H5056InstalledPhysicalSelection source,bool national=false)
    {
        if(request.InstalledCatalogInputs is not null || request.SiteDesignTemperature is not null ||
            request.Project.UseZones.Count!=1 || request.StopAfterBuildingDemandStage!=12)
            throw new InvalidOperationException("REF12E: exclusive single-zone physical selection and climate owner required.");
        var frozen=source.Freeze();
        var zone=request.Project.UseZones.Single();
        if(zone.Id!=frozen.ZoneId || zone.UsageProfileId.Value!=frozen.Equipment.UsageProfileId)
            throw new InvalidOperationException("REF12E: physical equipment zone or usage profile mismatch.");
        var benchmark=ResolveAssessmentBenchmark(request.Project);
        if(benchmark is null || benchmark!=frozen.ClimateAndAssessment.DesignBenchmark)
            throw new InvalidOperationException("REF12E: physical selection benchmark does not match project assessment.");
        if(request.HeatingDhwDefinitions.Count>1)
            throw new InvalidOperationException("REF12E: conflicting installed equipment definitions.");
        var definition=request.HeatingDhwDefinitions.SingleOrDefault()??frozen.Materialize();
        frozen.RequireBoundDefinition(definition);
        // The existing catalog adapter retains all its own exclusivity, topology and
        // climate guards. No numerical fallback or independent source is manufactured.
        // A finalized EPB Model row is the numerical input after exact
        // declaration parity. Only a direct legacy declaration without a
        // bound row requires materialization here.
        var heating=request.HeatingDhwDefinitions.Count==0
            ?Array.AsReadOnly(new[]{definition}):request.HeatingDhwDefinitions;
        var bound=request with {InstalledPhysicalSelection=null,HeatingDhwDefinitions=heating};
        return national?frozen.BindNationalOperatingInputs(bound):frozen.BindValidatedOperatingInputs(bound);
    }

    internal static void ValidateServiceBindings(EawProject project,
        IReadOnlyList<H5056HeatingDhwDefinition> heating,
        IReadOnlyList<H5057RltDefinition> rlt,
        IReadOnlyList<H5058CoolingDefinition> cooling)
    {
        var zones=project.UseZones.Select(z=>z.Id).ToHashSet();
        if(zones.Count!=project.UseZones.Count||heating.Any(d=>!zones.Contains(d.ZoneId))||
            heating.Select(d=>d.ZoneId).Distinct().Count()!=heating.Count)
            throw new InvalidOperationException("Physical heating definitions must bind uniquely to the declared zone roster.");
        var ventilation=project.VentilationDefinitions.Select(v=>v.Id).ToHashSet();
        if(ventilation.Count!=project.VentilationDefinitions.Count||
            rlt.Select(d=>d.VentilationId).Distinct().Count()!=rlt.Count||
            rlt.Any(d=>!ventilation.Contains(d.VentilationId))||
            project.VentilationDefinitions.Any(v=>v.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("Physical air-service definitions must bind to the declared ventilation and zone roster.");
        if(cooling.Any(d=>d.ZoneIds.Count==0||d.ZoneIds.Distinct().Count()!=d.ZoneIds.Count||
            d.ZoneIds.Any(z=>!zones.Contains(z))))
            throw new InvalidOperationException("Physical cooling definitions must bind to declared zones without duplicate destinations.");
    }

    // Existing local numerical scopes require exactly one heating definition;
    // this is not a restriction on the general building equipment graph.
    internal static H5056HeatingDhwDefinition RequireLocalHeating(EawCalculationRequest request,ZoneId? expectedZone=null)
    {
        ValidateServiceBindings(request.Project,request.HeatingDhwDefinitions,request.RltDefinitions,request.CoolingDefinitions);
        if(request.Project.UseZones.Count!=1||request.HeatingDhwDefinitions.Count!=1||
            expectedZone is {} owner&&request.Project.UseZones[0].Id!=owner)
            throw new InvalidOperationException("Local monthly equipment requires the matching single physical zone and heating definition.");
        return request.HeatingDhwDefinitions[0];
    }

    /// <summary>One independent reference-family boundary. Preserve only the
    /// declared dwelling context and explicitly required distribution geometry.
    /// No installed generator classification, physical rating, renewable or
    /// storage authority is copied into the independent plant definition.</summary>
    internal static H5056HeatingDhwDefinition IndependentHeatingSeed(H5056HeatingDhwDefinition installed,
        H5056HeatingDhwPreset referenceFamily,string sourceId,bool retainOfficeDistribution)
        => new(installed.ZoneId,referenceFamily,sourceId) {
            DwellingUnitContext=installed.DwellingUnitContext,
            DhwTopology=retainOfficeDistribution?installed.DhwTopology:null,
            HeatingDistributionAuthoring=retainOfficeDistribution?installed.HeatingDistributionAuthoring:null };

    /// <summary>Independent site building basis for fixed reference equipment.
    /// The established office comparison retains its required pipe inputs;
    /// installed ventilation equipment and RLT electrical services do not own Zul.</summary>
    internal static EawCalculationRequest MaterializeIndependentSiteBasis(EawCalculationRequest request,
        H5056HeatingDhwDefinition installed,string sourceId,bool retainOfficeDistribution)
    {
        var seed=IndependentHeatingSeed(installed,H5050ReferenceComparisonMethod.Seed(installed.Preset),
            sourceId,retainOfficeDistribution);
        var project=NaturalVentilationProject(request.Project,true,null);
        return request with {Project=project,ClimateBasis=ClimateBasis.Site,HeatingDhwDefinitions=new[]{seed},RltDefinitions=Array.Empty<H5057RltDefinition>()};
    }

    // One conversion of the physical ventilation boundary. Local reference-family
    // designs retain an already natural project verbatim; the office heating-only
    // basis additionally requires the independently resolved hygienic usage rate.
    internal static EawProject NaturalVentilationProject(EawProject project,bool retainAlreadyNatural,double? hygienicRate)
    {
        if(retainAlreadyNatural&&hygienicRate is null&&project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural))
            return project;
        return project with {VentilationDefinitions=project.VentilationDefinitions.Select(v=>v with {
            Mode=VentilationMode.Natural,HygienicAirChangeRatePerHour=hygienicRate??v.HygienicAirChangeRatePerHour,
            MechanicalVentilatedVolumeFraction=0,MechanicalAirFlowCubicMetresPerHour=null,
            HeatRecoveryTemperatureEfficiency=null,HeatRecoveryMoistureEfficiency=null,HeatRecoveryDuctCorrectionFactor=1,
            GroundHeatExchangerEfficiencyHeating=0,GroundHeatExchangerEfficiencyCooling=0,NightVentilationAvailable=false,SummerBypassAvailable=false}).ToArray()};
    }

    /// <summary>Independent office heating-only thermal boundary. This is not a
    /// final Zul equipment state; the established independent sizing operator
    /// consumes the basis. Installed process-air and cooling owners are excluded.</summary>
    internal static EawCalculationRequest MaterializeIndependentOfficeHeatingBasis(EawCalculationRequest request,ClimateBasis basis)
    {
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var zone=request.Project.UseZones.Single();
        var profile=zone.ResolveUsageProfile(profiles);
        _=request.Project.VentilationDefinitions.Single(); // retain admitted local office scope
        var independentProject=NaturalVentilationProject(request.Project,false,profile.HygienicAirChangePerHour) with {
            UseZones=new[]{zone with {IsCooled=false}},ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        return request with {Project=independentProject,ClimateBasis=basis,
            PreBalanceTransfers=EawPreBalanceTransfers.FromCurrentProjectContracts(independentProject,null,null),
            RltDefinitions=Array.Empty<H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>(),
            ApNaturalReferenceVentilation=false,EnableApEquivalentH5050Settlement=false,
            ComparativeReferencePlant=null,ComparativeAllowablePlant=null};
    }

    internal static bool IsDeclaredLocalGas(EawCalculationRequest request)
    {
        if(request.StopAfterBuildingDemandStage!=12 || request.InstalledCatalogInputs is not null || request.ActualReferenceMethod is not null ||
            request.ReferenceComparisonMethod is not null || request.ComparisonReferenceVentilation ||
            request.CatalogActualServicesOnly || request.EnableApEquivalentRltCoolingComparison ||
            request.EnableApEquivalentH5050Settlement || request.ComparativeReferencePlant is not null ||
            request.ComparativeAllowablePlant is not null || request.SharedMonthlyPlan is not null ||
            request.ClimateOverride is not null || request.UseOibReferenceBoilerCoefficientsInAllowableScenarios ||
            request.CoupledNightCalendar!=H5057NightCalendarMode.Disabled || request.Project.UseZones.Count!=1 ||
            request.HeatingDhwDefinitions.Count!=1 || request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse ||
            request.Project.UseZones.Any(z=>z.IsCooled) || request.Project.VentilationDefinitions.Count==0 ||
            request.Project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural) || request.RltDefinitions.Count!=0 ||
            request.CoolingDefinitions.Count!=0 || request.PhotovoltaicDefinitions.Count!=0 || request.LightingDefinitions.Count!=0 ||
            request.NativeSolarThermalPostingsByClimate.Count!=0 || request.ExternalSystemEnergy!=new H5050ExternalSystemEnergy() ||
            request.ExternalMonthlyConversionFactors.Count!=0 || request.DistrictCoolingConversionApproval is not null ||
            request.NativeR14DirectGenerationStatus is not null || request.NativeR15SharedStorageDispatchStatus is not null)
            return false;
        var d=request.HeatingDhwDefinitions.Single();
        if(d.Preset!=H5056HeatingDhwPreset.EfhGasCombination70_55 || d.ZoneId!=request.Project.UseZones.Single().Id ||
            d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.AnnexCProjectPlant is not null ||
            d.PhysicalHeatPumpServices is not null || string.IsNullOrWhiteSpace(d.SourceId) || !H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(d))
            return false;
        return true;
    }

    internal static EawCalculationRequest? BindDeclaredLocalGas(EawCalculationRequest request)
    {
        if(!IsDeclaredLocalGas(request))return null;
        var d=request.HeatingDhwDefinitions.Single();
        var benchmark=H505xPhysicalInputBinding.ResolveAssessmentBenchmark(request.Project);
        if(benchmark is null)return null;
        // Validate the existing operator and every competing ownership guard before dispatch.
        var method=new H5056ActualReferenceMethod("Declared local gas: "+d.SourceId);
        var clean=request with {SiteDesignTemperature=null};
        var probe=clean with {ActualReferenceMethod=method};
        EawReferenceCompatibleRequestGuard.Validate(probe);
        H5056ActualReferenceIntegration.Resolve(probe);
        if(!H5050CatalogComparisonEnergy.SupportsReferenceVentilation(clean))return null;
        double? nat=null;
        var source=method.SourceId;
        if(request.SiteDesignTemperature is {} design)
        {
            design.Validate();
            if(request.Project.Location.CadastralCommunityNumber!=design.CadastralCommunityNumber ||
                Math.Abs(request.Project.Location.ElevationMetres-design.ElevationMetres)>1e-8)
                throw new InvalidOperationException("REF12B: declared site NAT belongs to a different project location.");
            nat=design.Celsius;
            source+="; declared site NAT: "+design.SourceId;
        }
        return clean with {InstalledCatalogInputs=new H5056InstalledCatalogInputs(source,benchmark.Value,nat)
            {IncludeComparativeEnergy=true,IncludeAllClimateStates=true}};
    }

    internal sealed record ClimateInputs(EawCalculationRequest Actual,EawCalculationRequest Allowable,
        EawCalculationRequest? ReferenceVentilation,H5056HeatingDhwDefinition Installed);

    internal static ClimateInputs PrepareClimateInputs(EawCalculationRequest request,H5056InstalledCatalogInputs source)
    {
        if(request.Project.UseZones.Count!=1 || request.HeatingDhwDefinitions.Count!=1 || request.ActualReferenceMethod is not null ||
            request.ReferenceComparisonMethod is not null || request.ComparisonReferenceVentilation || request.ClimateOverride is not null ||
            request.SiteDesignTemperature is not null || request.CoolingDefinitions.Count!=0 || request.PhotovoltaicDefinitions.Count!=0 ||
            request.NativeSolarThermalPostingsByClimate.Count!=0 || request.ExternalSystemEnergy!=new IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ExternalSystemEnergy() ||
            request.ExternalMonthlyConversionFactors.Count!=0 || request.DistrictCoolingConversionApproval is not null)
            throw new InvalidOperationException("REF9C: one source-owned catalog heating/DHW plant; competing calculation owners are not supported.");
        var d=H505xPhysicalInputBinding.RequireLocalHeating(request);
        if(d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.AnnexCProjectPlant is not null || d.PhysicalHeatPumpServices is not null ||
            !H5056ActualReferenceMethod.Supports(d.Preset) || !H5050ReferenceComparisonMethod.Supports(d.Preset))
            throw new InvalidOperationException("REF9C: unsupported catalog-backed plant; independent physical generator contracts must use their own route.");
        if(source.DeclaredReferenceHeatPumpRating is not null && !H5050ReferenceComparisonMethod.IsHeatPumpReference(d.Preset))
            throw new InvalidOperationException("REF11N: declared reference HP rating requires an HP reference topology.");
        if(source.DeclaredElectricalStorage is not null && (!H5050CatalogComparisonEnergy.IsPv(d)||!H5056ResolvedHeatingEquipment.Services(d).HasFlag(H5056SystemFeature.ElectricalStorage)))
            throw new InvalidOperationException("REF11Q: declared storage requires installed PV/storage topology; no implicit change of equipment owner.");
        H5056PhysicalOperatorResolution.ValidateBoundRows(d);
        if(source.IncludeComparativeEnergy && !H5050CatalogComparisonEnergy.Supports(request))
            throw new InvalidOperationException("REF9Q: comparative carrier settlement requires an admitted residential compatible service topology without competing systems.");
        if(source.IncludeReferenceVentilation && !H5050CatalogComparisonEnergy.SupportsReferenceVentilation(request))
            throw new InvalidOperationException("REF9R: reference ventilation is not admitted for this service topology.");
        var hp=H5056ActualReferenceMethod.IsElectricalHeatPump(d);
        var needsRk=hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(d);
        if(needsRk!=(source.ReferenceTemperatureClasses is not null) || hp!=(source.LocalHeatPumpEquipment is not null) ||
            (hp && request.ClimateBasis==ClimateBasis.Site && source.SiteTemperatureClasses is null) || (!hp && !H5050ReferenceComparisonMethod.IsHeatPumpReference(d.Preset) && !H5056ActualReferenceMethod.IsRoom(d) && source.SiteTemperatureClasses is not null))
            throw new InvalidOperationException("REF9C: missing or inapplicable source climate/rating inputs.");
        if(source.ElectricityMonthlyFactors is not null && !H5050CatalogComparisonEnergy.IsPv(d))
            throw new InvalidOperationException("REF9S: external monthly factor input currently covers direct-electric PV only.");
        var actualClasses=hp?(request.ClimateBasis==ClimateBasis.Reference?source.ReferenceTemperatureClasses:source.SiteTemperatureClasses):null;
        var actual=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Actual,request.ClimateBasis,source.SourceId,
            DesignOutdoorTemperatureCelsius:request.ClimateBasis==ClimateBasis.Site?source.SiteDesignOutdoorTemperatureCelsius:null,
            ClimateClasses:actualClasses,LocalHeatPumpEquipment:source.LocalHeatPumpEquipment).ApplyTo(source.ElectricityMonthlyFactors is {} f ? request with {ExternalMonthlyConversionFactors=new[]{f}} : request);
        // Construct a reference-family seed, not a second actual installation. The existing
        // allowable operator replaces the installed equipment. Only unit context and the
        // office-specific physical pipe inputs already required by that operator are retained.
        var officeDistrict=request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding &&
            H5056ResolvedHeatingEquipment.TryGeneration(d,out var row) && row.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary;
        var seed=IndependentHeatingSeed(d,d.Preset,source.SourceId+"; independent reference-family seed",officeDistrict);
        var allowable=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Allowable,ClimateBasis.Reference,source.SourceId,
            source.DesignBenchmark,ClimateClasses:H5050ReferenceComparisonMethod.NeedsClimateClasses(d)?source.ReferenceTemperatureClasses:null){DeclaredReferenceHeatPumpRating=source.DeclaredReferenceHeatPumpRating}
            .ApplyTo(request with {HeatingDhwDefinitions=new[]{seed},RltDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>()});
        return new(actual,allowable,source.IncludeReferenceVentilation?H5050MonthlyStateSchedule.MaterializeInstalled(actual,H5050MonthlyStateSchedule.InstalledIdentity(actual.ClimateBasis,true)):null,d);
    }

    internal static H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveAirBenchmark(EawCalculationRequest request,
        H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark,H5050ComparativePlantDefinition? AllowablePlant)
    {
        if(NwgAllowableHeatingBenchmark is not null) return NwgAllowableHeatingBenchmark;
        if(AllowablePlant is not null || request.HeatingDhwDefinitions.Count!=1 ||
            !H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(request.HeatingDhwDefinitions[0]))
            return null;
        return H505xPhysicalInputBinding.ResolveAssessmentBenchmark(request.Project);
    }

    /// <summary>Pre-execution comparative selection for the supported physical component scope.
    /// Physical topology only; no source text, case key, expected value or user convention flag.
    /// This does not confer national admission. Competing owners keep their original route.</summary>
    // A common physical fan or upstream heating source belongs to the shared
    // H505x handoff, not to the existing single-zone AirServices convention.
    // Reject even if a caller has marked the branch as source-closed.
    internal static bool HasSharedAirAuthority(EawCalculationRequest request) =>
        request.SharedHeatingInletSource is not null || request.SharedHeatingUpstreamSource is not null ||
        request.SharedHeatingPhysicalSource is not null || request.IndependentMonthlyPlantGroups is not null ||
        request.SharedMonthlyPlan is not null || request.GroupedNwgNetworkEvidence is not null ||
        request.RltDefinitions.Any(d=>d.SharedFanOwner is not null);

    internal static bool CanBindOrdinaryAir(EawCalculationRequest r)
    {
        if(HasSharedAirAuthority(r) || r.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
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

    // Legacy selection is a lossless import boundary only. The ordinary
    // authored request uses the same physical input binder with no creation
    // of an intermediate installed-air selection object.
    internal static EawCalculationRequest ImportAirServices(EawCalculationRequest request,H5050InstalledAirServiceSelection selection)
    {
        if(request.RltDefinitions.Count!=0||request.CoolingDefinitions.Count!=0)
            throw new InvalidOperationException("Competing installed and project air service definitions.");
        return BindAirServices(request,selection.SourceId,selection.RltDefinitions,selection.CoolingDefinitions,
            selection.ReferencePlant,selection.AllowablePlant,selection.NwgAllowableHeatingBenchmark);
    }

    internal static EawCalculationRequest BindOrdinaryAir(EawCalculationRequest request,string source,
        out H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark)
    {
        if(!CanBindOrdinaryAir(request))throw new InvalidOperationException("Physical air-service ownership unresolved.");
        benchmark=ResolveAirBenchmark(request,null,null);
        return BindAirServices(request,source,request.RltDefinitions,request.CoolingDefinitions,null,null,null);
    }

    private static EawCalculationRequest BindAirServices(EawCalculationRequest request,string SourceId,
        IReadOnlyList<H5057RltDefinition> RltDefinitions,IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions,
        H5050ComparativePlantDefinition? ReferencePlant,H5050ComparativePlantDefinition? AllowablePlant,
        H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark)
    {
        if(HasSharedAirAuthority(request) || string.IsNullOrWhiteSpace(SourceId) || RltDefinitions is null || CoolingDefinitions is null ||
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

    // Benchmark annual energy does not determine installed lighting power. Preserve the
    // explicit physical rating solely for the Annex A sizing input, without modifying
    // the H5059 energy result, or deriving a rating from annual energy.
    internal static H5059LightingResult? LightingForCapacity(EawCalculationRequest request,H5059LightingResult? lighting)
    {
        if(lighting is null || !lighting.IsCalculated || !request.CoolingDefinitions.Any(d=>d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.AnnexAAuto))return lighting;
        return lighting with {Zones=lighting.Zones.Select(z=>{
            var d=request.LightingDefinitions.Where(x=>x.H5059.ZoneId==z.ZoneId).Select(x=>x.H5059).ToArray();
            if(d.Length!=1 || d[0].Method!=H5059LightingMethod.Benchmark || d[0].SpecificConnectedLightingPowerWattsPerSquareMetre is not double p || !double.IsFinite(p) || p<=0 ||
                z.Segments.Count!=1 || z.Segments[0].Method!=d[0].Method || z.Segments[0].AreaFraction!=d[0].AreaFraction || z.Segments[0].SourceId!=d[0].SourceId)return z;
            return z with {Segments=new[]{z.Segments[0] with {SpecificConnectedLightingPowerWattsPerSquareMetre=p}}};
        }).ToArray()};
    }

    // Annex A consumes one resolved physical state and its original connected
    // equipment ratings, independent of the selected monthly method.
    internal static H5058CoolingCapacityResolutionResult ResolveCoolingCapacity(EawProject physical,
        EawCalculationRequest request,EawOrchestrationResult state,IUsageProfileService profiles)
        =>new H5058AnnexACapacityResolver().Resolve(physical,request.CoolingDefinitions,
            state.Transmission!,state.Ventilation!,state.ThermalStorage!,
            LightingForCapacity(request,state.H5059Lighting),profiles);
}

/// <summary>Installed services for a local monthly transaction. Bind the actual
/// inventory once, before climate work. Comparison plants own separate graphs.</summary>
public sealed class MonthlyServiceGraph
{
    private readonly H5056HeatingDhwDefinition installedHeating;
    public bool UsesLocalBranches=>installedHeating.OperatingBranches is not null;
    private readonly IReadOnlyList<H5057RltDefinition> installedAir;
    private readonly IReadOnlyList<H5058CoolingDefinition> installedCooling;
    public H505xTechnicalSystemBootstrapResult Projection {get;}
    internal H5056CoupledPlant? Plant {get;}
    internal H5056LocalHeatPumpEquipment? LocalHeatPump {get;private set;}
    internal H5050ConversionFactorProfile? InstalledElectricityFactors {get;private set;}
    internal H5056CoupledPlant? ForInstalledRows(IReadOnlyList<H5056HeatingDhwDefinition> rows)
        =>rows.Count==1&&ReferenceEquals(rows[0],installedHeating)?Plant:null;
    public IReadOnlyList<EawCanonicalGeneratorDispatch.Binding> Dispatch {get;}
    private MonthlyServiceGraph(H505xTechnicalSystemBootstrapResult projection,
        H5056HeatingDhwDefinition heating,IReadOnlyList<H5057RltDefinition> air,IReadOnlyList<H5058CoolingDefinition> cooling,bool releaseOwners)
    {
        installedAir=air;
        installedCooling=cooling;
        if(!projection.IsValid)
            throw new InvalidOperationException("Invalid installed equipment: "+string.Join(", ",projection.Findings.Select(f=>f.Message)));
        Projection=projection;
        Dispatch=Resolve(projection.Model);
        if(Dispatch.Any(b=>b.Path.Service==EawTechnicalService.DomesticHotWater))
            Plant=new H5056CoupledPlant(projection.Model,heating.ZoneId);
        installedHeating=releaseOwners&&Plant is not null?Plant.BindLocalWater(heating):heating;
    }

    public static IReadOnlyList<EawCanonicalGeneratorDispatch.Binding> Resolve(EawTechnicalSystemModel model)
    {
        var topology=EawTechnicalSystemTopologyResolver.Resolve(model);
        if(!topology.IsCalculationReady||topology.Paths.Count==0)
            throw new InvalidOperationException("Incomplete monthly service network: "+string.Join(", ",topology.Findings));
        var paths=topology.Paths.Select(p=>EawCanonicalGeneratorDispatch.Bind(topology,p)).ToArray();
        var machines=model.GeneratorUnits.ToDictionary(g=>g.Id,StringComparer.Ordinal);
        foreach(var machine in machines.Values)
            foreach(var service in new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.DomesticHotWater,
                EawTechnicalService.SpaceCooling,EawTechnicalService.AirCooling})
                if(machine.Services.HasFlag(service)&&!paths.Any(b=>b.Path.Service==service&&b.Candidates.Any(c=>c.GeneratorId==machine.Id)))
                    throw new InvalidOperationException($"Unserved generator capability {machine.Id} / {service}.");
        foreach(var priority in model.DispatchPolicies.SelectMany(policy=>policy.GeneratorPriorities))
            if(!machines.TryGetValue(priority.GeneratorUnitId,out var unit)||(unit.Services & priority.Services)!=priority.Services)
                throw new InvalidOperationException("Dispatch requests a service outside a machine's capabilities.");
        return Array.AsReadOnly(paths);
    }

    internal H5056HeatingDhwDefinition RequireHeating(EawCalculationRequest source)
    {
        if(source.HeatingDhwDefinitions.Count!=1||!ReferenceEquals(source.HeatingDhwDefinitions[0],installedHeating)||
            !ReferenceEquals(source.RltDefinitions,installedAir)||!ReferenceEquals(source.CoolingDefinitions,installedCooling))
            throw new InvalidOperationException("The released monthly service definitions changed after graph binding.");
        return installedHeating;
    }

    // Only physical declarations cross this boundary. Do not construct a
    // comparison plan, even when the national kernel subsequently holds.
    internal static EawCalculationRequest BindProduction(EawCalculationRequest source)
    {
        var selection=source.InstalledPhysicalSelection?.Freeze();
        var cell=source.InstalledT59ApSelection;
        var catalog=source.InstalledCatalogInputs?.Freeze();
        var air=source.InstalledAirServiceSelection;
        if(new object?[]{selection,cell,catalog,air}.Count(x=>x is not null)>1)
            throw new InvalidOperationException("Competing local heating declarations.");
        if(air is not null)
        {
            if(air.ReferencePlant is not null||air.AllowablePlant is not null||air.NwgAllowableHeatingBenchmark is not null)
                throw new InvalidOperationException("Explicit air comparison plants require historical replay.");
            var rows=H505xPhysicalInputBinding.ImportAirServices(source,air);
            source=source with {InstalledAirServiceSelection=null,RltDefinitions=rows.RltDefinitions,
                CoolingDefinitions=rows.CoolingDefinitions};
        }
        if(catalog is not null)
        {
            var owner=H505xPhysicalInputBinding.RequireLocalHeating(source);
            if(catalog.DesignBenchmark!=H505xPhysicalInputBinding.ResolveAssessmentBenchmark(source.Project)||
               catalog.LegacyHebOnly||catalog.IncludeActualOnlyServices||
               catalog.DeclaredReferenceHeatPumpRating is not null||catalog.DeclaredElectricalStorage is not null)
                throw new InvalidOperationException("Unresolved legacy assessment authority. Supply typed equipment or request historical replay.");
            H5056PhysicalOperatorResolution.ValidateBoundRows(owner);
            source=source with {InstalledCatalogInputs=null};
        }
        if(selection is null&&cell is null&&catalog is null&&air is null&&
           !H505xPhysicalInputBinding.CanBindOrdinaryAir(source)&&
           (H505xPhysicalInputBinding.HasSharedAirAuthority(source)||source.CommonMonthlyHeatingSource is not null||
            source.OrdinaryDistrictEvidence is not null||source.InstalledChpSelection is not null||
            !H505xPhysicalInputBinding.IsDeclaredLocalGas(source)))
            return source;
        var plant=cell?.InstalledPlant();
        if(cell is not null && plant is null)
            throw new InvalidOperationException("Missing physical fuel cell or DHW owner.");
        var assessment=selection?.ClimateAndAssessment??catalog;
        var hp=assessment?.LocalHeatPumpEquipment;
        var declared=selection is null?source:H505xPhysicalInputBinding.MaterializeLocalHeating(source,selection,true);
        declared=EawSiteDesignTemperature.BindImported(declared,
            assessment?.SiteDesignOutdoorTemperatureCelsius??cell?.SiteDesignTemperatureCelsius,
            assessment?.SourceId??cell?.SourceId);
        _=Bind(declared,out var graph,plant,hp,releaseOwners:true);
        // Keep the operating policy resolved during physical materialization.
        // Passing the pre-binding source here discarded the validated time basis.
        return graph.NationalRequest(declared,assessment);
    }

    private EawCalculationRequest NationalRequest(EawCalculationRequest source,H5056InstalledCatalogInputs? assessment)
    {
        // Exclusivity and declaration parity were checked before the graph was released.
        // Transfer the resolved project policies, including a qualified gain
        // time basis. Historical climate-class and dispatch conventions are not inferred.
        var request=source with {InstalledPhysicalSelection=null,InstalledT59ApSelection=null,
            Policies=EawReferenceCompatibleSettings.ResolveOperatingPolicies(source,installedHeating),
            HeatingDhwDefinitions=Array.AsReadOnly(new[]{installedHeating}),RltDefinitions=installedAir,
            CoolingDefinitions=installedCooling,InstalledServices=this,NationalServices=this};
        if(assessment?.ElectricityMonthlyFactors is {} factors)
        {
            if(request.ExternalMonthlyConversionFactors.Count!=0)
                throw new InvalidOperationException("Competing monthly conversion factor owners.");
            InstalledElectricityFactors=factors;
            request=request with {ExternalMonthlyConversionFactors=new[]{factors}};
        }
        RequireNationalInput(request);
        return request;
    }

    internal static void RequireNationalInput(EawCalculationRequest source)
    {
        if(source.InstalledPhysicalSelection is not null||source.InstalledCatalogInputs is not null||
           source.InstalledAirServiceSelection is not null||source.InstalledT59ApSelection is not null||
           source.InstalledChpSelection is not null||source.ActualReferenceMethod is not null||
           source.ReferenceComparisonMethod is not null||source.ComparisonReferenceVentilation||source.CatalogActualServicesOnly||
           source.EnableApEquivalentH5050Settlement||source.EnableApEquivalentRltCoolingComparison||
           source.ComparativeAllowablePlant is not null||source.ComparativeReferencePlant is not null||
           source.CommonMonthlyHeatingSource is not null||source.GroupedNwgNetworkEvidence is not null||
           source.SharedMonthlyPlan is not null||source.IndependentMonthlyPlantGroups is not null||
           source.OrdinaryDistrictEvidence is not null||source.ThermalDhwNetwork is not null||
           source.MonthlyEnergyNeedOverride is not null||H505xPhysicalInputBinding.HasSharedAirAuthority(source)||
           source.StopAfterBuildingDemandStage!=12||source.CoupledNightCalendar!=H5057NightCalendarMode.Disabled)
            throw new InvalidOperationException("National local monthly execution requires exclusive physical service inputs.");
    }

    internal H5050ReferenceEquipmentPlan ReferencePlan(H5056HeatingDhwDefinition actual,BuildingCategory category)
    {
        var plan=H5050ReferenceEquipmentPlanner.ResolveServicePlans(actual,category);
        if(plan.ReferenceGenerator is not null || !ReferenceEquals(actual,installedHeating) ||
           category!=BuildingCategory.SingleFamilyHouse || LocalHeatPump is not {BackupBoilerKilowatts:>0} hp ||
           H5056ResolvedHeatingEquipment.GeneratorKind(actual)!=H5056GeneratorKind.BivalentHeatPump ||
           actual.DhwTopology?.GeneratorConnection!=H5056DhwGeneratorConnection.SharedHeatingGenerator)
            return plan;
        var heat=Dispatch.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
        var water=Dispatch.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater);
        if(heat.Mode!=EawDispatchMode.BivalentAlternative || heat.Candidates.Count!=2 ||
           heat.Path.ZoneId!=actual.ZoneId || water.Path.ZoneId!=actual.ZoneId ||
           water.RequireSingleGenerator()!=heat.Candidates[0].GeneratorId ||
           heat.Candidates[0].Priority>=heat.Candidates[1].Priority ||
           heat.Constraints.Count!=1 || heat.Constraints[0].Kind!=EawDispatchConstraintKind.BalancePointTemperature)
            return plan;
        return H5050ReferenceEquipmentPlanner.ResolveAlternativePrimary(actual,category,HeatPumpInputs(hp));
    }

    internal H5056LocalHeatPumpEquipment HeatPumpInputs(H5056LocalHeatPumpEquipment declared)
    {
        var heat=Dispatch.Single(b=>b.Path.Service==EawTechnicalService.SpaceHeating);
        var bivalent=heat.Mode==EawDispatchMode.BivalentAlternative;
        if(heat.Candidates.Count!=(bivalent?2:1)||heat.Candidates[0].NominalKw is not double compressor)
            throw new InvalidOperationException("Missing compressor rating or ambiguous heat pump dispatch.");
        var resolved=declared with {NominalHeatPumpKilowatts=compressor};
        if(bivalent)
        {
            var water=Dispatch.Single(b=>b.Path.Service==EawTechnicalService.DomesticHotWater);
            var tank=Projection.Model.StorageUnits.Single(s=>s.Id==water.Path.StorageUnitIds.Single());
            if(heat.Candidates[1].NominalKw is not double backup||water.RequireSingleGenerator()!=heat.Candidates[0].GeneratorId||
               tank.VolumeLitres is not double litres||tank.EquipmentMultiplicity is >1)
                throw new InvalidOperationException("Bivalent backup or compressor cylinder is missing or ambiguous.");
            resolved=resolved with {BackupBoilerKilowatts=backup,DhwStorageLitres=litres};
        }
        if(resolved!=declared)
            throw new InvalidOperationException("Connected heat pump, backup or cylinder differs from the declared installation.");
        return resolved.Validate(!bivalent);
    }

    internal static EawCalculationRequest Bind(EawCalculationRequest request,out MonthlyServiceGraph graph,
        H505xTechnicalSystemBootstrap.LocalPlant? plant=null,H5056LocalHeatPumpEquipment? heatPump=null,bool releaseOwners=false)
    {
        var heating=H505xPhysicalInputBinding.RequireLocalHeating(request);
        var air=Array.AsReadOnly(request.RltDefinitions.ToArray());
        var cooling=Array.AsReadOnly(request.CoolingDefinitions.ToArray());
        if(plant is not null&&heatPump is not null)
            throw new InvalidOperationException("Competing local heating plants.");
        var projection=heatPump is null
            ?H505xTechnicalSystemBootstrap.Materialize(new[]{heating},air,cooling,plant:plant)
            :H505xTechnicalSystemBootstrap.MaterializeHeatPump(heating,heatPump,air,cooling);
        if(releaseOwners&&plant is not null)heating=plant.ReleaseWater(heating,projection.Model);
        graph=new MonthlyServiceGraph(projection,heating,air,cooling,releaseOwners);
        if(releaseOwners && heatPump is not null)graph.LocalHeatPump=graph.HeatPumpInputs(heatPump);
        heating=graph.installedHeating;
        var paths=graph.Dispatch;
        var heat=paths.Where(b=>b.Path.Service==EawTechnicalService.SpaceHeating).ToArray();
        if(heat.Length!=1||heat[0].Path.ZoneId!=heating.ZoneId)
            throw new InvalidOperationException("Missing or ambiguous local heating service.");
        var water=paths.Where(b=>b.Path.Service==EawTechnicalService.DomesticHotWater).ToArray();
        var owner=plant?.DhwGeneratorId??heating.DhwTopology?.GeneratorPhysicalId;
        if(owner is not null&&(water.Length!=1||water[0].Path.ZoneId!=heating.ZoneId||water[0].RequireSingleGenerator()!=owner))
            throw new InvalidOperationException("DHW service does not reach its declared generator.");
        foreach(var row in cooling.Where(d=>d.SystemKind!=H5058CoolingSystemKind.None))
            foreach(var zone in row.ZoneIds)
                if(!paths.Any(b=>b.Path.ZoneId==zone&&b.Path.Service is EawTechnicalService.SpaceCooling or EawTechnicalService.AirCooling))
                    throw new InvalidOperationException("Cooling service has no connected source for "+zone);
        return request with {InstalledServices=graph,HeatingDhwDefinitions=Array.AsReadOnly(new[]{heating}),
            RltDefinitions=air,CoolingDefinitions=cooling};
    }
}
