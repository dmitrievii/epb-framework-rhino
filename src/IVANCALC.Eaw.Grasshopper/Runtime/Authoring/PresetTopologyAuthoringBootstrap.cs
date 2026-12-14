using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Authoring;

/// <summary>
/// Phase 7.23.3 authoring-only completion of the canonical graph.
///
/// The current AT/H505x numerical materializers are applicability-filtered (for example H5058 is not
/// instantiated for a residential use profile).  Stage-G authoring, however, must retain the technical
/// system the user selected independently of whether the current numerical provider needs that branch.
/// This bootstrap therefore adds only missing preset-reference Heating/Cooling physical ownership.
/// It never creates H505x calculation objects and never feeds canonical data back into calculation.
/// </summary>
internal static class PresetTopologyAuthoringBootstrap
{
    private const string SourceId = "STAGE-G/AUTHORING-PRESET/7.23.3";

    internal sealed record Result(EawTechnicalSystemModel Model, IReadOnlyList<EawTechnicalSystemAuthoringFinding> Findings);

    public static Result Augment(BuildingModelSnapshot building, EawBuildingSystems systems, EawTechnicalSystemModel existing)
    {
        var emissions = existing.Emissions.ToList();
        var assignments = existing.ZoneEmissionAssignments.ToList();
        var circuits = existing.Circuits.ToList();
        var generators = existing.GeneratorUnits.ToList();
        var storages = existing.StorageUnits.ToList();
        var plants = existing.Plants.ToList();
        var connections = existing.Connections.ToList();
        var dispatches = existing.DispatchPolicies.ToList();
        var findings = new List<EawTechnicalSystemAuthoringFinding>();

        var zoneSelections = systems.ZoneSubsystemSelections.ToDictionary(x => x.ZoneId, StringComparer.Ordinal);
        var missing = new List<MissingPreset>();
        foreach (var zone in building.Zones.OrderBy(x => x.LevelIndex).ThenBy(x => x.ComponentIndex).ThenBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            zoneSelections.TryGetValue(zone.ZoneId, out var perZone);
            AddIfMissing(zone.ZoneId, "Heating", perZone?.Heating ?? systems.TechnicalSystemSelections?.Heating, perZone?.HeatingSource ?? "BUILDING_DEFAULT", EawTechnicalService.SpaceHeating);
            AddIfMissing(zone.ZoneId, "Cooling", perZone?.Cooling ?? systems.TechnicalSystemSelections?.Cooling, perZone?.CoolingSource ?? "BUILDING_DEFAULT", EawTechnicalService.SpaceCooling);
        }

        foreach (var group in missing.GroupBy(x => new { x.AuthoringService, x.PresetId, x.AuthoringSource })
                     .OrderBy(x => x.Key.AuthoringService, StringComparer.Ordinal)
                     .ThenBy(x => x.Key.PresetId, StringComparer.Ordinal)
                     .ThenBy(x => x.Key.AuthoringSource, StringComparer.Ordinal))
        {
            var zones = group.Select(x => x.ZoneId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (group.Key.AuthoringService == "Heating")
                AddHeating(group.Key.PresetId, group.Key.AuthoringSource, zones, emissions, assignments, circuits, generators, plants, connections, dispatches, findings);
            else
                AddCooling(group.Key.PresetId, group.Key.AuthoringSource, zones, emissions, assignments, circuits, generators, plants, connections, dispatches, findings);
        }

        var model = existing with
        {
            SchemaVersion = "7.23.3-canonical-authoring-seam-1",
            Emissions = emissions,
            ZoneEmissionAssignments = assignments,
            Circuits = circuits,
            GeneratorUnits = generators,
            StorageUnits = storages,
            Plants = plants,
            Connections = connections,
            DispatchPolicies = dispatches,
            SourceId = existing.SourceId + "; " + SourceId,
        };
        return new Result(model, findings);

        void AddIfMissing(string zoneId, string service, EawSubsystemSelection? selection, string source, EawTechnicalService canonicalService)
        {
            if (selection is null || selection.Mode != EawSubsystemAuthoringMode.PresetReference || string.IsNullOrWhiteSpace(selection.PresetId)) return;
            if (existing.ZoneEmissionAssignments.Any(x => x.ZoneId.Value == zoneId && (x.Service & canonicalService) != 0)) return;
            // An explicitly authored RLT-only physical plant has no room cooling terminal.
            // A fallback preset must not invent a second static cooling source in this case.
            if (service == "Cooling" && AhuSourceRegistry.Present(systems.PhysicalProfileSources) &&
                systems.Cooling.Any(c => !c.IsPlaceholder && c.Data is {} d && d.RltOnlyCompressorEer is not null &&
                    d.CoreDefinition.CoolingTopology == IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingTopology.RltOnly &&
                    d.ZoneIds.Any(z => z.Value == zoneId))) return;
            missing.Add(new MissingPreset(zoneId, service, SystemPresetCatalog.Normalize(selection.PresetId), source));
        }
    }

    private sealed record MissingPreset(string ZoneId, string AuthoringService, string PresetId, string AuthoringSource);

    private static void AddHeating(
        string preset, string authoringSource, IReadOnlyList<string> zoneIds,
        ICollection<EawEmissionSystem> emissions, ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits, ICollection<EawGeneratorUnit> generators,
        ICollection<EawPlant> plants, ICollection<EawSystemConnection> connections,
        ICollection<EawDispatchPolicy> dispatches, ICollection<EawTechnicalSystemAuthoringFinding> findings)
    {
        if (!SystemPresetCatalog.HeatingIds.Contains(preset)) return;
        var key = EawFingerprint.Short(new { service = "Heating", preset, authoringSource });
        var prefix = $"STAGEG.AUTH.H.{key}";
        var direct = preset == "DIRECT_ELECTRIC";
        var carrier = SystemPresetCatalog.HeatingCarrier(preset) ?? "UNRESOLVED";
        var input = EnergyInput(prefix + ".GEN.IN", prefix + ".GEN", carrier, EawTechnicalService.SpaceHeating);
        var outputMedium = direct ? EawTransferMedium.DirectLocal : EawTransferMedium.Water;
        var output = ThermalPort(prefix + ".GEN.OUT", prefix + ".GEN", EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, outputMedium);
        generators.Add(new EawGeneratorUnit(prefix + ".GEN", "STAGED.HEATING." + preset, EawTechnicalService.SpaceHeating,
            new[] { input, output }, new[] { new EawGeneratorCapability(EawTechnicalService.SpaceHeating, output.Id) }, SourceId,
            $"Stage-G preset-reference authoring topology; selection={preset}; source={authoringSource}. Numerical calculation remains H505x-owned."));

        string? circuitId = null;
        string upstream = output.Id;
        if (!direct)
        {
            circuitId = prefix + ".CIR";
            var ci = ThermalPort(circuitId + ".IN", circuitId, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, EawTechnicalService.SpaceHeating, EawTransferMedium.Water);
            var co = ThermalPort(circuitId + ".OUT", circuitId, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, EawTransferMedium.Water);
            circuits.Add(new EawDistributionCircuit(circuitId, "STAGED.HEATING.DISTRIBUTION.UNSPECIFIED_HYDRONIC", EawTechnicalService.SpaceHeating,
                EawTransferMedium.Water, new[] { ci, co }, null, null, EawThermalQualityClass.Unspecified, null, authoringSource, SourceId,
                "Stage-G flat Heating selection proves a hydronic service branch but does not yet author emission/distribution details; EN 15316-2/-3 will enrich them."));
            connections.Add(Connection(prefix + ".CON.GEN-CIR", output.Id, ci.Id, EawTechnicalService.SpaceHeating));
            upstream = co.Id;
        }

        foreach (var zid in zoneIds)
        {
            var e = $"{prefix}.EM.{Safe(zid)}";
            var ei = ThermalPort(e + ".IN", e, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, outputMedium);
            emissions.Add(new EawEmissionSystem(e,
                direct ? "STAGED.HEATING.EMISSION.DIRECT_ELECTRIC_LOCAL" : "STAGED.HEATING.EMISSION.UNRESOLVED_TERMINAL",
                EawTechnicalService.SpaceHeating, direct ? EawEmissionSupplyMode.DirectLocal : EawEmissionSupplyMode.Circuit,
                new[] { ei }, SourceId,
                direct ? "Direct-electric preset explicitly identifies the local emission/generation route." : "Heating preset proves installed conditioning but does not yet expose terminal type; terminal technology remains intentionally unresolved until Emission authoring/EN 15316-2 enrichment."));
            assignments.Add(new EawZoneEmissionAssignment(new ZoneId(zid), e, EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, SourceId));
            connections.Add(Connection($"{prefix}.CON.EM.{Safe(zid)}", upstream, ei.Id, EawTechnicalService.SpaceHeating));
        }

        var dsp = prefix + ".DSP";
        dispatches.Add(new EawDispatchPolicy(dsp, EawDispatchMode.SingleGenerator,
            new[] { new EawDispatchServicePriority(EawTechnicalService.SpaceHeating, 1) },
            new[] { new EawGeneratorDispatchPriority(prefix + ".GEN", EawTechnicalService.SpaceHeating, 1) },
            Array.Empty<EawDispatchConstraint>(), SourceId, "Single-generator authoring dispatch; detailed control is deferred."));
        plants.Add(new EawPlant(prefix + ".PLANT", "STAGED.HEATING.PLANT", EawTechnicalService.SpaceHeating,
            new[] { prefix + ".GEN" }, Array.Empty<string>(), circuitId is null ? Array.Empty<string>() : new[] { circuitId }, dsp, SourceId,
            $"Plant ownership derives from one resolved Stage-G authoring source '{authoringSource}' and preset '{preset}'."));
        findings.Add(Info("EAW-TSA-110", $"Authoring-only canonical Heating topology added for preset '{preset}' and zones [{string.Join(",", zoneIds)}] because the current numerical H505x projection did not contain this authored branch."));
    }

    private static void AddCooling(
        string preset, string authoringSource, IReadOnlyList<string> zoneIds,
        ICollection<EawEmissionSystem> emissions, ICollection<EawZoneEmissionAssignment> assignments,
        ICollection<EawDistributionCircuit> circuits, ICollection<EawGeneratorUnit> generators,
        ICollection<EawPlant> plants, ICollection<EawSystemConnection> connections,
        ICollection<EawDispatchPolicy> dispatches, ICollection<EawTechnicalSystemAuthoringFinding> findings)
    {
        if (!SystemPresetCatalog.CoolingIds.Contains(preset)) return;
        var key = EawFingerprint.Short(new { service = "Cooling", preset, authoringSource });
        var prefix = $"STAGEG.AUTH.C.{key}";
        var refrigerant = preset == "AIR_COOLED_ROOM_COMPRESSION";
        var combinedRlt = preset == "RLT_PLUS_FANCOIL_COMPRESSION";
        var carrier = SystemPresetCatalog.CoolingCarrier(preset) ?? "UNRESOLVED";
        var input = EnergyInput(prefix + ".GEN.IN", prefix + ".GEN", carrier, EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None));
        var outputMedium = refrigerant ? EawTransferMedium.Refrigerant : EawTransferMedium.Water;
        var output = ThermalPort(prefix + ".GEN.OUT", prefix + ".GEN", EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService,
            EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None), outputMedium);
        generators.Add(new EawGeneratorUnit(prefix + ".GEN", "STAGED.COOLING." + preset,
            EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None),
            new[] { input, output }, new[] { new EawGeneratorCapability(EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None), output.Id) }, SourceId,
            $"Stage-G preset-reference cooling topology; selection={preset}; source={authoringSource}. H505x remains numerical provider when applicable."));

        var circuitId = prefix + ".CIR.STATIC";
        var ci = ThermalPort(circuitId + ".IN", circuitId, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, EawTechnicalService.SpaceCooling, outputMedium);
        var co = ThermalPort(circuitId + ".OUT", circuitId, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceCooling, outputMedium);
        var circuitTech = refrigerant ? "STAGED.COOLING.DISTRIBUTION.REFRIGERANT" : "STAGED.COOLING.DISTRIBUTION.HYDRONIC";
        circuits.Add(new EawDistributionCircuit(circuitId, circuitTech, EawTechnicalService.SpaceCooling, outputMedium, new[] { ci, co }, null, null,
            refrigerant ? EawThermalQualityClass.Other : EawThermalQualityClass.ChilledLowTemperature, null, authoringSource, SourceId,
            "Authoring topology is derived from the public Stage-D cooling preset; exact temperatures/pumps remain provider/EN-15316-3 enrichment."));
        connections.Add(Connection(prefix + ".CON.GEN-STATIC", output.Id, ci.Id, EawTechnicalService.SpaceCooling));

        foreach (var zid in zoneIds)
        {
            var e = $"{prefix}.EM.{Safe(zid)}.STATIC";
            var ei = ThermalPort(e + ".IN", e, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceCooling, outputMedium);
            var tech = preset switch
            {
                "AIR_COOLED_ROOM_COMPRESSION" => "STAGED.COOLING.EMISSION.DIRECT_EXPANSION",
                "ABSORPTION_ACTIVATED_SLAB" => "STAGED.COOLING.EMISSION.ACTIVATED_SLAB",
                "RLT_PLUS_FANCOIL_COMPRESSION" => "STAGED.COOLING.EMISSION.FAN_COIL",
                _ => "STAGED.COOLING.EMISSION.UNRESOLVED_CHILLED_WATER_TERMINAL",
            };
            emissions.Add(new EawEmissionSystem(e, tech, EawTechnicalService.SpaceCooling,
                refrigerant ? EawEmissionSupplyMode.RefrigerantCircuit : EawEmissionSupplyMode.Circuit, new[] { ei }, SourceId,
                "Terminal identity is retained only when the public preset states it; otherwise the installed chilled-water terminal remains unresolved pending explicit Emission authoring."));
            assignments.Add(new EawZoneEmissionAssignment(new ZoneId(zid), e, EawTechnicalService.SpaceCooling, EawEmissionAllocationMode.FullService, 1.0, null, SourceId));
            connections.Add(Connection($"{prefix}.CON.EM.{Safe(zid)}.STATIC", co.Id, ei.Id, EawTechnicalService.SpaceCooling));
        }

        var circuitIds = new List<string> { circuitId };
        if (combinedRlt)
        {
            var air = prefix + ".CIR.RLT-AIR";
            var ai = ThermalPort(air + ".IN", air, EawEnergyPortDirection.Input, EawEnergyPortRole.SourceEnergy, EawTechnicalService.AirCooling, EawTransferMedium.Air);
            var ao = ThermalPort(air + ".OUT", air, EawEnergyPortDirection.Output, EawEnergyPortRole.UsefulService, EawTechnicalService.AirCooling, EawTransferMedium.Air);
            circuits.Add(new EawDistributionCircuit(air, "STAGED.COOLING.DISTRIBUTION.RLT_AIR", EawTechnicalService.AirCooling, EawTransferMedium.Air,
                new[] { ai, ao }, null, null, EawThermalQualityClass.AirSide, null, authoringSource, SourceId,
                "RLT air branch is explicit; water/refrigerant-to-air coil transfer remains a future TransferUnit seam and is intentionally not fabricated."));
            circuitIds.Add(air);
            foreach (var zid in zoneIds)
            {
                var e = $"{prefix}.EM.{Safe(zid)}.RLT";
                var ei = ThermalPort(e + ".IN", e, EawEnergyPortDirection.Input, EawEnergyPortRole.UsefulService, EawTechnicalService.AirCooling, EawTransferMedium.Air);
                emissions.Add(new EawEmissionSystem(e, "STAGED.COOLING.EMISSION.RLT_AIR", EawTechnicalService.AirCooling, EawEmissionSupplyMode.AirSystem, new[] { ei }, SourceId,
                    "Combined RLT+fan-coil preset owns an air-cooling emission branch."));
                assignments.Add(new EawZoneEmissionAssignment(new ZoneId(zid), e, EawTechnicalService.AirCooling, EawEmissionAllocationMode.Parallel, null, null, SourceId));
                connections.Add(Connection($"{prefix}.CON.EM.{Safe(zid)}.RLT", ao.Id, ei.Id, EawTechnicalService.AirCooling));
            }
            findings.Add(Info("EAW-TSA-121", "RLT_PLUS_FANCOIL_COMPRESSION retains a separate air-side branch. Its coil transfer is intentionally unresolved until the canonical TransferUnit contract is introduced."));
        }

        var dsp = prefix + ".DSP";
        dispatches.Add(new EawDispatchPolicy(dsp, EawDispatchMode.SingleGenerator,
            new[] { new EawDispatchServicePriority(EawTechnicalService.SpaceCooling, 1) },
            new[] { new EawGeneratorDispatchPriority(prefix + ".GEN", EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None), 1) },
            Array.Empty<EawDispatchConstraint>(), SourceId, "Single-generator authoring dispatch; detailed control is deferred."));
        plants.Add(new EawPlant(prefix + ".PLANT", "STAGED.COOLING.PLANT", EawTechnicalService.SpaceCooling | (combinedRlt ? EawTechnicalService.AirCooling : EawTechnicalService.None),
            new[] { prefix + ".GEN" }, Array.Empty<string>(), circuitIds, dsp, SourceId,
            $"Plant ownership derives from one resolved Stage-G authoring source '{authoringSource}' and preset '{preset}'."));
        findings.Add(Info("EAW-TSA-120", $"Authoring-only canonical Cooling topology added for preset '{preset}' and zones [{string.Join(",", zoneIds)}] because the current H5058 numerical applicability route did not materialize this authored branch."));
    }

    private static EawEnergyPort EnergyInput(string id, string owner, string carrier, EawTechnicalService services)
    {
        var (domain, medium) = carrier switch
        {
            "ELECTRICITY" => (EawEnergyDomain.Electrical, EawTransferMedium.Electricity),
            "DISTRICT_HEAT" or "DISTRICT_HEAT_RENEWABLE" or "DISTRICT_COOLING" => (EawEnergyDomain.DistrictThermal, EawTransferMedium.DistrictFluid),
            "NATURAL_GAS" or "HEATING_OIL" or "LOG_WOOD" or "BIOMASS" or "WOOD_CHIPS" => (EawEnergyDomain.Fuel, EawTransferMedium.Fuel),
            _ => (EawEnergyDomain.Other, EawTransferMedium.Other),
        };
        return new EawEnergyPort(id, owner, EawEnergyPortDirection.Input, domain, EawEnergyPortRole.SourceEnergy, services, medium, carrier, EawThermalQualityClass.Unspecified, SourceId);
    }

    private static EawEnergyPort ThermalPort(string id, string owner, EawEnergyPortDirection direction, EawEnergyPortRole role,
        EawTechnicalService services, EawTransferMedium medium) =>
        new(id, owner, direction, EawEnergyDomain.Thermal, role, services, medium, null, EawThermalQualityClass.Unspecified, SourceId);

    private static EawSystemConnection Connection(string id, string from, string to, EawTechnicalService services) =>
        new(id, from, to, services, SourceId, "Stage-G authoring ownership connection.");

    private static EawTechnicalSystemAuthoringFinding Info(string code, string message) =>
        new(code, EawTechnicalSystemAuthoringFindingSeverity.Information, message, SourceId);

    private static string Safe(string value)
    {
        var chars = value.Select(c => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '_').ToArray();
        var s = new string(chars);
        while (s.Contains("__", StringComparison.Ordinal)) s = s.Replace("__", "_", StringComparison.Ordinal);
        return s.Trim('_');
    }
}
