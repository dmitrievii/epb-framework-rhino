using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Post-building-balance H 5056-1 monthly system solver.  It executes the common loss ledger and
/// dispatches generator-specific branches (conventional, direct-electric, heat-pump/bivalent,
/// solar, PV/storage and CHP).  Validation targets are never inputs to this calculator.
/// </summary>
internal sealed class H5056FullSystemCalculator
{
    internal H5056CoupledPlant? Plant {get;init;}
    public H5056FullSystemCalculation Calculate(
        H5056ZonePreBalanceResult pre,
        ZoneMonthlyDemandResult building,
        H5056HeatingDhwDefinition definition,
        ClimateResult climate,
        ResolvedUsageProfile profile,
        H5056ZoneHeatingPeriodResult heatingPeriod,
        H5056HeatPumpTemperatureFrequencyInput? heatPumpTemperatureFrequency = null,
        double? transmissionConductanceHeatingWattsPerKelvin = null,
        MonthlyValues<ThermalConductanceWattsPerKelvin>? ventilationConductanceHeating = null,
        int? systemUnitCountOverride = null,
        H5056ExecutionContext? executionContext = null,
        double? annexDDwellingUnitCount = null,
        H5056AirHeatingCalculation? airHeating = null,
        MonthlyValues<EnergyKWh>? annexBAdditionalGenerationHeat = null,
        H5056En15316Part43NativePosting.Posting? renewablePosting = null,
        H5056En48NativeGenerationSource? en48Source = null)
        => CalculateCore(pre, building, definition, climate, profile, heatingPeriod, heatPumpTemperatureFrequency, transmissionConductanceHeatingWattsPerKelvin, ventilationConductanceHeating, systemUnitCountOverride, executionContext, annexDDwellingUnitCount, airHeating, annexBAdditionalGenerationHeat, renewablePosting, en48Source, null) ?? throw new InvalidOperationException("Full H5056 result was not materialized.");

    internal H5056NativeNwgUpstream.LocalReceipt CaptureUpstream(
        H5056ZonePreBalanceResult pre, ZoneMonthlyDemandResult building, H5056HeatingDhwDefinition definition,
        ClimateResult climate, ResolvedUsageProfile profile, H5056ZoneHeatingPeriodResult period,
        double transmission, MonthlyValues<ThermalConductanceWattsPerKelvin> ventilation,
        H5056AirHeatingCalculation air, bool commonDirectDhw=false)
    {
        H5056NativeNwgUpstream.LocalReceipt? receipt = null;
        _ = CalculateCore(pre, building, definition, climate, profile, period,
            transmissionConductanceHeatingWattsPerKelvin: transmission, ventilationConductanceHeating: ventilation,
            airHeating: air, capture: x => receipt = x, commonDirectDhw:commonDirectDhw);
        return receipt ?? throw new InvalidOperationException("HF5: native pre-generation receipt missing.");
    }

    private H5056FullSystemCalculation? CalculateCore(
        H5056ZonePreBalanceResult pre,
        ZoneMonthlyDemandResult building,
        H5056HeatingDhwDefinition definition,
        ClimateResult climate,
        ResolvedUsageProfile profile,
        H5056ZoneHeatingPeriodResult heatingPeriod,
        H5056HeatPumpTemperatureFrequencyInput? heatPumpTemperatureFrequency = null,
        double? transmissionConductanceHeatingWattsPerKelvin = null,
        MonthlyValues<ThermalConductanceWattsPerKelvin>? ventilationConductanceHeating = null,
        int? systemUnitCountOverride = null,
        H5056ExecutionContext? executionContext = null,
        double? annexDDwellingUnitCount = null,
        H5056AirHeatingCalculation? airHeating = null,
        MonthlyValues<EnergyKWh>? annexBAdditionalGenerationHeat = null,
        H5056En15316Part43NativePosting.Posting? renewablePosting = null,
        H5056En48NativeGenerationSource? en48Source = null,
        Action<H5056NativeNwgUpstream.LocalReceipt>? capture = null, bool commonDirectDhw=false)
    {
        if(commonDirectDhw && (capture is null || definition.DhwTopology?.LossInput is not {StorageType:H5056DhwStorageType.None,HasCirculation:false,DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0}))
            throw new InvalidOperationException("HF9: common direct DHW is restricted to native upstream capture with explicitly zero local pipes.");
        ArgumentNullException.ThrowIfNull(pre);
        ArgumentNullException.ThrowIfNull(building);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(heatingPeriod);
        executionContext = (executionContext ?? H5056ExecutionContext.Production).Validate();
        var selectedWater=definition.SelectedWaterRecovery;
        if(selectedWater is not null)
        {
            selectedWater.RequireOwner(definition,climate);
            if(!ReferenceEquals(selectedWater,pre.SelectedWaterRecovery)||Plant is null||
               !executionContext.ValidationOnlyContext||annexDDwellingUnitCount.HasValue||
               systemUnitCountOverride is >1||renewablePosting is not null||en48Source is not null||
               annexBAdditionalGenerationHeat is not null||capture is not null)
                throw new InvalidOperationException("Selected water recovery requires one independent connected space benchmark.");
        }
        else if(pre.SelectedWaterRecovery is not null)
            throw new InvalidOperationException("Selected water recovery was lost before H5056 execution.");
        var annexCPlant=definition.AnnexCProjectPlant;
        if(annexCPlant is not null)
        {
            annexCPlant.Validate(definition);
            if(!executionContext.ValidationOnlyContext || executionContext.SourceNote!=H5056AnnexCProjectPlant.ProfileId ||
                annexDDwellingUnitCount.HasValue || systemUnitCountOverride is >1 || renewablePosting is not null ||
                en48Source is not null || annexBAdditionalGenerationHeat is not null)
                throw new InvalidOperationException("REF8D: only the guarded coupled actual project route is admitted for execution.");
        }
        if(definition.PhysicalHeatPumpServices is not null && (!executionContext.ValidationOnlyContext || !H5056ActualReferenceMethod.IsPhysicalHeatPump(definition) ||
            executionContext.DiagnosticMaximumReferenceEquipment || annexDDwellingUnitCount.HasValue || systemUnitCountOverride is >1 || en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("REF7K: explicit physical HP service contract is comparison-only; no competing generation or statutory route.");
        var physicalSolarOwnership=definition.PhysicalHeatPumpServices is not null && renewablePosting is not null
            ? H5056PhysicalSolarIntegration.ValidateSeparateStorage(definition,renewablePosting) : null;
        // REF7Y: a distinct preheat store, no recoverable solar losses, independently projected backup store.
        H5056SolarStorageLossOwnership? referenceSolarOwnership=null;
        if(executionContext.DiagnosticSeparateSolarReference)
        {
            if(!executionContext.ValidationOnlyContext || !executionContext.DiagnosticMaximumReferenceEquipment ||
                !executionContext.DiagnosticAirWaterReferenceHeatPump || !executionContext.DiagnosticAirWaterCrossClassTimebase ||
                renewablePosting is null || en48Source is not null || annexBAdditionalGenerationHeat is not null ||
                !definition.SourceId.StartsWith("B11D_REFERENCE_ONLY:",StringComparison.Ordinal) ||
                definition.HeatingStorageAuthoring is not null || definition.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator } ||
                renewablePosting.Settlements.Count!=12 || renewablePosting.HeatingKWh.Any(x=>x!=0) ||
                renewablePosting.HeatingAuxiliaryKWh.Any(x=>x!=0) || renewablePosting.RecoverableLoopHeatKWh.Any(x=>x!=0) || renewablePosting.RecoverableStorageHeatKWh.Any(x=>x!=0) ||
                renewablePosting.Settlements.Select(x=>x.Source.DeviceId).Distinct(StringComparer.Ordinal).Count()!=1 ||
                renewablePosting.Settlements.Select(x=>x.StorageOwnerId).Distinct(StringComparer.Ordinal).Count()!=1)
                throw new InvalidOperationException("REF7Y: separate DHW solar reference comparison only; no competing generation or recovered solar losses.");
            var backup=definition.SourceId+":DHW_STORAGE";
            var owners=new[]{backup,definition.DhwTopology.GeneratorPhysicalId,definition.SourceId};
            if(renewablePosting.Settlements.Any(x=>owners.Contains(x.StorageOwnerId)||owners.Contains(x.Source.DeviceId)||x.StorageOwnerId==x.Source.DeviceId))
                throw new InvalidOperationException("REF7Y: solar source/store aliases reference backup equipment.");
            referenceSolarOwnership=new("",backup,false,true,"REF7Y:REFERENCE_PROJECTION:"+definition.SourceId);
        }
        var solarStorageOwnership=physicalSolarOwnership??referenceSolarOwnership??definition.SolarStorageLossOwnership;
        var actualHeatingRating = definition.ActualHeatingServiceRating?.Validate(definition);
        if (actualHeatingRating is not null && (executionContext.ValidationOnlyContext || annexDDwellingUnitCount.HasValue ||
            (systemUnitCountOverride.HasValue && systemUnitCountOverride.Value != 1) || renewablePosting is not null || en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("EAW-H5056-RH-RATING-004: actual heating rating cannot enter a competing or diagnostic route.");
        var actualDhwRating = definition.ActualDhwServiceRating?.Validate(definition);
        if (actualDhwRating is not null && (executionContext.ValidationOnlyContext || annexDDwellingUnitCount.HasValue ||
            (systemUnitCountOverride.HasValue && systemUnitCountOverride.Value != 1) || renewablePosting is not null ||
            en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-009: actual rating requires the isolated actual single stored boiler route.");
        if(definition.DirectEquipmentRows is {} directRows && !executionContext.ValidationOnlyContext)
            directRows.RequireProductionSourceRows(definition);
        var boilerDuty=definition.BoilerOperation;
        if(boilerDuty is not null)
        {
            boilerDuty.RequireOwner(definition,annexDDwellingUnitCount);
            if(executionContext.ValidationOnlyContext||annexBAdditionalGenerationHeat is not null||
               renewablePosting is not null||en48Source is not null||systemUnitCountOverride is >1)
                throw new InvalidOperationException("Competing heat input or operating authority on shared boiler.");
        }
        executionContext.RequireB8DDefinition(definition, annexDDwellingUnitCount);
        executionContext.RequireB9Definition(definition, annexDDwellingUnitCount);
        var referenceCapacity=definition.ReferenceCapacityRating;
        if(referenceCapacity is not null)
        {
            referenceCapacity.RequireOwner(definition);
            if(!executionContext.ValidationOnlyContext||!executionContext.DiagnosticJointTimebase||
               !executionContext.DiagnosticAirSourceOwnership||Plant is null||annexDDwellingUnitCount.HasValue||
               systemUnitCountOverride is >1||renewablePosting is not null||en48Source is not null||annexBAdditionalGenerationHeat is not null)
                throw new InvalidOperationException("Capacity-sized reference HP requires its own independent connected graph.");
        }
        executionContext.RequireB11GDefinition(definition, annexDDwellingUnitCount);
        if (executionContext.DiagnosticGasReference && (renewablePosting is not null || en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("REF6G gas reference excludes competing generation route.");
        if (executionContext.DiagnosticGasAbsorptionNetExpenditure && (definition.Preset != H5056HeatingDhwPreset.MfhGasHeatPump || renewablePosting is not null || en48Source is not null || definition.GeneratorClassification is not null || annexBAdditionalGenerationHeat is not null || annexDDwellingUnitCount.HasValue))
            throw new InvalidOperationException("B13B: incompatible gas expenditure boundary");
        if ((executionContext.DiagnosticSolarZeroDemandShutdown && definition.Preset != H5056HeatingDhwPreset.EfhSolarThermalWoodChip) || (executionContext.DiagnosticGasAbsorptionDirectInput && definition.Preset != H5056HeatingDhwPreset.MfhGasHeatPump) || ((executionContext.DiagnosticSolarZeroDemandShutdown || executionContext.DiagnosticGasAbsorptionDirectInput) && (renewablePosting is not null || en48Source is not null || definition.GeneratorClassification is not null)))
            throw new InvalidOperationException("B12F: wrong or competing equipment boundary");
        if (executionContext.DiagnosticMaximumReferenceEquipment && ((renewablePosting is not null && referenceSolarOwnership is null) || en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("EAW-H5056-B9: competing generation route.");
        if (executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology && (renewablePosting is not null || en48Source is not null || annexBAdditionalGenerationHeat is not null))
            throw new InvalidOperationException("EAW-H5056-B8D: competing generation route.");
        if ((executionContext.DiagnosticTertiaryAuxiliaryPolicy != H5056B12GAuxiliaryPolicy.Inherited && definition.Preset is not (H5056HeatingDhwPreset.MfhDistrictHeatingTertiary or H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe)) || (executionContext.DiagnosticSolarAllocationBoundary && definition.Preset != H5056HeatingDhwPreset.EfhSolarThermalWoodChip) || ((executionContext.DiagnosticTertiaryAuxiliaryPolicy != H5056B12GAuxiliaryPolicy.Inherited || executionContext.DiagnosticSolarAllocationBoundary) && (renewablePosting is not null || en48Source is not null || definition.GeneratorClassification is not null || annexBAdditionalGenerationHeat is not null)))
            throw new InvalidOperationException("B12G wrong or competing equipment boundary");
        if ((executionContext.DiagnosticTertiarySharedHydronicRuntime || executionContext.DiagnosticTwoPipeGrossRuntimeDemand) && definition.Preset != H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe)
            throw new InvalidOperationException("B12G combined calendar replay restricted to two-pipe fixtures");
        if ((executionContext.DiagnosticSharedNetworkGeometry || executionContext.DiagnosticAnnexCServiceTemperature || executionContext.DiagnosticTwoPipeBaseQh) &&
            ((definition.Preset != H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe && !(definition.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiary && executionContext.DiagnosticSharedNetworkGeometry && !executionContext.DiagnosticAnnexCServiceTemperature && !executionContext.DiagnosticTwoPipeBaseQh)) || annexDDwellingUnitCount is not > 1 || systemUnitCountOverride != 1 || definition.DhwTopology is not null || renewablePosting is not null || en48Source is not null || definition.GeneratorClassification is not null))
            throw new InvalidOperationException("B12W requires the applicable mean-unit catalog district-heating topology");
        if (executionContext.DiagnosticTertiaryOnly && definition.Preset is not (H5056HeatingDhwPreset.MfhDistrictHeatingTertiary or H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) || executionContext.DiagnosticContinuousTwoPipe && definition.Preset != H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) throw new InvalidOperationException("REF5T district topology scope");
        airHeating ??= H5056AirHeatingCalculation.Zero("No H 5057/H 5056 §11 air-heating handoff supplied.");
        en48Source?.Validate(definition,pre);
        if (heatingPeriod.ZoneId != pre.ZoneId)
            throw new ArgumentException("H 5056 heating-period ZoneId does not match the full-system zone.", nameof(heatingPeriod));
        // REF6O: explicit non-admitted calendar for the isolated continuous two-pipe feedback experiment.
        bool sharedRatingHeatingPeriod = executionContext.ValidationOnlyContext && executionContext.DiagnosticSharedRating &&
            executionContext.DiagnosticContinuousTwoPipe && definition.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe &&
            heatingPeriod.MappingState == "REF6O_DIAGNOSTIC_ONLY" && !heatingPeriod.HeatingDaysSourceClosed && !heatingPeriod.HeatingFractionSourceClosed &&
            heatingPeriod.Months.Count == 12 && heatingPeriod.Months.Select((m,i) => m.MonthNumber == i+1 && m.CalendarDays == DateTime.DaysInMonth(2025,i+1) &&
                (m.HeatingDays == 0 || m.HeatingDays == m.CalendarDays) && (m.HeatingFraction == 0 || m.HeatingFraction == 1) &&
                (m.HeatingDays > 0) == (m.HeatingFraction > 0)).All(v=>v);
        bool referenceCompatiblePeriod = executionContext.ValidationOnlyContext &&
            (H5056ActualReferenceMethod.Supports(definition) ||
             (executionContext.ApEquivalentAirHeatingComparison && executionContext.DiagnosticOfficeMaximumExchangerRating &&
              executionContext.DiagnosticSharedSecondaryExchangerPump && H5056ActualReferenceMethod.IsCoupledNwgSecondary(definition))) &&
            executionContext.SourceNote.StartsWith(H5056ActualReferenceMethod.ProfileId+"; ",StringComparison.Ordinal) &&
            heatingPeriod.MappingState==H5056ActualReferenceMethod.PeriodMapping && (heatingPeriod.HeatingDaysSourceClosed || (definition.DirectEquipmentRows is not null ? H5056ActualReferenceMethod.UsesIndependentBaseCalendar(definition) || H5056ActualReferenceMethod.UsesLocalServiceCalendar(definition) : H5056ActualReferenceMethod.UsesIndependentBaseCalendar(definition.Preset) || H5056ActualReferenceMethod.UsesLocalServiceCalendar(definition.Preset))) && !heatingPeriod.HeatingFractionSourceClosed &&
            heatingPeriod.Months.Count==12 && heatingPeriod.Months.Select((m,i)=>m.MonthNumber==i+1 && (m.HeatingDays==0 || m.HeatingDays==m.CalendarDays) &&
                (m.HeatingFraction==0 || m.HeatingFraction==1) && (m.HeatingDays>0)==(m.HeatingFraction>0)).All(x=>x);
        bool physicalReferencePeriod=executionContext.ValidationOnlyContext && executionContext.DiagnosticMaximumReferenceEquipment &&
            heatingPeriod.MappingState=="REF7J_PHYSICAL_REFERENCE_COMPARISON_ONLY" && heatingPeriod.HeatingDaysSourceClosed && !heatingPeriod.HeatingFractionSourceClosed &&
            heatingPeriod.Months.Count==12 && heatingPeriod.Months.Select((m,i)=>m.MonthNumber==i+1 && (m.HeatingDays==0 || m.HeatingDays==m.CalendarDays) &&
            (m.HeatingFraction==0 || m.HeatingFraction==1) && (m.HeatingDays>0)==(m.HeatingFraction>0)).All(x=>x);
        var heatingDays = heatingPeriod.MonthlyHeatingDays ?? (sharedRatingHeatingPeriod || referenceCompatiblePeriod || physicalReferencePeriod ? heatingPeriod.Months.Select(m=>m.HeatingDays!.Value).ToArray() : null)
            ?? throw new InvalidOperationException($"EAW-H5056-PERIOD-003: source-closed monthly dHeiz is unavailable ({heatingPeriod.MappingState}).");
        var heatingFractions = heatingPeriod.MonthlyHeatingFractions ?? (sharedRatingHeatingPeriod || referenceCompatiblePeriod || physicalReferencePeriod ? heatingPeriod.Months.Select(m=>m.HeatingFraction!.Value).ToArray() : null)
            ?? throw new InvalidOperationException($"EAW-H5056-PERIOD-004: source-closed monthly fH is unavailable ({heatingPeriod.MappingState}).");

        // Use the existing common secondary-exchanger pump convention only
        // on released rows with a single verified connected owner. No
        // validation-only execution context or statutory admission is enabled.
        var sharedSecondaryOwner=!executionContext.ValidationOnlyContext&&
            annexDDwellingUnitCount is null&&renewablePosting is null&&en48Source is null&&
            capture is null&&annexCPlant is null
            ?Plant?.ResolveSharedSecondaryExchanger(definition):null;
        var solarBufferOwner=!executionContext.ValidationOnlyContext&&
            annexDDwellingUnitCount is null&&renewablePosting is null&&en48Source is null&&
            capture is null&&annexCPlant is null&&boilerDuty is null
            ?Plant?.ResolveSolarBufferBoiler(definition):null;
        var localTertiary=!executionContext.ValidationOnlyContext && annexDDwellingUnitCount is double dwellings &&
            renewablePosting is null && en48Source is null && annexBAdditionalGenerationHeat is null &&
            boilerDuty is null && Plant?.OwnsLocalTertiaryStation(definition,dwellings)==true;
        if(localTertiary)
        {
            // Derive service months from pre-recovery losses and gains once.
            // Recovered water heat still enters the coupled useful-load balance.
            var months=H5056ActualReferenceMethod.ServiceMonths(heatingPeriod,false,true,"Local tertiary station");
            heatingDays=months.Select(m=>m.HeatingDays!.Value).ToArray();
            heatingFractions=months.Select(m=>m.HeatingFraction!.Value).ToArray();
        }
        if(solarBufferOwner is not null)
        {
            // The collector and its shared buffer operate on the local
            // heating service calendar, including solar-only shoulder months.
            var months=H5056ActualReferenceMethod.ServiceMonths(heatingPeriod,true,false,"Solar buffer service");
            heatingDays=months.Select(m=>m.HeatingDays!.Value).ToArray();
            heatingFractions=months.Select(m=>m.HeatingFraction!.Value).ToArray();
        }
        var localOperation=Plant?.Operation;
        if(localOperation is not null)
        {
            if(executionContext.ValidationOnlyContext || localOperation.Definition!=definition ||
               localOperation.Period!=heatingPeriod || renewablePosting is not null || en48Source is not null ||
               annexBAdditionalGenerationHeat is not null || boilerDuty is not null)
                throw new InvalidOperationException("Competing or stale local heating service inputs.");
            var serviceMonths=H5056ActualReferenceMethod.ServiceMonths(heatingPeriod,
                H5056ActualReferenceMethod.IsElectricalHeatPump(definition),localOperation.CylinderBank,"Connected local service");
            heatingDays=serviceMonths.Select(m=>m.HeatingDays!.Value).ToArray();
            heatingFractions=serviceMonths.Select(m=>m.HeatingFraction!.Value).ToArray();
        }
        const string storedOperation="B9 stored comparison: full active service month, combined rating, common drive and charging pump. Comparative only.";
        string? storedOwner=null;
        if(Plant?.CombinedStoredReference==true)
        {
            // The independently settled space benchmark still uses its own
            // combined generator operation. Its selected water receipt only
            // substitutes building recovery; it never replaces generator inlets.
            var scopedSpace=Plant.IndependentSpaceReference;
            if(!executionContext.DiagnosticReferenceOwnership || !executionContext.DiagnosticStoredReference ||
               (selectedWater is not null&&!scopedSpace) || capture is not null || boilerDuty is not null ||
               (scopedSpace&&(!definition.UseOibReferenceBoilerCoefficients||
                   (definition.ReferenceAgeStudy is null&&definition.ReferenceAuxiliaryAuthority is null))))
                throw new InvalidOperationException("Combined reference operation requires independent stored equipment and verified attribute ownership.");
            storedOwner=Plant.RequireStoredReferenceOwner(definition);
            heatingFractions=H5056CombinedServiceCalendar.ServiceFractions(heatingPeriod,storedOperation);
        }
        var combinedReference=storedOwner is not null || executionContext.DiagnosticMaximumReferenceCombinedRuntime;
        var referenceAirPeriod=Plant?.ReferenceAirPeriod==true;
        if(referenceAirPeriod && (sharedSecondaryOwner is null || boilerDuty is not null ||
           heatingPeriod.MonthlyHeatingFractions is null || !heatingPeriod.HeatingFractionSourceClosed))
            throw new InvalidOperationException("Reference air service requires closed heating fractions and exchanger ownership.");
        var secondaryOperation=referenceAirPeriod
            ? "Connected common secondary drive with calculated RefVent thermal fractions; engineering convention only."
            : "Connected common secondary drive and full active month for distribution and service losses; engineering convention only.";
        if(boilerDuty is not null || (sharedSecondaryOwner is not null && !referenceAirPeriod))
            heatingFractions=H5056CombinedServiceCalendar.ServiceFractions(heatingPeriod,boilerDuty?.Source??secondaryOperation);

        if ((executionContext.DiagnosticStoredCombinedBoilerSharedCycling || executionContext.DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime) &&
            (!H5056ActualReferenceMethod.IsPhysicalStoredBoiler(definition) && definition.Preset is not (H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 or H5056HeatingDhwPreset.MfhPelletCondensing70_55 or H5056HeatingDhwPreset.EfhPelletLowTemperature70_55) ||
             definition.UseOibReferenceBoilerCoefficients || (systemUnitCountOverride.HasValue && systemUnitCountOverride.Value != 1)))
            throw new InvalidOperationException("EAW-H5056-B8C: only real central stored boiler fixture equipment is in scope.");
        if (executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership && !H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(definition.Preset) && !H5056ActualReferenceMethod.IsPhysicalBoiler(definition))
            throw new InvalidOperationException("EAW-H5056-B8B: candidate is restricted to the five conventional catalog boiler families.");
        var metadata = H5056HeatingDhwCatalog.Metadata(definition.Preset);
        var physicalDistrict=H5056ActualReferenceMethod.IsPhysicalDistrict(definition);
        if (definition.GeneratorClassification is { BoilerInstallation: { } installation } declaredBoiler) installation.Validate(declaredBoiler);
        var genericGenerator = !physicalDistrict && definition.GeneratorClassification is { IndependentProductionGenerator: true } authoredGenerator
            ? authoredGenerator
            : null;
        // H 5056-2 preset IDs supply legacy emission/distribution/DHW *service data*.
        // An independently authored production generator must not inherit a PH53/PH54
        // generator blocker just because it uses the same service preset. The actual
        // generator's typed technology and its own execution checks still apply below.
        if (genericGenerator is null)
        {
            H5056ChpSourceSemantics.RequireProductionExecutionAllowed(definition.Preset);
            H5056ConventionalGeneratorSourceSemantics.EnsureProductionExecutionAllowed(definition.Preset, executionContext.ValidationOnlyContext);
            H5056HeatPumpSourceSemantics.EnsureProductionExecutionAllowed(definition.Preset, executionContext.ValidationOnlyContext);
        }
        var defaults = ApplyOverrides(metadata, H5056ResolvedHeatingEquipment.Defaults(definition,metadata), definition.Overrides);
        if (genericGenerator is { GeneratorKind: H5056GeneratorKind.HeatPump })
        {
            if (genericGenerator.HeatPumpSourceSinkFamily is not { } sourceFamily)
                throw new InvalidOperationException("EAW-H5056-HP-SOURCE-001: actual heat pump source/sink family is missing; a borrowed H5056-2 preset is not a valid substitute.");
            var manuallyDeclaredFactor = definition.Overrides?.HeatPumpThermodynamicQualityFactor;
            if (!manuallyDeclaredFactor.HasValue)
            {
                var actualPeriod = definition.Overrides?.HeatPumpConstructionPeriod;
                if (actualPeriod is null && genericGenerator.ConstructionYear is { } year)
                    actualPeriod = H5056HeatPumpTable41.PeriodFromConstructionYear(year);
                if (actualPeriod is null)
                    throw new InvalidOperationException("EAW-H5056-HP-T41-YEAR: actual heat-pump construction year/period is required for Table 41, unless a project-declared f0 is provided.");
                var sourceFactor = H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(sourceFamily, actualPeriod.Value);
                defaults = defaults with
                {
                    HeatPumpThermodynamicQualityFactor = sourceFactor,
                    SourceNote = defaults.SourceNote + $" Actual-source Table 41: {sourceFamily}/{actualPeriod} f0={sourceFactor:R}; OIB reference f0=0.36 is NOT applied to project equipment."
                };
            }
            else if (!double.IsFinite(manuallyDeclaredFactor.Value) || manuallyDeclaredFactor.Value <= 0 || manuallyDeclaredFactor.Value > 1.0)
                throw new InvalidOperationException("EAW-H5056-HP-T41-INPUT: a declared f0 must be finite and within (0,1].");
        }

        var exact = H5056ExactDefaultCatalog.Resolve(metadata, defaults, definition.DirectEquipmentRows?.RequireFamily(definition).Emission);
        if (definition.HeatingEmissionAuthoring is { HasOverrides: true } authoredEmission)
        {
            var resolvedEmission = H5056ResolvedHeatingEquipment.Emission(definition);
            exact = exact with
            {
                RoomControlType = resolvedEmission.RoomControlType,
                EmitterType = resolvedEmission.EmitterType,
                HeatingCostAccountingType = resolvedEmission.HeatingCostAccountingType,
                SourceNote = exact.SourceNote + $" Project emission/control override: {resolvedEmission.Source}."
            };
        }
        var specificHeatingEmissionLoss = H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(exact.RoomControlType, exact.EmitterType, exact.HeatingCostAccountingType);
        var dailyHeatingHours = profile.DailyHeatingHours;

        var usesDedicatedRoomHeaterEq94LossRoute = genericGenerator is null
            && H5056ResolvedHeatingEquipment.TryGeneration(definition, out var emissionGenerationRow)
            && emissionGenerationRow.UsesDedicatedRoomHeaterEq94LossRoute;

        // Raumheizgeräte/Herde use the dedicated Eq. (94) loss route. Its fixed fA,R = 1.25
        // already accounts for regulation/adaptability; adding Eq. (64)/(65) again would double-count
        // the same adjustment. This Part-1/Part-2 reconciliation is explicit in the profile registry.
        var hEmit = usesDedicatedRoomHeaterEq94LossRoute
            ? MonthlyValues<EnergyKWh>.Zero
            : H5056NormativeEquationKernel.Vector(i =>
                H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(
                    specificHeatingEmissionLoss, heatingDays[i], dailyHeatingHours, pre.ReferenceFloorAreaSquareMetres));

        var distribution = CalculateHeatingDistribution(
            pre, building, definition, climate, profile, heatingDays, heatingFractions,
            transmissionConductanceHeatingWattsPerKelvin, ventilationConductanceHeating,
            exact, defaults, systemUnitCountOverride, executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology, executionContext.DiagnosticSharedNetworkGeometry && definition.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiary ? annexDDwellingUnitCount!.Value : 1.0);
        var hDist = distribution.TotalMonthlyLosses;

        H5056HeatingStorageDiagnostics? heatingStorage = null;
        MonthlyValues<EnergyKWh> hStore;
        // An installed, explicitly authored storage component must not disappear simply
        // because the historical H 5056-2 service preset had no heating buffer.
        // Conversely, a source fixture that explicitly requires storage keeps it.
        if (metadata.Features.HasFlag(H5056SystemFeature.HeatingStorage) || definition.HeatingStorageAuthoring is not null)
        {
            H5056HeatingStorageInput storageRow;
            if ((executionContext.DiagnosticMaximumReferenceEquipment || executionContext.DiagnosticStoredReference) && definition.HeatingStorageAuthoring is { } referenceBuffer)
                storageRow = new H5056HeatingStorageInput(H5056HeatingStorageAgeClass.From1994,H5056HeatingStorageSizingRoute.OtherHeatingSystem,H5056HeatingStorageTemperatureRoute.HeatingBoiler,referenceBuffer.Location ?? H5056PipeLocation.Unconditioned,true,false,true,false,true,null,null,false,"B9 OIB §8.2.4 load-balancing buffer; location hypothesis");
            else if (!H5056ResolvedHeatingEquipment.TryStorage(definition, out storageRow))
                throw new InvalidOperationException($"EAW-H5056-WS-034: no source-transcribed Eq. (71) / Tables 29-34 heating-storage row is registered for preset '{definition.Preset}'.");
            if (definition.StorageTopology.Count == 2 &&
                H5056ResolvedHeatingEquipment.GeneratorKind(definition) is (H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump) &&
                definition.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
                    LossInput.StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994} &&
                definition.StorageTopology.SingleOrDefault(x=>x.ServiceRole==H5056StorageServiceRole.SpaceHeating) is {} heatingBuffer &&
                definition.StorageTopology.SingleOrDefault(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater) is {} hpCylinder)
                storageRow=H5056HeatingStorageCatalog.BindHeatPumpStores(storageRow,heatingBuffer.PhysicalStorageId,hpCylinder.PhysicalStorageId);
            var storageNominalPower = definition.Overrides?.NominalHeatingPowerKilowatts;
            if (storageNominalPower.HasValue && annexDDwellingUnitCount is > 0.0)
                storageNominalPower /= annexDDwellingUnitCount.Value;
            storageNominalPower ??= definition.Preset switch
            {
                H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => 8.0,
                H5056HeatingDhwPreset.EfhSolarThermalWoodChip => 25.0,
                _ => null,
            };
            if (!storageNominalPower.HasValue || storageNominalPower <= 0.0)
                throw new InvalidOperationException($"EAW-H5056-WS-035: nominal heating power required by Table 30 is unavailable for preset '{definition.Preset}'.");
            if (executionContext.DiagnosticBivalentJointTimebase) storageRow = storageRow with { SourceTranscribed=false, Source=storageRow.Source+"; B11G conditional independent heating buffer temperature" };
            heatingStorage = H5056HeatingStorageCalculator.Calculate(
                storageRow, storageNominalPower.Value, distribution.MeanHeatingCircuitTemperatureCelsius.ToArray(), heatingDays,
                climate.MonthlyOutdoorTemperatureCelsius.ToArray(), profile.HeatingSetpointCelsius);
            hStore = heatingStorage.TotalMonthlyLosses;
        }
        else hStore = MonthlyValues<EnergyKWh>.Zero;

        var usageDays = profile.MonthlyUsageDays.ToArray();
        H5056DhwLossDiagnostics? dhwDiagnostics = null;
        H5056DhwLossInput? exactDhwRow = null;
        MonthlyValues<EnergyKWh> twEmit;
        MonthlyValues<EnergyKWh> twDist;
        MonthlyValues<EnergyKWh> twStore;
        if (definition.DhwTopology is not null || H5056ResolvedHeatingEquipment.TryDhw(definition, out _))
        {
            var dhwRow = H5056ResolvedHeatingEquipment.Dhw(definition, executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology);
            if (systemUnitCountOverride is { } dhwUnits)
                dhwRow = dhwRow with
                {
                    SystemUnitCount = dhwUnits,
                    GrossFloorAreaPerSystemSquareMetres = dhwUnits == 1 ? pre.GrossFloorAreaSquareMetres : dhwRow.GrossFloorAreaPerSystemSquareMetres
                };
            if (executionContext.DiagnosticSharedNetworkGeometry && definition.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiary)
            {
                // Separate mains once per building; retain local branches/storage and equipment count.
                var n = annexDDwellingUnitCount!.Value;
                var bf = pre.ReferenceFloorAreaSquareMetres*n;
                dhwRow = dhwRow with {DistributionLengthMetres=H5056DhwLossCatalog.DefaultLengthMetres(bf,H5056DhwPipeSection.Distribution,dhwRow.UsageCategory)/n,RiserLengthMetres=H5056DhwLossCatalog.DefaultLengthMetres(bf,H5056DhwPipeSection.Riser,dhwRow.UsageCategory)/n,Source=dhwRow.Source+"; B12W separate shared mains candidate",SourceTranscribed=false};
            }
            exactDhwRow = dhwRow;
            dhwDiagnostics = annexCPlant is not null
                ? H5056DhwLossCalculator.CalculateAnnexCProject(definition.DhwTopology!,definition.HeatingDistributionAuthoring!,
                    pre.GrossFloorAreaSquareMetres,pre.ReferenceFloorAreaSquareMetres,building.HeatingDemand.ToArray(),
                    pre.UsefulDhwHeatDemandKilowattHours.ToArray(),distribution.Diagnostics.Months.Select(m=>m.ReturnTemperatureCelsius??throw new InvalidOperationException("REF8D missing return temperature")).ToArray(),
                    climate.MonthlyOutdoorTemperatureCelsius.ToArray(),profile.HeatingSetpointCelsius,annexCPlant.CirculationPump.MonthlyHours,annexCPlant.CirculationPump.EvidenceId)
                : H5056DhwLossCalculator.Calculate(
                definition.Preset, dhwRow, pre.GrossFloorAreaSquareMetres, pre.ReferenceFloorAreaSquareMetres,
                usageDays, profile.DailyHeatingHours, climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                profile.HeatingSetpointCelsius);
            twEmit = dhwDiagnostics.EmissionLosses;
            twDist = dhwDiagnostics.DistributionLosses;
            twStore = dhwDiagnostics.StorageLosses;
        }
        else
        {
            var twEmissionPower = H5056HeatingDhwCatalog.DhwEmissionControlLossWattsPerSquareMetre * pre.GrossFloorAreaSquareMetres;
            var dhwPipeDelta = Math.Max(0.0, defaults.DhwMeanTemperatureCelsius -
                (exact.DhwDistributionConditioned ? 20.0 : exact.UnconditionedRoomTemperatureCelsius));
            var dhwPipeLength = pre.GrossFloorAreaSquareMetres *
                (exact.DhwDistributionLengthPerGrossFloorArea + exact.DhwRiserLengthPerGrossFloorArea);
            var dhwPipeQ = H5056ExactDefaultCatalog.PipeHeatEmissionWattsPerMetreKelvin(exact.DhwPipeInsulation);
            twEmit = H5056NormativeEquationKernel.Vector(i =>
                twEmissionPower * usageDays[i] * exact.DhwOperatingHoursPerUsageDay / 1000.0);
            twDist = H5056NormativeEquationKernel.Vector(i =>
                dhwPipeDelta * dhwPipeQ * dhwPipeLength * usageDays[i] * exact.DhwOperatingHoursPerUsageDay / 1000.0);
            twStore = H5056NormativeEquationKernel.Vector(i =>
            {
                if (!metadata.Features.HasFlag(H5056SystemFeature.DhwStorage)) return 0.0;
                var dailyTestLoss = 0.8 + 0.003 * pre.GrossFloorAreaSquareMetres;
                return H5056NormativeEquationKernel.HeatingStorageLoss(dailyTestLoss, defaults.DhwMeanTemperatureCelsius, 20.0, usageDays[i]);
            });
        }

        // Candidate only: use a thermal design-equivalent service rating, separate from the installed generator and printed Pkom,WT.
        double? sharedRatingPerUnit = null;
        int localHydronicUnitCount = 1;
        if (executionContext.DiagnosticSharedRating || localOperation?.CylinderBank==true || localTertiary)
        {
            if (definition.Preset is not (H5056HeatingDhwPreset.MfhDistrictHeatingTertiary or H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe or H5056HeatingDhwPreset.MfhGasHeatPump) || exactDhwRow is null || transmissionConductanceHeatingWattsPerKelvin is null || ventilationConductanceHeating is null || genericGenerator is not null || renewablePosting is not null || en48Source is not null)
                throw new InvalidOperationException("REF5S shared rating: incompatible equipment boundary.");
            localHydronicUnitCount = exactDhwRow.LocalStorageUnitCount ?? exactDhwRow.SystemUnitCount;
            if (localHydronicUnitCount <= 0) throw new InvalidOperationException("REF5S invalid local count.");
            var designH = H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(transmissionConductanceHeatingWattsPerKelvin.Value, ventilationConductanceHeating[0], profile.HeatingSetpointCelsius, climate.NormalOutdoorTemperatureCelsius) / localHydronicUnitCount;
            var designTw = H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(pre.ReferenceFloorAreaSquareMetres/localHydronicUnitCount, profile.DailyDhwHeatDemandWhPerSquareMetre);
            sharedRatingPerUnit = designH + designTw;
            if (!double.IsFinite(sharedRatingPerUnit.Value) || sharedRatingPerUnit <= 0) throw new InvalidOperationException("REF5S invalid combined design-equivalent power.");
        }
        H5056AuxiliaryEnergyInput? auxiliaryRow = null;
        H5056AuxiliaryPreGenerationCalculation? auxiliaryPreGeneration = null;
        if (exactDhwRow is not null && H5056ResolvedHeatingEquipment.TryAuxiliaries(definition, out var resolvedAuxiliaryRow))
        {
            if (genericGenerator is not null)
                resolvedAuxiliaryRow = ApplyGenericGeneratorAuxiliaryTopology(resolvedAuxiliaryRow, genericGenerator);
            if(H5056ActualReferenceMethod.IsPhysicalStoredBoiler(definition) && H5056ActualReferenceMethod.HasOwnedHeatingBuffer(definition))
                resolvedAuxiliaryRow=resolvedAuxiliaryRow with {HasHeatingStorageChargingPump=true, SourceTranscribed=false, Source=resolvedAuxiliaryRow.Source+"; explicitly owned buffer charging pump (Eq.245/246)"};
            if (systemUnitCountOverride is { } auxiliaryUnits)
                resolvedAuxiliaryRow = resolvedAuxiliaryRow with { SystemUnitCount = auxiliaryUnits };
            // §13.2.2–3: the declared DHW circuit and indirect storage, not the
            // inherited heating-family preset, determine their default pump auxiliaries.
            // The exchanger remains separately owned; its topology cannot be inferred here.
            if (definition.DhwTopology is { } declaredDhw)
            {
                bool storagePump = declaredDhw.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator &&
                    exactDhwRow.StorageType is (H5056DhwStorageType.IndirectPost1994 or H5056DhwStorageType.IndirectHeatPumpPost1994);
                if (resolvedAuxiliaryRow.HasDhwCirculationPump != exactDhwRow.HasCirculation ||
                    resolvedAuxiliaryRow.HasDhwStorageChargingPump != storagePump)
                    resolvedAuxiliaryRow = resolvedAuxiliaryRow with {
                        HasDhwCirculationPump = exactDhwRow.HasCirculation,
                        HasDhwStorageChargingPump = storagePump,
                        Source = resolvedAuxiliaryRow.Source + "; declared DHW topology (Eq.226–228)" };
            }
            if (executionContext.DiagnosticMaximumReferenceEquipment)
            {
                var isDistrict = metadata.EnergyCarrier == H5056EnergyCarrier.DistrictHeat;
                resolvedAuxiliaryRow = resolvedAuxiliaryRow with {
                    ComponentAge = executionContext.DiagnosticMaximumReferenceModernPelletAuxiliary && definition.HeatingStorageAuthoring is not null ? H5056AuxiliaryComponentAge.From2004 : resolvedAuxiliaryRow.ComponentAge,
                    HasDhwCirculationPump = exactDhwRow.HasCirculation,
                    HasDhwStorageChargingPump = true,
                    HasDhwHeatExchangerChargingPump = isDistrict && !executionContext.DiagnosticMaximumReferenceCombinedRuntime,
                    HasHeatingStorageChargingPump = definition.HeatingStorageAuthoring is not null,
                    BiomassFeedType = definition.HeatingStorageAuthoring is not null ? H5056AuxiliaryBiomassFeedType.Blower : resolvedAuxiliaryRow.BiomassFeedType,
                    SourceTranscribed = false, Source = "B9 reference topology (non-admitted)" };
            }
            if (executionContext.DiagnosticStoredReference)
            {
                // OIB §8.2.3–5: explicit generator/storage equipment, no shared-cycle or legacy runtime overlays.
                // Age/circulation/accounting are inherited from the matching actual fixture only when not specified by OIB.
                resolvedAuxiliaryRow = resolvedAuxiliaryRow with {
                    HasDhwCirculationPump=exactDhwRow.HasCirculation, HasDhwStorageChargingPump=true,
                    HasHeatingStorageChargingPump=definition.HeatingStorageAuthoring is not null,
                    BiomassFeedType=definition.Preset==H5056HeatingDhwPreset.EfhPelletLowTemperature70_55?H5056AuxiliaryBiomassFeedType.Blower:resolvedAuxiliaryRow.BiomassFeedType,
                    SourceTranscribed=false, Source=resolvedAuxiliaryRow.Source+"; REF6D explicit OIB storage/auxiliary topology; shared-device ownership still open." };
            }
            if (executionContext.DiagnosticGasReference)
                resolvedAuxiliaryRow = new H5056AuxiliaryEnergyInput(1,true,false,false,exactDhwRow.HasCirculation,true,false,false,
                    H5056AuxiliaryBurnerFanType.None,H5056AuxiliaryBiomassFeedType.None,resolvedAuxiliaryRow.ComponentAge,false,
                    "REF6G gas absorption: hydronic and indirect DHW pumps; no unrelated electric-HP source pump; age and external auxiliaries conditional");
            if (executionContext.DiagnosticReferenceOwnership)
                resolvedAuxiliaryRow = H5056ReferenceAuxiliaryOwnership.Resolve(definition.Preset,exactDhwRow.HasCirculation,
                    definition.ReferenceAgeStudy?.Age ?? executionContext.DiagnosticMixedPelletAge ?? definition.ReferenceAuxiliaryAuthority?.ComponentAge ??
                    H5056AuxiliaryEnergyCatalog.Resolve(definition.ActualAuxiliaryPreset!.Value).ComponentAge,executionContext.DiagnosticHistoricalEq236,
                    executionContext.DiagnosticDistrictDesignRuntime,executionContext.DiagnosticDistrictSeparateExchangerPump,executionContext.DiagnosticDistrictTopology,definition.DistrictHeatingExchangerRatingKw);
            if(storedOwner is not null && definition.UseOibReferenceBoilerCoefficients && Plant?.IndependentSpaceReference!=true)
            {
                // A replacement boiler owns its Table 57 fan and feed drive.
                // Keep installed attributes on the input receipt for provenance.
                var drives=H5056SharedReferenceEquipment.StoredBoilerAuxiliary(
                    definition.HeatingStorageAuthoring is not null,exactDhwRow.HasCirculation,storedOperation);
                resolvedAuxiliaryRow=resolvedAuxiliaryRow with {
                    ComponentAge=drives.ComponentAge, BurnerFanAge=drives.BurnerFanAge,
                    BurnerFanType=drives.BurnerFanType, BiomassFeedType=drives.BiomassFeedType,
                    Source=storedOperation+" Reference boiler drive age: "+drives.ComponentAge };
            }
            if(definition.ReferenceAgeStudy is {} study)
                resolvedAuxiliaryRow=resolvedAuxiliaryRow with {SourceTranscribed=false,
                    Source=$"Conditional central reference auxiliary age {study.Age}. No installed pump age inherited."};
            if (executionContext.DiagnosticMixedPelletAge is {} mixedAge)
                resolvedAuxiliaryRow=resolvedAuxiliaryRow with {Source=$"REF6G mixed biomass heating candidate; explicitly hypothesized auxiliary age {mixedAge}; no age inherited from actual non-hydronic stove; Eq253/Eq236 hold"};
            // Eq.241 must consume the same resolved emitter class as the emission-loss operator.
            // Do not infer the existence of a hydronic pump from the emitter class alone.
            resolvedAuxiliaryRow = resolvedAuxiliaryRow with { HasFanCoilEmission = exact.EmitterType == H5056EmitterType.FanCoil };
            if(annexCPlant is not null)
                resolvedAuxiliaryRow=new H5056AuxiliaryEnergyInput(1,true,false,false,true,true,false,false,
                    H5056AuxiliaryBurnerFanType.None,H5056AuxiliaryBiomassFeedType.None,H5056AuxiliaryComponentAge.From2004,false,
                    "REF8D: three declared pump owners, no separate exchanger pump; " + annexCPlant.EquipmentEvidenceId);
            auxiliaryRow = resolvedAuxiliaryRow;
            // Resolve ownership BEFORE Eq.38 so the absent exchanger pump earns no recovery credit.
            var preGenerationAuxiliaryRow = resolvedAuxiliaryRow;
            if (executionContext.DiagnosticSharedSecondaryExchangerPump)
            {
                if (genericGenerator is not null || (definition.GeneratorClassification is not null && !physicalDistrict &&
                        !(executionContext.ApEquivalentAirHeatingComparison && executionContext.DiagnosticOfficeMaximumExchangerRating &&
                          H5056ActualReferenceMethod.IsCoupledNwgSecondary(definition))) ||
                    !H5056ResolvedHeatingEquipment.TryGeneration(definition, out var sharedGeneration) ||
                    sharedGeneration.Route != H5056HeatingGenerationRoute.CombinedDistrictSecondary || sharedGeneration.HasDhwStorage ||
                    exactDhwRow.StorageType != H5056DhwStorageType.None || resolvedAuxiliaryRow.HasDhwStorageChargingPump ||
                    resolvedAuxiliaryRow.HasHeatingStorageChargingPump || !resolvedAuxiliaryRow.HasHydronicHeatingDistributionPump ||
                    !resolvedAuxiliaryRow.HasDhwHeatExchangerChargingPump || resolvedAuxiliaryRow.SystemUnitCount != sharedGeneration.SystemUnitCount ||
                    definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.IndependentDirectElectric ||
                    definition.StorageTopology.Count != 0 || definition.HeatingStorageAuthoring is not null ||
                    definition.Overrides?.NominalHeatingPowerKilowatts is not null || renewablePosting is not null || en48Source is not null ||
                    (annexBAdditionalGenerationHeat is not null && !(executionContext.ValidationOnlyContext && executionContext.DiagnosticOfficeMaximumExchangerRating &&
                      executionContext.SourceNote.StartsWith(H5056ActualReferenceMethod.ProfileId+"; ",StringComparison.Ordinal) &&
                      definition.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator} &&
                      annexBAdditionalGenerationHeat.ToArray().All(v=>double.IsFinite(v)&&v>=0))))
                    throw new InvalidOperationException("EAW-H5056-B7H: shared-pump candidate requires a catalog-owned storage-free combined secondary exchanger without competing generator or auxiliary ownership.");
                preGenerationAuxiliaryRow = resolvedAuxiliaryRow with { HasDhwHeatExchangerChargingPump = false,
                    SourceTranscribed = false, Source = resolvedAuxiliaryRow.Source + "; B7H shared-pump diagnostic: separate exchanger pump absent" };
            }
            if(sharedSecondaryOwner is not null)
            {
                if(exactDhwRow.StorageType!=H5056DhwStorageType.None||
                   resolvedAuxiliaryRow is not {HasHydronicHeatingDistributionPump:true,
                     HasDhwHeatExchangerChargingPump:true,HasDhwStorageChargingPump:false,HasHeatingStorageChargingPump:false}||
                   !H5056ResolvedHeatingEquipment.TryGeneration(definition,out var sharedSecondaryRow)||
                   sharedSecondaryRow is not {Route:H5056HeatingGenerationRoute.CombinedDistrictSecondary,HasDhwStorage:false,SystemUnitCount:1})
                    throw new InvalidOperationException("Connected secondary exchanger no longer matches its released service and pump rows.");
                // The common drive is evaluated once in post-generation.
                // There is no separate charging-pump heat to deduct in Eq.38.
                preGenerationAuxiliaryRow=resolvedAuxiliaryRow with {HasDhwHeatExchangerChargingPump=false,
                    SourceTranscribed=false,Source=resolvedAuxiliaryRow.Source+"; connected common secondary-exchanger drive (engineering interpretation open)"};
            }
            double? diagnosticStorageChargingRating = null;
            if ((boilerDuty is not null||executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership) && !H5056ActualReferenceMethod.IsPhysicalBoiler(definition))
            {
                if (genericGenerator is not null || definition.GeneratorClassification is not null ||
                    !H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(definition.Preset) ||
                    !H5056ResolvedHeatingEquipment.TryGeneration(definition, out var boiler) ||
                    boiler.Route != H5056HeatingGenerationRoute.CombinedBoiler || !boiler.Modulating || boiler.Fuel == H5056BoilerFuel.Oil ||
                    !double.IsFinite(boiler.NominalPowerPerSystemKilowatts) || boiler.NominalPowerPerSystemKilowatts <= 0 ||
                    resolvedAuxiliaryRow.SystemUnitCount != (systemUnitCountOverride ?? boiler.SystemUnitCount) ||
                    resolvedAuxiliaryRow.HasDhwHeatExchangerChargingPump || resolvedAuxiliaryRow.HasHeatingStorageChargingPump ||
                    resolvedAuxiliaryRow.HasOilPump || resolvedAuxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Blower ||
                    definition.Overrides?.NominalHeatingPowerKilowatts is not null || renewablePosting is not null || en48Source is not null || annexBAdditionalGenerationHeat is not null ||
                    definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.IndependentDirectElectric ||
                    definition.StorageTopology.Count != 0 || definition.HeatingStorageAuthoring is not null)
                    throw new InvalidOperationException("EAW-H5056-B8B: unsupported catalog combined boiler equipment or override.");
                diagnosticStorageChargingRating = boiler.NominalPowerPerSystemKilowatts;
            }
            if(executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership && H5056ActualReferenceMethod.IsPhysicalStoredBoiler(definition))
                diagnosticStorageChargingRating=definition.GeneratorClassification!.NominalPowerKilowatts;
            if (combinedReference) diagnosticStorageChargingRating = definition.Overrides!.NominalHeatingPowerKilowatts;
            // The single indirect cylinder is charged by the same independently
            // sized compressor that supplies the heating circuit. Eq.228 uses
            // its executed nameplate, not the separate Eq.43 design candidate.
            if(referenceCapacity is not null && (exactDhwRow.SingleFamilyHouse||referenceCapacity.SeparateChargingDesign))
            {
                if(diagnosticStorageChargingRating.HasValue || actualDhwRating is not null ||
                   resolvedAuxiliaryRow is not {SystemUnitCount:1,HasDhwStorageChargingPump:true,HasDhwHeatExchangerChargingPump:false} ||
                   dhwDiagnostics is not {StorageUnitCount:1,StorageVolumePerSystemLitres:>0})
                    throw new InvalidOperationException("Reference compressor requires one owned indirect charging loop.");
                // An independently specified central charging circuit retains
                // the combined design rating across climates. Compressor
                // capacity extensions affect conversion duty only.
                diagnosticStorageChargingRating=referenceCapacity.SeparateChargingDesign
                    ?referenceCapacity.CandidateKw:referenceCapacity.NominalKw;
                preGenerationAuxiliaryRow=preGenerationAuxiliaryRow with {SourceTranscribed=false,
                    Source=preGenerationAuxiliaryRow.Source+(referenceCapacity.SeparateChargingDesign
                        ? "; independent combined design charging rating, comparative Eq.228"
                        : "; shared compressor charging rating, Eq.228 interpretation open")};
            }
            // REF5L independent saved reference state identifies the installed shared charging rating.
            // Validation-only: literal Eq228 names P_TW,KN; normative interpretation remains open.
            if (executionContext.ValidationOnlyContext && executionContext.DiagnosticMaximumReferenceEquipment &&
                executionContext.DiagnosticAirWaterReferenceHeatPump && executionContext.DiagnosticAirWaterCrossClassTimebase &&
                exactDhwRow.SingleFamilyHouse && definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator &&
                executionContext.ReferenceComparisonClasses is not null)
            {
                diagnosticStorageChargingRating = definition.Overrides!.NominalHeatingPowerKilowatts;
                preGenerationAuxiliaryRow = preGenerationAuxiliaryRow with { SourceTranscribed = false, Source = preGenerationAuxiliaryRow.Source + "; REF5L shared installed charging rating diagnostic; normative Eq228 interpretation open" };
            }

            if (executionContext.DiagnosticBivalentDeclaredDhwChargingRating)
            {
                // Table47 declares one 8 kW HP for RH and DHW; separate indirect HP store.
                // Test its nominal output as Eq228 P_TW,KN instead of Eq43 fallback. No H5050 target input.
                if (!resolvedAuxiliaryRow.HasDhwStorageChargingPump || exactDhwRow.StorageType != H5056DhwStorageType.IndirectHeatPumpPost1994 ||
                    resolvedAuxiliaryRow.SystemUnitCount != 1 || genericGenerator is not null)
                    throw new InvalidOperationException("EAW-H5056-B11H: incompatible DHW charging topology.");
                diagnosticStorageChargingRating = executionContext.LocalHeatPumpEquipment?.NominalHeatPumpKilowatts ?? H5056HeatPumpGenerationCalculator.BivalentNominalThermalPowerKilowatts;
                preGenerationAuxiliaryRow = preGenerationAuxiliaryRow with { SourceTranscribed=false, Source=preGenerationAuxiliaryRow.Source+"; B11H declared HP nominal charging rating, source applicability open" };
            }
            if(exactDhwRow.LocalStorageUnitCount.HasValue&&!executionContext.ValidationOnlyContext)
            {
                // One central unit supplies a bank of local indirect cylinders.
                // Check the physical count before allowing the conditional
                // design rating per local cylinder. Other banks retain Eq.43.
                if(Plant is null||dhwDiagnostics is null||actualDhwRating is not null||
                   resolvedAuxiliaryRow is not {SystemUnitCount:1,HasDhwStorageChargingPump:true,
                       HasDhwHeatExchangerChargingPump:false,HasDhwCirculationPump:false}||
                   Plant.RequireCylinderBank(definition,exactDhwRow)!=dhwDiagnostics.StorageUnitCount||
                   dhwDiagnostics.SourceClosed||diagnosticStorageChargingRating.HasValue)
                    throw new InvalidOperationException("Unresolved equipment or pump ownership for distributed storage.");
            }
            if (sharedRatingPerUnit.HasValue)
            {
                preGenerationAuxiliaryRow = preGenerationAuxiliaryRow with { HasDhwHeatExchangerChargingPump=false, SourceTranscribed=false, Source=preGenerationAuxiliaryRow.Source+"; REF5S conditional local charging pump and shared design-equivalent rating" };
                diagnosticStorageChargingRating=sharedRatingPerUnit;
            }
            // Common exchanger is assessed once by the building-level service receipt.
            if(commonDirectDhw) preGenerationAuxiliaryRow=preGenerationAuxiliaryRow with{HasDhwHeatExchangerChargingPump=false};
            auxiliaryPreGeneration = annexCPlant is not null ? new H5056AuxiliaryPreGenerationCalculation(
                H5056NormativeEquationKernel.Vector(annexCPlant.CirculationPump.EnergyKWh),
                H5056NormativeEquationKernel.Vector(annexCPlant.StorageChargingPump.EnergyKWh),
                MonthlyValues<EnergyKWh>.Zero,
                H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(pre.ReferenceFloorAreaSquareMetres,profile.DailyDhwHeatDemandWhPerSquareMetre),
                annexCPlant.StorageChargingPump.ElectricalKw,false,auxiliaryRow.Source)
                { AppliedDhwStorageChargingPowerPerSystemKilowatts=annexCPlant.InstalledDhwChargingKw,DhwCirculationUsesContinuousCalendar=true }
                : H5056AuxiliaryEnergyCalculator.CalculatePreGenerationDhw(
                preGenerationAuxiliaryRow, exactDhwRow, pre, profile, usageDays, diagnosticStorageChargingRating, sharedRatingPerUnit.HasValue?H5056B12GAuxiliaryPolicy.Inherited:executionContext.DiagnosticTertiaryAuxiliaryPolicy, annexDDwellingUnitCount, actualDhwRating);
            if(storedOwner is not null)
            {
                if(auxiliaryPreGeneration.AppliedDhwStorageChargingPowerPerSystemKilowatts!=definition.Overrides!.NominalHeatingPowerKilowatts)
                    throw new InvalidOperationException("Stored reference charging and generator ratings disagree.");
                auxiliaryPreGeneration=auxiliaryPreGeneration with {
                    DhwChargingPowerPerSystemKilowatts=auxiliaryPreGeneration.AppliedDhwStorageChargingPowerPerSystemKilowatts };
            }
            if (sharedRatingPerUnit.HasValue) auxiliaryPreGeneration = auxiliaryPreGeneration with { LocalHydronicUnitCount=localHydronicUnitCount, SharedHydronicRatingTotalKw=sharedRatingPerUnit.Value*localHydronicUnitCount };
        }

        if (actualDhwRating is not null && auxiliaryPreGeneration is null)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-010: declared actual rating has no resolved charging pump.");
        if ((boilerDuty is not null||executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership) && auxiliaryPreGeneration is null)
            throw new InvalidOperationException("EAW-H5056-B8B: missing typed pre-generation auxiliary topology.");
        H5056CombinedHeatExchangerPowerResolution? combinedHeatExchangerPower = null;
        if (H5056ResolvedHeatingEquipment.TryGeneration(definition, out var transferGenerationRow) &&
            transferGenerationRow.Route == H5056HeatingGenerationRoute.CombinedDistrictTertiary)
        {
            if (exactDhwRow is null)
                throw new InvalidOperationException(
                    "EAW-H5056-PKOMWT-006: combined tertiary heat-exchanger power requires the typed DHW equipment row.");
            var transferUnits = systemUnitCountOverride ?? transferGenerationRow.SystemUnitCount;
            combinedHeatExchangerPower = H5056CombinedHeatExchangerPowerResolver.ResolveSourceExactDhwPower(
                transferUnits,
                pre.ReferenceFloorAreaSquareMetres,
                profile.DailyDhwHeatDemandWhPerSquareMetre);
        }

        if (definition.DirectEquipmentRows is not null ? H5056ActualReferenceMethod.IsTwoPipe(definition) : definition.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe)
        {
            if (dhwDiagnostics is null || exactDhwRow is null || auxiliaryPreGeneration is null)
                throw new InvalidOperationException(
                    "EAW-H5056-TWOPIPE-001: H 5056-2 section 5.2.17 requires typed DHW losses and pre-generation auxiliaries.");
            dhwDiagnostics = H5056DhwLossCalculator.ApplyTwoPipeRuntimeWeighting(
                dhwDiagnostics,
                exactDhwRow,
                executionContext.DiagnosticTwoPipeBaseQh ? Enumerable.Range(0,12).Select(i=>IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EquationKernel.AllowableMonthlyUsefulHeating(building.HeatTransferHeating[i],building.HeatGainsHeating[i]-pre.BuildingDhwRecovery[i],building.NumericalParameterHeating[i])).ToArray() : building.HeatingDemand.ToArray(),
                pre.UsefulDhwHeatDemandKilowattHours.ToArray(),
                distribution.MeanHeatingCircuitTemperatureCelsius.ToArray(),
                usageDays,
                profile.DailyHeatingHours,
                climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                profile.HeatingSetpointCelsius,
                profile.DailyDhwHeatDemandWhPerSquareMetre,
                combinedHeatExchangerPower ?? throw new InvalidOperationException("EAW-H5056-PKOMWT-007: two-pipe route requires Pkom,WT."),
                auxiliaryPreGeneration.DhwDistributionAuxiliary.ToArray(),
                auxiliaryPreGeneration.DhwHeatExchangerAuxiliary.ToArray(), executionContext.DiagnosticTwoPipeGrossRuntimeDemand,
                executionContext.DiagnosticSharedNetworkGeometry ? annexDDwellingUnitCount!.Value : 1.0,
                executionContext.DiagnosticAnnexCServiceTemperature ? distribution.Diagnostics.Months.Select(m => m.ReturnTemperatureCelsius ?? throw new InvalidOperationException("B12W return temperature missing")).ToArray() : null,
                executionContext.DiagnosticContinuousTwoPipe ? distribution.ResolvedInput!.DesignReturnTemperatureCelsius : null);
            twDist = dhwDiagnostics.DistributionLosses;
            if (executionContext.DiagnosticContinuousTwoPipe)
            {
                // Eq6 needs the actual resolved recoverable DHW losses, not the preliminary network estimate.
                distribution = CalculateHeatingDistribution(pre, building, definition, climate, profile, heatingDays, heatingFractions,
                    transmissionConductanceHeatingWattsPerKelvin, ventilationConductanceHeating, exact, defaults, systemUnitCountOverride,
                    false, 1.0, dhwDiagnostics.RecoverableLosses);
                hDist=distribution.TotalMonthlyLosses;
            }
        }

        // Stage 6C.4: explicitly settled physical solar energy is the ONLY thermal solar
        // owner for these months.  An EN collector outlet is never credited directly;
        // the signed storage/service receipt has been closed by Prepare().
        H5056SolarStorageLossReconciliation.Resolution? solarLossResolution=null;
        if (renewablePosting is not null)
        {
            if (renewablePosting.ZoneId != pre.ZoneId.Value)
                throw new InvalidOperationException("EN43-6C4-ZONE: renewable posting belongs to a different zone");
            // Revalidate the receipt; callers cannot supply arbitrary vectors masquerading as
            // independently settled, source-closed solar energy.
            var verified = H5056En15316Part43NativePosting.Prepare(pre.ZoneId.Value, renewablePosting.Settlements);
            if (!verified.HeatingKWh.SequenceEqual(renewablePosting.HeatingKWh) ||
                !verified.DhwKWh.SequenceEqual(renewablePosting.DhwKWh) ||
                !verified.HeatingAuxiliaryKWh.SequenceEqual(renewablePosting.HeatingAuxiliaryKWh) ||
                !verified.DhwAuxiliaryKWh.SequenceEqual(renewablePosting.DhwAuxiliaryKWh) ||
                !verified.RecoverableLoopHeatKWh.SequenceEqual(renewablePosting.RecoverableLoopHeatKWh) ||
                !verified.RecoverableStorageHeatKWh.SequenceEqual(renewablePosting.RecoverableStorageHeatKWh))
                throw new InvalidOperationException("EN43-6C4-TAMPER: frozen renewable posting vectors differ from settled receipts");
            // Full loss-vector ownership is required: the H5056 storage rows
            // cannot be fractionally separated by source after aggregation.
            // A different named physical store must KEEP its national losses;
            // ONLY a single matching physical owner is excluded, because that
            // exact same tank is already physically settled in EN15316-5.
            var lossResolution=H5056SolarStorageLossReconciliation.Resolve(verified,
                solarStorageOwnership,hStore.ToArray(),twStore.ToArray(),referenceSolarOwnership is not null);
            solarLossResolution=lossResolution;
            if(lossResolution.ExcludeHeatingLoss)
            {
                if(heatingStorage is null || definition.HeatingStorageAuthoring is null ||
                    definition.HeatingStorageAuthoring.PhysicalStorageId != lossResolution.HeatingLossOwnerId ||
                    systemUnitCountOverride is >1 || annexDDwellingUnitCount is >1.0)
                    throw new InvalidOperationException("EN43-6C5-HEAT-IDENTITY: matching national heating tank must be uniquely authored and must have exactly the same physical storage ID");
                hStore=MonthlyValues<EnergyKWh>.Zero;
                heatingStorage=heatingStorage with
                {
                    TotalMonthlyLosses=MonthlyValues<EnergyKWh>.Zero,
                    ConditionedMonthlyLosses=MonthlyValues<EnergyKWh>.Zero,
                    UnconditionedMonthlyLosses=MonthlyValues<EnergyKWh>.Zero,
                    Source=heatingStorage.Source+"; REPLACED_BY_EXACT_EN15316_5_OWNER:"+lossResolution.HeatingLossOwnerId
                };
            }
            if(lossResolution.ExcludeDhwLoss)
            {
                if(dhwDiagnostics is null || exactDhwRow is null ||
                    definition.DhwTopology is null || exactDhwRow.SystemUnitCount != 1 ||
                    definition.StorageTopology.Count(x=>x.ServiceRole is H5056StorageServiceRole.DomesticHotWater or H5056StorageServiceRole.Combined)!=1 ||
                    !definition.StorageTopology.Any(x=>x.ServiceRole is H5056StorageServiceRole.DomesticHotWater or H5056StorageServiceRole.Combined &&
                        x.PhysicalStorageId==lossResolution.DhwLossOwnerId))
                    throw new InvalidOperationException("EN43-6C5-DHW-IDENTITY: matching national DHW tank requires exactly one named physical storage and an authored DHW topology");
                twStore=MonthlyValues<EnergyKWh>.Zero;
                // Eq.(21) DHW recoverable heat includes conditioned DHW
                // storage losses. Remove only that same owner's previous credit.
                var dhwRecoverable=H5056NormativeEquationKernel.Vector(i=>Math.Max(0,
                    dhwDiagnostics.RecoverableLosses[i]-dhwDiagnostics.ConditionedStorageLosses[i]));
                dhwDiagnostics=dhwDiagnostics with
                {
                    StorageLosses=MonthlyValues<EnergyKWh>.Zero,
                    ConditionedStorageLosses=MonthlyValues<EnergyKWh>.Zero,
                    UnconditionedStorageLosses=MonthlyValues<EnergyKWh>.Zero,
                    RecoverableLosses=dhwRecoverable,
                    Source=dhwDiagnostics.Source+"; REPLACED_BY_EXACT_EN15316_5_OWNER:"+lossResolution.DhwLossOwnerId
                };
            }
        }
        if(executionContext.HourlyDiagnosticSolar && (!executionContext.ValidationOnlyContext || definition.Preset!=H5056HeatingDhwPreset.EfhSolarThermalWoodChip || renewablePosting is not null || Math.Abs(pre.ReferenceFloorAreaSquareMetres-153.6)>1e-8 || !executionContext.DiagnosticSolarAllocationBoundary || Math.Abs(defaults.SolarCollectorAreaSquareMetres-6.25)>1e-8)) throw new InvalidOperationException("REF5W isolated solar fixture only");

        var solarGross = renewablePosting is null
            ? H5056NormativeEquationKernel.Vector(i => SolarGross(metadata, defaults, climate, i))
            : MonthlyValues<EnergyKWh>.Zero;
        var comparisonCollector=executionContext.HourlyDiagnosticSolar||solarBufferOwner is not null;
        var collectorLoop=comparisonCollector
            ?Enumerable.Range(0,12).Select(i=>H5056RenewableSpecialRoutes.ComparisonCollectorLoop(
                climate,i,pre.ReferenceFloorAreaSquareMetres,solarGross[i])).ToArray():null;
        double WRecovery(int i)=>collectorLoop![i].ConditionedPipeLossKwh;
        var solarDhw = new double[12];
        var solarHeating = new double[12];
        var solarNet = new double[12];
        var solarAvailable = Enumerable.Range(0, 12).Select(i =>
            renewablePosting is not null ? renewablePosting.HeatingKWh[i]+renewablePosting.DhwKWh[i] :
            comparisonCollector ? collectorLoop![i].AvailableKwh :
            (definition.DirectEquipmentRows is not null ? H5056ActualReferenceMethod.IsSolarWoodchip(definition) : definition.Preset == H5056HeatingDhwPreset.EfhSolarThermalWoodChip)
                ? H5056RenewableSpecialRoutes.SolarNetYield(climate, i, defaults.SolarCollectorAreaSquareMetres, pre.ReferenceFloorAreaSquareMetres)
                : Math.Max(0.0, solarGross[i] * (1.0 - defaults.SolarPipeLossFraction))).ToArray();

        var circuit = definition.SolarDhwCircuit;
        if (circuit is not null && (renewablePosting is not null || comparisonCollector ||
            metadata.Features.HasFlag(H5056SystemFeature.SolarThermal) ||
            definition.DhwTopology?.LossInput is not { StorageHasSolarRegister:true } tank ||
            tank.StorageVolumeLitres!=circuit.Litres))
            throw new InvalidOperationException("Solar DHW requires exclusive collector and register ownership.");
        var solarYear = circuit?.Resolve(climate,i=>H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(
            pre.UsefulDhwHeatDemandKilowattHours[i],twEmit[i],twDist[i],twStore[i],0,0,
            auxiliaryPreGeneration?.DhwDistributionAuxiliary[i]??0,auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[i]??0));

        // B12G: Eq.(169) service boundary before solar, excluding recoverable collector-pipe heat
        // as permitted in §10.1. No target values and no change to the inherited yield model.
        var solarHeatingBasis = new double[12]; var solarDhwBasis = new double[12];
        if (executionContext.DiagnosticSolarAllocationBoundary||solarBufferOwner is not null)
        {
            for(int i=0;i<12;i++)
            {
                var f=heatingFractions[i];
                var ql=Math.Max(0,building.HeatTransferHeating[i]*f);
                var qg=Math.Max(0,building.HeatGainsHeating[i]-pre.BuildingDhwRecovery[i])*f;
                var rh=H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(hEmit[i],distribution.ConditionedMonthlyLosses[i],heatingStorage?.ConditionedMonthlyLosses[i]??0);
                var rd=(selectedWater?.Values??dhwDiagnostics?.RecoverableLosses??pre.BuildingDhwRecovery)[i];
                var eta=H5056NormativeEquationKernel.EvaluateSystemGainUtilization(ql,qg,rh,rd,comparisonCollector&&f>0?WRecovery(i):0,airHeating.RecoverableLoss[i],Math.Max(1e-12,building.NumericalParameterHeating[i])).Eta;
                solarHeatingBasis[i]=Math.Max(0,ql+hEmit[i]+hDist[i]+hStore[i]-eta*(qg+rh+rd+airHeating.RecoverableLoss[i]));
                if(comparisonCollector) solarHeatingBasis[i]=f>0?.5*solarHeatingBasis[i]:0;
                solarDhwBasis[i]=H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(pre.UsefulDhwHeatDemandKilowattHours[i],twEmit[i],twDist[i],twStore[i],0,0,auxiliaryPreGeneration?.DhwDistributionAuxiliary[i]??0,auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[i]??0);
            }
        }
        // H 5056-1 section 10.1: the simplified combined DHW/space-heating method with a mixed
        // storage is admissible only up to a 20% solar share during the heating period for an EFH.
        if (renewablePosting is null && H5056ActualReferenceMethod.IsSolarWoodchip(definition) && !comparisonCollector)
        {
            var heatingMonths = Enumerable.Range(0, 12).Where(i => heatingFractions[i] > 1e-12).ToArray();
            var periodNeed = heatingMonths.Sum(i =>
                pre.UsefulDhwHeatDemandKilowattHours[i] + twEmit[i] + twDist[i] + twStore[i]
                + building.HeatingDemand[i] + hEmit[i] + hDist[i] + hStore[i]);
            if (executionContext.DiagnosticSolarAllocationCap) periodNeed=heatingMonths.Sum(i=>solarHeatingBasis[i]+solarDhwBasis[i]);
            var periodYield = heatingMonths.Sum(i => solarAvailable[i]);
            var scale = H5056SolarThermalSourceSemantics.ProportionalHeatingPeriodCapScale(periodNeed, periodYield);
            foreach (var i in heatingMonths) solarAvailable[i] *= scale;
        }

        for (var i = 0; i < 12; i++)
        {
            var dhwNeed = pre.UsefulDhwHeatDemandKilowattHours[i] + twEmit[i] + twDist[i] + twStore[i];
            var heatingNeed = building.HeatingDemand[i] + hEmit[i] + hDist[i] + hStore[i];
            if (solarYear is not null)
            {
                solarAvailable[i]=solarYear.Months[i].Net;
                solarDhw[i]=solarYear.Months[i].Dhw;
            }
            else if (renewablePosting is not null)
            {
                solarDhw[i] = renewablePosting.DhwKWh[i];
                solarHeating[i] = renewablePosting.HeatingKWh[i];
                if (solarHeating[i] > heatingNeed + 1e-8 || solarDhw[i] > dhwNeed + 1e-8)
                    throw new InvalidOperationException("EN43-6C4-SERVICE-DEMAND: delivered solar heat exceeds its frozen H5056 service demand");
            }
            else
            {
                var allocated = (definition.DirectEquipmentRows is not null ? H5056ActualReferenceMethod.IsSolarWoodchip(definition) : definition.Preset == H5056HeatingDhwPreset.EfhSolarThermalWoodChip)
                    ? H5056NormativeEquationKernel.Eq167To172AllocateSolarYield(solarAvailable[i], (executionContext.DiagnosticSolarAllocationBoundary||solarBufferOwner is not null)?solarHeatingBasis[i]:heatingNeed, (executionContext.DiagnosticSolarAllocationBoundary||solarBufferOwner is not null)?solarDhwBasis[i]:dhwNeed)
                    : H5056NormativeEquationKernel.Eq161To166AllocateSolarYield(solarAvailable[i], dhwNeed, heatingNeed);
                solarDhw[i] = allocated.SolarDhw;
                solarHeating[i] = allocated.SolarHeating;
            }
            solarNet[i] = solarDhw[i] + solarHeating[i];
        }

        var envH = new double[12];
        var envTw = new double[12];
        var genH = new double[12];
        var genTw = new double[12];
        var finalElectricityH = new double[12];
        var finalElectricityTw = new double[12];
        var finalGaseousH = new double[12];
        var finalGaseousTw = new double[12];
        var finalLiquidH = new double[12];
        var finalLiquidTw = new double[12];
        var finalSolidBiogenicH = new double[12];
        var finalSolidBiogenicTw = new double[12];
        var finalHydrogenH = new double[12];
        var finalHydrogenTw = new double[12];
        var auxH = new double[12];
        var auxTw = new double[12];
        var collectorAuxiliary=new List<H5056RenewableSpecialRoutes.CollectorAuxiliaryMonth>();
        var chpEl = new double[12];
        var qheb = new double[12];
        var qhebHeating = new double[12];
        var qhebDhw = new double[12];
        var requiredH = new double[12];
        var requiredTw = new double[12];
        var baseBuildingGains = new double[12];
        var utilizationFactors = new double[12];
        var recoverableHeating = new double[12];
        var recoverableSolar = new double[12];
        var recoverableDhw = selectedWater?.Values ?? dhwDiagnostics?.RecoverableLosses ?? pre.BuildingDhwRecovery;

        // Eq. (74)/(38) are resolved before generator dispatch. This removes the former
        // building.HeatingDemand + percentage-loss proxy from all source-transcribed QH,WB routes.
        // Keep the circuit calendar intact. The thermal balance and its
        // recovery receipt must both use the same service-day fraction.
        var referenceCalendarApplied=referenceCapacity is not null && exactDhwRow?.SingleFamilyHouse==true ||
            executionContext.ValidationOnlyContext && executionContext.DiagnosticMaximumReferenceEquipment &&
            executionContext.DiagnosticAirWaterReferenceHeatPump && executionContext.DiagnosticAirWaterCrossClassTimebase &&
            exactDhwRow?.SingleFamilyHouse==true && executionContext.ReferenceComparisonClasses is not null;
        for (var i = 0; i < 12; i++)
        {
            baseBuildingGains[i] = Math.Max(0.0, building.HeatGainsHeating[i] - pre.BuildingDhwRecovery[i]);
            // REF5L isolated counterfactual: use calendar ratio of the resolved heating days
            // in the thermal balance only, not a reference-derived numerical coefficient.
            var fH = referenceCalendarApplied
                ? Math.Clamp(heatingDays[i] / new double[] {31,28,31,30,31,30,31,31,30,31,30,31}[i], 0.0, 1.0)
                : executionContext.ApProcessAirRecoveryCalendarComparison ? (double)heatingDays[i]/heatingPeriod.Months[i].CalendarDays : heatingFractions[i];
            var qLossFH = H5056NormativeEquationKernel.HeatingPeriodServiceContribution(building.HeatTransferHeating[i],fH);
            var qGainFH = H5056NormativeEquationKernel.HeatingPeriodServiceContribution(baseBuildingGains[i],fH);
            // H 5056-1 Eq. (20): storage heat is recoverable only in heated rooms.
            // Keep total storage losses in Eq. (74)/(15); location partitions the gain, not the loss.
            recoverableHeating[i] = H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(
                hEmit[i], distribution.ConditionedMonthlyLosses[i], heatingStorage?.ConditionedMonthlyLosses[i] ?? 0.0);
            recoverableSolar[i] = solarYear is not null && circuit is not null
                ? (fH>0 && circuit.Inside>0 ? solarYear.Months[i].AppliedPipeLoss * (30*circuit.Inside)/(30*circuit.Inside+37*circuit.Outside) : 0)
                : renewablePosting is not null ?
                renewablePosting.RecoverableLoopHeatKWh[i]+renewablePosting.RecoverableStorageHeatKWh[i]
                : H5056ActualReferenceMethod.IsSolarWoodchip(definition) && fH > 1e-12
                ? comparisonCollector ? WRecovery(i) : H5056RenewableSpecialRoutes.SolarRecoverableHeatedPipeLoss(
                    climate, i, pre.ReferenceFloorAreaSquareMetres,
                    H5056SolarThermalSourceSemantics.ReconciledCollectorPipeHeatEmissionWattsPerMetreKelvin)
                : 0.0;
            var waterInput=new H5056PhysicalThermalOperation.WaterInput(pre.UsefulDhwHeatDemandKilowattHours[i],
                twEmit[i],twDist[i],twStore[i],solarDhw[i],auxiliaryPreGeneration?.DhwDistributionAuxiliary[i]??0,
                auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[i]??0);
            var service=H5056PhysicalThermalOperation.ResolveServices(new(qLossFH,qGainFH,
                Math.Max(1e-12,building.NumericalParameterHeating[i]),hEmit[i],hDist[i],hStore[i],
                recoverableHeating[i],recoverableDhw[i],recoverableSolar[i],airHeating.RecoverableLoss[i],
                airHeating.TotalLoss[i],solarHeating[i],DirectAirSupply:airHeating.DirectSupply[i]),
                waterInput,solarYear is not null||physicalSolarOwnership is not null||solarBufferOwner is not null);
            utilizationFactors[i]=service.Heating.Utilization;
            requiredH[i]=service.Heating.RequiredHeat;
            requiredTw[i]=service.RequiredWater;
            if(executionContext.BuildingDemandBoundaryMode == H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar)
            {
                // Retain the explicit historical published-Qh* diagnostic, never use it for the ordinary physical inlet.
                requiredH[i]=Math.Max(0.0,building.HeatingDemand[i]+hEmit[i]+hDist[i]+hStore[i]+airHeating.TotalLoss[i]
                    -solarHeating[i]-airHeating.DirectSupply[i]
                    -utilizationFactors[i]*(recoverableHeating[i]+recoverableDhw[i]+recoverableSolar[i]+airHeating.RecoverableLoss[i]));
                if(physicalSolarOwnership is not null&&Math.Abs(requiredH[i]-service.Heating.RequiredHeat)>1e-8)
                    throw new InvalidOperationException("REF7Q: settled solar heat does not match the physical service balance.");
            }
        }

        // HF5: expose the very same native Eq.74/Eq.38 boundary; do not enter generation or
        // any downstream auxiliary dispatch. The ordinary full calculation is unchanged.
        if (capture is not null)
        {
            capture(new H5056NativeNwgUpstream.LocalReceipt(
                definition.NativeGeneratorIdentity ?? throw new InvalidOperationException("HF5: generator identity missing"),
                pre.SourceId, new MonthlyValues<EnergyKWh>(requiredH), new MonthlyValues<EnergyKWh>(requiredTw),
                hEmit, hDist, distribution.ConditionedMonthlyLosses, twEmit, twDist, twStore,
                new MonthlyValues<EnergyKWh>(recoverableHeating), recoverableDhw,
                airHeating, auxiliaryPreGeneration?.DhwDistributionAuxiliary ?? MonthlyValues<EnergyKWh>.Zero,
                auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary ?? MonthlyValues<EnergyKWh>.Zero,
                auxiliaryPreGeneration?.DhwStorageAuxiliary ?? MonthlyValues<EnergyKWh>.Zero,
                Array.AsReadOnly(heatingDays.ToArray()), Array.AsReadOnly(usageDays.ToArray()), dailyHeatingHours,
                distribution.MeanHeatingCircuitTemperatureCelsius, dhwDiagnostics,
                distribution.Diagnostics, Array.AsReadOnly(utilizationFactors),
                new MonthlyValues<EnergyKWh>(baseBuildingGains), Array.AsReadOnly(heatingFractions.ToArray())));
            return null;
        }

        // Annex B is a generation-loss-only feedback. The 1.05·Q_C,Abs provision must be
        // included when re-evaluating heat-generation losses, but it is NOT inserted into Eq.(14)/(15)
        // as ordinary space-heating demand. The Annex-B caller uses only the loss delta between
        // this pass and the baseline pass.
        var generationRequiredH = annexBAdditionalGenerationHeat is null
            ? requiredH
            : Enumerable.Range(0, 12).Select(i => requiredH[i] + Math.Max(0.0, annexBAdditionalGenerationHeat[i])).ToArray();

        // Dispatch post-recovery heat, including only the generation-side
        // Annex B increment. Storage and auxiliary gains are already in the
        // Eq.74/38 inlets and must never be posted a second time.
        var connected=Plant?.Resolve(definition,new MonthlyValues<EnergyKWh>(generationRequiredH),
            new MonthlyValues<EnergyKWh>(requiredTw),annexDDwellingUnitCount??1);
        if(connected is not null)
        {
            generationRequiredH=connected.Heating.ToArray();
            requiredTw=connected.Dhw.ToArray();
        }
        // Resolve independent service ownership before any generator rating or
        // conversion. All proven heating-only operators consume the same water
        // boundary, rather than calculating an unrelated resistance heater.
        var independentDhwCarrier = !executionContext.ValidationOnlyContext &&
            en48Source is null && genericGenerator is null && renewablePosting is null &&
            annexBAdditionalGenerationHeat is null
            ? H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(definition) : null;
        bool independentWaterOwner=connected is {IndependentElectricWater:true,FixedHeatingOwner:not null} &&
            !executionContext.ValidationOnlyContext&&en48Source is null&&renewablePosting is null&&
            annexBAdditionalGenerationHeat is null&&actualDhwRating is null&&definition.PhysicalHeatPumpServices is null;
        bool separateHpDispatch=independentWaterOwner&&
            (genericGenerator?.GeneratorKind??H5056ResolvedHeatingEquipment.GeneratorKind(definition))==H5056GeneratorKind.HeatPump;
        bool separateBoilerDispatch=independentWaterOwner&&genericGenerator is not null&&IsGenericBoiler(genericGenerator)&&
            genericGenerator.GeneratorKind!=H5056GeneratorKind.CombinationBoiler&&
            genericGenerator.Section18BoilerFamily!=H5056Section18BoilerFamily.CombinationInstantaneous&&
            genericGenerator.BoilerInstallation is not null&&
            definition.NativeGeneratorIdentity is {ServesHeating:true,ServesDhw:false} boilerOwner&&
            boilerOwner.GeneratorId==connected!.FixedHeatingOwner&&
            boilerOwner.Kind==genericGenerator.GeneratorKind&&boilerOwner.Carrier==genericGenerator.Fuel;
        bool separateWaterDispatch=independentWaterOwner&&
            (separateHpDispatch||separateBoilerDispatch||independentDhwCarrier.HasValue);
        H5056PhysicalThermalOperation.DirectElectricDhwBalance ConvertWater(int m)
            =>H5056PhysicalThermalOperation.ResolveDirectElectricDhw(
                pre.UsefulDhwHeatDemandKilowattHours[m],twEmit[m],twDist[m],twStore[m],
                auxiliaryPreGeneration?.DhwDistributionAuxiliary[m]??0,
                auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[m]??0,solarDhw[m]);
        // Dispatch water as soon as its own inlet is resolved. Outdoor pipe
        // and storage losses now use this climate; indoor rows reuse the
        // conversion carried by prebalance. Neither needs a space-heat rating.
        if(separateWaterDispatch)
        {
            var inlet=connected!;
            if(pre.LocalWater is {} early&&(early.Owner!=inlet.WaterOwner||early.Tank!=inlet.TankId))
                throw new InvalidOperationException("Prebalance water conversion belongs to another physical owner.");
            // Reuse a local prebalance conversion only when the postbalance
            // still has its original (zero solar / pump heat) operands.
            var changedCredit=Enumerable.Range(0,12).Any(m=>solarDhw[m]!=0||
                (auxiliaryPreGeneration?.DhwDistributionAuxiliary[m]??0)!=0||
                (auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[m]??0)!=0);
            var conversion=changedCredit||pre.LocalWater is null
                ?new H5056CoupledPlant.WaterDispatch(inlet.WaterOwner,inlet.TankId!,ConvertWater)
                :pre.LocalWater;
            if(conversion.Owner!=inlet.WaterOwner||conversion.Tank!=inlet.TankId||
               Enumerable.Range(0,12).Any(m=>
                 Math.Abs(inlet.Dhw[m]-conversion.Months[m].Inlet)>1e-8*Math.Max(1,inlet.Dhw[m])))
                throw new InvalidOperationException("Independent water conversion differs from the connected Eq.38 inlet.");
            connected=inlet with {Conversion=conversion};
        }
        var heatingGeneratorWaterInlet=separateWaterDispatch?new double[12]:requiredTw;
        H5056ChpPhysicalDispatch.Receipt[]? cogeneration=null;
        H5056HeatingGenerationCalculation? exactGeneration = null;
        H5056HeatingGenerationInput? exactGenerationRow = null;
        var generationHeatingValueFactor = defaults.HigherToLowerHeatingValueFactor;
        H5056HeatingGenerationInput? resolvedGenerationRow = null;
        H5056Section18ResolvedDefaults? genericSection18 = null;
        if (en48Source is null && genericGenerator is not null && IsGenericBoiler(genericGenerator))
        {
            var autoPower = ResolveAutomaticNominalPower(
                generationRequiredH, heatingGeneratorWaterInlet, heatingDays, usageDays, dailyHeatingHours,
                definition.Overrides?.NominalHeatingPowerKilowatts ?? genericGenerator.NominalPowerKilowatts);
            (resolvedGenerationRow, genericSection18) = BuildGenericBoilerGenerationRow(genericGenerator, autoPower);
            if(separateBoilerDispatch)
            {
                definition.NativeGeneratorIdentity!.Validate();
                resolvedGenerationRow=resolvedGenerationRow with {
                    Route=H5056HeatingGenerationRoute.SeparateBoiler,
                    HasDhwStorage=false,
                    CombinedBoilerDhwTemperatureBasis=H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,
                    Source=resolvedGenerationRow.Source+"; graph-owned heating-only boiler, independent electric cylinder" };
            }
            // Explicitly owned indirect cylinder: preserve the already resolved volume at
            // the Eq. (43)/(53)/(114) boundary. Legacy rows keep their existing interpretation.
            if (definition.NativeGeneratorIdentity is { ServesHeating: true, ServesDhw: true } installed &&
                definition.DhwTopology is { GeneratorConnection: H5056DhwGeneratorConnection.SharedHeatingGenerator } topology &&
                topology.GeneratorPhysicalId == installed.GeneratorId &&
                definition.StorageTopology.Count(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater)==1 &&
                (definition.StorageTopology.Count==1 || H5056ActualReferenceMethod.HasOwnedHeatingBuffer(definition)) &&
                definition.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater) is { } cylinder &&
                !string.IsNullOrWhiteSpace(cylinder.PhysicalStorageId) &&
                genericGenerator.Section18BoilerFamily != H5056Section18BoilerFamily.CombinationInstantaneous &&
                topology.LossInput is { SystemUnitCount: 1, StorageType: H5056DhwStorageType.IndirectPost1994 } &&
                dhwDiagnostics is { SystemUnitCount: 1, StorageVolumePerSystemLitres: > 0 } &&
                (!systemUnitCountOverride.HasValue || systemUnitCountOverride.Value == 1) &&
                !annexDDwellingUnitCount.HasValue)
            {
                installed.Validate();
                if (installed.ZoneId != definition.ZoneId || installed.Kind != genericGenerator.GeneratorKind || installed.Carrier != genericGenerator.Fuel ||
                    cylinder.VolumeLitres is not double declaredVolume || Math.Abs(declaredVolume - dhwDiagnostics.StorageVolumePerSystemLitres) > 1e-8 ||
                    cylinder.LocationId != topology.LossInput.StorageLocation.ToString())
                    throw new InvalidOperationException("EAW-H5056-STORED-BOILER-OWNER: installed cylinder identity/volume/location conflicts with the resolved DHW loss topology.");
                resolvedGenerationRow = resolvedGenerationRow with
                {
                    HasDhwStorage = true,
                    CombinedBoilerDhwTemperatureBasis = H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16,
                    Source = resolvedGenerationRow.Source + "; explicitly owned indirect DHW cylinder: resolved Eq. (43)/(53)/(114) storage boundary."
                };
            }
            // An explicitly authored installed boiler with an indirect DHW cylinder must
            // never silently enter the storage-free Eq. (114) / Eq. (53) route merely
            // because the physical cylinder ownership contract is incomplete.
            // Older untyped service presets and explicit diagnostic routes retain their
            // existing behavior; no reference result can select this rule.
            if (genericGenerator.BoilerInstallation is not null &&
                !executionContext.ValidationOnlyContext &&
                definition.DhwTopology is { GeneratorConnection: H5056DhwGeneratorConnection.SharedHeatingGenerator,
                    LossInput.StorageType: H5056DhwStorageType.IndirectPost1994 } &&
                !resolvedGenerationRow.HasDhwStorage)
                throw new InvalidOperationException("EAW-H5056-STORED-BOILER-OWNER: explicitly installed boiler with indirect DHW storage requires a matching physical cylinder and generator ownership; no instantaneous fallback.");

        }
        else if (en48Source is null && genericGenerator is null && H5056ResolvedHeatingEquipment.TryGeneration(definition, out var presetGenerationRow))
        {
            resolvedGenerationRow = presetGenerationRow;
        }

        if (resolvedGenerationRow is { } generationRow)
        {
            if (systemUnitCountOverride is { } generationUnits)
                generationRow = generationRow with { SystemUnitCount = generationUnits };
            if (genericGenerator is null && definition.GeneratorClassification?.Section18BoilerSelector is { } section18 && generationRow.IsBoiler)
            {
                var resolved18 = H5056Section18BoilerDefaultCatalog.Resolve(section18);
                if (!resolved18.EfficiencyAtThirtyPercent.HasValue)
                    throw new InvalidOperationException($"EAW-H5056-S18-002: selected {resolved18.Row.SourceRowId} has no printed C/D values for Eq.(326); a generic modulating boiler calculation cannot invent η30.");
                var expectedFuel = resolved18.Row.FuelClass switch
                {
                    H5056Section18FuelClass.Gaseous => H5056BoilerFuel.Gas,
                    H5056Section18FuelClass.Liquid => H5056BoilerFuel.Oil,
                    H5056Section18FuelClass.Solid => H5056BoilerFuel.Solid,
                    _ => throw new ArgumentOutOfRangeException()
                };
                var carrierCompatible = resolved18.Row.FuelClass switch
                {
                    H5056Section18FuelClass.Gaseous => metadata.EnergyCarrier == H5056EnergyCarrier.NaturalGas,
                    H5056Section18FuelClass.Liquid => metadata.EnergyCarrier == H5056EnergyCarrier.HeatingOil,
                    H5056Section18FuelClass.Solid => metadata.EnergyCarrier is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips,
                    _ => false
                };
                if (!carrierCompatible)
                    throw new InvalidOperationException($"EAW-H5056-S18-005: §18 selector fuel {resolved18.Row.FuelClass} is incompatible with authored production topology carrier {metadata.EnergyCarrier}; no cross-fuel preset fallback is allowed.");
                generationHeatingValueFactor = resolved18.Row.FuelClass switch
                {
                    H5056Section18FuelClass.Gaseous => 1.11,
                    H5056Section18FuelClass.Liquid => 1.06,
                    H5056Section18FuelClass.Solid => 1.08,
                    _ => throw new ArgumentOutOfRangeException()
                };
                generationRow = generationRow with
                {
                    NominalPowerPerSystemKilowatts = section18.NominalPowerKilowatts,
                    Fuel = expectedFuel,
                    EfficiencyA = resolved18.Row.A,
                    EfficiencyB = resolved18.Row.B,
                    EfficiencyC = resolved18.Row.C!.Value,
                    EfficiencyD = resolved18.Row.D!.Value,
                    StandbyE = resolved18.Row.E,
                    StandbyF = resolved18.Row.F,
                    Source = generationRow.Source + $" §18 override={resolved18.Row.SourceRowId}; profile={H5056Section18BoilerDefaultCatalog.ProfileId}."
                };
            }
            if (genericSection18 is not null)
            {
                generationHeatingValueFactor = genericSection18.Row.FuelClass switch
                {
                    H5056Section18FuelClass.Gaseous => 1.11,
                    H5056Section18FuelClass.Liquid => 1.06,
                    H5056Section18FuelClass.Solid => 1.08,
                    _ => generationHeatingValueFactor
                };
            }
            if (definition.UseOibReferenceBoilerCoefficients)
            {
                if (genericGenerator is not null || definition.GeneratorClassification?.Section18BoilerSelector is not null)
                    throw new InvalidOperationException("EAW-H5056-REFERENCE-OWNER: explicit installed boiler selector conflicts with reference overlay.");
                generationRow = H5056HeatingGenerationCatalog.ApplyOibReferenceCoefficients(definition.Preset, generationRow);
            }
            if (executionContext.DiagnosticStoredReference)
            {
                generationRow = generationRow with { HasDhwStorage=true, Placement=H5056BoilerPlacement.Unconditioned,
                    NominalPowerPerSystemKilowatts=definition.Overrides!.NominalHeatingPowerKilowatts!.Value,
                    CombinedBoilerDhwTemperatureBasis=generationRow.IsBoiler?H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16:H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,
                    Source=generationRow.Source+(storedOwner is null?"; REF6D independently materialized stored reference; no combined runtime/cycling override.":"; "+storedOperation) };
            }
            if (executionContext.DiagnosticMaximumReferenceEquipment && generationRow.Route == H5056HeatingGenerationRoute.CombinedDistrictSecondary)
                generationRow = generationRow with { HasDhwStorage = true, Placement=H5056BoilerPlacement.Unconditioned, Source="B9 central stored district exchanger (non-admitted)" };
            if(annexCPlant is not null)
            {
                if(generationRow.Route!=H5056HeatingGenerationRoute.CombinedDistrictSecondary) throw new InvalidOperationException("REF8D secondary exchanger required");
                generationRow=generationRow with {HasDhwStorage=true, Source="REF8D declared central secondary exchanger; Eq.(120)-(121); " + annexCPlant.EquipmentEvidenceId};
                for(int m=0;m<12;m++) annexCPlant.RequireCapacity(m,generationRequiredH[m],requiredTw[m]);
            }
            if(separateWaterDispatch)
            {
                if(generationRow.Route is not (H5056HeatingGenerationRoute.RoomHeaterOrStove or H5056HeatingGenerationRoute.SeparateBoiler))
                    throw new InvalidOperationException("EAW-H5056-DHW-OWNER-003: combined generation row conflicts with separate physical water owner.");
                // A local room-heater source row may describe its paired water
                // store as well. This conversion has no connected DHW storage.
                generationRow=generationRow with {HasDhwStorage=false,
                    CombinedBoilerDhwTemperatureBasis=H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,
                    Source=generationRow.Source+"; heating owner only, water conversion settled separately"};
            }
            // The validated cold shutdown convention applies only to a solar
            // buffer serving one combined boiler. Zero demand on its own
            // supplies no evidence that hot readiness can be cancelled.
            var solarBackup=!executionContext.ValidationOnlyContext&&renewablePosting is null&&
                annexDDwellingUnitCount is null&&genericGenerator is null&&annexCPlant is null&&
                !separateWaterDispatch&&actualDhwRating is null&&boilerDuty is null&&
                connected is {FixedHeatingOwner:not null}&&connected.FixedHeatingOwner==connected.WaterOwner&&
                generationRow is {IsCombined:true,IsBoiler:true,SystemUnitCount:1}&&
                definition.HeatingStorageAuthoring is {HasSolarRegister:true,SolarRegisterConnectionsInsulated:true}&&
                H5056ActualReferenceMethod.IsSolarWoodchip(definition)&&solarNet.Any(v=>v>0);
            exactGenerationRow = generationRow;
            var roomHeaterQhStar = generationRow.Route == H5056HeatingGenerationRoute.RoomHeaterOrStove
                ? H5056NormativeEquationKernel.Vector(i =>
                    definition.ReconcilePositiveH5050DemandWithZeroHeatingFraction
                        ? H5056NormativeEquationKernel.Eq94RoomHeaterQhStarForH5050IntegratedScenario(
                            building.HeatingDemand[i], heatingFractions[i])
                        : H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(
                            building.HeatingDemand[i], heatingFractions[i]))
                : building.HeatingDemand;
            var backupSpace=generationRequiredH;
            var backupWater=heatingGeneratorWaterInlet;
            if(definition.Cogeneration is {} engine)
            {
                if(!generationRow.IsCombined || !generationRow.IsBoiler || generationRow.Fuel!=H5056BoilerFuel.Gas ||
                   generationRow.SystemUnitCount!=1 || separateWaterDispatch || circuit is not null || renewablePosting is not null ||
                   engine.ZoneId!=definition.ZoneId.Value || definition.DhwTopology?.LossInput.StorageVolumeLitres!=engine.CylinderLitres)
                    throw new InvalidOperationException("Heat-led dispatch requires one combined gas backup with its own connected cylinder.");
                cogeneration=Enumerable.Range(0,12).Select(i=>engine.Dispatch(generationRequiredH[i],heatingGeneratorWaterInlet[i],usageDays[i])).ToArray();
                backupSpace=cogeneration.Select((m,i)=>Math.Max(0,generationRequiredH[i]-m.HeatingKilowattHours)).ToArray();
                backupWater=cogeneration.Select((m,i)=>Math.Max(0,heatingGeneratorWaterInlet[i]-m.DhwKilowattHours)).ToArray();
            }
            exactGeneration = H5056HeatingGenerationCalculator.Calculate(
                generationRow, backupSpace, backupWater, roomHeaterQhStar.ToArray(), heatingDays, usageDays, dailyHeatingHours,
                distribution.MeanHeatingCircuitTemperatureCelsius.ToArray(), climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                pre.ReferenceFloorAreaSquareMetres, separateWaterDispatch?0:profile.DailyDhwHeatDemandWhPerSquareMetre,
                profile.HeatingSetpointCelsius, generationRow.HasDhwStorage && dhwDiagnostics is { StorageVolumePerSystemLitres: > 0 } &&
                    dhwDiagnostics.SystemUnitCount == generationRow.SystemUnitCount
                    ? dhwDiagnostics.StorageMeanTemperatureCelsius : defaults.DhwMeanTemperatureCelsius,
                dhwDiagnostics?.MeanPipeTemperatureCelsius.ToArray() ?? Enumerable.Repeat(defaults.DhwMeanTemperatureCelsius, 12).ToArray(),
                generationHeatingValueFactor,
                executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership && H5056ActualReferenceMethod.IsPhysicalStoredBoiler(definition) ? null :
                annexDDwellingUnitCount is > 0.0
                    ? definition.Overrides?.NominalHeatingPowerKilowatts / annexDDwellingUnitCount.Value
                    : definition.Overrides?.NominalHeatingPowerKilowatts,
                combinedHeatExchangerPower,
                // Only a matching resolved topology is a valid Eq.(53) volume source.
                // A legacy/generic mismatched service route is not silently reclassified here.
                !separateWaterDispatch && generationRow.IsBoiler && dhwDiagnostics is not null &&
                    dhwDiagnostics.SystemUnitCount == generationRow.SystemUnitCount &&
                    generationRow.HasDhwStorage == (dhwDiagnostics.StorageVolumePerSystemLitres > 0)
                    ? dhwDiagnostics.StorageVolumePerSystemLitres : null,
                executionContext.DiagnosticStoredCombinedBoilerSharedCycling,
                executionContext.DiagnosticInstantaneousCombinedBoilerLocalTopology,
                exactDhwRow?.SingleFamilyHouse ?? false,
                combinedReference, executionContext.DiagnosticSolarZeroDemandShutdown, generationRow.Route==H5056HeatingGenerationRoute.CombinedDistrictTertiary?sharedRatingPerUnit:null, executionContext.DiagnosticTertiaryOnly || localTertiary, (executionContext.SolarFanOperatingDays is not null||solarBufferOwner is not null) ? heatingStorage?.VolumeLitres ?? throw new InvalidOperationException("REF5X shared buffer missing") : null, actualDhwRating,boilerDuty,(solarBackup || circuit?.ColdShutdownOnFullDisplacement==true)?solarNet:null,cogeneration);
            if(solarBufferOwner is not null)
            {
                if(!solarBackup||connected is null||connected.FixedHeatingOwner!=solarBufferOwner||
                   connected.WaterOwner!=solarBufferOwner||connected.TankId is not null||collectorLoop is null)
                    throw new InvalidOperationException("Solar buffer service owner changed before generation.");
                var months=Enumerable.Range(0,12).Select(i=>new H5056RenewableSpecialRoutes.CollectorServiceMonth(
                    i+1,collectorLoop[i].RuntimeHours,collectorLoop[i].GrossKwh,collectorLoop[i].PipeLossKwh,
                    recoverableSolar[i],solarAvailable[i],requiredH[i]+solarHeating[i],requiredTw[i]+solarDhw[i],
                    solarHeating[i],solarDhw[i],Math.Max(0,solarAvailable[i]-solarNet[i]))).ToArray();
                if(months.Any(m=>Math.Abs(m.ResidualKwh)>1e-8||m.HeatingKwh>m.HeatingNeedKwh+1e-8||
                    m.WaterKwh>m.WaterNeedKwh+1e-8||m.RecoverablePipeKwh>m.PipeLossKwh+1e-8))
                    throw new InvalidOperationException("Solar buffer service allocation failed conservation.");
                connected=connected with {SolarServiceMonths=months};
            }
            if(solarBackup&&connected is not null)
                connected=connected with {SolarBoilerMonths=exactGeneration.Diagnostics.Months};
            exactGeneration.HeatingGenerationLosses.ToArray().CopyTo(genH, 0);
            exactGeneration.DhwGenerationLosses.ToArray().CopyTo(genTw, 0);
        }

        if (actualDhwRating is not null && exactGeneration is null)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-011: no compatible boiler generation route.");
        H5056HeatPumpGenerationCalculation? heatPumpGeneration = null;
        if (en48Source is null && exactGeneration is null)
        {
            // §9.3 uses the Table 16 storage mean for the DHW sink. Resolve it from
            // the actual installed storage row, not the originating service preset.
            // Preserve explicit project temperature overrides as separate, source-open inputs.
            var heatPumpDefaults = H5056GeneratorTemperatureAuthority.ResolveHeatPumpDefaults(
                defaults, distribution.ResolvedInput, dhwDiagnostics,
                definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator,
                definition.Overrides?.DhwMeanTemperatureCelsius is not null);
            if (genericGenerator is not null && genericGenerator.GeneratorKind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.GasHeatPump)
            {
                var genericHpPower = ResolveAutomaticNominalPower(
                    generationRequiredH, heatingGeneratorWaterInlet, heatingDays, usageDays, dailyHeatingHours,
                    definition.Overrides?.NominalHeatingPowerKilowatts ?? genericGenerator.NominalPowerKilowatts,
                    safetyFactor: genericGenerator.GeneratorKind == H5056GeneratorKind.HeatPump ? 2.0 : 1.25);
                if(referenceCapacity is not null)
                {
                    if(connected is null||connected.UnitWeight!=1||genericHpPower!=referenceCapacity.NominalKw||
                       heatPumpTemperatureFrequency is null)
                        throw new InvalidOperationException("Capacity-sized HP lost its connected design or climate.");
                    heatPumpGeneration=H5056HeatPumpGenerationCalculator.CalculateSizedReference(referenceCapacity,
                        heatPumpDefaults,climate,heatPumpTemperatureFrequency,generationRequiredH,heatingGeneratorWaterInlet,
                        distribution.Diagnostics,heatingDays,dailyHeatingHours,profile.HeatingSetpointCelsius,
                        // The indirect cylinder owns the water Table 44 row in both building categories.
                        dhwDiagnostics?.StorageVolumePerSystemLitres ?? throw new InvalidOperationException("Missing reference cylinder."));
                }
                else if(definition.PhysicalHeatPumpServices is not null)
                {
                    var inlet=new H5056PhysicalHeatPumpPlant.ZoneInlet(definition.ZoneId,climate.Basis,
                        new MonthlyValues<EnergyKWh>(generationRequiredH),new MonthlyValues<EnergyKWh>(requiredTw),
                        heatingDays,dailyHeatingHours,profile.HeatingSetpointCelsius,exact.EmitterType,
                        pre.ReferenceFloorAreaSquareMetres,definition.SourceId);
                    var plant=H5056PhysicalHeatPumpPlant.BindLocal(definition,inlet,genericHpPower,
                        heatingStorage?.VolumeLitres??0,dhwDiagnostics?.StorageVolumePerSystemLitres??0);
                    heatPumpGeneration=H5056HeatPumpGenerationCalculator.CalculatePhysicalPlant(plant,genericGenerator,
                        heatPumpDefaults,climate,distribution.Diagnostics,heatPumpTemperatureFrequency,executionContext.GeneratorSinkPolicy);
                }
                else heatPumpGeneration = H5056HeatPumpGenerationCalculator.TryCalculateGeneric(
                    genericGenerator, heatPumpDefaults, climate, generationRequiredH, heatingGeneratorWaterInlet,
                    distribution.Diagnostics, heatPumpTemperatureFrequency, heatingDays, dailyHeatingHours,
                    profile.HeatingSetpointCelsius, genericHpPower,
                    exact.EmitterType, heatingStorage?.VolumeLitres ?? 0.0,
                    definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator, executionContext.DiagnosticAirWaterReferenceHeatPump || executionContext.DiagnosticJointTimebase, executionContext.DiagnosticAirWaterCrossClassTimebase || executionContext.DiagnosticJointTimebase,executionContext.GeneratorSinkPolicy, executionContext.ValidationOnlyContext && executionContext.DiagnosticMaximumReferenceEquipment && executionContext.DiagnosticAirWaterReferenceHeatPump && executionContext.DiagnosticAirWaterCrossClassTimebase && exactDhwRow?.SingleFamilyHouse == true ? executionContext.ReferenceComparisonClasses : null, dhwDiagnostics?.StorageVolumePerSystemLitres ?? 0,definition.PhysicalHeatPumpServices,pre.ReferenceFloorAreaSquareMetres);
            }
            else if (genericGenerator is null)
            {
                heatPumpGeneration = H5056HeatPumpGenerationCalculator.TryCalculate(
                    definition.Preset, heatPumpDefaults, climate, generationRequiredH, heatingGeneratorWaterInlet,
                    distribution.Diagnostics, heatPumpTemperatureFrequency,
                    heatingDays, usageDays, dailyHeatingHours,
                    profile.HeatingSetpointCelsius, pre.ReferenceFloorAreaSquareMetres,
                    profile.DailyDhwHeatDemandWhPerSquareMetre,
                    dhwDiagnostics?.MeanPipeTemperatureCelsius.ToArray()
                        ?? Enumerable.Repeat(defaults.DhwMeanTemperatureCelsius, 12).ToArray(),
                    annexDDwellingUnitCount is > 0.0
                        ? definition.Overrides?.NominalHeatingPowerKilowatts / annexDDwellingUnitCount.Value
                        : definition.Overrides?.NominalHeatingPowerKilowatts,
                    executionContext, exact.EmitterType, heatingStorage?.VolumeLitres,definition,Plant);
            }
        }
        // Physical service execution, not a validation-context exception.
        // The separate owner is resolved before any carrier posting; unsupported
        // technologies and ambiguous fuel authority retain the existing HOLD.
        if(independentDhwCarrier.HasValue && heatPumpGeneration is not null)
            throw new InvalidOperationException("EAW-H5056-DHW-SPLIT-002: independent direct or local heating source conflicts with a heat-pump operator.");
        if (independentDhwCarrier.HasValue &&
            ((independentDhwCarrier==H5056EnergyCarrier.Electricity && exactGeneration is not null) ||
             (independentDhwCarrier!=H5056EnergyCarrier.Electricity &&
              (exactGeneration is null || exactGenerationRow?.Route!=H5056HeatingGenerationRoute.RoomHeaterOrStove))))
            throw new InvalidOperationException("EAW-H5056-DHW-SPLIT-002: physical heating and water operators disagree.");
        if (en48Source is null && definition.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.IndependentDirectElectric &&
            !independentDhwCarrier.HasValue && !separateBoilerDispatch &&
            genericGenerator?.GeneratorKind != H5056GeneratorKind.HeatPump &&
            definition.Preset != H5056HeatingDhwPreset.EfhGroundwaterHeatPump &&
            // B12C: the catalog direct-electric branch independently evaluates Eq.95 and Eq.54.
            // Admit only the explicitly separate direct-electric diagnostic; other split routes remain blocked.
            !(genericGenerator is null && metadata.GeneratorKind == H5056GeneratorKind.DirectElectric &&
              (definition.Preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion) &&
              exactGenerationRow is null && exactDhwRow is { DistributionAndRiserApplicable:false, HasCirculation:false,
                  StorageType:H5056DhwStorageType.DirectElectricPost1994, SourceTranscribed:false, ProjectDeclaredAndValidated:false } &&
              (referenceCompatiblePeriod || definition.DhwTopology.SourceId is "B12C branch-only counterfactual; no admission" or "B12D branch-only counterfactual; no admission")) &&
            // REF12H7: the existing Eq.94 room/stove operator already owns independent
            // electric DHW. Permit an explicit separate owner for its exact local topology
            // in the compatible production lane; keep historical diagnostic scope unchanged.
            !(genericGenerator is null && definition.Preset is (H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler) &&
              exactGenerationRow is {Route:H5056HeatingGenerationRoute.RoomHeaterOrStove} && exactDhwRow is {DistributionAndRiserApplicable:false, HasCirculation:false, StorageType:H5056DhwStorageType.DirectElectricPre1989,SourceTranscribed:false,ProjectDeclaredAndValidated:false} &&
              (referenceCompatiblePeriod || (definition.Preset == H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler && definition.DhwTopology.SourceId == "B12D branch-only counterfactual; no admission"))))
            throw new InvalidOperationException("EAW-H5056-DHW-SPLIT-001: independent direct-electric DHW is not yet dispatchable for this heating generator. No legacy combined-generator fallback is permitted.");
        if(definition.PhysicalHeatPumpServices is not null && heatPumpGeneration is null) throw new InvalidOperationException("REF7K: physical HP operator did not execute.");
        if (heatPumpGeneration is not null)
        {
            heatPumpGeneration.GenerationLossHeating.ToArray().CopyTo(genH, 0);
            heatPumpGeneration.GenerationLossDhw.ToArray().CopyTo(genTw, 0);
            heatPumpGeneration.EnvironmentalYieldHeating.ToArray().CopyTo(envH, 0);
            heatPumpGeneration.EnvironmentalYieldDhw.ToArray().CopyTo(envTw, 0);
            heatPumpGeneration.FinalEnergyElectricityHeating.ToArray().CopyTo(finalElectricityH, 0);
            heatPumpGeneration.FinalEnergyElectricityDhw.ToArray().CopyTo(finalElectricityTw, 0);
            heatPumpGeneration.FinalEnergyGaseousHeating.ToArray().CopyTo(finalGaseousH, 0);
            heatPumpGeneration.FinalEnergyGaseousDhw.ToArray().CopyTo(finalGaseousTw, 0);
            heatPumpGeneration.FinalEnergySolidBiogenicHeating.ToArray().CopyTo(finalSolidBiogenicH, 0);
            heatPumpGeneration.FinalEnergySolidBiogenicDhw.ToArray().CopyTo(finalSolidBiogenicTw, 0);
        }

        if(separateWaterDispatch && ((separateHpDispatch&&heatPumpGeneration is null)||
            (separateBoilerDispatch&&exactGenerationRow?.Route!=H5056HeatingGenerationRoute.SeparateBoiler)||
            Enumerable.Range(0,12).Any(m=>genTw[m]!=0||envTw[m]!=0||finalElectricityTw[m]!=0||
                finalGaseousTw[m]!=0||finalLiquidTw[m]!=0||finalSolidBiogenicTw[m]!=0||finalHydrogenTw[m]!=0)))
            throw new InvalidOperationException("EAW-H5056-DHW-OWNER-001: heating generator posted energy for an independent water generator.");

        if ((executionContext.DiagnosticCombinedSecondaryExchangerRuntime||sharedSecondaryOwner is not null) &&
            (genericGenerator is not null || exactDhwRow?.StorageType != H5056DhwStorageType.None ||
             auxiliaryRow is null || auxiliaryRow.HasHeatingStorageChargingPump || auxiliaryPreGeneration is null))
            throw new InvalidOperationException("EAW-H5056-B7D: storage-free catalog-owned secondary-exchanger topology required.");

        H5056AuxiliaryEnergyCalculation? exactAuxiliary = null;
        if (auxiliaryRow is not null && auxiliaryPreGeneration is not null)
        {
            if (transmissionConductanceHeatingWattsPerKelvin is null || ventilationConductanceHeating is null)
                throw new InvalidOperationException(
                    "EAW-H5056-HE-001: source-transcribed section-13 auxiliary energy requires the typed LT/LV conductance contract.");

            // The loss calculation owns the resolved distribution row. Reuse that exact
            // equipment state for Table 56; resolving the preset again discards authored
            // circuit temperatures and emitter class. No runtime policy is changed here.
            var auxiliaryDistributionRow = distribution.ResolvedInput;
            if (auxiliaryDistributionRow is null)
            {
                // Preserve the historical fallback for non-typed/non-hydronic routes.
                // Their equipment applicability requires a separate qualification.
                H5056ResolvedHeatingEquipment.TryDistribution(definition, out auxiliaryDistributionRow);
                if (executionContext.DiagnosticMaximumReferenceEquipment && auxiliaryDistributionRow is not null)
                    auxiliaryDistributionRow = definition.HeatingDistributionAuthoring!.Apply(auxiliaryDistributionRow);
            }
            if (executionContext.DiagnosticMaximumReferenceEquipment && auxiliaryDistributionRow is not null)
                auxiliaryDistributionRow = auxiliaryDistributionRow with { EmitterType = exact.EmitterType };
            exactAuxiliary = H5056AuxiliaryEnergyCalculator.CalculatePostGeneration(
                auxiliaryRow, auxiliaryPreGeneration, metadata, exactGenerationRow, auxiliaryDistributionRow,
                pre, building, profile, climate, heatingDays, usageDays, heatingFractions.ToArray(), utilizationFactors,
                requiredH, requiredTw, pre.BuildingDhwRecovery.ToArray(), defaults,
                transmissionConductanceHeatingWattsPerKelvin.Value, ventilationConductanceHeating[0],
                executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership && H5056ActualReferenceMethod.IsPhysicalBoiler(definition) ? null :
                annexDDwellingUnitCount is > 0.0
                    ? definition.Overrides?.NominalHeatingPowerKilowatts / annexDDwellingUnitCount.Value
                    : definition.Overrides?.NominalHeatingPowerKilowatts,
                executionContext.DiagnosticCombinedSecondaryExchangerRuntime||sharedSecondaryOwner is not null,
                executionContext.DiagnosticSharedSecondaryExchangerPump||sharedSecondaryOwner is not null,
                executionContext.DiagnosticOfficeMaximumExchangerRating||
                    sharedSecondaryOwner is not null&&metadata.Preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35,
                executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership,
                executionContext.DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime,
                combinedReference,
                genericGenerator is null && definition.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump
                    ? heatPumpGeneration?.GroundwaterHeatingOnlyAuxiliaryBasis : null, executionContext.DiagnosticAirWaterReferenceHeatPump || executionContext.DiagnosticAirSourceOwnership, executionContext.DiagnosticAirWaterCrossClassTimebase, executionContext.DiagnosticBivalentJointTimebase, executionContext.DiagnosticBivalentJointTimebase && executionContext.GeneratorSinkPolicy != H5056GeneratorSinkPolicy.LegacyMonthlyCircuit, executionContext.DiagnosticTertiarySharedHydronicRuntime, executionContext.DiagnosticSolarSharedBoilerAuxiliary,comparisonCollector,executionContext.SolarFanOperatingDays, referenceCapacity is not null && heatPumpGeneration?.ReferenceHeatPumpCrossClassCells is {} referenceCells
                    ? Enumerable.Range(1,12).Select(m=>referenceCells.Where(x=>x.Month==m).Sum(x=>x.HeatingHours)).ToArray()
                    : executionContext.ValidationOnlyContext && executionContext.DiagnosticMaximumReferenceEquipment && executionContext.DiagnosticAirWaterReferenceHeatPump && executionContext.DiagnosticAirWaterCrossClassTimebase && exactDhwRow?.SingleFamilyHouse == true && executionContext.ReferenceComparisonClasses is not null && heatPumpGeneration?.ReferenceHeatPumpIntervals is { } intervals ? Enumerable.Range(1,12).Select(m=>intervals.Where(x=>x.Month==m).Sum(x=>x.HeatingRuntime)).ToArray() : null,
                executionContext.DiagnosticCombinedBoilerAuxiliaryOwnership && H5056ActualReferenceMethod.IsPhysicalStoredBoiler(definition) && H5056ActualReferenceMethod.HasOwnedHeatingBuffer(definition), annexCPlant, actualHeatingRating,boilerDuty,referenceCapacity,solarBufferOwner,localOperation?.Groundwater,Plant?.LocalFanEnergy);
            if (heatPumpGeneration?.HourlyDiagnosticMonths is { } wMonths)
                exactAuxiliary=HourlyDiagnostic.ReconcileAuxiliary(exactAuxiliary,wMonths,pre.ReferenceFloorAreaSquareMetres,executionContext.LocalHeatPumpEquipment is not null);
            if(definition.PhysicalHeatPumpServices is {SourceAuxiliary:not null} physicalSource)
                exactAuxiliary=H5056AuxiliaryEnergyCalculator.ApplyPhysicalSourceDrive(exactAuxiliary,physicalSource,heatPumpGeneration?.ReferenceHeatPumpCrossClassCells ?? throw new InvalidOperationException("REF7L: no source runtime receipt"));
            if(definition.PhysicalHeatPumpServices?.EffectiveBackup is {} backup)
                exactAuxiliary=H5056AuxiliaryEnergyCalculator.ApplyPhysicalBackupDrive(exactAuxiliary,backup,heatPumpGeneration?.PhysicalBackupMonths ?? throw new InvalidOperationException("REF7O missing backup receipt"));
            if(definition.PhysicalHeatPumpServices?.SecondaryBoiler is {SharedBufferId:not null} shared)
                exactAuxiliary=H5056AuxiliaryEnergyCalculator.ApplySharedPhysicalBuffer(exactAuxiliary,shared,requiredH,pre.ReferenceFloorAreaSquareMetres,heatingDays);
            exactAuxiliary.AggregateHeatingAuxiliary.ToArray().CopyTo(auxH, 0);
            exactAuxiliary.AggregateDhwAuxiliary.ToArray().CopyTo(auxTw, 0);
        }
        if(actualHeatingRating is not null && exactAuxiliary is null)
            throw new InvalidOperationException("EAW-H5056-RH-RATING-005: actual heating rating has no compatible auxiliary route.");
        if(definition.PhysicalHeatPumpServices is {SourceAuxiliary:not null} && exactAuxiliary is null)
            throw new InvalidOperationException("REF7L: physical source auxiliary ledger not materialized.");
        if(en48Source is not null)
        {
            // This is a direct-room source. A source behind emission, distribution,
            // hydronic storage or RLT supply losses needs a separately proven path.
            // Those kWh must not be silently equated to delivered room heat.
            if(Enumerable.Range(0,12).Any(m=>
                Math.Abs(hEmit[m])>1e-8 || Math.Abs(hDist[m])>1e-8 ||
                Math.Abs(hStore[m])>1e-8 || Math.Abs(airHeating.TotalLoss[m])>1e-8 ||
                Math.Abs(airHeating.DirectSupply[m])>1e-8))
                throw new InvalidOperationException("EN48-6F4R2-DIRECT_ROOM_BOUNDARY_HOLD");
            // The old §13 auxiliary may contain an obsolete generator component.
            // Replace that component, never sum a second generator fan/pump.
            var oldGeneration=exactAuxiliary?.Diagnostics.HeatingGenerationAuxiliary;
            var newAux=en48Source.IndependentGeneratorAuxiliary;
            for(var m=0;m<12;m++)
            {
                var old=oldGeneration?[m] ?? 0;
                if(auxH[m]+1e-8<old)
                    throw new InvalidOperationException("EN48-6F4R2-GENERATOR_AUXILIARY_OWNER");
                auxH[m]=Math.Max(0,auxH[m]-old)+newAux[m];
            }
            if(exactAuxiliary is not null)
            {
                var diagnostic=exactAuxiliary.Diagnostics;
                var months=diagnostic.Months.Select((x,i)=>x with {
                    HeatingBoilerAuxiliaryKilowattHours=0,
                    HeatingOilPreheatingAuxiliaryKilowattHours=0,
                    HeatingBiomassFeedAuxiliaryKilowattHours=0,
                    HeatingTotalAuxiliaryKilowattHours=auxH[i],
                    TotalSection13AuxiliaryKilowattHours=diagnostic.TotalSection13Auxiliary[i] -
                        diagnostic.HeatingGenerationAuxiliary[i] + newAux[i]
                }).ToArray();
                diagnostic=diagnostic with {
                    Source=diagnostic.Source+"; native EN15316-4-8 generator auxiliary owner",
                    HeatingGenerationAuxiliary=newAux,
                    HeatingTotalAuxiliary=new MonthlyValues<EnergyKWh>(auxH),
                    TotalSection13Auxiliary=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>
                        diagnostic.TotalSection13Auxiliary[i]-diagnostic.HeatingGenerationAuxiliary[i]+newAux[i])),
                    Months=months
                };
                exactAuxiliary=exactAuxiliary with {AggregateHeatingAuxiliary=new MonthlyValues<EnergyKWh>(auxH),Diagnostics=diagnostic};
            }
        }

        if (renewablePosting is not null)
            H5056SolarStorageLossReconciliation.RequireIndependentAuxiliary(
                solarLossResolution,solarStorageOwnership,
                exactAuxiliary?.Diagnostics.HeatingStorageAuxiliary.ToArray() ?? new double[12],
                auxiliaryPreGeneration?.DhwStorageAuxiliary.ToArray() ?? new double[12]);

        for (var i = 0; i < 12; i++)
        {
            if(en48Source is not null)
            {
                // The heat is physically generated by EN48 and is not generated again.
                // The signed difference is explicit source energy, not a made-up loss factor.
                if(Math.Abs(generationRequiredH[i]-en48Source.DirectRoomHeat[i])>
                    1e-7*Math.Max(1,Math.Max(generationRequiredH[i],en48Source.DirectRoomHeat[i])))
                    throw new InvalidOperationException("EN48-6F4R2-HEAT_DELIVERY_BOUNDARY");
                genH[i]=en48Source.FuelInput[i]-en48Source.DirectRoomHeat[i];
                genTw[i]=0;
            }
            else if (exactGeneration is null && heatPumpGeneration is null)
            {
                var branch = independentDhwCarrier==H5056EnergyCarrier.Electricity
                    ? new H5056GenerationBranch(
                        H5056NormativeEquationKernel.Eq95DirectElectricGenerationLoss(generationRequiredH[i]),
                        H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(heatingGeneratorWaterInlet[i]),
                        0,0,0,0,0)
                    : genericGenerator?.GeneratorKind == H5056GeneratorKind.DirectElectric
                        ? H5056GenerationBranch.Zero
                        : CalculateGeneration(metadata, defaults, generationRequiredH[i], requiredTw[i], climate.MonthlyOutdoorTemperatureCelsius[i]);
                genH[i] = branch.GenerationLossHeating;
                genTw[i] = branch.GenerationLossDhw;
                envH[i] = branch.EnvironmentalYieldHeating;
                envTw[i] = branch.EnvironmentalYieldDhw;
                chpEl[i] = branch.ChpElectricalYield;
                if (exactAuxiliary is null)
                {
                    auxH[i] = Math.Max(0.0, requiredH[i] * defaults.AuxiliaryFractionHeating + branch.AuxiliaryHeating);
                    auxTw[i] = Math.Max(0.0, requiredTw[i] * defaults.AuxiliaryFractionDhw + branch.AuxiliaryDhw);
                }
            }
            else if (en48Source is null && exactAuxiliary is null)
            {
                auxH[i] = Math.Max(0.0, requiredH[i] * defaults.AuxiliaryFractionHeating);
                auxTw[i] = Math.Max(0.0, requiredTw[i] * defaults.AuxiliaryFractionDhw);
            }

            if(independentDhwCarrier.HasValue||separateWaterDispatch)
            {
                var water=separateWaterDispatch?connected!.Conversion!.Months[i]:ConvertWater(i);
                if(!double.IsFinite(water.Inlet)||!double.IsFinite(water.GenerationLoss)||!double.IsFinite(water.Electricity)||
                   Math.Abs(requiredTw[i]-water.Inlet)>1e-8*Math.Max(1,Math.Abs(water.Inlet)))
                    throw new InvalidOperationException("EAW-H5056-DHW-SPLIT-003: water heater inlet differs from common Eq.38.");
                if(separateWaterDispatch)
                {
                    // Exactly one water conversion, owned by the connected
                    // resistance generator, never by the heating machine.
                    genTw[i]=water.GenerationLoss;
                    finalElectricityTw[i]=water.Electricity;
                }
                else if(!double.IsFinite(genTw[i])||
                    Math.Abs(genTw[i]-water.GenerationLoss)>1e-8*Math.Max(1,Math.Abs(water.GenerationLoss)))
                    throw new InvalidOperationException("EAW-H5056-DHW-SPLIT-003: water heater loss differs from common Eq.54.");
            }

            if (circuit is not null)
            {
                var horizontal=climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre;
                auxTw[i]+=H5056NormativeEquationKernel.Eq257SolarAuxiliaryEnergy(3,usageDays[i],circuit.PumpWatts,
                    1000,7,4500,horizontal[i],horizontal.AnnualSum);
            }
            if (renewablePosting is not null)
            {
                // H5056 §13 already counts the simplified collector pump for solar presets.
                // Replace only that exact source-owned auxiliary (not the rest of §13),
                // then credit the measured/EN43 collector auxiliary exactly once.
                var nationalCollectorAux = exactAuxiliary?.Diagnostics.SolarAuxiliary[i] ?? 0.0;
                if (auxH[i]+1e-9 < nationalCollectorAux)
                    throw new InvalidOperationException("EN43-6C4-AUX-OVERLAP: old solar auxiliary is not identifiable in the H5056 auxiliary ledger");
                auxH[i] = Math.Max(0.0,auxH[i]-nationalCollectorAux)
                    + renewablePosting.HeatingAuxiliaryKWh[i];
                auxTw[i] += renewablePosting.DhwAuxiliaryKWh[i];
            }
            if (executionContext.DiagnosticSolarAuxiliaryServiceSplit || executionContext.SolarFanOperatingDays is not null||solarBufferOwner is not null)
            {
                // H5050-1 §9.3 Eq.(138)/(139): reclassify only the single, already
                // calculated Eq.(257) solar auxiliary. Never add a second posting.
                if ((solarBufferOwner is null&&definition.Preset != H5056HeatingDhwPreset.EfhSolarThermalWoodChip) || exactAuxiliary is null || renewablePosting is not null)
                    throw new InvalidOperationException("B12H: invalid solar auxiliary owner");
                var solar = exactAuxiliary.Diagnostics.SolarAuxiliary[i];
                var split = IVANCALC.Eaw.Normative.At2025.H5050_1.H5050SolarAuxiliaryServiceAllocation.Resolve(solar, solarHeating[i], solarDhw[i]);
                if (auxH[i] + 1e-9 < solar)
                    throw new InvalidOperationException("B12H: solar auxiliary not contained in heating ledger");
                var before=auxH[i]+auxTw[i];
                auxH[i] -= split.DhwKilowattHours;
                auxTw[i] += split.DhwKilowattHours;
                if(solarBufferOwner is not null)
                {
                    if(Math.Abs(auxH[i]+auxTw[i]-before)>1e-8||split.DhwKilowattHours<0||
                       split.DhwKilowattHours>solar+1e-8)
                        throw new InvalidOperationException("Solar auxiliary settlement is not conservative.");
                    collectorAuxiliary.Add(new(i+1,solar,solar-split.DhwKilowattHours,split.DhwKilowattHours));
                }
            }
            if(localOperation?.InfraredFactor is double localFactor)
            {
                if(!separateWaterDispatch || independentDhwCarrier!=H5056EnergyCarrier.Electricity ||
                   hEmit[i]!=0 || hDist[i]!=0 || hStore[i]!=0 || airHeating.TotalLoss[i]!=0 || solarHeating[i]!=0 || envH[i]!=0)
                    throw new InvalidOperationException("Infrared correction requires direct room heating and a separate electric cylinder.");
                genH[i]=H5056NormativeEquationKernel.Eq96InfraredGenerationLoss(generationRequiredH[i],localFactor);
            }
            if (executionContext.DiagnosticInfraredCorrectionFactor is double infraredFactor)
            {
                if (!(definition.Preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion) || genericGenerator is not null ||
                    exactGenerationRow is not null || (definition.DhwTopology?.SourceId is not ("B12C branch-only counterfactual; no admission" or "B12D branch-only counterfactual; no admission") && !(referenceCompatiblePeriod && definition.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.IndependentDirectElectric)) ||
                    exactDhwRow is not { DistributionAndRiserApplicable:false, HasCirculation:false, SourceTranscribed:false, ProjectDeclaredAndValidated:false } ||
                    hEmit[i] != 0 || hDist[i] != 0 || hStore[i] != 0 || airHeating.TotalLoss[i] != 0 || solarHeating[i] != 0 || envH[i] != 0)
                    throw new InvalidOperationException("EAW-H5056-B12C: isolated direct electric Eq.96 boundary required.");
                // Signed correction, not a physical negative heat loss. Preserve Eq.15 and the carrier total.
                genH[i] = H5056NormativeEquationKernel.Eq96InfraredGenerationLoss(generationRequiredH[i],infraredFactor);
            }
            var qHSystemLosses = hEmit[i] + hDist[i] + hStore[i] + genH[i];
            var qTwSystemLosses = twEmit[i] + twDist[i] + twStore[i] + genTw[i];
            // REF5L isolated counterfactual: use calendar ratio of the resolved heating days
            // in the thermal balance only, not a reference-derived numerical coefficient.
            var fH = referenceCalendarApplied
                ? Math.Clamp(heatingDays[i] / new double[] {31,28,31,30,31,30,31,31,30,31,30,31}[i], 0.0, 1.0)
                : executionContext.ApProcessAirRecoveryCalendarComparison ? (double)heatingDays[i]/heatingPeriod.Months[i].CalendarDays : heatingFractions[i];
            var qhebH = executionContext.BuildingDemandBoundaryMode == H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar
                ? Math.Max(0.0,
                    building.HeatingDemand[i]
                    + qHSystemLosses + airHeating.TotalLoss[i]
                    - solarHeating[i] - envH[i]
                    - utilizationFactors[i] * (recoverableHeating[i] + recoverableDhw[i] + recoverableSolar[i] + airHeating.RecoverableLoss[i]))
                : H5056NormativeEquationKernel.Eq15MonthlyHeatingEnergyDemand(
                    building.HeatTransferHeating[i], qHSystemLosses, airHeating.TotalLoss[i], solarHeating[i], envH[i], utilizationFactors[i],
                    baseBuildingGains[i], recoverableHeating[i], recoverableDhw[i], recoverableSolar[i], airHeating.RecoverableLoss[i], fH);
            var qhebTw = H5056NormativeEquationKernel.Eq16MonthlyDhwHeatingEnergyDemand(
                pre.UsefulDhwHeatDemandKilowattHours[i], qTwSystemLosses, solarDhw[i], envTw[i],
                exactAuxiliary?.Diagnostics.DhwDistributionAuxiliary[i] ?? 0.0,
                exactAuxiliary?.Diagnostics.DhwHeatExchangerAuxiliary[i] ?? 0.0);
            if(cogeneration is not null)
            {
                // Replace delivered heat with its gross gas input once. Keep electrical
                // output separate from both thermal losses and automatic own-use credits.
                var m=cogeneration[i];
                var supplied=m.HeatingKilowattHours+m.DhwKilowattHours;
                if(supplied>0)
                {
                    var share=m.HeatingKilowattHours/supplied;
                    qhebH+=share*m.FuelHhvKilowattHours-m.HeatingKilowattHours;
                    qhebTw+=(1-share)*m.FuelHhvKilowattHours-m.DhwKilowattHours;
                    auxH[i]+=share*m.AuxiliaryKilowattHours;
                    auxTw[i]+=(1-share)*m.AuxiliaryKilowattHours;
                }
            }
            if(en48Source is not null && Math.Abs(qhebH-en48Source.FuelInput[i])>
                1e-7*Math.Max(1,Math.Max(Math.Abs(qhebH),en48Source.FuelInput[i])))
                throw new InvalidOperationException("EN48-6F4R2-H5056_EQ15_PHYSICAL_CONFLICT");
            qhebHeating[i] = qhebH;
            qhebDhw[i] = qhebTw;
            qheb[i] = H5056NormativeEquationKernel.Eq14MonthlyHeatingEnergyDemand(qhebH, qhebTw, auxH[i] + auxTw[i]);
        }

        // Carrier materialization for an independent production-generator override.  Eq.(14)
        // adds auxiliaries separately, therefore qHEB,H / qHEB,TW are the generator-carrier rows.
        if(en48Source is not null)
        {
            switch(en48Source.Fuel)
            {
                case H5056EnergyCarrier.NaturalGas: en48Source.FuelInput.ToArray().CopyTo(finalGaseousH,0); break;
                case H5056EnergyCarrier.HeatingOil: en48Source.FuelInput.ToArray().CopyTo(finalLiquidH,0); break;
                case H5056EnergyCarrier.Biomass:
                case H5056EnergyCarrier.LogWood:
                case H5056EnergyCarrier.WoodChips: en48Source.FuelInput.ToArray().CopyTo(finalSolidBiogenicH,0); break;
                default: throw new InvalidOperationException("EN48-6F4R2-UNSUPPORTED_FUEL");
            }
        }
        else if (independentDhwCarrier is {} heatingCarrier)
        {
            // Eq.14 adds auxiliaries separately. Each generator owns exactly
            // its own Eq.15/16 service; never post DHW to the heating fuel.
            CopyGenericCarrier(heatingCarrier,qhebHeating,new double[12],
                finalElectricityH,finalElectricityTw,finalGaseousH,finalGaseousTw,
                finalLiquidH,finalLiquidTw,finalSolidBiogenicH,finalSolidBiogenicTw,
                heatingOnly:separateWaterDispatch);
            if(!separateWaterDispatch)qhebDhw.CopyTo(finalElectricityTw,0);
        }
        else if(separateBoilerDispatch)
        {
            CopyGenericCarrier(genericGenerator!.Fuel,qhebHeating,new double[12],
                finalElectricityH,finalElectricityTw,finalGaseousH,finalGaseousTw,
                finalLiquidH,finalLiquidTw,finalSolidBiogenicH,finalSolidBiogenicTw,
                heatingOnly:true);
        }
        else if (genericGenerator is not null && exactGeneration is not null)
        {
            CopyGenericCarrier(genericGenerator.Fuel, qhebHeating, qhebDhw,
                finalElectricityH, finalElectricityTw,
                finalGaseousH, finalGaseousTw,
                finalLiquidH, finalLiquidTw,
                finalSolidBiogenicH, finalSolidBiogenicTw);
        }
        else if (genericGenerator?.GeneratorKind == H5056GeneratorKind.DirectElectric)
        {
            qhebHeating.CopyTo(finalElectricityH, 0);
            qhebDhw.CopyTo(finalElectricityTw, 0);
        }
        // Source-exact carrier materialization for the special direct-generator routes. Eq. (14)
        // adds auxiliary electricity after the separate heating/DHW final-energy components, so the
        // explicit generator carrier rows are exactly qHEB,H and qHEB,TW here.
        else if (H5056ActualReferenceMethod.IsSolarWoodchip(definition))
        {
            qhebHeating.CopyTo(finalSolidBiogenicH, 0);
            qhebDhw.CopyTo(finalSolidBiogenicTw, 0);
        }
        else if (definition.Preset is H5056HeatingDhwPreset.EfhPvDirectElectric
                 or H5056HeatingDhwPreset.EfhPvDirectElectricBattery
                 or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate
                 or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion)
        {
            qhebHeating.CopyTo(finalElectricityH, 0);
            qhebDhw.CopyTo(finalElectricityTw, 0);
        }

        if(separateWaterDispatch)
        {
            if(Enumerable.Range(0,12).Any(m=>!double.IsFinite(qhebDhw[m])||
                Math.Abs(qhebDhw[m]-finalElectricityTw[m])>1e-8*Math.Max(1,Math.Abs(qhebDhw[m]))||
                finalGaseousTw[m]!=0||finalLiquidTw[m]!=0||finalSolidBiogenicTw[m]!=0||finalHydrogenTw[m]!=0))
                throw new InvalidOperationException("EAW-H5056-DHW-OWNER-002: independent water conversion and final carrier balance differ.");
            connected=connected! with {IndependentWaterElectricity=new MonthlyValues<EnergyKWh>(finalElectricityTw)};
        }

        H5056PhotovoltaicSourceSemantics.PartitionResolution? pvPartitionResolution = null;
        H5056PhotovoltaicAllocationLedger? pvAllocation = null;
        MonthlyValues<EnergyKWh> pvGross = MonthlyValues<EnergyKWh>.Zero;
        if (metadata.Features.HasFlag(H5056SystemFeature.Photovoltaics))
        {
            pvPartitionResolution = H5056PhotovoltaicSourceSemantics.ResolvePartition(definition, defaults);
            pvAllocation = H5056PhotovoltaicSourceSemantics.CreateH5056BoundaryLedger(climate, definition, pvPartitionResolution);
            pvGross = new MonthlyValues<EnergyKWh>(Enumerable.Range(0, 12).Select(i =>
                pvAllocation.GrossSolargebot[i] + pvAllocation.GrossCompensation[i] + pvAllocation.GrossOptimization[i]));
        }
        // Eq.(205)-(222) requires HEB plus household/operational electricity and is therefore
        // materialized only at the H 5050 boundary.  A null value is used here deliberately: zero
        // would falsely claim that the admissible PV yield had been calculated as zero (AUD-H5056-037).
        MonthlyValues<EnergyKWh>? pvUsable = metadata.Features.HasFlag(H5056SystemFeature.Photovoltaics) ? null : MonthlyValues<EnergyKWh>.Zero;

        var renewableProfile = renewablePosting is not null
            ? "EN15316-4-3-STAGE6C4-SETTLED-THERMAL-SOURCE-OWNER" : definition.Preset switch
        {
            H5056HeatingDhwPreset.EfhSolarThermalWoodChip => H5056RenewableSpecialRoutes.SolarInterpretationProfileId,
            H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery
                or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate
                or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion
                => H5056RenewableSpecialRoutes.PvInterpretationProfileId,
            H5056HeatingDhwPreset.EfhHydrogenFuelCell => H5056ChpSourceSemantics.Table58BlockedProfileId,
            _ => string.Empty
        };
        var renewableSourceNote = metadata.Features.HasFlag(H5056SystemFeature.ElectricalStorage)
            ? $"{H5056RenewableSpecialRoutes.BatterySourceGapProfileId}: OIB RL6:2025 4.9.4 uses storage presence for legal credit; physical capacity/efficiency/dispatch remain unresolved."
            : defaults.SourceNote;
        var ledger = new H5056MonthlySystemLedger(
            twEmit, twDist, twStore, new MonthlyValues<EnergyKWh>(genTw),
            hEmit, hDist, hStore, new MonthlyValues<EnergyKWh>(genH),
            new MonthlyValues<EnergyKWh>(envH), new MonthlyValues<EnergyKWh>(envTw),
            new MonthlyValues<EnergyKWh>(finalElectricityH), new MonthlyValues<EnergyKWh>(finalElectricityTw),
            new MonthlyValues<EnergyKWh>(finalGaseousH), new MonthlyValues<EnergyKWh>(finalGaseousTw),
            new MonthlyValues<EnergyKWh>(finalSolidBiogenicH), new MonthlyValues<EnergyKWh>(finalSolidBiogenicTw),
            new MonthlyValues<EnergyKWh>(solarHeating), new MonthlyValues<EnergyKWh>(solarDhw),
            new MonthlyValues<EnergyKWh>(auxH), new MonthlyValues<EnergyKWh>(auxTw),
            pvGross, pvUsable, new MonthlyValues<EnergyKWh>(chpEl), MonthlyValues<EnergyKWh>.Zero)
        {
            HeatLedMonths=cogeneration,
            AirHeatingLosses = airHeating.TotalLoss,
            AirHeatingRecoverableLosses = airHeating.RecoverableLoss,
            AirHeatingDirectSupply = airHeating.DirectSupply,
            AirHeatingIndirectSupply = airHeating.IndirectSupply,
            FrostProtectionFinalEnergyElectricity = airHeating.FrostProtectionElectricity,
            AirHeatingSourceClosed = airHeating.SourceClosed,
            AirHeatingSourceNote = airHeating.Source,
            GenerationFinalEnergyHydrogenHeating = new MonthlyValues<EnergyKWh>(finalHydrogenH),
            GenerationFinalEnergyHydrogenDhw = new MonthlyValues<EnergyKWh>(finalHydrogenTw),
            GenerationFinalEnergyLiquidFossilHeating = new MonthlyValues<EnergyKWh>(finalLiquidH),
            GenerationFinalEnergyLiquidFossilDhw = new MonthlyValues<EnergyKWh>(finalLiquidTw),
            ElectricalStoragePresent = metadata.Features.HasFlag(H5056SystemFeature.ElectricalStorage),
            ElectricalStorageParametersSourceClosed = !metadata.Features.HasFlag(H5056SystemFeature.ElectricalStorage),
            RenewableRouteProfileId = renewableProfile,
            RenewableRouteSourceNote = renewableSourceNote + (renewablePosting is null ? string.Empty : " " + renewablePosting.SourceEvidence) + (pvPartitionResolution is null ? string.Empty : " " + pvPartitionResolution.Note),
            PhotovoltaicAllocation = pvAllocation
        };

        var qhebVector = new MonthlyValues<EnergyKWh>(qheb);
        var hteb = H5056NormativeEquationKernel.Vector(i => H5056NormativeEquationKernel.Eq320MonthlyHeatingTechnologyEnergyDemand(
            qheb[i], building.HeatingDemand[i], pre.UsefulDhwHeatDemandKilowattHours[i], envH[i], envTw[i], solarNet[i]));

        var section17 = new H5056Section17Indicators(
            H5056NormativeEquationKernel.Eq322SpecificAnnualHeatingTechnologyEnergyDemand(Enumerable.Range(0, 12).Select(i => hteb[i]), pre.GrossFloorAreaSquareMetres),
            H5056NormativeEquationKernel.Eq323SpecificAnnualSpaceHeatingTechnologyEnergyDemand(qhebHeating.Sum(), building.HeatingDemand.AnnualSum, pre.GrossFloorAreaSquareMetres),
            H5056NormativeEquationKernel.Eq324SpecificAnnualDhwTechnologyEnergyDemand(qhebDhw.Sum(), pre.UsefulDhwHeatDemandKilowattHours.AnnualSum, pre.GrossFloorAreaSquareMetres),
            "H 5056-1:2025 Eq.(322)-(324); explicit service-separated annual HTEB indicators with conditioned BGF provenance.");

        // REF5M: report the actual thermal-period factors; distribution retains its separate receipt.

        var thermalBalanceFractions = executionContext.ApProcessAirRecoveryCalendarComparison
            ? Enumerable.Range(0,12).Select(i=>(double)heatingDays[i]/heatingPeriod.Months[i].CalendarDays).ToArray()
            : referenceCalendarApplied
            ? Enumerable.Range(0,12).Select(i=>Math.Clamp(heatingDays[i]/new double[]{31,28,31,30,31,30,31,31,30,31,30,31}[i],0,1)).ToArray()
            : heatingFractions.ToArray();
        var finalBalance = new H5056FinalBalanceDiagnostics(
            new MonthlyValues<EnergyKWh>(qhebHeating), new MonthlyValues<EnergyKWh>(qhebDhw),
            thermalBalanceFractions, utilizationFactors,
            new MonthlyValues<EnergyKWh>(baseBuildingGains), new MonthlyValues<EnergyKWh>(recoverableHeating),
            exactAuxiliary?.Diagnostics.DhwDistributionAuxiliary ?? MonthlyValues<EnergyKWh>.Zero,
            exactAuxiliary?.Diagnostics.DhwHeatExchangerAuxiliary ?? MonthlyValues<EnergyKWh>.Zero,
            exactAuxiliary is null
                ? "H 5056-1 Eq.(14)-(16); legacy auxiliary-energy route retained outside the source-transcribed auxiliary catalog."
                : "H 5056-1 Eq.(14)-(16), Eq.(25), Eq.(38), and section 13 Eq.(223)-(258); recoverable solar-pipe losses and prescribed DHW auxiliary recovery credits are explicit.")
        {
            ServiceBalanceMonths = Enumerable.Range(0,12).Select(i => new H5056ServiceBalanceMonth(
                i+1, building.HeatTransferHeating[i], baseBuildingGains[i], pre.BuildingDhwRecovery[i],
                recoverableDhw[i], building.NumericalParameterHeating[i], thermalBalanceFractions[i], heatingDays[i], utilizationFactors[i],
                pre.UsefulDhwHeatDemandKilowattHours[i], requiredH[i], requiredTw[i], airHeating.DirectSupply[i],
                auxiliaryPreGeneration?.DhwDistributionAuxiliary[i] ?? 0, auxiliaryPreGeneration?.DhwHeatExchangerAuxiliary[i] ?? 0,
                generationRequiredH[i]-requiredH[i], executionContext.BuildingDemandBoundaryMode.ToString() + (referenceCalendarApplied ? "; REF5M reference calendar diagnostic" : ""))).ToArray(),
            RecoverableSolarPipeLossesKilowattHours = new MonthlyValues<EnergyKWh>(recoverableSolar),
            AirHeatingLossesKilowattHours = airHeating.TotalLoss,
            RecoverableAirHeatingLossesKilowattHours = airHeating.RecoverableLoss,
            UsefulAirHeatingKilowattHours = airHeating.UsefulAirHeating,
            AirHeatingCorrectionKilowattHours = airHeating.AirHeatingCorrection
        };

        // REF8F10: report the actual local gate predicates, not independent source certification.
        // Missing optional diagnostics preserve the old gate behavior but remain explicitly unobserved.
        var receipts = new List<H5056ComponentSourceReceipt>();
        var sourceRoute = en48Source is not null ? "EN48" : heatPumpGeneration is not null ? "HeatPump" : "Conventional";
        bool conventional = sourceRoute == "Conventional", hp = sourceRoute == "HeatPump", en48 = sourceRoute == "EN48";
        void Receipt(string component, bool? observed, bool required, bool missingAllowed, string detail)
            => receipts.Add(new(component, observed, required, missingAllowed, detail));
        if(connected?.SolarServiceMonths is not null)
        {
            if(collectorAuxiliary.Count!=12||collectorAuxiliary.Any(m=>Math.Abs(m.ResidualKwh)>1e-8))
                throw new InvalidOperationException("Missing or nonconservative solar auxiliary ownership.");
            connected=connected with {SolarAuxiliaryMonths=collectorAuxiliary.AsReadOnly()};
            Receipt("SolarBufferAuxiliary",false,true,false,"Once-only collector auxiliary allocation, common boiler drive and shared buffer cycle; source interpretations open.");
        }
        if(connected?.SolarServiceMonths is not null)
            Receipt("SolarBufferAllocation",false,true,false,"Connected shared boiler and authored heating buffer; REF5W collector loop and Eq169 service allocation convention. Source applicability open.");
        if(connected?.SolarBoilerMonths is not null)
            Receipt("SolarBackupOperation",false,true,false,
                "Solar-buffer backup cold at zero residual service loads with delivered solar heat. Hot readiness retained as counterfactual; control authority open.");
        if(boilerDuty is not null)Receipt("CombinedBoilerOperation",false,true,false,boilerDuty.Source);
        Receipt("CatalogDefaults", defaults.SourceInputsClosed, conventional, false, defaults.SourceNote);
        Receipt("ExactTableRows", exact.ExactTableRowsClosed, conventional, false, exact.SourceNote);
        Receipt("PreBalanceTranscription", metadata.PreBalanceInputTranscribed, false, false, "Input to ExactDefaultCatalog.Resolve; informational, not an additional gate.");
        Receipt("FullSystemTranscription", metadata.FullSystemInputTranscribed, false, false, "Input to ExactDefaultCatalog.Resolve; informational, not an additional gate.");
        var emissionEvidence = H5056ResolvedHeatingEquipment.Emission(definition);
        Receipt("EmissionCatalogRow", emissionEvidence.SourceTranscribed, false, false, emissionEvidence.Source);
        Receipt("Distribution", distribution.SourceClosed, en48 || hp || definition.OperatingBranches is not null, false, distribution.SourceNote);
        Receipt("DhwLosses", dhwDiagnostics?.SourceClosed, en48 || hp || definition.OperatingBranches is not null, en48, dhwDiagnostics?.Source ?? "No DHW loss diagnostic; missing evidence is not a source certificate.");
        if(exactDhwRow?.LocalStorageUnitCount is not null&&!executionContext.ValidationOnlyContext)
            Receipt("DistributedStorage",dhwDiagnostics?.SourceClosed,true,false,
                "Connected cylinder inventory and charging pumps. Independent source qualification required.");
        Receipt("ConventionalGeneration", exactGeneration?.SourceClosed, conventional, true, exactGeneration?.Diagnostics.Source ?? "No conventional generation diagnostic; optional legacy check.");
        Receipt("HeatPumpGeneration", heatPumpGeneration?.SourceClosed, hp, false, heatPumpGeneration?.Source ?? "No heat-pump generation receipt.");
        Receipt("AuxiliaryEnergy", exactAuxiliary?.Diagnostics.SourceClosed, true, !hp, exactAuxiliary?.Diagnostics.Source ?? "No auxiliary diagnostic; optional on conventional and EN48 routes.");
        Receipt("HeatingStorage", heatingStorage?.SourceClosed, conventional || en48, true, heatingStorage?.Source ?? "No heating storage diagnostic; optional legacy check.");
        Receipt("ConventionalPresetSemantics", conventional && genericGenerator is null ? H5056ConventionalGeneratorSourceSemantics.SourceSemanticsClosedForPreset(metadata.Preset) : null, conventional && genericGenerator is null, false, "Legacy preset check bypassed for an independently typed generator; not a certification of that generator.");
        if (solarYear is not null) Receipt("ConnectedSolarDhw",false,true,false,"Monthly DHW charging circuit, comparative only.");
        Receipt("SolarPresetSemantics", conventional && renewablePosting is null ? H5056SolarThermalSourceSemantics.SourceSemanticsClosedForPreset(metadata.Preset) : null, conventional && renewablePosting is null, false, "Legacy solar preset check; explicit renewable posting is evaluated elsewhere.");
        if(definition.Cogeneration is not null)
        {
            if(cogeneration is null)throw new InvalidOperationException("Missing heat-led backup settlement.");
            Receipt("HeatLedCHP",false,true,false,"Declared proportional heat-led controller, gross electricity uncredited.");
        }
        Receipt("ChpPresetSemantics", conventional && genericGenerator is null ? H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(metadata.Preset) : null, conventional && genericGenerator is null, false, "Legacy CHP preset execution check.");
        Receipt("AnnexCProjectQualification", annexCPlant is null, true, false, "Existing hold for physical Annex C plant; absence passes this hold only.");
        Receipt("IndependentHeatingRatingQualification", actualHeatingRating is null, true, false, "Existing hold for independent actual heating service rating.");
        Receipt("AirHeating", airHeating.SourceClosed, true, false, airHeating.Source);
        if(localOperation is not null)
        {
            if(connected is null || (!localOperation.CylinderBank && connected.Conversion is null) ||
               (localOperation.Groundwater is not null && exactAuxiliary is null))
                throw new InvalidOperationException("Local heating operation lost a physical service owner.");
            connected=connected with {LocalServiceAuxiliaries=exactAuxiliary?.Diagnostics.Months,
                GroundwaterIntervals=localOperation.Groundwater is null ? null : heatPumpGeneration?.ReferenceHeatPumpIntervals,
                LocalInfraredFactor=localOperation.InfraredFactor,LocalCylinderBank=localOperation.CylinderBank,
                LocalHeatingDays=Array.AsReadOnly(heatingDays.ToArray())};
            Receipt("LocalServiceOperation",false,true,false,"Full active service months; comparative only."+
                (localOperation.InfraredFactor.HasValue?" Table 38 light infrared Eq.96.":"")+
                (localOperation.CylinderBank?" Absorption direct input and local cylinder charging.":""));
        }
        Receipt("InfraredDiagnosticExcluded", !executionContext.DiagnosticInfraredCorrectionFactor.HasValue, true, false, "Existing diagnostic exclusion.");
        Receipt("SolarDiagnosticExcluded", !executionContext.HourlyDiagnosticSolar, true, false, "Existing REF5W diagnostic exclusion.");
        Receipt("PvPartition", pvPartitionResolution?.SourceClosed, metadata.Features.HasFlag(H5056SystemFeature.Photovoltaics), false, "PV partition source predicate.");
        if(boilerDuty is not null&&connected is not null)
        {
            if(connected.FixedHeatingOwner!=connected.WaterOwner||
               (connected.TankId is not null)!=boilerDuty.Stored||connected.CylinderCount!=(boilerDuty.Stored?1:0)||
               exactGeneration is null||exactAuxiliary is null)
                throw new InvalidOperationException("Combined boiler is missing its common heating, water or auxiliary owner.");
            connected=connected with {BoilerMonths=exactGeneration.Diagnostics.Months,
                BoilerAuxiliaries=exactAuxiliary.Diagnostics.Months};
        }
        if(storedOwner is not null)
        {
            if(connected is null || connected.FixedHeatingOwner!=storedOwner || connected.WaterOwner!=storedOwner ||
               connected.CylinderCount!=1 || connected.TankId is null || exactGeneration is null || exactAuxiliary is null)
                throw new InvalidOperationException("Stored reference lost its generator, cylinder or auxiliary ledger.");
            connected=connected with {BoilerMonths=exactGeneration.Diagnostics.Months,BoilerAuxiliaries=exactAuxiliary.Diagnostics.Months};
            Receipt("CombinedStoredReferenceOperation",false,true,false,storedOperation);
        }
        if(sharedSecondaryOwner is not null)
        {
            if(connected is null||connected.FixedHeatingOwner!=sharedSecondaryOwner||
               connected.WaterOwner!=sharedSecondaryOwner||connected.TankId is not null||
               auxiliaryPreGeneration is null||exactAuxiliary is null||
               auxiliaryPreGeneration.DhwHeatExchangerAuxiliary.ToArray().Any(v=>v!=0))
                throw new InvalidOperationException("Shared secondary-exchanger credit or owner was changed after Eq.38.");
            connected=connected with {SharedSecondaryExchangerOwner=sharedSecondaryOwner,
                SeparateExchangerHeatCredit=auxiliaryPreGeneration.DhwHeatExchangerAuxiliary};
            Receipt("SharedSecondaryExchangerOperation",false,true,false,
                secondaryOperation);
        }
        if(connected is not null)
            connected=connected with {ServiceMonths=finalBalance.ServiceBalanceMonths,
                ProcessRecoveryCalendar=executionContext.ApProcessAirRecoveryCalendarComparison,
                HeatingRecovery=Array.AsReadOnly(recoverableHeating.ToArray()),TransferLoss=Array.AsReadOnly(airHeating.TransferLoss.ToArray()),
                ServiceFractions=Array.AsReadOnly(heatingFractions.ToArray()),ServiceLedger=ledger};
        var sourceEvidence = new H5056RuntimeSourceEvidence(sourceRoute, executionContext.ValidationOnlyContext, receipts.AsReadOnly())
            {ConnectedInlets=connected};
        var sourceInputsClosed = sourceEvidence.LocalGateSatisfied;
        // OIB RL6:2025 4.9.4 legal cap depends on battery presence, not physical dispatch.
        var heatPumpSourceNote = heatPumpGeneration is null ? string.Empty : $" {heatPumpGeneration.Source}";
        var genericGeneratorNote = genericGenerator is null
            ? string.Empty
            : $" Independent production generator={genericGenerator.GeneratorTypeId}/{genericGenerator.GeneratorKind}/{genericGenerator.Fuel}; H5056-2 preset '{definition.Preset}' is used only as the zone-family service topology. AutomaticPower={genericGenerator.AutomaticNominalPower}; DeclaredConstructionYear={genericGenerator.ConstructionYear?.ToString() ?? "UNRESOLVED"}; HPSourceFamily={genericGenerator.HeatPumpSourceSinkFamily?.ToString() ?? "N/A"}.";

        if (dhwDiagnostics?.IntermediateLedger is {} intermediate)
        {
            // Eq.38 belongs to the settled service boundary, not the Eq.3 runtime
            // choice. Qel,TW denotes HP drive electricity, not all purchased electricity.
            var eq38 = Enumerable.Range(0, 12).Select(i => (double?)Math.Max(0.0,
                H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(
                    pre.UsefulDhwHeatDemandKilowattHours[i], twEmit[i], twDist[i], twStore[i],
                    solarDhw[i], envTw[i],
                    exactAuxiliary?.Diagnostics.DhwDistributionAuxiliary[i] ?? 0.0,
                    exactAuxiliary?.Diagnostics.DhwHeatExchangerAuxiliary[i] ?? 0.0)
                - (heatPumpGeneration?.FinalEnergyElectricityDhw[i] ?? 0.0))).ToArray();
            dhwDiagnostics = dhwDiagnostics with { IntermediateLedger = intermediate with
            {
                Eq38DhwAfterCreditKWh = eq38,
                HebAndFinalAuxiliaryKWh = qheb.Cast<double?>().ToArray(),
                FinalHeatingAuxiliaryKWh = auxH.ToArray(),
                FinalDhwAuxiliaryKWh = auxTw.ToArray(),
                SourceNote = "Full-system non-posting receipt: Eq.38 residual after solar, environmental heat, HP drive and WV/WT auxiliary credits; Stage 13 is actual Eq.14 HEB including auxiliaries once."
            }};
        }

        return new H5056FullSystemCalculation(
            qhebVector, hteb, ledger, sourceInputsClosed,
            BuildCoverageNote(metadata, defaults) + " " + distribution.SourceNote + heatPumpSourceNote + genericGeneratorNote + " AirHeating=" + airHeating.Source
                + (en48Source is null ? "" : " EN15316-4-8 SOURCE_INJECTED_IN_H5056:"+en48Source.GeneratorId), exactGeneration?.Diagnostics, dhwDiagnostics,
            exactAuxiliary?.Diagnostics, finalBalance, distribution.Diagnostics)
        {
            RuntimeSourceEvidence = sourceEvidence,
            HeatingStorage = heatingStorage,
            AirHeating = airHeating,
            Section17Indicators = section17,
            RequiredHeatingGeneratorInletKilowattHours = new MonthlyValues<EnergyKWh>(generationRequiredH),
            ReferenceHeatPumpIntervals = heatPumpGeneration?.ReferenceHeatPumpIntervals,
            ReferenceHeatPumpCrossClassCells = heatPumpGeneration?.ReferenceHeatPumpCrossClassCells,
            BivalentJointCells = heatPumpGeneration?.BivalentJointCells,
            BivalentDispatchTrace = heatPumpGeneration?.BivalentDispatchTrace,
            PhysicalBackupMonths=heatPumpGeneration?.PhysicalBackupMonths,
            PhysicalSecondaryBoiler=definition.PhysicalHeatPumpServices?.SecondaryBoiler,
            HourlyDiagnosticMonths = heatPumpGeneration?.HourlyDiagnosticMonths
        };
    }

    private static bool IsGenericBoiler(H5056GeneratorClassification classification) =>
        classification.GeneratorKind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler
        && classification.Section18BoilerFamily.HasValue;

    private static (H5056HeatingGenerationInput Row, H5056Section18ResolvedDefaults Resolved) BuildGenericBoilerGenerationRow(
        H5056GeneratorClassification classification,
        double nominalPowerKilowatts)
    {
        var fuelClass = classification.Fuel switch
        {
            H5056EnergyCarrier.NaturalGas => H5056Section18FuelClass.Gaseous,
            H5056EnergyCarrier.HeatingOil => H5056Section18FuelClass.Liquid,
            H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips => H5056Section18FuelClass.Solid,
            _ => throw new InvalidOperationException($"EAW-H5056-GEN-201: {classification.Fuel} is not a §18 boiler fuel.")
        };
        var family = classification.Section18BoilerFamily
            ?? throw new InvalidOperationException("EAW-H5056-GEN-202: generic boiler requires a §18 boiler family.");
        var selector = new H5056Section18BoilerSelector(
            fuelClass, family, classification.ConstructionYear
                ?? throw new InvalidOperationException("EAW-H5056-YEAR-001: actual boiler construction year is absent. H5056 §18 family/year coefficients cannot be selected by silently assuming 2025."), nominalPowerKilowatts,
            family == H5056Section18BoilerFamily.CombinationInstantaneous ? false : null);
        var resolved = H5056Section18BoilerDefaultCatalog.Resolve(selector);
        if (!resolved.EfficiencyAtThirtyPercent.HasValue)
            throw new InvalidOperationException($"EAW-H5056-S18-002: selected {resolved.Row.SourceRowId} has no printed C/D values for Eq.(326); generic production remains fail-closed.");
        var fuel = fuelClass switch
        {
            H5056Section18FuelClass.Gaseous => H5056BoilerFuel.Gas,
            H5056Section18FuelClass.Liquid => H5056BoilerFuel.Oil,
            H5056Section18FuelClass.Solid => H5056BoilerFuel.Solid,
            _ => throw new ArgumentOutOfRangeException()
        };
        var installation = classification.BoilerInstallation?.Validate(classification);
        bool modulating = installation?.Modulating ?? (family != H5056Section18BoilerFamily.SolidHandFed);
        var row = new H5056HeatingGenerationInput(
            H5056HeatingGenerationRoute.CombinedBoiler,
            1,
            nominalPowerKilowatts,
            modulating,
            installation?.Placement ?? H5056BoilerPlacement.Unconditioned,
            fuel,
            resolved.Row.A, resolved.Row.B, resolved.Row.C!.Value, resolved.Row.D!.Value,
            resolved.Row.E, resolved.Row.F,
            0.0,
            false,
            false,
            H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy,
            $"Generic zone-family-independent generator; ÖNORM H 5056-1:2025 §18 {resolved.Row.SourceRowId}; auto/declared Pn={nominalPowerKilowatts:0.###} kW. {(installation is null ? "Generator placement=unconditioned is the Standard-workflow engineering default" : $"Installed placement={installation.Placement}; modulation={installation.Modulating}; {installation.SourceId}")}; service topology remains the zone-family baseline.");
        return (row, resolved);
    }

    private static double ResolveAutomaticNominalPower(
        IReadOnlyList<double> requiredHeating,
        IReadOnlyList<double> requiredDhw,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> usageDays,
        double dailyHeatingHours,
        double? declaredPower,
        double safetyFactor = 1.25)
    {
        if (declaredPower is > 0.0 && double.IsFinite(declaredPower.Value)) return declaredPower.Value;
        double peak = 0.0;
        for (int i = 0; i < 12; i++)
        {
            double hHours = Math.Max(1.0, heatingDays[i] * Math.Max(1.0, dailyHeatingHours));
            double twHours = Math.Max(1.0, usageDays[i] * 2.0);
            peak = Math.Max(peak, Math.Max(0.0, requiredHeating[i]) / hHours + Math.Max(0.0, requiredDhw[i]) / twHours);
        }
        return Math.Max(2.0, peak * Math.Max(1.0, safetyFactor));
    }

    private static H5056AuxiliaryEnergyInput ApplyGenericGeneratorAuxiliaryTopology(
        H5056AuxiliaryEnergyInput serviceRow,
        H5056GeneratorClassification generator)
    {
        var family = generator.Section18BoilerFamily;
        bool boiler = IsGenericBoiler(generator);
        bool direct = generator.GeneratorKind == H5056GeneratorKind.DirectElectric;
        bool hydronic = !direct;
        var burner = boiler
            ? generator.Fuel switch
            {
                H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil => H5056AuxiliaryBurnerFanType.GasOrOil,
                H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips => H5056AuxiliaryBurnerFanType.SolidFuel,
                _ => H5056AuxiliaryBurnerFanType.None
            }
            : H5056AuxiliaryBurnerFanType.None;
        var feed = family is H5056Section18BoilerFamily.PelletAutomatic or H5056Section18BoilerFamily.PelletCondensing or H5056Section18BoilerFamily.WoodChipAutomatic
            ? H5056AuxiliaryBiomassFeedType.Screw
            : H5056AuxiliaryBiomassFeedType.None;
        var age = (generator.ConstructionYear ?? 2025) >= 2004
            ? H5056AuxiliaryComponentAge.From2004
            : H5056AuxiliaryComponentAge.Before2004;
        var installation = generator.BoilerInstallation?.Validate(generator);
        return serviceRow with
        {
            HasHydronicHeatingDistributionPump = hydronic,
            HasDhwHeatExchangerChargingPump = false,
            HasOilPump = boiler && generator.Fuel == H5056EnergyCarrier.HeatingOil,
            BurnerFanType = installation?.BurnerFanType ?? burner,
            BurnerFanAge = installation?.BurnerFanAge,
            BiomassFeedType = feed,
            ComponentAge = age,
            SourceTranscribed = true,
            Source = serviceRow.Source + $" Generator-specific auxiliary switches replaced by generic {generator.GeneratorTypeId} classification; service-side DHW circulation topology retained from the zone-family row."
        };
    }

    private static void CopyGenericCarrier(
        H5056EnergyCarrier carrier,
        IReadOnlyList<double> heating,
        IReadOnlyList<double> dhw,
        double[] electricityH, double[] electricityTw,
        double[] gaseousH, double[] gaseousTw,
        double[] liquidH, double[] liquidTw,
        double[] solidH, double[] solidTw, bool heatingOnly=false)
    {
        // A carrier is not a service identity. In a separate-generator
        // transaction RH and TW may both purchase electricity. A heating
        // posting must not clear the already settled water generator row.
        double[] h; double[] tw;
        switch (carrier)
        {
            case H5056EnergyCarrier.Electricity: h = electricityH; tw = electricityTw; break;
            case H5056EnergyCarrier.NaturalGas: h = gaseousH; tw = gaseousTw; break;
            case H5056EnergyCarrier.HeatingOil: h = liquidH; tw = liquidTw; break;
            case H5056EnergyCarrier.Biomass:
            case H5056EnergyCarrier.LogWood:
            case H5056EnergyCarrier.WoodChips: h = solidH; tw = solidTw; break;
            default: return;
        }
        for (int i = 0; i < 12; i++)
        {
            h[i] = heating[i];
            if(!heatingOnly)tw[i] = dhw[i];
        }
    }

    private static H5056HeatingDistributionCalculation CalculateHeatingDistribution(
        H5056ZonePreBalanceResult pre,
        ZoneMonthlyDemandResult building,
        H5056HeatingDhwDefinition definition,
        ClimateResult climate,
        ResolvedUsageProfile profile,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> heatingFractions,
        double? transmissionConductanceHeatingWattsPerKelvin,
        MonthlyValues<ThermalConductanceWattsPerKelvin>? ventilationConductanceHeating,
        H5056ExactSystemInputs legacyExact,
        H5056SystemDefaultSet defaults,
        int? systemUnitCountOverride,
        bool diagnosticLocalInstantaneousBoiler = false, double diagnosticSeparateSharedMainsN = 1.0, MonthlyValues<EnergyKWh>? diagnosticResolvedDhwRecovery = null)
    {
        if (definition.GeneratorClassification is { IndependentProductionGenerator: true, GeneratorKind: H5056GeneratorKind.DirectElectric } ||
            H5056ActualReferenceMethod.IsInfrared(definition))
        {
            var mean = new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(profile.HeatingSetpointCelsius, 12));
            var months = Enumerable.Range(0, 12).Select(i => new H5056HeatingCircuitMonthDiagnostics(
                i + 1, "GenericDirectElectric", new[] { 31d, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 }[i],
                heatingDays[i], heatingFractions[i], building.HeatingDemand[i] > 1e-12,
                climate.MonthlyOutdoorTemperatureCelsius[i], climate.NormalOutdoorTemperatureCelsius,
                null, null, null, null, profile.HeatingSetpointCelsius, 0.0, 0.0, 0.0, 0.0,
                H5056HeatingCircuitMonthSourceStatus.NotApplicableNoHydronicCircuit)).ToArray();
            var diagnostics = new H5056HeatingDistributionDiagnostics(definition.Preset, months, true,
                H5056HeatingCircuitInterpretationProfiles.DistrictPartialMonthSourceExact,
                "Generic direct-electric space heating: no hydronic distribution circuit.");
            return new(MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, mean, diagnostics, true,
                "H 5056-1 actual-system-parts principle: direct electric space heating has no hydronic distribution losses.");
        }
        if (H5056ResolvedHeatingEquipment.TryGeneration(definition, out var localGeneration) &&
            !localGeneration.HasHydronicHeatingDistribution)
        {
            var mean = new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(profile.HeatingSetpointCelsius, 12));
            var months = Enumerable.Range(0, 12).Select(i => new H5056HeatingCircuitMonthDiagnostics(
                i + 1, "NotApplicable", new[] { 31d, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 }[i],
                heatingDays[i], heatingFractions[i], building.HeatingDemand[i] > 1e-12,
                climate.MonthlyOutdoorTemperatureCelsius[i], climate.NormalOutdoorTemperatureCelsius,
                null, null, null, null, profile.HeatingSetpointCelsius, 0.0, 0.0, 0.0, 0.0,
                H5056HeatingCircuitMonthSourceStatus.NotApplicableNoHydronicCircuit)).ToArray();
            var diagnostics = new H5056HeatingDistributionDiagnostics(definition.Preset, months, true,
                H5056HeatingCircuitInterpretationProfiles.DistrictPartialMonthSourceExact,
                $"No hydronic circuit; {H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution}");
            return new(MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, mean, diagnostics, true,
                $"H 5056-1 §6.1 actual-system-parts rule: decentralized Raumheizgerät/Herd has no hydronic heat-distribution system; generic H 5056-2 pipe fields are non-applicable. {H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution}");
        }
        if (!H5056ResolvedHeatingEquipment.TryDistribution(definition, out var row))
        {
            var mean = 0.5 * (defaults.HeatingFlowTemperatureCelsius + defaults.HeatingReturnTemperatureCelsius);
            var delta = Math.Max(0.0, mean -
                (legacyExact.HeatingDistributionConditioned ? profile.HeatingSetpointCelsius : legacyExact.UnconditionedRoomTemperatureCelsius));
            var q = H5056ExactDefaultCatalog.PipeHeatEmissionWattsPerMetreKelvin(legacyExact.HeatingPipeInsulation);
            var length = pre.GrossFloorAreaSquareMetres *
                (legacyExact.HeatingDistributionLengthPerGrossFloorArea + legacyExact.HeatingRiserLengthPerGrossFloorArea);
            var legacyTotal = H5056NormativeEquationKernel.Vector(i =>
                IVANCALC.Eaw.Core.TechnicalSystems.EffectiveEpbThermalEquations.HeatingPipeEnergyKwh(
                    delta * q * length,0.0,heatingDays[i],profile.DailyHeatingHours));
            var legacyConditioned = legacyExact.HeatingDistributionConditioned ? legacyTotal : MonthlyValues<EnergyKWh>.Zero;
            var legacyMonths = Enumerable.Range(0, 12).Select(i => new H5056HeatingCircuitMonthDiagnostics(
                i + 1, "LegacyProxy", new[] { 31d, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 }[i],
                heatingDays[i], heatingFractions[i], building.HeatingDemand[i] > 1e-12,
                climate.MonthlyOutdoorTemperatureCelsius[i], climate.NormalOutdoorTemperatureCelsius,
                null, null, null, null, mean,
                Math.Max(0.0, mean - profile.HeatingSetpointCelsius),
                Math.Max(0.0, mean - legacyExact.UnconditionedRoomTemperatureCelsius),
                legacyTotal[i], legacyConditioned[i],
                H5056HeatingCircuitMonthSourceStatus.LegacyProxyOutsideTypedPresetSet)).ToArray();
            var legacyDiagnostics = new H5056HeatingDistributionDiagnostics(definition.Preset, legacyMonths, false,
                H5056HeatingCircuitInterpretationProfiles.DistrictPartialMonthSourceExact,
                "Legacy proxy retained outside the source-transcribed preset set.");
            return new(legacyTotal, legacyConditioned, new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(mean, 12)), legacyDiagnostics, false,
                "Legacy proxy retained outside the Phase-3.4 source-transcribed preset set.");
        }

        if (transmissionConductanceHeatingWattsPerKelvin is null || ventilationConductanceHeating is null)
            throw new InvalidOperationException(
                "EAW-H5056-WV-001: Eq. (6) requires the typed zone LT/LV conductance contract; no conductance proxy is permitted for a source-transcribed QH,WV row.");

        var network=H5056ResolvedHeatingEquipment.PrepareCircuit(definition,H5056ResolvedHeatingEquipment.Distribution(definition,row),
            pre.ReferenceFloorAreaSquareMetres,pre.GrossFloorAreaSquareMetres,systemUnitCountOverride);
        row=network.Design;
        var mainPipe=network.Main;
        var riserPipe=network.Riser;
        var branchPipe=network.Branch;
        var lDistribution = mainPipe.LengthMetres;
        var lRiser = riserPipe.LengthMetres;
        if (diagnosticLocalInstantaneousBoiler) { lDistribution = 0.0; lRiser = 0.0; }
        if (diagnosticSeparateSharedMainsN != 1.0)
        {
            lDistribution = H5056HeatingDistributionCatalog.DefaultLengthMetres(pre.ReferenceFloorAreaSquareMetres*diagnosticSeparateSharedMainsN,1,row.EmitterType,H5056PipeSection.Distribution,false)/diagnosticSeparateSharedMainsN;
            lRiser = H5056HeatingDistributionCatalog.DefaultLengthMetres(pre.ReferenceFloorAreaSquareMetres*diagnosticSeparateSharedMainsN,1,row.EmitterType,H5056PipeSection.Riser,false)/diagnosticSeparateSharedMainsN;
        }
        var lBranch = branchPipe.LengthMetres;
        var qDistribution = mainPipe.LinearConductanceWattsPerMetreKelvin;
        var qRiser = riserPipe.LinearConductanceWattsPerMetreKelvin;
        var qBranch = branchPipe.LinearConductanceWattsPerMetreKelvin;
        var fDistribution = mainPipe.EquivalentLengthFactor;
        var fRiser = riserPipe.EquivalentLengthFactor;
        var fBranch = branchPipe.EquivalentLengthFactor;
        var flowDesign = row.DesignFlowTemperatureCelsius;
        var returnDesign = row.DesignReturnTemperatureCelsius;
        var emitterExponent = network.EmitterExponent;
        var calendarDays = new[] { 31.0, 28.0, 31.0, 30.0, 31.0, 30.0, 31.0, 31.0, 30.0, 31.0, 30.0, 31.0 };
        var total = new double[12];
        var conditioned = new double[12];
        var meanTemperatures = new double[12];
        var monthDiagnostics = new H5056HeatingCircuitMonthDiagnostics[12];

        for (var i = 0; i < 12; i++)
        {
            var thetaI = profile.HeatingSetpointCelsius;
            var thetaU = H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(
                climate.MonthlyOutdoorTemperatureCelsius[i], thetaI);
            double thetaMean;
            double? thetaLimit = null;
            double? load = null;
            double? thetaFlow = null;
            double? thetaReturn = null;
            H5056HeatingCircuitMonthSourceStatus sourceStatus;
            if (row.CircuitControlMode == H5056HeatingCircuitControlMode.Constant)
            {
                thetaFlow = flowDesign;
                thetaReturn = returnDesign;
                thetaMean = H5056NormativeEquationKernel.Eq7ConstantMeanHeatingCircuitTemperature(flowDesign, returnDesign);
                sourceStatus = H5056HeatingCircuitMonthSourceStatus.SourceExactConstantCircuitEq7;
            }
            else
            {
                var qgWithoutDhwRecovery = Math.Max(0.0,
                    building.HeatGainsHeating[i] - pre.BuildingDhwRecovery[i]);
                var totalConductance = transmissionConductanceHeatingWattsPerKelvin.Value + ventilationConductanceHeating[i];
                var circuit = H5056PhysicalThermalOperation.ResolveSlidingCircuit(
                    thetaI, building.TimeConstantHeatingHours[i], qgWithoutDhwRecovery,
                    (pre.SelectedWaterRecovery?.Values ?? diagnosticResolvedDhwRecovery ?? pre.BuildingDhwRecovery)[i],
                    totalConductance, calendarDays[i], climate.MonthlyOutdoorTemperatureCelsius[i],
                    climate.NormalOutdoorTemperatureCelsius, emitterExponent, flowDesign, returnDesign, thetaI);
                thetaLimit = circuit.HeatingLimitCelsius;
                load = circuit.LoadFactor;
                thetaFlow = circuit.Flow;
                thetaReturn = circuit.Return;
                thetaMean = circuit.Mean;
                var heatingPositive = building.HeatingDemand[i] > 1e-12;
                sourceStatus = load.Value <= 1e-12 && heatingPositive
                    ? H5056HeatingCircuitMonthSourceStatus.SourceExactEq5ZeroWithPositiveH5050HeatingDemand
                    : load.Value > 1e-12 && !heatingPositive
                        ? H5056HeatingCircuitMonthSourceStatus.SourceExactEq5PositiveWithZeroH5050HeatingDemand
                        : H5056HeatingCircuitMonthSourceStatus.SourceExactSlidingCircuitEq2To6;
            }
            meanTemperatures[i] = thetaMean;

            var deltaBeh = H5056NormativeEquationKernel.Eq69HeatingTemperatureDifferenceConditioned(thetaMean, thetaI);
            var deltaU = H5056NormativeEquationKernel.Eq70HeatingTemperatureDifferenceUnconditioned(thetaMean, thetaU);
            var pipeLoss=H5056PhysicalThermalOperation.ResolveHeatingPipeLoss(deltaBeh,deltaU,
                new(row.DistributionLocation==H5056PipeLocation.Conditioned?lDistribution:0,qDistribution,fDistribution),
                new(row.RiserLocation==H5056PipeLocation.Conditioned?lRiser:0,qRiser,fRiser),
                new(lBranch,qBranch,fBranch),
                new(row.DistributionLocation==H5056PipeLocation.Unconditioned?lDistribution:0,qDistribution,fDistribution),
                new(row.RiserLocation==H5056PipeLocation.Unconditioned?lRiser:0,qRiser,fRiser),
                heatingDays[i],profile.DailyHeatingHours);
            var qBeh=pipeLoss.ConditionedPower;
            var qU=pipeLoss.UnconditionedPower;
            conditioned[i]=pipeLoss.Conditioned;
            total[i]=pipeLoss.Total;
            monthDiagnostics[i] = new H5056HeatingCircuitMonthDiagnostics(
                i + 1, row.CircuitControlMode.ToString(), calendarDays[i], heatingDays[i], heatingFractions[i],
                building.HeatingDemand[i] > 1e-12,
                climate.MonthlyOutdoorTemperatureCelsius[i], climate.NormalOutdoorTemperatureCelsius,
                thetaLimit, load, thetaFlow, thetaReturn, thetaMean, deltaBeh, deltaU,
                total[i], conditioned[i], sourceStatus)
            {
                PipeAudit = new H5056PipeMonthlyAudit(
                    (row.DistributionLocation == H5056PipeLocation.Conditioned ? lDistribution*qDistribution*fDistribution : 0)
                    +(row.RiserLocation == H5056PipeLocation.Conditioned ? lRiser*qRiser*fRiser : 0)+lBranch*qBranch*fBranch,
                    (row.DistributionLocation == H5056PipeLocation.Unconditioned ? lDistribution*qDistribution*fDistribution : 0)
                    +(row.RiserLocation == H5056PipeLocation.Unconditioned ? lRiser*qRiser*fRiser : 0),
                    profile.DailyHeatingHours, thetaI, thetaU, qBeh, qU),
                HeatingBoundaryIdentifier = thetaLimit is null ? null : new H5056HeatingBoundaryIdentifierDiagnostics(
                    H5056HeatingBoundaryIdentifierBinding.Eq6PrintedThetaEdSemanticallyThetaGr,
                    "theta_ed",
                    "theta_gr",
                    thetaLimit.Value,
                    thetaLimit.Value,
                    0.0,
                    "H 5056-1:2025 Table 1 defines theta_gr as Heizgrenztemperatur and theta_ed as outdoor temperature; section 5.3 prose and Eq.(5)/(6) print theta_ed for the calculated Heizgrenztemperatur. The Eq.(6) result is retained without numerical alteration.")
            };
        }

        var nwgIdentifierCollision = definition.Preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35;
        var interpretationProfile = nwgIdentifierCollision
            ? H5056HeatingCircuitInterpretationProfiles.NwgEq5Eq6ThetaEdPrintedAsThetaGrSemantic
            : H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling;
        bool openGeometry=diagnosticLocalInstantaneousBoiler||definition.OperatingBranches is not null;
        var distributionDiagnostics = new H5056HeatingDistributionDiagnostics(
            definition.Preset, monthDiagnostics, !openGeometry,
            interpretationProfile,
            $"H 5056-1 Eq.(2)-(6): Eq.(5) uses calendar-month mean θe from B 8110-5 and the Eq.(6) heating-boundary result. " +
            (nwgIdentifierCollision
                ? "For NWG the printed Eq.(5)/(6) identifier θed is exposed semantically as θgr according to Table 1; the two values are numerically identical. "
                : "") +
            $"fH is not an Eq.(5) input. H 5056-1 contains no partial-month rescaling or heating-day outdoor-temperature substitute. {row.Source}");
        return new(
            new MonthlyValues<EnergyKWh>(total),
            new MonthlyValues<EnergyKWh>(conditioned),
            new MonthlyValues<TemperatureCelsius>(meanTemperatures),
            distributionDiagnostics,
            !openGeometry,
            (definition.OperatingBranches is not null?"Local branch geometry, source interpretation open. ":
             diagnosticLocalInstantaneousBoiler ? "B8D validation-only branch topology; source adjudication open. " : "") +
            $"Source-transcribed H 5056-2 topology and H 5056-1 Eq.(1)-(7),(66)-(70), Tables 2-3,25-28. {H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling}. {row.Source}")
        { ResolvedInput = row };
    }

    private static H5056GenerationBranch CalculateGeneration(
        H5056PresetMetadata metadata,
        H5056SystemDefaultSet d,
        double requiredH,
        double requiredTw,
        double outdoorTemperatureCelsius)
    {
        var requiredTotal = requiredH + requiredTw;
        if (requiredTotal <= 0.0) return H5056GenerationBranch.Zero;

        switch (metadata.GeneratorKind)
        {
            case H5056GeneratorKind.DirectElectric:
                return new(
                    H5056NormativeEquationKernel.Eq95DirectElectricGenerationLoss(requiredH),
                    H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(requiredTw),
                    0, 0, 0, 0, 0);

            case H5056GeneratorKind.DistrictHeating:
                return new(requiredH * 0.005, requiredTw * 0.005, 0, 0, requiredH * 0.002, requiredTw * 0.002, 0);

            case H5056GeneratorKind.HeatPump:
            case H5056GeneratorKind.GasHeatPump:
            {
                var sinkH = 0.5 * (d.HeatingFlowTemperatureCelsius + d.HeatingReturnTemperatureCelsius);
                var source = metadata.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump
                    ? d.HeatPumpSourceTemperatureCelsius
                    : Math.Max(-15.0, outdoorTemperatureCelsius);
                var copH = Math.Max(1.01, H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(d.HeatPumpThermodynamicQualityFactor, sinkH, source));
                var copTw = Math.Max(1.01, H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(d.HeatPumpThermodynamicQualityFactor, d.DhwMeanTemperatureCelsius, source));
                var h = H5056NormativeEquationKernel.HeatPumpEnergySplit(requiredH, copH);
                var tw = H5056NormativeEquationKernel.HeatPumpEnergySplit(requiredTw, copTw);
                var rated = Math.Max(1.0, (requiredTotal / Math.Max(1.0, 30.0 * 24.0)));
                var auxPower = H5056NormativeEquationKernel.HeatPumpSourcePumpAuxiliaryPowerKilowatts(rated, copH, false, metadata.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump);
                var aux = auxPower * Math.Min(744.0, requiredTotal / rated);
                return new(0, 0, h.EnvironmentalYield, tw.EnvironmentalYield, aux * requiredH / requiredTotal, aux * requiredTw / requiredTotal, 0);
            }

            case H5056GeneratorKind.BivalentHeatPump:
            {
                var hpShare = outdoorTemperatureCelsius >= d.HeatPumpBivalenceTemperatureCelsius ? 1.0 : 0.0;
                var hpHeat = requiredH * hpShare;
                var boilerHeat = requiredH - hpHeat;
                var sink = 0.5 * (d.HeatingFlowTemperatureCelsius + d.HeatingReturnTemperatureCelsius);
                var source = Math.Max(-15.0, outdoorTemperatureCelsius);
                var cop = Math.Max(1.01, H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(d.HeatPumpThermodynamicQualityFactor, sink, source));
                var hp = H5056NormativeEquationKernel.HeatPumpEnergySplit(hpHeat, cop);
                var boilerLoss = ConventionalGenerationLoss(boilerHeat, d);
                var twLoss = ConventionalGenerationLoss(requiredTw, d);
                return new(boilerLoss, twLoss, hp.EnvironmentalYield, 0, requiredH * 0.02, requiredTw * 0.01, 0);
            }

            case H5056GeneratorKind.FuelCell:
                throw new InvalidOperationException(
                    "EAW-H5056-CHP-CONTRACT: generic FuelCell generation may not use the legacy scalar efficiency proxy. " +
                    "A typed H 5056 §15 operating definition is required; the H 5056-2 Table-58 preset remains blocked by EAW-H5056-CHP-044.");

            case H5056GeneratorKind.RoomHeater:
            case H5056GeneratorKind.IndividualStove:
            case H5056GeneratorKind.Boiler:
            case H5056GeneratorKind.CondensingBoiler:
            case H5056GeneratorKind.CombinationBoiler:
            default:
                return new(ConventionalGenerationLoss(requiredH, d), ConventionalGenerationLoss(requiredTw, d), 0, 0, 0, 0, 0);
        }
    }

    private static double ConventionalGenerationLoss(double requiredHeat, H5056SystemDefaultSet d)
    {
        if (requiredHeat <= 0.0) return 0.0;
        var effectiveEfficiency = Math.Clamp(0.5 * (d.GeneratorEfficiencyAtFullLoad + d.GeneratorEfficiencyAtPartLoad), 0.05, 1.20);
        var factor = d.HigherToLowerHeatingValueFactor / effectiveEfficiency;
        return Math.Max(0.0, requiredHeat * (factor - 1.0));
    }

    private static double SolarGross(H5056PresetMetadata metadata, H5056SystemDefaultSet d, ClimateResult climate, int month)
    {
        if (!metadata.Features.HasFlag(H5056SystemFeature.SolarThermal) || d.SolarCollectorAreaSquareMetres <= 0.0) return 0.0;
        if (metadata.Preset == H5056HeatingDhwPreset.EfhSolarThermalWoodChip)
            return H5056RenewableSpecialRoutes.SolarGrossYield(climate, month, d.SolarCollectorAreaSquareMetres);
        return H5056NormativeEquationKernel.SolarCollectorGrossYield(
            d.SolarCollectorAreaSquareMetres,
            climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[month],
            d.SolarOpticalEfficiency,
            d.SolarLossCoefficientWattsPerSquareMetreKelvin,
            50.0,
            climate.MonthlyOutdoorTemperatureCelsius[month]);
    }

    private static double PvGross(H5056PresetMetadata metadata, H5056SystemDefaultSet d, ClimateResult climate, int month)
    {
        if (!metadata.Features.HasFlag(H5056SystemFeature.Photovoltaics) || d.PvPeakPowerKilowatts <= 0.0) return 0.0;
        if (H5056RenewableSpecialRoutes.RequiresSouth45Surface(metadata.Preset))
            return H5056RenewableSpecialRoutes.PvGrossYield(climate, month, d.PvPeakPowerKilowatts);
        return H5056NormativeEquationKernel.PhotovoltaicGrossYield(
            d.PvPeakPowerKilowatts,
            climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[month],
            1.0,
            d.PvSystemPerformanceRatio);
    }

    private static H5056SystemDefaultSet ApplyOverrides(H5056PresetMetadata metadata, H5056SystemDefaultSet d, H5056SystemOverrides? o)
    {
        if (o is null) return d;
        var result = d with
        {
            HeatingFlowTemperatureCelsius = o.HeatingFlowTemperatureCelsius ?? d.HeatingFlowTemperatureCelsius,
            HeatingReturnTemperatureCelsius = o.HeatingReturnTemperatureCelsius ?? d.HeatingReturnTemperatureCelsius,
            DhwMeanTemperatureCelsius = o.DhwMeanTemperatureCelsius ?? d.DhwMeanTemperatureCelsius,
            GeneratorEfficiencyAtFullLoad = o.GeneratorEfficiencyAtFullLoad ?? d.GeneratorEfficiencyAtFullLoad,
            GeneratorEfficiencyAtPartLoad = o.GeneratorEfficiencyAtPartLoad ?? d.GeneratorEfficiencyAtPartLoad,
            StandbyLossFractionPerHour = o.StandbyLossFraction ?? d.StandbyLossFractionPerHour,
            HeatPumpThermodynamicQualityFactor = o.HeatPumpThermodynamicQualityFactor ?? d.HeatPumpThermodynamicQualityFactor,
            HeatPumpBivalenceTemperatureCelsius = o.HeatPumpBivalenceTemperatureCelsius ?? d.HeatPumpBivalenceTemperatureCelsius,
            SolarCollectorAreaSquareMetres = o.SolarCollectorAreaSquareMetres ?? d.SolarCollectorAreaSquareMetres,
            SolarOpticalEfficiency = o.SolarOpticalEfficiency ?? d.SolarOpticalEfficiency,
            SolarLossCoefficientWattsPerSquareMetreKelvin = o.SolarLossCoefficientWattsPerSquareMetreKelvin ?? d.SolarLossCoefficientWattsPerSquareMetreKelvin,
            PvSystemPerformanceRatio = o.PvSystemPerformanceRatio ?? d.PvSystemPerformanceRatio,
            ElectricalStorageCapacityKilowattHours = o.ElectricalStorageCapacityKilowattHours ?? d.ElectricalStorageCapacityKilowattHours,
            ElectricalStorageRoundTripEfficiency = o.ElectricalStorageRoundTripEfficiency ?? d.ElectricalStorageRoundTripEfficiency,
            ChpThermalEfficiency = o.ChpThermalEfficiency ?? d.ChpThermalEfficiency,
            ChpElectricalEfficiency = o.ChpElectricalEfficiency ?? d.ChpElectricalEfficiency,
        };

        if ((metadata.Preset is H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler)
            && o.HeatPumpConstructionPeriod is { } period)
        {
            var t41 = H5056HeatPumpSourceSemantics.ResolveTable41Factor(metadata.Preset, period);
            var onlyTable41Gap = metadata.Preset == H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
            result = result with
            {
                HeatPumpThermodynamicQualityFactor = t41.Factor,
                SourceInputsClosed = onlyTable41Gap && t41.SourceClosed,
                SourceNote = result.SourceNote + $" Exact project Table-41 construction period={period}; f0={t41.Factor:R}; profile={t41.Profile}."
            };
        }
        return result;
    }

    private static string BuildCoverageNote(H5056PresetMetadata metadata, H5056SystemDefaultSet defaults) =>
        $"H 5056-1 Phase 3.16 typed source branch: {metadata.GeneratorKind}; source inputs " +
        (defaults.SourceInputsClosed ? "closed for the registered topology" : "implemented, pending H 5056-2 numeric acceptance of remaining default rows") +
        $". {defaults.SourceNote}";
}

internal sealed record H5056HeatingDistributionCalculation(
    MonthlyValues<EnergyKWh> TotalMonthlyLosses,
    MonthlyValues<EnergyKWh> ConditionedMonthlyLosses,
    MonthlyValues<TemperatureCelsius> MeanHeatingCircuitTemperatureCelsius,
    H5056HeatingDistributionDiagnostics Diagnostics,
    bool SourceClosed,
    string SourceNote)
{
    /// <summary>Exact typed equipment row consumed by the distribution loss operator.</summary>
    public H5056HeatingDistributionInput? ResolvedInput { get; init; }
}

internal sealed record H5056FullSystemCalculation(
    MonthlyValues<EnergyKWh> HeatingEnergyDemand,
    MonthlyValues<EnergyKWh> HeatingTechnologyEnergyDemand,
    H5056MonthlySystemLedger Ledger,
    bool SourceInputsClosed,
    string CoverageNote,
    H5056HeatingGenerationDiagnostics? HeatingGeneration,
    H5056DhwLossDiagnostics? DhwLosses,
    H5056AuxiliaryEnergyDiagnostics? AuxiliaryEnergy,
    H5056FinalBalanceDiagnostics? FinalBalance,
    H5056HeatingDistributionDiagnostics? HeatingDistribution)
{
    public H5056RuntimeSourceEvidence? RuntimeSourceEvidence { get; init; }
    public H5056HeatingStorageDiagnostics? HeatingStorage { get; init; }
    public H5056AirHeatingCalculation? AirHeating { get; init; }
    public H5056Section17Indicators? Section17Indicators { get; init; }
    public MonthlyValues<EnergyKWh>? RequiredHeatingGeneratorInletKilowattHours { get; init; }
    public IReadOnlyList<H5056ReferenceHeatPumpIntervalReceipt>? ReferenceHeatPumpIntervals { get; init; }
    public IReadOnlyList<H5056CrossClassReceipt>? ReferenceHeatPumpCrossClassCells { get; init; }
    public IReadOnlyList<H5056BivalentJointCell>? BivalentJointCells { get; init; }
    public IReadOnlyList<H5056BivalentMonthlyDispatchReceipt>? BivalentDispatchTrace { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<H5056BivalentBoilerMonthReceipt>? PhysicalBackupMonths {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public H5056PhysicalSecondaryBoiler? PhysicalSecondaryBoiler {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wMonths"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wMonths")] public IReadOnlyList<HourlyDiagnosticMonth>? HourlyDiagnosticMonths { get; init; }
}

internal readonly record struct H5056GenerationBranch(
    double GenerationLossHeating,
    double GenerationLossDhw,
    double EnvironmentalYieldHeating,
    double EnvironmentalYieldDhw,
    double AuxiliaryHeating,
    double AuxiliaryDhw,
    double ChpElectricalYield)
{
    public static H5056GenerationBranch Zero => new(0, 0, 0, 0, 0, 0, 0);
}
