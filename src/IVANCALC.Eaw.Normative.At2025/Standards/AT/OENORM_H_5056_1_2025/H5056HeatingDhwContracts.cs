using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Physical H 5056-2:2025 validation equipment configurations registered by the H 5056-1 solver.
/// Preset names identify equipment, never expected validation output vectors.
/// </summary>
public enum H5056HeatingDhwPreset
{
    EfhPelletLowTemperature70_55,
    EfhGasCombination70_55,
    EfhDistrictHeating70_55,
    EfhWorstCase,
    MfhPelletCondensing70_55,
    MfhDistrictHeating,
    MfhGasRoomHeaterWithElectricBoiler,
    MfhGasCombinationPost1994,
    MfhOldIndividualStoveWithElectricBoiler,
    MfhDistrictHeatingTertiary,
    MfhDistrictHeatingTertiaryTwoPipe,
    MfhCondensingBoilerImprovedPost1999,
    MfhGasHeatPump,
    NwgDistrictHeating60_35,
    EfhGroundwaterHeatPump,
    EfhBivalentAlternativeHeatPumpLogBoiler,
    EfhSolarThermalWoodChip,
    EfhPvDirectElectric,
    EfhPvDirectElectricBattery,
    EfhPvDirectElectricBatterySolarMandate,
    EfhPvDirectElectricBatterySolarMandateMonthlyConversion,
    EfhHydrogenFuelCell,
}

public enum H5056GeneratorKind
{
    Boiler,
    CondensingBoiler,
    CombinationBoiler,
    DistrictHeating,
    RoomHeater,
    IndividualStove,
    DirectElectric,
    HeatPump,
    GasHeatPump,
    BivalentHeatPump,
    FuelCell,
}

public enum H5056EnergyCarrier
{
    Biomass,
    NaturalGas,
    DistrictHeat,
    Electricity,
    LogWood,
    WoodChips,
    Hydrogen,
    Mixed,
    HeatingOil,
}

/// <summary>Explicit execution boundary for target-derived H 5056 validation replays.</summary>
public enum H5056BuildingDemandBoundaryMode
{
    ReconciledProductionPhysicalBalance,
    ValidationOnlyPublishedQhStar,
}

/// <summary>
/// Generic production always uses the reconstructed Eq. (74) physical balance. The published-Qh*
/// boundary is available only to an explicitly validation-only caller and cannot be selected through
/// the ordinary EAW request/Grasshopper API.
/// </summary>
public sealed record H5056ExecutionContext(
    H5056BuildingDemandBoundaryMode BuildingDemandBoundaryMode,
    bool ValidationOnlyContext,
    string SourceNote)
{
    /// <summary>REF11H: AP comparison only; never admits source-open H5057 to statutory calculation.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ApEquivalentAirHeatingComparison { get; init; }
    // REF12H33: independently verified AP process-air recovery and full-active-month balance; nonposting.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ApProcessAirRecoveryCalendarComparison { get; init; }
    // B7D: explicit validation-only runtime candidate, never normal production.
    public bool DiagnosticCombinedSecondaryExchangerRuntime { get; init; }
    // B7H: reconstructed shared pump ownership; deliberately non-posting.
    public bool DiagnosticSharedSecondaryExchangerPump { get; init; }
    public bool DiagnosticOfficeMaximumExchangerRating { get; init; }
    public bool DiagnosticCombinedBoilerAuxiliaryOwnership { get; init; }
    // B8C: isolated, non-admitted stored combined-boiler reference hypotheses.
    public bool DiagnosticStoredCombinedBoilerSharedCycling { get; init; }
    public bool DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime { get; init; }

    // B9 reference projection: intentionally separate from real B7/B8 fixture routes.
    public bool DiagnosticMaximumReferenceEquipment { get; init; }
    public bool DiagnosticAirWaterReferenceHeatPump { get; init; }
    public bool DiagnosticAirWaterCrossClassTimebase { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool DiagnosticSeparateSolarReference { get; init; }
    // REF6D: timebase only; no B9/B11 thermal, sink or auxiliary overlays.
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6dJointTimebase"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6dJointTimebase")] public bool DiagnosticJointTimebase { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6dAirSourceOwnership"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6dAirSourceOwnership")] public bool DiagnosticAirSourceOwnership { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6dStoredReference"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6dStoredReference")] public bool DiagnosticStoredReference { get; init; }
    // REF6E: explicit single-building reference auxiliary topology; alternative Eq236
    // historical binding is a discriminator, not a normative production policy.
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6eReferenceOwnership"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6eReferenceOwnership")] public bool DiagnosticReferenceOwnership { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6eHistoricalEq236"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6eHistoricalEq236")] public bool DiagnosticHistoricalEq236 { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6eDistrictDesignRuntime"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6eDistrictDesignRuntime")] public bool DiagnosticDistrictDesignRuntime { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6eDistrictSeparateExchangerPump"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6eDistrictSeparateExchangerPump")] public bool DiagnosticDistrictSeparateExchangerPump { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6fDistrictTopology"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6fDistrictTopology")] public H5056DistrictDhwPumpTopology DiagnosticDistrictTopology { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6fMfhHeatPump"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6fMfhHeatPump")] public bool DiagnosticMfhHeatPump { get; init; }
    public bool DiagnosticBivalentJointTimebase { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wHourlyMode"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wHourlyMode")] public string? HourlyDiagnosticMode { get; init; }
    public H5056LocalHeatPumpEquipment? LocalHeatPumpEquipment { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wSolar"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wSolar")] public bool HourlyDiagnosticSolar { get; init; }
    public H5056ComparisonClimateClasses? ReferenceComparisonClasses { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5xSolarFanDays"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5xSolarFanDays")] public double[]? SolarFanOperatingDays { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wReplayHours"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wReplayHours")] public double[][]? HourlyDiagnosticReplayHours { get; init; }
    public H5056GeneratorSinkPolicy GeneratorSinkPolicy { get; init; }
    public bool DiagnosticGroundwaterGeneratorSink { get; init; }
    // B11H: Table47 shared 8 kW HP as the dedicated Eq228 storage charging rating, validation only.
    public bool DiagnosticBivalentDeclaredDhwChargingRating { get; init; }
    // B11L: test site temperature frequency without replacing the reference building climate.
    public bool DiagnosticBivalentSiteFrequency { get; init; }
    // B12U: reference HP source-frequency boundary, never a production override.
    public bool DiagnosticReferenceHeatPumpSiteFrequency { get; init; }
    public bool DiagnosticReferenceHeatPumpMeanCentered { get; init; }
    // B12C: isolated light-construction Table 38 first-band counterfactual.
    public double? DiagnosticInfraredCorrectionFactor { get; init; }
    public bool DiagnosticSolarZeroDemandShutdown { get; init; }
    public H5056B12GAuxiliaryPolicy DiagnosticTertiaryAuxiliaryPolicy { get; init; }
    public bool DiagnosticSolarAllocationBoundary { get; init; }
    public bool DiagnosticSolarAllocationCap { get; init; }
    public bool DiagnosticSolarAuxiliaryServiceSplit { get; init; }
    public bool DiagnosticSolarSharedBoilerAuxiliary { get; init; }
    public bool DiagnosticTertiarySharedHydronicRuntime { get; init; }
    public bool DiagnosticTwoPipeGrossRuntimeDemand { get; init; }
    public bool DiagnosticSharedNetworkGeometry { get; init; }
    public bool DiagnosticTwoPipeBaseQh { get; init; }
    public bool DiagnosticAnnexCServiceTemperature { get; init; }

    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef5tTertiaryOnly"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef5tTertiaryOnly")] public bool DiagnosticTertiaryOnly { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef5tContinuousTwoPipe"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef5tContinuousTwoPipe")] public bool DiagnosticContinuousTwoPipe { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef5sSharedRating"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef5sSharedRating")] public bool DiagnosticSharedRating { get; init; }
    public bool DiagnosticGasAbsorptionDirectInput { get; init; }
    public bool DiagnosticGasAbsorptionNetExpenditure { get; init; }
    public bool DiagnosticGasAbsorptionReference { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6gGasReference"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6gGasReference")] public bool DiagnosticGasReference { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("DiagnosticRef6gMixedPelletAge"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("DiagnosticRef6gMixedPelletAge")] public H5056AuxiliaryComponentAge? DiagnosticMixedPelletAge { get; init; }
    internal void RequireB11GDefinition(H5056HeatingDhwDefinition definition, double? annexDUnitCount)
    {
        if (!DiagnosticBivalentJointTimebase) return;
        var localValidationBufferTopology = ValidationOnlyContext && (definition.SourceId.EndsWith(":REF5U",StringComparison.Ordinal) || (HourlyDiagnosticMode=="replay" && SourceNote.StartsWith(H5056ActualReferenceMethod.ProfileId,StringComparison.Ordinal))) && definition.HeatingDistributionAuthoring is {DistributionLengthMetres:0,RiserLengthMetres:0} && definition.DhwTopology?.LossInput.DistributionAndRiserApplicable==false && definition.HeatingStorageAuthoring is {TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,ExplicitVolumeLitres:>0,Location:H5056PipeLocation.Conditioned} && (LocalHeatPumpEquipment is not null || definition.HeatingStorageAuthoring.ExplicitVolumeLitres==200);
        if (annexDUnitCount.HasValue || definition.Preset != H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler ||
            definition.GeneratorClassification is not null || definition.NativeGeneratorIdentity is not null ||
            definition.StorageTopology.Count != 0 || definition.DhwTopology?.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator ||
            definition.DhwTopology.LossInput is not { StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994, StorageLocation:H5056PipeLocation.Conditioned, SystemUnitCount:1, SingleFamilyHouse:true, HasCirculation:false, StorageHasElectricImmersionHeater:false } ||
            (!localValidationBufferTopology && definition.HeatingStorageAuthoring is not { TemperatureRoute: H5056HeatingStorageTemperatureRoute.HeatPumpWithoutDhw or H5056HeatingStorageTemperatureRoute.ManuallyFedHeatingBoiler, ExplicitVolumeLitres:200, Location:H5056PipeLocation.Conditioned }) ||
            (definition.Overrides is not null && (LocalHeatPumpEquipment is null || definition.Overrides!=new H5056SystemOverrides(NominalHeatingPowerKilowatts:LocalHeatPumpEquipment.NominalHeatPumpKilowatts))) || definition.HeatingEmissionAuthoring is not null || (!localValidationBufferTopology && definition.HeatingDistributionAuthoring is not null) ||
            definition.UseOibReferenceBoilerCoefficients || definition.SurfaceHeatingEnvelopeAssociations.Count != 0 ||
            (!definition.SourceId.StartsWith("B11G_VALIDATION_ONLY:",StringComparison.Ordinal) && !localValidationBufferTopology))
            throw new InvalidOperationException("EAW-H5056-B11G: isolated Table47 dual-storage hypothesis required.");
    }
    public bool DiagnosticMaximumReferenceCombinedRuntime { get; init; }
    public bool DiagnosticMaximumReferenceModernPelletAuxiliary { get; init; }
    internal void RequireB9Definition(H5056HeatingDhwDefinition definition, double? annexDUnitCount)
    {
        if (definition.DistrictHeatingExchangerRatingKw.HasValue != (DiagnosticDistrictTopology!=H5056DistrictDhwPumpTopology.None))
            throw new InvalidOperationException("REF6F independent PH,WT requires its explicit district topology context.");
        if (DiagnosticDistrictTopology!=H5056DistrictDhwPumpTopology.None && (!H5056ReferenceAuxiliaryOwnership.IsDistrict(definition.Preset) || definition.DistrictHeatingExchangerRatingKw is not double pH || !double.IsFinite(pH) || pH<=0))
            throw new InvalidOperationException("REF6F district requires a positive declared PH,WT and reference district plant.");
        if(definition.ReferenceAgeStudy is not null&&(!ValidationOnlyContext||!DiagnosticReferenceOwnership||
            !DiagnosticStoredReference||DiagnosticMixedPelletAge.HasValue||DiagnosticDistrictTopology!=H5056DistrictDhwPumpTopology.None))
            throw new InvalidOperationException("A reference age study cannot own installed or statutory inputs.");
        if ((definition.ActualAuxiliaryPreset.HasValue||definition.ReferenceAuxiliaryAuthority is not null) && !DiagnosticReferenceOwnership)
            throw new InvalidOperationException("REF6E actual-attribute provenance is diagnostic only.");
        if (DiagnosticGasReference)
        {
            if (annexDUnitCount.HasValue || definition.Preset != H5056HeatingDhwPreset.MfhGasHeatPump ||
                !definition.SourceId.StartsWith("REF6G:GAS_ABSORPTION:", StringComparison.Ordinal) ||
                definition.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator, LossInput:{ SystemUnitCount:1, SingleFamilyHouse:false, LocalStorageUnitCount:null, StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994, StorageLocation:H5056PipeLocation.Unconditioned, StorageConnectionsInsulated:true } } ||
                definition.Overrides is not { NominalHeatingPowerKilowatts:>0, NominalDhwPowerKilowatts:>0, HeatingFlowTemperatureCelsius:40, HeatingReturnTemperatureCelsius:30 } ||
                !double.IsFinite(definition.Overrides.NominalHeatingPowerKilowatts.Value) || !double.IsFinite(definition.Overrides.NominalDhwPowerKilowatts.Value) ||
                definition.HeatingEmissionAuthoring?.EmitterType != H5056EmitterType.SurfaceHeating || definition.HeatingDistributionAuthoring is null ||
                definition.GeneratorClassification is not null || definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count!=0 ||
                definition.HeatingStorageAuthoring is not null || definition.UseOibReferenceBoilerCoefficients || definition.ActualAuxiliaryPreset.HasValue ||
                definition.PhotovoltaicPeakPowerPartition is not null || definition.SolarStorageLossOwnership is not null || definition.SurfaceHeatingEnvelopeAssociations.Count!=0)
                throw new InvalidOperationException("REF6G requires explicit central gas absorption reference, not generic gas HP or actual fixture.");
        }
        if (DiagnosticReferenceOwnership)
        {
            H5056ReferenceAuxiliaryOwnership.RequireDefinition(definition, annexDUnitCount, DiagnosticMixedPelletAge.HasValue);
            if (DiagnosticHistoricalEq236 && !H5056ReferenceAuxiliaryOwnership.IsPellet(definition.Preset))
                throw new InvalidOperationException("REF6E Eq236 witness requires a pellet plant.");
            if ((DiagnosticDistrictDesignRuntime || DiagnosticDistrictSeparateExchangerPump) && !H5056ReferenceAuxiliaryOwnership.IsDistrict(definition.Preset))
                throw new InvalidOperationException("REF6E district witness requires a district plant.");
        }
        if (DiagnosticStoredReference && !DiagnosticReferenceOwnership && (annexDUnitCount.HasValue || !definition.SourceId.StartsWith("REF6D:STORED_REFERENCE:",StringComparison.Ordinal) ||
            definition.Preset is not (H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.EfhPelletLowTemperature70_55) ||
            definition.GeneratorClassification is not null || definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count!=0 ||
            definition.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator, LossInput:{SystemUnitCount:1,SingleFamilyHouse:true,StorageType:H5056DhwStorageType.IndirectPost1994,StorageLocation:H5056PipeLocation.Unconditioned,StorageConnectionsInsulated:true} } ||
            definition.Overrides is not { NominalHeatingPowerKilowatts:>0,NominalDhwPowerKilowatts:>0,HeatingFlowTemperatureCelsius:55,HeatingReturnTemperatureCelsius:45 } ||
            definition.HeatingEmissionAuthoring?.EmitterType != H5056EmitterType.RadiatorOrIndividualHeater || definition.HeatingDistributionAuthoring is null ||
            definition.UseOibReferenceBoilerCoefficients != (definition.Preset!=H5056HeatingDhwPreset.EfhDistrictHeating70_55) ||
            (definition.HeatingStorageAuthoring is not null) != (definition.Preset==H5056HeatingDhwPreset.EfhPelletLowTemperature70_55)))
            throw new InvalidOperationException("REF6D stored witness requires an isolated, explicit EFH reference plant.");
        if (DiagnosticJointTimebase && (annexDUnitCount.HasValue || definition.Preset != H5056HeatingDhwPreset.EfhGroundwaterHeatPump ||
            !definition.SourceId.StartsWith(DiagnosticMfhHeatPump?"REF6F:MFH_AIR_WATER:":"REF6D:",StringComparison.Ordinal) ||
            definition.GeneratorClassification is not { IndependentProductionGenerator:true, GeneratorKind:H5056GeneratorKind.HeatPump, Fuel:H5056EnergyCarrier.Electricity, HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater } ||
            definition.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator, LossInput:{SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,LocalStorageUnitCount:null} } ||
            definition.DhwTopology.LossInput.SingleFamilyHouse==DiagnosticMfhHeatPump || definition.DhwTopology.LossInput.HasCirculation!=DiagnosticMfhHeatPump ||
            definition.Overrides is not { NominalHeatingPowerKilowatts:>0,HeatPumpThermodynamicQualityFactor:0.36,HeatingFlowTemperatureCelsius:40,HeatingReturnTemperatureCelsius:30 } ||
            definition.HeatingEmissionAuthoring?.EmitterType != H5056EmitterType.SurfaceHeating || definition.HeatingStorageAuthoring is not null ||
            definition.UseOibReferenceBoilerCoefficients || definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count!=0))
            throw new InvalidOperationException("REF6D joint witness requires isolated central EFH reference HP.");
        if (DiagnosticGroundwaterGeneratorSink && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || annexDUnitCount.HasValue || definition.Preset != H5056HeatingDhwPreset.EfhGroundwaterHeatPump || definition.GeneratorClassification is { IndependentProductionGenerator:true }))
            throw new InvalidOperationException("B12J: isolated groundwater fixture required");
        if (DiagnosticAirWaterReferenceHeatPump)
        {
            if (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || annexDUnitCount.HasValue ||
                definition.Preset != H5056HeatingDhwPreset.EfhGroundwaterHeatPump ||
                definition.GeneratorClassification is not { IndependentProductionGenerator:true, GeneratorKind:H5056GeneratorKind.HeatPump, Fuel:H5056EnergyCarrier.Electricity, HeatPumpSourceSinkFamily:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater } ||
                definition.Overrides is not { NominalHeatingPowerKilowatts: >0, HeatPumpThermodynamicQualityFactor:0.36, HeatingFlowTemperatureCelsius:40, HeatingReturnTemperatureCelsius:30 } ||
                definition.DhwTopology?.LossInput is not { SystemUnitCount:1, StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994, StorageLocation:H5056PipeLocation.Unconditioned, StorageConnectionsInsulated:true } ||
                (definition.SourceId.StartsWith("B12K_REFERENCE_ONLY:",StringComparison.Ordinal) ? definition.DhwTopology.LossInput.HasCirculation==definition.DhwTopology.LossInput.SingleFamilyHouse || definition.Overrides.DhwMeanTemperatureCelsius!=(definition.DhwTopology.LossInput.SingleFamilyHouse?45:60) : !definition.DhwTopology.LossInput.SingleFamilyHouse || definition.Overrides.DhwMeanTemperatureCelsius!=45) ||
                definition.DhwTopology.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator ||
                definition.HeatingEmissionAuthoring?.EmitterType != H5056EmitterType.SurfaceHeating ||
                definition.HeatingDistributionAuthoring is null || definition.HeatingStorageAuthoring is not null ||
                definition.UseOibReferenceBoilerCoefficients || definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count != 0 ||
                definition.PhotovoltaicPeakPowerPartition is not null || definition.SolarStorageLossOwnership is not null ||
                definition.SurfaceHeatingEnvelopeAssociations.Count != 0 || !(definition.SourceId.StartsWith("B11D_REFERENCE_ONLY:",StringComparison.Ordinal) || definition.SourceId.StartsWith("B12K_REFERENCE_ONLY:",StringComparison.Ordinal)))
                throw new InvalidOperationException("EAW-H5056-B11D: isolated EFH air/water reference equipment required.");
            return;
        }
        if (DiagnosticGasAbsorptionReference) {
            if (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || annexDUnitCount.HasValue || definition.Preset != H5056HeatingDhwPreset.MfhGasHeatPump ||
                definition.DhwTopology?.LossInput is not {SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,StorageLocation:H5056PipeLocation.Unconditioned,StorageConnectionsInsulated:true} || definition.DhwTopology.LossInput.HasCirculation != DiagnosticSharedRating ||
                definition.DhwTopology.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator || definition.HeatingStorageAuthoring is not null ||
                definition.HeatingEmissionAuthoring?.EmitterType != H5056EmitterType.SurfaceHeating || definition.HeatingDistributionAuthoring is null ||
                definition.Overrides is not {NominalHeatingPowerKilowatts:>0,HeatingFlowTemperatureCelsius:40,HeatingReturnTemperatureCelsius:30,DhwMeanTemperatureCelsius:60} || (!DiagnosticSharedRating && definition.Overrides.NominalHeatingPowerKilowatts!=220) ||
                definition.UseOibReferenceBoilerCoefficients || definition.GeneratorClassification is not null || definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count!=0 ||
                definition.PhotovoltaicPeakPowerPartition is not null || definition.SolarStorageLossOwnership is not null || definition.SurfaceHeatingEnvelopeAssociations.Count!=0 ||
                !definition.SourceId.StartsWith("B12I_REFERENCE_ONLY:",StringComparison.Ordinal)) throw new InvalidOperationException("B12I explicit gas absorption reference required");
            return;
        }
        if (!DiagnosticMaximumReferenceEquipment) return;
        if (annexDUnitCount.HasValue || definition.Preset is not (H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 or H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 or H5056HeatingDhwPreset.MfhPelletCondensing70_55 or H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating or H5056HeatingDhwPreset.NwgDistrictHeating60_35) ||
            definition.DhwTopology?.LossInput is not { SystemUnitCount:1, StorageType:H5056DhwStorageType.IndirectPost1994, StorageLocation:H5056PipeLocation.Unconditioned, StorageConnectionsInsulated:true } ||
            definition.DhwTopology.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator ||
            definition.HeatingDistributionAuthoring is null || definition.HeatingEmissionAuthoring is null ||
            definition.Overrides?.NominalHeatingPowerKilowatts is not > 0 || definition.GeneratorClassification is not null ||
            definition.NativeGeneratorIdentity is not null || definition.StorageTopology.Count != 0 ||
            definition.PhotovoltaicPeakPowerPartition is not null || definition.SolarStorageLossOwnership is not null ||
            definition.SurfaceHeatingEnvelopeAssociations.Count != 0 || !definition.SourceId.StartsWith("B9_REFERENCE_ONLY:",StringComparison.Ordinal))
            throw new InvalidOperationException("EAW-H5056-B9: explicit isolated central reference equipment required.");
    }

    // B8D reference reconstruction, not admitted for production.
    public bool DiagnosticInstantaneousCombinedBoilerLocalTopology { get; init; }
    internal void RequireB8DDefinition(H5056HeatingDhwDefinition definition, double? annexDUnitCount)
    {
        if (!DiagnosticInstantaneousCombinedBoilerLocalTopology) return;
        Validate();
        RequireInstantaneousInstallation(definition,annexDUnitCount);
    }
    internal static void RequireInstantaneousInstallation(H5056HeatingDhwDefinition definition,double? annexDUnitCount)
    {
        if (definition.Preset is not (H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhGasCombinationPost1994) ||
            definition.UseOibReferenceBoilerCoefficients || definition.GeneratorClassification is not null ||
            ((definition.DhwTopology is not null || definition.HeatingDistributionAuthoring is not null) &&
                !H5056ActualReferenceMethod.IsDeclaredLocalInstantaneousGas(definition) &&
                !H5056ActualReferenceMethod.IsCatalogBoilerInsulationOverride(definition)) ||
            definition.HeatingEmissionAuthoring is not null || definition.HeatingStorageAuthoring is not null ||
            definition.StorageTopology.Count != 0 || definition.Overrides is not null ||
            definition.NativeGeneratorIdentity is not null || definition.SolarStorageLossOwnership is not null ||
            definition.PhotovoltaicPeakPowerPartition is not null || definition.SurfaceHeatingEnvelopeAssociations.Count != 0 ||
            definition.ReconcilePositiveH5050DemandWithZeroHeatingFraction ||
            (definition.Preset == H5056HeatingDhwPreset.MfhGasCombinationPost1994 ? annexDUnitCount != 36 : annexDUnitCount is not (null or 1)))
            throw new InvalidOperationException("EAW-H5056-B8D: only unmodified real instantaneous gas fixture definitions are supported.");
    }
    public static H5056ExecutionContext Production { get; } = new(
        H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,
        false,
        "H 5056 ReconciledProduction physical Eq. (74) balance.");

    public static H5056ExecutionContext PublishedQhStarValidation(string sourceNote) => new(
        H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar,
        true,
        sourceNote);

    public H5056ExecutionContext Validate()
    {
        if(ApEquivalentAirHeatingComparison)
        {
            var isolated=Production with {ValidationOnlyContext=true,SourceNote=SourceNote,ApEquivalentAirHeatingComparison=true};
            var nwgReference=isolated with {DiagnosticMaximumReferenceEquipment=true,DiagnosticMaximumReferenceCombinedRuntime=true};
            var nwgSecondary=isolated with {DiagnosticCombinedSecondaryExchangerRuntime=true,DiagnosticSharedSecondaryExchangerPump=true,DiagnosticOfficeMaximumExchangerRating=true};
            if(!ValidationOnlyContext || (this!=isolated && this!=nwgReference && this!=nwgSecondary && this!=(nwgSecondary with {ApProcessAirRecoveryCalendarComparison=true})))
                throw new InvalidOperationException("REF11H/REF12H12 requires isolated non-certifying physical or NWG reference air-heating context.");
        }
        if(ApProcessAirRecoveryCalendarComparison && !ApEquivalentAirHeatingComparison)
            throw new InvalidOperationException("REF12H33 requires nonposting AP air comparison context.");
        if(DiagnosticSeparateSolarReference && (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment ||
            !DiagnosticAirWaterReferenceHeatPump || !DiagnosticAirWaterCrossClassTimebase || ReferenceComparisonClasses is not null))
            throw new InvalidOperationException("REF7Y: separate solar posting is a guarded native-climate reference comparison only.");
        if (DiagnosticGasReference && (!ValidationOnlyContext || (DiagnosticGasAbsorptionDirectInput && DiagnosticGasAbsorptionNetExpenditure) ||
            this != (Production with {ValidationOnlyContext=true, SourceNote=SourceNote, DiagnosticGasReference=true, DiagnosticGasAbsorptionDirectInput=DiagnosticGasAbsorptionDirectInput, DiagnosticGasAbsorptionNetExpenditure=DiagnosticGasAbsorptionNetExpenditure})))
            throw new InvalidOperationException("REF6G gas reference requires isolated nonposting context and one energy-boundary hypothesis.");
        if (DiagnosticMixedPelletAge is {} age && (!Enum.IsDefined(age) || !DiagnosticReferenceOwnership || DiagnosticDistrictTopology!=H5056DistrictDhwPumpTopology.None || DiagnosticDistrictDesignRuntime || DiagnosticDistrictSeparateExchangerPump))
            throw new InvalidOperationException("REF6G mixed pellet age requires isolated reference ownership.");
        if (!Enum.IsDefined(DiagnosticDistrictTopology) || (DiagnosticDistrictTopology!=H5056DistrictDhwPumpTopology.None && (!DiagnosticReferenceOwnership || DiagnosticHistoricalEq236 || DiagnosticDistrictDesignRuntime || DiagnosticDistrictSeparateExchangerPump)))
            throw new InvalidOperationException("REF6F district topology requires isolated stored reference ownership.");
        if (DiagnosticMfhHeatPump && !DiagnosticJointTimebase)
            throw new InvalidOperationException("REF6F MFH HP requires isolated joint-timebase context.");
        if (DiagnosticReferenceOwnership && !DiagnosticStoredReference ||
            (DiagnosticHistoricalEq236 || DiagnosticDistrictDesignRuntime || DiagnosticDistrictSeparateExchangerPump) && !DiagnosticReferenceOwnership ||
            (DiagnosticHistoricalEq236?1:0)+(DiagnosticDistrictDesignRuntime?1:0)+(DiagnosticDistrictSeparateExchangerPump?1:0)>1)
            throw new InvalidOperationException("REF6E ownership requires isolated stored reference; historical Eq236 requires explicit ownership.");
        if (DiagnosticStoredReference && (!ValidationOnlyContext || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance ||
            this != (Production with { ValidationOnlyContext=true, SourceNote=SourceNote, DiagnosticStoredReference=true, DiagnosticReferenceOwnership=DiagnosticReferenceOwnership, DiagnosticHistoricalEq236=DiagnosticHistoricalEq236, DiagnosticDistrictDesignRuntime=DiagnosticDistrictDesignRuntime, DiagnosticDistrictSeparateExchangerPump=DiagnosticDistrictSeparateExchangerPump, DiagnosticDistrictTopology=DiagnosticDistrictTopology, DiagnosticMixedPelletAge=DiagnosticMixedPelletAge })))
            throw new InvalidOperationException("REF6D stored reference must not be combined with any other diagnostic overlay.");
        if (DiagnosticAirSourceOwnership && !DiagnosticJointTimebase)
            throw new InvalidOperationException("REF6D air source owner requires isolated joint-timebase context.");
        if (DiagnosticJointTimebase && (!ValidationOnlyContext || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance ||
            this != (Production with { ValidationOnlyContext=true, SourceNote=SourceNote, DiagnosticJointTimebase=true, DiagnosticAirSourceOwnership=DiagnosticAirSourceOwnership, DiagnosticMfhHeatPump=DiagnosticMfhHeatPump })))
            throw new InvalidOperationException("REF6D timebase must not be combined with any other diagnostic overlay.");
        if (ReferenceComparisonClasses is not null)
        {
            if(!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || !DiagnosticAirWaterReferenceHeatPump || !DiagnosticAirWaterCrossClassTimebase || DiagnosticReferenceHeatPumpSiteFrequency || DiagnosticReferenceHeatPumpMeanCentered)
                throw new InvalidOperationException("REF7C: declared reference classes require isolated reference HP comparison.");
            ReferenceComparisonClasses.CopyHours();
        }
        if (LocalHeatPumpEquipment is not null && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || HourlyDiagnosticMode!="replay" || HourlyDiagnosticSolar ||
            BuildingDemandBoundaryMode!=H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("REF7D: local physical ratings require the isolated comparison timebase.");
        if ((HourlyDiagnosticMode is not null || HourlyDiagnosticReplayHours is not null || HourlyDiagnosticSolar) && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("REF5W validation-only actual equipment context required");
        if (SolarFanOperatingDays is not null && (!HourlyDiagnosticSolar || SolarFanOperatingDays.Length!=12 || SolarFanOperatingDays.Where((v,i)=>!double.IsFinite(v)||v<0||v>DateTime.DaysInMonth(2025,i+1)).Any())) throw new InvalidOperationException("REF5X fan calendar invalid");
        if (HourlyDiagnosticReplayHours is not null && (HourlyDiagnosticMode != "replay" || HourlyDiagnosticReplayHours.Length != 12) || HourlyDiagnosticSolar && HourlyDiagnosticMode is not null)
            throw new InvalidOperationException("REF5W incompatible input contract");
        if (DiagnosticSolarSharedBoilerAuxiliary && !DiagnosticSolarAuxiliaryServiceSplit)
            throw new InvalidOperationException("B12H: shared boiler diagnostic requires solar service split");
        if (DiagnosticSolarAuxiliaryServiceSplit && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || !DiagnosticSolarAllocationBoundary || !DiagnosticSolarZeroDemandShutdown || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("B12H: isolated solar service split requires typed actual fixture context");
        if (!Enum.IsDefined(DiagnosticTertiaryAuxiliaryPolicy) || ((DiagnosticTertiaryAuxiliaryPolicy != H5056B12GAuxiliaryPolicy.Inherited || DiagnosticSolarAllocationBoundary || DiagnosticSolarAllocationCap) && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance)) || (DiagnosticSolarAllocationCap && !DiagnosticSolarAllocationBoundary))
            throw new InvalidOperationException("B12G requires isolated nonposting diagnostic context");
        if ((DiagnosticSharedNetworkGeometry || DiagnosticAnnexCServiceTemperature || DiagnosticTwoPipeBaseQh) && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("B12W requires isolated actual two-pipe validation context");
        if ((DiagnosticTertiaryOnly || DiagnosticContinuousTwoPipe) && (!DiagnosticSharedRating || !ValidationOnlyContext)) throw new InvalidOperationException("REF5T requires guarded shared rating mode.");
        if (DiagnosticSharedRating && (!ValidationOnlyContext || (DiagnosticMaximumReferenceEquipment && !DiagnosticGasAbsorptionReference) || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance)) throw new InvalidOperationException("REF5S shared rating: validation-only actual-equipment context required.");
        if ((DiagnosticTertiarySharedHydronicRuntime || DiagnosticTwoPipeGrossRuntimeDemand) && (DiagnosticTertiaryAuxiliaryPolicy == H5056B12GAuxiliaryPolicy.Inherited || !ValidationOnlyContext))
            throw new InvalidOperationException("B12G shared runtime diagnostics require typed conditional pump ownership");
        if (DiagnosticGasAbsorptionNetExpenditure && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || DiagnosticGasAbsorptionDirectInput || DiagnosticSolarZeroDemandShutdown || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("B13B: net expenditure requires isolated actual gas HP context");
        if (DiagnosticGasAbsorptionReference && (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || DiagnosticAirWaterReferenceHeatPump || DiagnosticMaximumReferenceCombinedRuntime || DiagnosticMaximumReferenceModernPelletAuxiliary || DiagnosticSolarZeroDemandShutdown))
            throw new InvalidOperationException("B12I reference context conflict");
        if ((DiagnosticSolarZeroDemandShutdown || DiagnosticGasAbsorptionDirectInput) && (!ValidationOnlyContext || (DiagnosticMaximumReferenceEquipment && !DiagnosticGasAbsorptionReference) || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("B12F: isolated nonposting actual equipment context required");
        if (DiagnosticInfraredCorrectionFactor.HasValue && (!ValidationOnlyContext || DiagnosticInfraredCorrectionFactor.Value != 0.93 || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("EAW-H5056-B12C: isolated first-band infrared diagnostic required.");
        if (DiagnosticGroundwaterGeneratorSink && (!ValidationOnlyContext || DiagnosticMaximumReferenceEquipment || DiagnosticBivalentJointTimebase || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("B12J: isolated actual groundwater context required");
        if (!Enum.IsDefined(GeneratorSinkPolicy) || (GeneratorSinkPolicy != H5056GeneratorSinkPolicy.LegacyMonthlyCircuit && (!ValidationOnlyContext || !(DiagnosticBivalentJointTimebase || DiagnosticAirWaterCrossClassTimebase || DiagnosticGroundwaterGeneratorSink))))
            throw new InvalidOperationException("B11J: generator sink policy requires isolated validation context.");
        if ((DiagnosticReferenceHeatPumpSiteFrequency || DiagnosticReferenceHeatPumpMeanCentered) && (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || !DiagnosticAirWaterReferenceHeatPump || !DiagnosticAirWaterCrossClassTimebase || DiagnosticBivalentJointTimebase))
            throw new InvalidOperationException("B12U site frequency requires isolated reference HP cross-class validation.");
        if (DiagnosticBivalentSiteFrequency && (!DiagnosticBivalentJointTimebase || !ValidationOnlyContext))
            throw new InvalidOperationException("EAW-H5056-B11L: site frequency requires isolated T48 validation-only context.");
        if (DiagnosticBivalentDeclaredDhwChargingRating && (!DiagnosticBivalentJointTimebase || !ValidationOnlyContext))
            throw new InvalidOperationException("EAW-H5056-B11H: declared DHW charging rating requires isolated T48 validation-only context.");
        if (DiagnosticBivalentJointTimebase && (!ValidationOnlyContext || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance || DiagnosticMaximumReferenceEquipment || DiagnosticCombinedSecondaryExchangerRuntime || DiagnosticCombinedBoilerAuxiliaryOwnership || DiagnosticInstantaneousCombinedBoilerLocalTopology))
            throw new InvalidOperationException("EAW-H5056-B11G: isolated validation-only joint timebase required.");
        if (DiagnosticAirWaterCrossClassTimebase && !DiagnosticAirWaterReferenceHeatPump)
            throw new InvalidOperationException("EAW-H5056-B11E: cross-class timebase requires isolated B11D reference context.");
        if (DiagnosticAirWaterReferenceHeatPump && (!ValidationOnlyContext || !DiagnosticMaximumReferenceEquipment || DiagnosticMaximumReferenceCombinedRuntime || DiagnosticMaximumReferenceModernPelletAuxiliary))
            throw new InvalidOperationException("EAW-H5056-B11D: isolated validation-only reference context required.");
        if (BuildingDemandBoundaryMode == H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar && !ValidationOnlyContext)
            throw new InvalidOperationException("The H 5056 published-Qh* boundary is prohibited outside an explicit validation-only context.");
        if (DiagnosticMaximumReferenceEquipment && (!ValidationOnlyContext || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance || DiagnosticCombinedSecondaryExchangerRuntime || DiagnosticCombinedBoilerAuxiliaryOwnership || DiagnosticInstantaneousCombinedBoilerLocalTopology || DiagnosticStoredCombinedBoilerSharedCycling || DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime))
            throw new InvalidOperationException("EAW-H5056-B9: reference diagnostic cannot be used for production or mixed with real fixture diagnostics.");
        if ((DiagnosticMaximumReferenceCombinedRuntime || DiagnosticMaximumReferenceModernPelletAuxiliary) && !DiagnosticMaximumReferenceEquipment)
            throw new InvalidOperationException("EAW-H5056-B9: combined reference runtime requires reference equipment context.");
        if (DiagnosticCombinedSecondaryExchangerRuntime && !ValidationOnlyContext)
            throw new InvalidOperationException("EAW-H5056-B7D: diagnostic runtime cannot be used for production.");
        if (DiagnosticSharedSecondaryExchangerPump && (!ValidationOnlyContext || !DiagnosticCombinedSecondaryExchangerRuntime || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("EAW-H5056-B7H: shared pump requires the validation-only combined runtime and reconstructed balance.");
        if (DiagnosticOfficeMaximumExchangerRating && !DiagnosticSharedSecondaryExchangerPump)
            throw new InvalidOperationException("EAW-H5056-B7I: maximum rating requires guarded shared pump.");
        if (DiagnosticCombinedBoilerAuxiliaryOwnership && (!ValidationOnlyContext || DiagnosticCombinedSecondaryExchangerRuntime || DiagnosticSharedSecondaryExchangerPump || DiagnosticOfficeMaximumExchangerRating || BuildingDemandBoundaryMode != H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance))
            throw new InvalidOperationException("EAW-H5056-B8B: combined boiler auxiliary requires isolated validation-only reconstructed balance.");
        if ((DiagnosticStoredCombinedBoilerSharedCycling || DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime) &&
            !DiagnosticCombinedBoilerAuxiliaryOwnership)
            throw new InvalidOperationException("EAW-H5056-B8C: stored combined-boiler hypotheses require the isolated B8B context.");
        if (DiagnosticInstantaneousCombinedBoilerLocalTopology && (!DiagnosticCombinedBoilerAuxiliaryOwnership ||
            DiagnosticStoredCombinedBoilerSharedCycling || DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime))
            throw new InvalidOperationException("EAW-H5056-B8D: requires isolated B8B validation context.");
        // REF6A: the production contract is the canonical context, not a combination
        // of evidence switches. Record equality also covers newly added init properties.
        // SourceNote is provenance only and may differ without affecting the calculation.
        if (!Enum.IsDefined(BuildingDemandBoundaryMode))
            throw new InvalidOperationException("EAW-H5056-AUTH-001: unknown demand boundary.");
        if (!ValidationOnlyContext && (this with { SourceNote = Production.SourceNote }) != Production)
            throw new InvalidOperationException("EAW-H5056-AUTH-002: noncanonical context cannot be used in production.");
        return this;
    }
}

[Flags]
public enum H5056SystemFeature
{
    None = 0,
    DomesticHotWater = 1 << 0,
    SpaceHeating = 1 << 1,
    CombinedGeneration = 1 << 2,
    DhwStorage = 1 << 3,
    HeatingStorage = 1 << 4,
    HeatPump = 1 << 5,
    Bivalent = 1 << 6,
    SolarThermal = 1 << 7,
    Photovoltaics = 1 << 8,
    ElectricalStorage = 1 << 9,
    Chp = 1 << 10,
    AirHeating = 1 << 11,
    Humidification = 1 << 12,
    TwoPipe = 1 << 13,
}

/// <summary>
/// Phase 5 canonical, monotonic H 5056 closure state. A higher level always includes every
/// lower-level property; independent boolean source/validation claims are intentionally avoided.
/// </summary>
public enum H5056ClosureLevel
{
    Blocked = 0,
    TypedContractComplete = 1,
    SourceInputsClosed = 2,
    EquationChainRecertified = 3,
    Part2NumericallyAccepted = 4,
}

/// <summary>
/// Canonical readiness record used by authoring, orchestration and reports. ExecutionAllowed says
/// only whether the currently selected route may execute; it is not a normative-closure claim.
/// </summary>
public sealed record H5056SourceReadiness(
    H5056ClosureLevel Level,
    bool ExecutionAllowed,
    string ProfileId,
    IReadOnlyList<string> OpenFindings,
    string Note)
{
    public bool TypedContractComplete => Level >= H5056ClosureLevel.TypedContractComplete;
    public bool SourceInputsClosed => Level >= H5056ClosureLevel.SourceInputsClosed;
    public bool EquationChainRecertified => Level >= H5056ClosureLevel.EquationChainRecertified;
    public bool Part2NumericallyAccepted => Level >= H5056ClosureLevel.Part2NumericallyAccepted;
    public bool NormativelyClosed => EquationChainRecertified && ExecutionAllowed;

    public H5056SourceReadiness Validate()
    {
        if (string.IsNullOrWhiteSpace(ProfileId)) throw new ArgumentException("H 5056 readiness profile ID is required.", nameof(ProfileId));
        if (OpenFindings is null) throw new ArgumentNullException(nameof(OpenFindings));
        if (Part2NumericallyAccepted && !EquationChainRecertified)
            throw new InvalidOperationException("Part-2 acceptance cannot precede equation-chain recertification.");
        return this;
    }

    /// <summary>Catalog readiness is an upper bound, not evidence that the actual execution
    /// satisfied it. A validation-only calculation or incomplete runtime source cannot certify
    /// the equation chain. No route is promoted by this operation.</summary>
    public H5056SourceReadiness WithRuntimeEvidence(bool sourceInputsClosed, bool validationOnly)
    {
        if (sourceInputsClosed && !validationOnly) return this;
        var findings = OpenFindings.Concat(!sourceInputsClosed ? new[] { "H5056_RUNTIME_SOURCE_OPEN" } : Array.Empty<string>())
            .Concat(validationOnly ? new[] { "H5056_VALIDATION_ONLY_CONTEXT" } : Array.Empty<string>())
            .Distinct(StringComparer.Ordinal).ToArray();
        var level = Level > H5056ClosureLevel.TypedContractComplete ? H5056ClosureLevel.TypedContractComplete : Level;
        return (this with { Level = level, OpenFindings = findings,
            Note = Note + " Runtime evidence does not authorize normative closure." }).Validate();
    }

    public static H5056SourceReadiness BaseChainSourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.1-RepairCandidate-v1", findings,
            "Typed route exists, but the H 5056 equation chain is not recertified in Phase 5.1.").Validate();

    public static H5056SourceReadiness ConventionalGeneratorSourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.3-RepairCandidate-v1", findings,
            "Phase 5.2 base-chain repairs are retained. Phase 5.3 makes conventional-generator source gaps and validation conflicts explicit; the complete H 5056 equation chain remains unrecertified.").Validate();

    public static H5056SourceReadiness HeatPumpSourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.4-RepairCandidate-v1", findings,
            "Phase 5.2/5.3 repairs are retained. Phase 5.4 repairs heat-pump overload and bivalent-parallel allocation while keeping combined-runtime, modulating-duration, exact-bivalence and Part-2 year semantics explicit; the complete H 5056 equation chain remains unrecertified.").Validate();

    public static H5056SourceReadiness SolarThermalSourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.5-RepairCandidate-v1", findings,
            "Phase 5.2-5.4 repairs are retained. Phase 5.5 repairs the Table-49 solar topology, Eq.(25), Eq.(173) irradiation basis and Eq.(257) integration while keeping the collector-pipe qro, monthly 20% curtailment and storage-register ambiguities explicit; the complete H 5056 equation chain remains unrecertified.").Validate();

    public static H5056SourceReadiness PhotovoltaicAllocationCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.7-PvAllocationCandidate-v1", findings,
            "Phase 5.2-5.6 repairs are retained. Phase 5.7 materializes the Eq.(197)-(222) three-part PV boundary and legal xmax cap while keeping battery dispatch, xOpt editorial semantics and absent Part-2 intermediate oracles explicit.").Validate();

    public static H5056SourceReadiness AnnexAndSection18SourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.9-AnnexAB-Section18Candidate-v1", findings,
            "Phase 5.2-5.8 repairs are retained. Phase 5.9 integrates Annex A, Annex B and the complete typed §18 Tables 65-67 selector while keeping the Annex-E editorial conflict explicit.").Validate();

    public static H5056SourceReadiness ChpFuelCellSourceCandidate(bool executionAllowed, params string[] findings) =>
        new H5056SourceReadiness(H5056ClosureLevel.TypedContractComplete, executionAllowed,
            "AT2025-H5056-Phase5.8-ChpFuelCellCandidate-v1", findings,
            "Phase 5.2-5.7 repairs are retained. Phase 5.8 removes the Table-58 fuel-cell heuristic, materializes the §16 CHP+PV electricity balance and Eq.(322)-(324), and keeps the unresolved Table-58 modulation/50%-efficiency contract explicitly blocked.").Validate();

    public static H5056SourceReadiness FinalSourceRecertification(bool executionAllowed, bool sourceSemanticsClosed, params string[] findings) =>
        new H5056SourceReadiness(
            sourceSemanticsClosed ? H5056ClosureLevel.EquationChainRecertified : H5056ClosureLevel.TypedContractComplete,
            executionAllowed,
            "AT2025-H5056-Phase5.10-FinalRecertification-v1",
            findings,
            sourceSemanticsClosed
                ? "Phase 5.10 source/equation route recertified after repair waves 5.2-5.9. Part-2 numerical acceptance remains independent and is not implied."
                : "Phase 5.10 recertification completed; unresolved source conflict/gap remains explicit and prevents normative closure.").Validate();
}

public enum H5056StorageServiceRole
{
    SpaceHeating,
    DomesticHotWater,
    Combined,
}

/// <summary>Physical storage identity/topology only. Numerical storage-loss repair is Phase 5.2.</summary>
public sealed record H5056StorageTopologyDescriptor(
    H5056StorageServiceRole ServiceRole,
    string StorageTypeId,
    double? VolumeLitres,
    string LocationId,
    string SourceId)
{
    /// <summary>Immutable physical storage instance ID, not a catalog type or provenance string.</summary>
    public string PhysicalStorageId { get; init; } = string.Empty;
    public H5056StorageTopologyDescriptor Validate()
    {
        if (string.IsNullOrWhiteSpace(StorageTypeId)) throw new ArgumentException("Storage type is required.", nameof(StorageTypeId));
        if (VolumeLitres.HasValue && (!double.IsFinite(VolumeLitres.Value) || VolumeLitres.Value <= 0.0))
            throw new ArgumentOutOfRangeException(nameof(VolumeLitres));
        return this;
    }
}

/// <summary>Annex-D context: known actual unit count takes precedence; otherwise the virtual route may be used.</summary>
public sealed record H5056DwellingUnitContext(
    int? ActualDwellingUnits,
    bool AllowVirtualUnitCountWhenActualMissing = true,
    double VirtualUnitReferenceAreaSquareMetres = 125.0)
{
    public H5056DwellingUnitContext Validate()
    {
        if (ActualDwellingUnits.HasValue && ActualDwellingUnits.Value <= 0) throw new ArgumentOutOfRangeException(nameof(ActualDwellingUnits));
        if (!double.IsFinite(VirtualUnitReferenceAreaSquareMetres) || VirtualUnitReferenceAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(VirtualUnitReferenceAreaSquareMetres));
        return this;
    }
}

/// <summary>H 5056-1 Eq. (197) physical PV peak-power partition.</summary>
public sealed record H5056PhotovoltaicPeakPowerPartition(
    double SolargebotPeakPowerKilowatts,
    double CompensationPeakPowerKilowatts,
    double OptimizationPeakPowerKilowatts)
{
    public double TotalPeakPowerKilowatts => SolargebotPeakPowerKilowatts + CompensationPeakPowerKilowatts + OptimizationPeakPowerKilowatts;
    public bool HasSolargebot => SolargebotPeakPowerKilowatts > 0.0;

    public H5056PhotovoltaicPeakPowerPartition Validate()
    {
        foreach (var value in new[] { SolargebotPeakPowerKilowatts, CompensationPeakPowerKilowatts, OptimizationPeakPowerKilowatts })
            if (!double.IsFinite(value) || value < 0.0) throw new ArgumentOutOfRangeException(nameof(H5056PhotovoltaicPeakPowerPartition), "PV peak-power partitions must be finite and >= 0 kWp.");
        if (TotalPeakPowerKilowatts <= 0.0) throw new ArgumentOutOfRangeException(nameof(H5056PhotovoltaicPeakPowerPartition), "At least one PV partition must be positive.");
        return this;
    }
}

/// <summary>Canonical monthly §12 ledger boundary. It is materialized numerically in Phase 5.7.</summary>
public sealed record H5056PhotovoltaicAllocationLedger(
    MonthlyValues<EnergyKWh> GrossSolargebot,
    MonthlyValues<EnergyKWh> GrossCompensation,
    MonthlyValues<EnergyKWh> GrossOptimization,
    MonthlyValues<EnergyKWh> AdmissibleDirectUse,
    MonthlyValues<EnergyKWh> StorageCharge,
    MonthlyValues<EnergyKWh> StorageDischarge,
    MonthlyValues<EnergyKWh> Export,
    H5056SourceReadiness Readiness);

/// <summary>Future Annex-A surface association; arithmetic remains deliberately untouched in Phase 5.1.</summary>
public sealed record H5056SurfaceHeatingEnvelopeAssociation(
    ZoneId ZoneId,
    IReadOnlyList<string> BoundaryElementIds,
    string SurfaceHeatingTypeId,
    string SourceId);

/// <summary>Canonical §18 selector required to resolve fuel/type/year/power table rows without heuristics.</summary>
public enum H5056DistrictSupplyClass { NonRenewable, Renewable, Chp }

/// <summary>Installed boiler facts, independent of the service preset and construction year.
/// No validation outputs are accepted. Burner age describes that component, not the boiler.</summary>
public sealed record H5056PhysicalBoilerInstallation(H5056BoilerPlacement Placement, bool Modulating,
    H5056AuxiliaryBurnerFanType BurnerFanType, H5056AuxiliaryComponentAge? BurnerFanAge, string SourceId)
{
    public H5056PhysicalBoilerInstallation Validate(H5056GeneratorClassification generator)
    {
        if (!generator.IndependentProductionGenerator || generator.GeneratorKind is not (H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler) ||
            !generator.Section18BoilerFamily.HasValue || !Enum.IsDefined(Placement) || !Enum.IsDefined(BurnerFanType) ||
            string.IsNullOrWhiteSpace(SourceId) || (BurnerFanAge.HasValue && !Enum.IsDefined(BurnerFanAge.Value)) ||
            (BurnerFanType == H5056AuxiliaryBurnerFanType.None) == BurnerFanAge.HasValue ||
            (BurnerFanType == H5056AuxiliaryBurnerFanType.GasOrOil && generator.Fuel is not (H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil)) ||
            (BurnerFanType == H5056AuxiliaryBurnerFanType.SolidFuel && generator.Fuel is not (H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips)) ||
            (Modulating && generator.Section18BoilerFamily == H5056Section18BoilerFamily.SolidHandFed))
            throw new InvalidOperationException("EAW-H5056-BOILER-INSTALLATION: incompatible or incomplete physical boiler installation facts.");
        return this;
    }
}

public sealed record H5056GeneratorClassification(
    H5056GeneratorKind GeneratorKind,
    H5056EnergyCarrier Fuel,
    string GeneratorTypeId,
    string? YearClassId,
    double? NominalPowerKilowatts)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056DistrictSupplyClass? DistrictSupplyClass { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PhysicalBoilerInstallation? BoilerInstallation { get; init; }
    /// <summary>Optional source-exact §18 selector for a conventional boiler.</summary>
    public H5056Section18BoilerSelector? Section18BoilerSelector { get; init; }
    /// <summary>
    /// Generic production boiler family.  Unlike H5056HeatingDhwPreset this describes the
    /// generator itself and is therefore independent from the H5056-2 building-family fixture.
    /// </summary>
    public H5056Section18BoilerFamily? Section18BoilerFamily { get; init; }
    public int? ConstructionYear { get; init; }
    /// <summary>Generic electrical heat-pump source/sink family when GeneratorKind=HeatPump.</summary>
    public H5056HeatPumpSourceSinkFamily? HeatPumpSourceSinkFamily { get; init; }
    /// <summary>
    /// True when the standard authoring surface intentionally lets the solver derive a
    /// per-zone nominal power from the calculated service load.  This is an engineering
    /// sizing assumption and is reported separately from the normative efficiency equations.
    /// </summary>
    public bool AutomaticNominalPower { get; init; }
    /// <summary>
    /// Separates the production generator from the H5056-2 service-topology fixture carried by
    /// Preset.  When true, emission/distribution/DHW topology still comes from the zone-family
    /// baseline while generation is resolved exclusively from this classification.
    /// </summary>
    public bool IndependentProductionGenerator { get; init; }
}

/// <summary>
/// Optional project-specific H 5056 inputs. Null means use the H 5056-1 default associated with the
/// selected physical configuration. This is intentionally a typed engineering contract rather than JSON.
/// </summary>
public sealed record H5056SystemOverrides(
    double? NominalHeatingPowerKilowatts = null,
    double? NominalDhwPowerKilowatts = null,
    double? HeatingFlowTemperatureCelsius = null,
    double? HeatingReturnTemperatureCelsius = null,
    double? DhwMeanTemperatureCelsius = null,
    double? GeneratorEfficiencyAtFullLoad = null,
    double? GeneratorEfficiencyAtPartLoad = null,
    double? StandbyLossFraction = null,
    double? HeatPumpTestCop = null,
    double? HeatPumpThermodynamicQualityFactor = null,
    double? HeatPumpBivalenceTemperatureCelsius = null,
    double? SolarCollectorAreaSquareMetres = null,
    double? SolarOpticalEfficiency = null,
    double? SolarLossCoefficientWattsPerSquareMetreKelvin = null,
    double? PvSystemPerformanceRatio = null,
    double? ElectricalStorageCapacityKilowattHours = null,
    double? ElectricalStorageRoundTripEfficiency = null,
    double? ChpThermalEfficiency = null,
    double? ChpElectricalEfficiency = null,
    H5056HeatPumpConstructionPeriod? HeatPumpConstructionPeriod = null);

/// <summary>One H 5056 heating/DHW system definition assigned to one EAW use zone.</summary>
/// <summary>Source-backed single-generator identity frozen in Zone Manager. This is provenance,
/// never a request to replace an H5056 calculated carrier amount. Multi-generator systems
/// must emit measured/calculated per-generator allocations before they can claim an identity.</summary>
public sealed record H5056NativeGeneratorIdentity(
    string SystemId, string GeneratorId, ZoneId ZoneId,
    H5056GeneratorKind Kind, H5056EnergyCarrier Carrier,
    bool ServesHeating, bool ServesDhw, string Source)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SystemId) || string.IsNullOrWhiteSpace(GeneratorId) ||
            string.IsNullOrWhiteSpace(ZoneId.Value) ||
            (!ServesHeating && !ServesDhw) ||
            !Source.StartsWith("ZONE_MANAGER:", StringComparison.Ordinal))
            throw new InvalidOperationException("EN4-6A4-100: source-exact canonical generator identity required");
    }
}

public sealed record H5056HeatingDhwDefinition(
    ZoneId ZoneId,
    H5056HeatingDhwPreset Preset,
    string SourceId,
    H5056SystemOverrides? Overrides = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PhysicalHeatPumpServices? PhysicalHeatPumpServices { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056DirectEquipmentRows? DirectEquipmentRows { get; init; }
    // Runtime geometry released by a checked physical declaration. Never
    // deserialize a qualification or copy it to a new reference definition.
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056PhysicalPipeLengths.LocalBranches? OperatingBranches {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056CombinedBoilerOperation? BoilerOperation {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedReferenceEquipment.ReferenceHeatPumpRating? ReferenceCapacityRating {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedReferenceEquipment.OwnedWaterRecovery? SelectedWaterRecovery {get;internal init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056SolarDhwCircuit? SolarDhwCircuit { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056ChpPhysicalDispatch.HeatLed? Cogeneration {get;init;}

    public H5056HeatingDhwDefinition WithoutInstalledBoilerOperation()
        =>BoilerOperation is null?this:this with {BoilerOperation=null};
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056AnnexCProjectPlant? AnnexCProjectPlant { get; init; }
    // Runtime source authority is deliberately not reconstructible from a
    // serialized reference receipt or an installed-equipment preset.
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056ReferenceAuxiliaryOwnership.AttributeAuthority? ReferenceAuxiliaryAuthority {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056ReferenceAuxiliaryOwnership.AgeStudy? ReferenceAgeStudy {get;init;}
    // Reference-only provenance: the actual fixture supplies only unspecified attributes, not its devices.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eActualAuxiliaryPreset"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eActualAuxiliaryPreset")] public H5056HeatingDhwPreset? ActualAuxiliaryPreset { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDistrictHeatingExchangerRatingKw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDistrictHeatingExchangerRatingKw")] public double? DistrictHeatingExchangerRatingKw { get; init; }
    public H5056DwellingUnitContext? DwellingUnitContext { get; init; }
    public H5056HeatingEmissionAuthoringDefinition? HeatingEmissionAuthoring { get; init; }
    public H5056HeatingDistributionAuthoringDefinition? HeatingDistributionAuthoring { get; init; }
    public H5056HeatingStorageAuthoringDefinition? HeatingStorageAuthoring { get; init; }
    public IReadOnlyList<H5056StorageTopologyDescriptor> StorageTopology { get; init; } = Array.Empty<H5056StorageTopologyDescriptor>();
    public H5056PhotovoltaicPeakPowerPartition? PhotovoltaicPeakPowerPartition { get; init; }
    public IReadOnlyList<H5056SurfaceHeatingEnvelopeAssociation> SurfaceHeatingEnvelopeAssociations { get; init; } = Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>();
    public H5056GeneratorClassification? GeneratorClassification { get; init; }
    public H5056NativeGeneratorIdentity? NativeGeneratorIdentity { get; init; }
    /// <summary>Actual project DHW equipment, independent of the H5056-2 service fixture.
    /// The same typed row is used before and after the B8110 heat balance.</summary>
    public H5056DhwPhysicalTopology? DhwTopology { get; init; }
    /// <summary>Explicit actual P_TW,KN; not inferred from generic combined power or reference fixtures.</summary>
    public H5056ActualDhwServiceRating? ActualDhwServiceRating { get; init; }
    /// <summary>Independently declared heating service P_H,KN, not combined generator power.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056ActualHeatingServiceRating? ActualHeatingServiceRating { get; init; }
    /// <summary>Internal national reference-scenario coefficient selection; never an installed equipment passport.</summary>
    public bool UseOibReferenceBoilerCoefficients { get; init; }

    /// <summary>Frozen evidence that each national storage-loss vector belongs to exactly one physical tank.</summary>
    public H5056SolarStorageLossOwnership? SolarStorageLossOwnership { get; init; }
    /// <summary>
    /// Integration-only resolution for an H 5050 reference/allowable state in which the monthly
    /// building demand is positive although the independently climate-derived H 5056 heating-period
    /// fraction is zero. It is never enabled by the ordinary H 5056 production API.
    /// </summary>
    public bool ReconcilePositiveH5050DemandWithZeroHeatingFraction { get; init; }
}

/// <summary>Transparent decomposition of recoverable DHW losses used by H 5056-1 equation (21).</summary>
public sealed record H5056RecoverableDhwBreakdown(
    double ReferenceFloorAreaSquareMetres,
    double EmissionControlEquivalentPowerWatts,
    double BranchLineEquivalentPowerWatts,
    double ConditionedDistributionAndRiserEquivalentPowerWatts,
    double StorageRecoverableAnnualKilowattHours,
    double TotalRecoverableEquivalentPowerWatts,
    double DhwMeanTemperatureCelsius,
    double OperatingHoursPerUsageDay,
    string PipeInsulationClass,
    string BranchPipeMaterial,
    double BranchPipeHeatEmissionWattsPerMetre,
    double PipeHeatEmissionWattsPerMetreKelvin,
    double ConditionedPipeEquivalentLengthFactor)
{
    public H5056DhwPipeSourceReceipt? DistributionPipeSource { get; init; }
    public H5056DhwPipeSourceReceipt? RiserPipeSource { get; init; }
    public string PipeSourceOwnership { get; init; } = "Legacy aggregate; no individual pipe source receipt";
}

public sealed record H5056DhwPipeSourceReceipt(H5056PipeInsulationRatio Insulation,
    H5056PipeLocation Location, double HeatEmissionWattsPerMetreKelvin, double EquivalentLengthFactor,
    string Source, bool ProjectTopologyDeclaredAndValidated);


/// <summary>
/// H 5056 data that must exist before the B 8110 building heat balance: useful DHW demand according
/// to equation (8) and recoverable DHW-system losses according to equation (21).
/// </summary>
public sealed record H5056ZonePreBalanceResult(
    ZoneId ZoneId,
    UsageProfileId UsageProfileId,
    H5056HeatingDhwPreset Preset,
    double GrossFloorAreaSquareMetres,
    double ReferenceFloorAreaSquareMetres,
    MonthlyValues<EnergyKWh> UsefulDhwHeatDemandKilowattHours,
    MonthlyValues<EnergyKWh> RecoverableDhwLossesKilowattHours,
    H5056RecoverableDhwBreakdown RecoverableDhwBreakdown,
    string SourceId)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056CoupledPlant.WaterDispatch? LocalWater { get; internal init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056SharedReferenceEquipment.OwnedWaterRecovery? SelectedWaterRecovery {get;internal init;}
    // Physical pre-balance losses and their breakdown remain intact; only
    // building-facing thermal operands use the selected service owner.
    [System.Text.Json.Serialization.JsonIgnore]
    public MonthlyValues<EnergyKWh> BuildingDhwRecovery => SelectedWaterRecovery?.Values ?? RecoverableDhwLossesKilowattHours;
    public double AnnualUsefulDhwHeatDemandKilowattHours => UsefulDhwHeatDemandKilowattHours.AnnualSum;
    public double AnnualRecoverableDhwLossesKilowattHours => RecoverableDhwLossesKilowattHours.AnnualSum;
}

public sealed record H5056DhwPreBalanceResult(
    IReadOnlyList<H5056ZonePreBalanceResult> Zones,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
    public double AnnualUsefulDhwHeatDemandKilowattHours => Zones.Sum(x => x.AnnualUsefulDhwHeatDemandKilowattHours);
    public double AnnualRecoverableDhwLossesKilowattHours => Zones.Sum(x => x.AnnualRecoverableDhwLossesKilowattHours);
}

/// <summary>Monthly system-loss ledger used internally by H 5056-1 sections 7 to 16.</summary>
public sealed record H5056MonthlySystemLedger(
    MonthlyValues<EnergyKWh> DhwEmissionLosses,
    MonthlyValues<EnergyKWh> DhwDistributionLosses,
    MonthlyValues<EnergyKWh> DhwStorageLosses,
    MonthlyValues<EnergyKWh> DhwGenerationLosses,
    MonthlyValues<EnergyKWh> HeatingEmissionLosses,
    MonthlyValues<EnergyKWh> HeatingDistributionLosses,
    MonthlyValues<EnergyKWh> HeatingStorageLosses,
    MonthlyValues<EnergyKWh> HeatingGenerationLosses,
    MonthlyValues<EnergyKWh> HeatPumpEnvironmentalYieldHeating,
    MonthlyValues<EnergyKWh> HeatPumpEnvironmentalYieldDhw,
    MonthlyValues<EnergyKWh> GenerationFinalEnergyElectricityHeating,
    MonthlyValues<EnergyKWh> GenerationFinalEnergyElectricityDhw,
    MonthlyValues<EnergyKWh> GenerationFinalEnergyGaseousHeating,
    MonthlyValues<EnergyKWh> GenerationFinalEnergyGaseousDhw,
    MonthlyValues<EnergyKWh> GenerationFinalEnergySolidBiogenicHeating,
    MonthlyValues<EnergyKWh> GenerationFinalEnergySolidBiogenicDhw,
    MonthlyValues<EnergyKWh> SolarThermalYieldHeating,
    MonthlyValues<EnergyKWh> SolarThermalYieldDhw,
    MonthlyValues<EnergyKWh> AuxiliaryEnergyHeating,
    MonthlyValues<EnergyKWh> AuxiliaryEnergyDhw,
    MonthlyValues<EnergyKWh> PhotovoltaicGrossYield,
    MonthlyValues<EnergyKWh>? PhotovoltaicUsableYield,
    MonthlyValues<EnergyKWh> ChpElectricalYield,
    MonthlyValues<EnergyKWh> HumidificationFinalEnergy)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056ChpPhysicalDispatch.Receipt>? HeatLedMonths {get;init;}
    /// <summary>
    /// Provenance-preserving subset of AuxiliaryEnergyHeating originating from H 5057 Eq. (244)
    /// fan electricity. It remains part of QHEB/HTEB, but H 5050 can present it under the
    /// Ventilation service instead of relabelling it as a heating/DHW system auxiliary.
    /// </summary>
    public MonthlyValues<EnergyKWh> VentilationFanAuxiliaryElectricity { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingLosses { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingRecoverableLosses { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingDirectSupply { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingIndirectSupply { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> FrostProtectionFinalEnergyElectricity { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public bool AirHeatingSourceClosed { get; init; } = true;
    public string AirHeatingSourceNote { get; init; } = string.Empty;
    public MonthlyValues<EnergyKWh> HumidificationFinalEnergyElectricity { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> HumidificationFinalEnergyGaseousFossil { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> HumidificationFinalEnergyLiquidFossil { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> HumidificationFinalEnergyDistrictSteam { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public bool HumidificationSourceClosed { get; init; } = true;
    public string HumidificationSourceNote { get; init; } = string.Empty;
    public MonthlyValues<EnergyKWh> GenerationFinalEnergyHydrogenHeating { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> GenerationFinalEnergyHydrogenDhw { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> GenerationFinalEnergyLiquidFossilHeating { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> GenerationFinalEnergyLiquidFossilDhw { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> PhotovoltaicDirectUse { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> PhotovoltaicStorageDischarge { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> PhotovoltaicExport { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public bool ElectricalStoragePresent { get; init; }
    public bool ElectricalStorageParametersSourceClosed { get; init; }
    public string RenewableRouteProfileId { get; init; } = string.Empty;
    public string RenewableRouteSourceNote { get; init; } = string.Empty;
    public H5056PhotovoltaicAllocationLedger? PhotovoltaicAllocation { get; init; }
}



public enum H5056HeatingCircuitMonthSourceStatus
{
    NotApplicableNoHydronicCircuit,
    LegacyProxyOutsideTypedPresetSet,
    SourceExactConstantCircuitEq7,
    SourceExactSlidingCircuitEq2To6,
    SourceExactEq5ZeroWithPositiveH5050HeatingDemand,
    SourceExactEq5PositiveWithZeroH5050HeatingDemand,
}

public enum H5056HeatingBoundaryIdentifierBinding
{
    NotApplicable,

    /// <summary>
    /// H 5056-1 Table 1 reserves theta_gr for Heizgrenztemperatur and defines theta_ed as
    /// outdoor temperature, while section 5.3 prose and Eq. (5)/(6) print theta_ed for the
    /// calculated heating-boundary temperature. The executable quantity is the Eq. (6) result;
    /// the semantic symbol is theta_gr. Renaming the identifier does not change arithmetic.
    /// </summary>
    Eq6PrintedThetaEdSemanticallyThetaGr,
}

public sealed record H5056HeatingBoundaryIdentifierDiagnostics(
    H5056HeatingBoundaryIdentifierBinding Binding,
    string PrintedEquationSymbol,
    string SemanticSymbol,
    double PrintedEq6TemperatureCelsius,
    double SemanticHeatingBoundaryTemperatureCelsius,
    double IdentityDeltaKelvin,
    string Source);

public static class H5056HeatingCircuitInterpretationProfiles
{
    /// <summary>
    /// Eq. (5) uses the B 8110-5 calendar-month mean outdoor temperature and the Eq. (6)
    /// heating-limit temperature. H 5056-1 does not prescribe division by fH, replacement by
    /// a heating-day mean, or a useful-demand-derived minimum load for partial months.
    /// </summary>
    public const string Eq5CalendarMonthMeanNoFhRescaling =
        "AT2025-H5056-EQ5-CALENDAR-MONTH-MEAN-NO-FH-RESCALING-v1";

    public const string DistrictPartialMonthSourceExact =
        "AT2025-H5056-DISTRICT-PARTIAL-MONTH-EQ2-EQ6-SOURCE-EXACT-v1";

    /// <summary>
    /// NWG Phase-3.16 binding for the H 5056-1 internal identifier collision: Eq. (5)/(6)
    /// print theta_ed, but Table 1 assigns Heizgrenztemperatur to theta_gr. The Eq. (6)
    /// numerical result is retained and exposed under both identifiers with an identity delta.
    /// </summary>
    public const string NwgEq5Eq6ThetaEdPrintedAsThetaGrSemantic =
        "AT2025-H5056-NWG-EQ5-EQ6-THETA-ED-PRINTED-AS-THETA-GR-SEMANTIC-v1";
}

public sealed record H5056HeatingCircuitMonthDiagnostics(
    int MonthNumber,
    string CircuitControlMode,
    double CalendarDays,
    double HeatingDays,
    double HeatingPeriodFraction,
    bool H5050HeatingDemandPositive,
    double MonthlyOutdoorTemperatureCelsius,
    double NormalOutdoorTemperatureCelsius,
    double? HeatingLimitTemperatureCelsius,
    double? HeatingCircuitLoad,
    double? FlowTemperatureCelsius,
    double? ReturnTemperatureCelsius,
    double MeanHeatingCircuitTemperatureCelsius,
    double ConditionedTemperatureDifferenceKelvin,
    double UnconditionedTemperatureDifferenceKelvin,
    double TotalDistributionLossKilowattHours,
    double ConditionedDistributionLossKilowattHours,
    H5056HeatingCircuitMonthSourceStatus SourceStatus)
{
    public H5056HeatingBoundaryIdentifierDiagnostics? HeatingBoundaryIdentifier { get; init; }
    public H5056PipeMonthlyAudit? PipeAudit { get; init; }
}

/// <summary>Eq. 66–70 receipt. Conductance sums include actual resolved lengths and fittings; W/K.</summary>
public sealed record H5056PipeMonthlyAudit(double ConditionedConductanceWattsPerKelvin,
    double UnconditionedConductanceWattsPerKelvin, double DailyOperatingHours,
    double ConditionedRoomTemperatureCelsius, double UnconditionedRoomTemperatureCelsius,
    double ConditionedPipePowerWatts, double UnconditionedPipePowerWatts);

/// <summary>Extensive monthly inputs in kWh; dimensionless factors are not scaled by Annex D.</summary>
public sealed record H5056ServiceBalanceMonth(int Month, double SignedHeatTransfer, double BaseGains,
    double PreBalanceDhwRecovery, double FinalDhwRecovery, double NumericalParameter,
    double HeatingFraction, double HeatingDays, double Utilization, double UsefulDhw,
    double RequiredHeating, double RequiredDhw, double DirectAirHeatingSupply,
    double DhwDistributionAuxiliaryBeforeGeneration, double DhwExchangerAuxiliaryBeforeGeneration,
    double AnnexBAdditionalGenerationHeat, string BoundaryMode);

public sealed record H5056HeatingDistributionDiagnostics(
    H5056HeatingDhwPreset Preset,
    IReadOnlyList<H5056HeatingCircuitMonthDiagnostics> Months,
    bool SourceClosed,
    string InterpretationProfile,
    string Source);

public sealed record H5056FinalBalanceDiagnostics(
    MonthlyValues<EnergyKWh> HeatingComponentKilowattHours,
    MonthlyValues<EnergyKWh> DhwComponentKilowattHours,
    IReadOnlyList<double> HeatingPeriodFractions,
    IReadOnlyList<double> UtilizationFactors,
    MonthlyValues<EnergyKWh> BaseBuildingGainsKilowattHours,
    MonthlyValues<EnergyKWh> RecoverableHeatingLossesKilowattHours,
    MonthlyValues<EnergyKWh> DhwDistributionAuxiliaryRecoveryKilowattHours,
    MonthlyValues<EnergyKWh> DhwHeatExchangerAuxiliaryRecoveryKilowattHours,
    string Source)
{
    public IReadOnlyList<H5056ServiceBalanceMonth>? ServiceBalanceMonths { get; init; }
    public MonthlyValues<EnergyKWh> RecoverableSolarPipeLossesKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingLossesKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> RecoverableAirHeatingLossesKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> UsefulAirHeatingKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> AirHeatingCorrectionKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
}


public sealed record H5056Section17Indicators(
    double SpecificAnnualHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear,
    double SpecificAnnualSpaceHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear,
    double SpecificAnnualDhwTechnologyEnergyDemandKilowattHoursPerSquareMetreYear,
    string Source);

/// <summary>
/// Post-building-balance H 5056 result. Alpha.5 explicitly distinguishes executable H 5056-1
/// source coverage from independent H 5056-2 numerical acceptance.
/// </summary>
/// <summary>Source-verified monthly allocation of one H5056 heating generator inlet.
/// Energy quantities are non-additive: source heat is not purchased final energy,
/// and generator auxiliary is separate from compressor electricity.</summary>
public sealed record H5056PhysicalHeatingGeneratorAllocation(
    string SystemId, string HeatPumpGeneratorId, string? BackupGeneratorId,
    string ZoneId, string? BackupFuelCarrier,
    MonthlyValues<EnergyKWh> HeatPumpDeliveredHeat,
    MonthlyValues<EnergyKWh> BackupDeliveredHeat,
    MonthlyValues<EnergyKWh> CompressorElectricity,
    MonthlyValues<EnergyKWh> HeatPumpEnvironmentalSource,
    MonthlyValues<EnergyKWh> BackupFuel,
    MonthlyValues<EnergyKWh> GeneratorAuxiliaryElectricity,
    MonthlyValues<EnergyKWh> NetHeatingGenerationLoss,
    string Evidence);

/// <summary>Observed existing gate predicate, not independent normative evidence. A null
/// observation is distinct from a satisfied source predicate; legacy optional absence may pass.</summary>
public sealed record H5056ComponentSourceReceipt(string Component, bool? ObservedPredicate,
    bool ContributesToGate, bool MissingObservationAllowed, string Detail)
{
    public bool GateSatisfied => !ContributesToGate || (ObservedPredicate ?? MissingObservationAllowed);
}

/// <summary>Local H5056 full-system gate only. Later orchestration can downgrade readiness;
/// consumers must use the final Readiness and national admission for statutory decisions.</summary>
public sealed record H5056RuntimeSourceEvidence(string Route, bool ValidationOnly,
    IReadOnlyList<H5056ComponentSourceReceipt> Components)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public H5056CoupledPlant.Inlets? ConnectedInlets {get;init;}
    public bool LocalGateSatisfied => Components.Count > 0 && Components.All(c => c.GateSatisfied);
}

public sealed record H5056ZoneHeatingDhwSystemResult(
    ZoneId ZoneId,
    H5056HeatingDhwPreset Preset,
    MonthlyValues<EnergyKWh> UsefulSpaceHeatingDemandKilowattHours,
    MonthlyValues<EnergyKWh> UsefulDhwHeatDemandKilowattHours,
    MonthlyValues<EnergyKWh> RecoverableDhwLossesKilowattHours,
    MonthlyValues<EnergyKWh> HeatingEnergyDemandKilowattHours,
    MonthlyValues<EnergyKWh> HeatingTechnologyEnergyDemandKilowattHours,
    H5056MonthlySystemLedger Ledger,
    bool CompleteHeatingEnergyDemandCalculated,
    bool ValidationCaseNumericallyAccepted,
    string CoverageNote)
{
    public double AnnualHeatingEnergyDemandKilowattHours => HeatingEnergyDemandKilowattHours.AnnualSum;
    public double AnnualHeatingTechnologyEnergyDemandKilowattHours => HeatingTechnologyEnergyDemandKilowattHours.AnnualSum;

    /// <summary>
    /// Repair8d: genuine annual H5056-1 E–D–S–G result decomposition for result readers.
    /// These are post-calculate kWh/a; do not substitute uncomputed template estimates.
    /// The ledger is a single provenance source for the UI and exported audit report.
    /// </summary>
    public IReadOnlyDictionary<string, double> AnnualEdsGLedgerKilowattHours() =>
        new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["Heating/EmissionLoss"] = Ledger.HeatingEmissionLosses.AnnualSum,
            ["Heating/DistributionLoss"] = Ledger.HeatingDistributionLosses.AnnualSum,
            ["Heating/StorageLoss"] = Ledger.HeatingStorageLosses.AnnualSum,
            ["Heating/GenerationLoss"] = Ledger.HeatingGenerationLosses.AnnualSum,
            ["DHW/EmissionLoss"] = Ledger.DhwEmissionLosses.AnnualSum,
            ["DHW/DistributionLoss"] = Ledger.DhwDistributionLosses.AnnualSum,
            ["DHW/StorageLoss"] = Ledger.DhwStorageLosses.AnnualSum,
            ["DHW/GenerationLoss"] = Ledger.DhwGenerationLosses.AnnualSum,
            ["Heating/HP_EnvironmentalYield"] = Ledger.HeatPumpEnvironmentalYieldHeating.AnnualSum,
            ["DHW/HP_EnvironmentalYield"] = Ledger.HeatPumpEnvironmentalYieldDhw.AnnualSum,
            ["Heating/AuxiliaryElectricity"] = Ledger.AuxiliaryEnergyHeating.AnnualSum,
            ["DHW/AuxiliaryElectricity"] = Ledger.AuxiliaryEnergyDhw.AnnualSum,
            ["Heating/ElectricityGeneration"] = Ledger.GenerationFinalEnergyElectricityHeating.AnnualSum,
            ["DHW/ElectricityGeneration"] = Ledger.GenerationFinalEnergyElectricityDhw.AnnualSum,
            ["Heating/GasGeneration"] = Ledger.GenerationFinalEnergyGaseousHeating.AnnualSum,
            ["DHW/GasGeneration"] = Ledger.GenerationFinalEnergyGaseousDhw.AnnualSum,
        };
    /// <summary>Optional unique H5056 generation lineage. This data is preserved from the
    /// frozen source definition and does NOT magically disaggregate bivalent generation.</summary>
    public H5056NativeGeneratorIdentity? NativeGeneratorIdentity { get; init; }
    /// <summary>Authoritative EN48 source actually recomputed within H5056, not an external annotation.</summary>
    public H5056En48NativeGenerationSource? En48NativeGenerationSource { get; init; }
    /// <summary>Stage 6B.5: physically rebased heating sources, not a second dispatch.</summary>
    public H5056PhysicalHeatingGeneratorAllocation? PhysicalHeatingGeneration { get; init; }
    /// <summary>Canonical H5056 Eq.(74) generator inlet, independently available for HP paths without boiler-only loss diagnostics.</summary>
    public MonthlyValues<EnergyKWh>? RequiredHeatingGeneratorInletKilowattHours { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056RuntimeSourceEvidence? RuntimeSourceEvidence { get; init; }
    public H5056SourceReadiness Readiness { get; init; } = new(
        H5056ClosureLevel.Blocked, false, "AT2025-H5056-unresolved", Array.Empty<string>(), "No readiness metadata materialized.");
    public H5056ZoneHeatingPeriodResult? HeatingPeriod { get; init; }
    public IReadOnlyList<H5056ReferenceHeatPumpIntervalReceipt>? ReferenceHeatPumpIntervals { get; init; }
    public IReadOnlyList<H5056CrossClassReceipt>? ReferenceHeatPumpCrossClassCells { get; init; }
    public IReadOnlyList<H5056BivalentJointCell>? BivalentJointCells { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056BivalentMonthlyDispatchReceipt>? BivalentDispatchTrace { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<H5056BivalentBoilerMonthReceipt>? PhysicalBackupMonths {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public H5056PhysicalSecondaryBoiler? PhysicalSecondaryBoiler {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref5wMonths"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref5wMonths")] public IReadOnlyList<HourlyDiagnosticMonth>? HourlyDiagnosticMonths { get; init; }
    public H5056HeatingGenerationDiagnostics? HeatingGeneration { get; init; }
    public H5056DhwLossDiagnostics? DhwLosses { get; init; }
    public H5056AuxiliaryEnergyDiagnostics? AuxiliaryEnergy { get; init; }
    public H5056FinalBalanceDiagnostics? FinalBalance { get; init; }
    public H5056HeatingDistributionDiagnostics? HeatingDistribution { get; init; }
    public H5056HeatingStorageDiagnostics? HeatingStorage { get; init; }
    public H5056AnnexDAggregationDiagnostics? AnnexDAggregation { get; init; }
    public H5056AirHeatingCalculation? AirHeating { get; init; }
    public H5056Section17Indicators? Section17Indicators { get; init; }
    public H5056GeneratorClassification? GeneratorClassification { get; init; }
    public string ExecutionProfileId { get; init; } = H5056ExecutionProfiles.ReconciledProduction.ProfileId;
}

internal sealed class H5056SourceUnavailableException(string message):InvalidOperationException(message) { }

public sealed record H5056HeatingDhwResult(
    H5056DhwPreBalanceResult PreBalance,
    IReadOnlyList<H5056ZoneHeatingDhwSystemResult> Zones,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public H5056HeatingPeriodResult? HeatingPeriods { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ServiceSourceHeld {get;internal init;}
    /// <summary>Physical capacity was exceeded by an otherwise calculable service demand.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool ServiceCapacityHeld {get;internal init;}
    public bool PreBalanceCalculated => PreBalance.IsCalculated;
    public bool CompleteHeatingEnergyDemandCalculated => Zones.Count > 0 && Zones.All(x => x.CompleteHeatingEnergyDemandCalculated);
    public bool H5056_2NumericallyAccepted => Zones.Count > 0 && Zones.All(x => x.ValidationCaseNumericallyAccepted);
    public bool NormativelyClosed => Zones.Count > 0 && Zones.All(x => x.Readiness.NormativelyClosed);
    public H5056ClosureLevel MinimumClosureLevel => Zones.Count == 0 ? H5056ClosureLevel.Blocked : Zones.Min(x => x.Readiness.Level);
}

/// <summary>Engineering duty of one verified modulating boiler serving both
/// heating and water. Resolved on the original rows before mean-unit scaling.
/// No equipment result or reference energy is an operating input.</summary>
public sealed class H5056CombinedBoilerOperation
{
    private readonly H5056HeatingDhwDefinition declaration;
    private H5056CombinedBoilerOperation(H5056HeatingDhwDefinition d)
    {
        declaration=d;
        var machine=d.DirectEquipmentRows!.Generation!;
        RatedKw=machine.NominalPowerPerSystemKilowatts;
        Stored=machine.HasDhwStorage;
        DrawTemperature=Stored?null:H5056DhwLossCatalog.StorageMeanTemperatureCelsius(d.OperatingBranches!.Water);
    }
    public double RatedKw {get;}
    public bool Stored {get;}
    public double? DrawTemperature {get;}
    public string Source=>Stored
        ?"Shared boiler duty: combined charging rating, Table 35 storage bridge and calendar-bound burner. Engineering interpretation open."
        :"Shared boiler duty: no vessel, Table 35 zero bridge and Eq.114 draw temperature. Engineering interpretation open.";

    public static H5056HeatingDhwDefinition Bind(H5056HeatingDhwDefinition d)
    {
        if(d.BoilerOperation is not null)throw new InvalidOperationException("Duplicate shared boiler duty.");
        if(d.DirectEquipmentRows is not {Generation:{Route:H5056HeatingGenerationRoute.CombinedBoiler,
           Fuel:H5056BoilerFuel.Gas or H5056BoilerFuel.Solid,Modulating:true} g,
           Auxiliaries:{HasDhwHeatExchangerChargingPump:false,HasHeatingStorageChargingPump:false,HasOilPump:false} aux,
           Dhw:{} water} rows||!H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(d.Preset)||
           !double.IsFinite(g.NominalPowerPerSystemKilowatts)||g.NominalPowerPerSystemKilowatts<=0||
           aux.BiomassFeedType==H5056AuxiliaryBiomassFeedType.Blower||
           d.GeneratorClassification is not null||d.NativeGeneratorIdentity is not null||d.Overrides is not null||
           d.ActualHeatingServiceRating is not null||d.ActualDhwServiceRating is not null||
           d.DhwTopology is not null||d.HeatingDistributionAuthoring is not null||
           d.HeatingStorageAuthoring is not null||d.HeatingEmissionAuthoring is not null||
           d.StorageTopology.Count!=0||d.SolarStorageLossOwnership is not null||d.PhotovoltaicPeakPowerPartition is not null||
           d.AnnexCProjectPlant is not null||d.PhysicalHeatPumpServices is not null||
           d.UseOibReferenceBoilerCoefficients||d.ReconcilePositiveH5050DemandWithZeroHeatingFraction||
           d.SurfaceHeatingEnvelopeAssociations.Count!=0||g.HasDhwStorage!=aux.HasDhwStorageChargingPump||
           (g.HasDhwStorage?(water.StorageType!=H5056DhwStorageType.IndirectPost1994||g.SystemUnitCount!=1):
              (d.OperatingBranches is null||g.NominalPowerPerSystemKilowatts!=24)))return d;
        rows.RequireProductionSourceRows(d);
        _=H5056AnnexD.InstalledMultiplicity(d);
        return d with {BoilerOperation=new(d)};
    }

    internal void RequireOwner(H5056HeatingDhwDefinition d,double? weight)
    {
        if((d with {BoilerOperation=null})!=declaration||
           (weight??1)!=declaration.DirectEquipmentRows!.Generation!.SystemUnitCount)
            throw new InvalidOperationException("Boiler duty changed owner, equipment, rating or dwelling weight.");
        if(!Stored)H5056ExecutionContext.RequireInstantaneousInstallation(d,weight);
    }

}

internal static class H5056CombinedServiceCalendar
{
    internal static double[] ServiceFractions(H5056ZoneHeatingPeriodResult period,string source)
    {
        if(!period.HeatingDaysSourceClosed||period.Months.Count!=12||
           period.Months.Where((m,i)=>m.MonthNumber!=i+1||m.HeatingDays is null||
               (m.HeatingDays!=0&&m.HeatingDays!=m.CalendarDays)).Any())
            throw new InvalidOperationException("Combined service requires the verified binary operating-day calendar.");
        // Preserve the calculated building period. Only service operation is
        // evaluated over the active month, under the imported convention.
        return H5056ActualReferenceMethod.FullActiveMonth(period.Months,source)
            .Select(m=>m.HeatingFraction!.Value).ToArray();
    }
}
