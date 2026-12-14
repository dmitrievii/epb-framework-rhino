using System.ComponentModel;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Detached UI draft only. Existing System Set fields remain the single persistence authority.
public sealed class NormativeVentilationDraft
{
    public enum SystemTypeIdChoice { NATURAL, MECHANICAL_AIR_RENEWAL, MECHANICAL_AIR_RENEWAL_NO_HR }
    public enum AirflowModeChoice { AUTOMATIC, CUSTOM }
    public enum HeatRecoveryModeChoice { TEMPLATE, NONE, SENSIBLE, HEAT_AND_MOISTURE }
    public enum FanDefinitionModeChoice { NORMATIVE_SFP, CUSTOM_SFP, PRESSURE_EFFICIENCY, RESIDENTIAL_LE_EFH_DECENTRALIZED, RESIDENTIAL_LE_CENTRAL_MFH, LOCAL_MONTHLY_PLANT }
    public enum AirTreatmentModeChoice { TEMPLATE, NONE, HEATING, HEATING_HUMIDIFICATION_COOLING }
    [Category("Installation")] public SystemTypeIdChoice SystemTypeId {get;set;} = SystemTypeIdChoice.NATURAL;
    [Category("Airflow")] public AirflowModeChoice AirflowMode {get;set;} = AirflowModeChoice.AUTOMATIC;
    [Category("Airflow")] public double? DesignAirFlowCubicMetresPerHour {get;set;} = null;
    [Category("Airflow")] public double MechanicalCoverageFraction {get;set;} = 1;
    [Category("Heat recovery")] public HeatRecoveryModeChoice HeatRecoveryMode {get;set;} = HeatRecoveryModeChoice.TEMPLATE;
    [Category("Heat recovery")] public double? HeatRecoveryTemperatureEfficiency {get;set;} = null;
    [Category("Heat recovery")] public double? HeatRecoveryMoistureEfficiency {get;set;} = null;
    [Category("Heat recovery")] [Description("Empty inherits the source duct correction; separate from product heat-recovery efficiency.")] public double? HeatRecoveryDuctCorrectionFactor {get;set;}
    [Category("Fans")] public FanDefinitionModeChoice FanDefinitionMode {get;set;} = FanDefinitionModeChoice.NORMATIVE_SFP;
    [Category("Fans")] public double? SupplySpecificFanPower {get;set;} = null;
    [Category("Fans")] public double? ExtractSpecificFanPower {get;set;} = null;
    [Category("Fans")] public double? SupplyPressureRisePascal {get;set;} = null;
    [Category("Fans")] public double? ExtractPressureRisePascal {get;set;} = null;
    [Category("Fans")] public double? SupplyFanEfficiency {get;set;} = null;
    [Category("Fans")] public double? ExtractFanEfficiency {get;set;} = null;
    [Category("Heat recovery")] public bool? SummerBypassAvailable {get;set;} = null;
    [Category("Heat recovery")] public double GroundHeatExchangerEfficiencyHeating {get;set;} = 0;
    [Category("Heat recovery")] public double GroundHeatExchangerEfficiencyCooling {get;set;} = 0;
    [Category("Air treatment")] public AirTreatmentModeChoice AirTreatmentMode {get;set;} = AirTreatmentModeChoice.TEMPLATE;
    [Category("Air treatment")] public double? HeatingSupplyTemperatureLimitCelsius {get;set;} = null;
    [Category("Air treatment")] public double? CoolingSupplyTemperatureLimitCelsius {get;set;} = null;
    [Category("Airflow")] public bool? NightVentilationAvailable {get;set;} = null;
    [Category("Installation")] public H5057SystemKind? SystemKind {get;set;} = null;
    [Browsable(false)] public AhuPhysicalSectionsDraft HourlySections {get;set;}=new();
    [Browsable(false)] public H5057HumidifierDefinition? Humidifier {get;set;}
    [Browsable(false)] public H5057AirHeatingDefinition? AirHeating {get;set;}
    public EawVentilationPhysicalCustomization Build(string source)
    {
        static bool P(double? x)=>x is double d&&double.IsFinite(d)&&d>0;
        static bool F(double? x)=>x is double d&&double.IsFinite(d)&&d>=0&&d<=1;
        if(string.IsNullOrWhiteSpace(source)||!F(MechanicalCoverageFraction)||!F(GroundHeatExchangerEfficiencyHeating)||!F(GroundHeatExchangerEfficiencyCooling))throw new ArgumentException("Supply a source and fractions within [0,1].");
        if(AirflowMode==AirflowModeChoice.CUSTOM?!P(DesignAirFlowCubicMetresPerHour):DesignAirFlowCubicMetresPerHour.HasValue)throw new ArgumentException("Custom airflow requires positive m³/h; clear the override in Automatic mode.");
        if(HeatRecoveryMode==HeatRecoveryModeChoice.SENSIBLE||HeatRecoveryMode==HeatRecoveryModeChoice.HEAT_AND_MOISTURE){if(!F(HeatRecoveryTemperatureEfficiency)||HeatRecoveryMode==HeatRecoveryModeChoice.HEAT_AND_MOISTURE&&!F(HeatRecoveryMoistureEfficiency)||HeatRecoveryMode==HeatRecoveryModeChoice.SENSIBLE&&HeatRecoveryMoistureEfficiency is not (null or 0))throw new ArgumentException("Declare applicable recovery efficiencies as fractions.");}
        else if(HeatRecoveryTemperatureEfficiency is not (null or 0)||HeatRecoveryMoistureEfficiency is not (null or 0))throw new ArgumentException("Clear inactive recovery overrides.");
        if(HeatRecoveryDuctCorrectionFactor.HasValue && (!F(HeatRecoveryDuctCorrectionFactor) || SystemTypeId==SystemTypeIdChoice.NATURAL))throw new ArgumentException("Duct correction requires mechanical ventilation and a fraction in [0,1].");
        if(FanDefinitionMode==FanDefinitionModeChoice.CUSTOM_SFP?(!P(SupplySpecificFanPower)||!P(ExtractSpecificFanPower)):SupplySpecificFanPower.HasValue||ExtractSpecificFanPower.HasValue)throw new ArgumentException("Declare both SFP values only in Custom SFP mode.");
        if(FanDefinitionMode==FanDefinitionModeChoice.PRESSURE_EFFICIENCY?(!P(SupplyPressureRisePascal)||!P(ExtractPressureRisePascal)||!P(SupplyFanEfficiency)||!F(SupplyFanEfficiency)||!P(ExtractFanEfficiency)||!F(ExtractFanEfficiency)):new[]{SupplyPressureRisePascal,ExtractPressureRisePascal,SupplyFanEfficiency,ExtractFanEfficiency}.Any(v=>v.HasValue))throw new ArgumentException("Pressure/efficiency mode requires both fan pressures and efficiencies; clear these overrides in other modes.");
        if(new[]{HeatingSupplyTemperatureLimitCelsius,CoolingSupplyTemperatureLimitCelsius}.Any(x=>x.HasValue&&!double.IsFinite(x.Value)))throw new ArgumentException("Finite supply temperature required.");
        if(SystemKind==H5057SystemKind.None)throw new ArgumentException("Select a mechanical airflow technology or leave automatic.");
        var projected=AhuNormativeProjection.Resolve(HourlySections,Humidifier,AirHeating);
        if(HourlySections.Enabled)AhuNormativeProjection.ValidateConditioning(projected,SystemKind,AirTreatmentMode.ToString());
        projected.Humidifier?.Validate();projected.AirHeating?.Validate();
        if(SystemTypeId==SystemTypeIdChoice.NATURAL&&(AirflowMode!=AirflowModeChoice.AUTOMATIC||MechanicalCoverageFraction!=1||HeatRecoveryMode!=HeatRecoveryModeChoice.TEMPLATE||FanDefinitionMode!=FanDefinitionModeChoice.NORMATIVE_SFP||SystemKind.HasValue||SummerBypassAvailable.HasValue||GroundHeatExchangerEfficiencyHeating!=0||GroundHeatExchangerEfficiencyCooling!=0||AirTreatmentMode!=AirTreatmentModeChoice.TEMPLATE||HeatingSupplyTemperatureLimitCelsius.HasValue||CoolingSupplyTemperatureLimitCelsius.HasValue||Humidifier!=null||AirHeating!=null))throw new ArgumentException("Natural ventilation cannot own mechanical equipment. Clear the mechanical declarations first.");
        return new EawVentilationPhysicalCustomization(SystemTypeId.ToString(), AirflowMode.ToString(), DesignAirFlowCubicMetresPerHour, MechanicalCoverageFraction, HeatRecoveryMode.ToString(), HeatRecoveryTemperatureEfficiency, HeatRecoveryMoistureEfficiency, FanDefinitionMode.ToString(), SupplySpecificFanPower, ExtractSpecificFanPower, SupplyPressureRisePascal, ExtractPressureRisePascal, SupplyFanEfficiency, ExtractFanEfficiency, SummerBypassAvailable, GroundHeatExchangerEfficiencyHeating, GroundHeatExchangerEfficiencyCooling, AirTreatmentMode.ToString(), HeatingSupplyTemperatureLimitCelsius, CoolingSupplyTemperatureLimitCelsius,source){HeatRecoveryDuctCorrectionFactor=HeatRecoveryDuctCorrectionFactor,NightVentilationAvailable=NightVentilationAvailable,SystemKind=SystemKind,Humidifier=projected.Humidifier,AirHeating=projected.AirHeating,CanonicalAhuProjection=HourlySections.Enabled&&projected.Active};
    }
}

public sealed class CoolingDraft
{
    public enum Technology { NOT_INSTALLED,AIR_COOLED_ROOM_COMPRESSION,WATER_COOLED_CENTRAL_COMPRESSION,RLT_PLUS_FANCOIL_COMPRESSION,ABSORPTION_ACTIVATED_SLAB,DISTRICT_COOLING }
    public Technology SystemType {get;set;}
    [Description("Empty inherits existing equipment/Annex A. Capacity is thermal kW.")] public double? NominalCapacityKilowatts {get;set;}
    [Description("MONTHLY whole-unit rated EER, blank = normative equipment table; separate from compressor-only HOURLY input.")] public double? MonthlyRatedEer {get;set;}
    [Description("Optional explicit compressor-only EER for sensible hourly DX; requires declared kW. Indoor fan is optional below; latent and national settlement remain outside this admitted mode. Empty restores the template.")] public double? DxCompressorEer {get;set;}
    [Description("Indoor fan rated electrical W, cycles with compressor; all fan heat enters room air. Null = unmodelled fan; zero = explicitly no fan power.")] public double? DxIndoorFanWatts {get;set;}
    public H5050EnergyCarrier? AbsorptionHeatCarrier {get;set;}
    [Description("Declare 1.0 explicitly only for a unit-efficiency direct electric absorption heater.")] public double? AbsorptionDirectElectricEfficiency {get;set;}
    [Browsable(false)] public HydronicCoolingTerminalDraft Hydronic {get;set;}=new();
    [Browsable(false)] public string? SharedHydronicJson {get;set;}
    [Browsable(false)] public EawCoolingPhysicalEquipment? Existing {get;set;}
    public EawCoolingPhysicalEquipment? Build()
    {
        if(SystemType==Technology.NOT_INSTALLED){if(Hydronic.Enabled||NominalCapacityKilowatts.HasValue||MonthlyRatedEer.HasValue||DxCompressorEer.HasValue||DxIndoorFanWatts.HasValue||AbsorptionHeatCarrier.HasValue||AbsorptionDirectElectricEfficiency.HasValue||Existing is not null)throw new ArgumentException("Clear cooling overrides before uninstalling.");return null;}
        var hydronic=Hydronic.Build();if(hydronic is not null&&SystemType!=Technology.WATER_COOLED_CENTRAL_COMPRESSION)throw new ArgumentException("Hydronic hourly circuit requires central compression.");
        var e=(Existing??new()) with {HydronicHourly=hydronic,NominalCapacityKilowatts=NominalCapacityKilowatts,MonthlyRatedEer=MonthlyRatedEer,DxCompressorEer=DxCompressorEer,DxIndoorFanWatts=DxIndoorFanWatts,AbsorptionHeatCarrier=AbsorptionHeatCarrier,AbsorptionDirectElectricEfficiency=AbsorptionDirectElectricEfficiency};
        if((MonthlyRatedEer.HasValue||DxCompressorEer.HasValue)&&SystemType!=Technology.AIR_COOLED_ROOM_COMPRESSION)throw new ArgumentException("Compressor-only EER applies only to direct expansion.");
        if(AbsorptionHeatCarrier.HasValue&&SystemType!=Technology.ABSORPTION_ACTIVATED_SLAB)throw new ArgumentException("Heat supply only applies to absorption equipment.");
        e.Validate();return e==new EawCoolingPhysicalEquipment()?null:e;
    }
}

public sealed class HumidifierDraft
{
    public H5057HumidifierKind? Kind {get;set;}
    public H5057HumidityRequirement Requirement {get;set;}
    public H5057EvaporativeHumidifierType? EvaporativeType {get;set;}
    public H5057EvaporativeControlKind? EvaporativeControl {get;set;}
    public double? HumiditySetpointGramsPerKilogram {get;set;}
    public H5057SteamHumidifierTechnology? SteamTechnology {get;set;}
    private readonly H5057HumidifierDefinition? original;
    public HumidifierDraft(H5057HumidifierDefinition? d){original=d;Kind=d?.Kind;Requirement=d?.Requirement??H5057HumidityRequirement.None;EvaporativeType=d?.EvaporativeType;EvaporativeControl=d?.EvaporativeControl;HumiditySetpointGramsPerKilogram=d?.HumiditySetpointGramsPerKilogram;SteamTechnology=d?.SteamTechnology;}
    public H5057HumidifierDefinition? Build(){if(!Kind.HasValue){if(Requirement!=H5057HumidityRequirement.None||EvaporativeType.HasValue||EvaporativeControl.HasValue||HumiditySetpointGramsPerKilogram.HasValue||SteamTechnology.HasValue)throw new ArgumentException("Clear inactive humidifier fields or declare its technology.");return null;}
        var d=new H5057HumidifierDefinition(Kind.Value,Requirement,EvaporativeType,EvaporativeControl,HumiditySetpointGramsPerKilogram,SteamTechnology,true,"Zone Manager declared humidifier");
        if(Kind==H5057HumidifierKind.None&&(EvaporativeType.HasValue||EvaporativeControl.HasValue||HumiditySetpointGramsPerKilogram.HasValue||SteamTechnology.HasValue))throw new ArgumentException("No humidifier cannot retain equipment fields.");
        if(original is {} old && d with{SourceNote=old.SourceNote,SourceInputsClosed=old.SourceInputsClosed}==old)return old;return d.Validate();}
}
public sealed class AirHeaterDraft
{
    public H5057AirHeatingTopology? Topology {get;set;}
    public H5057AirDistributionLossKind DistributionLossKind {get;set;}
    public double EmissionEfficiency {get;set;}=1;
    public double TransferEfficiency {get;set;}=.95;
    public double? ExternalDuctSurfaceAreaSquareMetres {get;set;}
    public double? DirectSecondStageShare {get;set;}
    private readonly H5057AirHeatingDefinition? original;
    public AirHeaterDraft(H5057AirHeatingDefinition? d){original=d;Topology=d?.Topology;DistributionLossKind=d?.DistributionLossKind??H5057AirDistributionLossKind.InsideConditionedZone;EmissionEfficiency=d?.EmissionEfficiency??1;TransferEfficiency=d?.TransferEfficiency??.95;ExternalDuctSurfaceAreaSquareMetres=d?.ExternalDuctSurfaceAreaSquareMetres;DirectSecondStageShare=d?.DirectSecondStageShare;}
    public H5057AirHeatingDefinition? Build(){if(!Topology.HasValue){if(ExternalDuctSurfaceAreaSquareMetres.HasValue||DirectSecondStageShare.HasValue||EmissionEfficiency!=1||TransferEfficiency!=.95||DistributionLossKind!=H5057AirDistributionLossKind.InsideConditionedZone)throw new ArgumentException("Clear inactive air heater overrides or declare the topology.");return null;}var d=new H5057AirHeatingDefinition(Topology.Value,DistributionLossKind,EmissionEfficiency,TransferEfficiency,ExternalDuctSurfaceAreaSquareMetres,DirectSecondStageShare,true,"Zone Manager declared air heater");if(original is {} old && d with{SourceNote=old.SourceNote,SourceInputsClosed=old.SourceInputsClosed}==old)return old;return d.Validate();}
}
public sealed class PumpDraft
{
    [ReadOnly(true)] public H5058PumpComponent GeneratorHeatExchanger {get;}
    [ReadOnly(true)] public H5058PumpComponent ConsumerHeatExchanger {get;}
    public bool Override {get;set;}
    public H5058PumpValveKind ControlValve {get;set;}
    public bool HydraulicallyBalanced {get;set;}
    public bool ExistingBuilding {get;set;}
    public H5058PumpAdaptation Adaptation {get;set;}
    public H5058PumpControlKind PumpControl {get;set;}
    public double? NominalElectricalPowerKilowatts {get;set;}
    public double? DesignPressurePascal {get;set;}
    public double? DesignVolumeFlowCubicMetresPerSecond {get;set;}
    public double? MinimumFlowCubicMetresPerSecond {get;set;}
    private readonly H5058PumpCircuitDefinition basis;
    public PumpDraft(H5058PumpCircuitDefinition basis,H5058PumpCircuitDefinition? declared){this.basis=basis;var d=declared??basis;Override=declared!=null;GeneratorHeatExchanger=d.GeneratorHeatExchanger;ConsumerHeatExchanger=d.ConsumerHeatExchanger;ControlValve=d.ControlValve;HydraulicallyBalanced=d.HydraulicallyBalanced;ExistingBuilding=d.ExistingBuilding;Adaptation=d.Adaptation;PumpControl=d.PumpControl;NominalElectricalPowerKilowatts=d.DeclaredNominalElectricalPowerKilowatts;DesignPressurePascal=d.DeclaredDesignPressurePascal;DesignVolumeFlowCubicMetresPerSecond=d.DeclaredDesignVolumeFlowCubicMetresPerSecond;MinimumFlowCubicMetresPerSecond=d.MinimumFlowCubicMetresPerSecond;}
    public H5058PumpCircuitDefinition? Build()=>!Override?null:basis with{ControlValve=ControlValve,HydraulicallyBalanced=HydraulicallyBalanced,ExistingBuilding=ExistingBuilding,Adaptation=Adaptation,PumpControl=PumpControl,DeclaredNominalElectricalPowerKilowatts=NominalElectricalPowerKilowatts,DeclaredDesignPressurePascal=DesignPressurePascal,DeclaredDesignVolumeFlowCubicMetresPerSecond=DesignVolumeFlowCubicMetresPerSecond,MinimumFlowCubicMetresPerSecond=MinimumFlowCubicMetresPerSecond};
}
public sealed class RltBranchDraft
{
    public bool Installed {get;set;}
    public H5058RltCoolingMediumKind? Medium {get;set;}
    public H5058HumidityRequirement? HumidityRequirement {get;set;}
    public H5058AirDistributionKind? AirDistribution {get;set;}
    public H5058DistributionLocation? DistributionLocation {get;set;}
    public bool? HeatRecoveryPresent {get;set;}
    [System.ComponentModel.Description("Explicit hourly compressor-only EER; empty retains monthly-only equipment.")] public double? HourlyCompressorEer {get;set;}
    public H5058PumpComponent? GeneratorHeatExchanger {get;set;}
    public H5058PumpValveKind? ControlValve {get;set;}
    public H5058PumpComponent? ConsumerHeatExchanger {get;set;}
    private readonly EawRltOnlyCoolingBranch? original;
    public RltBranchDraft(EawRltOnlyCoolingBranch? d){original=d;HourlyCompressorEer=d?.HourlyCompressorEer;Installed=d!=null;Medium=d?.Medium;HumidityRequirement=d?.HumidityRequirement;AirDistribution=d?.AirDistribution;DistributionLocation=d?.DistributionLocation;HeatRecoveryPresent=d?.HeatRecoveryPresent;GeneratorHeatExchanger=d?.Pump.GeneratorHeatExchanger;ControlValve=d?.Pump.ControlValve;ConsumerHeatExchanger=d?.Pump.ConsumerHeatExchanger;}
    public EawRltOnlyCoolingBranch? Build(){if(!Installed)return null;if(Medium is not {} m||HumidityRequirement is not {} h||AirDistribution is not {} a||DistributionLocation is not {} l||HeatRecoveryPresent is not {} hr||GeneratorHeatExchanger is not {} g||ControlValve is not {} v||ConsumerHeatExchanger is not {} c)throw new ArgumentException("Declare all installed AHU-only cooling branch and pump components.");
        var pump=original?.Pump is {} old?old with{GeneratorHeatExchanger=g,ControlValve=v,ConsumerHeatExchanger=c}:new H5058PumpCircuitDefinition(g,v,c);var result=new EawRltOnlyCoolingBranch(m,h,a,l,hr,pump){HourlyCompressorEer=HourlyCompressorEer};result.Validate();return result;}
}
