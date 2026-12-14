namespace IVANCALC.Epb.Core.Graph;

/// <summary>Pure dependency graph for EPB calculation nodes. Execution semantics remain profile/standard owned.</summary>
public sealed class EpbCalculationGraph
{
    private readonly Dictionary<string, HashSet<string>> _dependencies = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> NodeIds => _dependencies.Keys;

    public void AddNode(string nodeId, IEnumerable<string>? dependsOn = null)
    {
        if (string.IsNullOrWhiteSpace(nodeId)) throw new ArgumentException("Node id is required.", nameof(nodeId));
        if (_dependencies.ContainsKey(nodeId)) throw new InvalidOperationException($"Node '{nodeId}' already exists.");
        _dependencies[nodeId] = dependsOn is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(dependsOn, StringComparer.Ordinal);
    }

    public IReadOnlyList<string> TopologicalOrder()
    {
        foreach (var (node, deps) in _dependencies)
            foreach (var dep in deps)
                if (!_dependencies.ContainsKey(dep))
                    throw new InvalidOperationException($"Node '{node}' depends on unknown node '{dep}'.");

        var indegree = _dependencies.ToDictionary(kv => kv.Key, kv => kv.Value.Count, StringComparer.Ordinal);
        var reverse = _dependencies.Keys.ToDictionary(k => k, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var (node, deps) in _dependencies)
            foreach (var dep in deps) reverse[dep].Add(node);

        var ready = new SortedSet<string>(indegree.Where(x => x.Value == 0).Select(x => x.Key), StringComparer.Ordinal);
        var result = new List<string>(_dependencies.Count);
        while (ready.Count > 0)
        {
            var current = ready.Min!;
            ready.Remove(current);
            result.Add(current);
            foreach (var dependent in reverse[current].OrderBy(x => x, StringComparer.Ordinal))
                if (--indegree[dependent] == 0) ready.Add(dependent);
        }
        if (result.Count != _dependencies.Count)
            throw new InvalidOperationException("EPB calculation graph contains a dependency cycle.");
        return result;
    }
}
