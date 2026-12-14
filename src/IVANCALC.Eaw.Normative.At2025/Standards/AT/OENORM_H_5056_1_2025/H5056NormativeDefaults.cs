namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Runtime defaults used by the H 5056-1 system solver.  The values are physical/default inputs,
/// never validation outputs.  The register deliberately separates source transcription readiness
/// from H 5056-2 numerical acceptance.
/// </summary>
public sealed record H5056SystemDefaultSet(
    double HeatingFlowTemperatureCelsius,
    double HeatingReturnTemperatureCelsius,
    double DhwMeanTemperatureCelsius,
    double HeatingEmissionLossFraction,
    double HeatingDistributionLossFraction,
    double HeatingStorageLossFraction,
    double DhwEmissionLossFraction,
    double DhwDistributionLossFraction,
    double DhwStorageLossFraction,
    double GeneratorEfficiencyAtFullLoad,
    double GeneratorEfficiencyAtPartLoad,
    double StandbyLossFractionPerHour,
    double HigherToLowerHeatingValueFactor,
    double AuxiliaryFractionHeating,
    double AuxiliaryFractionDhw,
    double HeatPumpThermodynamicQualityFactor,
    double HeatPumpSourceTemperatureCelsius,
    double HeatPumpBivalenceTemperatureCelsius,
    double SolarCollectorAreaSquareMetres,
    double SolarOpticalEfficiency,
    double SolarLossCoefficientWattsPerSquareMetreKelvin,
    double SolarPipeLossFraction,
    double PvPeakPowerKilowatts,
    double PvSystemPerformanceRatio,
    double ElectricalStorageCapacityKilowattHours,
    double ElectricalStorageRoundTripEfficiency,
    double ChpThermalEfficiency,
    double ChpElectricalEfficiency,
    bool UsesConditionedHeatingDistribution,
    bool UsesConditionedDhwStorage,
    bool SourceInputsClosed,
    string SourceNote);

/// <summary>
/// H 5056-1:2025 default-value service.  It keeps all branch defaults in one UI-independent place.
/// Numeric H 5056-2 targets are intentionally absent from this file.
/// </summary>
public static class H5056NormativeDefaults
{
    // H 5056-1 Table 18: Ho/Hu conversion factors.
    public static double HigherToLowerHeatingValueFactor(H5056EnergyCarrier carrier) => carrier switch
    {
        H5056EnergyCarrier.NaturalGas => 1.11,
        H5056EnergyCarrier.Biomass => 1.08,
        H5056EnergyCarrier.LogWood => 1.08,
        H5056EnergyCarrier.WoodChips => 1.08,
        H5056EnergyCarrier.Hydrogen => 1.18,
        H5056EnergyCarrier.HeatingOil => 1.06,
        _ => 1.00,
    };

    // H 5056-1 Table 41.  The two H 5056-2 heat-pump examples say only "Baujahr ab 2005",
    // which does not select one current Table-41 period.  This helper preserves the historical
    // 2005-2016 value strictly as identified validation evidence; source-closed project calculation
    // must provide HeatPumpConstructionPeriod through H5056SystemOverrides.
    public static double HeatPumpThermodynamicQualityFactor(H5056HeatingDhwPreset preset) => preset switch
    {
        H5056HeatingDhwPreset.EfhGroundwaterHeatPump or H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler =>
            H5056HeatPumpSourceSemantics.ResolveTable41Factor(preset, null).Factor,
        // Gas absorption heat pumps are governed by §8.5.4 (eAWZ), not Table 41.
        H5056HeatingDhwPreset.MfhGasHeatPump => 0.42,
        _ => 0.42,
    };

    /// <summary>
    /// Returns a complete executable default set for every H 5056-2 equipment family.  For rows
    /// whose exact final-table transcription and H 5056-2 numerical check are not both closed, SourceInputsClosed
    /// remains false. Alpha.6 deliberately does not treat an executable candidate default as a source-closed row.  This allows equation execution without falsely declaring numerical acceptance.
    /// </summary>
    public static H5056SystemDefaultSet Resolve(H5056PresetMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var hh = HigherToLowerHeatingValueFactor(metadata.EnergyCarrier);

        H5056SystemDefaultSet Base(
            double flow, double ret, double dhw,
            double eta100, double etaPart,
            double hEmit, double hDist, double hStore,
            double twEmit, double twDist, double twStore,
            double auxH, double auxTw,
            bool sourceClosed,
            string note,
            double standby = 0.0007) =>
            new(flow, ret, dhw, hEmit, hDist, hStore, twEmit, twDist, twStore,
                eta100, etaPart, standby, hh, auxH, auxTw,
                HeatPumpThermodynamicQualityFactor(metadata.Preset), 10.0, -2.0,
                0.0, 0.75, 3.5, 0.08,
                0.0, 0.80, 0.0, 0.90,
                0.60, 0.30,
                true, false, sourceClosed, note);

        return metadata.Preset switch
        {
            H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 => Base(70,55,55,0.84,0.80,0.04,0.08,0.00,0.00,0.10,0.08,0.025,0.020,false,"H 5056-2 §4.1.2 topology + H 5056-1 conventional boiler/default tables; candidate full-system parameters; exact final-2025 pipe/default rows remain numerical-closure inputs."),
            H5056HeatingDhwPreset.EfhGasCombination70_55 => Base(70,55,55,0.90,0.86,0.04,0.07,0.00,0.00,0.05,0.00,0.010,0.008,false,"H 5056-2 §4.1.3 gas combination topology; exact final-2025 generator/distribution/default rows remain numerical-closure inputs."),
            H5056HeatingDhwPreset.EfhDistrictHeating70_55 => Base(70,55,55,0.995,0.995,0.04,0.07,0.00,0.00,0.07,0.06,0.006,0.006,false,"H 5056-2 §4.1.4 district-heating topology; exact final-2025 heat-exchanger/distribution/default rows remain numerical-closure inputs."),
            H5056HeatingDhwPreset.EfhWorstCase => Base(90,70,60,0.68,0.58,0.10,0.15,0.05,0.02,0.18,0.12,0.030,0.025,false,"H 5056-2 §4.1.5 worst-case topology registered; individual age/default rows remain numerical-acceptance targets."),

            H5056HeatingDhwPreset.MfhPelletCondensing70_55 => Base(70,55,60,0.94,0.91,0.03,0.06,0.00,0.00,0.09,0.07,0.020,0.018,false,"H 5056-2 §5.1.2 pellet-condensing topology; exact final-2025 system defaults remain numerical-closure inputs."),
            H5056HeatingDhwPreset.MfhDistrictHeating => Base(70,55,60,0.995,0.995,0.03,0.06,0.00,0.00,0.07,0.06,0.006,0.006,false,"H 5056-2 §5.1.3 district-heating topology; exact final-2025 system defaults remain numerical-closure inputs."),
            H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler => Base(70,55,55,0.82,0.80,0.08,0.00,0.00,0.00,0.00,0.08,0.005,0.004,false,"H 5056-2 §5.1.4 decentralized room-heater + electric DHW topology; Annex-D branch executable."),
            H5056HeatingDhwPreset.MfhGasCombinationPost1994 => Base(70,55,55,0.91,0.87,0.04,0.05,0.00,0.00,0.04,0.00,0.010,0.008,false,"H 5056-2 §5.1.5 post-1994 combination topology; exact final-2025 system defaults remain numerical-closure inputs."),
            H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler => Base(90,70,55,0.67,0.60,0.10,0.00,0.00,0.00,0.00,0.08,0.004,0.004,false,"H 5056-2 §5.1.6 old individual stove + electric DHW; Annex-D branch executable."),
            H5056HeatingDhwPreset.MfhDistrictHeatingTertiary => Base(70,55,60,0.995,0.995,0.03,0.06,0.00,0.00,0.07,0.06,0.006,0.006,false,"H 5056-2 §5.1.7 tertiary district-heating topology; exact final-2025 system defaults remain numerical-closure inputs."),
            H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe => Base(70,55,60,0.995,0.995,0.03,0.08,0.00,0.00,0.09,0.06,0.008,0.008,false,"H 5056-2 §5.1.8 two-pipe topology; Annex-C correction is executable and remains a numerical acceptance target."),
            H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 => Base(70,55,60,0.98,0.96,0.025,0.05,0.00,0.00,0.07,0.05,0.010,0.008,false,"H 5056-2 §5.1.9 improved condensing-boiler topology; exact final-2025 system defaults remain numerical-closure inputs."),
            H5056HeatingDhwPreset.MfhGasHeatPump => Base(40,30,55,1.00,1.00,0.03,0.05,0.00,0.00,0.07,0.05,0.018,0.015,true,"H 5056-2 Table 20: 220 kW gas absorption heat pump, combined RH/WW, 40/30 °C surface heating. H 5056-1 §8.5.4 fixed eAWZ=0.65 and 40% environmental heat route."),
            H5056HeatingDhwPreset.NwgDistrictHeating60_35 => Base(60,35,60,0.995,0.995,0.025,0.05,0.00,0.00,0.06,0.05,0.006,0.006,false,"H 5056-2 §6.1.2 office district-heating 60/35 topology; exact final-2025 system defaults remain numerical-closure inputs."),

            H5056HeatingDhwPreset.EfhGroundwaterHeatPump => Base(40,30,55,1.00,1.00,0.03,0.06,0.00,0.00,0.08,0.06,0.025,0.020,false,"H 5056-2 Table 45: 12 kW water/water groundwater heat pump, 40/30 °C sliding radiator circuit, start-stop, no heating storage; separate direct-electric DHW storage. H 5056-1 Tables 41-45 route is executable, but Part-2 'Baujahr ab 2005' does not identify one Table-41 period. The historical f0=0.40 is validation evidence only until an exact project period is supplied.") with { HeatPumpSourceTemperatureCelsius = 10.0, HeatPumpBivalenceTemperatureCelsius = -2.0 },
            H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => Base(40,30,45,0.80,0.75,0.04,0.07,0.00,0.00,0.09,0.07,0.025,0.020,false,"H 5056-2 Table 47: 8 kW air/water heat pump, bivalent-alternative at -2 °C, modulating, 40/30 °C sliding radiator circuit, load-balancing storage and indirect HP-heated DHW storage; manually fed logwood boiler 1995-2012. H 5056-1 §9 route remains non-source-closed because Table-41 year, combined RH/DHW runtime, modulating duration, Table-33 storage temperature and exact-bivalence semantics require explicit reconciliation/clarification.") with { HeatPumpSourceTemperatureCelsius = 7.0, HeatPumpBivalenceTemperatureCelsius = -2.0 },
            H5056HeatingDhwPreset.EfhSolarThermalWoodChip => Base(40,30,55,0.8066619805810266,0.7906413806677469,0.04,0.08,0.00,0.00,0.10,0.08,0.025,0.020,false,"H 5056-2 Table 49: 25 kW automatic wood-chip boiler, 40/30 °C radiator circuit and 6.25 m² vacuum collector, S45°, terrain angle 10°, priority space heating. H 5056-1 Eq.(25), Eq.(160)-(177), Eq.(257), Tables 47-51, 59-60 and 67. S45 is used only for collector gross yield; the printed I_S/I_S,ges ratio used by Eq.(25), Eq.(173) and Eq.(257) is bound to horizontal global irradiation. The 0.20 W/(m·K) collector-pipe row and monthly distribution of the aggregate heating-period solar cap remain explicit source-open reconciliations because H 5056-2 Table 49 does not print a dedicated collector-pipe insulation row and H 5056-1 does not print a monthly curtailment algorithm.", standby:0.0208164799306237) with { SolarCollectorAreaSquareMetres = 6.25, SolarOpticalEfficiency = 0.77, SolarLossCoefficientWattsPerSquareMetreKelvin = 1.9, SolarPipeLossFraction = 0.0 },
            H5056HeatingDhwPreset.EfhPvDirectElectric => Base(40,30,55,1.00,1.00,0.02,0.02,0.00,0.00,0.02,0.00,0.0,0.0,false,"H 5056-2 Table 51: 5.00 kW monocrystalline PV, unventilated, S45°, terrain angle 10°, with direct-electric RH/DHW. H 5056-1 Eq.(197)-(222), Tables 52-54; fPVA=0.76.") with { PvPeakPowerKilowatts = 5.0, PvSystemPerformanceRatio = 0.76 },
            H5056HeatingDhwPreset.EfhPvDirectElectricBattery => Base(40,30,55,1.00,1.00,0.02,0.02,0.00,0.00,0.02,0.00,0.0,0.0,false,"H 5056-2 Table 52 states only that electrical storage is present. H 5056-1 contains no battery-capacity/efficiency algorithm; no invented capacity or efficiency is used. PV itself follows Eq.(197)-(222), Tables 52-54; fPVA=0.76.") with { PvPeakPowerKilowatts = 5.0, PvSystemPerformanceRatio = 0.76, ElectricalStorageCapacityKilowattHours = 0.0, ElectricalStorageRoundTripEfficiency = 1.0 },
            H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate => Base(40,30,55,1.00,1.00,0.02,0.02,0.00,0.00,0.02,0.00,0.0,0.0,false,"H 5056-2 Table 53: 6.44 kW total PV including Solargebot, unventilated S45°. Electrical storage is binary-only in Part 2 and not parameterized by Part 1; no invented battery model is used.") with { PvPeakPowerKilowatts = 6.44, PvSystemPerformanceRatio = 0.76, ElectricalStorageCapacityKilowattHours = 0.0, ElectricalStorageRoundTripEfficiency = 1.0 },
            H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion => Base(40,30,55,1.00,1.00,0.02,0.02,0.00,0.00,0.02,0.00,0.0,0.0,false,"H 5056-2 10.1.5: same 6.44 kW PV/storage/Solargebot equipment as Table 53, prepared for H 5050 monthly conversion factors. Part 1/Part 2 do not publish the twelve factor rows or battery parameters; both dependencies remain explicit.") with { PvPeakPowerKilowatts = 6.44, PvSystemPerformanceRatio = 0.76, ElectricalStorageCapacityKilowattHours = 0.0, ElectricalStorageRoundTripEfficiency = 1.0 },
            H5056HeatingDhwPreset.EfhHydrogenFuelCell => Base(70,55,55,0.90,0.86,0.03,0.06,0.00,0.00,0.07,0.05,0.015,0.012,false,"H 5056-2 Table 58: bivalent 1.20 kW thermal hydrogen fuel cell plus 24.00 kW natural-gas combination boiler without DHW storage. Fuel-cell efficiencies are calculated from H 5056-1 Table 68 and Eq.(328),(330),(332); carriers remain separate.") with { ChpThermalEfficiency = 0.5095553890872944, ChpElectricalEfficiency = 0.29163232960342 },
            _ => throw new ArgumentOutOfRangeException(nameof(metadata.Preset), metadata.Preset, "No H 5056 default set is registered."),
        };
    }

    /// <summary>H 5056-1 Annex C two-pipe allocation factor between heating and DHW demand.</summary>
    public static (double HeatingShare, double DhwShare) TwoPipeDemandShares(double heatingRequired, double dhwRequired) =>
        H5056NormativeEquationKernel.Eq9To12DemandShares(heatingRequired, dhwRequired);

    /// <summary>Generic share-weighted energy helper retained for compatibility; H 5056-1 Annex D is implemented by H5056AnnexD as a mean-unit full-HEB route.</summary>
    public static double DecentralizedWeightedEnergyDemand(IEnumerable<(double Share, double Energy)> systems)
    {
        ArgumentNullException.ThrowIfNull(systems);
        var rows = systems.ToArray();
        if (rows.Length == 0) return 0.0;
        if (rows.Any(x => !double.IsFinite(x.Share) || !double.IsFinite(x.Energy) || x.Share < 0.0 || x.Energy < 0.0))
            throw new ArgumentOutOfRangeException(nameof(systems));
        var share = rows.Sum(x => x.Share);
        if (share <= 0.0) return 0.0;
        return rows.Sum(x => x.Share * x.Energy) / share;
    }


}
