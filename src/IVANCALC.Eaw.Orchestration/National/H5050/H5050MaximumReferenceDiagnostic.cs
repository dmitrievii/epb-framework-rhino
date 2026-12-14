using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Non-posting OIB RL6 §8 reference heating/DHW projection. No oracle input.</summary>
public static class H5050MaximumReferenceDiagnostic
{
    public sealed record PeriodMonth(int Month,double OutdoorCelsius,int CalendarDays,double? HeatingDays,double? PrintedHeatingFraction,double? AppliedHeatingFraction)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? IndependentBuildingHwbKilowattHours {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? EquipmentHwbKilowattHours {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? EquipmentBalanceBranch {get;init;}
    }
    public sealed record PeriodReceipt(ClimateBasis ClimateBasis,bool RetainPrintedHeatingFraction,IReadOnlyList<PeriodMonth> Months,bool StatutoryAdmission=false);
    public sealed record Receipt(string Mode,H5056HeatingDhwDefinition Definition,double HeatingPowerKw,double CombinedPowerKw,double AllowableLt,double ReferenceLv,H5056DhwPreBalanceResult PreBalance,MonthlyDemandResult Demand,H5056HeatingDhwResult Heating,H5050ScenarioResult Scenario,H5050EnergyCarrierLedger CarrierLedger,bool StatutoryAdmission) { [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PeriodReceipt? PhysicalReferenceTimebase {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? InheritedHeatPumpRatingSource {get;init;} public H5050AllowableHwbDiagnostic.Receipt? AllowableBenchmark { get; init; } public double? DesignVentilationWK { get; init; } public double? DesignTransmissionWK { get; init; } public double? DhwPowerKw { get; init; } public IReadOnlyList<H5050B12LGainMonth>? B12LGainMonths { get; init; } public H5050MixedServiceComparison? MixedServiceComparison { get; init; } public string? ComparisonClimateSourceId { get; init; } [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public H5050DeclaredReferenceHeatPumpRating? DeclaredReferenceHeatPumpRating {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public NwgAirEvidence? NwgAir {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SiteRatingRecovery? SiteRating {get;init;} public double[] ComparisonHeatingEnergyDemand => MixedServiceComparison?.HeatingEnergyDemand ?? Scenario.HeatingEnergyDemand.ToArray(); }
    public sealed record SiteRatingRecovery(double OriginalRkRatingKw,double SiteRatingKw,int Recalculations,string Authority);
    public sealed record NwgAirEvidence(H5057RltResult? Rlt,IReadOnlyList<H5057OperatingPeriodSchedule> Schedules,double ThermalVentilationWK,double ProcessVolumeM3,IReadOnlyList<string> Assumptions) { public H5058CoolingResult? Cooling {get;init;} public string? CoolingHold {get;init;} }
    public static Receipt Calculate(EawOrchestrationResult run,string mode,bool validationOnly,H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark=null, bool retainPrintedHeatingFraction=false, double? b11iConditionalReferenceRatingKw=null,H5056GeneratorSinkPolicy sinkPolicy=H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,bool b12eDefaultRatingCandidate=false, bool b12lRealGainGate=false, bool b12uSiteFrequency=false, bool b12vMeanCentered=false,bool? declaredSharedGasRating=null,bool? declaredActualOfficeVentilation=null,H5056ComparisonClimateClasses? comparisonClasses=null,H5050DeclaredReferenceHeatPumpRating? declaredReferenceRating=null)
        => CalculateCore(run,mode,validationOnly,benchmark,retainPrintedHeatingFraction,b11iConditionalReferenceRatingKw,sinkPolicy,b12eDefaultRatingCandidate,b12lRealGainGate,b12uSiteFrequency,b12vMeanCentered,declaredSharedGasRating,declaredActualOfficeVentilation,comparisonClasses,null,declaredReferenceRating:declaredReferenceRating);
    internal static Receipt CalculatePhysicalBoilerSite(EawOrchestrationResult run,Receipt reference)
        => CalculateCore(run,"b9a-stop-01-ledger",true,reference.AllowableBenchmark?.Benchmark,reference.PhysicalReferenceTimebase?.RetainPrintedHeatingFraction ?? throw new InvalidOperationException("Missing fixed reference timebase"),null,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,false,false,false,false,null,null,null,reference);
    // REF9R: the already independently materialized RK catalog boiler/exchanger
    // is fixed when evaluating the SK building basis. No installed plant or RK
    // monthly energy is used as the site plant.
    internal static Receipt CalculateCatalogSite(EawOrchestrationResult run,Receipt reference,H5056ComparisonClimateClasses? siteClasses=null)
    {
        var hp=reference.Mode=="b11e-air-water-cross-class";
        if(hp)
        {
            if(siteClasses is null)throw new InvalidOperationException("REF11M independent SK reference HP classes required.");
            siteClasses.RequireBasis(ClimateBasis.Site);
        }
        var gas=reference.Mode=="b12i-gas-reference-direct";
        var office=reference.Mode=="b9a-stop-01-nwg-real-gamma";
        Receipt Execute(Receipt design)=>CalculateCore(run,reference.Mode,true,reference.AllowableBenchmark?.Benchmark,hp||gas,null,
            H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,hp,false,false,false,gas?true:null,office?true:null,hp?siteClasses:null,design,catalogFixed:true);
        var design=reference;
        for(int attempt=0;;attempt++)
        {
            try
            {
                var result=Execute(design);
                return attempt==0?result:result with {SiteRating=new(reference.CombinedPowerKw,design.CombinedPowerKw,attempt,
                    "Independent hypothetical SK capacity sizing with existing H5056 interval operator; AP LT16 SK rating not recovered; engineering only.")};
            }
            catch(H5050CatalogSiteCapacityException ex) when(hp && reference.DeclaredReferenceHeatPumpRating is null && attempt<64)
            {
                // Table43 capacity is linear in nominal power. The failed cell already
                // supplies its minimum rating at the evaluated boundary. Re-evaluate the
                // whole physical model, including rating-dependent losses, without clipping FC.
                const string key="intervalMinimumNominalKwAtFixedBoundary=";
                int start=ex.Message.LastIndexOf(key,StringComparison.Ordinal);
                if(start<0 || !double.TryParse(ex.Message[(start+key.Length)..],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var required) || !double.IsFinite(required) || required<=design.CombinedPowerKw)throw;
                design=WithSiteRating(design,required*(1+1e-9));
            }
        }
    }
    internal static bool SiteDesignMatches(Receipt reference,Receipt site)
    {
        if(site.SiteRating is not {} rating)return site.Definition==reference.Definition&&site.CombinedPowerKw==reference.CombinedPowerKw;
        return rating.OriginalRkRatingKw==reference.CombinedPowerKw&&rating.SiteRatingKw==site.CombinedPowerKw&&rating.SiteRatingKw>rating.OriginalRkRatingKw&&
            rating.Recalculations>0&&WithSiteRating(reference,rating.SiteRatingKw).Definition==site.Definition;
    }
    private static Receipt WithSiteRating(Receipt reference,double rating)
    {
        if(!double.IsFinite(rating)||rating<=reference.CombinedPowerKw||reference.DeclaredReferenceHeatPumpRating is not null||
            reference.Definition.GeneratorClassification is not {GeneratorKind:H5056GeneratorKind.HeatPump,HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater} generator ||
            reference.Definition.Overrides is not {} overrides)throw new InvalidOperationException("Invalid automatic hypothetical site reference rating.");
        return reference with {CombinedPowerKw=rating,Definition=reference.Definition with {Overrides=overrides with {NominalHeatingPowerKilowatts=rating},GeneratorClassification=generator with {NominalPowerKilowatts=rating}}};
    }
    // REF12H11: reuse existing NWG reference operator on independently executed AP thermal basis.
    // Heating/DHW benchmark only; not a complete air-service plant.
    internal static Receipt CalculateNwgAirBasis(EawOrchestrationResult run,H5050AllowableHwbDiagnostic.DesignBenchmark benchmark,Receipt? fixedReference=null,EawCalculationRequest? airRequest=null)
    {
        if(run.Exception is not null || run.Request.StopAfterBuildingDemandStage!=11 ||
            run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
            run.Request.HeatingDhwDefinitions.Count!=1 || run.Request.HeatingDhwDefinitions[0].Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35 ||
            run.ApEquivalentRltCoolingComparison?.State!="COMPARATIVE_ONLY" ||
            run.Geometry is null || run.Transmission is null || run.Ventilation is null || run.MonthlyDemand is null || run.H5056DhwPreBalance is null ||
            run.Request.ActualReferenceMethod is not null || run.Request.ReferenceComparisonMethod is not null || run.H5050FinalEnergy is not null)
            throw new InvalidOperationException("REF12H11 requires independent NWG district-heating air-service thermal basis.");
        return CalculateCore(run,"b9a-stop-01-nwg-real-gamma",true,benchmark,false,
            declaredActualOfficeVentilation:airRequest is null,fixedReference:fixedReference,catalogFixed:fixedReference is not null,officeAirBasis:true,airRequest:airRequest);
    }
    internal static Receipt CalculateMixedSite(EawOrchestrationResult run,Receipt reference,H5056ComparisonClimateClasses siteClasses)
    {
        siteClasses.RequireBasis(ClimateBasis.Site);
        var mixed=reference.MixedServiceComparison??throw new InvalidOperationException("REF12H10 missing mixed RK plant");
        if(reference.Mode!="b12k-room-conventional"||mixed.DhwBenchmark.Mode!="b12k-room-hp")throw new InvalidOperationException("REF12H10 wrong mixed plant families");
        var conventional=CalculateCore(run,reference.Mode,true,reference.AllowableBenchmark?.Benchmark,false,fixedReference:reference,catalogFixed:true);
        var hp=CalculateCore(run,mixed.DhwBenchmark.Mode,true,mixed.DhwBenchmark.AllowableBenchmark?.Benchmark,true,b12eDefaultRatingCandidate:true,fixedReference:mixed.DhwBenchmark,catalogFixed:true);
        if(conventional.Definition!=reference.Definition||hp.Definition!=mixed.DhwBenchmark.Definition||
            conventional.CombinedPowerKw!=reference.CombinedPowerKw||hp.CombinedPowerKw!=mixed.DhwBenchmark.CombinedPowerKw||
            conventional.AllowableLt!=reference.AllowableLt||hp.AllowableLt!=mixed.DhwBenchmark.AllowableLt)
            throw new InvalidOperationException("REF12H10 fixed mixed design mismatch");
        var intervals=MixedReference.Calculate(hp,siteClasses);
        int attempts=0;
        var design=mixed.DhwBenchmark;
        while(intervals.Cells.Any(c=>c.OverCapacity) && attempts<64 && design.DeclaredReferenceHeatPumpRating is null)
        {
            var max=intervals.Cells.Max(c=>c.FC);
            design=WithSiteRating(design,design.CombinedPowerKw*max*(1+1e-9));
            hp=CalculateCore(run,design.Mode,true,design.AllowableBenchmark?.Benchmark,true,b12eDefaultRatingCandidate:true,fixedReference:design,catalogFixed:true);
            intervals=MixedReference.Calculate(hp,siteClasses,siteCapacityTrial:true);
            attempts++;
        }
        var z=conventional.Heating.Zones.Single();
        var heat=Enumerable.Range(0,12).Select(i=>z.FinalBalance!.HeatingComponentKilowattHours[i]+z.Ledger.AuxiliaryEnergyHeating[i]).ToArray();
        var water=Enumerable.Range(0,12).Select(i=>intervals.Months[i].Drive+z.Ledger.AuxiliaryEnergyDhw[i]).ToArray();
        return conventional with {ComparisonClimateSourceId=siteClasses.SourceId,MixedServiceComparison=new H5050MixedServiceComparison(hp,intervals,heat,water),SiteRating=attempts==0?null:new(mixed.DhwBenchmark.CombinedPowerKw,hp.CombinedPowerKw,attempts,"Independent hypothetical mixed SK capacity sizing with existing H5056 interval operator; AP LT16 SK rating not recovered; engineering only.")};
    }
    internal static Receipt CalculatePhysicalHeatPump(EawOrchestrationResult run,H5050AllowableHwbDiagnostic.DesignBenchmark benchmark,Receipt? fixedReference=null,double? inheritedRating=null,H5056En15316Part43NativePosting.Posting? separateSolar=null)
        => CalculateCore(run,"b11e-air-water-cross-class",true,benchmark,true,null,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,true,false,false,false,null,null,null,fixedReference,true,inheritedRating,separateSolar);
    private static Receipt CalculateCore(EawOrchestrationResult run,string mode,bool validationOnly,H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark=null, bool retainPrintedHeatingFraction=false, double? b11iConditionalReferenceRatingKw=null,H5056GeneratorSinkPolicy sinkPolicy=H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,bool b12eDefaultRatingCandidate=false, bool b12lRealGainGate=false, bool b12uSiteFrequency=false, bool b12vMeanCentered=false,bool? declaredSharedGasRating=null,bool? declaredActualOfficeVentilation=null,H5056ComparisonClimateClasses? comparisonClasses=null,Receipt? fixedReference=null,bool physicalHpReference=false,double? inheritedRating=null,H5056En15316Part43NativePosting.Posting? separateSolar=null,bool catalogFixed=false,H5050DeclaredReferenceHeatPumpRating? declaredReferenceRating=null,bool officeAirBasis=false,EawCalculationRequest? airRequest=null)
    {
        if(declaredReferenceRating is not null && (physicalHpReference || fixedReference is not null || mode!="b11e-air-water-cross-class" || !b12eDefaultRatingCandidate || comparisonClasses is null))
            throw new InvalidOperationException("REF11N: declared reference rating is restricted to the independent class-resolved comparison.");
        declaredReferenceRating?.Validate();
        if(inheritedRating is double rating && (!physicalHpReference || fixedReference is not null || !double.IsFinite(rating) || rating<=0)) throw new InvalidOperationException("REF7N: invalid inherited HP rating.");
        var requestedMode=mode;
        if(b12lRealGainGate && (!validationOnly || mode!="b9a-stop-01-ledger" || run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding || run.Request.HeatingDhwDefinitions.Count!=1 || run.Request.HeatingDhwDefinitions.Single().Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35)) throw new InvalidOperationException("B12L isolated NWG gain-gate diagnostic only");
        var mixedConventional=mode=="b12k-room-conventional";
        var mixedHp=mode=="b12k-room-hp";
        if(mixedConventional || mixedHp) {
            if(!validationOnly || run.Request.HeatingDhwDefinitions.Count!=1 || run.Request.HeatingDhwDefinitions.Single().Preset is not (H5056HeatingDhwPreset.EfhWorstCase or H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler)) throw new InvalidOperationException("B12K isolated mixed-carrier reference required");
            mode=mixedHp?"b11e-air-water-cross-class":"b9a-stop-01-ledger";
        }
        var gasRef=mode is "b12i-gas-reference-loss" or "b12i-gas-reference-direct";
        var sharedGasReferenceRating = gasRef && requestedMode=="b12i-gas-reference-direct" && (declaredSharedGasRating ?? false);
        if(gasRef) {
            if(!validationOnly || run.Request.HeatingDhwDefinitions.Count!=1 || run.Request.HeatingDhwDefinitions.Single().Preset!=H5056HeatingDhwPreset.MfhGasHeatPump)
                throw new InvalidOperationException("B12I isolated gas absorption reference only");
            mode="b9a-stop-01-ledger";
        }
        var crossClass=mode=="b11e-air-water-cross-class";
        var hpRef=crossClass || mode is "b11d-air-water" or "b11d-air-water-capacity-control";
        if ((b12uSiteFrequency || b12vMeanCentered) && (!validationOnly || !crossClass || !retainPrintedHeatingFraction)) throw new InvalidOperationException("B12U site frequency requires isolated reference HP cross-class validation.");
        if(b12eDefaultRatingCandidate && (!crossClass || !validationOnly || b11iConditionalReferenceRatingKw.HasValue)) throw new InvalidOperationException("B12E Eq76/43/103 rating candidate requires isolated cross-class validation");
        if(b11iConditionalReferenceRatingKw.HasValue && (!validationOnly || !crossClass || b11iConditionalReferenceRatingKw.Value is not (8 or 12)))
            throw new InvalidOperationException("B11I only allows explicit conditional 8/12 kW shared EFH reference archetype under cross-class validation.");
        if(hpRef) {
            if(!validationOnly || !retainPrintedHeatingFraction || run.Request.HeatingDhwDefinitions.Count!=1 || !mixedHp && (run.Request.HeatingDhwDefinitions.Single().Preset!=H5056HeatingDhwPreset.EfhGroundwaterHeatPump || run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse))
                throw new InvalidOperationException("B11D requires isolated T46 EFH validation with printed fH.");
            mode="b9a-stop-01-ledger";
        }
        var b9d=H5050NwgReferenceBoundaryDiagnostic.Resolve(mode);
        if(b9d is not null)
        {
            if(!validationOnly || run.EffectiveProject.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding ||
               run.Request.HeatingDhwDefinitions.Count!=1 || run.Request.HeatingDhwDefinitions.Single().Preset!=H5056HeatingDhwPreset.NwgDistrictHeating60_35)
                throw new InvalidOperationException("B9D requires validation-only NWG secondary district heating.");
            mode="b9a-stop-01-ledger";
        }
        if(!validationOnly || run.Climate?.Basis!=(fixedReference is null?ClimateBasis.Reference:ClimateBasis.Site) || run.Request.HeatingDhwDefinitions.Count!=1 || mode is not ("literal" or "combined" or "combined-category" or "combined-planned" or "combined-fraction" or "combined-path2" or "combined-path2-category" or "b9a-category" or "b9a-hygienic" or "b9a-real-lt" or "b9a-planned" or "b9a-inherited" or "b9a-nwg-real" or "b9a-pellet-age" or "b9a-both" or "b9a-stop-001" or "b9a-stop-01" or "b9a-stop-relative" or "b9a-stop-01-modern" or "b9a-stop-01-real" or "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains")) throw new InvalidOperationException("B9 requires single-zone reference validation.");
        var b9a=mode.StartsWith("b9a-",StringComparison.Ordinal);
        if(b9a!=benchmark.HasValue) throw new InvalidOperationException("B9A requires explicit benchmark; B9 modes must not override it.");
        var actual=run.Request.HeatingDhwDefinitions.Single(); var project=run.EffectiveProject;
        var efh=project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse;
        var nwg=project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding;
        var physicalGas=H5056ActualReferenceMethod.IsPhysicalGas(actual);
        var physicalPellet=H5056ActualReferenceMethod.IsPhysicalPellet(actual);
        var physicalDistrict=H5056ActualReferenceMethod.IsPhysicalDistrict(actual);
        var physicalBoiler=physicalGas || physicalPellet || physicalDistrict;
        var physicalReferencePreset=physicalDistrict?H5056HeatingDhwPreset.EfhDistrictHeating70_55:physicalPellet?H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999;
        if(physicalBoiler && (!efh || mode!="b9a-stop-01-ledger" || gasRef || hpRef || mixedConventional))
            throw new InvalidOperationException("REF7I physical boiler reference projection only for the declared EFH benchmark.");
        if(catalogFixed && !officeAirBasis && (fixedReference is null || physicalBoiler || physicalHpReference || (nwg && requestedMode!="b9a-stop-01-nwg-real-gamma") ||
            !H5050CatalogComparisonEnergy.Supports(run.Request) || run.Request.RltDefinitions.Count!=0 ||
            run.Request.Project.VentilationDefinitions.Any(v=>v.Mode!=VentilationMode.Natural) || run.Request.ActualReferenceMethod is not null ||
            run.Request.ReferenceComparisonMethod is not null || run.Exception is not null || run.H5050FinalEnergy is null))
            throw new InvalidOperationException("REF11M fixed catalog reference requires an independent admitted SK building basis");
        if(fixedReference is not null && ((!physicalBoiler && !physicalHpReference && !catalogFixed) || fixedReference.StatutoryAdmission || fixedReference.Scenario.IsComplete ||
            fixedReference.Scenario.Scenario!=H5050ScenarioKind.AllowableReferenceClimate || fixedReference.Mode!=((physicalHpReference||catalogFixed)?requestedMode:mode) ||
            fixedReference.AllowableBenchmark?.Benchmark!=benchmark || fixedReference.Definition.ZoneId!=actual.ZoneId ||
            fixedReference.Scenario.GrossFloorAreaSquareMetres!=project.Building.ConditionedGrossFloorAreaSquareMetres ||
            (!catalogFixed && fixedReference.Definition.Preset!=(physicalHpReference?H5056HeatingDhwPreset.EfhGroundwaterHeatPump:physicalReferencePreset))))
            throw new InvalidOperationException("REF7H fixed RK reference plant provenance invalid.");
        var (preset,pellet,district)=physicalBoiler ? (physicalReferencePreset,physicalPellet,physicalDistrict) : actual.Preset switch {
            H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 or H5056HeatingDhwPreset.MfhPelletCondensing70_55 => (efh?H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:H5056HeatingDhwPreset.MfhPelletCondensing70_55,true,false),
            H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhGasCombinationPost1994 or H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 => (H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,false,false),
            H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating or H5056HeatingDhwPreset.MfhDistrictHeatingTertiary or H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe or H5056HeatingDhwPreset.NwgDistrictHeating60_35 => (efh?H5056HeatingDhwPreset.EfhDistrictHeating70_55:nwg?H5056HeatingDhwPreset.NwgDistrictHeating60_35:H5056HeatingDhwPreset.MfhDistrictHeating,false,true),
            H5056HeatingDhwPreset.EfhWorstCase or H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler when mixedHp => (H5056HeatingDhwPreset.EfhGroundwaterHeatPump,false,false),
            H5056HeatingDhwPreset.EfhWorstCase when mixedConventional => (H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,true,false),
            H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler when mixedConventional => (H5056HeatingDhwPreset.MfhPelletCondensing70_55,true,false),
            H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler when mixedConventional => (H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,false,false),
            H5056HeatingDhwPreset.MfhGasHeatPump when gasRef => (H5056HeatingDhwPreset.MfhGasHeatPump,false,false),
            H5056HeatingDhwPreset.EfhGroundwaterHeatPump when hpRef => (H5056HeatingDhwPreset.EfhGroundwaterHeatPump,false,false),
            _=>throw new InvalidOperationException("B9 family out of scope.")};
        if(catalogFixed && fixedReference!.Definition.Preset!=preset) throw new InvalidOperationException("REF9R fixed catalog reference family mismatch");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var profile=project.UseZones.Single().ResolveUsageProfile(profiles);
        var prior=officeAirBasis?null:run.H5050FinalEnergy!.Scenarios.Single(s=>s.Scenario==(fixedReference is null?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate));
        var priorArea=officeAirBasis?project.Building.ConditionedGrossFloorAreaSquareMetres:prior!.GrossFloorAreaSquareMetres;
        // B9A replaces this seed with independently iterated RK conductance or fixed RK design for SK.
        var lt=officeAirBasis?run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin:prior!.BuildingDemandState!.TransmissionConductanceHeatingWattsPerKelvin;
        H5050AllowableHwbDiagnostic.Receipt? allowable=null;
        if(fixedReference is not null) { allowable=fixedReference.AllowableBenchmark;lt=fixedReference.AllowableLt; }
        else if(b9a) { allowable=H5050AllowableHwbDiagnostic.Calculate(run,benchmark!.Value,profiles,validationOnly,mode,officeAirBasis);lt=allowable.Iteration.TransmissionConductanceWattsPerKelvin; }
        if(mode.StartsWith("combined-path2",StringComparison.Ordinal))
        {
            var refView=H5050ReferenceDemandConventions.CreateReferenceDemandView(project);
            var iterationProject=refView.CalculationProject with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
            var iterationPrepared=run.Prepared! with {Project=iterationProject};
            var iterationVentilation=H5050ReferenceVentilationCalculator.Resolve(run.Ventilation!,project,profiles,iterationProject.RegulatoryContext.BuildingCategory);
            var target=OibRl6_2025Requirements.AllowableReferenceHeatingDemandForBuilding(project.RegulatoryContext.BuildingCategory,project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding,OibCompliancePath.Path2CompensatedMaximumDemand,run.Geometry!.CharacteristicLengthMetres,project.Building.ConditionedGrossFloorAreaSquareMetres,project.Building.ConditionedGrossVolumeCubicMetres);
            var realLt=run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin;
            var pp=run.Request.Policies;
            double Specific(double candidate)
            {
                var t=H5050ScenarioMaterializer.ScaleTransmission(run.Transmission!,candidate/realLt);
                var q=H5050ScenarioMaterializer.Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(iterationPrepared,run.Climate,t,iterationVentilation,new MonthlyHeatLossCalculationOptions(pp.HeatingTransmissionPolicy,true)),"B9 path2 transfer");
                // Diagnostic: reuse measured real base gains for residential cases only; NWG analogue requires a separate gain recomputation.
                var z=run.MonthlyDemand!.Zones.Single(); var preReal=run.H5056DhwPreBalance!.Zones.Single();
                var st=H5050ScenarioMaterializer.Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(iterationPrepared,t,iterationVentilation),"B9 path2 storage");
                var cap=st.Zones.Single();
                return Enumerable.Range(0,12).Sum(i=>H5050EquationKernel.AllowableMonthlyUsefulHeating(q.Zones.Single().TotalHeatTransferHeating[i],z.HeatGainsHeating[i]-preReal.RecoverableDhwLossesKilowattHours[i],1+cap.TimeConstantHeatingHours[i]/15.0))/priorArea;
            }
            if(!nwg){var it=H5050EquationKernel.SolveMaximumTransmissionConductance(realLt,iterationVentilation.TotalConductanceHeating[0],target,Specific,maxIterations:200);if(!it.Converged)throw new InvalidOperationException("B9 path2 iteration not converged");lt=it.TransmissionConductanceWattsPerKelvin;}
        }
        var transmission=H5050ScenarioMaterializer.ScaleTransmission(run.Transmission!,lt/run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin);
        // REF5Y source-open maximum HEB reconstruction: keep the reference HWB iteration intact;
        // evaluate actual office ventilation only at the subsequent equipment/HEB boundary.
        var declaredNonResidentialVentilation=nwg && mode=="b9a-stop-01-nwg-real-gamma" && (declaredActualOfficeVentilation ?? false);
        var ventilation=declaredNonResidentialVentilation?run.Ventilation!:H5050ReferenceVentilationCalculator.Resolve(run.Ventilation!,project,profiles,project.RegulatoryContext.BuildingCategory);
        var lv=ventilation.TotalConductanceHeating[0];
        var designLv=mode is "b9a-hygienic" or "b9a-real-lt" ? .34*run.Ventilation!.EffectiveAirVolumeCubicMetres*profile.HygienicAirChangePerHour : lv;
        var designLt=mode=="b9a-real-lt" ? run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin : lt;
        if(b9d?.Sizing==H5050NwgReferenceBoundaryDiagnostic.RatingBasis.ActualHygienicVentilation)
            designLv=.34*run.Ventilation!.EffectiveAirVolumeCubicMetres*profile.HygienicAirChangePerHour;
        if(b9d?.Sizing==H5050NwgReferenceBoundaryDiagnostic.RatingBasis.ReferenceVolumeOfficeAirChange)
            designLv=.34*ventilation.EffectiveAirVolumeCubicMetres*profile.HygienicAirChangePerHour;
        if(b9d?.Sizing==H5050NwgReferenceBoundaryDiagnostic.RatingBasis.PhysicalVolumeResidentialAirChange)
            designLv=.34*run.Ventilation!.EffectiveAirVolumeCubicMetres*profiles.Resolve(new UsageProfileId("WG_10_PLUS")).HygienicAirChangePerHour;
        var heatPower=H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(designLt,designLv,profile.HeatingSetpointCelsius,run.Climate.NormalOutdoorTemperatureCelsius);
        var dhwPower=H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(run.H5056DhwPreBalance!.Zones.Single().ReferenceFloorAreaSquareMetres,profile.DailyDhwHeatDemandWhPerSquareMetre);
        if(b9d?.Sizing==H5050NwgReferenceBoundaryDiagnostic.RatingBasis.GrossFloorAreaDhwNegativeControl)
            dhwPower=H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(priorArea,profile.DailyDhwHeatDemandWhPerSquareMetre);
        var combinedPower=H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(heatPower,dhwPower);
        if((mode is "combined-planned" or "b9a-planned") && !district) combinedPower=H5056HeatingGenerationCatalog.Resolve(actual.Preset).NominalPowerPerSystemKilowatts;
        if(inheritedRating.HasValue) combinedPower=inheritedRating.Value;
        if(declaredReferenceRating is not null) combinedPower=declaredReferenceRating.NominalThermalKilowatts;
        var input=H5056DhwLossCatalog.Resolve(physicalBoiler ? (physicalDistrict?H5056HeatingDhwPreset.EfhDistrictHeating70_55:physicalPellet?H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:H5056HeatingDhwPreset.EfhGasCombination70_55) : actual.Preset) with {FittingType=H5056DhwFittingType.TwoHandle,DistributionLocation=H5056PipeLocation.Unconditioned,RiserLocation=H5056PipeLocation.Conditioned,DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,DistributionFittingsInsulated=true,RiserFittingsInsulated=true,HasCirculation=mode is "combined-category" or "combined-path2-category" or "b9a-category" or "b9a-hygienic" or "b9a-real-lt" or "b9a-planned" or "b9a-nwg-real" or "b9a-pellet-age" or "b9a-both" or "b9a-stop-001" or "b9a-stop-01" or "b9a-stop-relative" or "b9a-stop-01-modern" or "b9a-stop-01-real" or "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains"?!efh:H5056DhwLossCatalog.Resolve(actual.Preset).HasCirculation,BranchMaterial=H5056DhwBranchMaterial.Plastic,StorageType=H5056DhwStorageType.IndirectPost1994,StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,StorageConnectionsInsulated=true,StorageLocation=H5056PipeLocation.Unconditioned,SystemUnitCount=1,GrossFloorAreaPerSystemSquareMetres=null,SingleFamilyHouse=efh,DistributionAndRiserApplicable=true,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="B9 OIB §8 diagnostic projection"};
        if(hpRef) {
            input=input with { StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994, HasCirculation=physicalHpReference?false:mixedHp?!efh:H5056DhwLossCatalog.Resolve(actual.Preset).HasCirculation, Source=mixedHp?"B12K OIB §8.3.1, Table16 EFH/MFH temperature and category circulation; conditional rating":"B11D OIB §8.1/8.2.9; remaining topology/rating assumptions not admitted" };
            // §8 inherits unspecified planned equipment. Retain the declared 12 kW thermal rating as a conditional fixture input, not a normative sizing rule.
            if(!b12eDefaultRatingCandidate && !mixedHp) combinedPower=b11iConditionalReferenceRatingKw??(requestedMode=="b11d-air-water-capacity-control"?24:12);
        }
        if(gasRef) {
            input=input with {StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,HasCirculation=sharedGasReferenceRating || H5056DhwLossCatalog.Resolve(actual.Preset).HasCirculation,Source="B12I OIB 8.1/8.2.11 gas absorption reference; inherited circulation; non-admitted"};
            if(!sharedGasReferenceRating) combinedPower=220; // Table 20; OIB section 8 inheritance; REF5Y conditional Eq43/76 rating
        }
        var owner=gasRef?"B12I_REFERENCE_ONLY:OIB_RL6_2025_SECTION8":hpRef?(mixedHp?"B12K_REFERENCE_ONLY:OIB_RL6_2025_SECTION8_3":"B11D_REFERENCE_ONLY:OIB_RL6_2025_SECTION8"):"B9_REFERENCE_ONLY:OIB_RL6_2025_SECTION8";
        var def=new H5056HeatingDhwDefinition(actual.ZoneId,preset,owner,new H5056SystemOverrides(NominalHeatingPowerKilowatts:combinedPower)) {
            DhwTopology=new H5056DhwPhysicalTopology(input,H5056DhwGeneratorConnection.SharedHeatingGenerator,owner+":GEN",owner),
            HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(H5056PipeLocation.Unconditioned,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.EqualDiameterPre2025,H5056PipeInsulationRatio.OneThird,true,true,true,SharedTwoPipeDistribution:false,SourceId:owner,DesignFlowTemperatureCelsius:efh?55:60,DesignReturnTemperatureCelsius:efh?45:35),
            HeatingEmissionAuthoring=new H5056HeatingEmissionAuthoringDefinition(H5056RoomControlType.ZoneRoomThermostatWithTimeControl,H5056EmitterType.RadiatorOrIndividualHeater,SourceId:owner),
            HeatingStorageAuthoring=pellet?new H5056HeatingStorageAuthoringDefinition(Location:H5056PipeLocation.Unconditioned,ConnectionsInsulated:true,AgeClass:H5056HeatingStorageAgeClass.From1994,SizingRoute:H5056HeatingStorageSizingRoute.OtherHeatingSystem,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:owner):null,
            UseOibReferenceBoilerCoefficients=!district,ReconcilePositiveH5050DemandWithZeroHeatingFraction=true};
        if(hpRef) def=def with {
            Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:combinedPower,HeatingFlowTemperatureCelsius:40,HeatingReturnTemperatureCelsius:30,DhwMeanTemperatureCelsius:mixedHp&&!efh?60:45,HeatPumpThermodynamicQualityFactor:0.36),
            GeneratorClassification=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"OIB_AIR_WATER_REFERENCE",null,combinedPower){ IndependentProductionGenerator=true, HeatPumpSourceSinkFamily=H5056HeatPumpSourceSinkFamily.OutdoorAirToWater },
            HeatingDistributionAuthoring=def.HeatingDistributionAuthoring! with {DesignFlowTemperatureCelsius=40,DesignReturnTemperatureCelsius=30},
            HeatingEmissionAuthoring=new H5056HeatingEmissionAuthoringDefinition(H5056RoomControlType.ElectronicRoomControlWithOptimization,H5056EmitterType.SurfaceHeating,SourceId:owner),
            UseOibReferenceBoilerCoefficients=false, ReconcilePositiveH5050DemandWithZeroHeatingFraction=false
        };
        if(gasRef) def=def with {
            Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:combinedPower,HeatingFlowTemperatureCelsius:40,HeatingReturnTemperatureCelsius:30,DhwMeanTemperatureCelsius:60),
            HeatingDistributionAuthoring=def.HeatingDistributionAuthoring! with {DesignFlowTemperatureCelsius=40,DesignReturnTemperatureCelsius=30},
            HeatingEmissionAuthoring=new H5056HeatingEmissionAuthoringDefinition(H5056RoomControlType.ElectronicRoomControlWithOptimization,H5056EmitterType.SurfaceHeating,SourceId:owner),
            UseOibReferenceBoilerCoefficients=false, ReconcilePositiveH5050DemandWithZeroHeatingFraction=false
        };
        var localDesignCandidate=combinedPower;
        if(fixedReference is not null) {
            def=fixedReference.Definition;heatPower=fixedReference.HeatingPowerKw;combinedPower=fixedReference.CombinedPowerKw;
            dhwPower=fixedReference.DhwPowerKw!.Value;designLt=fixedReference.DesignTransmissionWK!.Value;designLv=fixedReference.DesignVentilationWK!.Value;
        }
        var ctx=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,owner){DiagnosticMaximumReferenceEquipment=true,DiagnosticAirWaterReferenceHeatPump=hpRef,DiagnosticAirWaterCrossClassTimebase=crossClass,DiagnosticReferenceHeatPumpSiteFrequency=b12uSiteFrequency,DiagnosticReferenceHeatPumpMeanCentered=b12vMeanCentered,GeneratorSinkPolicy=sinkPolicy,DiagnosticGasAbsorptionReference=gasRef,DiagnosticSharedRating=sharedGasReferenceRating,DiagnosticGasAbsorptionDirectInput=gasRef && requestedMode=="b12i-gas-reference-direct",DiagnosticMaximumReferenceCombinedRuntime=!hpRef && !gasRef && mode!="literal",DiagnosticMaximumReferenceModernPelletAuxiliary=pellet && (mode is "b9a-pellet-age" or "b9a-both" or "b9a-stop-01-modern" or "b9a-stop-01-real" or "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains")};
        if(comparisonClasses is not null) {
            if(!hpRef || mixedHp || !efh || !crossClass || !b12eDefaultRatingCandidate) throw new InvalidOperationException("REF7C: reference class comparison only for independently rated EFH air-water HP.");
            ctx=(ctx with {ReferenceComparisonClasses=comparisonClasses}).Validate();
        }
        var solver=new H5056HeatingDhwCalculator(); var pre=solver.CalculatePreBalance(project,new[]{def},profiles,ctx);
        var oldTransfers=project.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x=>x.ZoneId==actual.ZoneId);
        // For the new physical comparator, use the same benchmark lighting vector in
        // the cooling-case gains and the final-energy ledger; H5050 heating gains keep
        // the existing Eq.70/77 B9 replacement operator. Historical B9 is unchanged.
        var lightingTransfer=airRequest is null?oldTransfers?.LightingHeatGains??MonthlyValues<EnergyKWh>.Zero:
            new MonthlyValues<EnergyKWh>(profile.MonthlyUsageDays.ToArray().Select(d=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*priorArea*d/profile.MonthlyUsageDays.AnnualSum));
        project=project with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{new ZoneExternalBalanceTransfer(actual.ZoneId,pre.Zones.Single().RecoverableDhwLossesKilowattHours,lightingTransfer,owner)})};
        var prepared=run.Prepared! with {Project=project}; var policies=run.Request.Policies;
        var internalGains=airRequest is null?run.InternalGains!:H5050ScenarioMaterializer.Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,options:new InternalHeatGainCalculationOptions(policies.LightingRoomLoadFactorPolicy,true,true,policies.InternalGainTimeBasis)),"REF12H12 independently materialized lighting and DHW gains");
        var heatTransfer=H5050ScenarioMaterializer.Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(prepared,run.Climate,transmission,ventilation,new MonthlyHeatLossCalculationOptions(policies.HeatingTransmissionPolicy,true)),"B9 transfer");
        var gains=H5050ScenarioMaterializer.Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,run.Climate,transmission,internalGains,run.SolarGains!,new TotalHeatGainCalculationOptions(policies.ReversedFlowGainPolicy,policies.InternalGainBasis,true)),"B9 gains");
        var storage=H5050ScenarioMaterializer.Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(prepared,transmission,ventilation),"B9 storage");
        var demand=H5050ScenarioMaterializer.Require<MonthlyDemandResult>(new B8110MonthlyDemandCalculator().Calculate(prepared,heatTransfer,gains,storage,new MonthlyDemandCalculationOptions(policies.CoolingBalancePolicy,policies.ZeroGainRatioPolicy,true,1e-12)),"B9 demand");
        // H5050 §7.4.3 Eq.70/77: use real base gain state, replace (not add) the real DHW gain.
        var oldZone=run.MonthlyDemand!.Zones.Single(); var realPre=run.H5056DhwPreBalance!.Zones.Single();
        var dz=demand.Zones.Single();
        var refGains=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>oldZone.HeatGainsHeating[i]-realPre.RecoverableDhwLossesKilowattHours[i]+pre.Zones.Single().RecoverableDhwLossesKilowattHours[i]));
        if(nwg && mode=="b9a-stop-01-light")
        {
            var actualLighting=run.InternalGains!.Zones.Single().LightingGainsHeating;
            var annualLightGain=0.25*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*priorArea;
            refGains=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>refGains[i]-actualLighting[i]+annualLightGain*profile.MonthlyUsageDays[i]/profile.MonthlyUsageDays.AnnualSum));
        }
        if(nwg && mode.StartsWith("b9a-stop-01-nwg-",StringComparison.Ordinal))
        {
            var oldLighting=run.InternalGains!.Zones.Single().LightingGainsHeating;
            double[] days={31,28,31,30,31,30,31,31,30,31,30,31};
            var annualLightGain=.25*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*priorArea;
            // These analogue branches alone need a separate reference-gain iteration.
            // The real-gamma branch uses the current climate's real gains and reference
            // lighting; it must not initiate an RK-only HWB iteration for the fixed SK plant.
            var referenceGains=mode is "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-ref-solar"
                ?H5050AllowableHwbDiagnostic.Calculate(run,benchmark!.Value,profiles,validationOnly,"b9a-stop-01-ledger").BaseGainsWithoutDhw:null;
            var baseInternal=run.InternalGains!.Zones.Single().OccupancyEquipmentAndBaseGainsHeating;
            var residential=profiles.Resolve(new UsageProfileId("WG_10_PLUS"));
            refGains=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=> {
                var realGain=refGains[i];var dhw=pre.Zones.Single().RecoverableDhwLossesKilowattHours[i];
                var light=annualLightGain*profile.MonthlyUsageDays[i]/profile.MonthlyUsageDays.AnnualSum;
                return mode switch {
                   "b9a-stop-01-nwg-analogue"=>referenceGains![i]+dhw,
                   "b9a-stop-01-nwg-analogue-light"=>referenceGains![i]+dhw+light,
                   "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-real-benchmark-calendar"=>realGain-oldLighting[i]+annualLightGain*days[i]/365,
                   "b9a-stop-01-nwg-height-light"=>realGain-oldLighting[i]+light*allowable!.HeightFactor,
                   "b9a-stop-01-nwg-inverse-height-light"=>realGain-oldLighting[i]+light/allowable!.HeightFactor,
                   "b9a-stop-01-nwg-fixed-light-month"=>realGain-oldLighting[i]+annualLightGain/12,
                   "b9a-stop-01-nwg-ref-solar"=>referenceGains![i]+dhw-residential.InternalGainsHeatingWattsPerSquareMetre*.8*priorArea*days[i]*24/1000+baseInternal[i]+light,
                   "b9a-stop-01-nwg-actual-gains"=>realGain,
                   _=>realGain-oldLighting[i]+light};
            }));
        }
        if(b9d is not null && b9d.Gains!=H5050NwgReferenceBoundaryDiagnostic.GainBasis.Inherited)
        {
            var actualLighting=run.InternalGains!.Zones.Single().LightingGainsHeating;
            var actualBase=run.InternalGains!.Zones.Single().OccupancyEquipmentAndBaseGainsHeating;
            var area=priorArea;
            var lightAnnual=.5*.5*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*area;
            refGains=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>
                H5050NwgReferenceBoundaryDiagnostic.TransformGain(b9d.Gains,refGains[i],actualLighting[i],actualBase[i],lightAnnual,
                    area,profile.InternalGainsHeatingWattsPerSquareMetre,profile.MonthlyUsageDays[i],profile.MonthlyUsageDays.AnnualSum,profile.DailyUsageHours,i)));
        }
        var gamma=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(i=>dz.HeatTransferHeating[i]==0?0:refGains[i]/dz.HeatTransferHeating[i]));
        var eta=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(i=>H5050EquationKernel.UtilizationFactor(gamma[i],dz.NumericalParameterHeating[i])));
        var h=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>H5050EquationKernel.AllowableMonthlyUsefulHeating(dz.HeatTransferHeating[i],refGains[i],dz.NumericalParameterHeating[i])));
        if(nwg && mode=="b9a-stop-01-nwg-real-gamma") h=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>oldZone.GainLossRatioHeating[i]>2?0:h[i]));
        IReadOnlyList<H5050B12LGainMonth>? b12lGainMonths=null;
        // REF5E: reuse the existing literal Eq.70–77 operator for the isolated EFH
        // cross-class reference heat-pump trace. In particular Eq.73 retains the
        // signed utilization for negative allowable gamma; do not report the
        // generic positive-gain helper's 1.0 as the printed equation result.
        // This is a validation-only thermal-state receipt, not statutory admission.
        if(b12lRealGainGate || (crossClass && efh && !mixedHp)) {
            b12lGainMonths=Enumerable.Range(0,12).Select(i=>H5050B12LGainBoundary.Calculate(i+1,oldZone.HeatTransferHeating[i],oldZone.HeatGainsHeating[i],dz.HeatTransferHeating[i],refGains[i],dz.NumericalParameterHeating[i])).ToArray();
            h=new MonthlyValues<EnergyKWh>(b12lGainMonths.Select(m=>m.RequiredHeat));
            eta=new MonthlyValues<DimensionlessFraction>(b12lGainMonths.Select(m=>m.Utilization));
        }
        dz=dz with {HeatGainsHeating=refGains,GainLossRatioHeating=gamma,UtilizationFactorHeating=eta,HeatingDemand=h,AnnualHeatingDemandKilowattHours=h.AnnualSum,HeatingBranchByMonth=Enumerable.Range(0,12).Select(i=>h[i]>1e-12?"B9 reference heat balance":"B9 inactive").ToArray()};
        demand=demand with {Zones=new[]{dz},HeatingDemand=h,AnnualHeatingDemandKilowattHours=h.AnnualSum};
        var periodCalculator=new H5056HeatingPeriodCalculator();
        H5056HeatingPeriodResult periods;
        if(physicalHpReference) {
            // §7.2.6 Eq38–47: building-only allowable heat at the fixed allowable LT.
            // RK reuses its own converged building-only HWB vector; SK independently evaluates
            // the same building-only balance with its own weather. No actual or reference
            // DHW recoverable loss is admitted to this calendar input.
            var buildingHwb=new MonthlyValues<EnergyKWh>(fixedReference is null
                ? allowable!.MonthlyUsefulHeating
                : Enumerable.Range(0,12).Select(i=>H5050EquationKernel.AllowableMonthlyUsefulHeating(
                    dz.HeatTransferHeating[i],refGains[i]-pre.Zones.Single().RecoverableDhwLossesKilowattHours[i],dz.NumericalParameterHeating[i])).ToArray());
            var buildingZone=dz with {HeatingDemand=buildingHwb,AnnualHeatingDemandKilowattHours=buildingHwb.AnnualSum,
                HeatingBranchByMonth=Enumerable.Range(0,12).Select(i=>buildingHwb[i]>1e-12?"REF7M §7.2.6 building HWB active":"REF7M §7.2.6 building HWB inactive").ToArray()};
            var calendarDemand=demand with {Zones=new[]{buildingZone},HeatingDemand=buildingHwb,AnnualHeatingDemandKilowattHours=buildingHwb.AnnualSum};
            periods=periodCalculator.CalculateComparisonWithIndependentBuildingMonthState(project,pre,demand,run.Climate,calendarDemand);
        } else periods=periodCalculator.Calculate(project,pre,demand,run.Climate);
        var printedPeriod=(physicalBoiler||physicalHpReference)?periods.Zones.Single():null;
        if((!retainPrintedHeatingFraction || sharedGasReferenceRating) && mode is not ("literal" or "combined-fraction")) periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=z.Months.Select(m=>m with {HeatingFraction=m.HeatingDays>0?1d:0d,HeatingFractionBranch="B9 full active month diagnostic"}).ToArray()}).ToArray()};
        // REF12C: the admitted authored local gas path uses the same full-active-month
        // reference reconciliation as the physical boiler path. Do not retain the printed
        // fraction source-closed flag when B9 has overwritten it. The existing REF7J
        // validated reference timebase admission consumes the identical monthly values.
        var localGasReconciliation = efh && actual.Preset == H5056HeatingDhwPreset.EfhGasCombination70_55 && mode == "b9a-stop-01-ledger" &&
            !retainPrintedHeatingFraction && mode is not ("literal" or "combined-fraction") &&
            periods.Zones.All(z=>z.HeatingDaysSourceClosed && z.Months.Count==12 && z.Months.All(m=>m.HeatingFractionBranch=="B9 full active month diagnostic"));
        if((physicalBoiler && !retainPrintedHeatingFraction) || localGasReconciliation) periods=periods with {Zones=periods.Zones.Select(z=>z with {HeatingFractionSourceClosed=false,MappingState="REF7J_PHYSICAL_REFERENCE_COMPARISON_ONLY",SourceNote="Comparison-only full active month; Eq.60-63 fraction not retained"}).ToArray()};
        var timebase=printedPeriod is null?null:new PeriodReceipt(printedPeriod.ClimateBasis,retainPrintedHeatingFraction,Array.AsReadOnly(printedPeriod.Months.Select((m,i)=>new PeriodMonth(m.MonthNumber,m.MonthlyMeanOutdoorTemperatureCelsius,m.CalendarDays,m.HeatingDays,m.HeatingFraction,periods.Zones.Single().Months[i].HeatingFraction) {IndependentBuildingHwbKilowattHours=physicalHpReference?m.UsefulHeatingDemandForMonthStateKilowattHours:null,EquipmentHwbKilowattHours=physicalHpReference?h[i]:null,EquipmentBalanceBranch=physicalHpReference?b12lGainMonths![i].Branch:null}).ToArray()));
        if(separateSolar is not null && (!physicalHpReference || !validationOnly || !crossClass))
            throw new InvalidOperationException("REF7Y: only independent physical HP reference comparison accepts separate solar.");
        // REF12H12: separate thermal reference ventilation from process-air equipment.
        // Re-run the same H5057 operator on the Zul demand and Zul calendar, then feed
        // useful air heating to the existing H5056 indirect topology before generation.
        NwgAirEvidence? airEvidence=null; H5057RltResult? airRlt=null;
        if(airRequest is not null)
        {
            if(!officeAirBasis || airRequest.RltDefinitions.Count>1 || airRequest.Project.VentilationDefinitions.Count!=1)
                throw new InvalidOperationException("REF12H12 independent NWG air topology required.");
            var physical=project with {VentilationDefinitions=airRequest.Project.VentilationDefinitions};
            var schedules=H5056H5057PeriodCoupling.BuildSchedules(physical,periods,profiles);
            var notes=new List<string>(); double processVolume=0;
            if(airRequest.RltDefinitions.Count==1)
            {
                var v=physical.VentilationDefinitions.Single();
                processVolume=B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(physical,physical.UseZones.Single());
                var phi=Math.Min(1,(v.HeatRecoveryTemperatureEfficiency??0)+.16*(v.HeatRecoveryMoistureEfficiency??0));
                (airRlt,_,_)=H5057H5058ApEquivalentBoundary.CalculateRltEquipment(physical,airRequest.RltDefinitions.Single(),demand,run.Climate,profiles,schedules,processVolume,phi,notes,noDemandNightCalendar:true);
                if(airRlt.Zones.Count!=1 || airRlt.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error))
                    throw new InvalidOperationException("REF12H12 RLT calculation blocked: "+string.Join(";",airRlt.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error).Select(d=>d.Message)));
                ctx=(ctx with {ApEquivalentAirHeatingComparison=true}).Validate();
            }
            H5058CoolingResult? airCooling=null; string? coolingHold=null;
            // Physical comparator: retain the declared cooling characteristics, not Eq.82 as a carrier.
            if(airRequest.CoolingDefinitions.Count>0)
            {
                try
                {
                    if(airRequest.CoolingDefinitions.Count!=1 || airRequest.CoolingDefinitions.Any(d=>d.AnnexBSharedHeatGeneratorId is not null ||
                        d.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.AnnexAAuto))
                        throw new InvalidOperationException("REF12H12 cooling needs fixed capacity and separate heat ownership; auto sizing/shared absorption held.");
                    var capacity=new H5058AnnexACapacityResolver().Resolve(physical,airRequest.CoolingDefinitions,transmission,ventilation,storage,null,profiles);
                    if(!capacity.IsResolved)throw new InvalidOperationException("REF12H12 cooling capacity unresolved.");
                    var defs=capacity.ResolvedDefinitions;
                    var dx=defs.Count==1 && defs[0].StaticCoolingSystem==H5058StaticCoolingSystemKind.DirectExpansion && defs[0].CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly;
                    var siteRlt=airRlt;
                    if(airRlt is not null)
                    {
                        var rz=airRlt.Zones.Single();
                        var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
                        var q=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(m=>rz.UsefulCoolingConditioning[m]==0?0:
                            H5057FinalReconciliationDiagnostic.Site(m,profile.HeatingSetpointCelsius,run.Climate.MonthlyOutdoorTemperatureCelsius[m],days[m],0,rz.UsefulCoolingConditioning[m]).Cooling
                            ??throw new InvalidOperationException("REF12H12 unsupported site cooling degree-hours.")));
                        siteRlt=airRlt with {Zones=new[]{rz with {UsefulCoolingConditioning=q}}};
                    }
                    airCooling=new H5058CoolingCalculator().CalculateDiagnostic(physical,defs,demand,siteRlt,pre,
                        new(H5058DiagnosticCoolingPeriod.PositiveDemandCalendar,dx,true,true));
                    if(airCooling.Zones.Count!=1 || airCooling.Diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error && d.Code!="EAW-H5058-E5D5B-HOLD"))
                        throw new InvalidOperationException("REF12H12 cooling operator blocked: "+string.Join(";",airCooling.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error && d.Code!="EAW-H5058-E5D5B-HOLD").Select(d=>d.Message)));
                    notes.Add("Physical comparative cooling retains declared capacity and topology; no Eq.82 allocation.");
                }
                catch(ArgumentException e){coolingHold=e.Message;airCooling=null;}
                catch(InvalidOperationException e){coolingHold=e.Message;airCooling=null;}
            }
            airEvidence=new(airRlt,schedules,lv,processVolume,notes.AsReadOnly()){Cooling=airCooling,CoolingHold=coolingHold};
        }
        var heating=solver.CompleteSystemCalculation(project,new[]{def},pre,demand,run.Climate,profiles,periods,transmission,ventilation,
            executionContext:separateSolar is null?ctx:ctx with{DiagnosticSeparateSolarReference=true},
            renewablePostings:separateSolar is null?null:new Dictionary<ZoneId,H5056En15316Part43NativePosting.Posting>{{def.ZoneId,separateSolar}},rlt:airRlt,rltDefinitions:airRequest?.RltDefinitions);
        // A physically undersized catalog reference HP must not erase the other five independently
        // computed states. Only the exact existing REF5M capacity failure is classified here.
        if(catalogFixed && hpRef && heating.Zones.Count==0 &&
            heating.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error).ToArray() is {Length:1} errors &&
            errors[0].Code=="EAW-H5056-POST-003" && errors[0].Message.StartsWith("H 5056-1 full system calculation failed: REF5M: interval capacity exceeded;",StringComparison.Ordinal))
            throw new H5050CatalogSiteCapacityException(errors[0].Message,new H5050BlockedSiteThermalState(lt,lv,combinedPower,localDesignCandidate,Array.AsReadOnly(h.ToArray())) { GainBoundary=b12lGainMonths,
                BuildingOnlyBoundary=Array.AsReadOnly(Enumerable.Range(0,12).Select(i=>H5050BuildingOnlyHeatingMonth.Calculate(i+1,dz.HeatTransferHeating[i],refGains[i]-pre.Zones.Single().RecoverableDhwLossesKilowattHours[i],dz.NumericalParameterHeating[i])).ToArray()) });
        if(heating.Zones.Count!=1) throw new InvalidOperationException((physicalHpReference?$"REF7L independent reference candidate (air/water; f0=0.36; LT={lt:R} W/K; RH rating={heatPower:R} kW; DHW rating={dhwPower:R} kW; combined candidate={combinedPower:R} kW; sizing authority unresolved). ":"")+(hpRef?"B11D H5056 calculation blocked: ":"B9 H5056 calculation blocked: ")+string.Join(" | ",heating.Diagnostics.OrderByDescending(d=>d.Severity).Select(d=>d.Code+":"+d.Message)));
        var zero=MonthlyValues<EnergyKWh>.Zero;
        var electricity=zero; var lighting=zero;
        H5050ExternalSystemEnergy? external=null;
        if(mode is "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains")
        {
            // H5050-1 Eq.(1): profile equipment gains, calendar days, conditioned BGF.
            var area=priorArea;
            electricity=nwg?new MonthlyValues<EnergyKWh>(new H5050OperationalElectricityCalculator().Calculate(project,profiles).ToArray().Select(v=>v*(airRequest is null?allowable!.HeightFactor:1))):new H5050HouseholdElectricityCalculator().Calculate(project,profiles);
            if(nwg) lighting=new MonthlyValues<EnergyKWh>(profile.MonthlyUsageDays.ToArray().Select(d=>OibRl6_2025Requirements.NonResidentialLightingRequirementFactor*H5059LightingCatalog.BenchmarkBelEb(profile.Id)*area*(airRequest is null?allowable!.HeightFactor:1)*d/profile.MonthlyUsageDays.AnnualSum));
            external=new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:electricity,CarrierResolvedFlows:nwg?new[]{new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,lighting,"B9B reference lighting diagnostic")}:null,NwgBsbSourceClosed:nwg);
        }
        var diagnostics=new List<Diagnostic>(); var ledger=H5050MonthlyServiceSettlement.FromNative(project,heating,null,external,profile.MonthlyUsageDays.ToArray(),diagnostics);
        if(diagnostics.Any(d=>d.Severity==DiagnosticSeverity.Error)) throw new InvalidOperationException("B9 H5050 carrier ledger blocked: "+string.Join(" | ",diagnostics.Select(d=>d.Code+":"+d.Message)));
        var scenario=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(fixedReference is null?H5050ScenarioKind.AllowableReferenceClimate:H5050ScenarioKind.AllowableSiteClimate,ledger,heating.Zones.Single().HeatingEnergyDemandKilowattHours,zero,lighting,electricity,priorArea,false,separateSolar is not null?"REF7Y separate solar preheat reference comparison; topology and statutory admission open":physicalHpReference?(inheritedRating.HasValue || fixedReference?.InheritedHeatPumpRatingSource is not null?"REF7N inherited installed nominal rating comparison; rating point and statutory authority open":"REF7L independent air/water reference rating candidate; no statutory admission"):"B9B diagnostic reference ledger; no statutory admission"));
        return new Receipt(requestedMode,def,heatPower,combinedPower,lt,lv,pre,demand,heating,scenario,ledger,false) { NwgAir=airEvidence,AllowableBenchmark=allowable,DesignVentilationWK=designLv,DesignTransmissionWK=designLt,DhwPowerKw=dhwPower,B12LGainMonths=b12lGainMonths,ComparisonClimateSourceId=comparisonClasses?.SourceId,PhysicalReferenceTimebase=timebase,DeclaredReferenceHeatPumpRating=fixedReference?.DeclaredReferenceHeatPumpRating??declaredReferenceRating,InheritedHeatPumpRatingSource=fixedReference?.InheritedHeatPumpRatingSource ?? (inheritedRating.HasValue?"OIB RL6:2025 section 8 inheritance candidate; declared installed thermal rating; HeatingPowerKw and DhwPowerKw remain building-sizing diagnostics, not a split of installed rating; cross-family rating point not independently qualified":null) };
    }
}
