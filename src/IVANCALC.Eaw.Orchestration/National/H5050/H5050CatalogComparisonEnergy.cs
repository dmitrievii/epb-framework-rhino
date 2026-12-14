using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Settle the already executed REF9C service ledger, not the legacy H5056
/// replay. This is explicitly comparative: catalog supply class and H5056 compatibility
/// assumptions are retained. The existing statutory admission flags are not promoted.</summary>
public static class H5050CatalogComparisonEnergy
{
    public const string ProfileId="REF9Q-InstalledCatalogComparativeEnergy-v1";
    private static H5050EnergyCarrier? Carrier(H5056HeatingDhwDefinition d)
    {
        if(d.GeneratorClassification is not null || !H5056ActualReferenceMethod.Supports(d) ||
            !H5050ReferenceComparisonMethod.Supports(d.Preset) || !H5056ResolvedHeatingEquipment.TryGeneration(d,out var row))return null;
        var meta=H5056HeatingDhwCatalog.Metadata(d.Preset);
        var fuel=d.DirectEquipmentRows?.Carrier??meta.EnergyCarrier;
        return row.Route switch {
            H5056HeatingGenerationRoute.CombinedBoiler when row.Modulating && fuel==H5056EnergyCarrier.NaturalGas => H5050EnergyCarrier.GaseousFossil,
            H5056HeatingGenerationRoute.CombinedBoiler when row.Modulating && fuel==H5056EnergyCarrier.Biomass => H5050EnergyCarrier.SolidBiogenic,
            H5056HeatingGenerationRoute.CombinedDistrictSecondary or H5056HeatingGenerationRoute.CombinedDistrictTertiary or H5056HeatingGenerationRoute.SeparateDistrictTertiary when fuel==H5056EnergyCarrier.DistrictHeat => H5050EnergyFlowFactory.MapCarrier(fuel,d.Preset),
            _=>null};
    }
    private static bool IsOffice(EawCalculationRequest r)=>r.Project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
    internal static bool IsPv(H5056HeatingDhwDefinition d)=>d.GeneratorClassification is null && H5056ActualReferenceMethod.IsInfrared(d) &&
        H5056HeatingDhwCatalog.Metadata(d.Preset).Features.HasFlag(H5056SystemFeature.Photovoltaics);
    public static bool Supports(EawCalculationRequest r)=>r.Project.UseZones.Count==1 && r.HeatingDhwDefinitions.Count==1 &&
        !r.Project.UseZones.Any(z=>z.IsCooled) && r.CoolingDefinitions.Count==0 && r.PhotovoltaicDefinitions.Count==0 &&
        r.ExternalSystemEnergy==new H5050ExternalSystemEnergy() && (r.ExternalMonthlyConversionFactors.Count==0 || IsPv(r.HeatingDhwDefinitions.Single()) && r.ExternalMonthlyConversionFactors.Count==1 && r.ExternalMonthlyConversionFactors[0].Carrier==H5050EnergyCarrier.Electricity) &&
        (IsOffice(r)?r.LightingDefinitions.Count==1 && r.RltDefinitions.Count==0 && r.Project.VentilationDefinitions.All(x=>x.Mode==VentilationMode.Natural) &&
            Carrier(r.HeatingDhwDefinitions.Single())==H5050EnergyCarrier.DistrictHeatChp:
         (r.Project.RegulatoryContext.BuildingCategory is BuildingCategory.SingleFamilyHouse or BuildingCategory.MultiFamilyHouse) && r.LightingDefinitions.Count==0 &&
            r.HeatingDhwDefinitions.All(d=>Carrier(d) is not null || Advanced(d) || IsPv(d)));
    public const string OfficeServicesProfileId="REF9S-InstalledCatalogOfficeActualServices-v1";
    public static bool SupportsOfficeServices(EawCalculationRequest r)
    {
        if(!IsOffice(r)||r.Project.UseZones.Count!=1||r.HeatingDhwDefinitions.Count!=1||r.LightingDefinitions.Count!=1||r.PhotovoltaicDefinitions.Count!=0||
            r.ReferenceComparisonMethod is not null||r.ComparisonReferenceVentilation||r.ClimateOverride is not null||r.SiteDesignTemperature is not null||r.SharedMonthlyPlan is not null||
            r.ExternalSystemEnergy!=new H5050ExternalSystemEnergy()||r.ExternalMonthlyConversionFactors.Count!=0||r.DistrictCoolingConversionApproval is not null||
            r.NativeSolarThermalPostingsByClimate.Count!=0||r.UseOibReferenceBoilerCoefficientsInAllowableScenarios) return false;
        var d=r.HeatingDhwDefinitions.Single();var z=r.Project.UseZones.Single();
        if(d.ZoneId!=z.Id||Carrier(d)!=H5050EnergyCarrier.DistrictHeatChp||!H5056ResolvedHeatingEquipment.TryGeneration(d,out var generation)||generation.Route!=H5056HeatingGenerationRoute.CombinedDistrictSecondary)return false;
        var mech=r.Project.VentilationDefinitions.Where(x=>x.Mode!=VentilationMode.Natural).ToArray();
        if(mech.Length>1||r.RltDefinitions.Count!=mech.Length||mech.Any(x=>x.Mode!=VentilationMode.Mechanical||x.MechanicalVentilatedVolumeFraction!=1||!r.RltDefinitions.Any(y=>y.VentilationId==x.Id))||
            r.RltDefinitions.Any(x=>!x.SourceInputsClosed||x.DiagnosticEquipmentIndependentHeatingDays||x.ResidentialAnnualFanBoundaryConfirmed))return false;
        if(z.IsCooled!=(r.CoolingDefinitions.Count==1)||r.CoolingDefinitions.Count>1||r.CoolingDefinitions.Any(x=>!x.SourceInputsClosed||x.ZoneIds.Count!=1||!x.ZoneIds.Contains(z.Id)||!SupportsOfficeCooling(x,d)))return false;
        return mech.Length>0||z.IsCooled;
    }
    private static bool SupportsOfficeCooling(H5058CoolingDefinition c,H5056HeatingDhwDefinition h) =>
        c.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab
            ? c.FinalEnergyCarrier==H5050EnergyCarrier.DistrictHeatChp &&
              h.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator} &&
              !string.IsNullOrWhiteSpace(c.AnnexBSharedHeatGeneratorId) &&
              StringComparer.Ordinal.Equals(c.AnnexBSharedHeatGeneratorId,h.DhwTopology.GeneratorPhysicalId) &&
              c.GeneratorMachines is not {Count:>0} && c.UseNormativeGenerationDefaults &&
              c.CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly &&
              c.StaticCoolingSystem==H5058StaticCoolingSystemKind.ActivatedSlab18_20
            : c.AnnexBSharedHeatGeneratorId is null && c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity &&
              c.SystemKind is H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression &&
              (c.GeneratorMachines is null || c.GeneratorMachines.All(x=>x.SystemKind is H5058CoolingSystemKind.AirCooledRoomCompression or H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression));

    // H5050 §7.3: reference ventilation is a thermal counterfactual, not removal of
    // the installed LE fan. Existing H5056ActualReferenceIntegration owns its
    // independently evaluated reference-ventilation calendar. Admit existing
    // compatible residential and heating-only office operators; retain LE ownership.
    public static bool SupportsReferenceVentilation(EawCalculationRequest r)
    {
        if(!Supports(r) || r.ReferenceComparisonMethod is not null)return false;
        var d=r.HeatingDhwDefinitions.Single();
        // Room Ref retains installed heating/DHW; mixed Zul is a separate calculation.
        if(H5056ActualReferenceMethod.IsRoom(d))return r.RltDefinitions.Count==0 &&
            r.Project.VentilationDefinitions.All(v=>v.Mode==VentilationMode.Natural);
        if(Carrier(d) is null && !H5056ActualReferenceMethod.IsSolarWoodchip(d) && !H5056ActualReferenceMethod.IsGasAbsorption(d) && !H5050ReferenceComparisonMethod.IsHeatPumpReference(d.Preset))return false;
        if(H5056ActualReferenceMethod.UsesLocalServiceCalendar(d))return r.RltDefinitions.Count==0 &&
            r.Project.VentilationDefinitions.Count(v=>v.Mode!=VentilationMode.Natural)==1 &&
            r.Project.VentilationDefinitions.Where(v=>v.Mode!=VentilationMode.Natural).All(v=>v.Mode==VentilationMode.Mechanical && v.MechanicalVentilatedVolumeFraction==1);
        var mech=r.Project.VentilationDefinitions.Where(v=>v.Mode!=VentilationMode.Natural).ToArray();
        if(mech.Length==0)return r.RltDefinitions.Count==0;
        return mech.Length==1 && r.RltDefinitions.Count==1 && mech[0].Mode==VentilationMode.Mechanical &&
            mech[0].MechanicalVentilatedVolumeFraction==1 &&
            r.RltDefinitions.All(x=>x.VentilationId==mech[0].Id && x.SystemKind==H5057SystemKind.AirRenewal &&
                x.Conditioning==H5057ConditioningKind.None && x.ResidentialMechanicalNightVentilation==false &&
                !x.ResidentialAnnualFanBoundaryConfirmed && !x.DiagnosticEquipmentIndependentHeatingDays &&
                x.AirHeating is null && x.FrostProtection is null && x.HumidifierKind==H5057HumidifierKind.None && x.SourceInputsClosed);
    }
    private static bool Advanced(H5056HeatingDhwDefinition d)=>d.GeneratorClassification is null && H5056ActualReferenceMethod.Supports(d) &&
        H5050ReferenceComparisonMethod.Supports(d.Preset) && (H5056ActualReferenceMethod.IsRoom(d)||H5056ActualReferenceMethod.IsElectricalHeatPump(d)||H5056ActualReferenceMethod.IsGasAbsorption(d)||H5056ActualReferenceMethod.IsSolarWoodchip(d));

    internal static H5050ScenarioResult Actual(EawOrchestrationResult run)
    {
        if(run.Request.CatalogActualServicesOnly && run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            throw new InvalidOperationException("REF9S upstream errors: "+string.Join("; ",run.Diagnostics.Where(x=>x.Severity==DiagnosticSeverity.Error).Select(x=>x.Code+": "+x.Message)));
        if(!(run.Request.CatalogActualServicesOnly?SupportsOfficeServices(run.Request):Supports(run.Request))||run.Request.ActualReferenceMethod is null||run.H5050FinalEnergy is not null||
            run.H5056HeatingDhw is not {Zones.Count:1} heating || run.Diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error))
            throw new InvalidOperationException("REF9Q: completed compatible actual H5056 service ledger required.");
        var def=run.Request.HeatingDhwDefinitions.Single();
        var carrier=Carrier(def);
        var zone=heating.Zones.Single();
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var office=IsOffice(run.Request); var pv=IsPv(def);
        var baseElectricity=office?new H5050OperationalElectricityCalculator().Calculate(run.EffectiveProject,profiles):new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var light=office?run.H5059Lighting??throw new InvalidOperationException("REF9R H5059 lighting result missing"):null;
        if(office && (light!.Zones.Count!=1 || !light.IsCalculated))throw new InvalidOperationException("REF9R incomplete office lighting");
        var lighting=office?light!.Zones.Single().MonthlyLightingEnergyKilowattHours:MonthlyValues<EnergyKWh>.Zero;
        var diagnostics=new List<Diagnostic>();
        var external=new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:baseElectricity);
        var cooling=MonthlyValues<EnergyKWh>.Zero;
        if(run.Request.CatalogActualServicesOnly)
        {
            if(run.Request.RltDefinitions.Count>0 && run.H5057Rlt is not {IsCalculated:true})throw new InvalidOperationException("REF9S missing RLT result");
            var c=run.H5058Cooling??throw new InvalidOperationException("REF9S missing H5058 result");
            if(!c.FinalEnergyIntegrated||c.Zones.Any(x=>x.Eq61To64 is null)||c.Zones.Count!=run.Request.CoolingDefinitions.Count)
                throw new InvalidOperationException("REF9S complete typed cooling ledger required");
            var absorption=c.Zones.Any(x=>x.Eq61To64!.MonthlyAbsorptionMachineHeat.AnnualSum>1e-12);
            if(absorption && (run.H5056AnnexBAbsorptionFeedback is not {Applies:true} feedback ||
                feedback.Zones.Count!=1 || !feedback.Zones.Single().AdjustedAbsorptionHeatForCoolingDemand.ToArray().SequenceEqual(c.Zones.Single().Eq61To64!.MonthlyAbsorptionMachineHeat.ToArray())))
                throw new InvalidOperationException("REF9T: absorption heat requires a single matching Annex B receipt.");
            foreach(var cz in c.Zones)
            {
                var receipt=H5058CoolingAllocationReceipt.Create(cz);
                if(receipt.UnallocatedKilowattHours>1e-8)
                    run.Diagnostics.Add(new Diagnostic("REF9T_COOLING_ALLOCATION_OPEN",DiagnosticSeverity.Warning,
                        $"Zone {cz.ZoneId.Value}: {receipt.UnallocatedKilowattHours:R} kWh of corrected cooling remains unallocated; zero-period residual={receipt.ZeroPeriodUnallocatedKilowattHours:R} kWh. No reassignment or statutory admission.",cz.ZoneId.Value));
            }
            external=new H5058CoolingCalculator().ToH5050Transfer(c,external);
            cooling=c.TotalFinalEnergy;
        }
        var ledger=H5050MonthlyServiceSettlement.FromNative(run.EffectiveProject,heating,light,external,
            run.EffectiveProject.UseZones.Single().ResolveUsageProfile(profiles).MonthlyUsageDays.ToArray(),diagnostics);
        if(diagnostics.Any(x=>x.Severity==DiagnosticSeverity.Error || x.Code is "EAW-H5050-LEDGER-001" or "EAW-H5050-LEDGER-CARRIER-001"))throw new InvalidOperationException("REF9Q carrier boundary: "+string.Join("; ",diagnostics.Select(x=>x.Message)));
        var kind=H5050MonthlyStateSchedule.Identity(run.Request.ComparisonReferenceVentilation?EawReferenceCompatibleState.ReferenceVentilation:EawReferenceCompatibleState.Actual,run.Request.ClimateBasis);
        Func<H5050EnergyCarrier,H5050ConversionFactorProfile>? factors=run.Request.ExternalMonthlyConversionFactors.Count>0
            ?H5050MonthlyConversionFactorCatalog.CreateExternalResolver(run.Request.ExternalMonthlyConversionFactors)
            :def.Preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion?H5050MonthlyConversionFactorCatalog.Resolve:null;
        var scenarioInput=new H5050ScenarioInput(kind,ledger,zone.HeatingEnergyDemandKilowattHours,
            cooling,lighting,baseElectricity,run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,false,
            "REF9Q/R/S compatible installed service ledger; no statutory admission.");
        if(run.Request.CatalogActualServicesOnly)
        {
            var d=run.MonthlyDemand??throw new InvalidOperationException("REF9S missing demand balance");
            var area=run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres;
            var identity=H5050ScenarioIdentity.Describe(kind);
            scenarioInput=scenarioInput with {BuildingDemandState=new H5050BuildingDemandStateResult(kind,d.HeatingDemand,d.CoolingDemand,
                d.AnnualHeatingDemandKilowattHours/area,d.AnnualHeatingDemandKilowattHours/area,d.AnnualCoolingDemandKilowattHours/area,null,
                run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin,run.Ventilation!.TotalConductanceHeating[0],null,1,1,false,
                identity.GainStateSourceResolved,identity.GainStateInterpretationId,"Actual NWG demand; no reference or statutory admission."),
                TechnicalEnergyState=new H5050TechnicalEnergyStateResult(zone.HeatingEnergyDemandKilowattHours,zone.HeatingTechnologyEnergyDemandKilowattHours,cooling,cooling,lighting,zone.Ledger.HumidificationFinalEnergy)};
        }
        var scenario=H5050MonthlyServiceSettlement.Calculate(scenarioInput,factors) with {
            SystemFlowMetrics=H5050ScenarioMaterializer.BuildSystemFlowMetrics(run.MonthlyDemand??throw new InvalidOperationException("Missing executed monthly demand"),heating,run.Request.CatalogActualServicesOnly?run.H5058Cooling:null)};
        if(run.Request.CatalogActualServicesOnly)return CheckOfficeServices(scenario,zone,external);
        if(office||pv)return CheckExtended(scenario,office,pv,factors,run.Request.ExternalMonthlyConversionFactors.Count>0);
        if(carrier is {} single)return Check(scenario,single);
        var allowed=H5056ActualReferenceMethod.IsRoom(def)?new[]{H5050EnergyCarrier.Electricity,H5050EnergyCarrier.SolidBiogenic,H5050EnergyCarrier.GaseousFossil}:
            H5056ActualReferenceMethod.IsGasAbsorption(def)?new[]{H5050EnergyCarrier.Electricity,H5050EnergyCarrier.GaseousFossil}:
            new[]{H5050EnergyCarrier.Electricity,H5050EnergyCarrier.SolidBiogenic};
        // Do not admit the legacy mixed HP useful-demand-ratio fallback. The
        // previously calculated explicit generation carrier ledger must exist.
        if(H5056ActualReferenceMethod.IsElectricalHeatPump(def) && zone.Ledger.GenerationFinalEnergyElectricityHeating.AnnualSum+zone.Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum<=0)
            throw new InvalidOperationException("REF9Q explicit HP generation carrier ledger required");
        return CheckAdvanced(scenario,allowed);
    }
    // REF12H10: post the selected mixed-service components, not both complete plants.
    internal static H5050ScenarioResult? SettleMixedAllowable(H5050MaximumReferenceDiagnostic.Receipt receipt)
        => SettleMixedAllowableCore(receipt,false);
    // REF12H40: preserve the existing extrapolated LT16 RK accounting as a
    // separate diagnostic. It must not be published as a physical or statutory ledger.
    internal static H5050ScenarioResult? MixedRkOverCapacityAccountingCandidate(H5050MaximumReferenceDiagnostic.Receipt receipt)
        => receipt.Scenario.Scenario==H5050ScenarioKind.AllowableReferenceClimate &&
            receipt.MixedServiceComparison?.ClimateIntervals.Cells.Any(c=>c.OverCapacity)==true
            ? SettleMixedAllowableCore(receipt,true):null;
    // Empirical applicability envelope of the archived RK comparison, not a normative tolerance.
    internal static bool ValidatedMixedRkScope(H5050MaximumReferenceDiagnostic.Receipt receipt)
        => receipt.Scenario.Scenario==H5050ScenarioKind.AllowableReferenceClimate &&
            receipt.MixedServiceComparison is {} mixed && mixed.ClimateIntervals.Cells.Any(c=>c.OverCapacity) &&
            mixed.ClimateIntervals.Cells.All(c=>double.IsFinite(c.FC)&&c.FC>=0&&c.FC<=1.006931);
    internal static H5050ScenarioResult? ValidatedMixedRkAccounting(H5050MaximumReferenceDiagnostic.Receipt receipt)
        => ValidatedMixedRkScope(receipt) && MixedRkOverCapacityAccountingCandidate(receipt) is {} accounting
            ? accounting with {CompletenessNote="Historical AP-compatible mixed RK accounting; published validation agreement within observed near-boundary scope. Interval overload retained; not physical capacity or statutory certification."}:null;
    private static H5050ScenarioResult? SettleMixedAllowableCore(H5050MaximumReferenceDiagnostic.Receipt receipt,bool accountingOnly)
    {
        if(receipt.MixedServiceComparison is not {} mixed || receipt.StatutoryAdmission ||
            mixed.StatutoryAdmission || mixed.ClimateIntervals.StatutoryAdmission ||
            receipt.Scenario.Scenario is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate) ||
            mixed.ClimateIntervals.Cells.Any(c=>!double.IsFinite(c.FC) || c.FC<0 || (!accountingOnly && (c.OverCapacity || c.FC>1))))return null;
        var z=receipt.Heating.Zones.Single();
        var conventional=receipt.Scenario;
        var carrier=Carrier(receipt.Definition)??throw new InvalidOperationException("REF12H10 missing conventional carrier authority");
        var postings=new H5050MonthlyServiceSettlement(conventional.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating || f.Use==H5050EnergyUse.HouseholdElectricity));
        var rows=postings.Rows;
        if(rows.Any(f=>f.Use==H5050EnergyUse.SpaceHeating && f.Carrier!=carrier) ||
            conventional.Ledger.Flows.Any(f=>f.IsExport || f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.HouseholdElectricity)))
            throw new InvalidOperationException("REF12H10 unsupported mixed candidate ledger");
        void Add(H5050EnergyUse use,MonthlyValues<EnergyKWh> values,string source)
        {
            postings.Post(use,H5050EnergyCarrier.Electricity,values,source);
        }
        var drive=new MonthlyValues<EnergyKWh>(mixed.ClimateIntervals.Months.Select(m=>m.Drive));
        Add(H5050EnergyUse.DomesticHotWater,drive,"REF5Y interval DHW HP drive; selected mixed plant");
        Add(H5050EnergyUse.HeatingAuxiliary,z.Ledger.AuxiliaryEnergyHeating,"REF5Y selected conventional heating auxiliary");
        Add(H5050EnergyUse.HeatingAuxiliary,z.Ledger.AuxiliaryEnergyDhw,"REF5Y selected DHW auxiliary convention");
        for(int m=0;m<12;m++)
        {
            if(Math.Abs(rows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating).Sum(f=>f.EnergyKilowattHours[m])+z.Ledger.AuxiliaryEnergyHeating[m]-mixed.HeatingComponent[m])>1e-8 ||
                Math.Abs(drive[m]+z.Ledger.AuxiliaryEnergyDhw[m]-mixed.DhwComponent[m])>1e-8)
                throw new InvalidOperationException("REF12H10 mixed service carrier mismatch");
        }
        var input=new H5050ScenarioInput(conventional.Scenario,postings.Freeze(),
            new MonthlyValues<EnergyKWh>(mixed.HeatingEnergyDemand),MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,
            conventional.HouseholdOrOperationalElectricity,conventional.GrossFloorAreaSquareMetres,false,
            "REF12H10 comparative mixed reference; existing DHW auxiliary convention; no statutory admission");
        return CheckAdvanced(H5050MonthlyServiceSettlement.Calculate(input),new[]{carrier,H5050EnergyCarrier.Electricity}) with {
            CompletenessNote=accountingOnly?"REF12H40 LT16 RK accounting diagnostic; existing extrapolation outside rated interval capacity; not a physical or statutory energy result.":"REF12H10 selected mixed plant carrier closure; existing auxiliary convention; no statutory admission."};
    }
    internal static H5050ScenarioResult? Allowable(EawOrchestrationResult run,EawReferenceCompatibleResult receipt,H5056HeatingDhwDefinition actualDefinition)
    {
        var r=run.ReferenceComparison??throw new InvalidOperationException("REF9Q independent allowable plant missing");
        var installed=run.Request.HeatingDhwDefinitions.Single();
        var carrier=Carrier(installed);
        if(carrier is null && !H5056ActualReferenceMethod.IsSolarWoodchip(installed) && !H5056ActualReferenceMethod.IsGasAbsorption(installed) && !H5050ReferenceComparisonMethod.IsHeatPumpReference(installed.Preset))return null;

        if(r.StatutoryAdmission||r.MixedServiceComparison is not null||r.Scenario.Scenario!=H5050ScenarioKind.AllowableReferenceClimate||
            !r.Scenario.HeatingEnergyDemand.ToArray().SequenceEqual(receipt.MonthlyHebKilowattHours))
            throw new InvalidOperationException("REF9Q reference HEB and independent carrier receipt mismatch");
        var checkedState=IsOffice(run.Request)?CheckExtended(r.Scenario,true,false):carrier is {} c?Check(r.Scenario,c):CheckReference(r);
        return H5050ScenarioMaterializer.BindIndependentAllowable(checkedState,r,actualDefinition,run.EffectiveProject.RegulatoryContext.BuildingCategory);
    }
    internal static H5050ScenarioResult AllowableSite(EawOrchestrationResult basis,H5050MaximumReferenceDiagnostic.Receipt site,H5056HeatingDhwDefinition actualDefinition)
    {
        if(site.StatutoryAdmission||site.Scenario.IsComplete||site.MixedServiceComparison is not null||site.Scenario.Scenario!=H5050ScenarioKind.AllowableSiteClimate||
            !site.Scenario.HeatingEnergyDemand.ToArray().SequenceEqual(site.ComparisonHeatingEnergyDemand))throw new InvalidOperationException("REF9R site reference receipt mismatch");
        var checkedState=IsOffice(basis.Request)?CheckExtended(site.Scenario,true,false):Carrier(basis.Request.HeatingDhwDefinitions.Single()) is {} c?Check(site.Scenario,c):CheckReference(site);
        return H5050ScenarioMaterializer.BindIndependentAllowable(checkedState,site,actualDefinition,basis.EffectiveProject.RegulatoryContext.BuildingCategory);
    }
    private static H5050ScenarioResult CheckReference(H5050MaximumReferenceDiagnostic.Receipt r)
    {
        // Carrier ownership comes from the independently materialized reference plant.
        if(r.Mode=="b11e-air-water-cross-class" && r.Definition.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.HeatPump,Fuel:H5056EnergyCarrier.Electricity,HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater})
            return CheckAdvanced(r.Scenario,new[]{H5050EnergyCarrier.Electricity});
        if(H5056ActualReferenceMethod.IsGasAbsorption(r.Definition))
            return CheckAdvanced(r.Scenario,new[]{H5050EnergyCarrier.Electricity,H5050EnergyCarrier.GaseousFossil});
        var carrier=Carrier(r.Definition)??throw new InvalidOperationException("REF11M reference plant carrier missing");
        return Check(r.Scenario,carrier);
    }
    private static H5050ScenarioResult CheckOfficeServices(H5050ScenarioResult s,H5056ZoneHeatingDhwSystemResult zone,H5050ExternalSystemEnergy external)
    {
        if(s.IsComplete || s.ReferenceRequirementBoundary is not null||s.Ledger.Flows.Any(f=>f.IsExport||f.ResidentialCoolingFanOutsideNormativeScope||
            f.Carrier!=H5050EnergyCarrier.Electricity && (f.Carrier!=H5050EnergyCarrier.DistrictHeatChp||f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.Cooling))||
            f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.Cooling or H5050EnergyUse.Humidification or H5050EnergyUse.OperationalElectricity or H5050EnergyUse.Lighting)))throw new InvalidOperationException("REF9S unsupported office service carrier");
        static void Equal(double a,double b){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-6)throw new InvalidOperationException($"REF9S service closure: {a:R} vs {b:R}");}
        var flows=s.Ledger.Flows;
        var coolingFlows=external.CarrierResolvedFlows??Array.Empty<H5050MonthlyEnergyFlow>();
        for(int i=0;i<12;i++){
            if(flows.Any(f=>!double.IsFinite(f.EnergyKilowattHours[i])||f.EnergyKilowattHours[i]<0))throw new InvalidOperationException("REF9S invalid carrier energy");
            Equal(coolingFlows.Sum(f=>f.EnergyKilowattHours[i]),s.CoolingEnergyDemand[i]);
            Equal(flows.Where(f=>f.Use==H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[i]),zone.Ledger.HumidificationFinalEnergy[i]);
            Equal(flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[i]),zone.Ledger.VentilationFanAuxiliaryElectricity[i]+coolingFlows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[i]));
            Equal(flows.Where(f=>f.Use==H5050EnergyUse.Lighting).Sum(f=>f.EnergyKilowattHours[i]),s.LightingEnergyDemand[i]);
            Equal(flows.Where(f=>f.Use==H5050EnergyUse.OperationalElectricity).Sum(f=>f.EnergyKilowattHours[i]),s.HouseholdOrOperationalElectricity[i]);
            Equal(flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[i]),s.HeatingEnergyDemand[i]+s.CoolingEnergyDemand[i]+s.LightingEnergyDemand[i]+s.HouseholdOrOperationalElectricity[i]);
            Equal(flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[i]),s.FinalEnergyDemand[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal),s.PrimaryEnergyDemand[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryRenewable),s.PrimaryEnergyRenewable[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryNonRenewable),s.PrimaryEnergyNonRenewable[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour/1000),s.CarbonDioxideEquivalentKilograms[i]);
        }
        return s with {ExecutionProfileId=OfficeServicesProfileId,CompletenessNote="REF9S compatible NWG H5056/H5057/H5058 actual service and carrier closure; upstream source and normative qualification open."};
    }
    private static H5050ScenarioResult CheckExtended(H5050ScenarioResult s,bool office,bool pv,Func<H5050EnergyCarrier,H5050ConversionFactorProfile>? resolver=null,bool externalFactors=false)
    {
        if(s.IsComplete || s.ReferenceRequirementBoundary?.NormativeLimitAvailable==true || s.CoolingEnergyDemand.AnnualSum!=0 ||
            pv!=(s.PhotovoltaicAllocation is not null) || (pv&&office) ||
            s.Ledger.Flows.Any(f=>f.ResidentialCoolingFanOutsideNormativeScope ||
                f.Carrier!=H5050EnergyCarrier.Electricity && (!office || f.Carrier!=H5050EnergyCarrier.DistrictHeatChp || f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater)) ||
                (f.IsExport? !pv || f.Use is not (H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration):
                f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.HouseholdElectricity or H5050EnergyUse.OperationalElectricity or H5050EnergyUse.Lighting) ||
                (!office && f.Use is H5050EnergyUse.OperationalElectricity or H5050EnergyUse.Lighting) || (office && f.Use==H5050EnergyUse.HouseholdElectricity))))
            throw new InvalidOperationException($"REF9R unsupported extended carrier boundary {s.Scenario}, complete={s.IsComplete}, limit={s.ReferenceRequirementBoundary?.NormativeLimitAvailable}, cooling={s.CoolingEnergyDemand.AnnualSum:R}, pv={pv}, office={office}, flows="+string.Join(";",s.Ledger.Flows.Select(f=>$"{f.Carrier}/{f.Use}/{f.IsExport}/{f.ResidentialCoolingFanOutsideNormativeScope}")));
        static void Equal(double a,double b){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-6)throw new InvalidOperationException($"REF9R extended carrier closure: {a:R} vs {b:R}");}
        var flows=s.Ledger.Flows;
        for(int i=0;i<12;i++){
            var baseUse=office?H5050EnergyUse.OperationalElectricity:H5050EnergyUse.HouseholdElectricity;
            Equal(flows.Where(f=>!f.IsExport&&f.Use==baseUse).Sum(f=>f.EnergyKilowattHours[i]),s.HouseholdOrOperationalElectricity[i]);
            Equal(flows.Where(f=>!f.IsExport&&f.Use==H5050EnergyUse.Lighting).Sum(f=>f.EnergyKilowattHours[i]),s.LightingEnergyDemand[i]);
            Equal(flows.Where(f=>!f.IsExport&&f.Use!=baseUse&&f.Use!=H5050EnergyUse.Lighting).Sum(f=>f.EnergyKilowattHours[i]),s.HeatingEnergyDemand[i]);
            var credit=s.PhotovoltaicAllocation?.NetPhotovoltaicTotal[i]??0;
            var elec=flows.Where(f=>!f.IsExport&&f.Carrier==H5050EnergyCarrier.Electricity).Sum(f=>f.EnergyKilowattHours[i])-credit;
            var district=flows.Where(f=>!f.IsExport&&f.Carrier==H5050EnergyCarrier.DistrictHeatChp).Sum(f=>f.EnergyKilowattHours[i]);
            Equal(elec+district,s.FinalEnergyDemand[i]);
            var e=resolver?.Invoke(H5050EnergyCarrier.Electricity)[i]??H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity);var d=H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.DistrictHeatChp);
            Equal(elec*e.PrimaryTotal+district*d.PrimaryTotal,s.PrimaryEnergyDemand[i]);
            Equal(elec*e.PrimaryRenewable+district*d.PrimaryRenewable,s.PrimaryEnergyRenewable[i]);
            Equal(elec*e.PrimaryNonRenewable+district*d.PrimaryNonRenewable,s.PrimaryEnergyNonRenewable[i]);
            Equal((elec*e.CarbonDioxideEquivalentGramsPerKilowattHour+district*d.CarbonDioxideEquivalentGramsPerKilowattHour)/1000,s.CarbonDioxideEquivalentKilograms[i]);
            if(s.PhotovoltaicAllocation is {} a){
                Equal(flows.Where(f=>f.IsExport).Sum(f=>f.EnergyKilowattHours[i]),a.GrossTotal[i]);
                if(credit<0||credit>a.GrossTotal[i]+1e-6||credit>a.MaximumCoverableDemand[i]+1e-6)throw new InvalidOperationException("REF9R PV credit bound");
            }
        }
        return s with {ExecutionProfileId=ProfileId,CompletenessNote=office?"REF9R heating-only NWG, H5059 and BSB comparative closure; no statutory admission":externalFactors?"REF9S direct-electric PV; explicit caller monthly factor profile, authority not independently verified; no statutory admission":"REF9R direct-electric PV legal allocation comparative closure; storage dispatch and monthly-factor source not admitted; annual conversion rows only; no statutory admission"};
    }
    private static H5050ScenarioResult CheckAdvanced(H5050ScenarioResult s,H5050EnergyCarrier[] allowed)
    {
        if(s.IsComplete || s.ReferenceRequirementBoundary?.NormativeLimitAvailable==true || s.CoolingEnergyDemand.AnnualSum!=0 || s.LightingEnergyDemand.AnnualSum!=0 ||
            s.Ledger.Flows.Any(f=>f.IsExport || f.ResidentialCoolingFanOutsideNormativeScope || !allowed.Contains(f.Carrier) ||
                f.Use is not (H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.HouseholdElectricity) ||
                f.Use is H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation or H5050EnergyUse.HouseholdElectricity && f.Carrier!=H5050EnergyCarrier.Electricity))
            throw new InvalidOperationException("REF9Q advanced ledger scope or statutory admission violation");
        static void Equal(double a,double b){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-6)throw new InvalidOperationException($"REF9Q carrier closure mismatch: {a:R} vs {b:R}");}
        for(int i=0;i<12;i++)
        {
            var flows=s.Ledger.Flows;
            Equal(flows.Where(f=>f.Use==H5050EnergyUse.HouseholdElectricity).Sum(f=>f.EnergyKilowattHours[i]),s.HouseholdOrOperationalElectricity[i]);
            Equal(flows.Where(f=>f.Use!=H5050EnergyUse.HouseholdElectricity).Sum(f=>f.EnergyKilowattHours[i]),s.HeatingEnergyDemand[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]),s.FinalEnergyDemand[i]);
            Equal(s.PrimaryEnergyDemand[i],s.PrimaryEnergyNonRenewable[i]+s.PrimaryEnergyRenewable[i]);
            Equal(flows.Sum(f=>f.EnergyKilowattHours[i]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour/1000d),s.CarbonDioxideEquivalentKilograms[i]);
        }
        return s with {ExecutionProfileId=ProfileId,CompletenessNote="REF9Q comparative advanced catalog actual service/carrier closure; no statutory admission or certificate."};
    }
    private static H5050ScenarioResult Check(H5050ScenarioResult s,H5050EnergyCarrier carrier)=>
        H5050PhysicalBoilerComparisonEnergy.Check(s,carrier) with {ExecutionProfileId=ProfileId,
            CompletenessNote="REF9Q comparative catalog service/carrier closure; existing catalog district class where applicable; no statutory admission or certificate."};
}
