using System.Collections;
using System.Reflection;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 4.6 Level-2 system-preset and universal unpack workflow. Preset mode is intentionally
/// closed to user engineering overrides: all editable engineering data belongs to the detailed
/// Phase 4.3 authoring components.
/// </summary>
public static class ResultPresentationComponentRuntime
{
    private const double PresetN50PerHour = 1.0;
    private const double H5058ValidationNominalCapacityKilowatts = 200.0;
    private static readonly At2025ClimateDataRepository Repository = new();
    private static readonly At2025UsageProfileService UsageProfiles = new(Repository);
    private static readonly IReadOnlySet<string> Implemented = new HashSet<string>(StringComparer.Ordinal)
    {
        "eaw.system.presets",
        "eaw.utility.unpack",
    };

    public static IReadOnlySet<string> ImplementedContractIds => Implemented;

    public static bool TrySolve(string contractId, IGH_DataAccess da)
    {
        if (!Implemented.Contains(contractId)) return false;
        try
        {
            switch (contractId)
            {
                case "eaw.system.presets": SolveSystemPresets(da); break;
                case "eaw.utility.unpack": SolveUnpack(da); break;
                default: return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            var contract = EawContractRuntime.Component(contractId);
            var diagnostics = EawDiagnosticsFactory.Build(contract.Name,
                new[] { EawDiagnosticsFactory.Error("EAW-GH-P46-500", ex.Message, path: ex.GetType().Name) });
            var diagnosticIndex = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
            if (diagnosticIndex >= 0) da.SetData(diagnosticIndex, new EawDiagnosticsGoo(diagnostics));
            return true;
        }
    }

    private static void SolveSystemPresets(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = EawDataAccess.ContractList<EawZone>(da, 0)
            .Where(x => !x.IsPlaceholder && x.CoreZone is not null).ToArray();
        if (zones.Length == 0) throw new ArgumentException("At least one valid EAW Zone is required.");
        foreach (var duplicate in zones.GroupBy(x => x.CoreZone!.Id).Where(x => x.Count() > 1))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-PRESET-001", $"Zone '{duplicate.Key.Value}' is connected more than once."));

        var heatingIdRaw = EawDataAccess.Text(da, 1, "NONE");
        var coolingIdRaw = EawDataAccess.Text(da, 2, "NONE");
        var ventilationIdRaw = EawDataAccess.Text(da, 3, "NATURAL");
        var photovoltaic = EawDataAccess.ContractList<EawPhotovoltaicSystem>(da, 4)
            .Where(x => !x.IsPlaceholder && x.Data is not null).ToArray();
        var bridgePolicyToken = EawDataAccess.Text(da, 5, "AUTOMATIC").Trim().Replace("_", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        var requestedBridgePolicy = bridgePolicyToken switch
        {
            "AUTOMATIC" or "AUTO" => EawThermalBridgePolicy.Automatic,
            "NORMATIVESIMPLIFIED" or "SIMPLIFIED" => EawThermalBridgePolicy.NormativeSimplified,
            "DETAILED" => EawThermalBridgePolicy.Detailed,
            _ => throw new ArgumentException("Thermal Bridge Policy must be AUTOMATIC, NORMATIVE SIMPLIFIED or DETAILED."),
        };
        if (photovoltaic.Length > 1)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-PRESET-PV-001", "Multiple PV definitions are connected; their independent gross generation will be summed."));
        var heatingId = Normalize(heatingIdRaw);
        var coolingId = Normalize(coolingIdRaw);
        var ventilationId = Normalize(ventilationIdRaw);

        var heating = BuildHeating(zones, heatingIdRaw, heatingId, diagnostics);
        var cooling = BuildCooling(zones, coolingIdRaw, coolingId, diagnostics);
        var (ventilation, rlt) = BuildVentilation(zones, ventilationIdRaw, ventilationId, diagnostics);
        var lighting = zones.Select(BuildLedLighting).ToArray();
        var pvPeakPower = photovoltaic.Sum(x => x.Data?.TotalPeakPowerKilowatts ?? 0.0);
        // Phase 6.11 HF1: do not auto-declare a battery in the quick workflow.
        // AT2025/H5056 does not provide a source-closed temporal dispatch algorithm and the
        // current monthly result resolution is insufficient for SOC/charge/discharge. Battery
        // chart fields remain part of the result contract and stay zero unless a future
        // source-closed dispatch layer materializes them.
        EawBatterySystem? defaultBattery = null;
        if (pvPeakPower > 1e-12)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-BAT-100",
                $"PV peak power is {pvPeakPower:0.###} kWp. Automatic battery capacity is intentionally zero/not declared because no source-closed sub-monthly storage dispatch is available; prepared battery chart fields remain zero."));

        var manifest = new EawSystemPresetManifest(
            "SystemPresets",
            heating.Count == 0 ? (heatingId is "none" or "off" ? "NONE" : $"BLOCKED:{heatingIdRaw.Trim()}") : heatingIdRaw.Trim(),
            cooling.Count == 0 ? "NONE" : string.Join("+", cooling.Select(x=>x.Data?.CoreDefinition.SystemKind.ToString()).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct()),
            rlt.Count == 0 ? (ventilationId == "natural" ? "NATURAL" : ventilationIdRaw) : string.Join("+", rlt.Select(x=>x.Data?.PresetId).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct()),
            "H5059 FastTrack / RasterPrismatic / LedUnspecified / ManualOnOff / NonDimmable",
            requestedBridgePolicy == EawThermalBridgePolicy.Detailed ? ThermalBridgeCalculationMethod.ExplicitValues : ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            false,
            new[]
            {
                "Engineering overrides are prohibited in System Presets; use detailed authoring components to change physical parameters.",
                $"Air-tightness preset assumption: n50={PresetN50PerHour:0.###} 1/h (authoring default, reported explicitly).",
                "Single-zone NWG automatic RLT airflow uses the reference volume and RLT usage-profile rate; residential and multi-zone presets retain the existing hygienic airflow rule. Explicit design airflow takes precedence. MECHANICAL_AIR_RENEWAL includes source-backed heat recovery; use MECHANICAL_AIR_RENEWAL_NO_HR for the explicit no-recovery comparison.",
                "Lighting is fixed to H 5059 FastTrack with LED (LedUnspecified), manual on/off and non-dimmable controls.",
                requestedBridgePolicy == EawThermalBridgePolicy.Automatic ? "Thermal bridges: AUTOMATIC resolves to detailed explicit psi/chi when evidence is connected to Building; otherwise normative simplified B 8110-6-1." : $"Thermal bridges: requested policy={requestedBridgePolicy}.",
                "Automatic electrical battery is not declared in the quick workflow. Battery capacity/dispatch remain zero until a source-closed sub-monthly storage algorithm is implemented; chart fields are retained for future use.",
                cooling.Count == 0 ? "No H 5058 final-energy cooling system is materialized." : "Ordinary H 5058 cooling presets use AUTO nominal capacity from informative H 5058-1 Annex A at calculation time. The fixed 200 kW capacity is retained only by explicitly named H5058_VALIDATION_VARIANT_1..4 presets.",
            },
            "Phase 4.6 Level-2 comparison workflow; defaults and reconciliation/source state are emitted into report/evidence metadata.");

        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-100", $"Heating/DHW preset: {manifest.HeatingPresetId}."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-101", $"Cooling preset: {manifest.CoolingPresetId}."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-102", $"Ventilation/RLT preset: {manifest.VentilationPresetId}."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-103", "Lighting default: LED; user override disabled."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-104", $"Thermal bridge policy requested: {requestedBridgePolicy}; final resolution occurs in Model where explicit ψ/χ evidence is visible."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-105", photovoltaic.Length == 0
            ? "No independent PV system is connected."
            : $"Independent PV systems connected: {photovoltaic.Length}. PV remains independent from the H 5056 heating-generator preset."));

        var output = new EawBuildingSystems(
            $"System Presets: H={manifest.HeatingPresetId}; C={manifest.CoolingPresetId}; V={manifest.VentilationPresetId}; Lighting=LED; TB={requestedBridgePolicy}",
            EawFingerprint.Of(new { zones = zones.Select(x => x.CoreZone!.Id.Value), heating, cooling, ventilation, rlt, lighting, photovoltaic = photovoltaic.Select(x => x.ValueFingerprint), manifest }),
            diagnostics.Any(IsError))
        {
            Heating = heating,
            Ventilation = ventilation,
            Rlt = rlt,
            Cooling = cooling,
            Lighting = lighting,
            Photovoltaic = photovoltaic,
            Battery = defaultBattery is null ? Array.Empty<EawBatterySystem>() : new[] { defaultBattery },
            PresetManifest = manifest,
            PreferredThermalBridgeMethod = requestedBridgePolicy == EawThermalBridgePolicy.Detailed ? ThermalBridgeCalculationMethod.ExplicitValues : ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            RequestedThermalBridgePolicy = requestedBridgePolicy,
        };

        da.SetData(0, new EawBuildingSystemsGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW System Presets", diagnostics)));
    }

    internal static IReadOnlyList<EawHeatingSystem> BuildHeating(IReadOnlyList<EawZone> zones, string raw, string normalized, List<EawDiagnosticEntry> diagnostics)
    {
        if (normalized is "none" or "off") return Array.Empty<EawHeatingSystem>();
        var partitions = zones.GroupBy(x => x.CoreZone!.ResolveUsageProfile(UsageProfiles).Group).ToArray();
        if(partitions.Length>1) diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-010", "Mixed residential/non-residential heating is resolved as independent zone/service partitions; no global family rejection is applied."));
        var result=new List<EawHeatingSystem>();
        foreach(var partition in partitions)
        {
            var built=BuildHeatingSingleGroup(partition.ToArray(),raw,normalized,diagnostics);
            if(built is not null) result.Add(built);
        }
        return result;
    }

    private static EawHeatingSystem? BuildHeatingSingleGroup(IReadOnlyList<EawZone> zones, string raw, string normalized, List<EawDiagnosticEntry> diagnostics)
    {
        var group = zones[0].CoreZone!.ResolveUsageProfile(UsageProfiles).Group;
        var isMultiFamily = group == UsageProfileGroup.Residential && zones.All(x =>
            !string.Equals(x.CoreZone!.UsageProfileId.Value, "WG_1_2", StringComparison.OrdinalIgnoreCase));

        // H5056-2 fixture IDs are retained only as a source-backed service topology
        // (emission/distribution/DHW).  Generic production-generator choices below no longer
        // inherit the residential/non-residential identity of that fixture.
        var servicePreset = group == UsageProfileGroup.NonResidential
            ? H5056HeatingDhwPreset.NwgDistrictHeating60_35
            : isMultiFamily ? H5056HeatingDhwPreset.MfhDistrictHeating : H5056HeatingDhwPreset.EfhDistrictHeating70_55;

        bool independent = normalized is not "districtheating";
        H5056GeneratorClassification? classification = normalized switch
        {
            "districtheating" => null,
            "directelectric" or "directelectricheating" or "electricheating" => Generic(H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity, raw),
            "airwaterheatpump" or "airsourceheatpump" => GenericHp(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater, raw),
            "groundwaterheatpump" or "waterwaterheatpump" => GenericHp(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater, raw),
            "gasheatpump" => Generic(H5056GeneratorKind.GasHeatPump, H5056EnergyCarrier.NaturalGas, raw),

            "gasboiler" or "gascondensingboiler" => GenericBoiler(H5056EnergyCarrier.NaturalGas, H5056Section18BoilerFamily.Condensing, raw),
            "gasstandardboiler" => GenericBoiler(H5056EnergyCarrier.NaturalGas, H5056Section18BoilerFamily.Standard, raw),
            "gaslowtemperatureboiler" => GenericBoiler(H5056EnergyCarrier.NaturalGas, H5056Section18BoilerFamily.LowTemperature, raw),
            "gascombinationboiler" => GenericBoiler(H5056EnergyCarrier.NaturalGas, H5056Section18BoilerFamily.CombinationInstantaneous, raw),

            "oilboiler" or "oilcondensingboiler" => GenericBoiler(H5056EnergyCarrier.HeatingOil, H5056Section18BoilerFamily.Condensing, raw),
            "oilstandardboiler" => GenericBoiler(H5056EnergyCarrier.HeatingOil, H5056Section18BoilerFamily.Standard, raw),
            "oillowtemperatureboiler" => GenericBoiler(H5056EnergyCarrier.HeatingOil, H5056Section18BoilerFamily.LowTemperature, raw),

            "logwoodboiler" or "solidhandfedboiler" => GenericBoiler(H5056EnergyCarrier.LogWood, H5056Section18BoilerFamily.SolidHandFed, raw),
            "pelletboiler" => GenericBoiler(H5056EnergyCarrier.Biomass, H5056Section18BoilerFamily.PelletAutomatic, raw),
            "pelletcondensingboiler" => GenericBoiler(H5056EnergyCarrier.Biomass, H5056Section18BoilerFamily.PelletCondensing, raw),
            "woodchipboiler" => GenericBoiler(H5056EnergyCarrier.WoodChips, H5056Section18BoilerFamily.WoodChipAutomatic, raw),
            _ => null,
        };

        if (independent && classification is null)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(
                "EAW-GH-PRESET-011",
                $"Heating resource '{raw}' is not a generic H 5056 production generator. Supported standard generators include district heat, direct electric, air/water and groundwater/water heat pumps, gas heat pump, gas/oil §18 boilers and solid-biogenic boilers. Specialized bivalent/CHP/fuel-cell topologies remain Advanced until their cross-family service contracts are separated."));
            return null;
        }

        var metadata = H5056HeatingDhwCatalog.Metadata(servicePreset);
        var defaults = H5056NormativeDefaults.Resolve(metadata);
        BuildingModelComponentRuntime.ValidatePresetZoneFamily(metadata, zones, diagnostics);
        if (diagnostics.Any(IsError)) return null;

        H5056SystemOverrides overrides = new();
        if (classification?.HeatPumpSourceSinkFamily is { } family)
        {
            var period = H5056HeatPumpConstructionPeriod.From2025;
            overrides = overrides with
            {
                HeatPumpConstructionPeriod = period,
                HeatPumpThermodynamicQualityFactor = H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family, period)
            };
        }

        var definitions = zones.Select(z => new H5056HeatingDhwDefinition(
            z.CoreZone!.Id, servicePreset,
            independent
                ? $"Grasshopper Phase 6.8 generic production generator {raw}; service topology={servicePreset}; generator identity is independent from H5056-2 family fixture"
                : $"Grasshopper Phase 6.8 district-heating resource {raw}; audited topology {servicePreset}",
            overrides)
        {
            DwellingUnitContext = new H5056DwellingUnitContext(z.NumberOfDwellingUnits).Validate(),
            GeneratorClassification = classification ?? new H5056GeneratorClassification(
                metadata.GeneratorKind, metadata.EnergyCarrier, raw.Trim(), null, null)
        }).ToArray();

        EawHeatGeneratorData generator;
        if (classification is null)
        {
            generator = new EawHeatGeneratorData(metadata.GeneratorKind, metadata.EnergyCarrier, null,
                metadata.Features.HasFlag(H5056SystemFeature.CombinedGeneration), raw.Trim(), null, null, null, null,
                null, null, null, servicePreset, overrides, defaults.SourceInputsClosed, defaults.SourceNote);
        }
        else
        {
            generator = new EawHeatGeneratorData(classification.GeneratorKind, classification.Fuel, null,
                true, raw.Trim(), classification.ConstructionYear?.ToString(), "AUTO", null,
                classification.HeatPumpSourceSinkFamily?.ToString(), "Water", null, null,
                null, overrides, true,
                $"Generic H5056 production generator independent from service fixture; construction year={classification.ConstructionYear?.ToString() ?? "n/a"}; nominal power=automatic per-zone load sizing unless Advanced authoring supplies Pn.")
            {
                Section18BoilerSelector = classification.Section18BoilerSelector
            };
        }

        var data = new EawHeatingSystemData(zones.Select(x => x.CoreZone!.Id).ToArray(), null, null, null, generator, null,
            definitions, servicePreset, true,
            independent
                ? $"Public generator={raw}; generic generator classification; service topology={servicePreset}; automatic power sizing is an explicit engineering authoring assumption."
                : $"Public resource={raw}; internal topology={servicePreset}; {metadata.NormativeSource}; {defaults.SourceNote}")
        { ResolvedGenerationPlant = UniversalGenerationRuntime.Resolve(generator) };

        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-110",
            independent
                ? $"Heating generator '{raw}' uses generic H 5056 production dispatch; '{servicePreset}' is retained only as the {group} service topology."
                : $"Public heating resource '{raw}' resolved to audited district-heating topology '{servicePreset}'."));
        if (classification?.AutomaticNominalPower == true)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-111", "Nominal generator power is auto-sized per zone from the calculated monthly service load; use Advanced authoring when an installed nominal power must be prescribed. This sizing is an engineering assumption, not a declared H5056 equipment rating."));
        if (classification?.ConstructionYear == 2025)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-PRESET-112", "The standard generator preset assumes NEW equipment (construction year 2025), not an unknown existing installation year. For an existing generator author its true year/period before normative production calculation; H5056 heat-pump f0 and conventional efficiencies depend on age."));
        if (classification?.GeneratorKind == H5056GeneratorKind.GasHeatPump)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-PRESET-113", "Gas heat pump subtechnology is ambiguous (gas motor / absorption / adsorption). Generic source-preserving H5056 production will stop until its physical technology and validated route are supplied."));

        return new EawHeatingSystem($"{PublicHeatingDisplay(raw)}; zones={zones.Count}; {(independent ? "generic generator" : "district topology")}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };

        static H5056GeneratorClassification Generic(H5056GeneratorKind kind, H5056EnergyCarrier carrier, string id) =>
            new(kind, carrier, id.Trim(), "2025", null)
            {
                ConstructionYear = 2025,
                AutomaticNominalPower = true,
                IndependentProductionGenerator = true
            };

        static H5056GeneratorClassification GenericHp(H5056HeatPumpSourceSinkFamily family, string id) =>
            Generic(H5056GeneratorKind.HeatPump, H5056EnergyCarrier.Electricity, id) with
            {
                HeatPumpSourceSinkFamily = family
            };

        static H5056GeneratorClassification GenericBoiler(H5056EnergyCarrier carrier, H5056Section18BoilerFamily family, string id)
        {
            var kind = family switch
            {
                H5056Section18BoilerFamily.Condensing or H5056Section18BoilerFamily.PelletCondensing => H5056GeneratorKind.CondensingBoiler,
                H5056Section18BoilerFamily.CombinationInstantaneous => H5056GeneratorKind.CombinationBoiler,
                _ => H5056GeneratorKind.Boiler
            };
            return Generic(kind, carrier, id) with { Section18BoilerFamily = family };
        }
    }

    private static string PublicHeatingDisplay(string raw)
    {
        var normalized = Normalize(raw);
        return normalized switch
        {
            "districtheating" => "District heating",
            "directelectric" or "directelectricheating" or "electricheating" => "Direct electric heating",
            "airwaterheatpump" or "airsourceheatpump" => "Air-to-water heat pump",
            "groundwaterheatpump" or "waterwaterheatpump" => "Groundwater-to-water heat pump",
            "gasheatpump" => "Gas absorption heat pump",
            "gasboiler" or "gascondensingboiler" => "Gas condensing boiler",
            "gasstandardboiler" => "Gas standard boiler",
            "gaslowtemperatureboiler" => "Gas low-temperature boiler",
            "gascombinationboiler" => "Gas combination boiler",
            "oilboiler" or "oilcondensingboiler" => "Oil condensing boiler",
            "oilstandardboiler" => "Oil standard boiler",
            "oillowtemperatureboiler" => "Oil low-temperature boiler",
            "logwoodboiler" or "solidhandfedboiler" => "Hand-fed log-wood boiler",
            "pelletboiler" => "Automatic pellet boiler",
            "pelletcondensingboiler" => "Pellet condensing boiler",
            "woodchipboiler" => "Automatic wood-chip boiler",
            _ => raw,
        };
    }

    internal static IReadOnlyList<EawCoolingSystem> BuildCooling(IReadOnlyList<EawZone> zones, string raw, string normalized, List<EawDiagnosticEntry> diagnostics)
    {
        if (normalized is "none" or "off") return Array.Empty<EawCoolingSystem>();
        var validationVariant = normalized switch
        {
            "h5058validationvariant1" => 1,
            "h5058validationvariant2" => 2,
            "h5058validationvariant3" => 3,
            "h5058validationvariant4" => 4,
            _ => 0,
        };
        var mapped = new List<(EawZone Zone,H5058BuildingUseKind Use)>();
        foreach(var zone in zones)
        {
            if(TryResolveH5058BuildingUse(zone.CoreZone!.UsageProfileId.Value,out var use)) mapped.Add((zone,use));
            else diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-C011", $"Zone '{zone.CoreZone.Id.Value}' profile '{zone.CoreZone.UsageProfileId.Value}' has no H 5058 non-residential Table-12 building-use column; the cooling preset does not fabricate an Office mapping for this zone."));
        }
        if(mapped.Count==0) return Array.Empty<EawCoolingSystem>();
        if(validationVariant > 0 && mapped.Any(x => x.Use != H5058BuildingUseKind.Office))
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-PRESET-CVAL-001", $"H5058_VALIDATION_VARIANT_{validationVariant} is the explicit H 5058-2 office validation configuration and cannot be applied to non-office H 5058 building-use columns."));
            return Array.Empty<EawCoolingSystem>();
        }

        var partitions=mapped.GroupBy(x=>x.Use).OrderBy(x=>x.Key).ToArray();
        var result=new List<EawCoolingSystem>();
        foreach(var partition in partitions)
        {
            var partZones=partition.Select(x=>x.Zone).ToArray();
            var zoneIds=partZones.Select(x=>x.CoreZone!.Id).ToArray();
            var use=partition.Key;
            H5058CoolingDefinition definition = normalized switch
            {
                "aircooledroomcompression" => BuildingModelComponentRuntime.GenericCoolingPreset(1, zoneIds, use),
                "watercooledcentralcompression" => BuildingModelComponentRuntime.GenericCoolingPreset(2, zoneIds, use),
                "rltplusfancoilcompression" => BuildingModelComponentRuntime.GenericCoolingPreset(3, zoneIds, use),
                "absorptionactivatedslab" => BuildingModelComponentRuntime.GenericCoolingPreset(4, zoneIds, use),
                "h5058validationvariant1" => BuildingModelComponentRuntime.ValidationCoolingPreset(1, zoneIds, use),
                "h5058validationvariant2" => BuildingModelComponentRuntime.ValidationCoolingPreset(2, zoneIds, use),
                "h5058validationvariant3" => BuildingModelComponentRuntime.ValidationCoolingPreset(3, zoneIds, use),
                "h5058validationvariant4" => BuildingModelComponentRuntime.ValidationCoolingPreset(4, zoneIds, use),
                "districtcooling" => new H5058CoolingDefinition(zoneIds, H5058CoolingSystemKind.DistrictCooling,
                    "Grasshopper Phase 4.6 district-cooling project preset", FinalEnergyCarrier: H5050EnergyCarrier.DistrictCoolingUnrated,
                    SourceInputsClosed: false, SourceNote: "District-cooling physical route; project network factor remains declared/source-open. Nominal capacity is estimated by H 5058-1 Annex A when required by downstream auxiliaries.",
                    CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly, StaticCoolingSystem: H5058StaticCoolingSystemKind.ChilledWater6_12,
                    NominalCoolingCapacityKilowatts: 0d, BuildingUse: use)
                    { CapacityResolutionMode=H5058CoolingCapacityResolutionMode.AnnexAAuto, CapacityResolutionSource="ONORM_H_5058_1_2025_ANNEX_A_AUTO" },
                "passive" or "passivecooling" => throw new ArgumentException("Passive cooling has no source-closed H 5058 final-energy route in the certified core."),
                _ => throw new ArgumentException($"Unknown cooling preset ID '{raw}'. Supported: NONE, AIR_COOLED_ROOM_COMPRESSION, WATER_COOLED_CENTRAL_COMPRESSION, RLT_PLUS_FANCOIL_COMPRESSION, ABSORPTION_ACTIVATED_SLAB, DISTRICT_COOLING, H5058_VALIDATION_VARIANT_1..4."),
            };
            var generator = BuildingModelComponentRuntime.GeneratorDataFromDefinition(definition);
            var capacityLabel = definition.CapacityResolutionMode == H5058CoolingCapacityResolutionMode.AnnexAAuto
                ? "AUTO H5058-1 Annex A"
                : $"{definition.NominalCoolingCapacityKilowatts:0.###} kW fixed validation";
            var data = new EawCoolingSystemData(zoneIds, definition.StaticCoolingSystem.ToString(), null, null, generator, null,
                definition, definition.SourceInputsClosed, $"{definition.SourceNote}; building use={use}; capacity={capacityLabel}; engineering overrides disabled in System Presets");
            result.Add(new EawCoolingSystem($"{definition.SystemKind}; use={use}; zones={partZones.Length}; capacity={capacityLabel}", EawFingerprint.Of(data), false) { Data = data });
        }
        if (normalized == "rltplusfancoilcompression")
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-120", "RLT-plus-fan-coil cooling requires a compatible ventilation/RLT preset; cross-linking is materialized during model assembly."));
        if (normalized == "watercooledcentralcompression")
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-121", "Generic WATER_COOLED_CENTRAL_COMPRESSION uses a static chilled-water topology and AUTO H 5058-1 Annex-A capacity. An installed AHU-only hydronic branch can be declared in Zone Manager with explicit physical parameters."));
        if (validationVariant > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-CVAL-100", $"H5058_VALIDATION_VARIANT_{validationVariant}: fixed nominal capacity {H5058ValidationNominalCapacityKilowatts:0.###} kW; validation-only configuration retained explicitly."));
        return result;
    }

    internal static bool TryResolveH5058BuildingUse(string profileId,out H5058BuildingUseKind use)
    {
        switch(profileId.Trim().ToUpperInvariant())
        {
            case "OFFICE": use=H5058BuildingUseKind.Office; return true;
            case "EDUCATION": use=H5058BuildingUseKind.Education; return true;
            case "HOSPITAL": use=H5058BuildingUseKind.Hospital; return true;
            case "HOME": use=H5058BuildingUseKind.CareHome; return true;
            case "HOTEL": use=H5058BuildingUseKind.Accommodation; return true;
            case "RESTAURANT": use=H5058BuildingUseKind.Restaurant; return true;
            case "EVENT": use=H5058BuildingUseKind.Assembly; return true;
            case "SPORTS": use=H5058BuildingUseKind.Sports; return true;
            case "RETAIL": use=H5058BuildingUseKind.Retail; return true;
            default: use=default; return false;
        }
    }

    internal static (IReadOnlyList<EawVentilation> Ventilation, IReadOnlyList<EawRltSystem> Rlt) BuildVentilation(
        IReadOnlyList<EawZone> zones, string raw, string normalized, List<EawDiagnosticEntry> diagnostics)
    {
        // M2 Closure 1: ventilation-use ownership follows the exact usage profile, not the
        // coarse Residential/NonResidential regulatory group.  A profile-specific hygienic
        // air-change requirement must never be averaged with a different profile merely because
        // both profiles belong to the same AT2025 regulatory partition.  Zones with the same
        // UsageProfileId may still share the same quick-preset definition.
        var partitions = zones
            .GroupBy(x => x.CoreZone!.UsageProfileId.Value, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (partitions.Length > 1)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PRESET-021",
                $"Ventilation preset ownership is partitioned by exact UsageProfileId ({string.Join(", ", partitions.Select(x => x.Key))}); profile-specific hygienic air-change rates are not averaged across different uses."));

        var ventilation = new List<EawVentilation>();
        var rlt = new List<EawRltSystem>();
        foreach (var partition in partitions)
        {
            var x = BuildVentilationSingleGroup(partition.OrderBy(z => z.CoreZone!.Id.Value, StringComparer.Ordinal).ToArray(), raw, normalized, diagnostics, zones.Count == 1);
            ventilation.Add(x.Ventilation);
            if (x.Rlt is not null) rlt.Add(x.Rlt);
        }
        return (ventilation, rlt);
    }

    private static (EawVentilation Ventilation, EawRltSystem? Rlt) BuildVentilationSingleGroup(
        IReadOnlyList<EawZone> zones, string raw, string normalized, List<EawDiagnosticEntry> diagnostics, bool singleZonePreset)
    {
        var group = zones[0].CoreZone!.ResolveUsageProfile(UsageProfiles).Group;
        var hr = group == UsageProfileGroup.Residential
            ? B8110PublicVentilationCatalog.ResolveHeatRecovery(group, "COUNTERFLOW_NO_MOISTURE", "2018_PLUS")
            : B8110PublicVentilationCatalog.ResolveHeatRecovery(group, "PLATE_NO_MOISTURE", "2018_PLUS");

        EawRltSystemData? rltData = normalized switch
        {
            "natural" or "none" => null,
            "mechanicalairrenewal" or "airrenewaldefault" or "airrenewal" => BuildingModelComponentRuntime.RltData(zones,
                "AIR_RENEWAL_WITH_HR_DEFAULT", H5057SystemKind.AirRenewal, H5057ConditioningKind.None, null,
                H5057HeatRecoveryKind.Heat, hr.TemperatureEfficiency, hr.MoistureEfficiency, H5057HumidifierDefinition.None,
                null, null, true, true, $"Phase 6.5 source-backed mechanical air-renewal preset with heat recovery: {hr.TypeId}; etaT={hr.TemperatureEfficiency:0.###}; {hr.SourceReference}."),
            "mechanicalairrenewalnohr" or "airrenewalnohr" => BuildingModelComponentRuntime.RltData(zones,
                "AIR_RENEWAL_NO_HR", H5057SystemKind.AirRenewal, H5057ConditioningKind.None, null,
                H5057HeatRecoveryKind.None, null, null, H5057HumidifierDefinition.None,
                null, null, true, true, "Mechanical air-renewal comparison preset without heat recovery; explicitly selected no-HR route."),
            "processheating" or "constantvolumeheating" => BuildingModelComponentRuntime.RltData(zones,
                "PROCESS_HEATING", H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.Heating, null,
                H5057HeatRecoveryKind.Heat, 0.50, null, new H5057HumidifierDefinition(
                    H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance, SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,
                    SourceInputsClosed: false, SourceNote: "H 5057-2 specifies Dampfbefeuchter but not the H 5056 Table-62 technology row."),
                null, null, true, false, "H 5057 variant topology retained; H 5056 steam technology source row is not closed by H 5057-2."),
            "processheatinghumidificationcooling" or "constantvolumehhc" => BuildingModelComponentRuntime.RltData(zones,
                "PROCESS_HEATING_HUMIDIFICATION_COOLING", H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, null,
                H5057HeatRecoveryKind.Heat, 0.67, null, new H5057HumidifierDefinition(
                    H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance,
                    H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 6.0, null, false,
                    "H 5057-2 specifies Verdunstungsbefeuchter but not the full H 5056 Table-61 type/control row."),
                null, null, true, false, "Canonical evaporative topology materialized; exact Table-61 source selection remains Phase-5.6 source-open."),
            "variablevolumehumidificationcooling" or "variablevolumehhc" => BuildingModelComponentRuntime.RltData(zones,
                "VARIABLE_VOLUME_HUMIDIFICATION_COOLING", H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, 40000.0,
                H5057HeatRecoveryKind.HeatAndMoisture, 0.73, 0.50, new H5057HumidifierDefinition(
                    H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance, SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,
                    SourceInputsClosed: false, SourceNote: "H 5057-2 specifies Dampfbefeuchter but not the H 5056 Table-62 technology row."),
                null, null, true, false, "Canonical steam topology materialized; exact Table-62 source row remains Phase-5.6 source-open."),
            _ => throw new ArgumentException($"Unknown ventilation preset ID '{raw}'."),
        };

        var totalVolume = zones.Sum(x => x.CoreZone!.ConditionedGrossVolumeCubicMetres);
        var hygienic = WeightedAverage(zones, x => x.CoreZone!.ResolveUsageProfile(UsageProfiles).HygienicAirChangePerHour);
        var mechanical = rltData is not null;
        // REF12H19: ordinary GH authoring uses GrossFloorAreaFactor (Stage C / Phase42).
        // Single-zone NWG uses the same reference volume and process ACH as H5057.
        // Explicit equipment flow and residential/multi-zone routes remain unchanged.
        var automaticFlow = hygienic * totalVolume;
        if (mechanical && group == UsageProfileGroup.NonResidential && singleZonePreset)
        {
            var zone = zones[0].CoreZone!;
            var profile = zone.ResolveUsageProfile(UsageProfiles);
            automaticFlow = B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(
                B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(zone.ConditionedGrossFloorAreaSquareMetres))
                * (profile.RltAirChangePerHour ?? profile.HygienicAirChangePerHour);
        }
        var airflow = mechanical ? (rltData!.DesignAirFlowCubicMetresPerHour ?? automaticFlow) : (double?)null;
        if (mechanical && (!airflow.HasValue || airflow <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-PRESET-020", "Mechanical preset resolved no positive design airflow."));
        var zoneIds = zones.Select(x => x.CoreZone!.Id).ToArray();
        var signature = EawFingerprint.Short(new { zoneIds, normalized, hygienic, airflow, rltData });
        var provenance = new ValueProvenance(EvidenceType.NormativeDefault, "GrasshopperPhase4.6/SystemPresets",
            Note: $"Level-2 preset; n50={PresetN50PerHour:0.###} 1/h authoring default; no user overrides.");
        var air = new AirTightnessDefinition(new AirTightnessId("AIR-P46-" + signature), zoneIds, PresetN50PerHour, totalVolume,
            EvidenceType.NormativeDefault, provenance);
        var core = new VentilationDefinition(new VentilationId("VENT-P46-" + signature), zoneIds,
            mechanical ? VentilationMode.Mechanical : VentilationMode.Natural, hygienic, airflow,
            rltData?.HeatRecoveryFraction, nightVentilationAvailable: false, summerBypassAvailable: mechanical,
            EvidenceType.NormativeDefault, provenance,
            heatRecoveryMoistureEfficiency: rltData?.MoistureRecoveryFraction,
            heatRecoveryDuctCorrectionFactor: 1.0,
            mechanicalVentilatedVolumeFraction: mechanical ? 1.0 : 0.0,
            groundHeatExchangerEfficiencyHeating: 0.0,
            groundHeatExchangerEfficiencyCooling: 0.0);
        var ventilation = new EawVentilation($"{(mechanical ? "Mechanical" : "Natural")}; n50={PresetN50PerHour:0.###}; n_hyg={hygienic:0.###}; airflow={(airflow?.ToString("0.###") ?? "n/a")} m³/h",
            EawFingerprint.Of(new { air, core }), false) { AirTightness = air, CoreVentilation = core };
        EawRltSystem? rlt = rltData is null ? null : new EawRltSystem($"{rltData.PresetId}; {rltData.SystemKind}/{rltData.Conditioning}; zones={zones.Count}",
            EawFingerprint.Of(rltData), false) { Data = rltData };
        return (ventilation, rlt);
    }

    private static EawLightingSystem BuildLedLighting(EawZone zone)
    {
        var definition = new H5059LightingDefinition(zone.CoreZone!.Id, H5059LightingMethod.FastTrack, 1.0,
            H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified,
            H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable,
            false, null, null, "GrasshopperPhase4.6/SystemPresets/LED");
        var system = new EawLightingSystemDefinition(definition, 1.0, "B8110-6-1 Table 11 standard room-load factor μL=1").Validate();
        return new EawLightingSystem($"LED default: zone={zone.CoreZone.Id}; H5059 FastTrack; μL=1", EawFingerprint.Of(system), false) { Definition = system };
    }

    private static void SolveUnpack(IGH_DataAccess da)
    {
        object? raw = null;
        if (!da.GetData(0, ref raw) || raw is null) throw new ArgumentException("A typed EAW object is required.");
        var value = raw switch
        {
            IEawContractGoo goo => goo.ContractValue,
            EawContractValue contract => contract,
            _ => throw new ArgumentException($"Unsupported input '{raw.GetType().FullName}'. EAW Unpack accepts typed EAW Goo values only."),
        };
        var key = EawDataAccess.Text(da, 1, string.Empty)?.Trim() ?? string.Empty;
        var diagnostics = new List<EawDiagnosticEntry>();
        var children = new List<(string Name, EawContractValue Value)>();
        var info = new List<string>
        {
            $"Type={value.ContractTypeId}",
            $"Summary={value.Summary}",
            $"Fingerprint={value.ValueFingerprint}",
            $"Placeholder={value.IsPlaceholder}",
        };
        CollectSpecialChildren(value, children, info);
        CollectContractProperties(value, children);
        children = children.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => x.First()).ToList();
        var names = children.Select(x => x.Name).ToArray();
        var childGoos = children.Select(x => Wrap(x.Value)).Where(x => x is not null).Cast<IGH_Goo>().ToArray();
        da.SetDataList(0, names);
        da.SetDataList(1, childGoos);

        if (!string.IsNullOrWhiteSpace(key))
        {
            var selected = children.FirstOrDefault(x => KeyMatches(x.Name, key));
            if (selected.Value is not null)
            {
                da.SetData(2, Wrap(selected.Value));
                da.SetData(3, selected.Name);
            }
            else diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-UNPACK-010", $"No child matches key '{key}'. Available keys: {string.Join(", ", names)}."));
        }
        da.SetDataList(4, info);
        da.SetData(5, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Unpack", diagnostics)));
    }

    private static void CollectSpecialChildren(EawContractValue value, List<(string, EawContractValue)> children, List<string> info)
    {
        switch (value)
        {
            case EawBuildingSystems s:
                AddList(children, "Heating", s.Heating); AddList(children, "Ventilation", s.Ventilation); AddList(children, "RLT", s.Rlt);
                AddList(children, "Cooling", s.Cooling); AddList(children, "Lighting", s.Lighting); AddList(children, "SolarThermal", s.SolarThermal);
                AddList(children, "Photovoltaic", s.Photovoltaic); AddList(children, "Battery", s.Battery); AddList(children, "CHP", s.Chp);
                if (s.PresetManifest is { } manifest)
                {
                    info.Add($"AuthoringMode={manifest.AuthoringMode}");
                    info.Add($"HeatingPreset={manifest.HeatingPresetId}");
                    info.Add($"CoolingPreset={manifest.CoolingPresetId}");
                    info.Add($"VentilationPreset={manifest.VentilationPresetId}");
                    info.Add($"Lighting={manifest.LightingTechnology}");
                    info.Add($"ThermalBridgeMethod={manifest.ThermalBridgeMethod}");
                    info.Add($"UserOverridesAllowed={manifest.UserOverridesAllowed}");
                    info.AddRange(manifest.DefaultAssumptions.Select(x => "Default=" + x));
                }
                break;
            case EawModel m:
                if (m.Systems is not null) children.Add(("Systems", m.Systems));
                info.Add($"ClimateBasis={m.ClimateBasis}"); info.Add($"ThermalBridgeMethod={m.ThermalBridgeMethod}");
                info.Add($"HeatingDhwDefinitions={m.HeatingDhwDefinitions.Count}"); info.Add($"CoolingDefinitions={m.CoolingDefinitions.Count}");
                break;
            case EawHeatingSystem h when h.Data is not null:
                var hd = h.Data;
                if (hd.Emission is not null) children.Add(("Emission", new EawHeatEmission("Heating emission", EawFingerprint.Of(hd.Emission), false) { Data = hd.Emission }));
                if (hd.Distribution is not null) children.Add(("Distribution", new EawHeatingDistribution("Heating distribution", EawFingerprint.Of(hd.Distribution), false) { Data = hd.Distribution }));
                if (hd.Storage is not null) children.Add(("Storage", new EawHeatingStorage("Heating storage", EawFingerprint.Of(hd.Storage), false) { Data = hd.Storage }));
                children.Add(("Generator", new EawHeatGenerator("Heat generator", EawFingerprint.Of(hd.Generator), false) { Data = hd.Generator }));
                if (hd.Dhw is not null) children.Add(("DHW", new EawDhwSystem("DHW system", EawFingerprint.Of(hd.Dhw), false) { Data = hd.Dhw }));
                info.Add($"ResolvedPreset={hd.ResolvedPreset}"); info.Add($"SourceInputsClosed={hd.SourceInputsClosed}");
                break;
            case EawDhwSystem d when d.Data is not null:
                if (d.Data.Distribution is not null) children.Add(("Distribution", new EawHeatingDistribution("DHW distribution", EawFingerprint.Of(d.Data.Distribution), false) { Data = d.Data.Distribution }));
                if (d.Data.Storage is not null) children.Add(("Storage", new EawHeatingStorage("DHW storage", EawFingerprint.Of(d.Data.Storage), false) { Data = d.Data.Storage }));
                children.Add(("Generator", new EawHeatGenerator("DHW generator", EawFingerprint.Of(d.Data.Generator), false) { Data = d.Data.Generator }));
                break;
            case EawCoolingSystem c when c.Data is not null:
                if (c.Data.Distribution is not null) children.Add(("Distribution", new EawCoolingDistribution("Cooling distribution", EawFingerprint.Of(c.Data.Distribution), false) { Data = c.Data.Distribution }));
                children.Add(("Generator", new EawCoolingGenerator("Cooling generator", EawFingerprint.Of(c.Data.Generator), false) { Data = c.Data.Generator }));
                if (c.Data.RltLink is not null) children.Add(("RLT", new EawRltSystem("Cooling RLT link", EawFingerprint.Of(c.Data.RltLink), false) { Data = c.Data.RltLink }));
                info.Add($"Emission={c.Data.EmissionTypeId}"); info.Add($"SystemKind={c.Data.CoreDefinition.SystemKind}"); info.Add($"SourceInputsClosed={c.Data.SourceInputsClosed}");
                break;
            case EawRltSystem r when r.Data is not null:
                info.Add($"Preset={r.Data.PresetId}"); info.Add($"SystemKind={r.Data.SystemKind}"); info.Add($"Conditioning={r.Data.Conditioning}");
                info.Add($"HeatRecovery={r.Data.HeatRecoveryKind}"); info.Add($"DesignAirFlow={r.Data.DesignAirFlowCubicMetresPerHour?.ToString("0.###") ?? "profile"}");
                break;
            case EawBuilding b:
                AddList(children, "OpaqueSurface", b.OpaqueSurfaces);
                info.Add($"Zones={b.Zones.Count}"); info.Add($"OpaqueElements={b.OpaqueElements.Count}"); info.Add($"Windows={b.TransparentElements.Count}");
                info.Add($"LinearThermalBridges={b.LinearThermalBridges.Count}"); info.Add($"PointThermalBridges={b.PointThermalBridges.Count}");
                break;
            case EawResult r when r.Data is not null:
                for (var i = 0; i < r.Data.Scenarios.Count; i++)
                {
                    var sd = r.Data.Scenarios[i];
                    children.Add(($"Scenario[{sd.ScenarioId}]", new EawScenarioResult(sd.ScenarioId, EawFingerprint.Of(sd), false) { Data = sd }));
                }
                if (r.Data.SystemPresetManifest is { } rm) info.Add($"AuthoringMode={rm.AuthoringMode}; Heating={rm.HeatingPresetId}; Cooling={rm.CoolingPresetId}; Ventilation={rm.VentilationPresetId}; Lighting={rm.LightingTechnology}; TB={rm.ThermalBridgeMethod}");
                break;
        }
    }

    private static void CollectContractProperties(EawContractValue value, List<(string, EawContractValue)> children)
    {
        foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.Name is nameof(EawContractValue.Summary) or nameof(EawContractValue.ValueFingerprint) or nameof(EawContractValue.IsPlaceholder) or nameof(EawContractValue.ContractTypeId)) continue;
            object? v;
            try { v = property.GetValue(value); } catch { continue; }
            if (v is EawContractValue child) children.Add((property.Name, child));
            else if (v is IEnumerable enumerable && v is not string)
            {
                var i = 0;
                foreach (var item in enumerable)
                    if (item is EawContractValue contract) children.Add(($"{property.Name}[{i++}]", contract));
            }
        }
    }

    private static void AddList<T>(List<(string, EawContractValue)> children, string prefix, IReadOnlyList<T> values) where T : EawContractValue
    {
        for (var i = 0; i < values.Count; i++) children.Add(($"{prefix}[{i}]", values[i]));
    }

    private static IGH_Goo? Wrap(EawContractValue value)
    {
        var assembly = typeof(EawProjectMetadataGoo).Assembly;
        var type = assembly.GetType($"IVANCALC.Eaw.Grasshopper.Goo.{value.GetType().Name}Goo");
        if (type is null || !typeof(IGH_Goo).IsAssignableFrom(type)) return null;
        return Activator.CreateInstance(type, value) as IGH_Goo;
    }

    private static bool KeyMatches(string name, string key)
    {
        if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) return true;
        var bracket = name.IndexOf('[');
        return bracket > 0 && string.Equals(name[..bracket], key, StringComparison.OrdinalIgnoreCase);
    }

    private static double WeightedAverage(IReadOnlyList<EawZone> zones, Func<EawZone, double> selector)
    {
        var weighted = zones.Sum(z => selector(z) * Math.Max(0.0, z.CoreZone!.ConditionedGrossVolumeCubicMetres));
        var volume = zones.Sum(z => Math.Max(0.0, z.CoreZone!.ConditionedGrossVolumeCubicMetres));
        return volume > 0 ? weighted / volume : zones.Average(selector);
    }

    private static string Normalize(string? text) => new((text ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static bool IsError(EawDiagnosticEntry x) => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);
}
