using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso14683;

public static class Iso14683Mapping
{
    public static EpbThermalBridgeCandidateSet Candidates(EpbThermalBridgeTopology topology, string? preferredDetailId = null)
    {
        var rows = Iso14683Tables.ForTopology(topology);
        if (rows.Count == 0)
            return new(topology, EpbThermalBridgeResolutionStatus.Unsupported, Array.Empty<string>(), "No Annex C family for this topology.", new[] { "Use an external catalogue, manual method or ISO 10211 route." });

        var ids = rows.Select(x => x.DetailId).ToArray();
        if (!string.IsNullOrWhiteSpace(preferredDetailId))
        {
            var match = rows.FirstOrDefault(x => string.Equals(x.DetailId, preferredDetailId, StringComparison.OrdinalIgnoreCase));
            if (match is null)
                throw new ArgumentException($"Preferred detail '{preferredDetailId}' is not valid for topology {topology}.", nameof(preferredDetailId));
            return new(topology, EpbThermalBridgeResolutionStatus.Resolved, new[] { match.DetailId }, "Explicit Annex C detail selection validated against analytical topology.", Array.Empty<string>());
        }

        return new(topology, EpbThermalBridgeResolutionStatus.NeedsReview, ids,
            "Analytical geometry resolves the junction family; Annex C sketch/detail semantics require explicit review before selecting one detail.",
            new[] { "No exact Annex C detail is inferred from geometry alone." });
    }

    public static string FamilyPrefix(EpbThermalBridgeTopology topology) => topology switch
    {
        EpbThermalBridgeTopology.RoofWall => "R",
        EpbThermalBridgeTopology.Balcony => "B",
        EpbThermalBridgeTopology.ExternalCorner => "C",
        EpbThermalBridgeTopology.IntermediateFloorExternalWall => "IF",
        EpbThermalBridgeTopology.InternalWallExternalEnvelope => "IW",
        EpbThermalBridgeTopology.GroundFloorExternalWall => "GF",
        EpbThermalBridgeTopology.PillarInExternalWall => "P",
        EpbThermalBridgeTopology.OpeningExternalWall => "W",
        _ => string.Empty,
    };
}
