using System.ComponentModel;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Building-owned section properties. Existing AHU supply temperature fields are
// the sole target authority; no duplicate targets, generators or hourly arrays.
public sealed class AhuPhysicalSectionsDraft
{
    public enum CoolingKind { None, Dry, Wet }
    public enum HumidifierKind { None, ElectricSteam, IdealEvaporative, HighPressureEvaporative }
    [Category("Heating hydraulics"),DisplayName("External heating circuit")] public AhuHydronicCoilDraft HeatingHydraulics {get;set;}=new();
    [Category("Cooling hydraulics"),DisplayName("External cooling circuit")] public AhuHydronicCoilDraft CoolingHydraulics {get;set;}=new();
    [Category("Humidification"),System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public HumidifierKind Humidification {get;set;}
    [Category("Humidification"),DisplayName("Humidification target [kg/kg]"),System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? HumidificationTarget {get;set;}
    [Category("Humidification"),DisplayName("Feed water [°C]"),System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? HumidifierFeedC {get;set;}
    [Category("Humidification"),DisplayName("Maximum water [kg/h]"),System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? HumidifierWaterKgH {get;set;}
    [Category("Humidification"),DisplayName("Maximum steam electrical power [kW]"),System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? HumidifierElectricKw {get;set;}
    [Category("Atomization pump"),DisplayName("Injection pressure rise [Pa]"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? AtomizationPressurePa {get;set;}
    [Category("Atomization pump"),DisplayName("Wire-to-water efficiency"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? AtomizationPumpEfficiency {get;set;}
    [Category("Atomization pump"),DisplayName("Water density [kg/m³]"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? AtomizationWaterDensityKgM3 {get;set;}
    // Supplementary normative classifications, not a second equipment inventory.
    [Category("H5057 humidification"), Description("Empty: monthly projection not declared."), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5057HumidityRequirement? MonthlyHumidityRequirement {get;set;}
    [Category("H5057 humidification"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5057EvaporativeHumidifierType? MonthlyEvaporativeType {get;set;}
    [Category("H5057 humidification"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5057EvaporativeControlKind? MonthlyEvaporativeControl {get;set;}
    [Category("H5057 air heating"), Description("Explicit normative topology of existing water coil; empty: not declared."), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5057AirHeatingTopology? MonthlyHeatingTopology {get;set;}
    [Category("H5057 air heating"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5057AirDistributionLossKind? MonthlyDuctLossKind {get;set;}
    [Category("H5057 air heating"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? MonthlyEmissionEfficiency {get;set;}
    [Category("H5057 air heating"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? MonthlyTransferEfficiency {get;set;}
    [Category("H5057 air heating"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? MonthlyExternalDuctSurfaceAreaM2 {get;set;}
    [Category("Installation"), Description("Use the existing physical AHU/network, fan and air profile declarations in ordinary hourly Calculate. Monthly admission is not qualified.")]
    public bool Enabled {get;set;}
    [Category("Heating"), Description("Existing building heating generator ID; empty = no heating coil.")]
    public string? HeatingGeneratorId {get;set;}
    [Category("Heating"), DisplayName("Maximum heating [kW]")] public double? HeatingMaximumKw {get;set;}
    [Category("Heating"), DisplayName("Minimum heating approach [K]")] public double? HeatingApproachK {get;set;}
    // Classification only, no second chiller, coil, or pump rating.
    [Category("H5058 cooling"),Description("Empty: common monthly projection not declared."),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5058RltCoolingMediumKind? MonthlyCoolingMedium {get;set;}
    [Category("H5058 cooling"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5058HumidityRequirement? MonthlyCoolingHumidity {get;set;}
    [Category("H5058 cooling"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5058AirDistributionKind? MonthlyCoolingAirDistribution {get;set;}
    [Category("H5058 cooling"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public H5058DistributionLocation? MonthlyCoolingDistributionLocation {get;set;}
    [Category("Cooling")] public CoolingKind Cooling {get;set;}
    [Category("Cooling"), Description("Existing shared building chiller ID; no additional generator is created.")]
    public string? CoolingGeneratorId {get;set;}
    [Category("Cooling"), DisplayName("Maximum cooling [kW]")] public double? CoolingMaximumKw {get;set;}
    [Category("Cooling"), DisplayName("Water supply [°C]")] public double? CoolingWaterSupplyC {get;set;}
    [Category("Cooling"), DisplayName("Minimum cooling approach [K]")] public double? CoolingApproachK {get;set;}
    [Category("Wet contact"), DisplayName("Apparatus dew point [°C]")] public double? ApparatusDewPointC {get;set;}
    [Category("Wet contact"), DisplayName("Bypass factor [-]")] public double? BypassFraction {get;set;}
    [Category("Wet contact"), DisplayName("Target humidity ratio [kg/kg]")] public double? TargetHumidityRatio {get;set;}
    [Category("Water side"), DisplayName("Dry coil UA [W/K]")] public double? UaWPerK {get;set;}
    [Category("Water side"), DisplayName("Water mass flow [kg/h]")] public double? WaterMassFlowKgH {get;set;}
    [Category("Water side"), DisplayName("Specific heat [kWh/(kg K)]")] public double? WaterSpecificHeatKwhKgK {get;set;}
    [Category("Control"), Description("Heating/wet cooling changeover; concurrent reheat requires separate explicit opt-in.")]
    public bool HeatingChangeover {get;set;}
    [Category("Control"), Description("Allow downstream heating after actual dehumidification. Heating generator operating limits still apply.")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReheatAfterDehumidification {get;set;}
    [Category("Heating water side"), DisplayName("Heating coil UA [W/K]")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HeatingUaWPerK {get;set;}
    [Category("Heating water side"), DisplayName("Heating water mass flow [kg/h]")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HeatingWaterMassFlowKgH {get;set;}
    [Category("Heating water side"), DisplayName("Heating water specific heat [kWh/(kg K)]")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HeatingWaterSpecificHeatKwhKgK {get;set;}
}

public static class AhuAuthoring
{
    const string Source="ZONE_MANAGER:AHU:HOURLY_SECTIONS";
    static readonly JsonSerializerOptions Json=new(){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
    public static AhuPhysicalSectionsDraft Read(string? raw)=>string.IsNullOrWhiteSpace(raw)?new():JsonSerializer.Deserialize<AhuPhysicalSectionsDraft>(raw,Json)??throw new ArgumentException("Missing AHU section declaration");
    public static string? Save(AhuPhysicalSectionsDraft d)=>d.Enabled?JsonSerializer.Serialize(d,Json):null;
    public static void WriteDeclaration(GH_IO.Serialization.GH_IWriter w,int i,string? raw){if(raw is not null)w.SetString($"StageGSystemSet{i}HourlyAhuSections",raw);}
    public static string? ReadDeclaration(GH_IO.Serialization.GH_IReader r,int i){var k=$"StageGSystemSet{i}HourlyAhuSections";return r.ItemExists(k)?r.GetString(k):null;}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("HF2D-D-HOLD: "+message);}
    static double Number(double? x,string label,double min,double max=double.MaxValue){Require(x is double v&&double.IsFinite(v)&&v>=min&&v<=max,"Declare valid "+label);return x!.Value;}
    static string Id(string? id,string label){Require(!string.IsNullOrWhiteSpace(id)&&id==id.Trim(),"Select existing "+label);return id!;}
    public static void ValidateConnectedSections(EawBuildingSystems s)
    {
        if(s.HeatingCoil is not null)HeatingCoil.Validate(s);
        if(s.CoolingCoil is not null)CoolingCoil.Validate(s,DirectCooling.Resolve(s));
    }
    public static EawBuildingSystems Apply(EawBuildingSystems s,AhuPhysicalSectionsDraft d,double? heatTarget,double? coolTarget,bool mechanical,IReadOnlyCollection<string> zones,string systemSetId=SystemSetIdentityFacade.Default)
    {
        if(!d.Enabled)return s;
        AhuNormativeProjection.ValidatePhysicalTopology(s,d);
        Require(mechanical,"Physical AHU requires mechanical ventilation");
        Require(s.NativeAhus.Count==1&&s.NativeAirNetworks.Count==1,"Exactly one existing AHU and pressure network required");
        var issues=En16798Part51AirNetwork.InspectZoneManagerInventory(s.NativeAhus,s.NativeAirNetworks,s.NativeCo2Zones,zones);
        Require(issues.Count==0,string.Join("; ",issues));
        var ahu=s.NativeAhus[0].Plant.AhuId;
        var next=s with{PassiveAhuCoupling=true,HeatingCoil=null,CoolingCoil=null};
        Require(AhuProfileSources.IsAirOnly(next),"Existing air-only operating profile passport required; no competing environmental/hydronic sources");
        ProfileBoundaries.ValidateAuthoring(next.PhysicalProfileSources,zones,next.NativeAhus,[]);
        var network=next.NativeAirNetworks[0];var nodes=network.Fans.Select(f=>network.AhuId+"|"+f.Id).ToHashSet(StringComparer.Ordinal);
        // The pressure graph is already the physical fan authority. Derive receipt
        // identity only, not rating or work point. Do not ask for a second inventory.
        if(next.PhysicalDeviceNodes.Count==0)
            next=next with{PhysicalDeviceNodes=network.Fans.Select(f=>new EawERealDevice("AHU_FAN:"+Uri.EscapeDataString(ahu)+":"+Uri.EscapeDataString(f.Id),"VENTILATION",ahu+"|"+f.Id,systemSetId,next.NativeAhus[0].Plant.ZoneIds,1,"","",Source)).ToArray()};
        foreach(var fan in next.PhysicalDeviceNodes)fan.Validate();
        Require(next.PhysicalDeviceNodes.Count==nodes.Count&&next.PhysicalDeviceNodes.Select(f=>f.EquipmentNodeId).ToHashSet(StringComparer.Ordinal).SetEquals(nodes)&&next.PhysicalDeviceNodes.All(f=>f.Owner=="VENTILATION"&&!f.HasNativeBinding&&f.UnitCount==1&&f.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(zones)),"Exact existing physical fan device/zone roster required");
        var (h,c)=BuildSections(ahu,d,heatTarget,coolTarget);
        return next with{HeatingCoil=h,CoolingCoil=c,ValueFingerprint=EawFingerprint.Of(new{Base=s.ValueFingerprint,HourlyAhu=true,Heating=h,Cooling=c,Fans=next.PhysicalDeviceNodes})};
    }
    // Same physical binding constructor for a single AHU and the owner-keyed roster.
    internal static (HeatingCoil.Binding? Heating,CoolingCoil.Binding? Cooling) BuildSections(string ahu,AhuPhysicalSectionsDraft d,double? heatTarget,double? coolTarget)
    {
        HeatingCoil.Binding? h=null; CoolingCoil.Binding? c=null;
        if(!string.IsNullOrWhiteSpace(d.HeatingGeneratorId))h=new(ahu,ahu+":HeatingCoil",Id(d.HeatingGeneratorId,"boiler"),Number(heatTarget,"heating supply target [°C]",0,45),Number(d.HeatingMaximumKw,"heating capacity [kW]",0),Number(d.HeatingApproachK,"heating approach [K]",1e-12),Source);
        else Require(d.HeatingMaximumKw is null&&d.HeatingApproachK is null,"Clear inactive heating section properties");
        Require(Enum.IsDefined(d.Cooling),"Unknown cooling section mode");
        if(d.Cooling!=AhuPhysicalSectionsDraft.CoolingKind.None)c=new(ahu,ahu+":CoolingCoil",Id(d.CoolingGeneratorId,"shared chiller"),Number(coolTarget,"cooling supply target [°C]",0,45),Number(d.CoolingMaximumKw,"cooling capacity [kW]",0),Number(d.CoolingWaterSupplyC,"water supply [°C]",0,35),Number(d.CoolingApproachK,"cooling approach [K]",1e-12),Source);
        else Require(string.IsNullOrWhiteSpace(d.CoolingGeneratorId)&&d.CoolingMaximumKw is null&&d.CoolingWaterSupplyC is null&&d.CoolingApproachK is null,"Clear inactive cooling section properties");
        if(d.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet){c=c! with{MoistCoil=new(new(Number(d.UaWPerK,"UA [W/K]",1e-12),Number(d.WaterMassFlowKgH,"water mass flow [kg/h]",1e-12),Number(d.WaterSpecificHeatKwhKgK,"water specific heat",1e-12)),Number(d.ApparatusDewPointC,"ADP [°C]",0,45),Number(d.BypassFraction,"bypass fraction",0,1),Number(d.TargetHumidityRatio,"humidity ratio",1e-12,.1)){HeatingChangeover=d.HeatingChangeover}};MoistCoil.Validate(c);}
        else Require(new[]{d.UaWPerK,d.WaterMassFlowKgH,d.WaterSpecificHeatKwhKgK,d.ApparatusDewPointC,d.BypassFraction,d.TargetHumidityRatio}.All(x=>x is null)&&!d.HeatingChangeover,"Clear inactive wet contact properties");
        Require(h is null||c is null||d.HeatingChangeover&&h.TargetSupplyCelsius<c.TargetSupplyCelsius,"Both sections require wet changeover and heating target below cooling target");
        Require(!d.HeatingChangeover||h is not null&&c is not null,"Changeover requires both sections");
        if(d.ReheatAfterDehumidification){Require(d.HeatingChangeover&&h is not null&&c?.MoistCoil is not null,"Reheat requires wet changeover and connected heating coil");h=h! with{ReheatWaterSide=new(Number(d.HeatingUaWPerK,"heating UA [W/K]",1e-12),Number(d.HeatingWaterMassFlowKgH,"heating water mass flow [kg/h]",1e-12),Number(d.HeatingWaterSpecificHeatKwhKgK,"heating water specific heat",1e-12))};}
        else Require(new[]{d.HeatingUaWPerK,d.HeatingWaterMassFlowKgH,d.HeatingWaterSpecificHeatKwhKgK}.All(x=>x is null),"Clear inactive heating water-side properties");
        Require(Enum.IsDefined(d.Humidification),"Unknown humidifier mode");
        if(d.Humidification!=AhuPhysicalSectionsDraft.HumidifierKind.None){Require(h is not null&&(c?.MoistCoil?.HeatingChangeover==true||c is null&&d.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.ElectricSteam),"Sequential humidifier requires wet changeover or a heating-only electric steam section");var evap=d.Humidification is AhuPhysicalSectionsDraft.HumidifierKind.IdealEvaporative or AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative;Require(!evap||d.HumidifierElectricKw is null or 0,"Evaporative mode cannot declare a steam electrical rating");h=h! with{Humidifier=new(ahu,Number(d.HumidificationTarget,"humidification target",0,.099999),evap?0:Number(d.HumidifierElectricKw,"steam electrical power",0)){AfterHeating=true,Evaporative=evap,FeedWaterCelsius=Number(d.HumidifierFeedC,"feed water temperature",0,100),MaximumWaterKg=Number(d.HumidifierWaterKgH,"water capacity",0),AtomizationPump=d.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative?new HighPressureHumidifierPump.Specification(Number(d.AtomizationPressurePa,"atomization pressure",1e-12),Number(d.AtomizationPumpEfficiency,"atomization pump efficiency",1e-12,1),Number(d.AtomizationWaterDensityKgM3,"atomization water density",1e-12)):null}};}
        else Require(new[]{d.HumidificationTarget,d.HumidifierFeedC,d.HumidifierWaterKgH,d.HumidifierElectricKw}.All(x=>x is null),"Clear inactive humidifier properties");
        Require(d.Humidification==AhuPhysicalSectionsDraft.HumidifierKind.HighPressureEvaporative?d.MonthlyEvaporativeType is null or H5057EvaporativeHumidifierType.HighPressure:new[]{d.AtomizationPressurePa,d.AtomizationPumpEfficiency,d.AtomizationWaterDensityKgM3}.All(x=>x is null),"High pressure pump must match physical and monthly classification; clear inactive pump fields");
        if(h?.Humidifier is {AtomizationPump:{} ap} u) _=ap.NozzleFeedCelsius(u.FeedWaterCelsius!.Value);
        if(d.HeatingHydraulics.Enabled){Require(h is not null,"Connect heating before declaring hydraulics");h=h! with{Hydronic=d.HeatingHydraulics.Build(h.CoilId,h.ReheatWaterSide,false)};}
        if(d.CoolingHydraulics.Enabled){Require(c is not null,"Connect cooling before declaring hydraulics");c=c! with{Hydronic=d.CoolingHydraulics.Build(c.CoilId,c.MoistCoil?.WaterSide,true)};}
        return (h,c);
    }

}
