using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Source-owned equipment/climate inputs for the existing catalog-backed plant.
/// No case selector, expected energy, requested comparison state or result data.
/// This transitional contract does not claim independent physical generator authoring.
/// </summary>
public sealed record H5050DeclaredElectricalStorage(double UsableCapacityKilowattHours,double MaximumChargePowerKilowatts,string SourceId)
{
    public void Validate()
    {
        if(!double.IsFinite(UsableCapacityKilowattHours)||UsableCapacityKilowattHours<=0||
            !double.IsFinite(MaximumChargePowerKilowatts)||MaximumChargePowerKilowatts<=0||string.IsNullOrWhiteSpace(SourceId))
            throw new InvalidOperationException("REF11Q: finite positive battery capacity, charge power and provenance required.");
    }
}

public sealed record H5056InstalledCatalogInputs(string SourceId,
    H5050AllowableHwbDiagnostic.DesignBenchmark DesignBenchmark,
    double? SiteDesignOutdoorTemperatureCelsius=null,
    H5056ComparisonClimateClasses? ReferenceTemperatureClasses=null,
    H5056ComparisonClimateClasses? SiteTemperatureClasses=null,
    H5056LocalHeatPumpEquipment? LocalHeatPumpEquipment=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeComparativeEnergy { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeReferenceVentilation { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeAllClimateStates { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050DeclaredReferenceHeatPumpRating? DeclaredReferenceHeatPumpRating {get;init;}

    // Separate installed storage owner. Physical declarations do not establish dispatch or statutory closure.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050DeclaredElectricalStorage? DeclaredElectricalStorage { get; init; }

    // Explicit, independently sourced PV conversion factors; never derived from validation targets.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ConversionFactorProfile? ElectricityMonthlyFactors { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeActualOnlyServices { get; init; }

    /// <summary>Explicit compatibility request for historical HEB-only consumers.
    /// Ordinary source-authored catalog requests execute available energy states by default.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LegacyHebOnly { get; init; }

    internal H5056InstalledCatalogInputs ResolveProductionDefault(EawCalculationRequest request)
    {
        var source=Freeze();
        if(source.LegacyHebOnly || source.IncludeActualOnlyServices || source.IncludeComparativeEnergy ||
            !H5050CatalogComparisonEnergy.Supports(request)) return source;
        // Select only the existing admitted topology; no validation IDs, expected values,
        // inferred equipment or temperature classes. Missing inputs remain missing.
        var definition=request.HeatingDhwDefinitions.Single();
        var roomRef=H5056ActualReferenceMethod.IsRoom(definition) && H5050CatalogComparisonEnergy.SupportsReferenceVentilation(request);
        var six=!roomRef && H5050CatalogComparisonEnergy.SupportsReferenceVentilation(request) &&
            (!H5050ReferenceComparisonMethod.IsHeatPumpReference(definition.Preset) || source.SiteTemperatureClasses is not null);
        return (source with {IncludeComparativeEnergy=true,IncludeReferenceVentilation=roomRef,IncludeAllClimateStates=six}).Freeze();
    }

    public H5056InstalledCatalogInputs Freeze()
    {
        if(LegacyHebOnly && (IncludeComparativeEnergy || IncludeReferenceVentilation || IncludeAllClimateStates || IncludeActualOnlyServices))
            throw new InvalidOperationException("REF11U: legacy HEB-only and energy settlement requests are mutually exclusive.");
        if(IncludeActualOnlyServices && (!IncludeComparativeEnergy || IncludeReferenceVentilation || IncludeAllClimateStates || ElectricityMonthlyFactors is not null || DeclaredReferenceHeatPumpRating is not null || DeclaredElectricalStorage is not null))
            throw new InvalidOperationException("REF9S: actual-only service comparison is exclusive of reference states and PV factor inputs.");
        DeclaredReferenceHeatPumpRating?.Validate();
        DeclaredElectricalStorage?.Validate();
        if(DeclaredElectricalStorage is not null && LegacyHebOnly)
            throw new InvalidOperationException("REF12F: declared storage requires the PV energy operator; HEB-only is not supported.");
        H5050ConversionFactorProfile? frozenFactors=null;
        if(ElectricityMonthlyFactors is {} factors)
        {
            if(LegacyHebOnly || factors.Carrier!=H5050EnergyCarrier.Electricity)
                throw new InvalidOperationException("REF9S: explicit monthly electricity factors require PV comparative energy.");
            try { frozenFactors=H5050MonthlyConversionFactorCatalog.CreateExternalResolver(new[]{factors})(H5050EnergyCarrier.Electricity); }
            catch(ArgumentException e){throw new InvalidOperationException("REF9S: invalid independently sourced monthly factors.",e);}
        }
        if((IncludeAllClimateStates || IncludeReferenceVentilation) && !IncludeComparativeEnergy) throw new InvalidOperationException("REF9R: reference ventilation requires comparative energy.");
        if(string.IsNullOrWhiteSpace(SourceId) || !Enum.IsDefined(DesignBenchmark) ||
            SiteDesignOutdoorTemperatureCelsius is double t && (!double.IsFinite(t)||t < -80||t > 20))
            throw new InvalidOperationException("REF9C: valid plant source and design criterion required.");
        H5056ComparisonClimateClasses? Copy(H5056ComparisonClimateClasses? c,ClimateBasis basis)
        {
            if(c is null)return null;
            c.RequireBasis(basis);return c with {Hours=c.CopyHours()};
        }
        return this with {IncludeReferenceVentilation=IncludeReferenceVentilation||IncludeAllClimateStates,ReferenceTemperatureClasses=Copy(ReferenceTemperatureClasses,ClimateBasis.Reference),SiteTemperatureClasses=Copy(SiteTemperatureClasses,ClimateBasis.Site),ElectricityMonthlyFactors=frozenFactors};
    }
}

/// <summary>Wire existing actual and allowable operators through one ordinary installed calculation.
/// This lane retains the existing catalog service topology and explicitly remains HEB-only.
/// </summary>
public sealed record H5050BlockedSiteThermalState(double AllowableTransmissionWK,double ReferenceVentilationWK,double FrozenReferenceRatingKw,double LocalDesignCandidateKw,IReadOnlyList<double> MonthlyUsefulHeatingKwh)
{
    public IReadOnlyList<H5050B12LGainMonth>? GainBoundary { get; init; }
    // Building-only HWB and equipment useful heat are separate thermal boundaries.
    // A capacity hold is not a calculated HEB.
    public IReadOnlyList<H5050BuildingOnlyHeatingMonth>? BuildingOnlyBoundary { get; init; }
}
public sealed record H5050BuildingOnlyHeatingMonth(int Month,double LossesKwh,double GainsWithoutDhwKwh,double NumericalParameter,double UsefulHeatingKwh)
{
    public static H5050BuildingOnlyHeatingMonth Calculate(int month,double losses,double gains,double a)
    {
        if(month is <1 or >12 || !double.IsFinite(losses) || !double.IsFinite(gains) || !double.IsFinite(a) || a<=0)
            throw new ArgumentException("Invalid building-only thermal boundary");
        return new(month,losses,gains,a,H5050EquationKernel.AllowableMonthlyUsefulHeating(losses,gains,a));
    }
}
internal sealed class H5050CatalogSiteCapacityException(string message,H5050BlockedSiteThermalState thermal):InvalidOperationException(message)
{
    public H5050BlockedSiteThermalState Thermal { get; }=thermal;
}

public static class H5056InstalledCatalogMigration
{
    /// <summary>Activate the already qualified local-gas operator from explicit physical rows,
    /// not a caller-selected catalog, case ID or output target. The assessment is supplied by
    /// the project; the climate comes from the registered site dataset or the declared site NAT.
    /// This does not upgrade the operator's non-statutory source status.</summary>
    /// <summary>Expose the existing local-gas ownership check to the production UI.
    /// No new calculation or independent sizing rule is introduced.</summary>
    public static bool SupportsDeclaredLocalGas(EawCalculationRequest request) => BindDeclaredLocalGas(request) is not null;

    internal static EawCalculationRequest? BindDeclaredLocalGas(EawCalculationRequest request)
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
            return null;
        var d=request.HeatingDhwDefinitions.Single();
        if(d.Preset!=H5056HeatingDhwPreset.EfhGasCombination70_55 || d.ZoneId!=request.Project.UseZones.Single().Id ||
            d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.AnnexCProjectPlant is not null ||
            d.PhysicalHeatPumpServices is not null || string.IsNullOrWhiteSpace(d.SourceId) || !H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(d))
            return null;
        var benchmark=request.Project.RegulatoryContext.AssessmentType switch
        {
            AssessmentType.NewBuilding => H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation => H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _ => (H5050AllowableHwbDiagnostic.DesignBenchmark?)null
        };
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

    /// <summary>Resolve the existing typed physical input without selecting a validation case.
    /// The caller's climate/assessment input is explicit and must agree with the project.
    /// This does not promote a comparative operator to ValidatedProduction.</summary>
    internal static EawCalculationRequest BindPhysicalSelection(EawCalculationRequest request,H5056InstalledPhysicalSelection source)
    {
        if(request.InstalledCatalogInputs is not null || request.SiteDesignTemperature is not null ||
            request.Project.UseZones.Count!=1 || request.StopAfterBuildingDemandStage!=12)
            throw new InvalidOperationException("REF12E: exclusive single-zone physical selection and climate owner required.");
        var frozen=source.Freeze();
        var zone=request.Project.UseZones.Single();
        if(zone.Id!=frozen.ZoneId || zone.UsageProfileId.Value!=frozen.Equipment.UsageProfileId)
            throw new InvalidOperationException("REF12E: physical equipment zone or usage profile mismatch.");
        var benchmark=request.Project.RegulatoryContext.AssessmentType switch {
            AssessmentType.NewBuilding=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
            AssessmentType.MajorRenovation=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
            _=>(H5050AllowableHwbDiagnostic.DesignBenchmark?)null};
        if(benchmark is null || benchmark!=frozen.ClimateAndAssessment.DesignBenchmark)
            throw new InvalidOperationException("REF12E: physical selection benchmark does not match project assessment.");
        var definition=frozen.Materialize();
        if(request.HeatingDhwDefinitions.Count!=0 && (request.HeatingDhwDefinitions.Count!=1 ||
            System.Text.Json.JsonSerializer.Serialize(request.HeatingDhwDefinitions.Single())!=System.Text.Json.JsonSerializer.Serialize(definition)))
            throw new InvalidOperationException("REF12E: conflicting installed equipment definitions.");
        // The existing catalog adapter retains all its own exclusivity, topology and
        // climate guards. No numerical fallback or independent source is manufactured.
        // The qualified batch convention uses the already tested calendar-month gain basis.
        // It is scoped to the existing exact physical operator, not a global policy change.
        var policies=(H5050BatchValidatedProductionAdmission.IsCandidate(frozen,definition)||H5050BatchValidatedProductionAdmission.IsActualPairCandidate(frozen,request,definition)||H5050BatchValidatedProductionAdmission.IsCapacityHeldActualCandidate(frozen,request,definition)||H5050BatchValidatedProductionAdmission.IsApEquivalentLocalCandidate(frozen,request,definition))
            ? request.Policies with {InternalGainTimeBasis=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours}
            : request.Policies;
        return request with {InstalledPhysicalSelection=null,InstalledCatalogInputs=frozen.ClimateAndAssessment,
            HeatingDhwDefinitions=new[]{definition},Policies=policies};
    }

    public sealed record Execution(EawOrchestrationResult ActualRun,EawReferenceCompatibleResult Actual,EawReferenceCompatibleResult Allowable)
    {
        internal H5050MonthlyStateSchedule.Batch StateBatch { get; init; } = new();
        public EawReferenceCompatibleResult? ReferenceVentilation { get; init; }
        public EawOrchestrationResult? ReferenceVentilationRun { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? ReferenceVentilationHold { get; init; }
        public Execution? OtherClimate { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public Execution? OtherActualOnly { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? OtherActualHold { get; init; }
        public EawReferenceCompatibleResult? AllowableSite { get; init; }
        /// <summary>Missing Zul SK is never represented by zero or copied RK energy.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? AllowableSiteCapacityHold { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050BlockedSiteThermalState? AllowableSiteThermalHold { get; init; }
        public EawOrchestrationResult? ReferenceRun { get; init; }
        // Runtime-only receipt: prove the actual site reference evaluation, not a copied RK ledger.
        internal H5050MaximumReferenceDiagnostic.Receipt? SiteReferenceReceipt { get; init; }
        // Diagnostic evidence only; never enumerated as a settled H5050 state.
        internal H5050MaximumReferenceDiagnostic.Receipt? BlockedMixedSiteReceipt { get; init; }
        internal H5050ScenarioResult? MixedRkAccountingCandidate { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5050DeclaredElectricalStorage? DeclaredElectricalStorage { get; init; }

        // Single state identity contract for production-facing reporting and validation.
        // Missing Zul SK is never converted to an empty/zero ledger.
        public IReadOnlyList<(H5050ScenarioKind Kind,EawReferenceCompatibleResult Result,EawOrchestrationResult? Run)> EnumerateStates()
        {
            var states=new List<(H5050ScenarioKind Kind,EawReferenceCompatibleResult Result,EawOrchestrationResult? Run)>();
            void Add(EawReferenceCompatibleResult r,EawOrchestrationResult? run)
            {
                var kind=H5050MonthlyStateSchedule.Identity(r.State,r.ClimateBasis);
                if(r.StatutoryAdmission||r.ComparativeH5050 is {} energy && (energy.IsComplete||energy.Scenario!=kind||!energy.HeatingEnergyDemand.ToArray().SequenceEqual(r.MonthlyHebKilowattHours))||
                    states.Any(x=>x.Kind==kind))throw new InvalidOperationException("REF11Q: invalid or duplicate comparative state");
                states.Add((kind,r,run));
            }
            Add(Actual,ActualRun);
            if(ReferenceVentilation is {} rv)Add(rv,ReferenceVentilationRun);
            Add(Allowable,null);
            if(OtherActualOnly is {} partial)
            {
                if(OtherActualHold is not null)throw new InvalidOperationException("REF12F: contradictory partial Actual receipt.");
                if(OtherClimate is not null ||
                    partial.OtherClimate is not null || partial.OtherActualOnly is not null ||
                    Actual.ComparativeH5050 is null || partial.Actual.ComparativeH5050 is null ||
                    (Allowable.ComparativeH5050 is not null && ReferenceRun?.ReferenceComparison?.MixedServiceComparison is null) || partial.Allowable.ComparativeH5050 is not null ||
                    !Allowable.MonthlyHebKilowattHours.SequenceEqual(partial.Allowable.MonthlyHebKilowattHours))
                    throw new InvalidOperationException("REF12F: incompatible partial Actual pair.");
                Add(partial.Actual,partial.ActualRun);
                if(partial.ReferenceVentilation is {} partialRef)Add(partialRef,partial.ReferenceVentilationRun);
            }
            if(OtherClimate is {} other)
            {
                Add(other.Actual,other.ActualRun);
                Add(other.ReferenceVentilation??throw new InvalidOperationException("REF11Q: missing independent Ref"),other.ReferenceVentilationRun);
                if(AllowableSite is {} site)
                {
                    if(AllowableSiteCapacityHold is not null||AllowableSiteThermalHold is not null)throw new InvalidOperationException("REF11Q: conflicting Zul SK state and hold");
                    Add(site,null);
                }
                else if(string.IsNullOrWhiteSpace(AllowableSiteCapacityHold)||AllowableSiteThermalHold is null)throw new InvalidOperationException("REF11Q: missing independent Zul SK");
                if(states.Count!=(AllowableSite is null?5:6)||states.Any(s=>s.Result.ComparativeH5050 is null))
                    throw new InvalidOperationException("REF11Q: invalid independent comparative state set");
            }
            else if(AllowableSite is {} mixedSite && OtherActualOnly is not null &&
                ReferenceRun?.ReferenceComparison?.MixedServiceComparison is not null && SiteReferenceReceipt?.MixedServiceComparison is not null &&
                AllowableSiteCapacityHold is null && AllowableSiteThermalHold is null)Add(mixedSite,null);
            else if(AllowableSite is not null||AllowableSiteCapacityHold is not null||AllowableSiteThermalHold is not null)throw new InvalidOperationException("REF11Q: site state without other climate");
            return states.AsReadOnly();
        }
    }
    /// <summary>Publish only already settled, independent carrier balances through the common
    /// H5050 result contract. The explicit catalog route remains non-statutory. A blocked
    /// equipment state is absent from energy results, not represented by a zero ledger.</summary>
    internal static void PublishComparativeEnergy(Execution execution)
    {
        var run=execution.ActualRun;
        if(run.H5050FinalEnergy is not null || run.Exception is not null)
            throw new InvalidOperationException("REF11T: competing H5050 owner or failed actual run.");
        var entries=execution.EnumerateStates();
        var energies=entries.Select(x=>x.Result.ComparativeH5050).OfType<H5050ScenarioResult>().OrderBy(x=>x.Scenario).ToArray();
        if(energies.Length==0)return; // HEB-only callers retain their original contract.
        var diagnostics=new List<Diagnostic>();
        if(entries.Any(x=>x.Result.ComparativeH5050 is null))
            diagnostics.Add(new Diagnostic("REF11T_HEB_ONLY_STATE",DiagnosticSeverity.Warning,
                "HEB-only states retained in the independent receipt; no EEB or carrier ledger is manufactured for them."));
        foreach(var branch in new[]{execution,execution.OtherActualOnly}.OfType<Execution>())
            if(branch.ReferenceVentilationHold is {} refHold)diagnostics.Add(new Diagnostic("REF12H9_ROOM_REF_HOLD",DiagnosticSeverity.Warning,$"{branch.Actual.ClimateBasis}: {refHold}"));
        if(execution.OtherActualHold is {} actualHold)
            diagnostics.Add(new Diagnostic("REF12F_OTHER_ACTUAL_HOLD",DiagnosticSeverity.Warning,actualHold));
        if(execution.AllowableSiteCapacityHold is {} hold)
            diagnostics.Add(new Diagnostic("REF11P_ZUL_SK_CAPACITY_HOLD",DiagnosticSeverity.Warning,hold));
        H5050ComparativeResultPublisher.Publish(run,energies,H5050CatalogComparisonEnergy.ProfileId,diagnostics,execution.ReferenceRun?.ReferenceComparison);
    }
    /// <summary>Actual service-only result. Reuses the compatible NWG heating operator and
    /// existing H5057/H5058 operators; no Ref/Zul rows are synthesized.</summary>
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
        var d=request.HeatingDhwDefinitions.Single();
        if(d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.AnnexCProjectPlant is not null || d.PhysicalHeatPumpServices is not null ||
            d.ZoneId!=request.Project.UseZones.Single().Id || !H5056ActualReferenceMethod.Supports(d.Preset) || !H5050ReferenceComparisonMethod.Supports(d.Preset))
            throw new InvalidOperationException("REF9C: unsupported catalog-backed plant; independent physical generator contracts must use their own route.");
        if(source.DeclaredReferenceHeatPumpRating is not null && !H5050ReferenceComparisonMethod.IsHeatPumpReference(d.Preset))
            throw new InvalidOperationException("REF11N: declared reference HP rating requires an HP reference topology.");
        if(source.DeclaredElectricalStorage is not null && (!H5050CatalogComparisonEnergy.IsPv(d)||!H5056HeatingDhwCatalog.Metadata(d.Preset).Features.HasFlag(H5056SystemFeature.ElectricalStorage)))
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
        var seed=new H5056HeatingDhwDefinition(d.ZoneId,d.Preset,source.SourceId+"; independent reference-family seed") {
            DwellingUnitContext=d.DwellingUnitContext,
            DhwTopology=officeDistrict?d.DhwTopology:null,
            HeatingDistributionAuthoring=officeDistrict?d.HeatingDistributionAuthoring:null };
        var allowable=new EawReferenceCompatibleSettings(EawReferenceCompatibleState.Allowable,ClimateBasis.Reference,source.SourceId,
            source.DesignBenchmark,ClimateClasses:H5050ReferenceComparisonMethod.NeedsClimateClasses(d)?source.ReferenceTemperatureClasses:null){DeclaredReferenceHeatPumpRating=source.DeclaredReferenceHeatPumpRating}
            .ApplyTo(request with {HeatingDhwDefinitions=new[]{seed},RltDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>()});
        return new(actual,allowable,source.IncludeReferenceVentilation?actual with {ComparisonReferenceVentilation=true}:null,d);
    }

    public static EawOrchestrationResult CalculateActualServices(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token=default)
        => new At2025EawCalculationOrchestrator().ExecuteCatalogActualServices(request,input,token);
    public static Execution Calculate(EawCalculationRequest request,H5056InstalledCatalogInputs input,CancellationToken token=default)
        => new At2025EawCalculationOrchestrator().ExecuteCatalogStates(request,input,token);
}
