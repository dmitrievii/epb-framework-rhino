using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Phase 7.23.10 physical-composition authoring overlay.
///
/// The Stage-D preset remains the source-registered numerical provider identity. Zone Manager may make
/// terminal/distribution/control intent explicit without reverse-engineering those labels into H505x
/// equation parameters. Emission and circuit technology identities are projected into the canonical
/// authoring graph; generator replacement is still performed by choosing another Stage-D preset.
/// </summary>
public static class PhysicalSystemCustomizationRuntime
{
    public const string SourceId = "STAGE-G/PHYSICAL-COMPOSITION/7.23.10";

    public static EawTechnicalSystemProductionResolution Apply(
        EawTechnicalSystemProductionResolution canonical,
        IReadOnlyList<EawZoneSystemBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        bindings ??= Array.Empty<EawZoneSystemBinding>();

        var emissionOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        var circuitOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        var findings = canonical.Findings.ToList();

        foreach (var ownership in canonical.ZoneServices)
        {
            var binding = BindingFor(ownership, bindings);
            if (binding is null) continue;
            var customization = string.Equals(ownership.AuthoringService, "Heating", StringComparison.OrdinalIgnoreCase)
                ? binding.HeatingPhysical
                : string.Equals(ownership.AuthoringService, "Cooling", StringComparison.OrdinalIgnoreCase)
                    ? binding.CoolingPhysical
                    : null;
            if (customization is null || !customization.HasOverrides) continue;

            if (!string.IsNullOrWhiteSpace(customization.EmissionTypeId))
                foreach (var id in ownership.EmissionIds) emissionOverrides[id] = Technology(ownership.AuthoringService, "EMISSION", customization.EmissionTypeId!);
            if (!string.IsNullOrWhiteSpace(customization.DistributionTypeId))
                foreach (var id in ownership.CircuitIds) circuitOverrides[id] = Technology(ownership.AuthoringService, "DISTRIBUTION", customization.DistributionTypeId!);

            findings.Add(new EawTechnicalSystemAuthoringFinding(
                "EAW-TSA-230",
                EawTechnicalSystemAuthoringFindingSeverity.Information,
                $"Zone '{ownership.ZoneId.Value}' {ownership.AuthoringService} physical composition explicitly overlays " +
                $"emission='{customization.EmissionTypeId ?? "template"}', distribution='{customization.DistributionTypeId ?? "template"}', control='{customization.ControlTypeId ?? "template"}'. " +
                "The selected Stage-D preset remains numerical-provider authority; unsupported equation-level parameters are not invented.",
                SourceId,
                ownership.ZoneId.Value,
                ownership.AuthoringService));
        }

        if (emissionOverrides.Count == 0 && circuitOverrides.Count == 0)
            return canonical;

        var model = canonical.CanonicalModel with
        {
            SchemaVersion = "7.23.10-physical-composition-overlay-1",
            Emissions = canonical.CanonicalModel.Emissions.Select(x => emissionOverrides.TryGetValue(x.Id, out var tech)
                ? x with { TechnologyId = tech, SourceNote = Append(x.SourceNote, "Explicit Zone Manager physical emission override.") }
                : x).ToArray(),
            Circuits = canonical.CanonicalModel.Circuits.Select(x => circuitOverrides.TryGetValue(x.Id, out var tech)
                ? x with { TechnologyId = tech, SourceNote = Append(x.SourceNote, "Explicit Zone Manager physical distribution override.") }
                : x).ToArray(),
            SourceId = canonical.CanonicalModel.SourceId + "; " + SourceId,
        };

        return canonical with
        {
            SchemaVersion = "7.23.10-production-authoring-seam-physical-composition-1",
            CanonicalModel = model,
            Findings = findings,
            SourceId = canonical.SourceId + "; " + SourceId,
        };
    }

    private static EawZoneSystemBinding? BindingFor(EawZoneTechnicalServiceOwnership ownership, IReadOnlyList<EawZoneSystemBinding> bindings)
    {
        // The common Stage-G resolver already decided priority/conflicts. Reuse that decision by matching
        // the exact resolved authoring source rather than independently re-resolving overlapping sets.
        foreach (var binding in bindings)
        {
            var expected = $"System Set '{binding.SystemLabel}' (priority {binding.Priority})";
            if (string.Equals(expected, ownership.AuthoringSource, StringComparison.Ordinal)) return binding;
        }
        return null;
    }

    private static string Technology(string service, string layer, string token) =>
        $"ZONE_MANAGER.{Normalize(service)}.{layer}.{Normalize(token)}";

    private static string Normalize(string value) => new string(value.Trim().ToUpperInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()).Trim('_');
    private static string Append(string a, string b) => string.IsNullOrWhiteSpace(a) ? b : a + " " + b;
}

/// <summary>User-facing labels and explicit capability reasons for the Zone Manager physical editor.</summary>
public static class PhysicalSystemUiCatalog
{
    public sealed record Option(string Id, string Label, bool Enabled, string Reason = "");

    public static readonly IReadOnlyList<string> HeatingEmissions = new[] { "RADIATOR", "LOW_TEMPERATURE_RADIATOR", "FLOOR_HEATING", "SURFACE_HEATING", "AIR_HEATING" };
    public static readonly IReadOnlyList<string> HeatingControls = new[]
    {
        "ELECTRONIC_ROOM_CONTROL_WITH_OPTIMIZATION", "PI_CONTROLLER_WITH_THERMOSTAT",
        "ZONE_ROOM_THERMOSTAT_WITH_TIME_CONTROL", "THERMOSTATIC_VALVES", "MANUAL_VALVES", "NO_CONTROL"
    };
    public static readonly IReadOnlyList<string> HeatingDistributions = new[] { "CENTRAL_TWO_PIPE", "CENTRAL", "DECENTRALIZED", "FOUR_PIPE" };
    public static readonly IReadOnlyList<string> CoolingEmissions = new[] { "DIRECT_EXPANSION", "ROOM_UNIT", "FAN_COIL", "COOLING_CEILING", "ACTIVATED_SLAB", "INDUCTION", "RLT", "AIR" };
    public static readonly IReadOnlyList<string> CoolingDistributions = new[] { "DIRECT_EXPANSION", "DECENTRALIZED", "CHILLED_WATER", "RLT_CHILLED_WATER", "STATIC_CHILLED_WATER", "FAN_COIL", "COOLING_CEILING" };

    private static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["INHERIT"] = "Inherit",
        ["NOT_INSTALLED"] = "Not installed",
        ["DISTRICT_HEATING"] = "District heating",
        ["DIRECT_ELECTRIC"] = "Direct electric heating",
        ["AIR_WATER_HEAT_PUMP"] = "Air-to-water heat pump",
        ["GROUNDWATER_HEAT_PUMP"] = "Groundwater heat pump",
        ["GAS_HEAT_PUMP"] = "Gas heat pump",
        ["GAS_CONDENSING_BOILER"] = "Gas condensing boiler",
        ["GAS_STANDARD_BOILER"] = "Gas standard boiler",
        ["GAS_LOW_TEMPERATURE_BOILER"] = "Gas low-temperature boiler",
        ["GAS_COMBINATION_BOILER"] = "Gas combination boiler",
        ["OIL_CONDENSING_BOILER"] = "Oil condensing boiler",
        ["OIL_STANDARD_BOILER"] = "Oil standard boiler",
        ["OIL_LOW_TEMPERATURE_BOILER"] = "Oil low-temperature boiler",
        ["LOG_WOOD_BOILER"] = "Log-wood boiler",
        ["PELLET_BOILER"] = "Pellet boiler",
        ["PELLET_CONDENSING_BOILER"] = "Pellet condensing boiler",
        ["WOOD_CHIP_BOILER"] = "Wood-chip boiler",
        ["AIR_COOLED_ROOM_COMPRESSION"] = "Air-cooled room compression",
        ["WATER_COOLED_CENTRAL_COMPRESSION"] = "Water-cooled central compression",
        ["RLT_PLUS_FANCOIL_COMPRESSION"] = "AHU + fan-coil compression",
        ["ABSORPTION_ACTIVATED_SLAB"] = "Absorption + activated slab",
        ["DISTRICT_COOLING"] = "District cooling",
        ["NATURAL"] = "Natural ventilation",
        ["MECHANICAL_AIR_RENEWAL"] = "Mechanical ventilation with heat recovery",
        ["MECHANICAL_AIR_RENEWAL_NO_HR"] = "Mechanical ventilation without heat recovery",
        ["RADIATOR"] = "Radiator",
        ["RADIATORORINDIVIDUALHEATER"] = "Radiator / individual heater",
        ["DISTRICTHEATING"] = "District heating",
        ["HYDRONIC"] = "Hydronic distribution",
        ["LOW_TEMPERATURE_RADIATOR"] = "Low-temperature radiator",
        ["FLOOR_HEATING"] = "Floor heating",
        ["SURFACE_HEATING"] = "Surface heating",
        ["AIR_HEATING"] = "Air heating",
        ["ROOM_CONTROL"] = "Room control",
        ["CENTRAL_CONTROL"] = "Central control",
        ["THERMOSTATIC"] = "Thermostatic control",
        ["INDIVIDUAL_ROOM_CONTROL"] = "Individual room control",
        ["ELECTRONIC_ROOM_CONTROL_WITH_OPTIMIZATION"] = "Electronic room control with optimization",
        ["PI_CONTROLLER_WITH_THERMOSTAT"] = "PI controller with thermostat",
        ["ZONE_ROOM_THERMOSTAT_WITH_TIME_CONTROL"] = "Zone room thermostat with time control",
        ["THERMOSTATIC_VALVES"] = "Thermostatic valves",
        ["MANUAL_VALVES"] = "Manual valves",
        ["NO_CONTROL"] = "No room control",
        ["CENTRAL_TWO_PIPE"] = "Central two-pipe hydronic",
        ["CENTRAL"] = "Central hydronic",
        ["DECENTRALIZED"] = "Decentralized distribution",
        ["FOUR_PIPE"] = "Four-pipe hydronic",
        ["DIRECT_EXPANSION"] = "Direct expansion",
        ["ROOM_UNIT"] = "Room unit",
        ["FAN_COIL"] = "Fan coil",
        ["COOLING_CEILING"] = "Cooling ceiling",
        ["ACTIVATED_SLAB"] = "Activated slab",
        ["INDUCTION"] = "Induction unit",
        ["RLT"] = "AHU / air system",
        ["AIR"] = "Air system",
        ["CHILLED_WATER"] = "Chilled-water circuit",
        ["RLT_CHILLED_WATER"] = "AHU chilled-water circuit",
        ["STATIC_CHILLED_WATER"] = "Static chilled-water circuit",
        ["TEMPLATE"] = "Use template",
        ["NONE"] = "No distribution",
    };

    public static string Human(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "—";
        var raw = id.Trim();
        // Pipe-insulation tokens can overlap unrelated enum values (for example NONE).
        // Only pipe fields should use PipeInsulationLabel; keep Human context-neutral.
        if (string.Equals(raw,"Individual",StringComparison.OrdinalIgnoreCase)) return "Individual";
        if (string.Equals(raw,"FlatRate",StringComparison.OrdinalIgnoreCase)) return "Flat rate";
        if (raw=="TEMPLATE") return "Use source / template";
        var normalizedPreset = SystemPresetCatalog.Normalize(raw);
        if (SystemPresetCatalog.HeatingIds.Contains(normalizedPreset)
            || SystemPresetCatalog.CoolingIds.Contains(normalizedPreset)
            || SystemPresetCatalog.VentilationIds.Contains(normalizedPreset)
            || SystemPresetCatalog.DhwIds.Contains(normalizedPreset)
            || normalizedPreset is "INHERIT" or "NOT_INSTALLED" or "SAME_AS_HEATING")
            return SystemPresetCatalog.DisplayName(normalizedPreset);
        if (Labels.TryGetValue(raw, out var direct)) return direct;

        var token = ExtractKnownToken(raw);
        if (Labels.TryGetValue(token, out var known)) return known;
        if (raw.Contains("UNRESOLVED_TERMINAL", StringComparison.OrdinalIgnoreCase)) return "Template terminal (not specified)";
        if (raw.Contains("UNSPECIFIED_HYDRONIC", StringComparison.OrdinalIgnoreCase)) return "Template hydronic distribution";
        if (raw.Contains("DIRECT_ELECTRIC_LOCAL", StringComparison.OrdinalIgnoreCase)) return "Direct electric local emitter";
        if (raw.Contains("PLANT", StringComparison.OrdinalIgnoreCase)) return "Derived plant assembly";

        var pieces = token.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (pieces.Length == 0) return raw;
        return string.Join(" ", pieces.Select(Word));
    }

    /// <summary>Insulation thickness divided by external pipe diameter, H5056 Tables 27/28.</summary>
    public static string PipeInsulationLabel(H5056PipeInsulationRatio value) => value switch
    {
        H5056PipeInsulationRatio.DoubleDiameter => "2/1",
        H5056PipeInsulationRatio.ThreeThirds => "3/3",
        H5056PipeInsulationRatio.TwoThirds => "2/3",
        H5056PipeInsulationRatio.OneHalf => "1/2",
        H5056PipeInsulationRatio.OneThird => "1/3",
        H5056PipeInsulationRatio.OneAndHalfDiameterPre2025 => "3/2 (pre-2025)",
        H5056PipeInsulationRatio.EqualDiameterPre2025 => "1/1 (pre-2025)",
        H5056PipeInsulationRatio.UnderPlaster => "Under plaster",
        H5056PipeInsulationRatio.None => "0 (uninsulated)",
        _ => value.ToString()
    };
    public static string PipeInsulationLabel(string? value) =>
        string.Equals(value,"TEMPLATE",StringComparison.OrdinalIgnoreCase)?"Use H5056 source":
        Enum.TryParse<H5056PipeInsulationRatio>(value,true,out var kind)?PipeInsulationLabel(kind):Human(value);

    public static string GeneratorLabel(string? preset) => Human(preset);

    public static string TemplateEmission(string service, string? preset)
    {
        preset = SystemPresetCatalog.Normalize(preset ?? string.Empty);
        if (preset is "INHERIT" or "") return "Inherited from lower layer";
        if (SystemPresetCatalog.IsNotInstalled(preset)) return "Not installed";
        if (string.Equals(service, "Heating", StringComparison.OrdinalIgnoreCase))
            return preset == "DIRECT_ELECTRIC" ? "Direct electric local emitter" : "Radiator / individual heater (H5056-2 service topology)";
        return preset switch
        {
            "AIR_COOLED_ROOM_COMPRESSION" => "Direct expansion / room unit",
            "RLT_PLUS_FANCOIL_COMPRESSION" => "Fan coil + AHU air branch",
            "ABSORPTION_ACTIVATED_SLAB" => "Activated slab",
            "WATER_COOLED_CENTRAL_COMPRESSION" or "DISTRICT_COOLING" => "Chilled-water terminal not specified by template",
            _ => "Provider-owned terminal"
        };
    }

    public static string TemplateDistribution(string service, string? preset)
    {
        preset = SystemPresetCatalog.Normalize(preset ?? string.Empty);
        if (preset is "INHERIT" or "") return "Inherited from lower layer";
        if (SystemPresetCatalog.IsNotInstalled(preset)) return "Not installed";
        if (string.Equals(service, "Heating", StringComparison.OrdinalIgnoreCase))
            return preset == "DIRECT_ELECTRIC" ? "No distribution (local)" : "Hydronic distribution (H5056-2 source topology; pipe data in numerical details)";
        return preset switch
        {
            "AIR_COOLED_ROOM_COMPRESSION" => "Refrigerant / direct expansion",
            "RLT_PLUS_FANCOIL_COMPRESSION" => "Chilled-water + AHU air distribution",
            "ABSORPTION_ACTIVATED_SLAB" => "Static chilled-water distribution",
            "WATER_COOLED_CENTRAL_COMPRESSION" or "DISTRICT_COOLING" => "Central chilled-water distribution",
            _ => "Provider-owned distribution"
        };
    }

    public static string TemplatePlant(string service, string? preset)
    {
        preset = SystemPresetCatalog.Normalize(preset ?? string.Empty);
        if (preset is "INHERIT" or "") return "Inherited plant assembly";
        if (SystemPresetCatalog.IsNotInstalled(preset)) return "Not installed";
        return $"Derived {service.ToLowerInvariant()} plant assembly";
    }

    public static string TemplateControl(string service, string? preset)
    {
        preset = SystemPresetCatalog.Normalize(preset ?? string.Empty);
        if (preset is "INHERIT" or "") return "Inherited from lower layer";
        if (SystemPresetCatalog.IsNotInstalled(preset)) return "Not installed";
        return string.Equals(service, "Heating", StringComparison.OrdinalIgnoreCase) ? "H5056-2 control (depends on zone service preset)" : "Provider-owned control";
    }

    public static IReadOnlyList<Option> EmissionOptions(string service, string preset)
    {
        var ids = string.Equals(service, "Cooling", StringComparison.OrdinalIgnoreCase) ? CoolingEmissions : HeatingEmissions;
        return new[] { new Option("TEMPLATE", "Use template", true, "Restore the immutable preset composition.") }
            .Concat(ids.Select(id => Capability(service, "Emission", id, preset, null))).ToArray();
    }

    public static IReadOnlyList<Option> DistributionOptions(string service, string preset, string? emission)
    {
        var ids = string.Equals(service, "Cooling", StringComparison.OrdinalIgnoreCase) ? CoolingDistributions : HeatingDistributions;
        return new[] { new Option("TEMPLATE", "Use template", true, "Restore the immutable preset composition.") }
            .Concat(ids.Select(id => Capability(service, "Distribution", id, preset, emission))).ToArray();
    }

    public static IReadOnlyList<Option> ControlOptions(string service, string preset, string? emission)
    {
        if (!string.Equals(service, "Heating", StringComparison.OrdinalIgnoreCase))
            return new[] { new Option("TEMPLATE", "Provider-owned control", false, "Cooling control has no typed Zone Manager authoring contract in this release.") };
        return new[] { new Option("TEMPLATE", "Use template", true, "Restore the immutable preset control.") }
            .Concat(HeatingControls.Select(id => Capability(service, "Control", id, preset, emission))).ToArray();
    }

    public static Option Capability(string service, string layer, string id, string preset, string? emission)
    {
        preset = SystemPresetCatalog.Normalize(preset ?? string.Empty);
        id = SystemPresetCatalog.Normalize(id);
        if (preset is "INHERIT" or "NOT_INSTALLED" or "NONE" or "")
            return new(id, Human(id), false, "Select an installed base preset first.");

        if (string.Equals(service, "Heating", StringComparison.OrdinalIgnoreCase))
        {
            if (preset == "DIRECT_ELECTRIC")
                return new(id, Human(id), false, "Direct electric heating owns a local emitter/generator route; hydronic terminal/distribution editing is not applicable.");
            if (layer == "Emission" && id == "AIR_HEATING")
                return new(id, Human(id), false, "Air heating requires an air-side H5057/AHU authoring route; the current Heating editor is hydronic.");
            if (layer == "Distribution" && string.Equals(emission, "AIR_HEATING", StringComparison.OrdinalIgnoreCase))
                return new(id, Human(id), false, "Hydronic distributions are incompatible with an air-heating terminal.");
            if (layer == "Distribution" && id == "DECENTRALIZED")
                return new(id, Human(id), false, "A decentralized heating circuit is not a unique H5056 hydronic topology. Use a local/direct-electric service template instead of inventing pipe losses.");
            if (layer == "Distribution" && id == "FOUR_PIPE")
                return new(id, Human(id), false, "Four-pipe is a combined heating/cooling topology and has no unique H5056 room-heating authoring row in this editor.");
            return new(id, Human(id), true, layer == "Control"
                ? "Typed H5056 room-control choice; it changes Table-22 control losses in the numerical calculation."
                : layer == "Emission"
                    ? "Typed H5056 emitter choice; it changes room-emission losses and the emitter class used by the heating-distribution calculation."
                    : "Typed H5056 distribution topology override; central/two-pipe selection changes the source-backed distribution calculation.");
        }

        if (string.Equals(service, "Cooling", StringComparison.OrdinalIgnoreCase))
        {
            if (preset == "AIR_COOLED_ROOM_COMPRESSION")
            {
                var ok = layer == "Emission" ? id is "DIRECT_EXPANSION" or "ROOM_UNIT" : id is "DIRECT_EXPANSION" or "DECENTRALIZED";
                return new(id, Human(id), ok, ok ? "Typed H5058 direct-expansion route; the terminal/topology is applied to the numerical calculation." : "Air-cooled room compression is a local/direct-expansion system; central chilled-water combinations are not compatible.");
            }
            if (preset == "RLT_PLUS_FANCOIL_COMPRESSION")
            {
                var ok = layer == "Emission" ? id is "FAN_COIL" or "RLT" or "AIR" : id is "RLT_CHILLED_WATER" or "FAN_COIL" or "CHILLED_WATER";
                return new(id, Human(id), ok, ok ? "Typed H5058 AHU/fan-coil route; static/RLT topology is applied to the numerical calculation." : "This preset owns a combined AHU/fan-coil chilled-water route.");
            }
            if (preset == "ABSORPTION_ACTIVATED_SLAB")
            {
                var ok = layer == "Emission" ? id is "ACTIVATED_SLAB" or "COOLING_CEILING" : id is "STATIC_CHILLED_WATER" or "COOLING_CEILING";
                return new(id, Human(id), ok, ok ? "Typed H5058 absorption/static-surface route; the terminal changes normative static cooling efficiencies." : "The absorption preset is source-registered for a static surface-cooling route.");
            }
            if (preset is "WATER_COOLED_CENTRAL_COMPRESSION" or "DISTRICT_COOLING")
            {
                var ok = layer == "Emission" ? id is "FAN_COIL" or "COOLING_CEILING" or "ACTIVATED_SLAB" or "INDUCTION"
                    : id is "CHILLED_WATER" or "STATIC_CHILLED_WATER" or "FAN_COIL" or "COOLING_CEILING";
                var reason = ok
                    ? "Typed H5058 static chilled-water terminal/topology; the selected terminal changes normative static cooling efficiencies in the numerical calculation."
                    : id is "RLT" or "AIR" or "RLT_CHILLED_WATER"
                        ? "This base preset has no source-backed RLT medium/pump branch in the project route. Select an AHU/RLT base preset instead of inventing air-side parameters."
                        : "A central/district cooling source requires a source-backed chilled-water terminal/distribution route rather than local direct expansion.";
                return new(id, Human(id), ok, reason);
            }
        }
        return new(id, Human(id), true, "Compatible with the selected template.");
    }

    public static string FriendlyTechnology(string? technologyId) => Human(technologyId);

    private static string ExtractKnownToken(string raw)
    {
        var normalized = raw.Trim().ToUpperInvariant().Replace('-', '_').Replace('.', '_').Replace('/', '_');
        foreach (var key in Labels.Keys.OrderByDescending(x => x.Length))
            if (normalized.EndsWith(key, StringComparison.OrdinalIgnoreCase) || normalized.Contains("_" + key + "_", StringComparison.OrdinalIgnoreCase)) return key;
        var parts = normalized.Split('_', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? normalized : string.Join("_", parts.TakeLast(Math.Min(4, parts.Length)));
    }

    private static string Word(string x) => x switch
    {
        "RLT" => "AHU",
        "DHW" => "DHW",
        "HR" => "heat recovery",
        _ when x.Length <= 2 => x,
        _ => char.ToUpperInvariant(x[0]) + x[1..].ToLowerInvariant(),
    };
}
