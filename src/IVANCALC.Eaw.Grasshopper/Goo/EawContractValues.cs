using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public abstract record EawContractValue(
    string ContractTypeId,
    string Summary,
    string ValueFingerprint,
    bool IsPlaceholder);

public sealed record EawDiagnosticEntry(
    string Code,
    string Severity,
    string Message,
    string? ObjectId = null,
    string? Path = null)
{
    /// <summary>Stage-F semantic diagnostic state: INFO/WARNING/FAILED/UNRESOLVED/UNSUPPORTED/DEPRECATED.</summary>
    public string Status { get; init; } = string.Empty;
    /// <summary>Deterministic user action for non-OK states. It never supplies a missing normative value.</summary>
    public string? ResolutionHint { get; init; }
    /// <summary>Optional formatted normative reference retained when a core Diagnostic supplied one.</summary>
    public string? NormativeReference { get; init; }
}

public sealed record EawProvenanceEntry(
    string Scope,
    string ObjectId,
    string PropertyPath,
    string Origin,
    string Resolution,
    string SourceId)
{
    public string? Edition { get; init; }
    public string? Reference { get; init; }
    public string? ItemId { get; init; }
    public string? LibraryId { get; init; }
    public string? LibraryVersion { get; init; }
    public string? Revision { get; init; }
    public string? Note { get; init; }
}

public sealed record EawGeometryUnitContext(
    string DocumentUnit,
    double LengthScaleToMetres,
    string ResolutionSource);

public sealed record EawZoneGeometryDescriptor(
    int GeometryCount,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    double ClosedBoundaryAreaSquareMetres,
    int InferredConditionedStoreys,
    string GeometrySignature,
    string FloorAreaResolutionMethod,
    EawGeometryUnitContext Units);

public sealed record EawSurfaceGeometryDescriptor(
    double AreaSquareMetres,
    double AzimuthDegrees,
    double TiltDegrees,
    string GeometrySignature,
    EawGeometryUnitContext Units,
    double? ActiveNormalX = null,
    double? ActiveNormalY = null,
    double? ActiveNormalZ = null,
    string? PhysicalReferenceId = null)
{
    public string ActiveFaceDirection => ActiveNormalZ switch
    {
        > 0.999999 => "UP",
        < -0.999999 => "DOWN",
        null => "UNKNOWN",
        _ => TiltDegrees > 90.0 ? "DOWNWARD" : "OUTWARD",
    };
}

public sealed record EawEnvelopeCompleteness(
    double ZoneClosedBoundaryAreaSquareMetres,
    double AssignedOpaqueAreaSquareMetres,
    double AssignedWindowAreaSquareMetres,
    double AssignedEnvelopeAreaSquareMetres,
    double ResidualAreaSquareMetres,
    double RelativeResidual,
    bool IsComplete,
    IReadOnlyList<string> UncoveredZoneIds,
    IReadOnlyList<string> DuplicateElementIds);

public sealed record EawMaterialLayerData(
    string MaterialId,
    string Name,
    double ThicknessMetres,
    double ThermalConductivityWattsPerMetreKelvin,
    double? DensityKilogramsPerCubicMetre,
    double? SpecificHeatCapacityJoulesPerKilogramKelvin,
    string SourceId,
    bool IsNormativeCatalogValue)
{
    // Stage B future-proof material metadata. Moisture values are preserved exactly as supplied by
    // the source library; null means "not provided" and is never coerced to 0, 1 or infinity.
    public double? WaterVapourDiffusionResistanceFactor { get; init; }
    public double? WaterVapourDiffusionResistanceFactorDry { get; init; }
    public double? WaterVapourDiffusionResistanceFactorWet { get; init; }
    public IReadOnlyList<double>? DensityRangeKilogramsPerCubicMetre { get; init; }
    public IReadOnlyList<double>? SpecificHeatCapacityRangeJoulesPerKilogramKelvin { get; init; }
    public string? MaterialCategory { get; init; }
    public string? LibraryId { get; init; }
    public string? LibraryVersion { get; init; }
    public int? MaterialRevision { get; init; }
    public string? MaterialOrigin { get; init; }
    public bool IsReadOnlyLibraryRecord { get; init; }
    public string? SourceTitle { get; init; }
    public string? SourceDocumentIdentifier { get; init; }
    public string? SourceEvidenceStatus { get; init; }
    public string? ProjectSnapshotOf { get; init; }
    public string? VisualForegroundColor { get; init; }
    public string? VisualBackgroundColor { get; init; }
    public double? VisualOpacity { get; init; }
    public string? NonthermalNotes { get; init; }
}

public sealed record EawOpaqueConstructionData(
    string Name,
    string ConstructionType,
    IReadOnlyList<EawMaterialLayerData> Layers,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    string ValueSource,
    double LayerThermalResistanceSquareMetreKelvinPerWatt)
{
    /// <summary>Country-neutral physical construction retained for downstream component-property standards such as EN ISO 13786.</summary>
    public EpbOpaqueConstruction? EpbConstruction { get; init; }

    /// <summary>Full country-neutral EN ISO 6946 result when U was calculated from physical layers.</summary>
    public EpbConstructionThermalPerformance? EpbThermalPerformance { get; init; }

    /// <summary>Distinguishes a standards calculation from a project/declaration/fallback value.</summary>
    public EpbThermalTransmittanceSourceKind ThermalTransmittanceSourceKind { get; init; } = EpbThermalTransmittanceSourceKind.ProjectOverride;

    /// <summary>Resolved ISO 52016 mass-distribution input owned by this construction, including AUTO decision provenance.</summary>
    public EawMassDistributionResolution? MassDistribution { get; init; }

    /// <summary>Authoring solar-colour class owned by this construction.</summary>
    public EawSurfaceColourClass SurfaceColourClass { get; init; } = EawSurfaceColourClass.Intermediate;

    /// <summary>Construction-level external solar absorptance. Ground/internal downstream materializers may make it physically N/A/zero without overwriting authoring provenance.</summary>
    public double SolarAbsorptance { get; init; } = 0.60;
    public string SolarAbsorptanceSource { get; init; } = "PROJECT_CONSTRUCTION_COLOUR";

    /// <summary>Resolved ISO 52016-1 Table B.14 / physical layer areal heat capacity for the hourly opaque-element route.</summary>
    public double? ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin { get; init; }
    public string HeatCapacityClass { get; init; } = "AUTO";
    public string HeatCapacitySource { get; init; } = "UNRESOLVED";
    public bool SupportsIso13786DynamicCalculation { get; init; }
    public bool SupportsIso52016HourlyOpaqueRoute { get; init; }

    /// <summary>Optional physical/authoring nominal thickness [m]. For U-only presets this is an explicit project-geometry default, not a reconstructed material stack.</summary>
    public double? NominalThicknessMetres { get; init; }
    public string NominalThicknessSource { get; init; } = "UNRESOLVED";
}

public sealed record EawWindowConstructionData(
    string Name,
    string WindowTypeId,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double SolarEnergyTransmittance,
    double EffectiveGlazingFraction,
    double? VisibleTransmittance,
    string ValueSource)
{
    /// <summary>Generic EN ISO 10077-1 thermal performance. Solar g/Tv remain separately owned.</summary>
    public EpbFenestrationThermalPerformance? EpbThermalPerformance { get; init; }
    public EpbThermalTransmittanceSourceKind ThermalTransmittanceSourceKind { get; init; } = EpbThermalTransmittanceSourceKind.ProjectOverride;

    /// <summary>Optional country-neutral optical product state consumed by EN ISO 52022. It never changes the AT2025 g/Tv route.</summary>
    public EpbGlazingOpticalProperties? EpbSolarOpticalProperties { get; init; }
    public double? GlazingAreaSquareMetres { get; init; }
    public double? FrameAreaSquareMetres { get; init; }
    public double? GlassEdgeLengthMetres { get; init; }
    public double? ProductWidthMetres { get; init; }
    public double? ProductHeightMetres { get; init; }
    public double? FrameWidthMetres { get; init; }
    public string GlazingAuthoringMode { get; init; } = "CATALOG";
    public string FramePresetId { get; init; } = string.Empty;
    public string SpacerId { get; init; } = string.Empty;
}

public sealed record EawFixedShadingData(
    string Source,
    double HorizonAngleDegrees,
    double OverhangAngleDegrees,
    double SideFinAngleDegrees,
    double FixedShadingFactorHeating,
    double FixedShadingFactorCooling)
{
    public IReadOnlyList<EawFixedShadingElementData> PhysicalElements { get; init; } = Array.Empty<EawFixedShadingElementData>();
    public bool NormativeFactorResolutionReady { get; init; }
    public string FactorResolutionStatus { get; init; } = "LEGACY_ANGLE_OR_DECLARED";
}

public enum EawFixedShadingElementKind { Overhang, SideFin, Obstacle, Geometry }

public sealed record EawFixedShadingElementData(
    string ElementId,
    EawFixedShadingElementKind Kind,
    string Side,
    double? ProjectionMetres,
    double? OffsetMetres,
    double? Extension1Metres,
    double? Extension2Metres,
    double? WidthMetres,
    double? HeightMetres,
    string GeometrySignature,
    string Source,
    object? PreviewGeometry = null);

public sealed record EawSolarProtectionData(
    string Control,
    string Type,
    string SubcategoryId,
    string Colour,
    double? TotalSolarEnergyTransmittanceActivated,
    ShadingControlMode CoreControlMode)
{
    /// <summary>Optional physical optical/IR state for country-neutral EN ISO 52022. Control/schedule semantics remain separate.</summary>
    public EpbSolarProtectionOpticalState? EpbOpticalState { get; init; }

    /// <summary>Null means AUTO. Part 3 requires a detailed layer/gap system and therefore fails closed in the simple Window authoring route.</summary>
    public EpbSolarDaylightMethodKind? RequestedGenericMethod { get; init; }
    public EpbSolarProtectionPosition? ResolvedPosition { get; init; }
    public string PropertySource { get; init; } = "UNRESOLVED";
    public bool UsesDefaultProperties { get; init; }

    /// <summary>B 8110 external-closure reflection class 1..4. Null when not applicable/not selected.</summary>
    public int? ReflectionClass { get; init; }

    /// <summary>B 8110 Table 19/20 closure state/product row token. Null when not applicable.</summary>
    public string? ClosureState { get; init; }

    /// <summary>Direct hourly Solar Protection control owned by the ordinary component. OFF leaves the hourly glazing open; ISO_REFERENCE_IRRADIANCE and ISO_REFERENCE_IRRADIANCE_TEMPERATURE use source-backed ISO 52016-3 reference thresholds. Explicit Stage-E / ISO 52016-3 control supersedes this simplified owner.</summary>
    public string HourlyControl { get; init; } = "OFF";
}

public sealed record EawIndoorConditionsOverrideDefinition(
    double? HeatingSetpointCelsius = null,
    double? CoolingSetpointCelsius = null,
    EpbOccupancyOperatingProfile? OperatingProfile = null,
    double? OccupancyAreaSquareMetresPerPerson = null,
    double? PollutantGenerationMicrogramsPerSecondPerSquareMetre = null,
    double? IndoorGuidelineMicrogramsPerCubicMetre = null,
    double? SupplyConcentrationMicrogramsPerCubicMetre = null,
    double? VentilationEffectiveness = null,
    string Source = "PROJECT_OVERRIDE")
{
    /// <summary>EN 16798 indoor-environment category. Routine Indoor Conditions defaults to II; explicit selection belongs to this override.</summary>
    public string IndoorEnvironmentCategory { get; init; } = "II";

    /// <summary>Advanced EN 16798 IAQ method selector. Routine Indoor Conditions keeps METHOD1 internal.</summary>
    public string VentilationMethod { get; init; } = "METHOD1";

    /// <summary>Method-1 building pollution class. Kept out of the routine Indoor Conditions UI.</summary>
    public string PollutionClass { get; init; } = "LPB2";

    /// <summary>
    /// Explicit project-only residential cooling internal-gain density [W/m²]. This does not alter the
    /// source B 8110-5 residential profile and is consumed only by the scenario-adjusted AT monthly cooling branch.
    /// </summary>
    public double? ResidentialCoolingInternalGainsWattsPerSquareMetre { get; init; }
}

public sealed record EawGlazingOpticalOverrideDefinition(
    double? SolarEnergyTransmittance,
    double? VisibleTransmittance,
    double? TauEFront,
    double? TauEBack,
    double? RhoEFront,
    double? RhoEBack,
    double? TauVFront,
    double? TauVBack,
    double? RhoVFront,
    double? RhoVBack,
    string Source = "PROJECT_GLAZING_OPTICS");

public sealed record EawSolarProtectionOverrideDefinition(
    EpbSolarProtectionPosition Position,
    double? TauEFront, double? TauEBack, double? RhoEFront, double? RhoEBack,
    double? TauVFront, double? TauVBack, double? RhoVFront, double? RhoVBack,
    double? TauThermal, double? EmissivityFront, double? EmissivityBack,
    double? DeclaredGTot,
    string Source = "PROJECT_SOLAR_PROTECTION_OVERRIDE")
{
    public bool HasCompleteOpticalState => new double?[]{TauEFront,TauEBack,RhoEFront,RhoEBack,TauVFront,TauVBack,RhoVFront,RhoVBack,TauThermal,EmissivityFront,EmissivityBack}.All(x=>x.HasValue);
}

public enum EawThermalBridgeOverrideKind { Linear, Point }
public sealed record EawThermalBridgeOverrideDefinition(
    string TargetId,
    EawThermalBridgeOverrideKind Kind,
    double? PsiWattsPerMetreKelvin,
    double? ChiWattsPerKelvin,
    double? LengthMetres,
    int? Count,
    string? AnnexDetail,
    string Method,
    string Provenance,
    IReadOnlyList<EawThermalBridgeZoneAllocation>? ZoneAllocations = null);

public sealed record EawLightingDefinitionTemplate(
    H5059LightingMethod Method,
    H5059LuminaireType Luminaire,
    H5059LampType Lamp,
    H5059OccupancyControl OccupancyControl,
    H5059ConstantLightSystem ConstantLightSystem,
    bool EmergencyLighting,
    double? SpecificConnectedLightingPowerWattsPerSquareMetre,
    string RoomLoadTreatment,
    ExhaustLuminaireAirPath? ExhaustAirPath,
    double? SpecificAirflowCubicMetresPerHourPerWatt,
    string Source)
{
    public bool DimmingAvailable { get; init; }
    public IVANCALC.Epb.Core.Occupancy.EpbLightingDaylightDeskModel? DaylightDeskModel { get; init; }
    public double? RatedArtificialIlluminanceLux { get; init; }
    public IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingDimmingPoint>? DimmingCurve { get; init; }
    public IReadOnlyList<IVANCALC.Epb.Core.Occupancy.EpbLightingSwitchGroup>? SwitchingGroups { get; init; }
}

public sealed record EawZoneUseData(
    ResolvedUsageProfile SourceProfile,
    string OverridePolicy,
    double HeatingSetpointCelsius,
    double? CoolingSetpointCelsius,
    double HygienicAirChangePerHour,
    double InternalGainsHeatingWattsPerSquareMetre,
    double? InternalGainsCoolingWattsPerSquareMetre,
    bool ContainsDeclaredOverrides);


public sealed record EawHeatEmissionData(
    IReadOnlyList<ZoneId> ZoneIds,
    string EmitterTypeId,
    string ControlTypeId,
    double? DesignSupplyTemperatureCelsius,
    double? DesignReturnTemperatureCelsius,
    IReadOnlyList<H5056SurfaceHeatingEnvelopeAssociation> SurfaceHeatingEnvelopeAssociations,
    bool SourceInputsClosed,
    string SourceNote)
{
    /// <summary>Null when OFF or still unresolved. Only fully declared equipment can be frozen.</summary>
    public EawFrozenEn15316C4Emission? FrozenEn15316C4Emission { get; init; }
    public EawFrozenEn15316Part2Emission? FrozenEn15316Part2Emission { get; init; }
}

public sealed record EawHeatingDistributionData(
    string DistributionTypeId,
    string LocationId,
    IReadOnlyList<double> PipeLengthsMetres,
    string? InsulationId,
    bool FittingsInsulated,
    H5056HeatingDistributionAuthoringDefinition? CoreDefinition,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record EawHeatingStorageData(
    string StorageTypeId,
    double VolumeLitres,
    string LocationId,
    bool ConnectionsInsulated,
    H5056HeatingStorageAuthoringDefinition? CoreDefinition,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record EawHeatGeneratorData(
    H5056GeneratorKind GeneratorKind,
    H5056EnergyCarrier EnergyCarrier,
    double? RatedPowerKilowatts,
    bool CombinedDhw,
    string TypeId,
    string? YearClassId,
    string? LocationId,
    string? NetworkId,
    string? HeatSource,
    string? HeatSink,
    string? OperatingMode,
    double? BivalencePointCelsius,
    H5056HeatingDhwPreset? PresetHint,
    H5056SystemOverrides Overrides,
    bool SourceInputsClosed,
    string SourceNote,
    EawHeatGeneratorData? Primary = null,
    EawHeatGeneratorData? Secondary = null)
{
    // Explicit, persisted authoring identity; absent on legacy source rows.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? PhysicalOwnerId { get; init; }
    public H5056Section18BoilerSelector? Section18BoilerSelector { get; init; }
    /// <summary>Explicit maximum available thermal power at the DECLARED design point [kW].
    /// This is a static plant constraint, NOT a simulated temperature-dependent HP power curve.
    /// Null means not declared; no capacity is inferred from annual demand.</summary>
    public double? MaximumAvailableThermalPowerKilowatts { get; init; }
    /// <summary>Independent HARD output limit [kW] over all operating conditions, if known.
    /// Unlike RatedPower, this limit may constrain an H5056 Table-43 temperature-adjusted output.</summary>
    public double? AbsoluteThermalPowerLimitKilowatts { get; init; }
    /// <summary>Minimum steady modulation fraction, if verified; null means not specified.</summary>
    public double? MinimumContinuousModulationFraction { get; init; }
    /// <summary>Optional generic input-to-output thermal efficiency (boiler or network transfer).
    /// Not used for heat pumps; null means use an explicit normative/type-specific method.</summary>
    public double? DeclaredHeatConversionEfficiency { get; init; }
    /// <summary>Minimum input-temperature for generator operation, where relevant.</summary>
    public double? MinimumSourceOperatingTemperatureCelsius { get; init; }
    /// <summary>Distinct hard compressor cutout for part-parallel control; not H5056 Monthly.</summary>
    public double? HeatPumpCutoutTemperatureCelsius { get; init; }
    /// <summary>Optional EN 15316-4-1 boiler-only static contract authored in Zone Manager;
    /// Freeze occurs once in StageG generation resolution, not during Calculate.</summary>
    public EawEn15316Part4BoilerAuthoring? En15316Part4BoilerAuthoring { get; init; }
    /// <summary>Optional EN 15316-4-2 heat-pump contract, Zone Manager authored only.</summary>
    public EawEn15316Part42HeatPumpAuthoring? En15316Part42HeatPumpAuthoring { get; init; }
}

public sealed record EawDhwSystemData(
    IReadOnlyList<ZoneId> ZoneIds,
    EawHeatingDistributionData? Distribution,
    EawHeatingStorageData? Storage,
    EawHeatGeneratorData Generator,
    bool Circulation,
    bool SourceInputsClosed,
    string SourceNote)
{
    /// <summary>Actual project H5056 DHW row, composed once by the Stage-G resolver.</summary>
    public H5056DhwLossInput? AuthoredLossInput { get; init; }
    /// <summary>Explicit physical direct-DHW source at generator outlet, separate from normative loss input.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.DhwTankSource.DirectDemand? ResolvedHourlyDirectDhw {get;init;}
}

public sealed record EawHeatingSystemData(
    IReadOnlyList<ZoneId> ZoneIds,
    EawHeatEmissionData? Emission,
    EawHeatingDistributionData? Distribution,
    EawHeatingStorageData? Storage,
    EawHeatGeneratorData Generator,
    EawDhwSystemData? Dhw,
    IReadOnlyList<H5056HeatingDhwDefinition> CoreDefinitions,
    H5056HeatingDhwPreset ResolvedPreset,
    bool SourceInputsClosed,
    string SourceNote)
{
    /// <summary>Immutable generator/control topology resolved in authoring (not recomputed by Calculate).
    /// Old consumers continue using Generator/CoreDefinitions without semantic change.</summary>
    public EawUniversalGenerationPlant? ResolvedGenerationPlant { get; init; }
    /// <summary>Optional Zone Manager-resolved hourly circuit. Null retains the explicit
    /// generator-only baseline; Calculate must not manufacture heating-curve inputs.</summary>
    public EawResolvedHourlyHeatingCircuit? ResolvedHourlyHeatingCircuit { get; init; }
    /// <summary>Zone Manager-frozen explicit research-only Storage topology; null means disabled.</summary>
    public EawResolvedHourlyStorage? ResolvedHourlyStorage { get; init; }
}

public sealed record EawRltSystemData(
    IReadOnlyList<ZoneId> ZoneIds,
    string PresetId,
    H5057SystemKind SystemKind,
    H5057ConditioningKind Conditioning,
    double? DesignAirFlowCubicMetresPerHour,
    H5057HeatRecoveryKind HeatRecoveryKind,
    double? HeatRecoveryFraction,
    double? MoistureRecoveryFraction,
    H5057HumidifierDefinition? Humidifier,
    H5057AirHeatingDefinition? AirHeating,
    H5057FrostProtectionDefinition? FrostProtection,
    double? SupplySpecificFanPower,
    double? ExtractSpecificFanPower,
    bool UseNormativeDefaultSfp,
    string? OperatingProfileId,
    bool SourceInputsClosed,
    string SourceNote)
{
    public double? SupplyPressureRisePascal { get; init; }
    public double? ExtractPressureRisePascal { get; init; }
    public double? SupplyFanEfficiency { get; init; }
    public double? ExtractFanEfficiency { get; init; }
    public double? MechanicalVentilatedVolumeFraction { get; init; }
    public bool? SummerBypassAvailable { get; init; }
    public double GroundHeatExchangerEfficiencyHeating { get; init; }
    public double GroundHeatExchangerEfficiencyCooling { get; init; }
    public double? HeatingSupplyTemperatureLimitCelsius { get; init; }
    public double? CoolingSupplyTemperatureLimitCelsius { get; init; }
    public string FanDefinitionMode { get; init; } = "NORMATIVE_SFP";
    public string AirTreatmentMode { get; init; } = "TEMPLATE";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanonicalSharedProcessProjection { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057CommonCavCalendar? CommonCavCalendar { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? PhysicalAhuOwnerId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5057CommonCavCalendar? NormativeCavCalendar { get; init; }
}

public sealed record EawCoolingDistributionData(
    string DistributionTypeId,
    double? DeclaredEfficiency,
    string? PumpDefinitionId,
    double? DesignFlowCubicMetresPerSecond,
    double? DesignPressurePascal,
    H5058PumpCircuitDefinition? PumpCircuit,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record EawCoolingGeneratorData(
    H5058CoolingSystemKind SystemKind,
    H5050EnergyCarrier FinalEnergyCarrier,
    double RatedCapacityKilowatts,
    double? DeclaredEerOrCop,
    string? RejectionSystemId,
    H5058GeneratorMachineDefinition Machine,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record EawCoolingSystemData(
    IReadOnlyList<ZoneId> ZoneIds,
    string EmissionTypeId,
    EawCoolingDistributionData? Distribution,
    EawHeatingStorageData? Storage,
    EawCoolingGeneratorData Generator,
    EawRltSystemData? RltLink,
    H5058CoolingDefinition CoreDefinition,
    bool SourceInputsClosed,
    string SourceNote)
{
    public EawFrozenEn15316Part2Emission? FrozenEn15316Part2Emission { get; init; }
    // Explicit compressor-only performance source; never inferred from normative room-unit defaults.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DxCompressorEer { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DxIndoorFanWatts { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.HydronicCooling.Declaration? HydronicCooling {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HydronicCompressorEer {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? RltOnlyCompressorEer {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.SharedCooling.Declaration? SharedHydronicCooling {get;init;}
}

public sealed record EawSolarThermalData(
    IReadOnlyList<EawSurfaceGeometryDescriptor> CollectorSurfaces,
    string CollectorTypeId,
    string ServedService,
    double CollectorAreaSquareMetres,
    double HorizonAngleDegrees,
    double? PipeLengthMetres,
    string? HeatingSystemFingerprint,
    bool SourceInputsClosed,
    string SourceNote,
    double CollectorConversionRateEta0 = 0.77,
    double CollectorLinearLossFactorA1WattsPerSquareMetreKelvin = 1.9,
    bool H5056ExecutionRouteSupported = false,
    string? ServedZoneId = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EawSolarDhwLoop? DhwChargingLoop { get; init; }
}

public sealed record EawSolarDhwLoop(string ZoneId, string CylinderId, string? RegisterId,
    string? CollectorReturnRegisterId, double CylinderLitres, double ConditionedPipeMetres,
    double UnconditionedPipeMetres, double PipeHeatLossWattsPerMetreKelvin,
    double RegisterConductanceWattsPerKelvin, double DesignFlowLitresPerHour, double PumpWatts,
    double PumpStartDifferenceKelvin, double PumpStopDifferenceKelvin, int? StorageDesignCoveragePercent = null, bool ColdShutdownOnFullDisplacement = false);

public sealed record EawPhotovoltaicData(
    IReadOnlyList<EawSurfaceGeometryDescriptor> PvSurfaces,
    string InstallationType,
    double TotalAreaSquareMetres,
    H5056PhotovoltaicPeakPowerPartition PeakPowerPartition,
    bool SourceInputsClosed,
    string SourceNote,
    double? PhysicalPeakPowerKilowatts = null,
    double ModuleEfficiency = 0.15,
    double SystemPerformanceFactor = 0.80,
    string TechnologyId = "MONOCRYSTALLINE_SILICON",
    bool IndependentTechnicalGeneration = false)
{
    public double TotalPeakPowerKilowatts => PhysicalPeakPowerKilowatts ?? PeakPowerPartition.TotalPeakPowerKilowatts;
}

public sealed record EawBatteryData(
    double UsableCapacityKilowattHours,
    double ChargeEfficiency,
    double DischargeEfficiency,
    double MaximumChargePowerKilowatts,
    double MaximumDischargePowerKilowatts,
    string DispatchStrategy,
    IReadOnlyList<double>? DeclaredMonthlySchedule,
    bool SourceInputsClosed,
    string SourceNote)
{
    public double RoundTripEfficiency => ChargeEfficiency * DischargeEfficiency;
}

public sealed record EawChpData(
    string Technology,
    H5056EnergyCarrier Fuel,
    double ThermalPowerKilowatts,
    double ElectricalPowerKilowatts,
    EawHeatGeneratorData? BackupGenerator,
    string LoadControl,
    string OperatingMode,
    bool SourceInputsClosed,
    string SourceNote)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5056ChpPhysicalDispatch.HeatLed? Plant {get;init;}
}

public sealed record EawProjectMetadata(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.project-metadata", Summary, ValueFingerprint, IsPlaceholder)
{
    public ProjectMetadata? CoreMetadata { get; init; }
    public string BuildingCategory { get; init; } = "Automatic";
    public string Description { get; init; } = string.Empty;
}

public sealed record EawLocation(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.location", Summary, ValueFingerprint, IsPlaceholder)
{
    public ClimateLocation? CoreLocation { get; init; }
    public ClimateResult? ResolvedClimate { get; init; }
    public ClimateBasis ClimateBasis { get; init; } = ClimateBasis.Site;
    public string FederalStateCode { get; init; } = string.Empty;
    public string ClimateStatus { get; init; } = string.Empty;
}

public sealed record EawUseProfile(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.use-profile", Summary, ValueFingerprint, IsPlaceholder)
{
    public ResolvedUsageProfile? ResolvedProfile { get; init; }
    public string ProfileSource { get; init; } = "Normative";
    public string BuildingCategory { get; init; } = "Automatic";
}

public sealed record EawZoneUse(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone-use", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawZoneUseData? Data { get; init; }
}

public enum EawCoolingAvailabilityMode { Auto, Available, Unavailable }

public sealed record EawZone(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.zone", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawUseZone? CoreZone { get; init; }
    public EawZoneGeometryDescriptor? Geometry { get; init; }
    public EawZoneUseData? ZoneUseData { get; init; }
    public int? NumberOfDwellingUnits { get; init; }
    public EawCoolingAvailabilityMode CoolingAvailabilityMode { get; init; } = EawCoolingAvailabilityMode.Auto;
}

public sealed record EawOpaqueConstruction(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.opaque-construction", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawOpaqueConstructionData? Data { get; init; }
}

public sealed record EawMaterialLayer(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.material-layer", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawMaterialLayerData? Data { get; init; }
}

public sealed record EawWindowConstruction(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.window-construction", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawWindowConstructionData? Data { get; init; }
}

public sealed record EawFixedShading(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.fixed-shading", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawFixedShadingData? Data { get; init; }
}

public sealed record EawSolarProtection(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.solar-protection", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawSolarProtectionData? Data { get; init; }
}

public sealed record EawOpaqueSurface(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.opaque-surface", Summary, ValueFingerprint, IsPlaceholder)
{
    public OpaqueEnvelopeElement? CoreElement { get; init; }
    public EawSurfaceGeometryDescriptor? Geometry { get; init; }
    public string ConstructionFingerprint { get; init; } = string.Empty;
    public string SurfaceClass { get; init; } = string.Empty;
    public string? AdjacentZoneId { get; init; }
    public bool TemperatureCorrectionSourceClosed { get; init; }
    public string OpaqueSolarColour { get; init; } = "Grey";
    public string OpaqueSolarSource { get; init; } = "Automatic";
}

public sealed record EawWindow(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.window", Summary, ValueFingerprint, IsPlaceholder)
{
    public TransparentEnvelopeElement? CoreElement { get; init; }
    public EawSurfaceGeometryDescriptor? Geometry { get; init; }
    public string ConstructionFingerprint { get; init; } = string.Empty;
    public bool TemperatureCorrectionSourceClosed { get; init; }
    /// <summary>Parallel country-neutral M2-8 component-property result. It is not substituted into the AT2025 SolarShadingDefinition.</summary>
    public EpbSolarDaylightPerformance? GenericSolarDaylightPerformance { get; init; }
}

public sealed record EawThermalBridge(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.thermal-bridge", Summary, ValueFingerprint, IsPlaceholder)
{
    public LinearThermalBridge? Linear { get; init; }
    public PointThermalBridge? Point { get; init; }
    public string ValueSource { get; init; } = string.Empty;
}

public sealed record EawBuilding(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.building", Summary, ValueFingerprint, IsPlaceholder)
{
    public BuildingDefinition? CoreBuilding { get; init; }
    public IReadOnlyList<EawUseZone> Zones { get; init; } = Array.Empty<EawUseZone>();
    public IReadOnlyList<EawZone> ZoneContracts { get; init; } = Array.Empty<EawZone>();
    public IReadOnlyList<EawOpaqueSurface> OpaqueSurfaces { get; init; } = Array.Empty<EawOpaqueSurface>();
    public IReadOnlyList<OpaqueEnvelopeElement> OpaqueElements { get; init; } = Array.Empty<OpaqueEnvelopeElement>();
    public IReadOnlyList<TransparentEnvelopeElement> TransparentElements { get; init; } = Array.Empty<TransparentEnvelopeElement>();
    public IReadOnlyList<LinearThermalBridge> LinearThermalBridges { get; init; } = Array.Empty<LinearThermalBridge>();
    public IReadOnlyList<PointThermalBridge> PointThermalBridges { get; init; } = Array.Empty<PointThermalBridge>();
    public EawEnvelopeCompleteness? EnvelopeCompleteness { get; init; }
}

public sealed record EawVentilation(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.ventilation", Summary, ValueFingerprint, IsPlaceholder)
{
    public AirTightnessDefinition? AirTightness { get; init; }
    public VentilationDefinition? CoreVentilation { get; init; }
}

public sealed record EawLightingSystem(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.lighting-system", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawLightingSystemDefinition? Definition { get; init; }
}

public sealed record EawHeatEmission(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.heat-emission", Summary, ValueFingerprint, IsPlaceholder) { public EawHeatEmissionData? Data { get; init; } }
public sealed record EawHeatingDistribution(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.heating-distribution", Summary, ValueFingerprint, IsPlaceholder) { public EawHeatingDistributionData? Data { get; init; } }
public sealed record EawHeatingStorage(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.heating-storage", Summary, ValueFingerprint, IsPlaceholder) { public EawHeatingStorageData? Data { get; init; } }
public sealed record EawDhwSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.dhw-system", Summary, ValueFingerprint, IsPlaceholder) { public EawDhwSystemData? Data { get; init; } }
public sealed record EawHeatGenerator(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.heat-generator", Summary, ValueFingerprint, IsPlaceholder) { public EawHeatGeneratorData? Data { get; init; } }
public sealed record EawHeatingSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.heating-system", Summary, ValueFingerprint, IsPlaceholder) { public EawHeatingSystemData? Data { get; init; } }
public sealed record EawRltSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.rlt-system", Summary, ValueFingerprint, IsPlaceholder) { public EawRltSystemData? Data { get; init; } }
public sealed record EawCoolingDistribution(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.cooling-distribution", Summary, ValueFingerprint, IsPlaceholder) { public EawCoolingDistributionData? Data { get; init; } }
public sealed record EawCoolingGenerator(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.cooling-generator", Summary, ValueFingerprint, IsPlaceholder) { public EawCoolingGeneratorData? Data { get; init; } }
public sealed record EawCoolingSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.cooling-system", Summary, ValueFingerprint, IsPlaceholder) { public EawCoolingSystemData? Data { get; init; } }
public sealed record EawSolarThermalSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.solar-thermal-system", Summary, ValueFingerprint, IsPlaceholder) { public EawSolarThermalData? Data { get; init; } }
public sealed record EawPhotovoltaicSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.photovoltaic-system", Summary, ValueFingerprint, IsPlaceholder) { public EawPhotovoltaicData? Data { get; init; } }
public sealed record EawBatterySystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.battery-system", Summary, ValueFingerprint, IsPlaceholder) { public EawBatteryData? Data { get; init; } }
public sealed record EawChpSystem(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.chp-system", Summary, ValueFingerprint, IsPlaceholder) { public EawChpData? Data { get; init; } }


public sealed record EawSystemPresetManifest(
    string AuthoringMode,
    string HeatingPresetId,
    string CoolingPresetId,
    string VentilationPresetId,
    string LightingTechnology,
    ThermalBridgeCalculationMethod ThermalBridgeMethod,
    bool UserOverridesAllowed,
    IReadOnlyList<string> DefaultAssumptions,
    string SourceNote);

public enum EawThermalBridgePolicy { Automatic, NormativeSimplified, Detailed }

/// <summary>Stage-D canonical subsystem authoring state. Null input is never used as a semantic system state.</summary>
public enum EawSubsystemAuthoringMode
{
    NotInstalled,
    PresetReference,
    Custom
}

/// <summary>
/// Preset/default and custom authoring converge here before zone/use binding.  A preset remains a source-backed
/// reference until EPB Model materialization, where Building Model and Indoor Conditions are available.
/// </summary>
public sealed record EawSubsystemSelection(
    string Service,
    EawSubsystemAuthoringMode Mode,
    string? PresetId,
    string? CustomContractTypeId,
    string? CustomFingerprint,
    string Source)
{
    public bool IsExplicitNotInstalled => Mode == EawSubsystemAuthoringMode.NotInstalled;
}

/// <summary>Stage-D production Systems contract. Renewables remain typed object collections on EawBuildingSystems.</summary>
public sealed record EawSystemsSelectionSet(
    EawSubsystemSelection Heating,
    EawSubsystemSelection Cooling,
    EawSubsystemSelection Ventilation,
    EawSubsystemSelection Dhw);

/// <summary>
/// Stable per-zone service ownership after Stage-G resolution. This carries preset/not-installed/custom identity
/// independently of national typed materialization, so non-AT hourly zones never require a fabricated AT usage profile.
/// </summary>
public sealed record EawZoneSubsystemSelectionSet(
    string ZoneId,
    EawSubsystemSelection? Heating,
    EawSubsystemSelection? Cooling,
    EawSubsystemSelection? Ventilation,
    string HeatingSource,
    string CoolingSource,
    string VentilationSource);

/// <summary>Stage 5C immutable, explicit identity proof for a single physical electrical device
/// and a dedicated H5050 carrier row. Authored upstream of Calculate by Zone Manager;
/// the national row itself must carry DEVICE:&lt;id&gt; provenance, not an aggregate label.</summary>
public sealed record EawCDeviceH5050Binding(
    string DeviceId,string Owner,string ScenarioId,string NormativeRowPath,
    string NormativeRowSourceId,H5050EnergyUse NormativeUse,string Source)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(DeviceId)||string.IsNullOrWhiteSpace(ScenarioId)||
           string.IsNullOrWhiteSpace(NormativeRowPath)||
           string.IsNullOrWhiteSpace(NormativeRowSourceId)||
           !(Owner is "EMISSION" or "DISTRIBUTION" or "VENTILATION" or "GENERATION" or "EXTERNAL")||
           string.IsNullOrWhiteSpace(Source)||!Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal))
            throw new InvalidOperationException("EN3-5C-030: complete Zone Manager frozen device-to-carrier identity required.");
    }
}


/// <summary>Stage 5D source-authored identity linking one normative component (not aggregate H5050
/// row) to one independently identifiable physical device. A component's numerical split
/// originates in H5056/H5057/H5058. Identity may not be inferred from an H5050 total.</summary>
public sealed record EawDNativeDeviceBinding(
    string ScenarioId, string NormativeComponentPath, string DeviceId, string Owner,
    string ExclusiveDeviceEvidence)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ScenarioId)||string.IsNullOrWhiteSpace(NormativeComponentPath)||
           string.IsNullOrWhiteSpace(DeviceId)||
           !(Owner is "EMISSION" or "DISTRIBUTION" or "VENTILATION" or "GENERATION" or "EXTERNAL")||
           string.IsNullOrWhiteSpace(ExclusiveDeviceEvidence)||
           !ExclusiveDeviceEvidence.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:",StringComparison.Ordinal))
            throw new InvalidOperationException("EN3-5D-201: frozen, exclusive normative-component-to-device provenance is required");
    }
}

/// <summary>Authoritative Zone Manager device inventory. A node is real only if it
/// has a unique author-assigned identity and, for matching, a separate hourly ledger
/// entry. A normative component does not imply a unique physical unit.</summary>
public sealed record EawERealDevice(
    string DeviceId,string Owner,string EquipmentNodeId,string SystemSetId,
    IReadOnlyList<string> ZoneIds,int UnitCount,string ScenarioId,
    string NormativeComponentPath,string Source)
{
    public bool HasNativeBinding=>!string.IsNullOrWhiteSpace(ScenarioId)&&
        !string.IsNullOrWhiteSpace(NormativeComponentPath);
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(DeviceId)||string.IsNullOrWhiteSpace(EquipmentNodeId)||
           string.IsNullOrWhiteSpace(SystemSetId)||UnitCount<1||
           !(Owner is "EMISSION" or "DISTRIBUTION" or "VENTILATION" or "GENERATION" or "EXTERNAL")||
           ZoneIds is null||ZoneIds.Count==0||ZoneIds.Any(string.IsNullOrWhiteSpace)||
           ZoneIds.Distinct(StringComparer.Ordinal).Count()!=ZoneIds.Count||
           string.IsNullOrWhiteSpace(Source)||!Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal)||
           (string.IsNullOrWhiteSpace(ScenarioId)!=string.IsNullOrWhiteSpace(NormativeComponentPath)))
            throw new InvalidOperationException("EN3-5E-100: incomplete frozen real-device node and native binding");
        if(HasNativeBinding&&UnitCount!=1)
            throw new InvalidOperationException("EN3-5E-108: aggregate device count cannot identify one native component");
    }
}

/// <summary>Only one independently identified physical luminaire per controlled
/// H5059 zone/segment is currently qualified for native device ownership.
/// This is frozen Zone Manager evidence, never inferred from a zone lux total.</summary>
public sealed record EawLuminaireBinding(
    string ZoneId,string DeviceId,double RatedInputWatts,
    string H5059SegmentSourceId,string ExclusiveDeviceEvidence)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ZoneId)||string.IsNullOrWhiteSpace(DeviceId)||
           !double.IsFinite(RatedInputWatts)||RatedInputWatts<=0||
           string.IsNullOrWhiteSpace(H5059SegmentSourceId)||
           !ExclusiveDeviceEvidence.StartsWith("ZONE_MANAGER:EXCLUSIVE_DEVICE:",StringComparison.Ordinal))
            throw new InvalidOperationException("WP21-R2D-LIGHT-HOLD:FROZEN_LUMINAIRE_INVALID");
    }
}

public sealed record EawBuildingSystems(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.building-systems", Summary, ValueFingerprint, IsPlaceholder)
{
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticEnvironment"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticEnvironment")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring.Inventory? StaticEnvironmentalEquipment {get;init;}
    // Derived building-owned direct potable group. Normative per-zone H5056 rows remain unchanged in cardinality.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf7Hf1bDhw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf7Hf1bDhw")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.SharedDhw.Group? PhysicalAhuDhwConnections {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4FanCoils"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4FanCoils")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.FanCoilAuthoring.Group? PhysicalFanCoils {get;init;}
    // Explicit, hourly-only admission of the passive Stage J2 network and independent REF15 room units.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2PassiveAhuCoupling"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2PassiveAhuCoupling")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PassiveAhuCoupling {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2aHeatingCoil"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2aHeatingCoil")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.HeatingCoil.Binding? HeatingCoil {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2bCoolingCoil"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2bCoolingCoil")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.CoolingCoil.Binding? CoolingCoil {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2bHf2MonthlyCooling"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2bHf2MonthlyCooling")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.CoolingProjection.Projection? AhuMonthlyCooling {get;init;}
    /// <summary>Derived read-only source projection of the SAME ordinary physical equipment.
    /// Not an independent declaration or monthly energy authority.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2cHf3MonthlyHeatingSources"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2cHf3MonthlyHeatingSources")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.AhuMonthlySources.Projection? AhuMonthlyHeatingSources {get;init;}

    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6StaticHydronic"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6StaticHydronic")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring.Inventory? StaticHydronicEquipment {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6ProfileSources"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6ProfileSources")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.Generation.ProfileBoundaries.Passport? PhysicalProfileSources {get;init;}
    /// <summary>Single-luminaire-per-zone native H5059 source bindings; opt-in
    /// immutable Zone Manager equipment evidence, never inferred from lux traces.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2DFrozenLuminaires"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2DFrozenLuminaires")] public IReadOnlyList<EawLuminaireBinding> FrozenLuminaires {get;init;}
        = Array.Empty<EawLuminaireBinding>();
    /// <summary>Zone Manager-owned optional frozen terminal AVAILABLE hourly capacities.
    /// Absent data NEVER falls back to rated generator/emitter power or a zero-energy assertion.</summary>
    /// <summary>Optional exclusive EN 15316-4-1 → H5050 row evidence; verification only,
    /// never a second boiler fuel/electricity posting.</summary>
    public IReadOnlyList<EawEn15316Part4NationalRowBinding> En15316Part4NationalRowBindings { get; init; }
        = Array.Empty<EawEn15316Part4NationalRowBinding>();
    /// <summary>Explicit frozen physical pumps authored by Zone Manager. This
    /// is equipment topology, NOT an hour-by-hour operating schedule.</summary>
    /// <summary>Physical Zone Manager-frozen AHUs. These do not fabricate any
    /// actual operating hours, CO2 sensor readings, or national energy postings.</summary>
    /// <summary>Source-backed CO2 zone masses authored and frozen in Zone Manager.
    /// Does not generate annual emissions or physical airflow without sources.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("StageINativeCo2Zones"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageINativeCo2Zones")] public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.ZonePassport>
        NativeCo2Zones {get;init;} = Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.ZonePassport>();
    [global::System.Text.Json.Serialization.JsonPropertyName("StageHNativeAhus"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageHNativeAhus")] public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.FrozenAhu>
        NativeAhus {get;init;} = Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.FrozenAhu>();
    /// <summary>Stage J.5 optional exclusive AHU heating coil to the EXISTING
    /// native H5056 generator circuit. Never an alternate heat/fuel calculation.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("StageJ5FrozenHeatingCircuitBindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageJ5FrozenHeatingCircuitBindings")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.AhuGeneratorCoupling.HeatingCircuitBinding>
        AhuHeatingCircuitBindings {get;init;}
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.AhuGeneratorCoupling.HeatingCircuitBinding>();
    /// <summary>Stage J.6 frozen attribution of existing cooling/humidifier/auxiliary
    /// source and carrier devices; no second equipment or generation authoring.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("StageJ6FrozenConditioningClaims"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageJ6FrozenConditioningClaims")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.FrozenClaim>
        AhuConditioningClaims {get;init;}
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.FrozenClaim>();
    /// <summary>Stage J immutable network from Zone Manager. Pressure, flow and
    /// fan energy need native execution; source-only Stage G must not compete.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("StageJNativeNetworks"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageJNativeNetworks")] public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.FrozenNetwork>
        NativeAirNetworks {get;init;} = Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.FrozenNetwork>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R6FrozenPumps"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R6FrozenPumps")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>
        FrozenPumps { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>();
    /// <summary>Source-native R8 pump controls. Only if Zone Manager authored;
    /// physically complete hourly thermal circuits are required at Calculate.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R8PumpControls"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R8PumpControls")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl>
        PumpControls {get;init;} = Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R8CircuitControls"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R8CircuitControls")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl>
        CircuitControls {get;init;} = Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl>();
    /// <summary>R9 physical heat routing. Static network identity only,
    /// independent hourly thermal data are provided by the native runtime.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R9PumpRoutings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R9PumpRoutings")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>
        PumpRoutings {get;init;} = Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5ERealDevices"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5ERealDevices")] public IReadOnlyList<EawERealDevice> PhysicalDeviceNodes { get; init; }
        = Array.Empty<EawERealDevice>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5EHeatBasisPolicy"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5EHeatBasisPolicy")] public string PhysicalHeatBasisPolicy { get; init; } = "AUDIT_ONLY";
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5DNativeDeviceBindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5DNativeDeviceBindings")] public IReadOnlyList<EawDNativeDeviceBinding> NativeDeviceBindings { get; init; }
        = Array.Empty<EawDNativeDeviceBinding>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5CDeviceH5050Bindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5CDeviceH5050Bindings")] public IReadOnlyList<EawCDeviceH5050Binding> DeviceH5050Bindings { get; init; } = Array.Empty<EawCDeviceH5050Binding>();
    public IReadOnlyList<EawHourlyEmitterCapacitySchedule> HourlyEmitterAvailableCapacities { get; init; }
        = Array.Empty<EawHourlyEmitterCapacitySchedule>();
    /// <summary>Optional Zone Manager-frozen Annex C.4 WATER-TO-ROOM zone branches.
    /// Source temperatures and delivered thermal limits must refer to the terminal INLET
    /// after distribution, not the generator nameplate. No runtime authoring or defaults.</summary>
    public IReadOnlyList<EawHourlyC4HydronicBoundary> HourlyC4HydronicBoundaries { get; init; }
        = Array.Empty<EawHourlyC4HydronicBoundary>();
    /// <summary>Building-wide unique physical devices and their source-backed power/duty time series.
    /// Their electricity is reported separately, never posted to H505x.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyDeliveryRuntime.Auxiliary> HourlyEmissionAuxiliaryDevices { get; init; }
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyDeliveryRuntime.Auxiliary>();
    /// <summary>Opt-in Stage 4C.2 shared generator-to-terminal research chain. All static
    /// plant/circuit/storage data are read only from this already-frozen Heating selection.
    /// Absence preserves all 4C.1 and H505x behavior without guessed topology.</summary>
    public IReadOnlyList<EawSourceLink> HourlySourceCouplingLinks { get; init; }
        = Array.Empty<EawSourceLink>();
    /// <summary>Zone Manager-owned, immutable district supply network selections.
    /// The editor must author this before Calculate; Calculate must not infer
    /// supplier coefficients or meter identities from a legacy district preset.</summary>
    public IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>
        FrozenDistrictEnergyNetworks { get; init; }
        = Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>();
    /// <summary>Stage6F3 Zone Manager authored immutable EN15316-4-8 heaters.
    /// Empty by default. Calculate must never create these from ordinary H5056 presets.</summary>
    public IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En15316Part48FrozenHeaterContract>
        FrozenEn48Heaters { get; init; }
        = Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part48FrozenHeaterContract>();
    public IReadOnlyList<EawHeatingSystem> Heating { get; init; } = Array.Empty<EawHeatingSystem>();
    public IReadOnlyList<EawVentilation> Ventilation { get; init; } = Array.Empty<EawVentilation>();
    public IReadOnlyList<EawRltSystem> Rlt { get; init; } = Array.Empty<EawRltSystem>();
    public IReadOnlyList<EawCoolingSystem> Cooling { get; init; } = Array.Empty<EawCoolingSystem>();
    /// <summary>Stage-D first-class DHW subsystem. Legacy heating-embedded DHW remains readable for compatibility.</summary>
    public IReadOnlyList<EawDhwSystem> Dhw { get; init; } = Array.Empty<EawDhwSystem>();
    public IReadOnlyList<EawLightingSystem> Lighting { get; init; } = Array.Empty<EawLightingSystem>();
    public IReadOnlyList<EawSolarThermalSystem> SolarThermal { get; init; } = Array.Empty<EawSolarThermalSystem>();
    public IReadOnlyList<EawPhotovoltaicSystem> Photovoltaic { get; init; } = Array.Empty<EawPhotovoltaicSystem>();
    public IReadOnlyList<EawBatterySystem> Battery { get; init; } = Array.Empty<EawBatterySystem>();
    public IReadOnlyList<EawChpSystem> Chp { get; init; } = Array.Empty<EawChpSystem>();
    /// <summary>Immutable static H505x provider definitions finalized by Zone Manager before StageC.
    /// Never contains simulation results; Phase43 refuses to rematerialize inconsistent data.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.BuildingModelDefinitions? ZoneManagerFinalDefinitions { get; init; }
    public string? ZoneManagerFinalDefinitionsSignature { get; init; }
    public EawSystemPresetManifest? PresetManifest { get; init; }
    /// <summary>Present for the Stage-D canonical collector; null for legacy Stage-C/Phase-4 authoring.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("StageDSelections"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("StageDSelections")] public EawSystemsSelectionSet? TechnicalSystemSelections { get; init; }
    /// <summary>Optional Stage-G per-zone H/C/V service selections. When present they override StageDSelections for that zone in country-neutral hourly ownership.</summary>
    public IReadOnlyList<EawZoneSubsystemSelectionSet> ZoneSubsystemSelections { get; init; } = Array.Empty<EawZoneSubsystemSelectionSet>();
    public ThermalBridgeCalculationMethod PreferredThermalBridgeMethod { get; init; } = ThermalBridgeCalculationMethod.ExplicitValues;
    public EawThermalBridgePolicy RequestedThermalBridgePolicy { get; init; } = EawThermalBridgePolicy.Automatic;
}

public sealed record EawRegulatoryPartition(
    string PartitionId,
    string UsageGroup,
    BuildingCategory BuildingCategory,
    IReadOnlyList<string> ZoneIds,
    EawProject Project,
    IReadOnlyList<OpaqueSolarGainInput> OpaqueSolarInputs,
    IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions,
    IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhwDefinitions,
    IReadOnlyList<H5057RltDefinition> RltDefinitions,
    IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions)
{
    public double GrossFloorAreaSquareMetres => Project.Building.ConditionedGrossFloorAreaSquareMetres;
    public double GrossVolumeCubicMetres => Project.Building.ConditionedGrossVolumeCubicMetres;
    public IReadOnlyDictionary<string,string> UsageProfileIdByZoneId { get; init; } = new Dictionary<string,string>(StringComparer.Ordinal);
}

/// <summary>Stable physical-use ownership. This is independent of the coarser AT2025 regulatory partitioning.</summary>
public sealed record EawZoneUseOwnershipData(
    string ZoneId,
    string UsageProfileId,
    string UsageGroup,
    string RegulatoryPartitionId,
    string BuildingCategory);

public sealed record EawModel(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.model", Summary, ValueFingerprint, IsPlaceholder)
{
    // Explicit local hourly terminal edits must not be dropped by the EPW-to-monthly bridge.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref14c5RequiresHourlyTerminals"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref14c5RequiresHourlyTerminals")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresHourlyTerminals {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b2CanonicalHeating"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b2CanonicalHeating")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanonicalHeating {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b3DhwService"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b3DhwService")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.DhwOwnership.Declaration? PhysicalDhwService {get;init;}
    /// <summary>Optional source-authored, non-statutory HEB study; preserved independently of installed systems.</summary>
    public IVANCALC.Eaw.Orchestration.EawHebStudy? HebStudy {get;init;}
    /// <summary>Source-authored catalog plant input, not a HEB Study or output selector.</summary>
    public IVANCALC.Eaw.Orchestration.H5056InstalledCatalogInputs? InstalledCatalogInputs {get;init;}
    // Old documents may contain a separate assessment projection. Newly
    // authored equipment already owns its climate and assessment inputs.
    [System.Text.Json.Serialization.JsonIgnore]
    internal IVANCALC.Eaw.Orchestration.H5056InstalledCatalogInputs? MonthlyAssessment =>
        InstalledPhysicalSelection?.ClimateAndAssessment ?? InstalledCatalogInputs;
    /// <summary>Frozen independent physical owner from the Zone Manager typed port.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5056InstalledPhysicalSelection? InstalledPhysicalSelection {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050T59ApSelection? InstalledT59ApSelection {get;init;}


    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5056SharedMonthlyPlan? SharedMonthlyPlan {get;init;}
    /// <summary>Optional resolved common district physical evidence; never a calculation-mode selector.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050OrdinaryDistrictProduction.Evidence? OrdinaryDistrictEvidence {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5056IndependentMonthlyPlantGroups? IndependentMonthlyPlantGroups {get;init;}

    /// <summary>Opt-in authoritative *transient* dynamic human/plant moisture
    /// schedule. Static met/clo/occupation remain owned by the existing Zone
    /// Manager SIA profile. This value cannot be inferred from a total moisture
    /// rate (which mixes people/plants). Absent: legacy Calculate stays unchanged.
    /// All zones and every prepared hour must have a sourced non-human schedule.</summary>
    public IVANCALC.Eaw.BuildingIntegration.EawIso7730CouplingSettings? NativeIso7730Coupling { get; init; }

    /// <summary>R4 frozen source-backed physical shared-wall layers and explicit
    /// ZoneA-to-ZoneB orientation. This is an immutable model payload, NOT an
    /// additional Calculate input or an inferred mirror direction. Zone Manager
    /// authoring is not yet available; absent leaves the prior route unchanged.
    /// Presence enables the restricted transactional multizone research route
    /// and makes unsupported advanced features fail closed.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeWP05SharedWallLayersByPairId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeWP05SharedWallLayersByPairId")] public IReadOnlyDictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>
        NativeSharedWallLayersByPairId { get; init; }
        = new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>(StringComparer.Ordinal);

    /// <summary>Opt-in immutable EN15193 hourly lighting inputs; all physical zones with lighting
    /// receive a fully sourced chronology. Electrical receipts are read-only: H5059 retains
    /// Austrian final-energy ownership until a formal normative method reconciliation.</summary>
    public IVANCALC.Eaw.BuildingIntegration.EawEn15193HourlySource? NativeEn15193Lighting { get; init; }


    /// <summary>Ephemeral EN4 physical source vector for downstream AT scenarios.
    /// Not Zone Manager static configuration, not persisted authoring and never a user default.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6A4NativeBoilerCandidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6A4NativeBoilerCandidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeBoilerCandidate> NativeBoilerCandidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeBoilerCandidate>();
    /// <summary>Ephemeral Stage6B4 physically verified generator-electricity candidates.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6B4NativeHeatPumpCandidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6B4NativeHeatPumpCandidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeHeatPumpCandidate> NativeHeatPumpCandidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeHeatPumpCandidate>();
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2DNativePumpCandidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2DNativePumpCandidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeAcceptedHydronicPumpCandidate> NativePumpCandidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeAcceptedHydronicPumpCandidate>();
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2DNativeLightingCandidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2DNativeLightingCandidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeAcceptedLuminaireCandidate> NativeLightingCandidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeAcceptedLuminaireCandidate>();

    /// <summary>EN 16798-7 actual physical airflow, full prepared ISO axis INCLUDING
    /// initialization. Authoritative independently sourced physical paths, not
    /// EN 16798-1 required L/s or a reconstructed monthly H5057 airflow.
    /// Absent means the existing legacy Calculate behavior is unchanged. These
    /// receipts DO NOT themselves authorize fan energy / H5050 posting.
    /// This transient input requires a frozen Zone Manager physical path authoring
    /// owner before it may be filled automatically in a normal project.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded.Input>>
        NativeEn16798Part7PhysicalAirflowByZoneId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded.Input>>(StringComparer.Ordinal);
    /// <summary>Stage J independent time-varying demand signals (not physical measured flow).
    /// One complete 8760/8784 schedule per frozen AHU; no invented default.
    /// The pressure graph in Zone Manager, not these signals, determines actual air flows.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageJDemandsByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageJDemandsByAhuId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.Demand>>
        NativeEn16798Part51AirNetworkDemandsByAhuId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork.Demand>>(StringComparer.Ordinal);
    /// <summary>Stage J.2 independently sourced, annual AHU/weather/coil/control/CO2/moisture
    /// boundary. NO fan power/flow is supplied: the native pressure solver owns both.
    /// These are transient calculation inputs, not duplicate Zone Manager static controls.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageJ2HourSourcesByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageJ2HourSourcesByAhuId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.HourSource>>
        NativeEn16798Part51AirNetworkHourSourcesByAhuId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.HourSource>>(StringComparer.Ordinal);
    /// <summary>Independently sourced initialization humidity for the owned AHU zone air masses.
    /// The network and Zone Manager do not create a second zone humidity baseline.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageJ2InitialHumidityKgKgByZoneId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageJ2InitialHumidityKgKgByZoneId")] public IReadOnlyDictionary<string,double> NativeEn16798Part51InitialHumidityKgKgByZoneId {get;init;}
        = new Dictionary<string,double>(StringComparer.Ordinal);
    /// <summary>Stage J.6 source-executed useful service; these must come from
    /// native already-executed H5056/H5058/source ledgers, NEVER monthly averages.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.ExistingSourceHour>
        NativeJ6ConditioningSourceHours {get;init;}
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.ExistingSourceHour>();
    /// <summary>Read-only existing canonical carrier month evidence. Never another H5050 posting.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.ExistingCarrierMonth>
        NativeJ6ExistingCarrierMonths {get;init;}
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.NativeConditioningClosure.ExistingCarrierMonth>();
    /// <summary>Only actual executed zone surface moisture fluxes may add latent heat
    /// to ISO 52016. Unknown fluxes stay unsupported; absence is not a zero-sorption proof.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling.ZoneFlux>>
        NativeJ6ZoneSurfacePhaseChangeByZoneId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling.ZoneFlux>>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,double> NativeJ6InitialSurfaceLiquidFilmKgByZoneId {get;init;}
        = new Dictionary<string,double>(StringComparer.Ordinal);
    /// <summary>Stage J.3 opt-in immutable physical electricity and frozen component
    /// identity, returned only after the native source has closed 8760/8784 hours.
    /// The normal H5050 source materializer atomically replaces matching original
    /// device components. No secondary H5050 ledger or additive energy rows.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Orchestration.NativeAhuScenarioPosting>
        NativeJ3AhuElectricalPostings {get;init;}
        = Array.Empty<IVANCALC.Eaw.Orchestration.NativeAhuScenarioPosting>();
    /// <summary>Transient ONE physical EN16798-5-1 fan service source; H5057
    /// interprets service scope without creating fan identity or a second ledger.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Orchestration.UnifiedVentilationScenarioPosting>
        NativeJ4UnifiedVentilationPostings {get;init;}
        = Array.Empty<IVANCALC.Eaw.Orchestration.UnifiedVentilationScenarioPosting>();

    /// <summary>Stage E EN 16798-5-1 physical AHU equipment-hour source. Optional, source-identical
    /// to EN 16798-7 actual mechanical flows, NEVER automatic H5057/H5050 posting.
    /// No Zone Manager default/authoring yet: absent preserves legacy calculation.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy.HourInput>>
        NativeEn16798Part51AhuHourlyByZoneId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeHourlyAhuEnergy.HourInput>>(StringComparer.Ordinal);
    /// <summary>Stage F optional source-derived hourly AHU internal states, validated
    /// against the ALREADY executed EN16798-7/ISO52016 physical airflow.
    /// Mutually exclusive with Stage E raw AHU input. Never a Zone Manager default,
    /// never an independent H5057 or H5050 electricity posting.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51AhuStageFStateByZoneId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51AhuStageFStateByZoneId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain.StateInput>>
        NativeEn16798Part51AhuStateByZoneId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain.StateInput>>(StringComparer.Ordinal);
    /// <summary>Stage G optional frozen physical multi-zone AHU topology. The shared
    /// fan, mixed-air, recovery and coil states are resolved ONCE per AHU, never once
    /// per zone. Paired source-years are required and reconciled against executed ISO.
    /// No native H5057/H5050 posting and no invented default plant configuration.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageGPlantsByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageGPlantsByAhuId")] public IReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.Plant>
        NativeEn16798Part51SharedAhuPlantsByAhuId {get;init;}
        = new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.Plant>(StringComparer.Ordinal);
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageGHoursByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageGHoursByAhuId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.PlantHour>>
        NativeEn16798Part51SharedAhuHoursByAhuId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.PlantHour>>(StringComparer.Ordinal);
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageGZoneHoursByZoneId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageGZoneHoursByZoneId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.ZoneHour>>
        NativeEn16798Part51SharedZoneHoursByZoneId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.ZoneHour>>(StringComparer.Ordinal);
    /// <summary>Independent hourly CO2/frost control evidence, when required by
    /// Zone Manager's Stage H controller. Never inferred from occupancy profiles.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageHControlHoursByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageHControlHoursByAhuId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ControlHour>>
        NativeEn16798Part51ControlHoursByAhuId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring.ControlHour>>(StringComparer.Ordinal);
    /// <summary>Source-backed per-hour zone emissions, interzone air and outdoor CO2;
    /// actual AHU and executed ISO/EN16798-7 receipts are resolved in Calculate.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("NativeEn16798Part51StageICo2BoundaryByAhuId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("NativeEn16798Part51StageICo2BoundaryByAhuId")] public IReadOnlyDictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.HourCo2Boundary>>
        NativeEn16798Part51Co2BoundaryByAhuId {get;init;}
        = new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport.HourCo2Boundary>>(StringComparer.Ordinal);
    /// <summary>R9: original native-hourly emitter/distribution source years
    /// supplied by an actual hourly solver. Never derived from H505x monthly
    /// totals or Zone Manager static values; absent => production HOLD.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R9NativeHourlyCircuitSourceYears"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R9NativeHourlyCircuitSourceYears")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.SourceYear>
        NativeHourlyCircuitSourceYears {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.SourceYear>();
    /// <summary>Stage R13 independently sourced physical graph for optional
    /// source validation by the STANDARD Calculate. Not monthly reconstruction.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R13HvacGraph"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R13HvacGraph")] public IVANCALC.Eaw.Orchestration.NativeHvacGraph.FrozenGraph? HvacGraph {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R13HvacSourceYears"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R13HvacSourceYears")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.NativeHvacGraph.SourceYear>
        HvacSourceYears {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.NativeHvacGraph.SourceYear>();
    /// <summary>R14 independently solved direct heating/DHW physical source plans.
    /// Never populated from monthly national totals; no implicit source profile.
    /// The actual physical generation plant is read from the frozen Zone Manager.
    /// Requires the existing R13 graph, with no tanks/chillers.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R14DirectGenerationCircuitPlans"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R14DirectGenerationCircuitPlans")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>
        DirectGenerationCircuitPlans {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R14DirectGeneratorWeather"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R14DirectGeneratorWeather")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge.ClimateSource>
        DirectGeneratorWeather {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge.ClimateSource>();
    /// <summary>R15 independently calculated hourly circuit duties for a SHARED
    /// storage topology. Not a month-to-hour reconstruction. Stored equipment
    /// comes only from the frozen Zone Manager heating system.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R15SharedStorageCircuitPlans"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R15SharedStorageCircuitPlans")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>
        SharedStorageCircuitPlans {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>();
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R15SharedStorageWeather"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R15SharedStorageWeather")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge.ClimateSource>
        SharedStorageWeather {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge.ClimateSource>();
    /// <summary>Explicit independent potable volume and cold-inlet hours, not
    /// inferred from heating circuit/source-monthly DHW need.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R15PotableDraws"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R15PotableDraws")] public IReadOnlyDictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeSharedStorageDispatchBridge.DrawYear>
        PotableDraws {get;init;}
        = new Dictionary<ClimateBasis,IVANCALC.Eaw.Grasshopper.Runtime.NativeSharedStorageDispatchBridge.DrawYear>();
    /// <summary>Explicit constant enthalpy reference for physical R13 inventory.
    /// Never silently interpret a tank's thermal capacity as its 0 C enthalpy.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage72R15ThermalReferenceCelsius"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage72R15ThermalReferenceCelsius")] public double? ThermalReferenceCelsius {get;init;}

    /// <summary>Transient Stage6B6 hourly zone/plant conservation evidence.
    /// No current Calculate path synthesizes this from area or zone load weights.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6B6NativeSharedPlantEvidence"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6B6NativeSharedPlantEvidence")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5056SharedHeatPumpPlantEvidence> NativeSharedPlantEvidence { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5056SharedHeatPumpPlantEvidence>();

    /// <summary>Stage 6E.3 per-scenario network meter receipts from the already-executed
    /// supply model; never a newly authored static network factor in Calculate.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6E3NativeDistrictEnergyCandidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6E3NativeDistrictEnergyCandidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeDistrictEnergyCandidate>
        NativeDistrictEnergyCandidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeDistrictEnergyCandidate>();
    /// <summary>Dynamic hourly controller/operating vectors for Stage6F3. An explicit
    /// upstream source must populate these, not the static Zone Manager editor.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F3HourlyOperatingSchedules"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F3HourlyOperatingSchedules")] public IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En48HourlyDeviceSchedule>
        HourlyOperatingSchedules { get; init; }
        = Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En48HourlyDeviceSchedule>();
    /// <summary>Only independently paired hourly results with source-exact H5056 lineage
    /// may replace an existing H5050 carrier component.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F3NativeEn48Candidates"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F3NativeEn48Candidates")] public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050NativeEn48HeatingCandidate>
        NativeEn48Candidates { get; init; }
        = Array.Empty<IVANCALC.Eaw.Orchestration.H5050NativeEn48HeatingCandidate>();
    /// <summary>Opt-in source-backed physical terminal availability for every zone and
    /// initialization hour. Absent => legacy ideal ISO solve; never synthesized from fuel input.
    /// Each EN48 room cap is bounded by manufacturer declared direct-room heat output.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F4TerminalCapacitySchedules"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F4TerminalCapacitySchedules")] public IReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.EawHourlyEmitterCapacitySchedule>
        TerminalCapacitySchedules { get; init; }
        = new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.EawHourlyEmitterCapacitySchedule>(StringComparer.Ordinal);
    /// <summary>Only explicit Zone Manager-source heater/tank identities may authorize
    /// a heating-only, source-exclusive Research Repair9 tank transaction.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F4HydronicBindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F4HydronicBindings")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.En48HydronicStorageBridge.AuthoredBinding>
        HydronicBindings { get; init; }
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.En48HydronicStorageBridge.AuthoredBinding>();
    /// <summary>Explicit opt-in shared EN15316-5 plant for already executed EN48
    /// water-connected stoves and other independent generators. One frozen tank;
    /// no nationally allocated fuel or duplicate storage dispatch.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F4R1SharedHydronicBindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F4R1SharedHydronicBindings")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.SharedEn48StorageTransaction.Binding>
        SharedHydronicBindings { get; init; }
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.SharedEn48StorageTransaction.Binding>();
    /// <summary>Explicit native research-only snapshot; never admitted to legacy Calculate.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6ResearchOnly"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6ResearchOnly")] public bool PhysicalResearchOnly { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("R7H6PhysicalSnapshot"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("R7H6PhysicalSnapshot")] public IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator.Binding? PhysicalEquipmentSnapshot { get; init; }
    public EawProject? CoreProject { get; init; }
    public EawBuildingSystems? Systems { get; init; }
    public ClimateBasis ClimateBasis { get; init; } = ClimateBasis.Site;
    public IReadOnlyList<OpaqueSolarGainInput> OpaqueSolarInputs { get; init; } = Array.Empty<OpaqueSolarGainInput>();
    public IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions { get; init; } = Array.Empty<EawLightingSystemDefinition>();
    public IReadOnlyList<H5056HeatingDhwDefinition> HeatingDhwDefinitions { get; init; } = Array.Empty<H5056HeatingDhwDefinition>();
    public IReadOnlyList<H5057RltDefinition> RltDefinitions { get; init; } = Array.Empty<H5057RltDefinition>();
    public IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions { get; init; } = Array.Empty<H5058CoolingDefinition>();
    /// <summary>Phase 7.23.7 canonical-first H505x payload retained through EPB Model assembly and consumed by Calculate/Stage-H.</summary>
    public EawCanonicalH505xNumericalAdapterResult? CanonicalH505xNumericalAdapter { get; init; }
    /// <summary>Read-only static authoring snapshot, passed forward; Calculate never publishes results back to Zone Manager.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.EawStaticPhysicalSystemSnapshot? StaticPhysicalSystemSnapshot { get; init; }
    public IReadOnlyList<EawSolarThermalData> SolarThermalDefinitions { get; init; } = Array.Empty<EawSolarThermalData>();
    public IReadOnlyList<EawPhotovoltaicData> PhotovoltaicDefinitions { get; init; } = Array.Empty<EawPhotovoltaicData>();
    public IReadOnlyList<EawBatteryData> BatteryDefinitions { get; init; } = Array.Empty<EawBatteryData>();
    public IReadOnlyList<EawChpData> ChpDefinitions { get; init; } = Array.Empty<EawChpData>();
    public ThermalBridgeCalculationMethod ThermalBridgeMethod { get; init; } = ThermalBridgeCalculationMethod.ExplicitValues;
    public EawSystemPresetManifest? SystemPresetManifest { get; init; }
    public IReadOnlyDictionary<string, string> OpaqueSurfaceClasses { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
    /// <summary>
    /// Exact BuildingCreator N/NE/E/SE/S/SW/W/NW area ownership retained per core envelope
    /// element.  Curved facades must not be collapsed to one area-weighted azimuth for diagnostic
    /// orientation charts: doing so can turn a cylindrical wall into a single compass direction
    /// and can make the chart report WWR=100% merely because curved opaque area was omitted.
    /// Keys are core ElementId values; inner keys are OrientationSector names.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> EnvelopeOrientationAreasM2ByElementId { get; init; }
        = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
    /// <summary>Exact BuildingCreator horizontal-up external area for diagnostic envelope charts.</summary>
    public double? EnvelopeHorizontalUpAreaSquareMetres { get; init; }
    /// <summary>Exact BuildingCreator horizontal-down external area for diagnostic envelope charts.</summary>
    public double? EnvelopeHorizontalDownAreaSquareMetres { get; init; }
    public IReadOnlyList<EawDiagnosticEntry> AuthoringDiagnostics { get; init; } = Array.Empty<EawDiagnosticEntry>();
    /// <summary>AT2025 regulatory partitions. One entry for ordinary buildings; multiple entries only where the national regulatory category changes.</summary>
    public IReadOnlyList<EawRegulatoryPartition> RegulatoryPartitions { get; init; } = Array.Empty<EawRegulatoryPartition>();
    /// <summary>Exact stable ZoneId -> Use ownership used by M2. Different profiles inside the same regulatory partition remain distinct.</summary>
    public IReadOnlyDictionary<string,EawZoneUseOwnershipData> UseOwnershipByZoneId { get; init; } = new Dictionary<string,EawZoneUseOwnershipData>(StringComparer.Ordinal);
    /// <summary>Unified authoring climate retained by the canonical EPB Model. AT_NORMATIVE keeps the paired Reference+Site monthly context; HOURLY_EPW keeps the native hourly dataset.</summary>
    public EawClimateContextDefinition? ClimateContext { get; init; }
    /// <summary>Canonical calculation route selected by the climate representation. Values: AT_NORMATIVE or HOURLY_EPW for Stage-C authoring; empty for older compatibility models.</summary>
    public string AuthoringRoute { get; init; } = string.Empty;
    /// <summary>Stage-C canonical generic hourly M2 payload. Null is valid for the canonical AT_NORMATIVE route, which materializes CoreProject instead.</summary>
    public EawResolvedEpbModel? ResolvedEpbModel { get; init; }
    /// <summary>R7G R2 native SIA + AT_NORMATIVE monthly context. No hourly
    /// weather dataset or AT B8110 use-profile alias is constructed.</summary>
    public Sia2024AtNormativeMonthlyContext? SiaAtNormativeMonthly { get; init; }

    /// <summary>Temporary Stage-H bridge climate. Null keeps the native AT climate resolver. This property is never populated by the native monthly authoring path.</summary>
    public ClimateResult? CalculationClimateOverride { get; init; }
    /// <summary>Temporary Stage-H monthly useful heating/cooling override derived from the hourly ISO 52016 result. Null keeps the native AT monthly demand.</summary>
    public EawMonthlyEnergyNeedOverride? MonthlyEnergyNeedOverride { get; init; }
    public bool IsEpbModelRegistered => ResolvedEpbModel is not null || ClimateContext is not null;
    public bool IsMixedUse => UseOwnershipByZoneId.Values.Select(x => x.UsageProfileId).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1;
    public bool IsMixedRegulatoryUse => RegulatoryPartitions.Select(x => x.UsageGroup).Distinct(StringComparer.Ordinal).Count() > 1;
    public bool IsAuthoringReady => AuthoringDiagnostics.All(x => !string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
}

public sealed record EawDiagnostics(
    string Summary = "",
    string ValueFingerprint = "",
    bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.diagnostics", Summary, ValueFingerprint, IsPlaceholder)
{
    public IReadOnlyList<EawDiagnosticEntry> Entries { get; init; } = Array.Empty<EawDiagnosticEntry>();
    public IReadOnlyList<EawProvenanceEntry> Provenance { get; init; } = Array.Empty<EawProvenanceEntry>();
    public string ReportSchemaVersion { get; init; } = "2.0";
    public bool HasErrors => Entries.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
}

public sealed record EawModuleClosureData(
    string Module,
    string State,
    bool IsClosed,
    string Detail)
{
    public string ClosureLevel { get; init; } = IsClosed ? "Closed" : "Open";
}

public sealed record EawSourceClosureData(
    bool IsClosed,
    string Status,
    IReadOnlyList<EawModuleClosureData> Modules,
    IReadOnlyList<string> InterpretationProfiles,
    string Note);

public sealed record EawMetricSeriesData(
    string MetricId,
    IReadOnlyList<double> Values,
    string Unit)
{
    public double Annual => Values.Sum();
}

public sealed record EawCarrierLedgerRowData(
    string Path,
    H5050EnergyCarrier Carrier,
    H5050EnergyUse Use,
    bool IsExport,
    string SourceId,
    IReadOnlyList<double> Values)
{
    public double Annual => Values.Sum();
    /// <summary>Unrounded, nonadditive native H5056/H5057/H5058 constituent energies.
    /// A source component is not an exclusive device until matched to a frozen identity.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAuxiliaryComponent> NativeAuxiliaryComponents
        { get; init; } = Array.Empty<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeAuxiliaryComponent>();
    public IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeGeneratorComponent> NativeGeneratorComponents
        { get; init; } = Array.Empty<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeGeneratorComponent>();
    public IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeLightingComponent> NativeLightingComponents
        { get; init; } = Array.Empty<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050NativeLightingComponent>();
    public string NativeSourceZoneId {get;init;}=string.Empty;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UncooledNwgFanOutsideCertificateScope {get;init;}
}

public sealed record EawRequirementCheckData(
    OibBuildingMeasure Measure,
    OibCompliancePath Path,
    double AllowableHwb,
    double AllowableExternalCooling,
    double AllowableEeb,
    double AllowablePeb,
    bool HeatingCompliant,
    bool ExternalCoolingCompliant,
    bool FinalEnergyCompliant,
    bool PrimaryEnergyCompliant,
    bool IsCompliant,
    string Source)
{
    public string? RegulatoryPartitionId { get; init; }
}

public sealed record EawScenarioPartitionData(
    string PartitionId,
    string BuildingCategory,
    double GrossFloorAreaSquareMetres,
    bool IsComplete,
    bool AutomaticCompliance,
    string ExecutionProfileId)
{
    public IReadOnlyList<string> ZoneIds { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string,string> UsageProfileIdByZoneId { get; init; } = new Dictionary<string,string>(StringComparer.Ordinal);
}

public sealed record EawScenarioResultData(
    string ScenarioId,
    H5050ScenarioKind CoreScenario,
    bool IsComplete,
    string CompletenessNote,
    double GrossFloorAreaSquareMetres,
    IReadOnlyDictionary<string, EawMetricSeriesData> Metrics,
    IReadOnlyList<EawCarrierLedgerRowData> CarrierLedger,
    IReadOnlyList<EawRequirementCheckData> RequirementChecks,
    bool AutomaticCompliance,
    string ExecutionProfileId)
{
    public IReadOnlyList<EawScenarioPartitionData> RegulatoryPartitions { get; init; } = Array.Empty<EawScenarioPartitionData>();
    /// <summary>Stage6E3 supplier-level primary/CO2 indicators are NON-ADDITIVE evidence;
    /// H5050 uses its own nationally authorized carrier conversion factors.</summary>
    public IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050DistrictEnergyBoundaryEvidence>
        DistrictEnergyBoundaryEvidence { get; init; }
        = Array.Empty<IVANCALC.Eaw.Normative.At2025.H5050_1.H5050DistrictEnergyBoundaryEvidence>();
}

public sealed record EawZonePhysicalBalanceData(
    string ZoneId,
    string ZoneName,
    double GrossFloorAreaSquareMetres,
    double VolumeCubicMetres,
    IReadOnlyList<double> HeatingDemand,
    IReadOnlyList<double> CoolingDemand,
    IReadOnlyList<double> InternalGainsHeating,
    IReadOnlyList<double> InternalGainsCooling,
    IReadOnlyList<double> SolarGainsHeating,
    IReadOnlyList<double> SolarGainsCooling,
    IReadOnlyList<double> TotalGainsHeating,
    IReadOnlyList<double> TotalGainsCooling,
    IReadOnlyList<double> UtilizationFactorHeating,
    IReadOnlyList<double> UtilizationFactorCooling,
    IReadOnlyList<double> CoolingCorrectionFactor,
    IReadOnlyList<double> WallTransmissionHeating,
    IReadOnlyList<double> RoofTransmissionHeating,
    IReadOnlyList<double> GroundTransmissionHeating,
    IReadOnlyList<double> ExteriorFloorTransmissionHeating,
    IReadOnlyList<double> TransparentTransmissionHeating,
    IReadOnlyList<double> OtherOpaqueTransmissionHeating,
    IReadOnlyList<double> ThermalBridgeTransmissionHeating,
    IReadOnlyList<double> VentilationTransmissionHeating,
    IReadOnlyList<double> InfiltrationTransmissionHeating,
    IReadOnlyList<double> WallTransmissionCooling,
    IReadOnlyList<double> RoofTransmissionCooling,
    IReadOnlyList<double> GroundTransmissionCooling,
    IReadOnlyList<double> ExteriorFloorTransmissionCooling,
    IReadOnlyList<double> TransparentTransmissionCooling,
    IReadOnlyList<double> OtherOpaqueTransmissionCooling,
    IReadOnlyList<double> ThermalBridgeTransmissionCooling,
    IReadOnlyList<double> VentilationTransmissionCooling,
    IReadOnlyList<double> InfiltrationTransmissionCooling)
{
    public string UsageProfileId { get; init; } = string.Empty;
    public string UsageGroup { get; init; } = string.Empty;
    public string RegulatoryPartitionId { get; init; } = string.Empty;
}

public sealed record EawOrientationBucketData(
    string Direction,
    double AzimuthDegrees,
    double OpaqueAreaSquareMetres,
    double TransparentAreaSquareMetres,
    double OpaqueHeatingConductanceWattsPerKelvin,
    double TransparentHeatingConductanceWattsPerKelvin);

public sealed record EawSurfacePhysicalBalanceData(
    string SurfaceElementId,
    string ZoneId,
    string SurfaceClass,
    double AreaSquareMetres,
    double AzimuthDegrees,
    double TiltDegrees,
    IReadOnlyList<double> TransmissionHeating,
    IReadOnlyList<double> TransmissionCooling,
    IReadOnlyList<double> SolarGainsHeating,
    IReadOnlyList<double> SolarGainsCooling);

public sealed record EawPhysicalAnalysisData(
    IReadOnlyList<EawZonePhysicalBalanceData> Zones,
    IReadOnlyList<EawOrientationBucketData> OrientationBuckets,
    double HorizontalUpAreaSquareMetres,
    double HorizontalDownAreaSquareMetres,
    string TransmissionSplitMethod,
    string Notes)
{
    /// <summary>Optional per-surface diagnostic decomposition materialized from the exact calculation results; empty for pre-Phase-6.4 result payloads.</summary>
    public IReadOnlyList<EawSurfacePhysicalBalanceData> Surfaces { get; init; } = Array.Empty<EawSurfacePhysicalBalanceData>();
}

/// <summary>Read-only independent Ref/Zul provenance. A comparative energy ledger is not an allowable requirement.</summary>
public sealed record EawNwgIndependentComparisonState(H5050ScenarioKind Scenario,string? PlantSource,bool ComparativeEnergyCalculated,
    IReadOnlyList<string> Holds)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ApEquivalentServiceSettlement.MechanicalReferenceBoundary? MechanicalReference {get;init;}
}
public sealed record EawNwgIndependentAllowableDesign(double HeatingPowerKw,double CombinedPowerKw,double AllowableLt,double ReferenceLv);
public sealed record EawNwgIndependentComparisonData(IReadOnlyList<EawNwgIndependentComparisonState> States,
    EawNwgIndependentAllowableDesign? ReferenceClimateDesign,EawNwgIndependentAllowableDesign? SiteClimateDesign,
    H5050ApEquivalentServiceSettlement.NwgAnnualEq84? AnnualReferenceRequirement,IReadOnlyList<string> Holds)
{
    public bool StatutoryAdmission=>false;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ApEquivalentServiceSettlement.NwgAnnualCoolingLimit? AnnualReferenceCoolingLimit {get;init;}
    public IReadOnlyList<H5050BuildingDemandStateResult>? ReferenceDemandStates {get;init;}
    public H5050ApEquivalentServiceSettlement.NwgHeightCorrectedRequirement? HeightCorrectedRequirement {get;init;}
    public EawNwgIndependentAllowableDesign? ReferenceHeatingDesign {get;init;}
    public double? ReferenceHeatingRkSpecific {get;init;}
    public double? ReferenceHeatingSkSpecific {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050NwgAnnualRequirementReceipt? AnnualRequirementAdmission {get;init;}
}

public enum EawEnergyBasis { Assessment, HourlyGroup, HourlyDevice, HourlyGenerator }

/// <summary>Read-only carrier energy at one boundary. Device identity is
/// optional for national ledgers. Provenance is never interpreted as an asset ID.</summary>
public sealed record EawEnergySeries(EawEnergyBasis Basis,string Method,H5050ScenarioKind? Scenario,
    string? Owner,string? DeviceId,string Service,string Carrier,bool IsExport,string Source,
    IReadOnlyList<double> MonthsKwh)
{
    public double AnnualKwh=>MonthsKwh.Sum();
}

public sealed record EawCalculationResultData(
    string Release,
    string ModelFingerprint,
    string CalculationFingerprint,
    string Status,
    DateTimeOffset CompletedAtUtc,
    bool IsComplete,
    bool WasCacheHit,
    string BuildingCategory,
    string AssessmentType,
    IReadOnlyList<EawScenarioResultData> Scenarios,
    EawSourceClosureData SourceClosure,
    IReadOnlyList<EawDiagnosticEntry> Diagnostics,
    string CalculationProfileId)
{
    /// <summary>Choose one evidence basis explicitly. Accepted device months
    /// already exclude initialization. Never add them to national purchases.</summary>
    public IReadOnlyList<EawEnergySeries> EnergySeries(EawEnergyBasis basis)
    {
        var rows=new List<EawEnergySeries>();
        void Add(H5050ScenarioKind? scenario,string? owner,string? device,string service,string carrier,
            bool export,string source,IReadOnlyList<double> months)
        {
            var values=months.ToArray();
            if(values.Length!=12||values.Any(x=>!double.IsFinite(x)||x<0))
                throw new InvalidOperationException("Invalid carrier series for "+service);
            rows.Add(new(basis,CalculationProfileId,scenario,owner,device,service,carrier,export,source,
                Array.AsReadOnly(values)));
        }
        switch(basis)
        {
            case EawEnergyBasis.Assessment when SixStateProduction is {} production:
                foreach(var state in production.States)
                {
                    if(state.PublishedEnergy is not {} energy)continue;
                    if(energy.Scenario!=state.Scenario)throw new InvalidOperationException("Wrong energy scenario.");
                    foreach(var flow in energy.Ledger.Flows)
                        Add(state.Scenario,null,null,flow.Use.ToString(),flow.Carrier.ToString(),flow.IsExport,
                            flow.SourceId,flow.EnergyKilowattHours.ToArray());
                }
                break;
            case EawEnergyBasis.Assessment:
                foreach(var state in Scenarios)
                    foreach(var flow in state.CarrierLedger)
                        Add(state.CoreScenario,flow.NativeSourceZoneId,null,flow.Use.ToString(),
                            flow.Carrier.ToString(),flow.IsExport,flow.SourceId,flow.Values);
                break;
            case EawEnergyBasis.HourlyGroup when GroupPhysicalDeviceMonths is {PhysicalMonthConserved:true} group:
                foreach(var d in group.Devices)
                    Add(null,d.Device.Owner,d.Device.DeviceId,d.Device.Service,d.Device.Carrier,false,d.Device.Source,d.MonthsKwh);
                break;
            case EawEnergyBasis.HourlyGenerator when PhysicalGeneratorMonths is {PhysicalMonthConserved:true} generators:
                foreach(var d in generators.Devices)
                    Add(null,d.SystemId,d.GeneratorId,"Generation",d.PhysicalCarrier.ToString(),false,
                        generators.AcceptedHourSha256,d.CarrierInputKwh);
                break;
            case EawEnergyBasis.HourlyDevice when PhysicalMonthlyClosure is {PhysicalMonthConserved:true} devices:
                foreach(var d in devices.Devices)
                    Add(null,d.ZoneId,d.DeviceId,d.Service,d.Carrier,false,d.Source,d.MonthsKwh);
                break;
            default: throw new InvalidOperationException("Missing accepted energy evidence for "+basis);
        }
        return rows.AsReadOnly();
    }

    /// <summary>Fingerprint of the frozen EPB Model submitted to Calculate. The ordinary
    /// ModelFingerprint remains the identity of the *execution model* (which may be a
    /// MONTHLY+EPW Stage-H climate bridge); never substitute one for the other.</summary>
    public string? SourceModelFingerprint { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b3DhwServiceReceipt"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b3DhwServiceReceipt")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.DhwOwnership.Receipt? PhysicalDhwServiceReceipt {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4CoolingHours"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4CoolingHours")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.DirectCooling.Hour>? PhysicalCoolingHours {get;init;}
    // Read-only, already accepted physical ventilation receipts; never a second H5057/H5050 purchase.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2AhuHours"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2AhuHours")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.HourReceipt>? PhysicalAhuHours {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4Hf2AirflowHours"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4Hf2AirflowHours")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.PassiveAhu.ZoneAirHour>? PhysicalAirflowHours {get;init;}

    [global::System.Text.Json.Serialization.JsonPropertyName("Ref15b4SharedCoolingHours"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref15b4SharedCoolingHours")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.SharedCooling.Hour>? SharedPhysicalCoolingHours {get;init;}
    /// <summary>Engineering admission of the Actual climate pair only; never a statutory or Ref/Zul result.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ValidatedProductionReceipt? ActualPairValidatedProduction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SixStateProductionReceipt? SixStateProduction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056IndependentMonthlyPlantGroups.Receipt>? IndependentMonthlyPlantSettlements {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5056IndependentMonthlyPlantGroups.Receipt>? IndependentMonthlyReferenceSettlements {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedAllowableDesign.ThermalDesign? IndependentAllowableThermal {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050ApEquivalentServiceSettlement.EquipmentOnlyActualReceipt? EquipmentOnlyActualAdmission { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EawNwgIndependentComparisonData? NwgIndependentComparison { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050T59ApSelection.Receipt? T59ApCompatibility {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IVANCALC.Eaw.Orchestration.H5050T59ApSelection.CarrierOwnershipClimate>? T59CarrierOwnership {get;init;}

    /// <summary>Independent fixed-RK reference plant design; no full Zul energy ledger.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Orchestration.H5050SharedAllowableDesign.Receipt? SharedAllowableDesign {get;init;}
    public EawSystemPresetManifest? SystemPresetManifest { get; init; }
    public EawPhysicalAnalysisData? PhysicalAnalysis { get; init; }
    public EpbThermalBalanceResult? ThermalBalance { get; init; }
    /// <summary>EN15193 actual hourly electrical and thermal source events. This is a
    /// read-only engineering trace; it is NOT an additional H5059/H5050 carrier posting.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<Ivancalc.Epb.En15193.LightingHourResult>>?
        NativeEn15193LightingByZoneId { get; init; }
    public IReadOnlyDictionary<string,double>? NativeEn15193AnnualElectricalKwhByZoneId { get; init; }
    public string? NativeEn15193CarrierOwner { get; init; }
    /// <summary>Accepted native multizone lux controller states. Physical trace
    /// only, excludes any claim of detailed EN15193 Annex F.9 certification.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP05AcceptedLightingByPreparedHour"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP05AcceptedLightingByPreparedHour")] public IReadOnlyList<IReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.EawIso52016GlobalNativeControls.LightingHour>>?
        AcceptedLightingByPreparedHour {get;init;}
    /// <summary>Accepted physical electricity excluding thermal initialization.
    /// This MUST NOT be added to an H5059/H5050 carrier ledger: national method,
    /// rating provenance and unique-device reconciliation remain HOLD.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP05ReadOnlyLightingAnnualElectricityKwhByZoneId"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP05ReadOnlyLightingAnnualElectricityKwhByZoneId")] public IReadOnlyDictionary<string,double>? ReadOnlyLightingAnnualElectricityKwhByZoneId {get;init;}
    /// <summary>WP21 R1 post-commit LIVE fan sub-ledger proof; all-building
    /// H5050 / AC source closure stays HOLD until all device families qualify.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R1LiveFanSourceProof"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R1LiveFanSourceProof")] public IVANCALC.Eaw.Grasshopper.Runtime.LiveSourceExactOwnership.Proof?
        LiveFanSourceProof {get;init;}
    /// <summary>Independent, post-commit original-H5050 generator/auxiliary
    /// reconciliation. This partitioned engineering evidence never represents
    /// a full H5050/AC production qualification.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R1StageBNationalSourceProof"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R1StageBNationalSourceProof")] public IVANCALC.Eaw.Grasshopper.Runtime.NationalReadback.Proof?
        NationalSourceProof {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2UnifiedDeviceEnergyProof"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2UnifiedDeviceEnergyProof")] public IVANCALC.Eaw.Grasshopper.Runtime.UnifiedNationalTransaction.Gate? UnifiedDeviceEnergyProof {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2DNativeNationalProof"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2DNativeNationalProof")] public IVANCALC.Eaw.Grasshopper.Runtime.NativeNationalAcceptance.Proof? NativeNationalPostingProof {get;init;}
    /// <summary>Read-only physical monthly projection of the SAME accepted
    /// EN/ISO device hours; no second ledger or H5050 posting. Regulatory
    /// H5056/H5059 monthly assessments retain their own explicit basis.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2E1PhysicalMonthlyClosure"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2E1PhysicalMonthlyClosure")] public IVANCALC.Eaw.Grasshopper.Runtime.PhysicalDeviceEnergyMonthlyProjector.Proof?
        PhysicalMonthlyClosure {get;init;}

    /// <summary>Read-only projection of the actual group device transactions; never a statutory H5050 result.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21GroupPhysicalDeviceMonths"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21GroupPhysicalDeviceMonths")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.PhysicalDeviceEnergyMonthlyProjector.GroupProof? GroupPhysicalDeviceMonths {get;init;}

    /// <summary>Accepted SAME-HOUR generator/ISO physical receipts; research-only,
    /// never additional H5050 rows or a source-certified AC ledger.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2SameHourGeneratorSource"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2SameHourGeneratorSource")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.SameHourPlantSource.HourReceipt>?
        SameHourGeneratorSourceEvidence {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2SameHourSourceAudit"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2SameHourSourceAudit")] public IVANCALC.Eaw.Grasshopper.Runtime.AcceptedHourPlantAudit.Proof?
        SameHourGeneratorSourceAudit {get;init;}
    /// <summary>Physical generator monthly projection; no national carrier posting.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref14c7PhysicalGeneratorMonths"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref14c7PhysicalGeneratorMonths")] [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IVANCALC.Eaw.Grasshopper.Runtime.PhysicalDeviceEnergyMonthlyProjector.SharedGeneratorProof? PhysicalGeneratorMonths {get;init;}


    /// <summary>WP21 R2C accepted per-hour C4 water-side/pump/generator physical receipts.
    /// These are NEVER H5056/H5059/H5050 national postings.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2CHydronicSource"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2CHydronicSource")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.FixedSpeedSingleBranchHydronicHourSource.HourReceipt>?
        SameHourHydronicSourceEvidence {get;init;}
    [global::System.Text.Json.Serialization.JsonPropertyName("WP21R2CHydronicSourceAudit"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("WP21R2CHydronicSourceAudit")] public IVANCALC.Eaw.Grasshopper.Runtime.HydronicAcceptedHourAudit.Proof?
        SameHourHydronicSourceAudit {get;init;}

    /// <summary>Research-only EN 15316-2 monthly heating PERFORMANCE (not physical emitter loss,
    /// H5056 monthly final energy or an additional generator dispatch). Null when OFF.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2MonthlyHeatingRuntime.Projection? MonthlyEn15316Part2Heating { get; init; }
    /// <summary>Separate, signed, two-pass ISO 52016 hourly emission research comparison. Not part of H505x final energy or Stage3C conservation ledger.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2HourlyRuntime.Projection? HourlyEn15316Part2 { get; init; }
    /// <summary>Separate physical same-state ISO52016 terminal-capacity thermal feedback
    /// and exclusive building auxiliary ledger; null means unconfigured, not zero energy.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part2PhysicalCalculateRuntime.Projection? HourlyEn15316Part2Physical { get; init; }
    /// <summary>Stage 5C cross-domain read-only audit. NEVER another electricity/final-energy posting.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.UnifiedH505xEnergyOwnershipRuntime.Result? UnifiedEnergyOwnership { get; init; }
    public IVANCALC.Eaw.Grasshopper.Runtime.NativeH505xOwnershipRuntime.Result? NativeDeviceOwnership { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5EHeatBasisAndTopology"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5EHeatBasisAndTopology")] public IVANCALC.Eaw.Grasshopper.Runtime.FrozenTopologyHeatBasisRuntime.Result? PhysicalHeatBasisAndTopology { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage5FEquipmentProvenance"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage5FEquipmentProvenance")] public IVANCALC.Eaw.Grasshopper.Runtime.CanonicalEquipmentProvenanceRuntime.Result? PhysicalEquipmentProvenance { get; init; }
    /// <summary>Stage 6A.1 read-only EN 15316-4-1 frozen generator contract audit.
    /// No fuel, useful heat or auxiliary energy is posted by this audit.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerContractRuntime.Result? En15316Part4BoilerContractAudit { get; init; }
    /// <summary>Stage 6B.1 read-only heat pump method/source contract; no new H5050 postings.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpContractRuntime.Result? En15316Part42HeatPumpContractAudit { get; init; }
    /// <summary>Stage 6B.2 source-backed heat pump numerical projection. Diagnostic only;
    /// not the H5056 normative certificate or another electricity posting.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42HeatPumpNumericalRuntime.Result? En15316Part42HeatPumpPhysical { get; init; }
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part42BivalentHourlyRuntime.Result? En15316Part42BivalentPhysical { get; init; }
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerPhysicalRuntime.Result? En15316Part4BoilerPhysical { get; init; }
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part4BoilerMonthlyRuntime.Result? En15316Part4BoilerMonthly { get; init; }
    /// <summary>Separate hourly generator-only research projection; NOT included in H5050 monthly final energy.
    /// Absence indicates no attempted hourly projection.</summary>
    /// <summary>Source-linked ISO52016/EN15316-4-8 physical hourly heat/fuel/auxiliary
    /// ledger. Read-only until same-scenario H5056/H5050 lineage closes.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F3NativeEn48HourlyLedgers"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F3NativeEn48HourlyLedgers")] public IReadOnlyList<IVANCALC.Epb.Core.TechnicalSystems.En48NativeHourlyGenerationLedger>
        NativeEn48HourlyLedgers { get; init; }
        = Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En48NativeHourlyGenerationLedger>();
    /// <summary>Non-additive physical accepted water heat from exactly one
    /// EN48 stove into a unique authored research tank. Not a national H5056 row.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F4AcceptedHydronicStorage"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F4AcceptedHydronicStorage")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.En48HydronicStorageBridge.Receipt>
        AcceptedHydronicStorage { get; init; }
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.En48HydronicStorageBridge.Receipt>();
    /// <summary>One non-additive, source-neutral shared storage physical settlement.
    /// Not an H5056/H5050 service-specific carrier assignment.</summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Stage6F4R1SharedHydronicStorage"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Stage6F4R1SharedHydronicStorage")] public IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.SharedEn48StorageTransaction.Result>
        SharedHydronicStorage { get; init; }
        = Array.Empty<IVANCALC.Eaw.Grasshopper.Runtime.SharedEn48StorageTransaction.Result>();
    public IVANCALC.Eaw.Grasshopper.Runtime.HourlyGenerationProductionRuntime.Projection? HourlyGeneration { get; init; }
    /// <summary>Derived from the SAME hourly generator projection (no second dispatch or duplicate energy).</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.HourlyStorageProductionRuntime.Projection? HourlyStorage { get; init; }
    /// <summary>EN 15316-1 selected-kernel hourly system boundary audit over the SAME generator runs.
    /// No additional generator dispatch, no normative monthly final-energy modification.</summary>
    public IVANCALC.Eaw.Grasshopper.Runtime.En15316Part1Runtime.Projection? HourlyEn15316Part1 { get; init; }
    /// <summary>Unified M2 zone/building summary materialized from ThermalBalance without recalculation.</summary>
    public EpbThermalBalanceSummarySet? ThermalSummary { get; init; }
    public IReadOnlyDictionary<string,EawZoneUseOwnershipData> UseOwnershipByZoneId { get; init; } = new Dictionary<string,EawZoneUseOwnershipData>(StringComparer.Ordinal);
    /// <summary>Stage-F harmonized provenance ledger copied from the immutable model at calculation materialization.</summary>
    public IReadOnlyList<EawProvenanceEntry> Provenance { get; init; } = Array.Empty<EawProvenanceEntry>();
    public string ReportSchemaVersion { get; init; } = "2.0";
}

public sealed record EawResultSummaryData(
    string ScenarioId,
    double? Hwb,
    double? Kb,
    double? Heb,
    double? Hteb,
    double? Keb,
    double? Kteb,
    double? BelEb,
    double? BefEb,
    double? Eeb,
    double? Peb,
    double? PebNonRenewable,
    double? PebRenewable,
    double? Co2Equivalent,
    double? PvExport,
    double? PvGeneration,
    double? PvSelfConsumed,
    double? PvTechnicalExport,
    double? GridElectricityImport,
    double? PvSelfConsumptionPercent,
    double? PvSelfSufficiencyPercent,
    double? TechnicalCo2Equivalent,
    bool Compliant);

public sealed record EawMonthlySeriesData(
    string ScenarioId,
    string MetricId,
    IReadOnlyList<double> Values,
    string Unit)
{
    public double Annual => Values.Sum();
}

public sealed record EawCarrierLedgerData(
    string ScenarioId,
    IReadOnlyList<EawCarrierLedgerRowData> Rows);

public sealed record EawComplianceData(
    string Route,
    bool IsCompliant,
    IReadOnlyList<EawRequirementCheckData> Checks);

public sealed record EawComparisonData(
    string ScenarioId,
    string Scope,
    IReadOnlyDictionary<string, double> AnnualDeltas,
    IReadOnlyList<string> Lines);

public sealed record EawSourceClosure(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.source-closure", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawSourceClosureData? Data { get; init; }
}
public sealed record EawResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawCalculationResultData? Data { get; init; }
}
public sealed record EawScenarioResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.scenario-result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawScenarioResultData? Data { get; init; }
}
public sealed record EawResultSummary(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.result-summary", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawResultSummaryData? Data { get; init; }
}
public sealed record EawMonthlySeries(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.monthly-series", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawMonthlySeriesData? Data { get; init; }
}
public sealed record EawCarrierLedger(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.carrier-ledger", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawCarrierLedgerData? Data { get; init; }
}
public sealed record EawComplianceResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.compliance-result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawComplianceData? Data { get; init; }
}
public sealed record EawComparisonResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.comparison-result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawComparisonData? Data { get; init; }
}
public sealed record EawValidationReplayData(
    string CaseId,
    string Standard,
    string Profile,
    string ReplayMode,
    bool ExecutionSucceeded,
    bool? StrictNumericalAcceptance,
    double? MaximumAbsoluteDelta,
    string Status,
    IReadOnlyList<string> Checks,
    IReadOnlyList<string> EvidenceReferences,
    string Note);

public sealed record EawIdentityResidualData(
    string ScenarioId,
    string IdentityId,
    int? Month,
    double Residual,
    string Unit,
    string Detail);

public sealed record EawIdentityCheckData(
    double Tolerance,
    bool IsValid,
    double MaximumAbsoluteResidual,
    IReadOnlyList<EawIdentityResidualData> Residuals,
    IReadOnlyList<string> Checks,
    IReadOnlyList<string> StructuralIssues);

public sealed record EawValidationReplayResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.validation-replay-result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawValidationReplayData? Data { get; init; }
}
public sealed record EawIdentityCheckResult(string Summary = "", string ValueFingerprint = "", bool IsPlaceholder = true)
    : EawContractValue("eaw.gh.identity-check-result", Summary, ValueFingerprint, IsPlaceholder)
{
    public EawIdentityCheckData? Data { get; init; }
}
