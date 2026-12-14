using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>
/// Pre-BuildingCreator authoring group. Geometry remains transient Grasshopper/Rhino input;
/// the semantic group name is persisted into BuildingModelSnapshot.ZoneRecord.SourceGroup.
/// </summary>
public sealed record EawExplicitZoneGroup(
    string Name,
    IReadOnlyList<object> Zones,
    IReadOnlyList<string> ZoneKeys)
{
    public int Count => Zones.Count;
    public override string ToString() => $"Zone Group '{Name}' ({Count})";
}

/// <summary>Stable analytical-zone reference used by selection/assignment components.</summary>
public sealed record EawZoneReference(
    string ModelId,
    string ZoneId,
    string Name,
    string BuildingId,
    string StoreyId,
    int StoreyIndex,
    int ComponentIndex,
    string SourceGroup,
    string ExternalKey,
    double FloorAreaSquareMetres,
    double VolumeCubicMetres)
{
    public override string ToString() => $"{Name} [{ZoneId}]";

    public static EawZoneReference From(BuildingModelSnapshot model, ZoneRecord zone, string? displayName = null)
        => new(
            model.ModelId,
            zone.ZoneId,
            displayName ?? ZoneAssignmentNaming.DisplayName(model, zone),
            zone.BuildingId,
            zone.StoreyId,
            zone.LevelIndex,
            zone.ComponentIndex,
            zone.SourceGroup ?? string.Empty,
            zone.ExternalKey ?? string.Empty,
            zone.FloorAreaM2,
            zone.VolumeM3);
}

public static class ZoneAssignmentNaming
{
    public static string DisplayName(BuildingModelSnapshot model, ZoneRecord zone)
    {
        if (!string.IsNullOrWhiteSpace(zone.ExternalKey))
        {
            var externalKey = zone.ExternalKey.Trim();
            var siblings = model.Zones
                .Where(x => string.Equals((x.ExternalKey ?? string.Empty).Trim(), externalKey, StringComparison.Ordinal))
                .OrderBy(x => x.LevelIndex)
                .ThenBy(x => x.ComponentIndex)
                .ThenBy(x => x.ZoneId, StringComparer.Ordinal)
                .ToArray();
            if (siblings.Length <= 1) return externalKey;
            var index = Array.FindIndex(siblings, x => string.Equals(x.ZoneId, zone.ZoneId, StringComparison.Ordinal));
            return $"{externalKey} · Zone {(index < 0 ? zone.ComponentIndex + 1 : index + 1):00}";
        }
        if (!string.IsNullOrWhiteSpace(zone.SourceGroup))
        {
            var siblings = model.Zones
                .Where(x => string.Equals(x.SourceGroup, zone.SourceGroup, StringComparison.Ordinal))
                .OrderBy(x => x.LevelIndex)
                .ThenBy(x => x.ComponentIndex)
                .ThenBy(x => x.ZoneId, StringComparer.Ordinal)
                .ToArray();
            var index = Array.FindIndex(siblings, x => string.Equals(x.ZoneId, zone.ZoneId, StringComparison.Ordinal));
            return $"{zone.SourceGroup} {(index < 0 ? 1 : index + 1):00}";
        }
        return $"Storey {zone.LevelIndex + 1} · Zone {zone.ComponentIndex + 1}";
    }
}

/// <summary>An immutable named set of analytical zones. A set stores IDs, never Brep ownership.</summary>
public sealed record EawZoneSet(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-set", Summary, ValueFingerprint, IsPlaceholder)
{
    public string ModelId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> ZoneIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<EawZoneReference> Zones { get; init; } = Array.Empty<EawZoneReference>();
    public string Source { get; init; } = "USER_SELECTION";
}

/// <summary>
/// Provider-neutral functional-use binding. Spatial membership is owned by ZoneSet; the provider resolves
/// its own profile into the canonical EawUseContextDefinition without any cross-standard translation.
/// </summary>
public sealed record EawZoneUseBinding(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-use-binding", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawZoneSet ZoneSet { get; init; } = new();
    public string FunctionalLabel { get; init; } = string.Empty;
    public string ProviderId { get; init; } = string.Empty;
    public string ProfileId { get; init; } = string.Empty;
    public string? ScenarioId { get; init; }
    public EawUseContextDefinition? IndoorConditions { get; init; }
    public string Provenance { get; init; } = string.Empty;
    public IReadOnlyList<string> Capabilities { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Provider-neutral overlapping technical-system binding. Membership may overlap other system sets.
/// Null service selection means INHERIT (this binding does not participate in that property).
/// Equal-priority disagreement on the same property is fail-closed; explicit Zone Override is a higher layer.
/// </summary>
/// <summary>
/// Explicit editor-side physical composition override layered on top of a source-registered Stage-D
/// service template. The base preset remains the numerical provider identity. These fields are never
/// reverse-engineered into H505x parameters: only typed/canonical capabilities that already exist may
/// consume them. This makes user intent visible without inventing numerical data.
/// </summary>
public sealed record EawPhysicalServiceCustomization(
    string Service,
    string? EmissionTypeId,
    string? DistributionTypeId,
    string? ControlTypeId,
    string Source)
{
    public H5056HeatingCostAccountingType? HeatingAccounting { get; init; }
    public H5056PipeInsulationRatio? HeatingPipeInsulation { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056PipeInsulationRatio? HeatingBranchInsulation { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? HeatingFittingsInsulated { get; init; }
    public double? GeneratorEfficiency { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? NominalGeneratorPowerKilowatts { get; init; }
    public double? MaximumAvailableThermalPowerKilowatts { get; init; }
    public double? HeatPumpQualityFactor { get; init; }
    public double? HeatingStorageLitres { get; init; }
    /// <summary>Storage is disabled until an explicit research hydraulic topology is selected.</summary>
    public string? HourlyStorageMode { get; init; }
    public string? HourlyPhysicalStorageId { get; init; }
    public double? HourlyStorageDensityKgPerL { get; init; }
    public double? HourlyStorageHeatCapacityKwhPerKgKelvin { get; init; }
    public double? HourlyStorageStandbyUaWattsPerKelvin { get; init; }
    public double? HourlyStorageAmbientTemperatureCelsius { get; init; }
    public double? HourlyStorageMinimumTemperatureCelsius { get; init; }
    public double? HourlyStorageMaximumTemperatureCelsius { get; init; }
    public double? HourlyStorageInitialTemperatureCelsius { get; init; }
    public double? HourlyStorageChargeTargetTemperatureCelsius { get; init; }
    public double? HourlyStorageChargeSourceTemperatureCelsius { get; init; }
    public double? HourlyStorageMaximumChargePowerKilowatts { get; init; }
    public double? HourlyStorageMaximumDischargePowerKilowatts { get; init; }
    public double? HourlyStorageExchangerUaWattsPerKelvin { get; init; }
    public double? HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin { get; init; }
    public double? HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin { get; init; }
    // Repair9.4 - separate potable inner tank for explicitly selected tank-in-tank topology.
    public double? HourlyDhwInnerTankLitres { get; init; }
    public double? HourlyDhwInnerDensityKgPerL { get; init; }
    public double? HourlyDhwInnerHeatCapacityKwhPerKgKelvin { get; init; }
    public double? HourlyDhwTankWallUaWattsPerKelvin { get; init; }
    public double? HourlyDhwInnerInitialTemperatureCelsius { get; init; }
    public double? HourlyDhwColdInletCelsius { get; init; }
    public double? HourlyDhwRequiredOutletCelsius { get; init; }
    public string? HourlyDhwAuthored24hDrawLitres { get; init; }

    // Repair8: one project-owned authoring source for both H5056 pipe inputs and
    // the optional post-solve hourly curve. No static values set by Calculate.
    public double? HeatingDistributionLengthMetres { get; init; }
    public double? HeatingRiserLengthMetres { get; init; }
    public double? HeatingBranchLengthMetres { get; init; }
    public double? HourlyIndoorDesignTemperatureCelsius { get; init; }
    public double? HourlyOutdoorDesignTemperatureCelsius { get; init; }
    public double? HourlyHeatingLimitTemperatureCelsius { get; init; }
    public double? HourlyExternalPipeAmbientCelsius { get; init; }
    // Stage 3A: explicit, nullable C.4 authoring; never inferred from H5056 preset or emitter type.
    // Stage 4A: separate normative emission-performance authoring, never C.4 loss input.
    public EawEn15316Part2EmissionAuthoring? En15316Part2Authoring { get; init; }
    public string? En15316C4Mode { get; init; }
    public double? En15316C4NominalPowerKw { get; init; }
    public double? En15316C4NominalMeanWaterToAirDeltaK { get; init; }
    public double? En15316C4NominalWaterDeltaK { get; init; }
    public double? En15316C4Exponent { get; init; }
    public double? En15316C4VolumetricHeatCapacityKwhM3K { get; init; }
    public double? En15316C4MaximumFlowTemperatureC { get; init; }
    public double? En15316C4DesiredOnDutyFraction { get; init; }
    public string? En15316C4HydraulicConnection { get; init; }
    public string? En15316C4RatedPowerScope { get; init; }
    public string? En15316C4Branches { get; init; }
    public string? En15316C4StorageOutletControl { get; init; }
    public string? En15316C4DistributionPlacement { get; init; }
    public double? HeatingDesignSupplyCelsius { get; init; }
    public double? HeatingDesignReturnCelsius { get; init; }
    public H5056PipeLocation? HeatingDistributionLocation { get; init; }
    public H5056PipeLocation? HeatingRiserLocation { get; init; }

    public EawCoolingPhysicalEquipment? CoolingEquipment { get; init; }
    public bool HasOverrides => CoolingEquipment is not null || HeatingAccounting.HasValue || HeatingPipeInsulation.HasValue || HeatingBranchInsulation.HasValue || HeatingFittingsInsulated.HasValue ||
        GeneratorEfficiency.HasValue || NominalGeneratorPowerKilowatts.HasValue || MaximumAvailableThermalPowerKilowatts.HasValue || HeatPumpQualityFactor.HasValue || HeatingStorageLitres.HasValue ||
        !string.IsNullOrWhiteSpace(HourlyStorageMode) || !string.IsNullOrWhiteSpace(HourlyPhysicalStorageId) || HourlyStorageDensityKgPerL.HasValue || HourlyStorageHeatCapacityKwhPerKgKelvin.HasValue || HourlyStorageStandbyUaWattsPerKelvin.HasValue || HourlyStorageAmbientTemperatureCelsius.HasValue || HourlyStorageMinimumTemperatureCelsius.HasValue || HourlyStorageMaximumTemperatureCelsius.HasValue || HourlyStorageInitialTemperatureCelsius.HasValue || HourlyStorageChargeTargetTemperatureCelsius.HasValue || HourlyStorageChargeSourceTemperatureCelsius.HasValue || HourlyStorageMaximumChargePowerKilowatts.HasValue || HourlyStorageMaximumDischargePowerKilowatts.HasValue || HourlyStorageExchangerUaWattsPerKelvin.HasValue || HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin.HasValue || HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin.HasValue || HourlyDhwInnerTankLitres.HasValue || HourlyDhwInnerDensityKgPerL.HasValue || HourlyDhwInnerHeatCapacityKwhPerKgKelvin.HasValue || HourlyDhwTankWallUaWattsPerKelvin.HasValue || HourlyDhwInnerInitialTemperatureCelsius.HasValue || HourlyDhwColdInletCelsius.HasValue || HourlyDhwRequiredOutletCelsius.HasValue || !string.IsNullOrWhiteSpace(HourlyDhwAuthored24hDrawLitres) ||
        HeatingDistributionLengthMetres.HasValue || HeatingRiserLengthMetres.HasValue || HeatingBranchLengthMetres.HasValue ||
        HourlyIndoorDesignTemperatureCelsius.HasValue || HourlyOutdoorDesignTemperatureCelsius.HasValue ||
        HourlyHeatingLimitTemperatureCelsius.HasValue || HourlyExternalPipeAmbientCelsius.HasValue ||
        En15316Part2Authoring is { Mode:"PREPARE" or "HEATING_MONTHLY" } ||
        En15316C4Mode=="ON_OFF" ||
        HeatingDesignSupplyCelsius.HasValue || HeatingDesignReturnCelsius.HasValue ||
        HeatingDistributionLocation.HasValue || HeatingRiserLocation.HasValue ||
        !string.IsNullOrWhiteSpace(EmissionTypeId)
        || !string.IsNullOrWhiteSpace(DistributionTypeId)
        || !string.IsNullOrWhiteSpace(ControlTypeId);

    public string Fingerprint => $"{Service}|{EmissionTypeId ?? "TEMPLATE"}|{DistributionTypeId ?? "TEMPLATE"}|{ControlTypeId ?? "TEMPLATE"}|{HeatingAccounting}|{HeatingPipeInsulation}|{GeneratorEfficiency}|{MaximumAvailableThermalPowerKilowatts}|{HeatPumpQualityFactor}|{HeatingStorageLitres}|{HourlyStorageMode}|{HourlyPhysicalStorageId}|{HourlyStorageDensityKgPerL}|{HourlyStorageHeatCapacityKwhPerKgKelvin}|{HourlyStorageStandbyUaWattsPerKelvin}|{HourlyStorageAmbientTemperatureCelsius}|{HourlyStorageMinimumTemperatureCelsius}|{HourlyStorageMaximumTemperatureCelsius}|{HourlyStorageInitialTemperatureCelsius}|{HourlyStorageChargeTargetTemperatureCelsius}|{HourlyStorageChargeSourceTemperatureCelsius}|{HourlyStorageMaximumChargePowerKilowatts}|{HourlyStorageMaximumDischargePowerKilowatts}|{HourlyStorageExchangerUaWattsPerKelvin}|{HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin}|{HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin}|{HourlyDhwInnerTankLitres}|{HourlyDhwInnerDensityKgPerL}|{HourlyDhwInnerHeatCapacityKwhPerKgKelvin}|{HourlyDhwTankWallUaWattsPerKelvin}|{HourlyDhwInnerInitialTemperatureCelsius}|{HourlyDhwColdInletCelsius}|{HourlyDhwRequiredOutletCelsius}|{HourlyDhwAuthored24hDrawLitres}|{HeatingDistributionLengthMetres}|{HeatingRiserLengthMetres}|{HeatingBranchLengthMetres}|{HourlyIndoorDesignTemperatureCelsius}|{HourlyOutdoorDesignTemperatureCelsius}|{HourlyHeatingLimitTemperatureCelsius}|{HourlyExternalPipeAmbientCelsius}|{HeatingDesignSupplyCelsius}|{HeatingDesignReturnCelsius}|{HeatingDistributionLocation}|{HeatingRiserLocation}|{En15316Part2Authoring?.Fingerprint}|{En15316C4Mode}|{En15316C4NominalPowerKw}|{En15316C4NominalMeanWaterToAirDeltaK}|{En15316C4NominalWaterDeltaK}|{En15316C4Exponent}|{En15316C4VolumetricHeatCapacityKwhM3K}|{En15316C4MaximumFlowTemperatureC}|{En15316C4DesiredOnDutyFraction}|{En15316C4HydraulicConnection}|{En15316C4RatedPowerScope}|{En15316C4Branches}|{En15316C4StorageOutletControl}|{En15316C4DistributionPlacement}|{Source}" + (CoolingEquipment is null ? "" : "|COOLING_EQUIPMENT:"+System.Text.Json.JsonSerializer.Serialize(CoolingEquipment)) + (HeatingBranchInsulation is null ? "" : "|HEATING_BRANCH_INSULATION:"+HeatingBranchInsulation) + (HeatingFittingsInsulated is null ? "" : "|HEATING_FITTINGS_INSULATED:"+HeatingFittingsInsulated) + (NominalGeneratorPowerKilowatts is null ? "" : "|NOMINAL_GENERATOR_KW:"+NominalGeneratorPowerKilowatts.Value.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
}

public sealed record EawVentilationPhysicalCustomization(
    string SystemTypeId,
    string AirflowMode,
    double? DesignAirFlowCubicMetresPerHour,
    double MechanicalCoverageFraction,
    string HeatRecoveryMode,
    double? HeatRecoveryTemperatureEfficiency,
    double? HeatRecoveryMoistureEfficiency,
    string FanDefinitionMode,
    double? SupplySpecificFanPower,
    double? ExtractSpecificFanPower,
    double? SupplyPressureRisePascal,
    double? ExtractPressureRisePascal,
    double? SupplyFanEfficiency,
    double? ExtractFanEfficiency,
    bool? SummerBypassAvailable,
    double GroundHeatExchangerEfficiencyHeating,
    double GroundHeatExchangerEfficiencyCooling,
    string AirTreatmentMode,
    double? HeatingSupplyTemperatureLimitCelsius,
    double? CoolingSupplyTemperatureLimitCelsius,
    string Source)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? NightVentilationAvailable { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HeatRecoveryDuctCorrectionFactor { get; init; }
    public H5057SystemKind? SystemKind { get; init; }
    public H5057HumidifierDefinition? Humidifier { get; init; }
    public H5057AirHeatingDefinition? AirHeating { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanonicalAhuProjection { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057CommonCavCalendar? CommonCavCalendar { get; init; }
    public bool HasOverrides => CommonCavCalendar is not null || HeatRecoveryDuctCorrectionFactor.HasValue || NightVentilationAvailable.HasValue || SystemKind.HasValue || Humidifier is not null || AirHeating is not null || !string.Equals(AirflowMode, "AUTOMATIC", StringComparison.OrdinalIgnoreCase)
        || Math.Abs(MechanicalCoverageFraction - 1.0) > 1e-12
        || !string.Equals(HeatRecoveryMode, "TEMPLATE", StringComparison.OrdinalIgnoreCase)
        || !string.Equals(FanDefinitionMode, "NORMATIVE_SFP", StringComparison.OrdinalIgnoreCase)
        || SummerBypassAvailable.HasValue
        || Math.Abs(GroundHeatExchangerEfficiencyHeating) > 1e-12
        || Math.Abs(GroundHeatExchangerEfficiencyCooling) > 1e-12
        || !string.Equals(AirTreatmentMode, "TEMPLATE", StringComparison.OrdinalIgnoreCase)
        || HeatingSupplyTemperatureLimitCelsius.HasValue
        || CoolingSupplyTemperatureLimitCelsius.HasValue;

    public string Fingerprint => $"VENT|{SystemTypeId}|{AirflowMode}|{DesignAirFlowCubicMetresPerHour}|{MechanicalCoverageFraction:G17}|{HeatRecoveryMode}|{HeatRecoveryTemperatureEfficiency}|{HeatRecoveryMoistureEfficiency}|{FanDefinitionMode}|{SupplySpecificFanPower}|{ExtractSpecificFanPower}|{SupplyPressureRisePascal}|{ExtractPressureRisePascal}|{SupplyFanEfficiency}|{ExtractFanEfficiency}|{SummerBypassAvailable}|{GroundHeatExchangerEfficiencyHeating:G17}|{GroundHeatExchangerEfficiencyCooling:G17}|{AirTreatmentMode}|{HeatingSupplyTemperatureLimitCelsius}|{CoolingSupplyTemperatureLimitCelsius}|{Source}" + (SystemKind is null && Humidifier is null && AirHeating is null ? "" : "|AIR_EQUIPMENT:"+System.Text.Json.JsonSerializer.Serialize(new {SystemKind,Humidifier,AirHeating})) + (HeatRecoveryDuctCorrectionFactor is null ? "" : "|DUCT:"+HeatRecoveryDuctCorrectionFactor.Value.ToString("R",System.Globalization.CultureInfo.InvariantCulture)) + (CanonicalAhuProjection ? "|CANONICAL_AHU_PROJECTION" : "") + (NightVentilationAvailable is null ? "" : "|NIGHT:"+NightVentilationAvailable.Value) + (CommonCavCalendar is null ? "" : "|CAV_CALENDAR:"+System.Text.Json.JsonSerializer.Serialize(CommonCavCalendar));
}

/// <summary>Project-owned DHW service parameters; null fields inherit the registered
/// H5056 source topology. This is an override, not a second calculation engine.
/// Mode: SHARED_HEATING, INDEPENDENT_ELECTRIC, NOT_INSTALLED, or INHERIT.</summary>
public sealed record EawDhwPhysicalCustomization(
    string Mode,
    bool? HasCirculation,
    H5056DhwFittingType? Fitting,
    H5056DhwAccountingType? Accounting,
    H5056PipeLocation? DistributionLocation,
    H5056PipeInsulationRatio? DistributionInsulation,
    double? DistributionLengthMetres,
    double? RiserLengthMetres,
    double? BranchLengthMetres,
    double? CirculationDistributionLengthMetres,
    double? CirculationRiserLengthMetres,
    H5056DhwBranchMaterial? BranchMaterial,
    H5056DhwStorageType? StorageType,
    double? StorageVolumeLitres,
    H5056PipeLocation? StorageLocation,
    bool? StorageConnectionsInsulated,
    string Source)
{
    public bool HasOverrides => Mode != "INHERIT" || HasCirculation.HasValue || Fitting.HasValue ||
        Accounting.HasValue || DistributionLocation.HasValue || DistributionInsulation.HasValue ||
        DistributionLengthMetres.HasValue || RiserLengthMetres.HasValue || BranchLengthMetres.HasValue ||
        CirculationDistributionLengthMetres.HasValue || CirculationRiserLengthMetres.HasValue ||
        BranchMaterial.HasValue || StorageType.HasValue || StorageVolumeLitres.HasValue ||
        StorageLocation.HasValue || StorageConnectionsInsulated.HasValue;

    public H5056DhwLossInput Apply(H5056DhwLossInput source)
    {
        if (Mode is not ("INHERIT" or "SHARED_HEATING" or "INDEPENDENT_ELECTRIC" or "NOT_INSTALLED"))
            throw new InvalidOperationException($"EAW-DHW-R10-MODE: unsupported DHW mode '{Mode}'.");
        var row = source with
        {
            HasCirculation = HasCirculation ?? source.HasCirculation,
            FittingType = Fitting ?? source.FittingType,
            AccountingType = Accounting ?? source.AccountingType,
            DistributionLocation = DistributionLocation ?? source.DistributionLocation,
            DistributionInsulation = DistributionInsulation ?? source.DistributionInsulation,
            RiserLocation = DistributionLocation ?? source.RiserLocation,
            RiserInsulation = DistributionInsulation ?? source.RiserInsulation,
            DistributionLengthMetres = DistributionLengthMetres ?? source.DistributionLengthMetres,
            RiserLengthMetres = RiserLengthMetres ?? source.RiserLengthMetres,
            BranchLengthMetres = BranchLengthMetres ?? source.BranchLengthMetres,
            CirculationDistributionLengthMetres = CirculationDistributionLengthMetres ?? source.CirculationDistributionLengthMetres,
            CirculationRiserLengthMetres = CirculationRiserLengthMetres ?? source.CirculationRiserLengthMetres,
            BranchMaterial = BranchMaterial ?? source.BranchMaterial,
            StorageType = StorageType ?? source.StorageType,
            StorageVolumeLitres = StorageVolumeLitres ?? source.StorageVolumeLitres,
            StorageLocation = StorageLocation ?? source.StorageLocation,
            StorageConnectionsInsulated = StorageConnectionsInsulated ?? source.StorageConnectionsInsulated,
            SourceTranscribed = false,
            ProjectDeclaredAndValidated = true,
            Source = source.Source + "; explicit Zone Manager DHW authoring: " + Source,
        };
        _ = new H5056DhwPhysicalTopology(row,
            Mode == "INDEPENDENT_ELECTRIC" ? H5056DhwGeneratorConnection.IndependentDirectElectric
                : H5056DhwGeneratorConnection.SharedHeatingGenerator,
            "PREVALIDATION-OWNER", Source).Validate();
        if (row.StorageType == H5056DhwStorageType.None && StorageVolumeLitres is > 0)
            throw new InvalidOperationException("EAW-DHW-R10-STORAGE: storage volume requires a DHW storage type.");
        return row;
    }
}

public sealed record EawZoneSystemBinding(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-system-binding", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawZoneSet ZoneSet { get; init; } = new();
    public string SystemLabel { get; init; } = string.Empty;
    /// <summary>Persistent ID independent of the visible System Set name; legacy bindings retain a deterministic fallback.</summary>
    public string SystemSetId { get; init; } = string.Empty;
    public EawZoneServiceSelection? Heating { get; init; }
    public EawZoneServiceSelection? Cooling { get; init; }
    public EawZoneServiceSelection? Ventilation { get; init; }
    /// <summary>Reserved for independent DHW/Lighting authoring; currently provider-owned and not numerically rebound.</summary>
    public EawZoneServiceSelection? Dhw { get; init; }
    public EawDhwPhysicalCustomization? DhwPhysical { get; init; }
    public EawLightingDefinitionTemplate? Lighting { get; init; }
    public EawPhysicalServiceCustomization? HeatingPhysical { get; init; }
    public EawPhysicalServiceCustomization? CoolingPhysical { get; init; }
    public EawVentilationPhysicalCustomization? VentilationPhysical { get; init; }
    public int Priority { get; init; }
    public string Provenance { get; init; } = "ZONE_MANAGER_SYSTEM_SET";
}

/// <summary>One service-layer override. Null means inherit, NOT_INSTALLED is explicit.</summary>
public sealed record EawZoneServiceSelection(
    string Service,
    EawSubsystemAuthoringMode Mode,
    string? PresetId,
    EawContractValue? CustomContract,
    string Source)
{
    public string Signature => Mode switch
    {
        EawSubsystemAuthoringMode.NotInstalled => $"{Service}:NOT_INSTALLED",
        EawSubsystemAuthoringMode.PresetReference => $"{Service}:PRESET:{PresetId}",
        EawSubsystemAuthoringMode.Custom => $"{Service}:CUSTOM:{CustomContract?.ValueFingerprint}",
        _ => $"{Service}:UNKNOWN"
    };
}

/// <summary>
/// Sparse override: only connected properties participate. Overlapping sets are valid when they
/// touch different properties. Same-property overlap at the same priority with different values is fail-closed.
/// </summary>
public sealed record EawZoneOverride(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-override", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawZoneSet Target { get; init; } = new();
    public EawUseContextDefinition? IndoorConditions { get; init; }
    public EawZoneServiceSelection? Heating { get; init; }
    public EawZoneServiceSelection? Cooling { get; init; }
    public EawZoneServiceSelection? Ventilation { get; init; }
    public EawLightingDefinitionTemplate? Lighting { get; init; }
    public int Priority { get; init; }
    public bool Enabled { get; init; } = true;
}

public sealed record EawZoneAssignmentRow(
    string ZoneId,
    string ZoneName,
    string BuildingId,
    int StoreyIndex,
    string SourceGroup,
    string UseProfileId,
    string Heating,
    string Cooling,
    string Ventilation,
    string Lighting,
    string UseSource,
    string HeatingSource,
    string CoolingSource,
    string VentilationSource,
    string LightingSource);

/// <summary>
/// R7G R3: one canonical zone-side HVAC ceiling per service. An absent rated
/// emitter power is a non-binding 1 MW numerical limit if the service is installed;
/// Not installed = 0 W. Legacy source strings remain for old .gh snapshots.
/// </summary>
public sealed record EawZoneHvacLimit(string ZoneId,
    double? HeatingEmitterCapWatts,double? CoolingEmitterCapWatts,
    string HeatingCapSource,string CoolingCapSource)
{
    // Explicit installation state prevents a stale accepted typed subsystem
    // from overturning the current Zone Manager selection.
    public bool? HeatingInstalled { get; init; }
    public bool? CoolingInstalled { get; init; }
}

/// <summary>Resolved authoring map used by Zone Manager and audit output.</summary>
public sealed record EawZoneAssignmentPlan(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-assignment-plan", Summary, ValueFingerprint, IsPlaceholder)
{
    /// <summary>Optional source-authored, non-statutory HEB study; preserved independently of installed systems.</summary>
    public IVANCALC.Eaw.Orchestration.EawHebStudy? HebStudy {get;init;}
    /// <summary>Source-owned installed catalog equipment and climate inputs, not an output-state selection.</summary>
    public IVANCALC.Eaw.Orchestration.H5056InstalledCatalogInputs? InstalledCatalogInputs {get;init;}
    /// <summary>REF9D typed physical source; no external preset or case selector.</summary>
    public IVANCALC.Eaw.Orchestration.H5056InstalledPhysicalSelection? InstalledPhysicalSelection {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050T59ApSelection? InstalledT59ApSelection {get;init;}


    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5056SharedMonthlyPlan? SharedMonthlyPlan {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050OrdinaryDistrictProduction.Evidence? OrdinaryDistrictEvidence {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? OrdinaryDistrictEvidenceHold {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5056IndependentMonthlyPlantGroups? IndependentMonthlyPlantGroups {get;init;}

    // Separate, non-admitted R7F2 authoring evidence; never used as accepted physical source.
    [global::System.Text.Json.Serialization.JsonPropertyName("R7F2Authoring"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7F2Authoring")] public IVANCALC.Eaw.Grasshopper.Runtime.MultiEmitterAuthoring.Graph? MultiEmitterGraph { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7F2Projection"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7F2Projection")] public IVANCALC.Eaw.Grasshopper.Runtime.MultiEmitterAuthoring.Projection? MultiEmitterProjection { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7F2AuthoringFingerprint"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7F2AuthoringFingerprint")] public string? MultiEmitterFingerprint { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7F3Admission"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7F3Admission")] public IVANCALC.Eaw.Grasshopper.Runtime.EquipmentAdmission.Snapshot? EquipmentAdmissionSnapshot { get; init; }
    /// <summary>Legacy flag retained for document compatibility; R7G R3 always
    /// resolves installed capacity and never branches by this flag.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("R7GActualHourlyRequested"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7GActualHourlyRequested")] public bool LegacyActualHourlyRequested { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7GZoneLimits"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7GZoneLimits")] public IReadOnlyDictionary<string,EawZoneHvacLimit> ZoneHvacLimits { get; init; }
        = new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal);
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref14c4AirAllocations"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref14c4AirAllocations")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.OrdinaryTerminals.AirAllocation>? AirTerminalAllocations {get;init;}
    // Explicit effective default DHW choice, captured before per-zone H/C/V selection removes StageDSelections.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b3DefaultDhwMode"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b3DefaultDhwMode")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? DefaultDhwServiceMode {get;init;}
    // Original normative partitions retained separately from the HF1F hourly physical view.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf1fNormativeCoolingPartitions"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf1fNormativeCoolingPartitions")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EawCoolingSystem>? NormativeCoolingPartitions {get;init;}
    public string ModelId { get; init; } = string.Empty;
    public IReadOnlyList<EawZoneAssignmentRow> Rows { get; init; } = Array.Empty<EawZoneAssignmentRow>();
    public IReadOnlyDictionary<string, EawUseContextDefinition> IndoorConditionsByZoneId { get; init; }
        = new Dictionary<string, EawUseContextDefinition>(StringComparer.Ordinal);
    /// <summary>Calculation-ready, Stage-G resolved technical systems for this exact Building Model.</summary>
    public EawBuildingSystems? Systems { get; init; }
    /// <summary>
    /// Phase 7.23.3 canonical authoring/ownership projection. H505x remains the authoritative numerical
    /// provider; this seam describes Zone -> Emission -> Circuit -> Plant ownership without rewiring Calculate.
    /// </summary>
    public EawTechnicalSystemProductionResolution? CanonicalTechnicalSystems { get; init; }
    /// <summary>R7H1 read-only building/zone ownership view over CanonicalTechnicalSystems; no duplicated equipment.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("R7HBuildingOwnership"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7HBuildingOwnership")] public EawBuildingOwnershipView? BuildingOwnershipView { get; init; }
    /// <summary>Phase 7.23.4 lossless typed H5056/H5057/H5058 authoring snapshot bound to canonical node IDs.</summary>
    public EawH505xCompleteSystemAuthoringModel? H505xCompleteAuthoring { get; init; }
    /// <summary>Phase 7.23.5 editor-facing Emission/Circuit/Plant/Generator graph and explicit connections.</summary>
    public EawPhysicalSystemEditorModel? PhysicalSystemEditor { get; init; }
    /// <summary>Phase 7.23.6 canonical-first capability gate and numerical H505x projection.</summary>
    public EawCanonicalH505xNumericalAdapterResult? CanonicalH505xNumericalAdapter { get; init; }
    /// <summary>Phase 7.23.9 immutable template catalog plus project-owned instantiated physical systems.</summary>
    public EawPhysicalSystemLibrary? PhysicalSystemLibrary { get; init; }
    /// <summary>Immutable statically resolved H505x physical values; authoring -> Calculate only.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.EawStaticPhysicalSystemSnapshot? StaticPhysicalSystemSnapshot { get; init; }
}
