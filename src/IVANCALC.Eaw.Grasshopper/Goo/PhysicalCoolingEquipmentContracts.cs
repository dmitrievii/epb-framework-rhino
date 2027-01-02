using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>One explicitly installed hydronic AHU cooling branch. This declares the physical
/// service topology, not a validation identity or a solver choice.</summary>
public sealed record EawRltOnlyCoolingBranch(
    H5058RltCoolingMediumKind Medium,
    H5058HumidityRequirement HumidityRequirement,
    H5058AirDistributionKind AirDistribution,
    H5058DistributionLocation DistributionLocation,
    bool HeatRecoveryPresent,
    H5058PumpCircuitDefinition Pump)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? HourlyCompressorEer {get;init;}
    public void Validate()
    {
        if(HourlyCompressorEer is double e&&(!double.IsFinite(e)||e<=0))throw new ArgumentException("Explicit AHU-only compressor EER must be positive.");
        if(Medium is not (H5058RltCoolingMediumKind.ChilledWater6_12 or H5058RltCoolingMediumKind.ChilledWater14_18 or H5058RltCoolingMediumKind.ChilledWater18_20) ||
            !Enum.IsDefined(HumidityRequirement)||!Enum.IsDefined(AirDistribution)||!Enum.IsDefined(DistributionLocation)||Pump is null)
            throw new ArgumentException("A hydronic RLT-only branch requires explicit chilled-water medium, air distribution and pump components.");
    }
}

/// <summary>Physical input changes to a single existing building-owned H5058 installation.
/// Null means inherit the selected physical equipment. No validation-case selector.</summary>
public sealed record EawCoolingPhysicalEquipment(
    double? NominalCapacityKilowatts = null,
    H5058PumpCircuitDefinition? StaticPump = null,
    H5058PumpCircuitDefinition? RltPump = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EawRltOnlyCoolingBranch? RltOnlyBranch { get; init; }
    /// <summary>Explicit independent heat supply to a heat-driven absorption machine; Electricity denotes a declared direct electric heater at unit efficiency (H5058-2 Table 1 note a), not a compressor or shared-generator connection.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050EnergyCarrier? AbsorptionHeatCarrier { get; init; }
    /// <summary>Explicit unit-efficiency direct electric heat production for the absorption generator.
    /// Only the source-described 100% heater is currently supported. This is physical input, not a conversion override.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? AbsorptionDirectElectricEfficiency { get; init; }
    /// <summary>Explicit compressor-only sensible DX boundary; null retains the existing template. Optional indoor fan is declared separately; latent and whole-unit energy are not covered.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DxCompressorEer { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? MonthlyRatedEer {get;init;}
    /// <summary>Indoor fan electrical nameplate W, cycles with compressor; all heat enters room air. Null leaves fan outside the explicitly partial model.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? DxIndoorFanWatts { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Runtime.HydronicAuthoring.Input? HydronicHourly {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5058CoolingOperatingTimeKind? DistrictTransferPumpOperatingTime {get;init;}
    public EawCoolingPhysicalEquipment Validate()
    {
        if(NominalCapacityKilowatts is {} n && (!double.IsFinite(n)||n<=0))
            throw new ArgumentException("Declared cooling generator capacity must be positive; leave empty for template/Annex A.");
        if(MonthlyRatedEer is double monthly&&(!double.IsFinite(monthly)||monthly<=0||DxCompressorEer is not null||HydronicHourly is not null||RltOnlyBranch is not null))throw new ArgumentException("Declared monthly whole-unit EER must be positive and independent of hourly compressor-only settings.");
        if(DxCompressorEer is double eer && (!double.IsFinite(eer)||eer<=0||NominalCapacityKilowatts is null||StaticPump is not null||RltPump is not null||RltOnlyBranch is not null||AbsorptionHeatCarrier is not null))
            throw new ArgumentException("Declared compressor-only DX requires positive EER and explicit nominal capacity, without hydronic or absorption equipment.");
        if(DxIndoorFanWatts is double fan && (DxCompressorEer is null||!double.IsFinite(fan)||fan<0||fan>=NominalCapacityKilowatts!.Value*1000))
            throw new ArgumentException("Indoor DX fan must be nonnegative and below gross cooling rating; explicit compressor mode required.");
        if(HydronicHourly is not null){HydronicHourly.Validate();if(NominalCapacityKilowatts is null||DxCompressorEer is not null||DxIndoorFanWatts is not null||StaticPump is not null||RltPump is not null||RltOnlyBranch is not null||AbsorptionHeatCarrier is not null)throw new ArgumentException("Explicit hydronic hourly mode requires one declared machine rating and no competing overrides.");}
        RltOnlyBranch?.Validate();
        if(RltOnlyBranch?.HourlyCompressorEer is not null&&NominalCapacityKilowatts is null)throw new ArgumentException("Hourly AHU-only compressor requires declared generator capacity.");
        if(AbsorptionHeatCarrier is {} heat && heat is not (H5050EnergyCarrier.Electricity or H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatChp or H5050EnergyCarrier.WasteHeat))
            throw new ArgumentException("Independent absorption heat supply requires a supported thermal carrier or a declared direct electric heater at unit efficiency; purchased chilled energy is not a heat source.");
        if(AbsorptionHeatCarrier==H5050EnergyCarrier.Electricity ? AbsorptionDirectElectricEfficiency!=1.0 : AbsorptionDirectElectricEfficiency is not null)
            throw new ArgumentException("Direct electric absorption supply requires an explicitly declared unit-efficiency heater; efficiency is not applicable to other carriers.");
        if(RltOnlyBranch is not null && StaticPump is not null)throw new ArgumentException("RLT-only cooling cannot retain a static pump.");
        foreach(var p in new[]{StaticPump,RltPump,RltOnlyBranch?.Pump}.OfType<H5058PumpCircuitDefinition>())
        {
            if(!Enum.IsDefined(p.GeneratorHeatExchanger)||!Enum.IsDefined(p.ControlValve)||!Enum.IsDefined(p.ConsumerHeatExchanger)||!Enum.IsDefined(p.Adaptation)||!Enum.IsDefined(p.PumpControl))
                throw new ArgumentException("Unknown physical cooling pump component.");
            foreach(var value in new[]{p.DeclaredNominalElectricalPowerKilowatts,p.DeclaredDesignPressurePascal,p.DeclaredDesignVolumeFlowCubicMetresPerSecond,p.DistrictTransferDesignCoolingKilowatts})
                if(value is {} v && (!double.IsFinite(v)||v<=0))throw new ArgumentException("Cooling pump power, pressure and flow must be positive when declared.");
            if(p.MinimumFlowCubicMetresPerSecond is {} min && (!double.IsFinite(min)||min<0||p.DeclaredDesignVolumeFlowCubicMetresPerSecond is {} max && min>max))throw new ArgumentException("Invalid minimum cooling flow.");
        }
        if(RltPump?.DistrictTransferDesignCoolingKilowatts is not null ||
            RltOnlyBranch?.Pump.DistrictTransferDesignCoolingKilowatts is not null ||
            (DistrictTransferPumpOperatingTime is not null || StaticPump?.DistrictTransferDesignCoolingKilowatts is not null) &&
            (DistrictTransferPumpOperatingTime is not (H5058CoolingOperatingTimeKind.YearRound or H5058CoolingOperatingTimeKind.SeasonalShutdown) ||
                StaticPump?.DistrictTransferDesignCoolingKilowatts is null || string.IsNullOrWhiteSpace(StaticPump.SourceNote)))
            throw new ArgumentException("A district transfer pump requires a source-backed static circuit and explicit common seasonal or year-round operation.");
        return this;
    }
    public H5058CoolingDefinition Apply(H5058CoolingDefinition core)
    {
        Validate();
        if(MonthlyRatedEer is double monthly)
        {
            if(core.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression||core.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion||core.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly||core.GeneratorMachines is {Count:>0}||!core.UseNormativeGenerationDefaults)throw new InvalidOperationException("Declared monthly whole-unit EER requires the existing single DX monthly operator.");
            core=core with{DeclaredMonthlyRatedEer=monthly};
        }
        if(DxCompressorEer is not null && (core.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression||core.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion||core.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly||core.ZoneIds.Count!=1||core.StaticPumpCircuit is not null||core.RltPumpCircuit is not null||core.RltCoolingMedium!=H5058RltCoolingMediumKind.None||core.GeneratorMachines is {Count:>0}||core.HeatRejectionKind!=H5058HeatRejectionKind.None))
            throw new InvalidOperationException("Declared compressor-only DX requires one ordinary independent direct-expansion room unit.");
        if(HydronicHourly is not null)Runtime.HydronicAuthoring.ValidateCore(core);
        if(core.GeneratorMachines is {Count:>1})throw new InvalidOperationException("Single installation editor cannot replace a multi-machine plant.");
        if(AbsorptionHeatCarrier is {} carrier)
        {
            if(core.SystemKind!=H5058CoolingSystemKind.AbsorptionActivatedSlab || core.AnnexBSharedHeatGeneratorId is not null ||
               core.GeneratorMachines?.Any(m=>(m.SystemKind??core.SystemKind)!=H5058CoolingSystemKind.AbsorptionActivatedSlab)==true)
                throw new InvalidOperationException("Independent absorption heat supply requires one heat-driven absorption machine, without a shared heat-generator owner.");
            core=core with {FinalEnergyCarrier=carrier};
        }
        if(RltOnlyBranch is {} branch)
        {
            if(core.SystemKind!=H5058CoolingSystemKind.WaterCooledCentralCompression)
                throw new InvalidOperationException("This physical RLT-only branch is supported for the single water-cooled central compression machine.");
            core=core with {CoolingTopology=H5058CoolingTopology.RltOnly,
                StaticCoolingSystem=H5058StaticCoolingSystemKind.None,StaticPumpCircuit=null,StaticCoolingPumpEnergyRatio=0,
                RltCoolingMedium=branch.Medium,RltHumidityRequirement=branch.HumidityRequirement,
                AirDistributionKind=branch.AirDistribution,RltDistributionLocation=branch.DistributionLocation,
                RltHeatRecoveryPresent=branch.HeatRecoveryPresent,RltPumpCircuit=branch.Pump,
                GeneratorMachines=core.GeneratorMachines?.Select(m=>m with{RltHeatRecoveryPresent=branch.HeatRecoveryPresent}).ToArray()};
        }
        var districtTransfer=DistrictTransferPumpOperatingTime is not null;
        if(districtTransfer && (core.SystemKind!=H5058CoolingSystemKind.DistrictCooling ||
            core.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly ||
            core.StaticCoolingSystem is H5058StaticCoolingSystemKind.None or H5058StaticCoolingSystemKind.DirectExpansion))
            throw new InvalidOperationException("District transfer pump requires purchased chilled water and an existing static hydronic distribution topology.");
        if(StaticPump is not null && core.StaticPumpCircuit is null && !districtTransfer || RltPump is not null && core.RltPumpCircuit is null)
            throw new InvalidOperationException("Cooling pump override requires an existing corresponding hydronic circuit.");
        if(StaticPump is {} s && core.StaticPumpCircuit is {} os && (s.GeneratorHeatExchanger!=os.GeneratorHeatExchanger||s.ConsumerHeatExchanger!=os.ConsumerHeatExchanger) ||
            RltPump is {} r && core.RltPumpCircuit is {} orp && (r.GeneratorHeatExchanger!=orp.GeneratorHeatExchanger||r.ConsumerHeatExchanger!=orp.ConsumerHeatExchanger))
            throw new InvalidOperationException("Cooling pump override cannot change the existing exchanger ownership.");
        core=core with {StaticPumpCircuit=StaticPump??core.StaticPumpCircuit,RltPumpCircuit=RltPump??core.RltPumpCircuit};
        if(districtTransfer)core=core with {CoolingOperatingTimeKind=DistrictTransferPumpOperatingTime!.Value,
            UseNormativeGenerationDefaults=true};
        if(NominalCapacityKilowatts is {} capacity)
            core=core with {NominalCoolingCapacityKilowatts=capacity,CapacityResolutionMode=H5058CoolingCapacityResolutionMode.Declared,
                CapacityResolutionSource="ZONE_MANAGER_DECLARED_PHYSICAL_CAPACITY",
                GeneratorMachines=core.GeneratorMachines?.Select(m=>m with{NominalCoolingCapacityKilowatts=capacity}).ToArray()};
        if(HydronicHourly is not null)core=Runtime.HydronicAuthoring.BindPumpDesign(core,HydronicHourly);
        return core;
    }
}
