namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>Source-traceable H 5058-1:2025-10 default tables used by the typed cooling branch.</summary>
public static class H5058NormativeDefaults
{
    public static double WaterCooledEer(H5058Refrigerant refrigerant, H5058CompressorKind compressor,
        H5058CoolingWaterTemperaturePair coolingWater, H5058ChilledWaterTemperaturePair chilledWater)
    {
        var warm = coolingWater == H5058CoolingWaterTemperaturePair.C40_45;
        var highEvap = chilledWater == H5058ChilledWaterTemperaturePair.C14_8;
        return (refrigerant, compressor, warm, highEvap) switch
        {
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, false, false) => 4.0,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, false, false) => 4.5,
            (H5058Refrigerant.R134a, H5058CompressorKind.Turbo, false, false) => 5.2,
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, false, true) => 4.6,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, false, true) => 5.3,
            (H5058Refrigerant.R134a, H5058CompressorKind.Turbo, false, true) => 5.9,
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, true, false) => 3.1,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, true, false) => 2.9,
            (H5058Refrigerant.R134a, H5058CompressorKind.Turbo, true, false) => 4.1,
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, true, true) => 3.7,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, true, true) => 3.7,
            (H5058Refrigerant.R134a, H5058CompressorKind.Turbo, true, true) => 4.8,

            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, false, false) => 3.8,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, false, false) => 4.2,
            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, false, true) => 4.4,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, false, true) => 4.9,
            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, true, false) => 3.0,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, true, false) => 2.7,
            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, true, true) => 3.6,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, true, true) => 3.3,

            (H5058Refrigerant.R717, H5058CompressorKind.Screw, false, false) => 4.6,
            (H5058Refrigerant.R717, H5058CompressorKind.Screw, false, true) => 5.4,
            (H5058Refrigerant.R717, H5058CompressorKind.Screw, true, false) => 3.1,
            (H5058Refrigerant.R717, H5058CompressorKind.Screw, true, true) => 3.7,

            _ => throw new ArgumentException("The selected refrigerant/compressor/temperature combination has no H 5058 default EER row.")
        };
    }

    public static double AirCooledEer(H5058Refrigerant refrigerant, H5058CompressorKind compressor, bool highEvaporatingTemperature) =>
        (refrigerant, compressor, highEvaporatingTemperature) switch
        {
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, false) => 2.8,
            (H5058Refrigerant.R134a, H5058CompressorKind.PistonScroll, true) => 3.5,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, false) => 3.0,
            (H5058Refrigerant.R134a, H5058CompressorKind.Screw, true) => 3.7,
            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, false) => 2.5,
            (H5058Refrigerant.R407C, H5058CompressorKind.PistonScroll, true) => 3.2,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, false) => 2.7,
            (H5058Refrigerant.R407C, H5058CompressorKind.Screw, true) => 3.4,
            (H5058Refrigerant.R717, H5058CompressorKind.Screw, false) => 3.2,
            (H5058Refrigerant.R717, H5058CompressorKind.Screw, true) => 3.9,
            _ => throw new ArgumentException("The selected air-cooled EER row is not defined.")
        };

    public static double RoomUnitEer(H5058RoomUnitKind kind) => kind switch
    {
        H5058RoomUnitKind.SingleSplit => 2.6,
        H5058RoomUnitKind.MultiSplit => 2.8,
        H5058RoomUnitKind.CompactWindowWall => 2.5,
        H5058RoomUnitKind.VariableRefrigerantFlow => 3.4,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>LiBr-H2O validation/default support: 80 C driving medium, 27/33 C cooling water, 14 C chilled-water outlet.</summary>
    public const double LibrAbsorptionThermalCoefficient80C_27_33_14C = 0.71;

    public static double AbsorptionThermalRatio(
        H5058CoolingWaterTemperaturePair coolingWater,
        H5058ChilledWaterTemperaturePair chilledWater,
        H5058HeatingMediumInletTemperature heatingMedium) =>
        H5058GenerationCatalog.AbsorptionThermalRatio(coolingWater, chilledWater, heatingMedium);

    public static double RejectionSpecificElectricityRatio(H5058HeatRejectionKind kind, bool additionalSilencer) =>
        (kind, additionalSilencer) switch
        {
            (H5058HeatRejectionKind.EvaporativeClosed, false) => 0.033,
            (H5058HeatRejectionKind.EvaporativeClosed, true) => 0.042,
            (H5058HeatRejectionKind.EvaporativeOpen, false) => 0.018,
            (H5058HeatRejectionKind.EvaporativeOpen, true) => 0.021,
            (H5058HeatRejectionKind.Dry, false) => 0.045,
            _ => throw new ArgumentException("No normative rejection-power row exists for this combination.")
        };

    public static (double EnergyRatio, double NominalPowerRatio) RoomFan(H5058RoomFanKind kind) => kind switch
    {
        H5058RoomFanKind.DirectExpansionDucted => (0.06, 0.030),
        H5058RoomFanKind.DirectExpansionCassette => (0.04, 0.020),
        H5058RoomFanKind.DirectExpansionWallParapet => (0.04, 0.020),
        H5058RoomFanKind.ChilledWaterFanCoil6C => (0.04, 0.020),
        H5058RoomFanKind.ChilledWaterFanCoil14C => (0.07, 0.035),
        H5058RoomFanKind.ChilledWaterDucted6C => (0.08, 0.040),
        _ => (0.0, 0.0)
    };

    public static double PumpComponentPressureDropKilopascal(H5058PumpComponent component) => component switch
    {
        H5058PumpComponent.PlateEvaporator => 40,
        H5058PumpComponent.TubeEvaporator => 30,
        H5058PumpComponent.Condenser => 45,
        H5058PumpComponent.CentralAirCooler => 35,
        H5058PumpComponent.CentralAirHeater => 20,
        H5058PumpComponent.InductionUnit => 35,
        H5058PumpComponent.CoolingCeilingOrConvector => 35,
        H5058PumpComponent.ThrottleOnOffValve => 10,
        H5058PumpComponent.ThreeWayDivertingValve => 10,
        H5058PumpComponent.None => 0,
        _ => throw new InvalidOperationException($"H 5058-1:2025-10 Table 14 contains no pressure-loss value for pump component '{component}'.")
    };


    public static (double CP1, double CP2) PumpControlCoefficients(H5058PumpControlKind kind) => kind switch
    {
        H5058PumpControlKind.Uncontrolled => (0.25, 0.75),
        H5058PumpControlKind.Controlled => (0.85, 0.15),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    public static double PumpBuildingFactor(bool existingBuilding) => existingBuilding ? 1.20 : 1.00;
    public static double StaticCoolingTemperatureSpreadKelvin(H5058StaticCoolingSystemKind kind) => kind switch
    {
        H5058StaticCoolingSystemKind.ChilledWater6_12 => 6.0,
        H5058StaticCoolingSystemKind.FanCoil8_14 => 6.0,
        H5058StaticCoolingSystemKind.Induction14_18 => 4.0,
        H5058StaticCoolingSystemKind.CoolingCeiling16_18 => 2.0,
        H5058StaticCoolingSystemKind.ActivatedSlab18_20 => 2.0,
        _ => throw new InvalidOperationException($"Static cooling system '{kind}' has no water-side pump temperature spread in H 5058-1:2025-10.")
    };
    public static double RltCoolingTemperatureSpreadKelvin(H5058RltCoolingMediumKind kind) => kind switch
    {
        H5058RltCoolingMediumKind.ChilledWater6_12 => 6.0,
        H5058RltCoolingMediumKind.ChilledWater14_18 => 4.0,
        H5058RltCoolingMediumKind.ChilledWater18_20 => 2.0,
        _ => throw new InvalidOperationException($"RLT cooling medium '{kind}' has no water-side pump temperature spread in H 5058-1:2025-10.")
    };
    public static double PumpControlValvePressureDropKilopascal(H5058PumpValveKind kind, double consumerHeatExchangerDropKilopascal) => kind switch
    {
        H5058PumpValveKind.None => 0.0,
        H5058PumpValveKind.ThrottleOnOff => PumpComponentPressureDropKilopascal(H5058PumpComponent.ThrottleOnOffValve),
        H5058PumpValveKind.ThreeWayDiverting => PumpComponentPressureDropKilopascal(H5058PumpComponent.ThreeWayDivertingValve),
        H5058PumpValveKind.ContinuousThrottleAuthority04 => H5058EquationKernel.Eq42ContinuousThrottleValvePressureDrop(consumerHeatExchangerDropKilopascal),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static double HydraulicBalancingFactor(bool hydraulicallyBalanced) => hydraulicallyBalanced ? 1.0 : 1.25;
    public static double PumpStockFactor(bool newPump) => newPump ? 1.0 : 1.2;
    public static double PumpAdaptationFactor(H5058PumpAdaptation adaptation) => adaptation switch
    {
        H5058PumpAdaptation.KnownOptimal => 1.00,
        H5058PumpAdaptation.ElectronicallyAdapted => 1.05,
        H5058PumpAdaptation.UnknownOrNotAdapted => 1.20,
        _ => 1.20,
    };

    public static double AirDistributionLossFactor(H5058AirDistributionKind kind) => kind switch
    {
        H5058AirDistributionKind.InsideConditionedInsulated => 0.0,
        H5058AirDistributionKind.OutsideInsulated => 0.1,
        H5058AirDistributionKind.InsulationUnknown => 0.2,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static (double SensibleEfficiency, double EmissionEfficiency, double DistributionEfficiency) RltEfficiencies(
        H5058RltCoolingMediumKind medium,
        H5058HumidityRequirement humidityRequirement,
        H5058DistributionLocation location)
    {
        var withTolerance = humidityRequirement == H5058HumidityRequirement.WithTolerance;
        var outside = location == H5058DistributionLocation.OutsideBuilding;
        return medium switch
        {
            H5058RltCoolingMediumKind.ChilledWater6_12 => (withTolerance ? 0.94 : 1.00, 0.90, outside ? 0.90 : 0.95),
            H5058RltCoolingMediumKind.ChilledWater14_18 => (1.00, 0.90, outside ? 0.90 : 0.95),
            H5058RltCoolingMediumKind.ChilledWater18_20 => (1.00, 1.00, 1.00),
            H5058RltCoolingMediumKind.DirectExpansion => (withTolerance ? 0.94 : 1.00, 0.90, outside ? 0.90 : 0.95),
            H5058RltCoolingMediumKind.FreeCoolingTower => (1.00, 0.95, outside ? 0.90 : 0.95),
            H5058RltCoolingMediumKind.None => (1.00, 1.00, 1.00),
            _ => throw new ArgumentOutOfRangeException(nameof(medium))
        };
    }

    public static (double SensibleEfficiency, double EmissionEfficiency, double DistributionEfficiency) StaticEfficiencies(H5058StaticCoolingSystemKind kind) => kind switch
    {
        H5058StaticCoolingSystemKind.ChilledWater6_12 => (0.87, 1.00, 0.90),
        H5058StaticCoolingSystemKind.FanCoil8_14 => (0.90, 1.00, 0.90),
        H5058StaticCoolingSystemKind.Induction14_18 => (1.00, 1.00, 1.00),
        H5058StaticCoolingSystemKind.CoolingCeiling16_18 => (1.00, 1.00, 1.00),
        H5058StaticCoolingSystemKind.ActivatedSlab18_20 => (1.00, 0.90, 1.00),
        H5058StaticCoolingSystemKind.DirectExpansion => (0.87, 1.00, 0.90),
        H5058StaticCoolingSystemKind.None => (1.00, 1.00, 1.00),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public const double DefaultRegulationFactor = 1.25;
    public const double DistrictCoolingSupplyFactor = 1.04;
}
