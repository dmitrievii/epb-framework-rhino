using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// OIB-Richtlinie 6 September 2025, OIB-330.6-138/25, pp. 15-19,
/// sections 8.1, 8.2.1-8.2.12 and 8.3, transcribed from the primary PDF.
/// OIB source verification is NOT H5056 numerical acceptance. This reference
/// catalog must never replace the installed generator or silently feed Calculate.
/// </summary>
public static class OibReferenceEquipmentCatalog
{
    public const string VerifiedSection81 = "OIB RL 6:2025 §8.1, OIB-330.6-138/25";
    public const string VerifiedSection82 = "OIB RL 6:2025 §8.2 and §8.3, OIB-330.6-138/25, pp. 15–19";
    [Obsolete("Use VerifiedSection82; 2025 PDF is now verified.")]
    public const string ProvisionalSection82 = VerifiedSection82;

    public enum SourceStatus
    {
        Oib2023Corroborated2025Pending,
        NotTranscribed,
        Oib2025Verified,
    }

    public enum HeatStorageKind { None, LoadBalancing, ManuallyFedSolidFuel, Unresolved }
    public enum DhwStorageKind { IndirectAfter1994, HeatPumpIndirectAfter1994, None, Unresolved }
    public enum GenerationTechnology
    {
        ManuallyFedCoalBoiler, ModulatingOilCondensing, ModulatingGasCondensing,
        ModulatingPelletBoiler, DistrictHeatExchanger, AirWaterHeatPump,
        BrineWaterFlatCollector, BrineWaterBorehole, GroundwaterHeatPump,
        DirectEvaporatorHeatPump, GasHeatPump, Cogeneration, ElectricReferenceHeatPump
    }

    public sealed record GeneratorReference(
        GenerationTechnology Technology,
        string Operation,
        string Placement,
        string InstallationAge,
        bool BuildingCentral,
        string EquipmentNote)
    {
        // §§8.2.7-8.2.10: the named physical family is NOT the OIB reference
        // generator; the printed reference is an air/water heat pump.
        public GenerationTechnology DeclaredPhysicalFamily { get; init; } = Technology;
        public double? ThermodynamicReferenceQualityFactor { get; init; }
        /// <summary>Six coefficients A,B,C,D,E,F in printed OIB §8 table order.</summary>
        public IReadOnlyList<double>? BoilerFactorsAtoF { get; init; }
    }

    public sealed record DhwReference(
        DhwStorageKind Storage,
        bool CombinedWithHeating,
        string StorageLocation,
        string Connections,
        string Distribution,
        string Circulation,
        string Supply)
    {
        /// <summary>§8.3 prescribes circulation by category; §8.2 does not.
        /// In §8.2 inherit planned installation per opening rule in section 8.</summary>
        public string ResolveReferenceCirculation(int buildingCategory, string? planned)
        {
            if (buildingCategory is < 1 or > 12)
                throw new ArgumentOutOfRangeException(nameof(buildingCategory));
            if (Circulation == "OIB_8_3_BY_BUILDING_CATEGORY")
                return buildingCategory == 1 ? "WITHOUT_CIRCULATION" : "WITH_CIRCULATION";
            return string.IsNullOrWhiteSpace(planned) ? "UNRESOLVED_PLANNED_CIRCULATION" : planned;
        }
    }

    public sealed record HeatingStorageReference(
        HeatStorageKind Kind,
        string Age,
        string Location,
        string Connections,
        string Sizing);

    public sealed record CompleteReference(
        string OibSection,
        string Family,
        GeneratorReference Generator,
        HeatingStorageReference HeatingStorage,
        DhwReference Dhw,
        SourceStatus SourceVerification,
        bool H5056GenerationNumericallyAccepted,
        bool H5056StorageNumericallyAccepted,
        bool H5056DhwNumericallyAccepted,
        string Provenance)
    {
        public bool NormativelyClosed => SourceVerification == SourceStatus.Oib2025Verified
            && H5056GenerationNumericallyAccepted
            && H5056StorageNumericallyAccepted && H5056DhwNumericallyAccepted;

        /// <summary>
        /// A reference-equipment projection is NOT a production calculation input until both
        /// the exact 2025 section and all H5056 numerical oracles are established.
        /// </summary>
        public void RequireNormativeClosure()
        {
            if (!NormativelyClosed)
                throw new InvalidOperationException(
                    $"EAW-OIB-2025-82-BLOCKED: Reference equipment {OibSection} ({Family}) lacks " +
                    "OIB2025 §8 source verification and/or H5056 generation/storage/DHW numerical acceptance.");
        }

        public H5056HeatingStorageAuthoringDefinition? ProjectHeatingStorageCandidate()
        {
            if (HeatingStorage.Kind is HeatStorageKind.None or HeatStorageKind.Unresolved) return null;
            var route = HeatingStorage.Kind == HeatStorageKind.ManuallyFedSolidFuel
                ? H5056HeatingStorageSizingRoute.ManuallyFedSolidFuelHeating
                : H5056HeatingStorageSizingRoute.OtherHeatingSystem;
            var temp = HeatingStorage.Kind == HeatStorageKind.ManuallyFedSolidFuel
                ? H5056HeatingStorageTemperatureRoute.ManuallyFedHeatingBoiler
                : H5056HeatingStorageTemperatureRoute.HeatingBoiler;
            return new H5056HeatingStorageAuthoringDefinition(
                Location: HeatingStorage.Location == "CONDITIONED" ? H5056PipeLocation.Conditioned
                    : HeatingStorage.Location == "UNCONDITIONED" ? H5056PipeLocation.Unconditioned : null,
                ConnectionsInsulated: true,
                AgeClass: H5056HeatingStorageAgeClass.From1994,
                SizingRoute: route,
                TemperatureRoute: temp,
                SourceId: $"CANDIDATE ONLY; {Provenance}");
        }

        /// <summary>
        /// H5056-1 formula-based reference preview at explicitly supplied BF and nominal kW.
        /// The result is not a certification, not the installed system, and not a Calculate input.
        /// </summary>
        public H5056ReferenceStoragePreview PreviewStorage(double referenceFloorAreaPerSystemSquareMetres,
            double nominalHeatingPowerKilowatts)
        {
            if (!double.IsFinite(referenceFloorAreaPerSystemSquareMetres) || referenceFloorAreaPerSystemSquareMetres <= 0)
                throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaPerSystemSquareMetres));
            if (!double.IsFinite(nominalHeatingPowerKilowatts) || nominalHeatingPowerKilowatts <= 0)
                throw new ArgumentOutOfRangeException(nameof(nominalHeatingPowerKilowatts));

            double? heatingVolume = null;
            double? heatingDailyLoss = null;
            var heating = ProjectHeatingStorageCandidate();
            if (heating is { SizingRoute: { } sizing })
            {
                heatingVolume = H5056HeatingStorageCatalog.DefaultVolumeLitres(sizing, nominalHeatingPowerKilowatts);
                heatingDailyLoss = H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(
                    H5056HeatingStorageAgeClass.From1994, heatingVolume.Value);
            }

            double? dhwVolume = null;
            double? dhwDailyLoss = null;
            // HP volume follows Table 13. The standby loss applicability still requires
            // reference qualification; do not certify a generic indirect-storage loss.
            if (Dhw.Storage == DhwStorageKind.HeatPumpIndirectAfter1994)
                dhwVolume = H5056DhwLossCatalog.StorageVolumeLitres(H5056DhwStorageType.IndirectHeatPumpPost1994, referenceFloorAreaPerSystemSquareMetres);
            if (Dhw.Storage == DhwStorageKind.IndirectAfter1994)
            {
                dhwVolume = H5056DhwLossCatalog.StorageVolumeLitres(
                    H5056DhwStorageType.IndirectPost1994, referenceFloorAreaPerSystemSquareMetres);
                dhwDailyLoss = H5056DhwLossCatalog.StorageDailyStandbyLossKilowattHours(
                    H5056DhwStorageType.IndirectPost1994, dhwVolume.Value,
                    referenceFloorAreaPerSystemSquareMetres);
            }
            return new H5056ReferenceStoragePreview(heatingVolume, heatingDailyLoss, dhwVolume,
                dhwDailyLoss, NormativelyClosed, VerifiedSection82 + "; OIB source verified; H5056-2 numeric acceptance pending");
        }
    }

    public sealed record H5056ReferenceStoragePreview(
        double? HeatingStorageVolumeLitres,
        double? HeatingStorageDailyTestLossKilowattHours,
        double? DhwStorageVolumeLitres,
        double? DhwStorageDailyStandbyLossKilowattHours,
        bool NumericallyCertified,
        string Source);

    private static readonly IReadOnlyDictionary<string, CompleteReference> Rows = Build();

    public static IReadOnlyList<CompleteReference> All => Rows.Values.OrderBy(x => x.OibSection, StringComparer.Ordinal).ToArray();

    public static CompleteReference ResolveSection(string section) =>
        Rows.TryGetValue(section, out var row) ? row
            : throw new ArgumentOutOfRangeException(nameof(section), $"No OIB reference row '{section}'.");

    public static CompleteReference ResolveProjectPreset(string presetId)
    {
        var id = SystemPresetCatalog.Normalize(presetId);
        var section = id switch
        {
            "DISTRICT_HEATING" => "8.2.5",
            "AIR_WATER_HEAT_PUMP" => "8.2.6",
            "GROUNDWATER_HEAT_PUMP" => "8.2.9",
            "GAS_HEAT_PUMP" => "8.2.11",
            "GAS_CONDENSING_BOILER" or "GAS_STANDARD_BOILER" or "GAS_LOW_TEMPERATURE_BOILER" or "GAS_COMBINATION_BOILER" => "8.2.3",
            "OIL_CONDENSING_BOILER" or "OIL_STANDARD_BOILER" or "OIL_LOW_TEMPERATURE_BOILER" => "8.2.2",
            "LOG_WOOD_BOILER" or "PELLET_BOILER" or "PELLET_CONDENSING_BOILER" or "WOOD_CHIP_BOILER" => "8.2.4",
            "DIRECT_ELECTRIC" => "8.3",
            _ => throw new ArgumentOutOfRangeException(nameof(presetId), $"Unknown project generator '{presetId}'."),
        };
        return ResolveSection(section);
    }

    private static IReadOnlyDictionary<string, CompleteReference> Build()
    {
        var rows = new Dictionary<string, CompleteReference>(StringComparer.Ordinal);
        void Add(string clause, string family, GenerationTechnology generator, string operation,
            string placement, string generatorAge, HeatStorageKind heatStorage, string heatStorageLocation,
            DhwStorageKind dhwStorage, string generationNote, bool combinedDhw = true,
            GenerationTechnology? oibGenerator = null)
        {
            rows.Add(clause, new CompleteReference(
                clause, family,
                new GeneratorReference(oibGenerator ?? generator, operation, placement, generatorAge, true, generationNote)
                {
                    DeclaredPhysicalFamily = generator,
                    ThermodynamicReferenceQualityFactor = (oibGenerator ?? generator) is GenerationTechnology.AirWaterHeatPump or GenerationTechnology.ElectricReferenceHeatPump ? 0.36d : null,
                    BoilerFactorsAtoF = clause switch
                    {
                        "8.2.1" => new[] {71.30d, 7.70d, 69.30d, 7.70d, 3.80d, 0.80d},
                        "8.2.2" => new[] {95.40d, 1.00d, 101.20d, 1.00d, 1.20d, 0.50d},
                        "8.2.3" => new[] {100.00d, 1.00d, 106.70d, 1.00d, 1.20d, 0.50d},
                        "8.2.4" => new[] {87.20d, 1.00d, 85.70d, 1.00d, 1.80d, 0.50d},
                        _ => null,
                    }
                },
                new HeatingStorageReference(heatStorage,
                    heatStorage == HeatStorageKind.None ? "NOT_APPLICABLE" : "FROM_1994",
                    heatStorage == HeatStorageKind.None ? "NOT_APPLICABLE" : heatStorageLocation,
                    heatStorage == HeatStorageKind.None ? "NOT_APPLICABLE" : "INSULATED",
                    heatStorage == HeatStorageKind.ManuallyFedSolidFuel ? "H5056-1: 200+35·P_n litres" :
                    heatStorage == HeatStorageKind.LoadBalancing ? "H5056-1: 25·P_n litres" : "NONE"),
                new DhwReference(dhwStorage, combinedDhw,
                    dhwStorage == DhwStorageKind.None ? "NOT_APPLICABLE" : "UNCONDITIONED",
                    dhwStorage == DhwStorageKind.None ? "NOT_APPLICABLE" : "INSULATED",
                    "OIB 8.1 DHW network; resolve by H5056-1 and building category",
                    clause == "8.3" ? "OIB_8_3_BY_BUILDING_CATEGORY" : "INHERIT_PLANNED_EQUIPMENT",
                    combinedDhw ? "SHARED_HEATING_GENERATOR" : "SEPARATE_OR_COMPARISON"),
                SourceStatus.Oib2025Verified,
                false, false, false,
                $"{VerifiedSection82}; {clause}; generator: {generationNote}; OIB only, NOT H5056-2 numerical acceptance"));
        }

        Add("8.2.1", "FOSSIL_SOLID_HAND_FED", GenerationTechnology.ManuallyFedCoalBoiler,
            "HAND_FED_SLIDING", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.ManuallyFedSolidFuel, "UNCONDITIONED", DhwStorageKind.IndirectAfter1994,
            "Hand-fed solid-fuel coal reference; NOT identical to project log-wood boiler");
        Add("8.2.2", "FOSSIL_LIQUID", GenerationTechnology.ModulatingOilCondensing,
            "MODULATING_SLIDING", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.IndirectAfter1994,
            "Modulating light-oil condensing boiler reference");
        Add("8.2.3", "FOSSIL_GAS", GenerationTechnology.ModulatingGasCondensing,
            "MODULATING_SLIDING_FORCED_DRAFT", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.IndirectAfter1994,
            "Modulating condensing gas boiler; not a forced replacement for standard boilers");
        Add("8.2.4", "BIOMASS", GenerationTechnology.ModulatingPelletBoiler,
            "MODULATING_AUTOMATIC_FORCED_DRAFT", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.LoadBalancing, "INHERIT_PLANNED_LOCATION", DhwStorageKind.IndirectAfter1994,
            "Reference pellet boiler, automatic feed and load-balancing buffer");
        Add("8.2.5", "DISTRICT", GenerationTechnology.DistrictHeatExchanger,
            "AUTOMATIC_SLIDING", "UNCONDITIONED", "NOT_APPLICABLE",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.IndirectAfter1994,
            "Insulated automatically controlled district heat exchanger");
        Add("8.2.6", "HEAT_PUMP_AIR_WATER", GenerationTechnology.AirWaterHeatPump,
            "NON_MODULATING_SLIDING", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Air-to-water heat pump reference; H5056 source and bivalence requirements remain independent");
        Add("8.2.7", "HEAT_PUMP_BRINE_FLAT", GenerationTechnology.BrineWaterFlatCollector,
            "NON_MODULATING_SLIDING_REFERENCE_AIR_WATER", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Named family: brine/water flat collector. OIB §8.2.7 REFERENCE GENERATOR is AIR/WATER heat pump (not the installed generator)", oibGenerator: GenerationTechnology.AirWaterHeatPump);
        Add("8.2.8", "HEAT_PUMP_BRINE_BOREHOLE", GenerationTechnology.BrineWaterBorehole,
            "NON_MODULATING_SLIDING_REFERENCE_AIR_WATER", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Named family: brine/water borehole. OIB §8.2.8 REFERENCE GENERATOR is AIR/WATER heat pump (not the installed generator)", oibGenerator: GenerationTechnology.AirWaterHeatPump);
        Add("8.2.9", "HEAT_PUMP_GROUNDWATER", GenerationTechnology.GroundwaterHeatPump,
            "NON_MODULATING_SLIDING_REFERENCE_AIR_WATER", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Named family: groundwater heat pump. OIB §8.2.9 REFERENCE GENERATOR is AIR/WATER heat pump; installed generator unchanged", oibGenerator: GenerationTechnology.AirWaterHeatPump);
        Add("8.2.10", "HEAT_PUMP_DIRECT_EVAPORATOR", GenerationTechnology.DirectEvaporatorHeatPump,
            "NON_MODULATING_SLIDING", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Named family: direct-evaporator. OIB §8.2.10 REFERENCE GENERATOR is AIR/WATER heat pump; installed generator unchanged", oibGenerator: GenerationTechnology.AirWaterHeatPump);
        Add("8.2.11", "HEAT_PUMP_GAS", GenerationTechnology.GasHeatPump,
            "SLIDING_TECHNOLOGY_SPECIFIC", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "Gas motor / gas absorption / adsorption-zeolite heat pump; building central, unconditioned; OIB 2025 p.18");
        Add("8.2.12", "CHP", GenerationTechnology.Cogeneration,
            "MODULATING_SLIDING", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.IndirectAfter1994,
            "CHP Otto/Diesel engine, fuel cell or Stirling; building central, unconditioned; OIB 2025 p.18");
        Add("8.3", "ELECTRIC_REFERENCE_COMPARISON", GenerationTechnology.ElectricReferenceHeatPump,
            "NON_MODULATING_SLIDING_REFERENCE_ONLY", "UNCONDITIONED", "INHERIT_PROJECT_INSTALLATION_YEAR",
            HeatStorageKind.None, "NOT_APPLICABLE", DhwStorageKind.HeatPumpIndirectAfter1994,
            "§8.3: central combined air/water reference heat pump f0=0.36 for eAWZ,Ref,RH/TW; ACTUAL direct-electric unit preserved",
            combinedDhw: true);
        return rows;
    }
}
