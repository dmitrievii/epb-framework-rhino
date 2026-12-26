using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

public enum EawPhysicalNodeKind
{
    Circuit,
    GeneratorUnit,
    StorageUnit,
}

public enum EawOwnershipState
{
    Unowned,
    ExplicitSinglePlant,
    AmbiguousMultiplePlants,
}

public enum EawResolvedPathState
{
    Complete,
    IncompletePhysicalPath,
    UnresolvedOwnership,
    AmbiguousOwnership,
    InvalidTopology,
}

public enum EawTopologyResolutionSeverity
{
    Information,
    Warning,
    Error,
}

public sealed record EawTopologyResolutionFinding(
    string Code,
    EawTopologyResolutionSeverity Severity,
    string Message,
    string? ZoneId = null,
    string? NodeId = null,
    string? SourceId = null);

/// <summary>
/// Resolved ownership of a plant-owned physical node. Emissions are deliberately excluded: their
/// ownership is zone/service assignment, not Plant membership.
/// </summary>
public sealed record EawResolvedNodeOwnership(
    string NodeId,
    EawPhysicalNodeKind NodeKind,
    IReadOnlyList<string> PlantIds,
    EawOwnershipState State);

/// <summary>
/// One resolved zone/service/emission branch. A branch may reach multiple generators through one Plant
/// (parallel/bivalent generation) without losing the physical identity of any generator.
/// </summary>
public sealed record EawResolvedTechnicalServicePath(
    ZoneId ZoneId,
    EawTechnicalService Service,
    string EmissionId,
    IReadOnlyList<string> CircuitIds,
    IReadOnlyList<string> StorageUnitIds,
    IReadOnlyList<string> GeneratorUnitIds,
    IReadOnlyList<string> PlantIds,
    IReadOnlyList<string> ConnectionIds,
    EawResolvedPathState State)
{
    public bool IsComplete => State == EawResolvedPathState.Complete;
}

/// <summary>Plant scope derived from explicit Plant membership plus resolved downstream zone paths.</summary>
public sealed record EawResolvedPlantScope(
    string PlantId,
    EawTechnicalService Services,
    IReadOnlyList<ZoneId> ZoneIds,
    IReadOnlyList<string> EmissionIds,
    IReadOnlyList<string> CircuitIds,
    IReadOnlyList<string> GeneratorUnitIds,
    IReadOnlyList<string> StorageUnitIds,
    string? DispatchPolicyId)
{
    public bool IsSharedAcrossZones => ZoneIds.Distinct().Skip(1).Any();
}

public sealed record EawTechnicalSystemTopologyResolution(
    EawTechnicalSystemModel Model,
    EawTechnicalSystemValidationResult StructuralValidation,
    IReadOnlyList<EawResolvedNodeOwnership> Ownership,
    IReadOnlyList<EawResolvedTechnicalServicePath> Paths,
    IReadOnlyList<EawResolvedPlantScope> Plants,
    IReadOnlyList<EawTopologyResolutionFinding> Findings)
{
    public bool HasConditionedAssignments => Paths.Count > 0;
    public bool AllConditionedPathsComplete => Paths.All(x => x.IsComplete);
    public bool HasErrors => Findings.Any(x => x.Severity == EawTopologyResolutionSeverity.Error);
    public bool IsTopologicallyResolved => StructuralValidation.IsValid && !HasErrors && AllConditionedPathsComplete;
    public bool IsCalculationReady => HasConditionedAssignments && IsTopologicallyResolved;

    public bool IsHeated(ZoneId zoneId) =>
        Paths.Any(x => x.ZoneId == zoneId && x.Service is EawTechnicalService.SpaceHeating or EawTechnicalService.AirHeating);

    public bool IsCooled(ZoneId zoneId) =>
        Paths.Any(x => x.ZoneId == zoneId && x.Service is EawTechnicalService.SpaceCooling or EawTechnicalService.AirCooling);
}

/// <summary>
/// Phase 7.23.2 provider-neutral topology resolver.
///
/// Rules:
/// - Zone ownership terminates at explicit zone/emission assignments.
/// - Circuits, generator units and storage units are owned by Plant membership only.
/// - Shared plants are never inferred from technology, carrier, temperature or source-note similarity.
/// - Physical service paths are traversed from emission inputs upstream through explicit port connections.
/// - A conditioned branch is complete only when it reaches at least one generator and all participating
///   plant-owned nodes resolve to exactly one common Plant.
/// - Dispatch is control metadata and never creates a missing physical connection.
/// </summary>
public static class EawTechnicalSystemTopologyResolver
{
    public const string SchemaVersion = "7.23.2-topology-resolver-1";

    public static EawTechnicalSystemTopologyResolution Resolve(EawTechnicalSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var structural = EawTechnicalSystemValidator.Validate(model);
        var findings = new List<EawTopologyResolutionFinding>();

        var emissions = UniqueMap(model.Emissions, x => x.Id);
        var circuits = UniqueMap(model.Circuits, x => x.Id);
        var generators = UniqueMap(model.GeneratorUnits, x => x.Id);
        var storages = UniqueMap(model.StorageUnits, x => x.Id);
        var plants = UniqueMap(model.Plants, x => x.Id);
        var dispatches = UniqueMap(model.DispatchPolicies, x => x.Id);

        var ports = model.Emissions.SelectMany(x => x.Ports)
            .Concat(model.Circuits.SelectMany(x => x.Ports))
            .Concat(model.GeneratorUnits.SelectMany(x => x.Ports))
            .Concat(model.StorageUnits.SelectMany(x => x.Ports))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single(), StringComparer.Ordinal);

        var incomingByPort = model.Connections
            .Where(x => ports.ContainsKey(x.FromPortId) && ports.ContainsKey(x.ToPortId))
            .GroupBy(x => x.ToPortId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<EawSystemConnection>)g.ToArray(), StringComparer.Ordinal);

        var membership = BuildMembership(model.Plants);
        var ownership = new List<EawResolvedNodeOwnership>();
        foreach (var circuit in model.Circuits)
            ownership.Add(ResolveOwnership(circuit.Id, EawPhysicalNodeKind.Circuit));
        foreach (var generator in model.GeneratorUnits)
            ownership.Add(ResolveOwnership(generator.Id, EawPhysicalNodeKind.GeneratorUnit));
        foreach (var storage in model.StorageUnits)
            ownership.Add(ResolveOwnership(storage.Id, EawPhysicalNodeKind.StorageUnit));

        // Cross-kind collisions are invalid authoring, not an exception from the resolver.
        // Keep one representative for diagnostic traversal only; structural admission stays blocked.
        var ownershipByNode = ownership.GroupBy(x => x.NodeId, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
        foreach (var collision in ownership.GroupBy(x => x.NodeId, StringComparer.Ordinal).Where(x => x.Count() > 1))
            Add("EAW-TSR-001", EawTopologyResolutionSeverity.Error,
                $"Physical ID '{collision.Key}' is reused across node kinds ({string.Join(", ", collision.Select(x => x.NodeKind))}).",
                nodeId: collision.Key);

        // Plant membership is authoritative and fail-closed when one physical node is claimed by several plants.
        foreach (var item in ownership)
        {
            if (item.State == EawOwnershipState.AmbiguousMultiplePlants)
            {
                Add("EAW-TSR-010", EawTopologyResolutionSeverity.Error,
                    $"{item.NodeKind} '{item.NodeId}' is owned by multiple Plants ({string.Join(", ", item.PlantIds)}). Shared physical ownership must be authored as one Plant, not duplicated memberships.",
                    nodeId: item.NodeId);
            }
        }

        // Plant service/membership and dispatch containment checks.
        foreach (var plant in model.Plants)
        {
            foreach (var id in plant.GeneratorUnitIds)
            {
                if (generators.TryGetValue(id, out var generator) && (plant.Services & generator.Services) == EawTechnicalService.None)
                    Add("EAW-TSR-011", EawTopologyResolutionSeverity.Error,
                        $"Plant '{plant.Id}' and generator '{id}' have no common declared service.", nodeId: id, sourceId: plant.SourceId);
            }
            foreach (var id in plant.CircuitIds)
            {
                if (circuits.TryGetValue(id, out var circuit) && (plant.Services & circuit.Services) == EawTechnicalService.None)
                    Add("EAW-TSR-012", EawTopologyResolutionSeverity.Error,
                        $"Plant '{plant.Id}' and circuit '{id}' have no common declared service.", nodeId: id, sourceId: plant.SourceId);
            }
            foreach (var id in plant.StorageUnitIds)
            {
                if (storages.TryGetValue(id, out var storage) && (plant.Services & storage.Services) == EawTechnicalService.None)
                    Add("EAW-TSR-013", EawTopologyResolutionSeverity.Error,
                        $"Plant '{plant.Id}' and storage '{id}' have no common declared service.", nodeId: id, sourceId: plant.SourceId);
            }

            if (plant.DispatchPolicyId is { Length: > 0 } dispatchId && dispatches.TryGetValue(dispatchId, out var dispatch))
            {
                var members = plant.GeneratorUnitIds.ToHashSet(StringComparer.Ordinal);
                foreach (var item in dispatch.GeneratorPriorities)
                {
                    if (!members.Contains(item.GeneratorUnitId))
                        Add("EAW-TSR-014", EawTopologyResolutionSeverity.Error,
                            $"Dispatch '{dispatchId}' of Plant '{plant.Id}' references generator '{item.GeneratorUnitId}' that is not a member of that Plant.",
                            nodeId: item.GeneratorUnitId, sourceId: dispatch.SourceId);
                }
            }
        }

        // A physical connection between Plant-owned nodes must stay inside one explicitly authored Plant.
        foreach (var connection in model.Connections)
        {
            if (!ports.TryGetValue(connection.FromPortId, out var from) || !ports.TryGetValue(connection.ToPortId, out var to)) continue;
            var fromPlants = PlantIdsForPhysicalOwner(from.OwnerId);
            var toPlants = PlantIdsForPhysicalOwner(to.OwnerId);
            if (fromPlants.Count == 1 && toPlants.Count == 1 && !string.Equals(fromPlants[0], toPlants[0], StringComparison.Ordinal))
            {
                Add("EAW-TSR-015", EawTopologyResolutionSeverity.Error,
                    $"Connection '{connection.Id}' crosses Plant ownership '{fromPlants[0]}' -> '{toPlants[0]}' without an explicit transfer/interface node.",
                    nodeId: from.OwnerId, sourceId: connection.SourceId);
            }
        }

        var resolvedPaths = new List<EawResolvedTechnicalServicePath>();
        foreach (var assignment in model.ZoneEmissionAssignments)
        {
            var acc = new PathAccumulator(assignment.ZoneId, assignment.Service, assignment.EmissionId);
            if (!emissions.TryGetValue(assignment.EmissionId, out var emission))
            {
                acc.InvalidTopology = true;
                Add("EAW-TSR-020", EawTopologyResolutionSeverity.Error,
                    $"Zone '{assignment.ZoneId}' cannot resolve missing emission '{assignment.EmissionId}'.", assignment.ZoneId.Value, assignment.EmissionId, assignment.SourceId);
                resolvedPaths.Add(acc.ToResolved());
                continue;
            }

            var matchingInputs = emission.Ports
                .Where(x => x.Direction == EawEnergyPortDirection.Input && ServiceMatches(x.Services, assignment.Service))
                .ToArray();
            if (matchingInputs.Length == 0)
            {
                acc.InvalidTopology = true;
                Add("EAW-TSR-021", EawTopologyResolutionSeverity.Error,
                    $"Emission '{emission.Id}' has no input port for assigned service '{assignment.Service}'.",
                    assignment.ZoneId.Value, emission.Id, emission.SourceId);
            }
            else
            {
                foreach (var input in matchingInputs)
                    FollowIncoming(input.Id, assignment.Service, acc, new HashSet<string>(StringComparer.Ordinal));
            }

            FinalizePath(acc, emission, assignment);
            resolvedPaths.Add(acc.ToResolved());
        }

        // Orphan physical inventory remains legal because later standards may connect it, but it is fail-visible.
        var pathPhysicalNodes = resolvedPaths.SelectMany(x => x.CircuitIds.Concat(x.StorageUnitIds).Concat(x.GeneratorUnitIds)).ToHashSet(StringComparer.Ordinal);
        foreach (var item in ownership)
        {
            if (!pathPhysicalNodes.Contains(item.NodeId))
                Add("EAW-TSR-060", EawTopologyResolutionSeverity.Information,
                    $"{item.NodeKind} '{item.NodeId}' is not part of any resolved zone/emission service path. It is retained as unconsumed physical inventory.",
                    nodeId: item.NodeId);
        }

        var plantScopes = model.Plants.Select(plant =>
        {
            var matched = resolvedPaths.Where(path => path.PlantIds.Contains(plant.Id, StringComparer.Ordinal)).ToArray();
            return new EawResolvedPlantScope(
                plant.Id,
                plant.Services,
                matched.Select(x => x.ZoneId).Distinct().OrderBy(x => x.Value, StringComparer.Ordinal).ToArray(),
                matched.Select(x => x.EmissionId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                plant.CircuitIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                plant.GeneratorUnitIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                plant.StorageUnitIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                plant.DispatchPolicyId);
        }).ToArray();

        return new EawTechnicalSystemTopologyResolution(model, structural, ownership, resolvedPaths, plantScopes, findings);

        EawResolvedNodeOwnership ResolveOwnership(string nodeId, EawPhysicalNodeKind kind)
        {
            var plantIds = membership.TryGetValue(nodeId, out var ids)
                ? ids.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray()
                : Array.Empty<string>();
            var state = plantIds.Length switch
            {
                0 => EawOwnershipState.Unowned,
                1 => EawOwnershipState.ExplicitSinglePlant,
                _ => EawOwnershipState.AmbiguousMultiplePlants,
            };
            return new EawResolvedNodeOwnership(nodeId, kind, plantIds, state);
        }

        IReadOnlyList<string> PlantIdsForPhysicalOwner(string ownerId)
        {
            return ownershipByNode.TryGetValue(ownerId, out var item) ? item.PlantIds : Array.Empty<string>();
        }

        void FollowIncoming(string targetPortId, EawTechnicalService service, PathAccumulator acc, HashSet<string> stack)
        {
            if (!incomingByPort.TryGetValue(targetPortId, out var incoming) || incoming.Count == 0)
            {
                acc.UnfedPortIds.Add(targetPortId);
                return;
            }

            var serviceEdges=incoming.Where(edge=>ServiceMatches(edge.Services,service)).ToArray();
            if(serviceEdges.Length==0)
            {
                acc.UnfedPortIds.Add(targetPortId);
                return;
            }
            foreach (var edge in serviceEdges)
            {
                if (!ports.TryGetValue(edge.FromPortId, out var sourcePort))
                {
                    acc.InvalidTopology = true;
                    continue;
                }
                acc.ConnectionIds.Add(edge.Id);
                TraverseOwner(sourcePort.OwnerId, service, acc, stack);
            }
        }

        void TraverseOwner(string ownerId, EawTechnicalService service, PathAccumulator acc, HashSet<string> stack)
        {
            var visitKey = $"{ownerId}|{service}";
            if (!stack.Add(visitKey))
            {
                acc.InvalidTopology = true;
                Add("EAW-TSR-030", EawTopologyResolutionSeverity.Error,
                    $"Cycle detected while resolving physical service path through '{ownerId}'.", acc.ZoneId.Value, ownerId);
                return;
            }

            try
            {
                if (generators.TryGetValue(ownerId, out var generator))
                {
                    acc.GeneratorIds.Add(generator.Id);
                    AccumulateOwnership(generator.Id, acc);
                    return; // external carrier/source connections are outside the current building-side graph.
                }

                if (circuits.TryGetValue(ownerId, out var circuit))
                {
                    acc.CircuitIds.Add(circuit.Id);
                    AccumulateOwnership(circuit.Id, acc);
                    TraverseNodeInputs(circuit.Ports, service, acc, stack);
                    return;
                }

                if (storages.TryGetValue(ownerId, out var storage))
                {
                    acc.StorageIds.Add(storage.Id);
                    AccumulateOwnership(storage.Id, acc);
                    TraverseNodeInputs(storage.Ports, service, acc, stack);
                    return;
                }

                if (emissions.ContainsKey(ownerId))
                {
                    acc.InvalidTopology = true;
                    Add("EAW-TSR-031", EawTopologyResolutionSeverity.Error,
                        $"Emission '{ownerId}' appears upstream of another emission. Emission-to-emission energy ownership is not a canonical service path.",
                        acc.ZoneId.Value, ownerId);
                    return;
                }

                acc.InvalidTopology = true;
                Add("EAW-TSR-032", EawTopologyResolutionSeverity.Error,
                    $"Port owner '{ownerId}' is not a known canonical physical node.", acc.ZoneId.Value, ownerId);
            }
            finally
            {
                stack.Remove(visitKey);
            }
        }

        void TraverseNodeInputs(IReadOnlyList<EawEnergyPort> nodePorts, EawTechnicalService service, PathAccumulator acc, HashSet<string> stack)
        {
            var inputs = nodePorts.Where(x => x.Direction == EawEnergyPortDirection.Input && ServiceMatches(x.Services, service)).ToArray();
            if (inputs.Length == 0)
            {
                acc.InvalidTopology = true;
                return;
            }
            foreach (var input in inputs) FollowIncoming(input.Id, service, acc, stack);
        }

        void AccumulateOwnership(string nodeId, PathAccumulator acc)
        {
            if (!ownershipByNode.TryGetValue(nodeId, out var item)) return;
            if (item.State == EawOwnershipState.Unowned)
            {
                acc.HasUnresolvedOwnership = true;
                Add("EAW-TSR-040", EawTopologyResolutionSeverity.Warning,
                    $"Physical node '{nodeId}' on zone '{acc.ZoneId}' service '{acc.Service}' has no Plant ownership.",
                    acc.ZoneId.Value, nodeId);
            }
            else if (item.State == EawOwnershipState.AmbiguousMultiplePlants)
            {
                acc.HasAmbiguousOwnership = true;
            }
            foreach (var plantId in item.PlantIds) acc.PlantIds.Add(plantId);
        }

        void FinalizePath(PathAccumulator acc, EawEmissionSystem emission, EawZoneEmissionAssignment assignment)
        {
            if (acc.GeneratorIds.Count == 0)
            {
                Add("EAW-TSR-050", EawTopologyResolutionSeverity.Warning,
                    $"Zone '{assignment.ZoneId}' service '{assignment.Service}' emission '{emission.Id}' does not reach a generator through explicit physical connections.",
                    assignment.ZoneId.Value, emission.Id, assignment.SourceId);
            }
            if (acc.UnfedPortIds.Count > 0)
            {
                Add("EAW-TSR-051", EawTopologyResolutionSeverity.Warning,
                    $"Zone '{assignment.ZoneId}' service '{assignment.Service}' contains unresolved upstream port(s): {string.Join(", ", acc.UnfedPortIds.OrderBy(x => x, StringComparer.Ordinal))}.",
                    assignment.ZoneId.Value, emission.Id, assignment.SourceId);
            }
            if (acc.PlantIds.Count > 1)
            {
                acc.HasAmbiguousOwnership = true;
                Add("EAW-TSR-052", EawTopologyResolutionSeverity.Error,
                    $"Zone '{assignment.ZoneId}' service '{assignment.Service}' traverses multiple Plants ({string.Join(", ", acc.PlantIds.OrderBy(x => x, StringComparer.Ordinal))}) without an explicit inter-plant transfer node.",
                    assignment.ZoneId.Value, emission.Id, assignment.SourceId);
            }

            // A complete local/direct branch also requires explicit Plant membership of its generator.
            if (acc.GeneratorIds.Count > 0 && acc.PlantIds.Count == 0)
                acc.HasUnresolvedOwnership = true;
        }

        void Add(string code, EawTopologyResolutionSeverity severity, string message, string? zoneId = null, string? nodeId = null, string? sourceId = null) =>
            findings.Add(new EawTopologyResolutionFinding(code, severity, message, zoneId, nodeId, sourceId));
    }

    private static Dictionary<string, List<string>> BuildMembership(IEnumerable<EawPlant> plants)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var plant in plants)
        {
            foreach (var id in plant.GeneratorUnitIds.Concat(plant.StorageUnitIds).Concat(plant.CircuitIds))
            {
                if (!result.TryGetValue(id, out var owners)) result[id] = owners = new List<string>();
                owners.Add(plant.Id);
            }
        }
        return result;
    }

    private static Dictionary<string, T> UniqueMap<T>(IEnumerable<T> values, Func<T, string> id)
    {
        return values.GroupBy(id, StringComparer.Ordinal)
            .Where(x => x.Count() == 1)
            .ToDictionary(x => x.Key, x => x.Single(), StringComparer.Ordinal);
    }

    private static bool ServiceMatches(EawTechnicalService declared, EawTechnicalService requested) =>
        requested == EawTechnicalService.None || (declared & requested) != EawTechnicalService.None;

    private sealed class PathAccumulator
    {
        public PathAccumulator(ZoneId zoneId, EawTechnicalService service, string emissionId)
        {
            ZoneId = zoneId;
            Service = service;
            EmissionId = emissionId;
        }

        public ZoneId ZoneId { get; }
        public EawTechnicalService Service { get; }
        public string EmissionId { get; }
        public HashSet<string> CircuitIds { get; } = new(StringComparer.Ordinal);
        public HashSet<string> StorageIds { get; } = new(StringComparer.Ordinal);
        public HashSet<string> GeneratorIds { get; } = new(StringComparer.Ordinal);
        public HashSet<string> PlantIds { get; } = new(StringComparer.Ordinal);
        public HashSet<string> ConnectionIds { get; } = new(StringComparer.Ordinal);
        public HashSet<string> UnfedPortIds { get; } = new(StringComparer.Ordinal);
        public bool InvalidTopology { get; set; }
        public bool HasUnresolvedOwnership { get; set; }
        public bool HasAmbiguousOwnership { get; set; }

        public EawResolvedTechnicalServicePath ToResolved()
        {
            var state = InvalidTopology
                ? EawResolvedPathState.InvalidTopology
                : HasAmbiguousOwnership
                    ? EawResolvedPathState.AmbiguousOwnership
                    : HasUnresolvedOwnership
                        ? EawResolvedPathState.UnresolvedOwnership
                        : GeneratorIds.Count == 0 || UnfedPortIds.Count > 0
                            ? EawResolvedPathState.IncompletePhysicalPath
                            : EawResolvedPathState.Complete;

            return new EawResolvedTechnicalServicePath(
                ZoneId,
                Service,
                EmissionId,
                CircuitIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                StorageIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                GeneratorIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                PlantIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                ConnectionIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                state);
        }
    }
}
