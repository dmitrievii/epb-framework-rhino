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

/// <summary>Transient source-backed input for the same graph-owned monthly plant set.
/// This editor declares one heating circuit and a common indirect cylinder; the materializer
/// itself accepts any number of explicitly allocated heating circuits.</summary>
public sealed class SharedHeatPumpDraft
{
    [Category("Generation")] public string Source {get;set;}="";
    [Category("Generation")] public H5056HeatPumpIntervalEquations.SourceTemperatureKind SourceKind {get;set;}=H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir;
    [Category("Generation"),DisplayName("Compressor nominal thermal rating [kW]")] public double? Rating {get;set;}
    [Category("Generation")] public int? ConstructionYear {get;set;}
    [Category("Source drive"),DisplayName("Nominal electrical rating [kW]")] public double? NominalElectricalKw {get;set;}
    [Category("Source drive")] public bool HighEfficiency {get;set;}
    [Category("Source drive"),DisplayName("Fraction outside COP [0–1]")] public double? FractionOutsideCop {get;set;}
    [Category("Source drive"),Description("Outdoor air only: explicit external drive power, including zero. Leave blank for liquid sources.")] public double? AirDriveKw {get;set;}
    [Category("Heating circuit"),DisplayName("Design supply [°C]")] public double Supply {get;set;}=35;
    [Category("Heating circuit"),DisplayName("Design return [°C]")] public double Return {get;set;}=30;
    [Category("Heating circuit")] public H5056EmitterType EmitterType {get;set;}=H5056EmitterType.SurfaceHeating;
    [Category("Heating circuit"),DisplayName("Main length [m]")] public double? HeatingMain {get;set;}
    [Category("Heating circuit"),DisplayName("Riser length [m]")] public double? HeatingRiser {get;set;}
    [Category("Heating circuit")] public H5056PipeLocation HeatingMainLocation {get;set;}=H5056PipeLocation.Unconditioned;
    [Category("Heating circuit")] public H5056PipeLocation HeatingRiserLocation {get;set;}=H5056PipeLocation.Unconditioned;
    [Category("Heating circuit"),Description("Twelve explicit monthly operating-hour values, separated by semicolons. No inferred schedule.")] public string MonthlyPumpHours {get;set;}="";
    [Category("DHW circuit"),DisplayName("Main length [m]")] public double? DhwMain {get;set;}
    [Category("DHW circuit"),DisplayName("Riser length [m]")] public double? DhwRiser {get;set;}
    [Category("DHW circuit")] public H5056PipeLocation DhwMainLocation {get;set;}=H5056PipeLocation.Unconditioned;
    [Category("DHW circuit")] public H5056PipeLocation DhwRiserLocation {get;set;}=H5056PipeLocation.Unconditioned;
    [Category("DHW circuit")] public bool Circulation {get;set;}
    [Category("DHW circuit"),DisplayName("Circulation main length [m]")] public double? CirculationMain {get;set;}
    [Category("DHW circuit"),DisplayName("Circulation riser length [m]")] public double? CirculationRiser {get;set;}
    [Category("Storage"),DisplayName("Indirect DHW cylinder volume [L]")] public double? CylinderVolume {get;set;}
    [Category("Storage")] public H5056PipeLocation CylinderLocation {get;set;}=H5056PipeLocation.Unconditioned;
    public string Build(EawZoneAssignmentPlan plan,B.ComponentBoundary heat,B.ComponentBoundary water,B.ComponentBoundary tank)
    {
        if(plan.IsPlaceholder||plan.Rows.Count==0||plan.Rows.Any(r=>r.UseProfileId!="WG_1_2")||plan.Rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1)
            throw new InvalidOperationException("The qualified shared heat pump editor requires one residential EFH building.");
        double Required(double? x,string label,bool zero=false)=>x is double d&&double.IsFinite(d)&&(zero?d>=0:d>0)?d:throw new ArgumentException("Declare "+label+".");
        if(string.IsNullOrWhiteSpace(Source)||ConstructionYear is not int year||year<=0||!double.IsFinite(Supply)||!double.IsFinite(Return)||Supply<=Return||
            EmitterType is not(H5056EmitterType.SurfaceHeating or H5056EmitterType.RadiatorOrIndividualHeater))throw new ArgumentException("Declare valid source, construction year, emitter and circuit temperatures.");
        var hours=MonthlyPumpHours.Split(';').Select(v=>double.TryParse(v,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)?n:double.NaN).ToArray();
        var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
        if(hours.Length!=12||hours.Where((n,i)=>!double.IsFinite(n)||n<0||n>24*days[i]).Any())throw new ArgumentException("Supply twelve valid monthly pump operating hours.");
        bool Location(H5056PipeLocation location)=>location is H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned;
        if(!new[]{HeatingMainLocation,HeatingRiserLocation,DhwMainLocation,DhwRiserLocation,CylinderLocation}.All(Location))throw new ArgumentException("Declare physical conditioned or unconditioned locations.");
        var zones=plan.Rows.Select(r=>new ZoneId(r.ZoneId)).ToArray();
        void Boundary(B.ComponentBoundary b,bool conditioned)
        {
            if(b.Shares.Count!=zones.Length||!b.Shares.Select(s=>s.ZoneId).ToHashSet().SetEquals(zones)||b.Shares.Any(s=>!double.IsFinite(s.Fraction)||s.Fraction<0)||
                Math.Abs(b.Shares.Sum(s=>s.Fraction)-1)>1e-8||conditioned!=b.HeatRecipient.HasValue||b.HeatRecipient is ZoneId z&&!zones.Contains(z))
                throw new ArgumentException("Explicit conservative shares and matching conditioned heat recipient required.");
        }
        Boundary(heat,HeatingMainLocation==H5056PipeLocation.Conditioned||HeatingRiserLocation==H5056PipeLocation.Conditioned);
        Boundary(water,DhwMainLocation==H5056PipeLocation.Conditioned||DhwRiserLocation==H5056PipeLocation.Conditioned);
        Boundary(tank,CylinderLocation==H5056PipeLocation.Conditioned);
        const H5056HeatingDhwPreset template=H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
        var seed=H5056PhysicalOperatorResolution.DescribeLegacyOperator(template);
        var distribution=H5056HeatingDistributionCatalog.Resolve(template) with{SystemUnitCount=1,SharedTwoPipeDistribution=false,
            DesignFlowTemperatureCelsius=Supply,DesignReturnTemperatureCelsius=Return,EmitterType=EmitterType,CircuitControlMode=H5056HeatingCircuitControlMode.Constant,
            DistributionLocation=HeatingMainLocation,RiserLocation=HeatingRiserLocation,SourceTranscribed=false,Source=Source};
        var dhw=H5056DhwLossCatalog.Resolve(template) with{SystemUnitCount=1,LocalStorageUnitCount=null,SingleFamilyHouse=true,
            StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,StorageHasElectricImmersionHeater=false,StorageHasSolarRegister=false,
            StorageVolumeLitres=Required(CylinderVolume,"DHW cylinder volume"),GrossFloorAreaPerSystemSquareMetres=null,BranchLengthMetres=0,
            DistributionAndRiserApplicable=true,DistributionLengthMetres=Required(DhwMain,"DHW main length",true),RiserLengthMetres=Required(DhwRiser,"DHW riser length",true),
            HasCirculation=Circulation,CirculationDistributionLengthMetres=Required(CirculationMain,"circulation main length",true),
            CirculationRiserLengthMetres=Required(CirculationRiser,"circulation riser length",true),DistributionLocation=DhwMainLocation,
            RiserLocation=DhwRiserLocation,StorageLocation=CylinderLocation,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=Source};
        if(!Circulation&&(dhw.CirculationDistributionLengthMetres>0||dhw.CirculationRiserLengthMetres>0))throw new ArgumentException("Inactive circulation requires zero lengths.");
        var auxiliary=H5056AuxiliaryEnergyCatalog.Resolve(template) with{HasHydronicHeatingDistributionPump=true,HasDhwCirculationPump=Circulation,Source=Source};
        var services=new H5056PhysicalHeatPumpServices(Source,SourceKind){SourceAuxiliary=new H5056PhysicalSourceAuxiliary(Source,
            Required(NominalElectricalKw,"source electrical rating"),HighEfficiency,Required(FractionOutsideCop,"fraction outside COP",true),AirDriveKw)};
        var classification=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"HEAT_PUMP",null,Required(Rating,"compressor rating")){
            IndependentProductionGenerator=true,HeatPumpSourceSinkFamily=services.Family,ConstructionYear=year};
        var emission=seed.Emission with{EmitterType=EmitterType,SourceTranscribed=false,Source=Source};
        var prefix="ZM-"+Guid.NewGuid().ToString("N");var main=Required(HeatingMain,"heating main length",true);var riser=Required(HeatingRiser,"heating riser length",true);
        var group=H5056IndependentMonthlyPlantGroups.MaterializeHeatPump(plan.Rows[0].BuildingId,prefix+"-PLANT",prefix+"-HP",prefix+"-TW",prefix+"-TANK",
            services,classification,new B.CommonPhysical(distribution,main,riser,dhw,heat,water,tank),auxiliary,
            zones.Select(z=>new H5056SharedMonthlyPlan.ZoneEmission(z,emission)).ToArray(),
            new[]{new H5056MultiCircuitNetwork.HeatingCircuit(prefix+"-RH",distribution,main,riser,heat,true,hours)},Source);
        return IndependentPlantAuthoring.Serialize(new H5056IndependentMonthlyPlantGroups(Array.Empty<H5056SharedMonthlyPlan>()){HeatPumps=new[]{group}});
    }
}
