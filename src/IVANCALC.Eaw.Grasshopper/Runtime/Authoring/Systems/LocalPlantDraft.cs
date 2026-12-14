using System.Globalization;
using System.ComponentModel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Creation adapter for existing local physical operator contracts. No validation ID dispatch.
/// Source-row characteristics remain locked by the existing admission guard.</summary>
public sealed class LocalPlantDraft
{
    public enum Topology { GroundwaterHeatPump, AirHeatPumpWithLogBoiler, SolarWoodchip, ElectricWithPv, ElectricWithPvAndStorage, ElectricWithPvAndSolarMandate }
    public Topology Technology {get;set;}
    public enum ElectricityConversion { Annual, MonthlyAnnualFallback, MonthlyAp2025 }
    [Category("PV conversion factors")]
    [Description("Annual (default); monthly annual-factor fallback (source-open); or existing AP 2025 monthly electricity profile (nonstatutory). Monthly modes require the solar-mandate PV/storage topology.")]
    public ElectricityConversion ConversionBasis {get;set;}
    public string Source {get;set;}="";
    [Description("Explicit local design outdoor temperature, °C; not a climate-class mean.")]
    public double? DesignOutdoorTemperatureCelsius {get;set;}
    public double? HeatPumpKilowatts {get;set;}
    [Category("Assessment — independent reference plant")]
    [Description("Optional, previously supported REF11N comparison: independent reference air/water HP rating at the Table 43 nominal point (kW). Not the installed HP rating. Blank retains automatic building sizing. This declaration is comparative, not statutory.")]
    public double? ReferenceHeatPumpKilowatts {get;set;}
    [Category("Assessment — independent reference plant")]
    [Description("Independent source for the declared reference nominal rating and rating point. Required with a rating; leave blank when using automatic sizing.")]
    public string ReferenceHeatPumpRatingSource {get;set;}="";
    public double? HeatingBufferLitres {get;set;}
    public double? DhwCylinderLitres {get;set;}
    public double? BackupBoilerKilowatts {get;set;}
    public double? FanKilowatts {get;set;}
    public double? SolargebotKilowatts {get;set;}
    public double? CompensationPvKilowatts {get;set;}
    public double? BatteryUsableKilowattHours {get;set;}
    public double? BatteryMaximumChargeKilowatts {get;set;}
    [Description("Historical classes: 12 rows, 66 semicolon-separated counts, no header. HourlyStandardTime: month;day;hour;temperature_C header, 8760 ordered records. Select format below. Explicit independent RK source required.")]
    public string ReferenceClassesFile {get;set;}="";
    public ClimateAuthority.Format ReferenceClimateFormat {get;set;}
    [Description("Same format as RK, independently sourced for SK.")]
    public string SiteClassesFile {get;set;}="";
    public ClimateAuthority.Format SiteClimateFormat {get;set;}
    [Description("Provenance of the reference temperature distribution.")]
    public string ReferenceClassesSource {get;set;}="";
    public string SiteClassesSource {get;set;}="";
    public static H5056ComparisonClimateClasses ReadClasses(string path,string source,ClimateBasis basis)
    {
        if(string.IsNullOrWhiteSpace(path))throw new ArgumentException("Supply the "+basis+" climate-class file.");
        var rows=File.ReadAllLines(path).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Split(';').Select(v=>double.Parse(v,NumberStyles.Float,CultureInfo.InvariantCulture)).ToArray()).ToArray();
        var c=new H5056ComparisonClimateClasses(source,rows,basis);_=c.CopyHours();return c;
    }
    public string Build(EawZoneAssignmentPlan plan)
    {
        if(plan.IsPlaceholder||plan.Rows.Count!=1||plan.Rows[0].UseProfileId!="WG_1_2")throw new InvalidOperationException("Local equipment creation requires one WG_1_2 zone.");
        var solar=Technology==Topology.SolarWoodchip;
        var rk=solar?null:ClimateAuthority.Read(ReferenceClassesFile,ReferenceClassesSource,ClimateBasis.Reference,ReferenceClimateFormat);
        var sk=solar?null:ClimateAuthority.Read(SiteClassesFile,SiteClassesSource,ClimateBasis.Site,SiteClimateFormat);
        if(rk!=null&&sk!=null)ClimateAuthority.RequireIndependent(rk,sk);
        return Build(new ZoneId(plan.Rows[0].ZoneId),rk,sk);
    }
    public string Build(ZoneId zone,H5056ComparisonClimateClasses? rk,H5056ComparisonClimateClasses? sk)
    {
        if(string.IsNullOrWhiteSpace(Source)||DesignOutdoorTemperatureCelsius is not double nat)throw new ArgumentException("Declare equipment provenance and local design temperature.");
        var groundwater=Technology==Topology.GroundwaterHeatPump;var bivalent=Technology==Topology.AirHeatPumpWithLogBoiler;var hp=groundwater||bivalent;var solar=Technology==Topology.SolarWoodchip;var mandate=Technology==Topology.ElectricWithPvAndSolarMandate;
        if(!Enum.IsDefined(ConversionBasis)||(!mandate&&ConversionBasis!=ElectricityConversion.Annual))throw new ArgumentException("Monthly electricity conversion requires the solar-mandate PV/storage topology.");
        double Required(double? x,string label,bool zero=false)=>x is double d&&double.IsFinite(d)&&(zero?d>=0:d>0)?d:throw new ArgumentException("Declare "+label+".");
        void Absent(params double?[] x){if(x.Any(v=>v.HasValue))throw new ArgumentException("Inactive topology has physical declarations; clear the inapplicable fields.");}
        var preset=Technology switch{Topology.GroundwaterHeatPump=>H5056HeatingDhwPreset.EfhGroundwaterHeatPump,Topology.AirHeatPumpWithLogBoiler=>H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,Topology.SolarWoodchip=>H5056HeatingDhwPreset.EfhSolarThermalWoodChip,Topology.ElectricWithPv=>H5056HeatingDhwPreset.EfhPvDirectElectric,Topology.ElectricWithPvAndStorage=>H5056HeatingDhwPreset.EfhPvDirectElectricBattery,Topology.ElectricWithPvAndSolarMandate=>ConversionBasis==ElectricityConversion.Annual?H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate:H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,_=>throw new ArgumentOutOfRangeException()};
        var e=H5056PhysicalOperatorResolution.DescribeLegacyOperator(preset);var prefix="ZM-"+Guid.NewGuid().ToString("N");
        H5056LocalHeatPumpEquipment? hpEquipment=null;
        if(hp){if(groundwater)Absent(HeatingBufferLitres,DhwCylinderLitres,BackupBoilerKilowatts);hpEquipment=new H5056LocalHeatPumpEquipment(Source,Required(HeatPumpKilowatts,"HP rating"),bivalent?Required(HeatingBufferLitres,"buffer volume"):0,bivalent?Required(DhwCylinderLitres,"DHW cylinder"):0,bivalent?Required(BackupBoilerKilowatts,"backup boiler rating"):0,Required(FanKilowatts,"fan power",true)).Validate(groundwater);}
        else Absent(HeatPumpKilowatts,HeatingBufferLitres,DhwCylinderLitres,BackupBoilerKilowatts,FanKilowatts);
        if(solar){if(rk!=null||sk!=null||!string.IsNullOrWhiteSpace(ReferenceClassesFile)||!string.IsNullOrWhiteSpace(SiteClassesFile))throw new ArgumentException("Solar-woodchip route does not use these classes.");}else{if(rk==null||sk==null)throw new ArgumentException("Both independently declared climate-class distributions are required.");rk.RequireBasis(ClimateBasis.Reference);sk.RequireBasis(ClimateBasis.Site);_=rk.CopyHours();_=sk.CopyHours();}
        H5056PhotovoltaicPeakPowerPartition? partition=null;H5050DeclaredElectricalStorage? battery=null;
        if(mandate){partition=new H5056PhotovoltaicPeakPowerPartition(Required(SolargebotKilowatts,"Solargebot kWp"),Required(CompensationPvKilowatts,"compensation kWp"),0).Validate();battery=new(Required(BatteryUsableKilowattHours,"usable battery capacity"),Required(BatteryMaximumChargeKilowatts,"battery charging power"),Source);battery.Validate();}else Absent(SolargebotKilowatts,CompensationPvKilowatts,BatteryUsableKilowattHours,BatteryMaximumChargeKilowatts);
        H5050DeclaredReferenceHeatPumpRating? declaredReference=null;
        if(ReferenceHeatPumpKilowatts.HasValue || !string.IsNullOrWhiteSpace(ReferenceHeatPumpRatingSource))
        {
            if(!H5050ReferenceComparisonMethod.IsHeatPumpReference(preset) || !ReferenceHeatPumpKilowatts.HasValue)
                throw new ArgumentException("The independent reference rating declaration requires an applicable reference HP and a positive rating with provenance.");
            declaredReference=new H5050DeclaredReferenceHeatPumpRating(ReferenceHeatPumpKilowatts.Value,ReferenceHeatPumpRatingSource).Validate();
        }
        var climate=new H5056InstalledCatalogInputs(Source,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,nat,rk,sk,hpEquipment){DeclaredElectricalStorage=battery,ElectricityMonthlyFactors=ConversionBasis==ElectricityConversion.MonthlyAp2025?H5050MonthlyConversionFactorCatalog.ResolveAp2025Electricity():null,DeclaredReferenceHeatPumpRating=declaredReference};
        var dhw=e.Dhw! with {DistributionAndRiserApplicable=false,SourceTranscribed=false,Source=Source,StorageVolumeLitres=bivalent?hpEquipment!.DhwStorageLitres:e.Dhw!.StorageVolumeLitres};
        var topology=new H5056DhwPhysicalTopology(dhw,bivalent||solar?H5056DhwGeneratorConnection.SharedHeatingGenerator:H5056DhwGeneratorConnection.IndependentDirectElectric,prefix+"-DHW",Source);
        var pipes=hp||solar?new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,BranchInsulation:groundwater?null:H5056PipeInsulationRatio.EqualDiameterPre2025,SourceId:Source):null;
        var storage=bivalent?new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:hpEquipment!.HeatingBufferLitres,Location:H5056PipeLocation.Conditioned,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:Source){PhysicalStorageId=prefix+"-BUFFER"}:solar?new H5056HeatingStorageAuthoringDefinition(HasSolarRegister:true,SolarRegisterConnectionsInsulated:true,SourceId:Source):null;
        var selection=new H5056InstalledPhysicalSelection(zone,Source,e,climate,hp?new H5056SystemOverrides(NominalHeatingPowerKilowatts:hpEquipment!.NominalHeatPumpKilowatts):null,DhwTopology:topology,HeatingDistribution:pipes,HeatingStorage:storage,PvPartition:partition);
        H5056PhysicalOperatorResolution.ValidateBoundRows(selection.Materialize());return InstalledEquipmentAuthoring.Serialize(selection);
    }
}
