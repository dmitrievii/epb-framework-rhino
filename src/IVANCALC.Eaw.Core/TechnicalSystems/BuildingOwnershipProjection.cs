using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>
/// R7H1: read-only index over the EXISTING canonical graph. Not a second equipment registry.
/// Zone/service ownership comes only from emission assignments; plant equipment is building-owned.
/// No numerical admission or automatic routing is inferred from this view.
/// </summary>
public sealed record EawZoneEmitterView(
    string ZoneId, EawTechnicalService Service, string EmissionId,
    IReadOnlyList<string> CircuitIds, IReadOnlyList<string> GeneratorIds,
    IReadOnlyList<string> StorageIds, IReadOnlyList<string> PlantIds,
    EawResolvedPathState PathState);

public sealed record EawBuildingEquipmentView(
    string Id, string Kind, EawTechnicalService Services,
    IReadOnlyList<string> PlantIds, IReadOnlyList<string> ServedZoneIds,
    string SourceId)
{
    public string? BuildingId { get; init; }
}

public sealed record EawCircuitView(
    string Id, EawTechnicalService Services,
    double? DesignSupplyCelsius, double? DesignReturnCelsius,
    IReadOnlyList<string> ServedZoneIds, IReadOnlyList<string> GeneratorIds,
    IReadOnlyList<string> StorageIds, IReadOnlyList<string> PlantIds);

public sealed record EawOwnershipFinding(string Code, string Message, bool IsError);

public sealed record EawBuildingOwnershipView(
    string CanonicalSchemaVersion,
    IReadOnlyList<EawZoneEmitterView> ZoneEmitters,
    IReadOnlyList<EawBuildingEquipmentView> BuildingEquipment,
    IReadOnlyList<EawCircuitView> Circuits,
    IReadOnlyList<EawOwnershipFinding> Findings)
{
    public bool HasOwnershipConflicts => Findings.Any(x => x.IsError);
    public bool IsPureZoneSide(string emitterId) => ZoneEmitters.Any(x => x.EmissionId == emitterId)
        && BuildingEquipment.All(x => x.Id != emitterId);
}

public static class EawBuildingOwnershipProjection
{
    /// <summary>Projects canonical IDs; it never copies or changes physical equipment parameters.</summary>
    public static EawBuildingOwnershipView Resolve(EawTechnicalSystemTopologyResolution topology) => Resolve(topology, null);

    /// <summary>Bind the existing physical graph to the authoritative zone/building roster.</summary>
    public static EawBuildingOwnershipView Resolve(EawTechnicalSystemTopologyResolution topology,
        IReadOnlyDictionary<string,string>? buildingByZone)
    {
        ArgumentNullException.ThrowIfNull(topology);
        var model = topology.Model;
        var findings = new List<EawOwnershipFinding>();
        var roles = new Dictionary<string, string>(StringComparer.Ordinal);
        void Identity(string id, string kind)
        {
            if (roles.TryGetValue(id, out var other))
                findings.Add(new("EAW-R7H-OWN-001",
                    $"Physical ID '{id}' is reused as {other} and {kind}; one ID must refer to one physical object.", true));
            else roles.Add(id, kind);
        }
        foreach (var v in model.Emissions) Identity(v.Id, "Emitter");
        foreach (var v in model.Circuits) Identity(v.Id, "DistributionCircuit");
        foreach (var v in model.GeneratorUnits) Identity(v.Id, "Generator");
        foreach (var v in model.StorageUnits) Identity(v.Id, "Storage");
        foreach (var v in model.Plants) Identity(v.Id, "Plant");

        var terminalOwners = model.ZoneEmissionAssignments
            .GroupBy(x => x.EmissionId, StringComparer.Ordinal);
        foreach (var group in terminalOwners)
        {
            var zones = group.Select(x => x.ZoneId.Value).Distinct(StringComparer.Ordinal).ToArray();
            if (zones.Length > 1 && group.Any(x => x.Service is EawTechnicalService.SpaceHeating or EawTechnicalService.SpaceCooling))
                findings.Add(new("EAW-R7H-OWN-002",
                    $"Space-conditioning emitter '{group.Key}' is assigned to several zones ({string.Join(", ", zones)}). Give each zone-owned terminal a distinct physical ID.", true));
        }

        var zoneEmitters = topology.Paths
            .Select(p => new EawZoneEmitterView(p.ZoneId.Value, p.Service, p.EmissionId,
                Sorted(p.CircuitIds), Sorted(p.GeneratorUnitIds), Sorted(p.StorageUnitIds),
                Sorted(p.PlantIds), p.State))
            .OrderBy(x => x.ZoneId, StringComparer.Ordinal).ThenBy(x => x.EmissionId, StringComparer.Ordinal)
            .ThenBy(x => x.Service).ToArray();

        string[] Zones(Func<EawZoneEmitterView, bool> predicate) => zoneEmitters
            .Where(predicate).Select(x => x.ZoneId).Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        string[] Plants(string nodeId) => topology.Ownership
            .Where(x => x.NodeId == nodeId).SelectMany(x => x.PlantIds)
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        var equipment = new List<EawBuildingEquipmentView>();
        foreach (var c in model.Circuits)
            equipment.Add(new(c.Id, "DistributionCircuit", c.Services, Plants(c.Id),
                Zones(x => x.CircuitIds.Contains(c.Id, StringComparer.Ordinal)), c.SourceId));
        foreach (var g in model.GeneratorUnits)
            equipment.Add(new(g.Id, "Generator", g.Services, Plants(g.Id),
                Zones(x => x.GeneratorIds.Contains(g.Id, StringComparer.Ordinal)), g.SourceId));
        foreach (var s in model.StorageUnits)
            equipment.Add(new(s.Id, "Storage", s.Services, Plants(s.Id),
                Zones(x => x.StorageIds.Contains(s.Id, StringComparer.Ordinal)), s.SourceId));
        foreach (var plant in model.Plants)
            equipment.Add(new(plant.Id, "Plant", plant.Services, new[] { plant.Id },
                Zones(x => x.PlantIds.Contains(plant.Id, StringComparer.Ordinal)), plant.SourceId));

        if (buildingByZone is not null)
        {
            foreach (var zone in zoneEmitters.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal))
                if (!buildingByZone.TryGetValue(zone, out var building) || string.IsNullOrWhiteSpace(building))
                    findings.Add(new("EAW-REF9H-OWN-001", $"Zone '{zone}' has no declared building owner.", true));
            // Plant scope comes from all reachable terminals, not from an arbitrary zone.
            var plantZones = equipment.Where(x=>x.Kind=="Plant").GroupBy(x=>x.Id,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.SelectMany(p=>p.ServedZoneIds).ToArray(),StringComparer.Ordinal);
            for (int i=0;i<equipment.Count;i++)
            {
                var item=equipment[i];
                var served=item.ServedZoneIds.Concat(item.PlantIds.Where(plantZones.ContainsKey).SelectMany(id=>plantZones[id])).Distinct(StringComparer.Ordinal).ToArray();
                var buildings=Sorted(served.Where(buildingByZone.ContainsKey).Select(z=>buildingByZone[z]).Where(b=>!string.IsNullOrWhiteSpace(b)));
                if (buildings.Length>1)
                    findings.Add(new("EAW-REF9H-OWN-002", $"Equipment '{item.Id}' spans distinct buildings ({string.Join(", ",buildings)}); shared inter-building systems require an explicit boundary.", true));
                equipment[i]=item with {BuildingId=buildings.Length==1 && served.All(z=>buildingByZone.TryGetValue(z,out var b)&&b==buildings[0])?buildings[0]:null};
            }
        }

        var circuits = model.Circuits.Select(c =>
        {
            var paths = zoneEmitters.Where(x => x.CircuitIds.Contains(c.Id, StringComparer.Ordinal)).ToArray();
            return new EawCircuitView(c.Id, c.Services, c.DesignSupplyTemperatureCelsius,
                c.DesignReturnTemperatureCelsius,
                Sorted(paths.Select(x => x.ZoneId)), Sorted(paths.SelectMany(x => x.GeneratorIds)),
                Sorted(paths.SelectMany(x => x.StorageIds)), Plants(c.Id));
        }).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

        foreach (var plant in model.Plants)
        {
            if (plant.GeneratorUnitIds.Distinct(StringComparer.Ordinal).Count() > 1 &&
                string.IsNullOrWhiteSpace(plant.DispatchPolicyId))
                findings.Add(new("EAW-R7H-DISPATCH-010",
                    $"Plant '{plant.Id}' has multiple generators but no explicit dispatch/bivalence policy; responsibility must be authored before hourly plant execution.", false));
        }
        foreach (var circuit in model.Circuits)
        {
            if (circuit.DesignSupplyTemperatureCelsius is not { } supply ||
                circuit.DesignReturnTemperatureCelsius is not { } returnC) continue;
            if ((circuit.Services & EawTechnicalService.SpaceHeating) != 0 && supply <= returnC)
                findings.Add(new("EAW-R7H-TEMP-010", $"Heating circuit '{circuit.Id}' declares design supply {supply} C <= return {returnC} C.", true));
            if ((circuit.Services & EawTechnicalService.SpaceCooling) != 0 && supply >= returnC)
                findings.Add(new("EAW-R7H-TEMP-011", $"Cooling circuit '{circuit.Id}' declares design supply {supply} C >= return {returnC} C.", true));
        }
        foreach (var issue in topology.Findings.Where(x => x.Severity == EawTopologyResolutionSeverity.Error))
            findings.Add(new("EAW-R7H-TOPOLOGY", issue.Message, true));
        return new(model.SchemaVersion, zoneEmitters,
            equipment.OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray(),
            circuits, findings);
    }

    private static string[] Sorted(IEnumerable<string> ids) => ids.Distinct(StringComparer.Ordinal)
        .OrderBy(x => x, StringComparer.Ordinal).ToArray();
}
