using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

namespace IVANCALC.Eaw.Grasshopper.Goo;

public sealed record EawWindowReference(
    string ModelId,
    string OpeningId,
    string Name,
    string BuildingId,
    string ZoneId,
    string StoreyId,
    int StoreyIndex,
    string HostBoundaryId,
    string SurfaceElementId,
    double AreaSquareMetres,
    double TiltDegrees,
    double AzimuthDegrees,
    bool Manual)
{
    /// <summary>Window-local width resolved from the native analytical opening geometry when available.</summary>
    public double? WidthMetres { get; init; }
    /// <summary>Window-local height resolved from the native analytical opening geometry when available.</summary>
    public double? HeightMetres { get; init; }
    public override string ToString()=> $"{Name} [{OpeningId}]";
    public static EawWindowReference From(BuildingModelSnapshot model, OpeningRecord opening)
    {
        var zone=model.Zones.FirstOrDefault(z=>string.Equals(z.ZoneId,opening.ZoneId,StringComparison.Ordinal));
        var index=model.Openings.Where(x=>string.Equals(x.ZoneId,opening.ZoneId,StringComparison.Ordinal)).OrderBy(x=>x.OpeningId,StringComparer.Ordinal).ToList().FindIndex(x=>string.Equals(x.OpeningId,opening.OpeningId,StringComparison.Ordinal));
        var zoneName=zone is null?opening.ZoneId:ZoneAssignmentNaming.DisplayName(model,zone);
        return new(model.ModelId,opening.OpeningId,$"{zoneName} · Window {(index<0?1:index+1):00}",opening.BuildingId,opening.ZoneId,opening.StoreyId,zone?.LevelIndex??0,opening.HostBoundaryId,opening.SurfaceElementId,opening.AreaM2,opening.TiltDegrees,opening.AzimuthDegrees,opening.Manual)
        {
            WidthMetres = opening.WidthM,
            HeightMetres = opening.HeightM
        };
    }
}

public sealed record EawWindowSet(
    string Summary="", string ValueFingerprint="", bool IsPlaceholder=true)
    : EawContractValue("eaw.gh.window-set",Summary,ValueFingerprint,IsPlaceholder)
{
    public string ModelId { get; init; }=string.Empty;
    public string Name { get; init; }=string.Empty;
    public IReadOnlyList<string> OpeningIds { get; init; }=Array.Empty<string>();
    public IReadOnlyList<EawWindowReference> Windows { get; init; }=Array.Empty<EawWindowReference>();
    public string Source { get; init; }="USER_SELECTION";
}

public sealed record EawWindowOverride(
    string Summary="", string ValueFingerprint="", bool IsPlaceholder=true)
    : EawContractValue("eaw.gh.window-override",Summary,ValueFingerprint,IsPlaceholder)
{
    public EawWindowSet Target { get; init; }=new();
    public EawWindowConstruction? Construction { get; init; }
    public EawFixedShading? FixedShading { get; init; }
    public EawSolarProtection? SolarProtection { get; init; }
    public int Priority { get; init; }
    public bool Enabled { get; init; }=true;
    public IReadOnlyList<string> AdaptiveElementIds => Target.OpeningIds.Select(id=>$"WIN:{id}").ToArray();
}

public sealed record EawOpaqueReference(
    string ModelId,
    string BoundaryId,
    string Name,
    string BuildingId,
    string ZoneId,
    string StoreyId,
    int StoreyIndex,
    BoundaryRole Role,
    BoundaryConditionKind Condition,
    double NetOpaqueAreaSquareMetres,
    double TiltDegrees,
    double AzimuthDegrees,
    string PrimaryOrientation)
{
    public override string ToString()=> $"{Name} [{BoundaryId}]";
    public static EawOpaqueReference From(BuildingModelSnapshot model, BoundaryRecord boundary)
    {
        var zone=model.Zones.FirstOrDefault(z=>string.Equals(z.ZoneId,boundary.ZoneId,StringComparison.Ordinal));
        var zoneName=zone is null?boundary.ZoneId:ZoneAssignmentNaming.DisplayName(model,zone);
        return new(model.ModelId,boundary.BoundaryId,$"{zoneName} · {boundary.Role}",boundary.BuildingId,boundary.ZoneId,boundary.StoreyId,zone?.LevelIndex??0,boundary.Role,boundary.Condition,boundary.NetOpaqueAreaM2,boundary.TiltDegrees,boundary.AzimuthDegrees,boundary.PrimaryOrientation.ToString());
    }
}

public sealed record EawOpaqueSet(
    string Summary="", string ValueFingerprint="", bool IsPlaceholder=true)
    : EawContractValue("eaw.gh.opaque-set",Summary,ValueFingerprint,IsPlaceholder)
{
    public string ModelId { get; init; }=string.Empty;
    public string Name { get; init; }=string.Empty;
    public IReadOnlyList<string> BoundaryIds { get; init; }=Array.Empty<string>();
    public IReadOnlyList<EawOpaqueReference> Surfaces { get; init; }=Array.Empty<EawOpaqueReference>();
    public string Source { get; init; }="USER_SELECTION";
}

public sealed record EawOpaqueOverride(
    string Summary="", string ValueFingerprint="", bool IsPlaceholder=true)
    : EawContractValue("eaw.gh.opaque-override",Summary,ValueFingerprint,IsPlaceholder)
{
    public EawOpaqueSet Target { get; init; }=new();
    public EawOpaqueConstruction? Construction { get; init; }
    public int Priority { get; init; }
    public bool Enabled { get; init; }=true;
}
