using System.ComponentModel;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Transient form values, not another persisted equipment owner. Missing dimensions must be supplied.</summary>
public sealed class SharedPlantDraft
{
    public enum Boiler { GasCondensing, PelletLowTemperature }
    private readonly H5056PhysicalEquipmentCharacteristics _source;
    [Browsable(false)] public Boiler Technology {get;}
    public SharedPlantDraft(Boiler technology)
    {
        Technology=technology;
        _source=H5056PhysicalOperatorResolution.DescribeLegacyOperator(technology==Boiler.GasCondensing?H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999:H5056HeatingDhwPreset.EfhPelletLowTemperature70_55);
        var h=_source.Distribution!;var d=_source.Dhw!;
        Supply=h.DesignFlowTemperatureCelsius;Return=h.DesignReturnTemperatureCelsius;HeatingMainLocation=h.DistributionLocation;HeatingRiserLocation=h.RiserLocation;
        HeatingMainInsulation=h.DistributionInsulation;HeatingRiserInsulation=h.RiserInsulation;HeatingMainFittings=h.DistributionFittingsInsulated;HeatingRiserFittings=h.RiserFittingsInsulated;
        DhwMainLocation=d.DistributionLocation;DhwRiserLocation=d.RiserLocation;DhwMainInsulation=d.DistributionInsulation;DhwRiserInsulation=d.RiserInsulation;DhwMainFittings=d.DistributionFittingsInsulated;DhwRiserFittings=d.RiserFittingsInsulated;
        Circulation=d.HasCirculation;CylinderLocation=d.StorageLocation;CylinderConnectionsInsulated=d.StorageConnectionsInsulated;Placement=_source.Generation!.Placement;Age=_source.Auxiliaries!.ComponentAge;
    }
    [Category("Generation"),DisplayName("Combined boiler rating [kW]")] public double? CombinedRating {get;set;}
    [Category("Generation"),DisplayName("Heating service rating [kW]")] public double? HeatingRating {get;set;}
    [Category("Generation"),DisplayName("Boiler location")] public H5056BoilerPlacement Placement {get;set;}
    [Category("Generation"),DisplayName("Auxiliary equipment age")] public H5056AuxiliaryComponentAge Age {get;set;}
    [Category("Generation"),DisplayName("Source of physical declaration")] public string Source {get;set;}="";
    [Category("Heating circuit"),DisplayName("Design supply [°C]")] public double Supply {get;set;}
    [Category("Heating circuit"),DisplayName("Design return [°C]")] public double Return {get;set;}
    [Category("Heating circuit"),DisplayName("Main length [m]")] public double? HeatingMain {get;set;}
    [Category("Heating circuit"),DisplayName("Riser length [m]")] public double? HeatingRiser {get;set;}
    [Category("Heating circuit")] public H5056PipeLocation HeatingMainLocation {get;set;}
    [Category("Heating circuit")] public H5056PipeLocation HeatingRiserLocation {get;set;}
    [Category("Heating circuit")] public H5056PipeInsulationRatio HeatingMainInsulation {get;set;}
    [Category("Heating circuit")] public H5056PipeInsulationRatio HeatingRiserInsulation {get;set;}
    [Category("Heating circuit")] public bool HeatingMainFittings {get;set;}
    [Category("Heating circuit")] public bool HeatingRiserFittings {get;set;}
    [Category("DHW circuit"),DisplayName("Main length [m]")] public double? DhwMain {get;set;}
    [Category("DHW circuit"),DisplayName("Riser length [m]")] public double? DhwRiser {get;set;}
    [Category("DHW circuit")] public H5056PipeLocation DhwMainLocation {get;set;}
    [Category("DHW circuit")] public H5056PipeLocation DhwRiserLocation {get;set;}
    [Category("DHW circuit")] public H5056PipeInsulationRatio DhwMainInsulation {get;set;}
    [Category("DHW circuit")] public H5056PipeInsulationRatio DhwRiserInsulation {get;set;}
    [Category("DHW circuit")] public bool DhwMainFittings {get;set;}
    [Category("DHW circuit")] public bool DhwRiserFittings {get;set;}
    [Category("DHW circuit")] public bool Circulation {get;set;}
    [Category("DHW circuit"),DisplayName("Circulation main length [m]")] public double? CirculationMain {get;set;}
    [Category("DHW circuit"),DisplayName("Circulation riser length [m]")] public double? CirculationRiser {get;set;}
    [Category("Storage"),DisplayName("Indirect DHW cylinder volume [l]")] public double? CylinderVolume {get;set;}
    [Category("Storage")] public H5056PipeLocation CylinderLocation {get;set;}
    [Category("Storage")] public bool CylinderConnectionsInsulated {get;set;}
    [Category("Local emitter baseline"),DisplayName("Emitter type (all served zones)")] public H5056EmitterType EmitterType {get;set;}=H5056EmitterType.RadiatorOrIndividualHeater;
    [Category("Source details"),ReadOnly(true)] public string BoilerSource => _source.Generation!.Source;
    public string Build(EawZoneAssignmentPlan plan,B.ComponentBoundary heat,B.ComponentBoundary water,B.ComponentBoundary tank)
    {
        double Required(double? x,string name)=>x??throw new ArgumentException("Supply "+name+" (explicit zero for absent pipes).");
        var g=_source.Generation! with {NominalPowerPerSystemKilowatts=Required(CombinedRating,"combined boiler rating"),Placement=Placement};
        var h=_source.Distribution! with {SystemUnitCount=1,SharedTwoPipeDistribution=false,CircuitControlMode=H5056HeatingCircuitControlMode.Constant,DesignFlowTemperatureCelsius=Supply,DesignReturnTemperatureCelsius=Return,EmitterType=EmitterType,DistributionLocation=HeatingMainLocation,RiserLocation=HeatingRiserLocation,DistributionInsulation=HeatingMainInsulation,RiserInsulation=HeatingRiserInsulation,DistributionFittingsInsulated=HeatingMainFittings,RiserFittingsInsulated=HeatingRiserFittings,SourceTranscribed=false,Source=Source};
        var d=_source.Dhw! with {SystemUnitCount=1,GrossFloorAreaPerSystemSquareMetres=null,LocalStorageUnitCount=null,SingleFamilyHouse=true,DistributionAndRiserApplicable=true,BranchLengthMetres=0,StorageType=H5056DhwStorageType.IndirectPost1994,StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,StorageLocation=CylinderLocation,StorageConnectionsInsulated=CylinderConnectionsInsulated,StorageVolumeLitres=Required(CylinderVolume,"cylinder volume"),DistributionLengthMetres=Required(DhwMain,"DHW main length"),RiserLengthMetres=Required(DhwRiser,"DHW riser length"),DistributionLocation=DhwMainLocation,RiserLocation=DhwRiserLocation,DistributionInsulation=DhwMainInsulation,RiserInsulation=DhwRiserInsulation,DistributionFittingsInsulated=DhwMainFittings,RiserFittingsInsulated=DhwRiserFittings,HasCirculation=Circulation,CirculationDistributionLengthMetres=Required(CirculationMain,"circulation main length"),CirculationRiserLengthMetres=Required(CirculationRiser,"circulation riser length"),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=Source};
        var a=_source.Auxiliaries! with {SystemUnitCount=1,HasHydronicHeatingDistributionPump=true,HasFanCoilEmission=false,HasHeatingStorageChargingPump=false,HasDhwCirculationPump=Circulation,HasDhwStorageChargingPump=true,HasDhwHeatExchangerChargingPump=false,ComponentAge=Age,SourceTranscribed=false,Source=Source};
        var e=_source.Emission with {EmitterType=EmitterType,SourceTranscribed=false,Source=Source};
        var emissions=plan.Rows.Select(z=>new H5056SharedMonthlyPlan.ZoneEmission(new ZoneId(z.ZoneId),e)).ToArray();
        return BuildingEquipmentAuthoring.CreateShared(plan,g,a,h,d,Required(HeatingMain,"heating main length"),Required(HeatingRiser,"heating riser length"),Required(HeatingRating,"heating service rating"),emissions,heat,water,tank,Source);
    }
}
