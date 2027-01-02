using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

public enum H5058CoolingSystemKind { None, AirCooledRoomCompression, WaterCooledCentralCompression, RltPlusFanCoilCompression, AbsorptionActivatedSlab, DistrictCooling }
public enum H5058Refrigerant { Unspecified, R134a, R407C, R717, R22 }
public enum H5058CompressorKind { Unspecified, PistonScroll, Screw, Turbo }
public enum H5058CoolingWaterTemperaturePair { Unspecified, C27_33, C40_45 }
public enum H5058ChilledWaterTemperaturePair { Unspecified, C6_0, C14_8 }
public enum H5058RoomUnitKind { Unspecified, SingleSplit, MultiSplit, CompactWindowWall, VariableRefrigerantFlow }
public enum H5058HeatRejectionKind { None, EvaporativeClosed, EvaporativeOpen, Dry }
public enum H5058HeatRejectionEquationMode { Auto, NominalCapacityOperatingTimeEq26, SilentCoolingEq27 }
public enum H5058CoolingOperatingTimeKind { FullyAutomaticDemandControlled, SeasonalNightWeekendShutdown, SeasonalShutdown, YearRound }
public enum H5058RoomFanKind { None, DirectExpansionDucted, DirectExpansionCassette, DirectExpansionWallParapet, ChilledWaterFanCoil6C, ChilledWaterFanCoil14C, ChilledWaterDucted6C }
public enum H5058CoolingTopology { Auto, StaticOrDecentralOnly, RltOnly, CombinedRltAndStatic }
public enum H5058CoolingCapacityResolutionMode { Declared, AnnexAAuto, ValidationFixed }
public enum H5058AirDistributionKind { InsideConditionedInsulated, OutsideInsulated, InsulationUnknown }
public enum H5058RltCoolingMediumKind { None, ChilledWater6_12, ChilledWater14_18, ChilledWater18_20, DirectExpansion, FreeCoolingTower }
public enum H5058HumidityRequirement { None, WithTolerance }
public enum H5058DistributionLocation { InsideBuilding, OutsideBuilding }
public enum H5058StaticCoolingSystemKind { None, ChilledWater6_12, FanCoil8_14, Induction14_18, CoolingCeiling16_18, ActivatedSlab18_20, DirectExpansion }
public enum H5058PartLoadControlKind
{
    Unspecified,
    AirCooledA,
    AirCooledB,
    AirCooledC,
    OnOffSingleZoneD,
    AirCooledE,
    AirCooledF,
    AirCooledG,
    WaterCooledI,
    PistonScrollMultistageII,
    WaterCooledIII,
    WaterCooledIV,
    ScrewSlideSingleStageV,
    WaterCooledVI,
    LibrAbsorptionVII,
}
public enum H5058PumpAdaptation { UnknownOrNotAdapted, KnownOptimal, ElectronicallyAdapted }
public enum H5058PumpControlKind { Uncontrolled, Controlled }
public enum H5058PumpCircuitKind { Static, Rlt }
public enum H5058PumpValveKind { None, ThrottleOnOff, ThreeWayDiverting, ContinuousThrottleAuthority04 }
public enum H5058BuildingUseKind { Office, Education, Hospital, CareHome, Accommodation, Restaurant, Assembly, Sports, Retail }
public enum H5058CoolingWaterOperationKind { Unspecified, ConstantEvaporative, ConstantDry, VariableEvaporative, VariableDry }
public enum H5058HeatingMediumInletTemperature { Unspecified, C80, C90, C110, C130 }
public enum H5058PumpComponent { None, PlateEvaporator, TubeEvaporator, Condenser, CentralAirCooler, CentralAirHeater, InductionUnit, CoolingCeilingOrConvector, ThrottleOnOffValve, ThreeWayDivertingValve, ClosedCoolingTower, OpenCoolingTower, WaterWaterHeatExchanger, HydraulicTransfer, CheckValve }


/// <summary>Typed physical pump-circuit definition for H 5058-1:2025-10 Eq. (32)-(60).</summary>
public sealed record H5058PumpCircuitDefinition(
    H5058PumpComponent GeneratorHeatExchanger,
    H5058PumpValveKind ControlValve,
    H5058PumpComponent ConsumerHeatExchanger,
    bool HydraulicallyBalanced = true,
    bool ExistingBuilding = true,
    H5058PumpAdaptation Adaptation = H5058PumpAdaptation.KnownOptimal,
    H5058PumpControlKind PumpControl = H5058PumpControlKind.Controlled,
    double? DeclaredNominalElectricalPowerKilowatts = null,
    double? DeclaredDesignPressurePascal = null,
    double? DeclaredDesignVolumeFlowCubicMetresPerSecond = null,
    double? OverflowLoadFactor = null,
    double? MinimumFlowCubicMetresPerSecond = null,
    string SourceNote = "Project-specific H 5058 pump circuit")
{
    /// <summary>Building-side design cooling duty for a purchased-chilled-water static circuit.
    /// H 5058-1:2025-10 p. 31 Eq. (51) needs this duty. The machine formulas on p. 30
    /// Eq. (45)-(48) do not size the building-side district transfer circuit.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DistrictTransferDesignCoolingKilowatts { get; init; }
}

/// <summary>Annual operating-hour distribution in ten 10 %-load bins for normative PLVav.</summary>
public sealed record H5058PartLoadHistogram(IReadOnlyList<double> OperatingHoursByTenPercentBin);

/// <summary>Optional physical generator entry for Eq. (20) nominal-capacity allocation.</summary>
public sealed record H5058GeneratorMachineDefinition(
    string Id,
    double NominalCoolingCapacityKilowatts,
    H5058CoolingSystemKind? SystemKind = null,
    H5058Refrigerant Refrigerant = H5058Refrigerant.Unspecified,
    H5058CompressorKind CompressorKind = H5058CompressorKind.Unspecified,
    H5058CoolingWaterTemperaturePair CoolingWaterTemperatures = H5058CoolingWaterTemperaturePair.Unspecified,
    H5058ChilledWaterTemperaturePair ChilledWaterTemperatures = H5058ChilledWaterTemperaturePair.Unspecified,
    H5058RoomUnitKind RoomUnitKind = H5058RoomUnitKind.Unspecified,
    H5058PartLoadControlKind PartLoadControlKind = H5058PartLoadControlKind.Unspecified,
    H5058CoolingWaterOperationKind CoolingWaterOperation = H5058CoolingWaterOperationKind.Unspecified,
    H5058BuildingUseKind? BuildingUse = null,
    bool? RltHeatRecoveryPresent = null,
    H5058HeatingMediumInletTemperature AbsorptionHeatingMediumInletTemperature = H5058HeatingMediumInletTemperature.Unspecified,
    double? DeclaredEnergyEfficiencyRatio = null,
    double? DeclaredAbsorptionThermalRatio = null,
    bool UseNormativeDefaults = true);

/// <summary>Physical cooling-system assignment. Published H 5058-2 output values are never stored in production definitions.</summary>
public sealed record H5058CoolingDefinition(
    IReadOnlyList<ZoneId> ZoneIds,
    H5058CoolingSystemKind SystemKind,
    string SourceId,
    double GenerationEnergyEfficiencyRatio = 3.0,
    double DistributionEfficiency = 0.95,
    double EmissionEfficiency = 0.95,
    double AbsorptionThermalCoefficientOfPerformance = 0.70,
    double AuxiliaryFraction = 0.03,
    H5050EnergyCarrier FinalEnergyCarrier = H5050EnergyCarrier.Electricity,
    bool SourceInputsClosed = false,
    string SourceNote = "Project-specific H 5058 definition",
    bool UseNormativeGenerationDefaults = false,
    H5058Refrigerant Refrigerant = H5058Refrigerant.Unspecified,
    H5058CompressorKind CompressorKind = H5058CompressorKind.Unspecified,
    H5058CoolingWaterTemperaturePair CoolingWaterTemperatures = H5058CoolingWaterTemperaturePair.Unspecified,
    H5058ChilledWaterTemperaturePair ChilledWaterTemperatures = H5058ChilledWaterTemperaturePair.Unspecified,
    H5058RoomUnitKind RoomUnitKind = H5058RoomUnitKind.Unspecified,
    H5058PartLoadControlKind PartLoadControlKind = H5058PartLoadControlKind.Unspecified,
    double PartLoadFactor = 1.0,
    H5058HeatRejectionKind HeatRejectionKind = H5058HeatRejectionKind.None,
    bool HeatRejectionAdditionalSilencer = false,
    double HeatRejectionPartLoadFactor = 1.0,
    H5058RoomFanKind RoomFanKind = H5058RoomFanKind.None,
    double StaticCoolingPumpEnergyRatio = 0.0,
    double RltCoolingPumpEnergyRatio = 0.0,
    bool UseDistrictCoolingSupplyFactor = true,
    H5058PartLoadHistogram? PartLoadHistogram = null,
    double RegulationFactor = 1.25,
    H5058CoolingTopology CoolingTopology = H5058CoolingTopology.Auto,
    H5058AirDistributionKind AirDistributionKind = H5058AirDistributionKind.InsideConditionedInsulated,
    H5058RltCoolingMediumKind RltCoolingMedium = H5058RltCoolingMediumKind.None,
    H5058HumidityRequirement RltHumidityRequirement = H5058HumidityRequirement.None,
    H5058DistributionLocation RltDistributionLocation = H5058DistributionLocation.InsideBuilding,
    H5058StaticCoolingSystemKind StaticCoolingSystem = H5058StaticCoolingSystemKind.None,
    double NominalCoolingCapacityKilowatts = 0.0,
    H5058CoolingWaterOperationKind CoolingWaterOperation = H5058CoolingWaterOperationKind.Unspecified,
    H5058BuildingUseKind BuildingUse = H5058BuildingUseKind.Office,
    bool RltHeatRecoveryPresent = false,
    H5058HeatingMediumInletTemperature AbsorptionHeatingMediumInletTemperature = H5058HeatingMediumInletTemperature.C80,
    IReadOnlyList<H5058GeneratorMachineDefinition>? GeneratorMachines = null,
    H5058HeatRejectionEquationMode HeatRejectionEquationMode = H5058HeatRejectionEquationMode.Auto,
    H5058CoolingOperatingTimeKind CoolingOperatingTimeKind = H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled,
    double NightSetbackHoursPerDay = 0.0,
    double WeekendSetbackHoursPerWeek = 0.0,
    H5058PumpCircuitDefinition? StaticPumpCircuit = null,
    H5058PumpCircuitDefinition? RltPumpCircuit = null)
{
    /// <summary>Ownership of nominal generator capacity. AnnexAAuto is resolved before H 5058 generation/auxiliary calculations.</summary>
    public H5058CoolingCapacityResolutionMode CapacityResolutionMode { get; init; } = H5058CoolingCapacityResolutionMode.Declared;
    public string CapacityResolutionSource { get; init; } = "DECLARED_OR_PROJECT";
    /// <summary>Declared whole-unit rated EER for the monthly single DX generator, retaining the existing normative part-load selector. Not the hourly compressor-only rating.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DeclaredMonthlyRatedEer {get;init;}
    /// <summary>Explicit physical heat-generator owner for comparative Annex B shared heat.
    /// An equal carrier alone does not establish a shared source. Null leaves this route unadmitted.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? AnnexBSharedHeatGeneratorId { get; init; }
    /// <summary>Explicit physical circuit roster; null retains the existing two-circuit route.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5058IndependentPumpDefinition>? IndependentPumps { get; init; }

}

/// <summary>Typed monthly ledger for H 5058-1:2025-10 Eq. (1)-(18).</summary>
public sealed record H5058GeneratorMachineResult(
    string Id,
    H5058CoolingSystemKind SystemKind,
    double NominalCoolingCapacityKilowatts,
    double NominalCapacityAllocationFraction,
    double AnnualAllocatedGeneratorUsefulCoolingKilowattHours,
    MonthlyValues<EnergyKWh> MonthlyAllocatedGeneratorUsefulCooling,
    double? EnergyEfficiencyRatio,
    double? AbsorptionThermalRatio,
    double PartLoadFactor,
    double? HeatRejectionPartLoadFactor,
    MonthlyValues<EnergyKWh> MonthlyFinalEnergy,
    double AnnualFinalEnergyKilowattHours,
    string NominalCoefficientSource,
    string PartLoadSource);

/// <summary>Typed annual and monthly ledger for H 5058-1:2025-10 Eq. (19)-(25).</summary>
public sealed record H5058Eq19To25GenerationLedger(
    double AnnualRltGeneratorUsefulCoolingKilowattHours,
    double AnnualStaticGeneratorUsefulCoolingKilowattHours,
    double AnnualTotalGeneratorUsefulCoolingKilowattHours,
    IReadOnlyList<H5058GeneratorMachineResult> Machines,
    MonthlyValues<EnergyKWh> MonthlyGenerationFinalEnergy,
    double AnnualGenerationFinalEnergyKilowattHours,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote);


/// <summary>Per-machine nominal heat-rejection contribution for H 5058-1:2025-10 Eq. (26), (28) and (29).</summary>
public sealed record H5058HeatRejectionMachineResult(
    string Id,
    H5058CoolingSystemKind SystemKind,
    double NominalCoolingCapacityKilowatts,
    double? EnergyEfficiencyRatio,
    double? AbsorptionThermalRatio,
    double NominalHeatRejectionCapacityKilowatts,
    double HeatRejectionPartLoadFactor,
    double AnnualHeatRejectionElectricityKilowattHours,
    string CapacitySource,
    string PartLoadSource);

/// <summary>Typed annual/monthly ledger for H 5058-1:2025-10 Eq. (26)-(31).</summary>
public sealed record H5058Eq26To31AuxiliaryLedger(
    H5058HeatRejectionKind HeatRejectionKind,
    H5058HeatRejectionEquationMode HeatRejectionEquationMode,
    double SpecificHeatRejectionElectricityRatio,
    MonthlyValues<DurationHours> MonthlyCoolingOperatingHours,
    double AnnualCoolingOperatingHours,
    IReadOnlyList<H5058HeatRejectionMachineResult> HeatRejectionMachines,
    double TotalNominalHeatRejectionCapacityKilowatts,
    double AnnualHeatRejectionElectricityKilowattHours,
    MonthlyValues<EnergyKWh> MonthlyHeatRejectionElectricity,
    H5058RoomFanKind RoomFanKind,
    double RoomFanSpecificEnergyRatio,
    double DailyRltOperatingHours,
    MonthlyValues<DaysPerMonth> MonthlyUsageDays,
    MonthlyValues<EnergyKWh> MonthlyRoomFanElectricity,
    double AnnualRoomFanElectricityKilowattHours,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote);


/// <summary>Typed per-circuit ledger for H 5058-1:2025-10 Eq. (32)-(60).</summary>
public sealed record H5058PumpCircuitLedger(
    H5058PumpCircuitKind CircuitKind,
    bool Enabled,
    double NominalMachineCapacityKilowatts,
    double DesignCoolingCapacityKilowatts,
    double TemperatureSpreadKelvin,
    double DesignVolumeFlowCubicMetresPerSecond,
    double DesignPressurePascal,
    double ConditionedFloorAreaSquareMetres,
    double GeneratorHeatExchangerPressureDropKilopascal,
    double ControlValvePressureDropKilopascal,
    double ConsumerHeatExchangerPressureDropKilopascal,
    double HydraulicPowerKilowatts,
    double HydraulicBalancingFactor,
    double PumpEfficiencyFactor,
    bool UsedDeclaredNominalElectricalPower,
    double? DeclaredNominalElectricalPowerKilowatts,
    double PumpAdaptationFactor,
    double BuildingFactor,
    double ControlCoefficient1,
    double ControlCoefficient2,
    MonthlyValues<DurationHours> MonthlyOperatingHours,
    MonthlyValues<EnergyKWh> MonthlyGeneratorUsefulCooling,
    MonthlyValues<DimensionlessFraction> MonthlyLoadFactor,
    MonthlyValues<DimensionlessFraction> MonthlyDistributionEffortFactor,
    MonthlyValues<EnergyKWh> MonthlyHydraulicEnergy,
    MonthlyValues<EnergyKWh> MonthlyPumpElectricity,
    double AnnualPumpElectricityKilowattHours,
    bool SourceInputsClosed,
    string SourceNote);

/// <summary>Typed hydraulic-pump ledger for H 5058-1:2025-10 Eq. (32)-(60).</summary>
public sealed record H5058Eq32To60PumpLedger(
    H5058PumpCircuitLedger StaticCircuit,
    H5058PumpCircuitLedger RltCircuit,
    double AnnualStaticPumpElectricityKilowattHours,
    double AnnualRltPumpElectricityKilowattHours,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote);


/// <summary>Typed final monthly/annual ledger for H 5058-1:2025-10 Eq. (61)-(64).</summary>
public sealed record H5058Eq61To64FinalLedger(
    MonthlyValues<EnergyKWh> MonthlyCompressionMachineElectricity,
    MonthlyValues<EnergyKWh> MonthlyAbsorptionMachineHeat,
    MonthlyValues<EnergyKWh> MonthlyHeatRejectionElectricity,
    MonthlyValues<EnergyKWh> MonthlyRltPumpElectricity,
    MonthlyValues<EnergyKWh> MonthlyStaticPumpElectricity,
    MonthlyValues<EnergyKWh> MonthlyRoomFanElectricity,
    MonthlyValues<EnergyKWh> MonthlyAirTransportCoolingElectricity,
    MonthlyValues<EnergyKWh> MonthlyDistrictCoolingEnergy,
    MonthlyValues<EnergyKWh> MonthlyCoolingEnergyDemand,
    MonthlyValues<EnergyKWh> MonthlyNonNormativeAuxiliaryEnergyExcluded,
    double AnnualCompressionMachineElectricityKilowattHours,
    double AnnualAbsorptionMachineHeatKilowattHours,
    double AnnualHeatRejectionElectricityKilowattHours,
    double AnnualRltPumpElectricityKilowattHours,
    double AnnualStaticPumpElectricityKilowattHours,
    double AnnualRoomFanElectricityKilowattHours,
    double AnnualAirTransportCoolingElectricityKilowattHours,
    double AnnualDistrictCoolingEnergyKilowattHours,
    double AnnualCoolingEnergyDemandKilowattHours,
    double ConditionedGrossFloorAreaSquareMetres,
    double SpecificAnnualCoolingEnergyDemandKilowattHoursPerSquareMetre,
    double AnnualCoolingTechnologyEnergyDemandKilowattHours,
    double SpecificAnnualCoolingTechnologyEnergyDemandKilowattHoursPerSquareMetre,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote);

public sealed record H5058Eq1To18MonthlyLedger(
    MonthlyValues<EnergyKWh> RawCoolingDemand,
    MonthlyValues<EnergyKWh> RecoverableDhwGains,
    MonthlyValues<EnergyKWh> RawCoolingGains,
    MonthlyValues<EnergyKWh> ModifiedCoolingGains,
    MonthlyValues<EnergyKWh> CoolingLosses,
    MonthlyValues<DimensionlessFraction> CoolingNumericalParameter,
    MonthlyValues<EnergyKWh> CorrectedCoolingDemand,
    MonthlyValues<EnergyKWh> RltCoolingAtSite,
    MonthlyValues<EnergyKWh> RltRoomCooling,
    MonthlyValues<EnergyKWh> RltAirEmissionLoss,
    MonthlyValues<EnergyKWh> RltAirDistributionLoss,
    MonthlyValues<EnergyKWh> RltTotalUsefulCooling,
    MonthlyValues<EnergyKWh> StaticUsefulCooling,
    MonthlyValues<EnergyKWh> UnallocatedCorrectedCooling,
    MonthlyValues<EnergyKWh> RltWaterEmissionLoss,
    MonthlyValues<EnergyKWh> RltWaterDistributionLoss,
    MonthlyValues<EnergyKWh> RltStorageLoss,
    MonthlyValues<EnergyKWh> RltGeneratorUsefulCooling,
    MonthlyValues<EnergyKWh> StaticEmissionLoss,
    MonthlyValues<EnergyKWh> StaticDistributionLoss,
    MonthlyValues<EnergyKWh> StaticStorageLoss,
    MonthlyValues<EnergyKWh> StaticGeneratorUsefulCooling,
    MonthlyValues<EnergyKWh> TotalGeneratorUsefulCooling,
    MonthlyValues<DimensionlessFraction> CoolingPeriodFraction,
    MonthlyValues<DaysPerMonth> CoolingDays,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote)
{
    // Null on the unchanged normative and historical routes. These receipts
    // preserve the printed calendar alongside a conditional engineering estimate.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<H5058ConditionalCoolingMonth>? ConditionalCalendar {get;init;}
}

public sealed record H5058ConditionalCoolingMonth(int Month,double SourceFraction,double CandidateFraction,
    double GeneratorUsefulKwh,double AvailableHours,double NominalCapacityKw)
{
    public const string ProfileId="AT2025-H5058-CONDITIONAL-AUTOMATIC-AVAILABILITY-v1";
    public static H5058ConditionalCoolingMonth? TryCreate(int month,double sourceFraction,double generatorUsefulKwh,
        double availableHours,double nominalCapacityKw)
    {
        if(month is <1 or >12||!double.IsFinite(sourceFraction)||sourceFraction<0||sourceFraction>1||
           !double.IsFinite(generatorUsefulKwh)||generatorUsefulKwh<0||!double.IsFinite(availableHours)||availableHours<0||
           !double.IsFinite(nominalCapacityKw)||nominalCapacityKw<=0)
            throw new ArgumentException("Invalid conditional cooling calendar boundary.");
        var capacity=availableHours*nominalCapacityKw;
        return sourceFraction<=1e-12&&generatorUsefulKwh>1e-9&&availableHours>0&&double.IsFinite(capacity)&&
            generatorUsefulKwh<=capacity+1e-8?new(month,sourceFraction,1,generatorUsefulKwh,availableHours,nominalCapacityKw):null;
    }
}

public sealed record H5058ZoneResult(
    ZoneId ZoneId,
    H5058CoolingSystemKind SystemKind,
    MonthlyValues<EnergyKWh> UsefulCoolingDemand,
    MonthlyValues<EnergyKWh> RltUsefulCoolingDemand,
    MonthlyValues<EnergyKWh> GenerationInput,
    MonthlyValues<EnergyKWh> AuxiliaryEnergy,
    MonthlyValues<EnergyKWh> FanCoolingEnergy,
    MonthlyValues<EnergyKWh> CoolingFinalEnergy,
    H5050EnergyCarrier FinalEnergyCarrier,
    bool SourceInputsClosed,
    string CoverageNote,
    MonthlyValues<EnergyKWh>? HeatRejectionEnergy = null,
    MonthlyValues<EnergyKWh>? StaticPumpEnergy = null,
    MonthlyValues<EnergyKWh>? RltPumpEnergy = null,
    MonthlyValues<EnergyKWh>? RoomFanEnergy = null,
    MonthlyValues<DimensionlessFraction>? CoolingPeriodFraction = null,
    MonthlyValues<DaysPerMonth>? CoolingDaysPerMonth = null)
{
    public MonthlyValues<EnergyKWh> HeatRejection => HeatRejectionEnergy ?? MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> StaticPump => StaticPumpEnergy ?? MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> RltPump => RltPumpEnergy ?? MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<EnergyKWh> RoomFan => RoomFanEnergy ?? MonthlyValues<EnergyKWh>.Zero;
    public MonthlyValues<DimensionlessFraction> CoolingPeriod => CoolingPeriodFraction ?? MonthlyValues<DimensionlessFraction>.Zero;
    public MonthlyValues<DaysPerMonth> CoolingDays => CoolingDaysPerMonth ?? MonthlyValues<DaysPerMonth>.Zero;
    public H5058Eq1To18MonthlyLedger? Eq1To18 { get; init; }
    public H5058Eq19To25GenerationLedger? Eq19To25 { get; init; }
    public H5058Eq26To31AuxiliaryLedger? Eq26To31 { get; init; }
    public H5058Eq32To60PumpLedger? Eq32To60 { get; init; }
    public H5058Eq61To64FinalLedger? Eq61To64 { get; init; }
    public string ExecutionProfileId { get; init; } = H5058ExecutionProfiles.ReconciledProduction.ProfileId;
}

public sealed record H5058CoolingResult(
    IReadOnlyList<H5058ZoneResult> Zones,
    IReadOnlyList<Diagnostic> Diagnostics,
    bool SourceSurfaceClosed,
    bool H5058_2NumericallyAccepted)
{
    public string ExecutionProfileId { get; init; } = H5058ExecutionProfiles.ReconciledProduction.ProfileId;
    public bool IsCalculated => Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
    public bool FinalEnergyIntegrated => IsCalculated && Diagnostics.All(x => x.Code != "EAW-H5058-INPUT-001");
    public IReadOnlyList<H5058ResidentialFanOnlyReceipt> ResidentialFanOnly { get; init; } = Array.Empty<H5058ResidentialFanOnlyReceipt>();
    public MonthlyValues<EnergyKWh> TotalFinalEnergy => Sum(Zones.Select(x => x.CoolingFinalEnergy).Concat(ResidentialFanOnly.Select(x=>x.Electricity)));
    private static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> xs)
    {
        var v = new double[12]; foreach (var x in xs) for (var i = 0; i < 12; i++) v[i] += x[i]; return new MonthlyValues<EnergyKWh>(v);
    }
}

public sealed record H5058ResidentialFanOnlyReceipt(ZoneId ZoneId, MonthlyValues<EnergyKWh> Electricity);
