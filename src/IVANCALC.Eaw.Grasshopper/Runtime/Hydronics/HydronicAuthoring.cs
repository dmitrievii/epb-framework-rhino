using System.ComponentModel;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit ordinary-authoring boundary for the already qualified dry cooling circuit.
/// The normative preset remains intact. No normative pump or rejection equipment is silently
/// counted in this compressor-only hourly projection.</summary>
public static class HydronicAuthoring
{
    public sealed record Input(double Eer,double SupplyCelsius,double MinimumSupplyCelsius,double MaximumSupplyCelsius,
        double DewPointUpperBoundCelsius,double DewPointMarginKelvin,string DewPointEvidence,
        double RatedTerminalKw,double RatedMeanDeltaKelvin,double RatedWaterDeltaKelvin,double Exponent,double WaterCapacityKwhM3K,
        double SupplyUaWPerK,double ReturnUaWPerK,double? ExternalAmbientCelsius,double DesignFlowM3h,double DesignPressurePa,
        double PumpEfficiency,double MotorLossFractionToFluid,double MinimumGeneratorCelsius,double MaximumGeneratorCelsius,bool ColdPipesProtected)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool InsideServedZone {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? ConvectiveFraction {get;init;}
        public HydronicCooling.Declaration Freeze(string zone)
        {
            Require(!string.IsNullOrWhiteSpace(zone)&&double.IsFinite(Eer)&&Eer>0,"explicit positive compressor EER and zone identity required");
            Require(InsideServedZone?ExternalAmbientCelsius is null&&ConvectiveFraction is double f&&double.IsFinite(f)&&f>=0&&f<=1:ExternalAmbientCelsius is double t&&double.IsFinite(t)&&ConvectiveFraction is null,"choose either external ambient or served-zone heat partition");
            var id="REF15B4:HYDRONIC:"+Uri.EscapeDataString(zone);var ambient=new PhysicalDistributionRuntime.Ambient(InsideServedZone?zone:null,ExternalAmbientCelsius,ConvectiveFraction??1);
            var b=new PhysicalDistributionRuntime.Boundary(new(id+":SUPPLY",SupplyUaWPerK,ambient),new(id+":RETURN",ReturnUaWPerK,ambient),new(id+":PUMP",DesignFlowM3h,DesignPressurePa,PumpEfficiency,MotorLossFractionToFluid,ambient),MinimumGeneratorCelsius,MaximumGeneratorCelsius,ColdPipesProtected);
            var p=new HydronicCooling.Declaration(id+":CIRCUIT",id+":TERMINAL",SupplyCelsius,MinimumSupplyCelsius,MaximumSupplyCelsius,DewPointUpperBoundCelsius,DewPointMarginKelvin,RatedTerminalKw,RatedMeanDeltaKelvin,RatedWaterDeltaKelvin,Exponent,WaterCapacityKwhM3K,b,DewPointEvidence){RecoveryZoneId=InsideServedZone?zone:null};
            HydronicCooling.Validate(p);return p;
        }
        public Input Validate(){_=Freeze("VALIDATION");return this;}
    }
    private static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException("REF15B4-HF1C-HOLD: "+msg);}
    public static void ValidateCore(H5058CoolingDefinition c)
    {
        Require(c.ZoneIds.Count==1&&c.SourceInputsClosed&&c.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&c.CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly&&
            c.StaticCoolingSystem is H5058StaticCoolingSystemKind.CoolingCeiling16_18 or H5058StaticCoolingSystemKind.ActivatedSlab18_20&&c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity&&c.UseNormativeGenerationDefaults&&c.GeneratorMachines is not {Count:>0}&&c.AnnexBSharedHeatGeneratorId is null&&c.RltPumpCircuit is null&&c.RltCoolingMedium==H5058RltCoolingMediumKind.None&&c.StaticCoolingPumpEnergyRatio==0&&c.RltCoolingPumpEnergyRatio==0&&c.RoomFanKind==H5058RoomFanKind.None&&c.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled,"one ordinary dry radiant cooling terminal and independent central compression template required");
        var basis=BuildingModelComponentRuntime.GenericCoolingPreset(2,c.ZoneIds,c.BuildingUse);
        Require(c.StaticPumpCircuit is {} p&&basis.StaticPumpCircuit is {} b&&p with{SourceNote=b.SourceNote,DeclaredDesignPressurePascal=null,DeclaredDesignVolumeFlowCubicMetresPerSecond=null,DeclaredNominalElectricalPowerKilowatts=null}==b&&
            (p.DeclaredDesignPressurePascal is null&&p.DeclaredDesignVolumeFlowCubicMetresPerSecond is null&&p.DeclaredNominalElectricalPowerKilowatts is null||p.SourceNote.EndsWith(PumpDesignSource,StringComparison.Ordinal))&&c.HeatRejectionKind==basis.HeatRejectionKind,"custom normative pumps or rejection topology cannot be replaced by the explicit hourly circuit");
    }
    const string PumpDesignSource="; REF15B4HF1C: common declared pump design point (not monthly admission)";
    public static H5058CoolingDefinition BindPumpDesign(H5058CoolingDefinition c,Input input)
    {
        ValidateCore(c);input.Validate();var pump=c.StaticPumpCircuit!;
        var flow=input.DesignFlowM3h/3600d;
        var power=H5058EquationKernel.Eq38StaticHydraulicPower(input.DesignPressurePa,flow)/input.PumpEfficiency;
        Require(double.IsFinite(power)&&power>=0,"invalid common pump design point");
        return c with{StaticPumpCircuit=pump with{DeclaredDesignPressurePascal=input.DesignPressurePa,DeclaredDesignVolumeFlowCubicMetresPerSecond=flow,DeclaredNominalElectricalPowerKilowatts=power,SourceNote=pump.SourceNote.EndsWith(PumpDesignSource,StringComparison.Ordinal)?pump.SourceNote:pump.SourceNote+PumpDesignSource}};
    }
    public static EawCoolingSystemData Project(EawCoolingSystemData d)
    {
        var c=d.CoreDefinition;var g=d.Generator;var p=d.HydronicCooling;var eer=d.HydronicCompressorEer;
        ValidateCore(c);
        Require(d.SourceInputsClosed&&g.SourceInputsClosed&&d.ZoneIds.Count==1&&d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds)&&p is not null&&p.ReversibleHeatingGeneratorId is null&&eer is double e&&double.IsFinite(e)&&e>0&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.Storage is null&&d.RltLink is null&&d.Distribution is null&&d.FrozenEn15316Part2Emission is null&&c.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared&&double.IsFinite(g.RatedCapacityKilowatts)&&g.RatedCapacityKilowatts>0&&g.RatedCapacityKilowatts==c.NominalCoolingCapacityKilowatts&&g==BuildingModelComponentRuntime.GeneratorDataFromDefinition(c),"unresolved rating or competing physical contract");
        var id="REF15B4:HYDRONIC:"+Uri.EscapeDataString(d.ZoneIds[0].Value);
        Require(p!.CircuitId==id+":CIRCUIT"&&p.TerminalId==id+":TERMINAL"&&p.Distribution.Supply.Id==id+":SUPPLY"&&p.Distribution.Return.Id==id+":RETURN"&&p.Distribution.Circulator.Id==id+":PUMP","ordinary circuit identity does not match zone owner");
        var pump=p.Distribution.Circulator;var nominalFlow=pump.DesignFlowM3h/3600d;
        Require(c.StaticPumpCircuit is {} n&&n.SourceNote.EndsWith(PumpDesignSource,StringComparison.Ordinal)&&n.DeclaredDesignPressurePascal==pump.DesignPressurePa&&n.DeclaredDesignVolumeFlowCubicMetresPerSecond==nominalFlow&&n.DeclaredNominalElectricalPowerKilowatts==H5058EquationKernel.Eq38StaticHydraulicPower(pump.DesignPressurePa,nominalFlow)/pump.Efficiency,"H5058 and hourly pump design point differ");
        // Scoped hourly representation only. The existing normative equipment definition stays frozen.
        var hourly=c with{GenerationEnergyEfficiencyRatio=eer!.Value,UseNormativeGenerationDefaults=false,DistributionEfficiency=1,EmissionEfficiency=1,AuxiliaryFraction=0,StaticPumpCircuit=null,HeatRejectionKind=H5058HeatRejectionKind.None};
        var generator=g with{DeclaredEerOrCop=eer,RejectionSystemId=null,Machine=g.Machine with{Id=id+":CHILLER",DeclaredEnergyEfficiencyRatio=eer,UseNormativeDefaults=false}};
        return d with{CoreDefinition=hourly,Generator=generator};
    }
}

/// <summary>Detached PropertyGrid editor. Blank means missing, never a fabricated physical value.</summary>
public sealed class HydronicCoolingTerminalDraft
{
    [Category("Mode"),Description("Explicit hourly dry radiant circuit, protected pipes; compressor and pump electricity only. Heat rejection auxiliaries and national monthly settlement are outside this model.")]
    public bool Enabled {get;set;}
    [Category("Generator")] public double? Eer {get;set;}
    [Category("Generator")] public double? MinimumGeneratorCelsius {get;set;}
    [Category("Generator")] public double? MaximumGeneratorCelsius {get;set;}
    [Category("Water circuit")] public double? SupplyCelsius {get;set;}
    [Category("Water circuit")] public double? MinimumSupplyCelsius {get;set;}
    [Category("Water circuit")] public double? MaximumSupplyCelsius {get;set;}
    [Category("Water circuit")] public double? WaterCapacityKwhM3K {get;set;}
    [Category("Dew point")] public double? DewPointUpperBoundCelsius {get;set;}
    [Category("Dew point")] public double? DewPointMarginKelvin {get;set;}
    [Category("Dew point")] public string? DewPointEvidence {get;set;}
    [Category("Terminal rating"),Description("Thermal product rating at declared mean water-to-room temperature difference; not the optional zone control ceiling.")] public double? RatedTerminalKw {get;set;}
    [Category("Terminal rating")] public double? RatedMeanDeltaKelvin {get;set;}
    [Category("Terminal rating")] public double? RatedWaterDeltaKelvin {get;set;}
    [Category("Terminal rating")] public double? Exponent {get;set;}
    [Category("Distribution")] public double? SupplyUaWPerK {get;set;}
    [Category("Distribution")] public double? ReturnUaWPerK {get;set;}
    [Category("Distribution location")] public double? ExternalAmbientCelsius {get;set;}
    [Category("Distribution location"),Description("All pipes and pump in the served zone. Leave external ambient blank.")] public bool InsideServedZone {get;set;}
    [Category("Distribution location"),Description("Required only for inside-zone signed heat exchange.")] public double? ConvectiveFraction {get;set;}
    [Category("Distribution")] public bool ColdPipesProtected {get;set;}
    [Category("Pump")] public double? DesignFlowM3h {get;set;}
    [Category("Pump")] public double? DesignPressurePa {get;set;}
    [Category("Pump")] public double? PumpEfficiency {get;set;}
    [Category("Pump")] public double? MotorLossFractionToFluid {get;set;}
    public HydronicCoolingTerminalDraft(HydronicAuthoring.Input? p=null)
    {
        if(p is null)return;Enabled=true;Eer=p.Eer;SupplyCelsius=p.SupplyCelsius;MinimumSupplyCelsius=p.MinimumSupplyCelsius;MaximumSupplyCelsius=p.MaximumSupplyCelsius;DewPointUpperBoundCelsius=p.DewPointUpperBoundCelsius;DewPointMarginKelvin=p.DewPointMarginKelvin;DewPointEvidence=p.DewPointEvidence;RatedTerminalKw=p.RatedTerminalKw;RatedMeanDeltaKelvin=p.RatedMeanDeltaKelvin;RatedWaterDeltaKelvin=p.RatedWaterDeltaKelvin;Exponent=p.Exponent;WaterCapacityKwhM3K=p.WaterCapacityKwhM3K;SupplyUaWPerK=p.SupplyUaWPerK;ReturnUaWPerK=p.ReturnUaWPerK;ExternalAmbientCelsius=p.ExternalAmbientCelsius;DesignFlowM3h=p.DesignFlowM3h;DesignPressurePa=p.DesignPressurePa;PumpEfficiency=p.PumpEfficiency;MotorLossFractionToFluid=p.MotorLossFractionToFluid;MinimumGeneratorCelsius=p.MinimumGeneratorCelsius;MaximumGeneratorCelsius=p.MaximumGeneratorCelsius;ColdPipesProtected=p.ColdPipesProtected;InsideServedZone=p.InsideServedZone;ConvectiveFraction=p.ConvectiveFraction;
    }
    public HydronicAuthoring.Input? Build()
    {
        if(!Enabled)return null;
        static double V(double? value,[System.Runtime.CompilerServices.CallerArgumentExpression("value")]string name="")=>value is double x&&double.IsFinite(x)?x:throw new ArgumentException("Missing explicit hydronic property: "+name);
        return new HydronicAuthoring.Input(V(Eer),V(SupplyCelsius),V(MinimumSupplyCelsius),V(MaximumSupplyCelsius),V(DewPointUpperBoundCelsius),V(DewPointMarginKelvin),DewPointEvidence??"",V(RatedTerminalKw),V(RatedMeanDeltaKelvin),V(RatedWaterDeltaKelvin),V(Exponent),V(WaterCapacityKwhM3K),V(SupplyUaWPerK),V(ReturnUaWPerK),ExternalAmbientCelsius,V(DesignFlowM3h),V(DesignPressurePa),V(PumpEfficiency),V(MotorLossFractionToFluid),V(MinimumGeneratorCelsius),V(MaximumGeneratorCelsius),ColdPipesProtected){InsideServedZone=InsideServedZone,ConvectiveFraction=ConvectiveFraction}.Validate();
    }
}
