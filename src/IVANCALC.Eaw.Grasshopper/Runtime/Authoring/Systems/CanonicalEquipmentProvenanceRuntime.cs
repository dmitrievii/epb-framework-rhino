using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 5F: independently resolve canonical equipment anchors from the already frozen
/// Stage-G source graph. An author-assigned EquipmentNodeId is NOT evidence by itself.
/// Current provable hardware identity is limited to explicit Stage4C3 pumps and
/// uniquely named generators in a frozen universal-generation plant. RLT fans,
/// normative component rows and aggregate device counts remain unverified.
/// This audit is read-only and makes no H505x/ISO52016 postings.
/// </summary>
public static class CanonicalEquipmentProvenanceRuntime
{
    public const string PumpPrefix = "HYDRAULIC_PUMP:";
    public const string GeneratorPrefix = "HEAT_GENERATOR:";
    public const string Boundary = "FROZEN_EQUIPMENT_GRAPH_ANCHOR_ONLY; NO_INFERRED_FANS; NO_AGGREGATE_IDENTITY; NO_H505X_POSTING";

    public sealed record GraphAnchor(string EquipmentNodeId, string DeviceId, string Owner,
        IReadOnlyList<string> ZoneIds, string Source);
    public sealed record DeviceEvidence(string DeviceId, string EquipmentNodeId, string Owner,
        string Status, string Source, bool HasH505xNativeBinding);
    public sealed record Result(string Status, IReadOnlyList<GraphAnchor> SourceGraph,
        IReadOnlyList<DeviceEvidence> Devices, int VerifiedNativeBindings,
        int UnverifiedNativeBindings, string Boundary);

    /// <summary>Only graph-anchored source components may be promoted by the Stage5E
    /// Zone Manager inventory to a device-level H505x matching claim. Older Stage5D
    /// direct bindings remain independently reported as legacy/unverified.</summary>
    public static Result RequireNativeBindingsGraphAnchored(EawBuildingSystems? systems)
    {
        var audit = Audit(systems);
        Require(audit.UnverifiedNativeBindings == 0, "011",
            "H505x exclusive device binding has no independently resolved frozen equipment node; " +
            "replace the author-only node with HYDRAULIC_PUMP:<actual PumpDeviceId> " +
            "or HEAT_GENERATOR:<actual Generator.Id> and provide matching owner/zones");
        return audit;
    }

    private static void Require(bool good, string id, string message)
    {
        if (!good) throw new InvalidOperationException($"EN3-5F-{id}: {message}");
    }

    public static Result Audit(EawBuildingSystems? systems)
    {
        var declarations = systems?.PhysicalDeviceNodes ?? Array.Empty<EawERealDevice>();
        FrozenTopologyHeatBasisRuntime.ValidateTopology(declarations);
        if (systems is null) return new Result("NO_FROZEN_SYSTEMS", Array.Empty<GraphAnchor>(),
            Array.Empty<DeviceEvidence>(), 0, 0, Boundary);
        var anchors = new List<GraphAnchor>();
        foreach (var link in systems.HourlySourceCouplingLinks)
        {
            link.Validate();
            Require(link.HeatingSystemIndex < systems.Heating.Count, "001",
                "hydraulic link references a missing frozen Heating System");
            if (link.SharedHydraulicNetwork is not { } net) continue;
            var zones = link.AllocationWeights.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Require(net.Branches.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(zones), "002", "hydraulic branches do not match source allocation zones");
            Require(!string.IsNullOrWhiteSpace(net.PumpDeviceId), "003",
                "pump source graph has no independent DeviceId");
            anchors.Add(new GraphAnchor(PumpPrefix + net.PumpDeviceId, net.PumpDeviceId,
                "DISTRIBUTION", zones, net.Source));
        }
        foreach (var heat in systems.Heating)
        {
            if (heat.Data?.ResolvedGenerationPlant is not { } plant) continue;
            var zones = heat.Data.ZoneIds.Select(z => z.Value)
                .Distinct(StringComparer.Ordinal).OrderBy(z => z, StringComparer.Ordinal).ToArray();
            foreach (var generator in plant.Generators)
            {
                Require(!string.IsNullOrWhiteSpace(generator.Id), "004",
                    "resolved universal generation graph contains unnamed equipment");
                anchors.Add(new GraphAnchor(GeneratorPrefix + generator.Id, generator.Id,
                    "GENERATION", zones, generator.Provenance));
            }
        }
        // Multiple service references to an identical physical generator are possible, but
        // they MUST be reconciled as a single graph node with explicit consistent identity.
        var grouped = anchors.GroupBy(x => x.EquipmentNodeId, StringComparer.Ordinal).ToArray();
        foreach (var group in grouped)
        {
            Require(group.All(x => x.DeviceId == group.First().DeviceId &&
                x.Owner == group.First().Owner), "005",
                "one canonical equipment node has conflicting owners or device identifiers");
            Require(group.Count() == 1 || group.Key.StartsWith(GeneratorPrefix, StringComparison.Ordinal),
                "006", "one physical pump is claimed by more than one hydraulic circuit");
        }
        var canonical = grouped.Select(g => new GraphAnchor(g.Key, g.First().DeviceId,
            g.First().Owner, g.SelectMany(x => x.ZoneIds).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            string.Join(";", g.Select(x => x.Source).Distinct(StringComparer.Ordinal))))
            .OrderBy(x => x.EquipmentNodeId, StringComparer.Ordinal).ToArray();
        var byNode = canonical.ToDictionary(x => x.EquipmentNodeId, StringComparer.Ordinal);
        var evidence = new List<DeviceEvidence>();
        foreach (var d in declarations)
        {
            var canonicalPrefix = d.EquipmentNodeId.StartsWith(PumpPrefix, StringComparison.Ordinal) ||
                d.EquipmentNodeId.StartsWith(GeneratorPrefix, StringComparison.Ordinal);
            if (!byNode.TryGetValue(d.EquipmentNodeId, out var node))
            {
                Require(!canonicalPrefix, "007",
                    $"declared canonical graph node '{d.EquipmentNodeId}' absent from frozen system topology");
                evidence.Add(new DeviceEvidence(d.DeviceId, d.EquipmentNodeId, d.Owner,
                    "AUTHOR_DECLARATION_NOT_GRAPH_ANCHORED", d.Source, d.HasNativeBinding));
                continue;
            }
            Require(node.DeviceId == d.DeviceId && node.Owner == d.Owner, "008",
                $"independent equipment graph identity/owner differs: {d.DeviceId}");
            Require(d.UnitCount == 1, "009", "one source graph anchor cannot prove a multi-unit aggregate");
            Require(node.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(d.ZoneIds), "010",
                "source graph service-zone set differs from author-declared equipment");
            evidence.Add(new DeviceEvidence(d.DeviceId, d.EquipmentNodeId, d.Owner,
                "FROZEN_SOURCE_GRAPH_ANCHORED", node.Source, d.HasNativeBinding));
        }
        int verified = evidence.Count(x => x.HasH505xNativeBinding && x.Status == "FROZEN_SOURCE_GRAPH_ANCHORED");
        int unverified = evidence.Count(x => x.HasH505xNativeBinding && x.Status != "FROZEN_SOURCE_GRAPH_ANCHORED");
        var status = declarations.Count == 0 ? "NO_AUTHOR_DECLARED_DEVICES" :
            evidence.All(x => x.Status == "FROZEN_SOURCE_GRAPH_ANCHORED") ?
            "ALL_DECLARED_DEVICES_GRAPH_ANCHORED_WITHIN_SUPPORTED_TYPES" :
            "PARTIAL_EQUIPMENT_PROVENANCE_NO_GLOBAL_NATIVE_CLOSURE";
        return new Result(status, canonical, evidence.AsReadOnly(), verified, unverified, Boundary);
    }
}
