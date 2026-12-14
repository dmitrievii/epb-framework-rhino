using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
namespace IVANCALC.Eaw.Grasshopper.Runtime;
public sealed record UnconditionedBoundary(string GeometryRevision, double HeatingFactor, double CoolingFactor, string Source);
public sealed record MassDeclaration(string GeometryRevision, ConstructionMassClass MassClass, string Source);
/// <summary>Explicit AT monthly declarations. No default changes to legacy adiabatic or hourly models.</summary>
public sealed record EnvelopeDeclarations(string ModelId, Dictionary<string, UnconditionedBoundary> Boundaries, Dictionary<string, MassDeclaration> MassClasses)
{
    public bool IsEmpty => Boundaries.Count == 0 && MassClasses.Count == 0;
    public void Validate(BuildingModelSnapshot model)
    {
        if (IsEmpty) return;
        if (!string.Equals(ModelId, model.ModelId, StringComparison.Ordinal)) throw new InvalidOperationException("AT envelope declarations belong to a different Building Model.");
        foreach (var (id, value) in Boundaries)
        {
            var b = model.Boundaries.SingleOrDefault(x => x.BoundaryId == id);
            if (b is null || b.Condition != BoundaryConditionKind.InteriorUnmodelledSpace || b.GeometryRevision != value.GeometryRevision || !string.IsNullOrEmpty(b.PairId) || !string.IsNullOrEmpty(b.AdjacentZoneId) || !string.IsNullOrEmpty(b.AdjacentBuildingId) || !(b.NetOpaqueAreaM2 > 0) || b.OpeningAreaM2 > 1e-9 || b.OpeningIds.Count > 0 || model.Openings.Any(o => o.HostBoundaryId == id))
                throw new InvalidOperationException($"Boundary '{id}' is stale or not an unpaired opaque unmodelled-space boundary.");
            if (!double.IsFinite(value.HeatingFactor) || value.HeatingFactor < 0 || value.HeatingFactor > 1 || !double.IsFinite(value.CoolingFactor) || value.CoolingFactor < 0 || value.CoolingFactor > 1 || string.IsNullOrWhiteSpace(value.Source))
                throw new InvalidOperationException($"Boundary '{id}' requires independent factors in [0,1] and a declared source.");
        }
        foreach (var (id, value) in MassClasses)
        {
            var z = model.Zones.SingleOrDefault(x => x.ZoneId == id);
            if (z is null || z.GeometryRevision != value.GeometryRevision || value.MassClass is not (ConstructionMassClass.Light or ConstructionMassClass.Medium or ConstructionMassClass.Heavy) || string.IsNullOrWhiteSpace(value.Source))
                throw new InvalidOperationException($"Zone '{id}' requires a current, independently declared normative mass class and source.");
        }
    }
}
