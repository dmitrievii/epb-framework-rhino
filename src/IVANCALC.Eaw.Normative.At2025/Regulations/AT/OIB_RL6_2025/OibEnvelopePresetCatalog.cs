namespace IVANCALC.Eaw.Normative.At2025.OibRl6_2025;

/// <summary>
/// Public design seeds derived from OIB-Richtlinie 6, September 2025, section 4.5.1 and 4.5.4.
/// Values are the OIB legal maximum U-values. In the AT2025 BuildingPhysicsPreset workflow they also
/// intentionally act as fallback physical surface U-values when no project override or resolved construction
/// value is available. They remain regulatory limits, not material-layer construction specifications.
/// </summary>
public sealed record OibEnvelopePreset(
    string Id,
    string DisplayName,
    double OutdoorWallU,
    double GroundWallU,
    double RoofOrCeilingOutdoorU,
    double GroundFloorU,
    double ExteriorFloorU,
    double ResidentialWindowU,
    double NonResidentialWindowU,
    double AdjacentUnitWallU,
    double AdjacentUnitCeilingU,
    string SourceReference,
    bool IsWholeBuildingQualityTarget,
    string Note);

public static class OibEnvelopePresetCatalog
{
    public const string NewBuildingId = "OIB_2025_NEW_BUILDING_MINIMUM";
    public const string RenovationMethod2Id = "OIB_2025_RENOVATION_METHOD_2";

    private const string OibSource = "OIB-Richtlinie 6, September 2025, 4.5.1 / 4.5.4";

    private static readonly OibEnvelopePreset NewBuilding = new(
        NewBuildingId,
        "OIB 6:2025 — New building minimum",
        OutdoorWallU: 0.35,
        GroundWallU: 0.40,
        RoofOrCeilingOutdoorU: 0.20,
        GroundFloorU: 0.40,
        ExteriorFloorU: 0.20,
        ResidentialWindowU: 1.40,
        NonResidentialWindowU: 1.70,
        AdjacentUnitWallU: 1.30,
        AdjacentUnitCeilingU: 0.90,
        SourceReference: OibSource,
        IsWholeBuildingQualityTarget: false,
        Note: "Element values are legal maximum U-values and, by AT2025 preset design, fallback physical surface U-values when no override/resolved construction U is supplied. Meeting them alone does not establish whole-building OIB compliance.");

    private static readonly OibEnvelopePreset RenovationMethod2 = Scale(
        NewBuilding,
        RenovationMethod2Id,
        "OIB 6:2025 — Renovation single-measure method 2",
        0.76,
        "OIB 6:2025 4.5.4(b): envelope component maximum U-values from 4.5.1 must be undercut by at least 24 %. These preset values also serve as AT2025 fallback physical U-values when no override/resolved construction U is supplied.");

    public static IReadOnlyList<OibEnvelopePreset> All => new[] { NewBuilding, RenovationMethod2 };

    public static bool TryResolve(string? id, out OibEnvelopePreset preset)
    {
        var key = (id ?? string.Empty).Trim();
        preset = All.FirstOrDefault(x => string.Equals(x.Id, key, StringComparison.OrdinalIgnoreCase))!;
        return preset is not null;
    }

    public static OibEnvelopePreset Resolve(string? id)
    {
        if (TryResolve(id, out var preset)) return preset;
        throw new ArgumentOutOfRangeException(nameof(id), id, $"Unknown building-physics preset. Supported: {string.Join(", ", All.Select(x => x.Id))}.");
    }

    private static OibEnvelopePreset Scale(OibEnvelopePreset source, string id, string displayName, double factor, string note) =>
        source with
        {
            Id = id,
            DisplayName = displayName,
            OutdoorWallU = source.OutdoorWallU * factor,
            GroundWallU = source.GroundWallU * factor,
            RoofOrCeilingOutdoorU = source.RoofOrCeilingOutdoorU * factor,
            GroundFloorU = source.GroundFloorU * factor,
            ExteriorFloorU = source.ExteriorFloorU * factor,
            ResidentialWindowU = source.ResidentialWindowU * factor,
            NonResidentialWindowU = source.NonResidentialWindowU * factor,
            AdjacentUnitWallU = source.AdjacentUnitWallU * factor,
            AdjacentUnitCeilingU = source.AdjacentUnitCeilingU * factor,
            SourceReference = OibSource,
            IsWholeBuildingQualityTarget = false,
            Note = note,
        };
}
