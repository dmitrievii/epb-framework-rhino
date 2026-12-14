namespace IVANCALC.Eaw.Grasshopper.Enums;

public enum BuildingCategory
{
    Automatic = 0,
    ResidentialBuilding = 1,
    NonResidentialBuilding = 2,
}

public enum ClimateBasis
{
    Site = 0,
    Reference = 1,
}

public enum ThermalMassClass
{
    Automatic = 0,
    Light = 1,
    Medium = 2,
    Heavy = 3,
}

public enum BoundaryType
{
    OutdoorAir = 0,
    Ground = 1,
    UnconditionedSpace = 2,
    AdjacentConditionedZone = 3,
    AdjacentBuilding = 4,
}

public enum OpaqueConstructionType
{
    Wall = 0,
    Roof = 1,
    Floor = 2,
    Ceiling = 3,
    Door = 4,
    Other = 5,
}

public enum FixedShadingSource
{
    None = 0,
    GeometryAngles = 1,
    Declared = 2,
}

public enum SolarProtectionControl
{
    None = 0,
    Manual = 1,
    IrradianceControlled = 2,
    TemperatureControlled = 3,
    ScheduleControlled = 4,
}

public enum SolarProtectionType
{
    None = 0,
    ExternalBlind = 1,
    ExternalShutter = 2,
    Awning = 3,
    InternalBlind = 4,
    BetweenGlass = 5,
    Custom = 6,
}

public enum SolarProtectionColour
{
    VeryLight = 0,
    Light = 1,
    Medium = 2,
    Dark = 3,
    Custom = 4,
}

public enum ProfileOverridePolicy
{
    NormativeOnly = 0,
    DeclaredProjectData = 1,
    ValidationOnly = 2,
}

public enum VentilationMode
{
    Natural = 0,
    Mechanical = 1,
    Mixed = 2,
}

public enum HeatRecoveryType
{
    None = 0,
    Sensible = 1,
    Enthalpy = 2,
}

public enum GroundHeatExchangerType
{
    None = 0,
    AirGroundHeatExchanger = 1,
}

public enum LightingCalculationMode
{
    FastTrack = 0,
    Benchmark = 1,
    DeclaredValidation = 2,
}

public enum RoomLoadTreatment
{
    Standard = 0,
    ExhaustLuminaire = 1,
}

public enum HeatingService
{
    SpaceHeating = 0,
    DomesticHotWater = 1,
    Combined = 2,
}

public enum RltSystemKind
{
    AirRenewal = 0,
    ConstantVolumeProcess = 1,
    VariableVolumeProcess = 2,
}

public enum RltConditioning
{
    None = 0,
    Heating = 1,
    HeatingHumidificationCooling = 2,
}


public enum AirHeatingTopology
{
    None = 0,
    CentralOutdoorAirIndirect = 1,
    CentralOutdoorAirDirect = 2,
    CentralOutdoorAirCombined = 3,
    CentralMixedAir = 4,
    CentralRecirculation = 5,
}

public enum AirDistributionLossKind
{
    InsideConditionedZone = 0,
    OutsideConditionedExactSurface = 1,
    OutsideConditionedInsulatedDefault = 2,
    OutsideConditionedUnknownInsulationDefault = 3,
}

public enum FrostPreheaterControlKind
{
    None = 0,
    Uncontrolled = 1,
    Controlled = 2,
}

public enum CoolingSystemKind
{
    AirCooledRoomCompression = 0,
    WaterCooledCentralCompression = 1,
    RltPlusFanCoilCompression = 2,
    AbsorptionActivatedSlab = 3,
    DistrictCooling = 4,
    Passive = 5,
}

public enum HeatSource
{
    OutdoorAir = 0,
    Groundwater = 1,
    Ground = 2,
    ExhaustAir = 3,
    Wastewater = 4,
    Other = 5,
}

public enum HeatSink
{
    Water35 = 0,
    Water45 = 1,
    Water55 = 2,
    Water65 = 3,
    DirectAir = 4,
    DomesticHotWater = 5,
}

public enum HeatPumpConstructionPeriod
{
    UpTo1978 = 0,
    From1979To1994 = 1,
    From1995To2004 = 2,
    From2005To2016 = 3,
    From2017To2022 = 4,
    From2023To2024 = 5,
    From2025 = 6,
}

public enum HeatPumpOperatingMode
{
    Monovalent = 0,
    BivalentAlternative = 1,
    BivalentParallel = 2,
    BivalentPartParallel = 3,
}

public enum BivalentOperatingMode
{
    Alternative = 0,
    Parallel = 1,
    PartParallel = 2,
}

public enum DistrictHeatStage
{
    Primary = 0,
    Secondary = 1,
    Tertiary = 2,
    TwoPipe = 3,
}

public enum BatteryDispatchStrategy
{
    SelfConsumptionPriority = 0,
    SolargebotMonthlyBalance = 1,
    CustomDeclared = 2,
}

public enum ChpTechnology
{
    CogenerationUnit = 0,
    HydrogenFuelCell = 1,
}

public enum EnergyCarrier
{
    Electricity = 0,
    NaturalGas = 1,
    HeatingOil = 2,
    Coal = 3,
    SolidBiogenic = 4,
    LiquidBiogenic = 5,
    DistrictHeat = 6,
    DistrictCooling = 7,
    Hydrogen = 8,
    EnvironmentalHeat = 9,
    SolarThermal = 10,
    PhotovoltaicGeneration = 11,
    ChpElectricityYield = 12,
}

public enum EnergyService
{
    SpaceHeating = 0,
    DomesticHotWater = 1,
    Cooling = 2,
    Ventilation = 3,
    Humidification = 4,
    Lighting = 5,
    Auxiliary = 6,
    Generation = 7,
    Export = 8,
}

public enum HumidityRequirement
{
    None = 0,
    WithTolerance = 1,
    WithoutTolerance = 2,
}

public enum HumidifierKind
{
    None = 0,
    Evaporative = 1,
    Steam = 2,
}

public enum EvaporativeHumidifierType
{
    ContactOrTrickle = 0,
    RecirculatingSpray = 1,
    HighPressure = 2,
}

public enum EvaporativeControlKind
{
    Unregulated = 0,
    ValveControlled = 1,
    Cycled = 2,
    SpeedControlled = 3,
}

public enum SteamHumidifierTechnology
{
    ElectricElectrodeOrResistance = 0,
    GasRawWaterCondensingBased = 1,
    OilRawWaterCondensingBased = 2,
    DistrictSteamWithoutJacket = 3,
    DistrictSteamWithJacket = 4,
}

public enum CalculationScenario
{
    Real_RK = 0,
    Real_SK = 1,
    Reference_RK = 2,
    Reference_SK = 3,
    Allowable_RK = 4,
    Allowable_SK = 5,
}

public enum RequirementRoute
{
    Automatic = 0,
    Residential = 1,
    NonResidential = 2,
}

public enum ExportFormat
{
    Csv = 0,
    JsonEvidence = 1,
    PdfReportData = 2,
    ZipEvidenceBundle = 3,
}

public enum SourceClosureStatus
{
    SourceExact = 0,
    ReconciledProduction = 1,
    ValidationOnly = 2,
    SourceOpen = 3,
    Blocked = 4,
}

public enum DiagnosticSeverity
{
    Information = 0,
    Warning = 1,
    Error = 2,
}

public enum ValidationReplayProfile
{
    Part1Production = 0,
    ReconciledProduction = 1,
    Part2Compatibility = 2,
}

public enum ComparisonScope
{
    Summary = 0,
    MonthlyMetrics = 1,
    CarrierLedger = 2,
    Compliance = 3,
}

public enum ThermalBridgeKind
{
    Linear = 0,
    Point = 1,
}

public enum ThermalBridgeValueSource
{
    NormativeTable = 0,
    CalculatedDeclared = 1,
}

public enum ProfileSource
{
    Normative = 0,
    DeclaredValidation = 1,
}

public enum CollectorService
{
    DomesticHotWater = 0,
    SpaceHeating = 1,
    Combined = 2,
}

public enum PvInstallationType
{
    Unventilated = 0,
    Ventilated = 1,
    FreeStanding = 2,
    CustomDeclared = 3,
}

public enum BoilerType
{
    Standard = 0,
    LowTemperature = 1,
    Condensing = 2,
    CombinationInstantaneous = 3,
    SolidHandFed = 4,
    PelletAutomatic = 5,
    PelletCondensing = 6,
    WoodChipAutomatic = 7,
}

public enum ChpLoadControl
{
    NonModulating = 0,
    Modulating = 1,
}

public enum ChpOperatingMode
{
    HeatLed = 0,
    ElectricityLed = 1,
    DeclaredSchedule = 2,
}

public enum HeatingGeneratorType
{
    Boiler = 0,
    HeatPump = 1,
    DistrictHeat = 2,
    ElectricHeating = 3,
    Bivalent = 4,
    Chp = 5,
}

public enum CoolingGeneratorType
{
    CompressionAirCooled = 0,
    CompressionWaterCooled = 1,
    Absorption = 2,
    DistrictCooling = 3,
    Passive = 4,
}

public enum CalculationStatus
{
    NotRun = 0,
    Queued = 1,
    Running = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5,
}
