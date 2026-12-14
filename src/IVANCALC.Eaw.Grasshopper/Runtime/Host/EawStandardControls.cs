using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Contracts;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public enum EawStandardControlKind
{
    ValueList,
    NumberSlider,
    BooleanToggle,
}

public sealed record EawValueListItemSpec(string Label, string Expression, bool Selected);

public sealed record EawStandardControlSpec(
    int InputSlot,
    string InputName,
    EawStandardControlKind Kind,
    IReadOnlyList<EawValueListItemSpec>? Items = null,
    double? Minimum = null,
    double? Maximum = null,
    double? Value = null,
    int DecimalPlaces = 2,
    bool? BooleanValue = null);

/// <summary>
/// Restores the standard Grasshopper authoring controls that existed before the Phase-4 palette rewrite.
/// The planner is deterministic and never manufactures a value for an optional/null input.
/// </summary>
public static class EawStandardControlCatalog
{
    private static readonly IReadOnlyDictionary<(string ContractId, int Slot), IReadOnlyList<string>> CatalogValues =
        new Dictionary<(string, int), IReadOnlyList<string>>
        {
            [("eaw.profile.zone-use", 0)] = new[]
            {
                "OFFICE", "WG_1_2", "WG_3_9", "WG_10_PLUS", "EDUCATION", "HOSPITAL",
                "HOME", "HOTEL", "RESTAURANT", "EVENT", "SPORTS", "RETAIL",
            },
            [("eaw.geometry.opaque-surface", 5)] = Enum.GetNames<OpaqueSurfaceColour>(),
            [("eaw.profile.lighting", 3)] = Enum.GetNames<H5059LuminaireType>(),
            [("eaw.profile.lighting", 4)] = Enum.GetNames<H5059LampType>(),
            [("eaw.profile.lighting", 5)] = Enum.GetNames<H5059OccupancyControl>(),
            [("eaw.profile.lighting", 6)] = Enum.GetNames<H5059ConstantLightSystem>(),
            [("eaw.profile.lighting", 10)] = Enum.GetNames<ExhaustLuminaireAirPath>(),
            [("eaw.geometry.window-construction", 1)] = new[] { "SINGLE", "DOUBLE", "TRIPLE" },
            [("eaw.geometry.window-construction", 2)] = new[] { "UNCOATED_089", "LE_020", "LE_015", "LE_010", "LE_005" },
            [("eaw.geometry.window-construction", 4)] = new[] { "AIR", "ARGON", "KRYPTON", "XENON", "SF6" },
            [("eaw.geometry.window-construction", 5)] = new[] { "PVC_3_CHAMBER", "PVC_2_CHAMBER", "PUR_METAL_CORE_GE5MM", "CUSTOM" },
            [("eaw.geometry.window-construction", 6)] = new[] { "WOOD_OR_PVC", "METAL_WITH_THERMAL_BREAK", "METAL_WITHOUT_THERMAL_BREAK" },
            [("eaw.geometry.window-construction", 7)] = new[] { "THERMALLY_IMPROVED", "USUAL_ALUMINIUM_OR_STEEL" },
            [("eaw.geometry.window-construction", 9)] = new[] { "NONE", "ALUMINIUM_ROLLER", "WOOD_PLASTIC_ROLLER", "FOAM_PLASTIC_ROLLER", "WOOD_SHUTTER_25_30" },
            [("eaw.geometry.window-construction", 10)] = new[] { "VERY_HIGH", "HIGH", "AVERAGE", "LOW", "TIGHT" },
            [("eaw.geometry.window-construction", 15)] = B8110PublicWindowCatalog.All.Select(x => x.Id)
                .Concat(new[] { "H01+H05", "H02+H05", "H03+H05", "H04+H05", "CUSTOM" }).ToArray(),
            [("eaw.geometry.solar-protection", 1)] = new[]
            {
                "NONE", "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3",
                "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18", "INTERNAL_ALUMINIZED_TEXTILE",
                "EXTERNAL_BLIND_CUSTOM", "EXTERNAL_SHUTTER_CUSTOM", "EXTERNAL_AWNING_CUSTOM",
                "BETWEEN_GLASS_CUSTOM", "CUSTOM",
            },
            [("eaw.geometry.solar-protection", 3)] = new[] { "EXTERNAL", "INTERNAL", "BETWEEN_GLAZING" },
            [("eaw.geometry.solar-protection", 4)] = new[] { "AUTO", "PART1_SIMPLIFIED", "PART3_DETAILED", "DECLARED_PRODUCT" },
            [("eaw.profile.ventilation", 4)] = new[]
            {
                "NONE", "COUNTERFLOW_NO_MOISTURE", "COUNTERFLOW_WITH_MOISTURE", "CROSSFLOW",
                "RUN_AROUND", "PLATE_NO_MOISTURE", "PLATE_WITH_MOISTURE",
                "ROTARY_NO_SORPTION", "ROTARY_WITH_SORPTION", "OTHER", "CUSTOM",
            },
            [("eaw.profile.ventilation", 5)] = new[] { "BEFORE_2016", "2016_2017", "2018_PLUS" },
            [("eaw.profile.ventilation", 11)] = new[] { "NONE", "QUALIFYING_AIR_OR_BRINE", "UNKNOWN_AIR_OR_BRINE", "CUSTOM" },
            [("eaw.system.presets", 1)] = new[]
            {
                "NONE", "DISTRICT_HEATING",
                "DIRECT_ELECTRIC",
                "AIR_WATER_HEAT_PUMP", "GROUNDWATER_HEAT_PUMP", "GAS_HEAT_PUMP",
                "GAS_STANDARD_BOILER", "GAS_LOW_TEMPERATURE_BOILER", "GAS_CONDENSING_BOILER", "GAS_COMBINATION_BOILER",
                "OIL_STANDARD_BOILER", "OIL_LOW_TEMPERATURE_BOILER", "OIL_CONDENSING_BOILER",
                "LOG_WOOD_BOILER", "PELLET_BOILER", "PELLET_CONDENSING_BOILER", "WOOD_CHIP_BOILER",
            },
            [("eaw.system.presets", 2)] = new[]
            {
                "NONE", "AIR_COOLED_ROOM_COMPRESSION", "WATER_COOLED_CENTRAL_COMPRESSION",
                "RLT_PLUS_FANCOIL_COMPRESSION", "ABSORPTION_ACTIVATED_SLAB", "DISTRICT_COOLING",
            },
            [("eaw.system.presets", 3)] = new[]
            {
                // Standard list contains only general source-closed air-renewal choices.
                // Process RLT validation/topology routes remain available through Advanced authoring.
                "NATURAL", "MECHANICAL_AIR_RENEWAL", "MECHANICAL_AIR_RENEWAL_NO_HR",
            },
            [("eaw.geometry.opaque-surface", 6)] = new[] { "Automatic", "None" },
            [("eaw.system.advanced.heat-emission", 1)] = new[]
            {
                "RADIATOR", "LOW_TEMPERATURE_RADIATOR", "FLOOR_HEATING", "SURFACE_HEATING", "AIR_HEATING",
            },
            [("eaw.system.advanced.heat-emission", 2)] = new[]
            {
                "ROOM_CONTROL", "CENTRAL_CONTROL", "THERMOSTATIC", "INDIVIDUAL_ROOM_CONTROL",
            },
            [("eaw.system.advanced.heating-distribution", 0)] = new[]
            {
                "CENTRAL_TWO_PIPE", "CENTRAL", "DECENTRALIZED", "FOUR_PIPE",
            },
            [("eaw.system.advanced.heating-distribution", 1)] = new[] { "CONDITIONED", "UNCONDITIONED" },
            [("eaw.system.advanced.heating-distribution", 3)] = new[]
            {
                "NONE", "DOUBLE_DIAMETER", "EQUAL_DIAMETER_2025", "HALF_DIAMETER_2025", "UNDER_PLASTER",
                "ONE_AND_HALF_DIAMETER_PRE2025", "EQUAL_DIAMETER_PRE2025", "TWO_THIRDS", "ONE_THIRD",
            },
            [("eaw.system.advanced.heating-storage", 0)] = new[]
            {
                "BUFFER", "DHW_STORAGE", "COMBINED_STORAGE", "LOAD_BALANCING", "INDIRECT",
            },
            [("eaw.system.advanced.heating-storage", 2)] = new[] { "CONDITIONED", "UNCONDITIONED" },
            [("eaw.system.advanced.electric-heating", 0)] = new[]
            {
                "DIRECT", "DIRECT_ELECTRIC", "ELECTRIC_BOILER", "ELECTRIC_STORAGE",
            },
            [("eaw.system.advanced.cooling-distribution", 0)] = new[]
            {
                "DIRECT_EXPANSION", "DECENTRALIZED", "CHILLED_WATER", "RLT_CHILLED_WATER",
                "STATIC_CHILLED_WATER", "FAN_COIL", "COOLING_CEILING",
            },
            [("eaw.system.advanced.cooling-system", 1)] = new[]
            {
                "DIRECT_EXPANSION", "ROOM_UNIT", "FAN_COIL", "COOLING_CEILING",
                "ACTIVATED_SLAB", "INDUCTION", "RLT", "AIR",
            },
            [("eaw.result.monthly", 1)] = new[]
            {
                "HWB", "KB", "HEB", "HTEB", "KEB", "KTEB", "BelEB", "BefEB",
                "EEB", "PEB", "PEBnr", "PEBr", "CO2eq", "PVExport",
                "PVGeneration", "PVSelfConsumed", "PVTechnicalExport", "GridElectricityImport",
                "PVSelfConsumptionRate", "PVSelfSufficiencyRate", "CO2eqTechnical",
            },
        };

    public static IReadOnlyList<EawStandardControlSpec> ForComponent(string contractId)
    {
        var contract = EawContractRuntime.Component(contractId);
        var specs = new List<EawStandardControlSpec>();
        foreach (var input in contract.Inputs.OrderBy(x => x.Slot))
        {
            var spec = ForInput(contractId, input);
            if (spec is not null) specs.Add(spec);
        }
        return specs;
    }

    public static EawStandardControlSpec? ForInput(string contractId, ParameterContract input)
    {
        if (contractId == "eaw.geometry.solar-protection" && input.Slot == 0)
            return ValueList(contractId, input, new[] { "None", "Manual", "IrradianceControlled", "TemperatureControlled" }, DefaultString(input), stringExpressions: true);

        if (contractId == "eaw.profile.lighting" && input.Slot == 1)
            return ValueList(contractId, input, new[] { "FastTrack", "Benchmark" }, DefaultString(input), stringExpressions: true);

        if (contractId == "eaw.geometry.opaque-surface" && input.Slot == 3)
            return ValueList(contractId, input, new[] { "OutdoorAir", "Ground", "UnconditionedSpace", "AdjacentConditionedZone", "AdjacentBuilding" }, "OutdoorAir", stringExpressions: true);

        if (input.DataType == "Enum" && (input.Required || HasDefault(input)))
        {
            var enumContract = EawContractRuntime.Catalog.Enums.Enums.SingleOrDefault(x => x.EnumId == input.EnumId);
            if (enumContract is null || enumContract.Values.Count == 0) return null;
            var defaultValue = DefaultString(input);
            var values = enumContract.Values.Select(x => x.Name).ToArray();
            return ValueList(contractId, input, values, defaultValue, stringExpressions: true);
        }

        if (input.DataType == "CatalogId" && (input.Required || HasDefault(input)) &&
            CatalogValues.TryGetValue((contractId, input.Slot), out var catalog) && catalog.Count > 0)
        {
            return ValueList(contractId, input, catalog, DefaultString(input), stringExpressions: true);
        }

        // B 8110-6-1 Table 11 exact nodes. This is intentionally a numeric value list, not a free slider.
        if (contractId == "eaw.profile.lighting" && input.Slot == 11)
        {
            var values = new[] { 0.20, 0.30, 0.50, 1.00 };
            var selected = DefaultDouble(input) ?? 0.20;
            return new EawStandardControlSpec(
                input.Slot, input.Name, EawStandardControlKind.ValueList,
                values.Select(x => new EawValueListItemSpec(
                    x.ToString("0.00", CultureInfo.InvariantCulture),
                    x.ToString("0.00", CultureInfo.InvariantCulture),
                    Math.Abs(x - selected) < 1e-12)).ToArray());
        }

        if (contractId == "eaw.geometry.window-construction" && input.Slot == 3)
        {
            var values = new[] { 6.0, 8.0, 12.0, 16.0, 20.0 };
            var selected = DefaultDouble(input) ?? 16.0;
            return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.ValueList,
                values.Select(x => new EawValueListItemSpec($"{x:0} mm", x.ToString("0", CultureInfo.InvariantCulture), Math.Abs(x - selected) < 1e-12)).ToArray());
        }
        if (contractId == "eaw.geometry.window-construction" && input.Slot == 8)
        {
            var values = new[] { 20.0, 30.0 };
            var selected = DefaultDouble(input) ?? 30.0;
            return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.ValueList,
                values.Select(x => new EawValueListItemSpec($"{x:0}%", x.ToString("0", CultureInfo.InvariantCulture), Math.Abs(x - selected) < 1e-12)).ToArray());
        }

        if (input.DataType == "Boolean" && (input.Required || HasDefault(input)))
        {
            var value = DefaultBoolean(input) ?? false;
            return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.BooleanToggle, BooleanValue: value);
        }

        if (input.DataType == "Number")
        {
            var value = DefaultDouble(input);
            if (contractId == "eaw.profile.ventilation" && input.Slot == 2)
            {
                // Restored from the pre-Phase-4 authoring UX: n50 automatic slider 0.6..1.5 1/h, default 1.0.
                return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.NumberSlider,
                    Minimum: 0.6, Maximum: 1.5, Value: value ?? 1.0, DecimalPlaces: 2);
            }
            if (value.HasValue && input.Minimum.HasValue && input.Maximum.HasValue && input.Maximum > input.Minimum)
            {
                var decimals = Math.Abs(input.Maximum.Value - input.Minimum.Value) <= 1.0 ? 2 : 1;
                return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.NumberSlider,
                    Minimum: input.Minimum, Maximum: input.Maximum, Value: value, DecimalPlaces: decimals);
            }
        }

        return null;
    }

    private static EawStandardControlSpec ValueList(string contractId, ParameterContract input, IReadOnlyList<string> values, string? defaultValue, bool stringExpressions)
    {
        var selectedValue = defaultValue;
        if (string.IsNullOrWhiteSpace(selectedValue) && input.Required) selectedValue = values[0];
        var items = values.Select(value => new EawValueListItemSpec(
            FriendlyLabel(contractId, input.Slot, value),
            stringExpressions ? Quote(value) : value,
            string.Equals(value, selectedValue, StringComparison.Ordinal))).ToArray();
        if (items.Length > 0 && !items.Any(x => x.Selected))
            items[0] = items[0] with { Selected = true };
        return new EawStandardControlSpec(input.Slot, input.Name, EawStandardControlKind.ValueList, items);
    }

    private static bool HasDefault(ParameterContract input) => input.Default is { } d && d.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined;
    private static string? DefaultString(ParameterContract input)
    {
        if (!HasDefault(input)) return null;
        var value = input.Default!.Value;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }
    private static double? DefaultDouble(ParameterContract input)
    {
        if (!HasDefault(input)) return null;
        var value = input.Default!.Value;
        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) ? number : null;
    }
    private static bool? DefaultBoolean(ParameterContract input)
    {
        if (!HasDefault(input)) return null;
        var value = input.Default!.Value;
        return value.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
    }
    private static string Quote(string value) => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
    private static string FriendlyLabel(string contractId, int slot, string value)
    {
        if (contractId == "eaw.geometry.window-construction")
        {
            if (slot == 15)
            {
                if (B8110PublicWindowCatalog.TryResolve(value, out var row)) return $"{value} — {row.DisplayName}";
                if (value == "CUSTOM") return "Custom solar/daylight product data";
            }
            return (slot, value) switch
            {
                (1, "SINGLE") => "Single glazing — Annex-H reference Ug 5.8",
                (1, "DOUBLE") => "Double glazing — TR Annex-A Ug catalogue",
                (1, "TRIPLE") => "Triple glazing — TR Annex-A Ug catalogue",
                (2, "UNCOATED_089") => "Uncoated glass — εn 0.89",
                (2, "LE_020") => "Low-E — εn ≤ 0.20",
                (2, "LE_015") => "Low-E — εn ≤ 0.15",
                (2, "LE_010") => "Low-E — εn ≤ 0.10",
                (2, "LE_005") => "Low-E — εn ≤ 0.05",
                (5, "PVC_3_CHAMBER") => "PVC hollow profile — 3 chambers — Uf 2.0",
                (5, "PVC_2_CHAMBER") => "PVC hollow profile — 2 chambers — Uf 2.2",
                (5, "PUR_METAL_CORE_GE5MM") => "PUR with metal core ≥5 mm — Uf 2.8 (custom geometry/Uw needed)",
                (5, "CUSTOM") => "Custom frame — Uf override required",
                (6, "WOOD_OR_PVC") => "Wood / plastics — Annex-G Ψ family",
                (6, "METAL_WITH_THERMAL_BREAK") => "Metal with thermal break — Annex-G Ψ family",
                (6, "METAL_WITHOUT_THERMAL_BREAK") => "Metal without thermal break — Annex-G Ψ family",
                (7, "THERMALLY_IMPROVED") => "Thermally improved spacer — Annex G.2 / H.3-H.4",
                (7, "USUAL_ALUMINIUM_OR_STEEL") => "Usual aluminium/steel spacer — Annex G.1 / H.1-H.2",
                (9, "NONE") => "No closed shutter thermal state",
                (9, "ALUMINIUM_ROLLER") => "Aluminium roller shutter — TR Annex B",
                (9, "WOOD_PLASTIC_ROLLER") => "Wood/plastic roller shutter — TR Annex B",
                (9, "FOAM_PLASTIC_ROLLER") => "Foam-filled plastic roller shutter — TR Annex B",
                (9, "WOOD_SHUTTER_25_30") => "Wood shutter 25–30 mm — TR Annex B",
                _ => value,
            };
        }
        return value switch
        {
            "NONE" => "None",
            "DISTRICT_HEATING" => "District heating — source-registered WG / NWG",
            "PELLET_BOILER" => "Pellet boiler — source-registered residential",
            "GAS_BOILER" => "Gas boiler — source-registered residential",
            "GROUNDWATER_HEAT_PUMP" => "Groundwater heat pump — source-registered small residential",
            "GAS_HEAT_PUMP" => "Gas heat pump — source-registered multi-family",
            "BIVALENT_HEAT_PUMP_LOG_BOILER" => "Bivalent heat pump + log boiler — source-registered small residential",
            "HYDROGEN_FUEL_CELL" => "Hydrogen fuel cell — source-registered small residential",
            "AIR_COOLED_ROOM_COMPRESSION" => "Air-cooled room compression system",
            "WATER_COOLED_CENTRAL_COMPRESSION" => "Water-cooled central compression system",
            "RLT_PLUS_FANCOIL_COMPRESSION" => "RLT + fan-coil compression system",
            "ABSORPTION_ACTIVATED_SLAB" => "Absorption cooling + activated slab",
            "DISTRICT_COOLING" => "District cooling",
            "NATURAL" => "Natural ventilation",
            "MECHANICAL_AIR_RENEWAL" => "Mechanical ventilation + heat recovery — normative default",
            "MECHANICAL_AIR_RENEWAL_NO_HR" => "Mechanical ventilation — no heat recovery",
            "PROCESS_HEATING" => "Process ventilation — heating",
            "PROCESS_HEATING_HUMIDIFICATION_COOLING" => "Process ventilation — heating + humidification + cooling",
            "VARIABLE_VOLUME_HUMIDIFICATION_COOLING" => "Variable-volume process ventilation + humidification + cooling",
            "COUNTERFLOW_NO_MOISTURE" => "Counter-/cross-counterflow, no moisture transfer",
            "COUNTERFLOW_WITH_MOISTURE" => "Counter-/cross-counterflow, with moisture transfer",
            "CROSSFLOW" => "Crossflow heat exchanger",
            "RUN_AROUND" => "Run-around coil heat recovery",
            "PLATE_NO_MOISTURE" => "Plate heat exchanger, no moisture transfer",
            "PLATE_WITH_MOISTURE" => "Plate heat exchanger, with moisture transfer",
            "ROTARY_NO_SORPTION" => "Rotary heat exchanger, no sorption",
            "ROTARY_WITH_SORPTION" => "Rotary heat exchanger, with sorption",
            "OTHER" => "Other normative class",
            "CUSTOM" => "Custom / product data",
            "BEFORE_2016" => "Before 01.01.2016",
            "2016_2017" => "01.01.2016–31.12.2017",
            "2018_PLUS" => "From 01.01.2018",
            "QUALIFYING_AIR_OR_BRINE" => "Air/brine ground heat exchanger — qualifying",
            "UNKNOWN_AIR_OR_BRINE" => "Air/brine ground heat exchanger — unknown properties",
            "INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3" => "Internal textile, reflection class 1 / film Tv ≤ 3%",
            "INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18" => "Internal slats class 1 / textile class 2 / film Tv 6–18%",
            "INTERNAL_ALUMINIZED_TEXTILE" => "Internal aluminized/coated textile",
            "EXTERNAL_BLIND_CUSTOM" => "External venetian blind — product/table data required",
            "EXTERNAL_SHUTTER_CUSTOM" => "External shutter — product/table data required",
            "EXTERNAL_AWNING_CUSTOM" => "External facade awning — product/table data required",
            "BETWEEN_GLASS_CUSTOM" => "Between-glass protection — calculation/test required",
            "WG_1_2" => "Residential — 1–2 dwellings",
            "WG_3_9" => "Residential — 3–9 dwellings",
            "WG_10_PLUS" => "Residential — ≥10 dwellings",
            "OFFICE" => "Office",
            "EDUCATION" => "Education",
            "HOSPITAL" => "Hospital",
            "HOME" => "Care / residential home",
            "HOTEL" => "Hotel",
            "RESTAURANT" => "Restaurant",
            "EVENT" => "Event / assembly",
            "SPORTS" => "Sports",
            "RETAIL" => "Retail",
            _ => HumanizeFallback(value),
        };
    }

    private static string HumanizeFallback(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        var raw = value.Replace('_', ' ');
        var sb = new StringBuilder(raw.Length + 8);
        for (var i = 0; i < raw.Length; i++)
        {
            if (i > 0 && char.IsUpper(raw[i]) && char.IsLower(raw[i - 1])) sb.Append(' ');
            sb.Append(raw[i]);
        }
        var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i] is "RLT" or "LED" or "PV" or "DHW" or "CHP" or "CO2") continue;
            words[i] = i == 0
                ? char.ToUpperInvariant(words[i][0]) + words[i][1..].ToLowerInvariant()
                : words[i].ToLowerInvariant();
        }
        return string.Join(' ', words);
    }
}

/// <summary>Creates standard Grasshopper special controls without taking a compile-time dependency on their implementation classes.</summary>
public static class EawCanvasControlFactory
{
    public static void ScheduleForComponent(GH_Document document, GH_Component component, string contractId)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ => EnsureForComponent(document, component, contractId));
#endif
    }

    public static void EnsureForComponent(GH_Document document, GH_Component component, string contractId)
    {
        var specs = EawStandardControlCatalog.ForComponent(contractId);
        if (specs.Count == 0) return;
        EnsureAttributes(component);
        var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
        var controlIndex = 0;
        foreach (var spec in specs)
        {
            if (spec.InputSlot < 0 || spec.InputSlot >= component.Params.Input.Count) continue;
            var input = component.Params.Input[spec.InputSlot];
            if (HasExistingInput(input)) continue;
            var y = pivot.Y + 8 + (controlIndex * 32);
            if (TryCreateControl(document, input, spec, new System.Drawing.PointF(pivot.X - 265, y))) controlIndex++;
        }
    }

    public static bool EnsureTextPanel(GH_Document document, GH_Component component, int inputSlot, string name, string text, System.Drawing.PointF pivot)
    {
#if GRASSHOPPER_STUBS
        return false;
#else
        if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return false;
        var input = component.Params.Input[inputSlot];
        if (HasExistingInput(input)) return false;
        var assembly = typeof(GH_Component).Assembly;
        var type = assembly.GetType("Grasshopper.Kernel.Special.GH_Panel", throwOnError: false);
        if (type is null) return false;
        var control = Activator.CreateInstance(type);
        if (control is not IGH_Param source) return false;
        SetProperty(control, "Name", name);
        SetProperty(control, "NickName", name);
        SetProperty(control, "UserText", text);
        SetPivot(control, pivot);
        if (!AddDocumentObject(document, control)) return false;
        input.AddSource(source);
        return true;
#endif
    }

    public static bool EnsureValueList(GH_Document document, GH_Component component, int inputSlot, string name, IReadOnlyList<EawValueListItemSpec> items, System.Drawing.PointF pivot)
    {
#if GRASSHOPPER_STUBS
        return false;
#else
        if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return false;
        var input = component.Params.Input[inputSlot];
        if (HasExistingInput(input)) return false;
        return TryCreateControl(document, input,
            new EawStandardControlSpec(inputSlot, name, EawStandardControlKind.ValueList, Items: items), pivot);
#endif
    }

    public static bool EnsureNumberSlider(GH_Document document, GH_Component component, int inputSlot, string name, double minimum, double maximum, double value, int decimalPlaces, System.Drawing.PointF pivot)
    {
#if GRASSHOPPER_STUBS
        return false;
#else
        if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return false;
        var input = component.Params.Input[inputSlot];
        if (HasExistingInput(input)) return false;
        return TryCreateControl(document, input,
            new EawStandardControlSpec(inputSlot, name, EawStandardControlKind.NumberSlider, Minimum: minimum, Maximum: maximum, Value: value, DecimalPlaces: decimalPlaces), pivot);
#endif
    }

    /// <summary>Creates Grasshopper's native File Path primitive when available; otherwise leaves an empty text panel.</summary>
    public static void ScheduleFilePath(GH_Document document, GH_Component component, int inputSlot, string name)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (HasExistingInput(input)) return;
            EnsureAttributes(component);
            var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
            var controlPivot = new System.Drawing.PointF(pivot.X - 265, pivot.Y + 8 + inputSlot * 32);
            var assembly = typeof(GH_Component).Assembly;
            foreach (var typeName in new[]
            {
                "Grasshopper.Kernel.Special.GH_FilePath",
                "Grasshopper.Kernel.Parameters.Param_FilePath",
            })
            {
                var type = assembly.GetType(typeName, throwOnError: false);
                if (type is null) continue;
                var control = Activator.CreateInstance(type);
                if (control is not IGH_Param source) continue;
                SetProperty(control, "Name", name);
                SetProperty(control, "NickName", name);
                SetPivot(control, controlPivot);
                if (!AddDocumentObject(document, control)) continue;
                input.AddSource(source);
                return;
            }
            // Some Grasshopper builds expose the File Path primitive under a different internal
            // type name. Preserve an empty, editable path rather than silently inventing a file.
            EnsureTextPanel(document, component, inputSlot, name, string.Empty, controlPivot);
        });
#endif
    }

    public static void ScheduleTextPanel(GH_Document document, GH_Component component, int inputSlot, string name, string text)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (HasExistingInput(input)) return;
            EnsureAttributes(component);
            var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
            EnsureTextPanel(document, component, inputSlot, name, text,
                new System.Drawing.PointF(pivot.X - 265, pivot.Y + 8 + inputSlot * 32));
        });
#endif
    }

    public static void ScheduleBooleanToggle(GH_Document document, GH_Component component, int inputSlot, string name, bool value)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (HasExistingInput(input)) return;
            EnsureAttributes(component);
            var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
            TryCreateControl(document, input,
                new EawStandardControlSpec(inputSlot, name, EawStandardControlKind.BooleanToggle, BooleanValue: value),
                new System.Drawing.PointF(pivot.X - 210, pivot.Y + 8));
        });
#endif
    }

    public static void ScheduleValueList(GH_Document document, GH_Component component, int inputSlot, string name, IReadOnlyList<EawValueListItemSpec> items)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (HasExistingInput(input)) return;
            EnsureAttributes(component);
            var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
            TryCreateControl(document, input,
                new EawStandardControlSpec(inputSlot, name, EawStandardControlKind.ValueList, Items: items),
                new System.Drawing.PointF(pivot.X - 265, pivot.Y + 8 + inputSlot * 32));
        });
#endif
    }

    /// <summary>Refreshes an already-connected auto-created value list without touching arbitrary user sources.</summary>
    public static void ScheduleRefreshValueList(GH_Document? document, GH_Component component, int inputSlot, string expectedName, IReadOnlyList<EawValueListItemSpec> items)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        if (document is null) return;
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (input.Sources.Count != 1) return;
            var source = input.Sources[0];
            if (!source.GetType().FullName!.Equals("Grasshopper.Kernel.Special.GH_ValueList", StringComparison.Ordinal)) return;
            var sourceName = source.GetType().GetProperty("Name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(source) as string;
            if (!string.Equals(sourceName, expectedName, StringComparison.Ordinal)) return;
            Configure(source, new EawStandardControlSpec(inputSlot, expectedName, EawStandardControlKind.ValueList, Items: items), typeof(GH_Component).Assembly);
            source.ExpireSolution(true);
        });
#endif
    }

    /// <summary>
    /// Adds new alternatives to an already-connected named Grasshopper Value List without clearing
    /// its items or changing the currently selected value. User-provided lists with other names,
    /// other source types and multiple sources are untouched.
    /// </summary>
    public static void ScheduleAppendValueListItems(GH_Document? document, GH_Component component, int inputSlot,
        string expectedName, IReadOnlyList<EawValueListItemSpec> additionalItems)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        if (document is null || additionalItems.Count == 0) return;
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (input.Sources.Count != 1) return;
            var source = input.Sources[0];
            if (source.GetType().FullName != "Grasshopper.Kernel.Special.GH_ValueList") return;
            var sourceName = source.GetType().GetProperty("Name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(source) as string;
            if (!string.Equals(sourceName, expectedName, StringComparison.Ordinal)) return;
            var list = source.GetType().GetProperty("ListItems", BindingFlags.Instance | BindingFlags.Public)?.GetValue(source);
            if (list is not System.Collections.IEnumerable existingItems) return;
            var itemType = typeof(GH_Component).Assembly.GetType("Grasshopper.Kernel.Special.GH_ValueListItem", throwOnError: false);
            var constructor = itemType?.GetConstructor(new[] { typeof(string), typeof(string) });
            var add = list.GetType().GetMethod("Add");
            if (constructor is null || add is null) return;
            var knownExpressions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var existing in existingItems)
            {
                if (existing is null) continue;
                var expression = existing.GetType().GetProperty("Expression", BindingFlags.Instance | BindingFlags.Public)?.GetValue(existing) as string;
                if (expression is not null) knownExpressions.Add(expression);
            }
            var changed = false;
            foreach (var item in additionalItems)
            {
                if (!knownExpressions.Add(item.Expression)) continue;
                var entry = constructor.Invoke(new object[] { item.Label, item.Expression });
                SetProperty(entry, "Selected", false);
                add.Invoke(list, new[] { entry });
                changed = true;
            }
            if (changed) source.ExpireSolution(true);
        });
#endif
    }

    public static void ScheduleNumberSlider(GH_Document document, GH_Component component, int inputSlot, string name, double minimum, double maximum, double value, int decimalPlaces = 2)
    {
#if GRASSHOPPER_STUBS
        return;
#else
        document.ScheduleSolution(1, _ =>
        {
            if (inputSlot < 0 || inputSlot >= component.Params.Input.Count) return;
            var input = component.Params.Input[inputSlot];
            if (HasExistingInput(input)) return;
            EnsureAttributes(component);
            var pivot = component.Attributes?.Pivot ?? new System.Drawing.PointF(0, 0);
            TryCreateControl(document, input,
                new EawStandardControlSpec(inputSlot, name, EawStandardControlKind.NumberSlider, Minimum: minimum, Maximum: maximum, Value: value, DecimalPlaces: decimalPlaces),
                new System.Drawing.PointF(pivot.X - 225, pivot.Y + 8 + inputSlot * 32));
        });
#endif
    }

    private static bool HasExistingInput(IGH_Param input)
    {
        if (input.Sources.Count > 0) return true;
        try
        {
            // During GH_IO restore, wires may still exist as proxy sources before they are repaired.
            // Treat them as existing connections so authoring controls are never duplicated on file load.
            var proxyCount = input.GetType().GetProperty("ProxySourceCount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(input);
            if (proxyCount is int p && p > 0) return true;

            var hasProxySources = input.GetType().GetProperty("HasProxySources", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(input);
            if (hasProxySources is bool hasProxy && hasProxy) return true;

            var persistent = input.GetType().GetProperty("PersistentData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(input);
            if (persistent is not null)
            {
                var dataCount = persistent.GetType().GetProperty("DataCount", BindingFlags.Instance | BindingFlags.Public)?.GetValue(persistent);
                if (dataCount is int n && n > 0) return true;
            }
        }
        catch { }
        return false;
    }

    private static bool TryCreateControl(GH_Document document, IGH_Param target, EawStandardControlSpec spec, System.Drawing.PointF pivot)
    {
        var assembly = typeof(GH_Component).Assembly;
        var typeName = spec.Kind switch
        {
            EawStandardControlKind.ValueList => "Grasshopper.Kernel.Special.GH_ValueList",
            EawStandardControlKind.NumberSlider => "Grasshopper.Kernel.Special.GH_NumberSlider",
            EawStandardControlKind.BooleanToggle => "Grasshopper.Kernel.Special.GH_BooleanToggle",
            _ => throw new ArgumentOutOfRangeException(),
        };
        var type = assembly.GetType(typeName, throwOnError: false);
        if (type is null) return false;
        var control = Activator.CreateInstance(type);
        if (control is not IGH_Param source) return false;
        SetProperty(control, "Name", spec.InputName);
        SetProperty(control, "NickName", spec.InputName);
        Configure(control, spec, assembly);
        SetPivot(control, pivot);
        if (!AddDocumentObject(document, control)) return false;
        target.AddSource(source);
        return true;
    }

    private static void Configure(object control, EawStandardControlSpec spec, System.Reflection.Assembly grasshopperAssembly)
    {
        switch (spec.Kind)
        {
            case EawStandardControlKind.BooleanToggle:
                SetProperty(control, "Value", spec.BooleanValue ?? false);
                break;
            case EawStandardControlKind.NumberSlider:
            {
                var slider = control.GetType().GetProperty("Slider", BindingFlags.Instance | BindingFlags.Public)?.GetValue(control) ?? control;
                SetProperty(slider, "Minimum", spec.Minimum ?? 0.0);
                SetProperty(slider, "Maximum", spec.Maximum ?? 1.0);
                SetProperty(slider, "DecimalPlaces", spec.DecimalPlaces);

                // GH_NumberSlider exposes SetSliderValue(decimal); prefer the public owner method
                // over mutating the internal slider value property directly.
                var requested = spec.Value ?? spec.Minimum ?? 0.0;
                var setSliderValue = control.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                    .FirstOrDefault(m => m.Name == "SetSliderValue" && m.GetParameters().Length == 1);
                if (setSliderValue is not null)
                {
                    var parameterType = setSliderValue.GetParameters()[0].ParameterType;
                    var converted = Convert.ChangeType(requested, Nullable.GetUnderlyingType(parameterType) ?? parameterType, CultureInfo.InvariantCulture);
                    setSliderValue.Invoke(control, new[] { converted });
                }
                else
                {
                    SetProperty(slider, "Value", requested);
                }
                break;
            }
            case EawStandardControlKind.ValueList:
            {
                var listMode = control.GetType().GetProperty("ListMode", BindingFlags.Instance | BindingFlags.Public);
                if (listMode?.PropertyType.IsEnum == true)
                {
                    var dropDown = Enum.GetNames(listMode.PropertyType).FirstOrDefault(x => x.Contains("Drop", StringComparison.OrdinalIgnoreCase));
                    if (dropDown is not null) listMode.SetValue(control, Enum.Parse(listMode.PropertyType, dropDown));
                }
                var list = control.GetType().GetProperty("ListItems", BindingFlags.Instance | BindingFlags.Public)?.GetValue(control);
                if (list is null) break;
                list.GetType().GetMethod("Clear", Type.EmptyTypes)?.Invoke(list, null);
                var itemType = grasshopperAssembly.GetType("Grasshopper.Kernel.Special.GH_ValueListItem", throwOnError: false);
                if (itemType is null) break;
                foreach (var item in spec.Items ?? Array.Empty<EawValueListItemSpec>())
                {
                    object? instance = null;
                    var ctor = itemType.GetConstructor(new[] { typeof(string), typeof(string) });
                    if (ctor is not null) instance = ctor.Invoke(new object[] { item.Label, item.Expression });
                    else
                    {
                        instance = Activator.CreateInstance(itemType);
                        if (instance is not null)
                        {
                            SetProperty(instance, "Name", item.Label);
                            SetProperty(instance, "Expression", item.Expression);
                        }
                    }
                    if (instance is null) continue;
                    SetProperty(instance, "Selected", item.Selected);
                    list.GetType().GetMethod("Add")?.Invoke(list, new[] { instance });
                }
                break;
            }
        }
    }

    private static void EnsureAttributes(GH_Component component)
    {
        if (component.Attributes is null) component.CreateAttributes();
    }

    private static void SetPivot(object documentObject, System.Drawing.PointF pivot)
    {
        try
        {
            documentObject.GetType().GetMethod("CreateAttributes", BindingFlags.Instance | BindingFlags.Public)?.Invoke(documentObject, null);
            var attributes = documentObject.GetType().GetProperty("Attributes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(documentObject);
            if (attributes is not null) SetProperty(attributes, "Pivot", pivot);
        }
        catch { }
    }

    private static bool AddDocumentObject(GH_Document document, object documentObject)
    {
        // Rhino 8 exposes GH_Document.AddObject(IGH_DocumentObject, bool, int index = int.MaxValue).
        // Accept both that real signature and the two-argument test-stub shape.
        var method = document.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(x => x.Name == "AddObject")
            .Select(x => (Method: x, Parameters: x.GetParameters()))
            .FirstOrDefault(x =>
                (x.Parameters.Length == 2 || x.Parameters.Length == 3) &&
                x.Parameters[1].ParameterType == typeof(bool) &&
                x.Parameters[0].ParameterType.IsInstanceOfType(documentObject));
        if (method.Method is null) return false;

        object? result;
        if (method.Parameters.Length == 3)
        {
            var indexType = method.Parameters[2].ParameterType;
            var index = Convert.ChangeType(int.MaxValue, Nullable.GetUnderlyingType(indexType) ?? indexType, CultureInfo.InvariantCulture);
            result = method.Method.Invoke(document, new[] { documentObject, (object)false, index });
        }
        else
        {
            result = method.Method.Invoke(document, new[] { documentObject, (object)false });
        }
        return result is not bool b || b;
    }

    private static void SetProperty(object target, string propertyName, object value)
    {
        var property = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        if (property is null || !property.CanWrite) return;
        try
        {
            object converted = value;
            var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (!targetType.IsInstanceOfType(value))
                converted = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
            property.SetValue(target, converted);
        }
        catch { }
    }
}
