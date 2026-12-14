#if !GRASSHOPPER_STUBS
using Rhino.Geometry;
using IVANCALC.BuildingCreator.Rhino;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Viewport-only geometry cache keyed by BuildingCreator ModelId. The analytical BuildingModelSnapshot
/// remains Rhino-independent; downstream viewers recover preview geometry by stable IDs instead of user-maintained parallel lists.
/// </summary>
internal static class EawModelGeometryRegistry
{
    internal sealed record Snapshot(
        IReadOnlyDictionary<string, Brep> Zones,
        IReadOnlyDictionary<string, Brep> Surfaces,
        IReadOnlyDictionary<string, Brep> Boundaries,
        IReadOnlyDictionary<string, Brep> Openings,
        IReadOnlyList<SolarSurfaceTarget> SolarTargets, IReadOnlyDictionary<string,Vector3d> Normals, double ModelToMetres, double GapMetres, double ToleranceModel);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Snapshot> ByModelId = new(StringComparer.Ordinal);
    private const int MaximumModels = 24;

    public static void Register(RhinoBuildingCreatorResult result, double modelToMetres, double gapMetres, double toleranceModel)
    {
        var modelId = result.Model.ModelId;
        if (string.IsNullOrWhiteSpace(modelId)) return;
        var snapshot = new Snapshot(
            result.ZoneGeometry.ToDictionary(x => x.Key, x => x.Value.DuplicateBrep(), StringComparer.Ordinal),
            result.SurfaceElementGeometry.ToDictionary(x => x.Key, x => x.Value.DuplicateBrep(), StringComparer.Ordinal),
            result.BoundaryGeometry, result.OpeningGeometry, result.SolarTargets, result.BoundaryOutwardNormals, modelToMetres, gapMetres, toleranceModel);
        lock (Gate)
        {
            ByModelId[modelId] = snapshot;
            if (ByModelId.Count > MaximumModels)
                foreach (var key in ByModelId.Keys.Take(ByModelId.Count - MaximumModels).ToArray()) ByModelId.Remove(key);
        }
    }

    public static void Alias(string modelId, Snapshot snapshot)
    {
        lock(Gate)
        {
            ByModelId[modelId]=snapshot;
            if(ByModelId.Count>MaximumModels)
                foreach(var key in ByModelId.Keys.Take(ByModelId.Count-MaximumModels).ToArray())ByModelId.Remove(key);
        }
    }

    public static bool TryGet(string modelId, out Snapshot snapshot)
    {
        lock (Gate) return ByModelId.TryGetValue(modelId, out snapshot!);
    }
}
#endif
