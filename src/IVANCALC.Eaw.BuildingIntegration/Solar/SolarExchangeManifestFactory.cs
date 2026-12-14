using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Geometry-free binding supplied by a host (Rhino/Grasshopper, CLI, etc.). The host owns the actual
/// geometry object; this neutral factory owns stable EPB identity, gross/net area semantics and ordering.
/// </summary>
public sealed record EawSolarGeometryBinding(
    string SurfaceElementId,
    string GeometryRevision,
    object Geometry,
    double? ExportedAreaM2Override = null,
    bool NetOpaqueGeometry = false);

public sealed record EawSolarExchangeBuildResult(
    EawSolarExchangeManifest Manifest,
    IReadOnlyList<object> OrderedTargetGeometry);

public static class EawSolarExchangeManifestFactory
{
    public static EawSolarExchangeBuildResult Create(
        BuildingModelSnapshot model,
        IReadOnlyList<EawSolarGeometryBinding> bindings,
        IReadOnlyList<string>? fixedShadingElementIds = null,
        bool fixedShadingGeometryIncluded = false,
        IReadOnlyList<string>? additionalDiagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(bindings);

        var diagnostics = new List<string>();
        if (additionalDiagnostics is not null) diagnostics.AddRange(additionalDiagnostics.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (string.IsNullOrWhiteSpace(model.ModelId)) diagnostics.Add("ERROR:EXTERNAL_SOLAR_MODEL_ID_MISSING");
        if (!model.IsValid) diagnostics.Add("ERROR:EXTERNAL_SOLAR_BUILDING_MODEL_INVALID");

        var duplicateBindings = bindings
            .Where(x => !string.IsNullOrWhiteSpace(x.SurfaceElementId))
            .GroupBy(x => x.SurfaceElementId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        if (duplicateBindings.Length > 0)
            diagnostics.Add("ERROR:EXTERNAL_SOLAR_DUPLICATE_GEOMETRY_BINDING:" + string.Join(",", duplicateBindings));

        var bindingById = bindings
            .Where(x => !string.IsNullOrWhiteSpace(x.SurfaceElementId))
            .GroupBy(x => x.SurfaceElementId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var boundaryById = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var openingBySurfaceId = model.Openings
            .Where(x => !string.IsNullOrWhiteSpace(x.SurfaceElementId))
            .GroupBy(x => x.SurfaceElementId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var required = model.SurfaceElements
            .Where(IsExternalSolarTarget)
            .OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal)
            .ToArray();
        if (required.Length == 0)
            diagnostics.Add("ERROR:EXTERNAL_SOLAR_NO_OUTDOOR_SURFACE_ELEMENTS");

        var targets = new List<EawSolarExchangeTarget>(required.Length);
        var geometry = new List<object>(required.Length);
        foreach (var element in required)
        {
            if (!bindingById.TryGetValue(element.SurfaceElementId, out var binding) || binding.Geometry is null)
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_GEOMETRY_MISSING:{element.SurfaceElementId}");
                continue;
            }
            if (!string.Equals(binding.GeometryRevision, element.GeometryRevision, StringComparison.Ordinal))
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_GEOMETRY_REVISION_MISMATCH:{element.SurfaceElementId}:model={element.GeometryRevision}:geometry={binding.GeometryRevision}");
                continue;
            }
            if (!boundaryById.TryGetValue(element.ParentBoundaryId, out var boundary))
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_PARENT_BOUNDARY_MISSING:{element.SurfaceElementId}:{element.ParentBoundaryId}");
                continue;
            }

            var transparent = IsTransparent(element.Kind);
            if(transparent && binding.NetOpaqueGeometry)
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_TRANSPARENT_MARKED_NET_OPAQUE:{element.SurfaceElementId}");
            var exportedArea = binding.ExportedAreaM2Override ?? ResolveExportedArea(element, boundary);
            var subtraction = transparent || binding.NetOpaqueGeometry
                ? Array.Empty<string>()
                : ResolveSubtractedOpenings(element, model.Openings)
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToArray();
            if(binding.NetOpaqueGeometry)
            {
                var tolerance=Math.Max(1e-4,0.02*Math.Max(element.AreaM2,exportedArea));
                if(Math.Abs(exportedArea-element.AreaM2)>tolerance)
                    diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_GEOMETRY_AREA_OVERRIDE:{element.SurfaceElementId}:exported={exportedArea:R}:analytical-net={element.AreaM2:R}");
                else
                    diagnostics.Add($"EXTERNAL_SOLAR_NET_OPAQUE_GEOMETRY:{element.SurfaceElementId}:net={element.AreaM2:R}");
            }

            if (transparent && !openingBySurfaceId.ContainsKey(element.SurfaceElementId))
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_OPENING_RECORD_MISSING:{element.SurfaceElementId}");
            if (!(exportedArea > 0d) || !double.IsFinite(exportedArea))
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_EXPORTED_AREA_INVALID:{element.SurfaceElementId}:{exportedArea:R}");

            var target = new EawSolarExchangeTarget(
                targets.Count,
                element.SurfaceElementId,
                element.ParentBoundaryId,
                element.ZoneId,
                element.SurfaceDomainId,
                element.GeometryRevision,
                element.Kind,
                element.AreaM2,
                exportedArea,
                transparent,
                subtraction);
            targets.Add(target);
            geometry.Add(binding.Geometry);
        }

        var requiredIds = required.Select(x => x.SurfaceElementId).ToHashSet(StringComparer.Ordinal);
        var stale = bindingById.Keys.Where(id => !requiredIds.Contains(id)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (stale.Length > 0)
            diagnostics.Add("ERROR:EXTERNAL_SOLAR_STALE_GEOMETRY_BINDING:" + string.Join(",", stale));

        foreach (var target in targets.Where(x => x.RequiresNetOpaqueReconstruction))
        {
            foreach (var child in target.SubtractedSurfaceElementIds)
            {
                if (!targets.Any(x => string.Equals(x.SurfaceElementId, child, StringComparison.Ordinal) && x.IsTransparent))
                    diagnostics.Add($"ERROR:EXTERNAL_SOLAR_SUBTRACTION_TARGET_MISSING:{target.SurfaceElementId}:{child}");
            }
            var childArea = targets.Where(x => target.SubtractedSurfaceElementIds.Contains(x.SurfaceElementId, StringComparer.Ordinal)).Sum(x => x.ExportedAreaM2);
            var tolerance = Math.Max(1e-4, 0.02 * Math.Max(target.ExportedAreaM2, target.AreaM2));
            if (Math.Abs((target.ExportedAreaM2 - childArea) - target.AreaM2) > tolerance)
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_AREA_CLOSURE:{target.SurfaceElementId}:gross={target.ExportedAreaM2:R}:openings={childArea:R}:net={target.AreaM2:R}");
        }

        var shadingIds = (fixedShadingElementIds ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        if (fixedShadingGeometryIncluded)
            diagnostics.Add($"EXTERNAL_SOLAR_FIXED_SHADING_GEOMETRY:{shadingIds.Length}");
        else if (shadingIds.Length > 0)
            diagnostics.Add("ERROR:EXTERNAL_SOLAR_FIXED_SHADING_IDS_WITHOUT_GEOMETRY");

        var fingerprint = EawSolarExchangeManifest.Fingerprint(model.ModelId, targets);
        var manifest = new EawSolarExchangeManifest(
            model.ModelId,
            fingerprint,
            targets,
            fixedShadingGeometryIncluded,
            shadingIds,
            diagnostics);
        return new EawSolarExchangeBuildResult(manifest, geometry);
    }

    private static bool IsExternalSolarTarget(SurfaceElementRecord element) =>
        element.Condition == BoundaryConditionKind.Outdoors
        && element.AreaM2 > 1e-9
        && element.Kind is SurfaceElementKind.OpaqueWall
            or SurfaceElementKind.OpaqueRoof
            or SurfaceElementKind.OpaqueFloor
            or SurfaceElementKind.Window
            or SurfaceElementKind.Rooflight
            or SurfaceElementKind.Door;

    private static bool IsTransparent(SurfaceElementKind kind) =>
        kind is SurfaceElementKind.Window or SurfaceElementKind.Rooflight or SurfaceElementKind.Door;

    private static double ResolveExportedArea(SurfaceElementRecord element, BoundaryRecord boundary) => element.Kind switch
    {
        SurfaceElementKind.OpaqueWall => boundary.WallLikeAreaM2,
        SurfaceElementKind.OpaqueRoof => boundary.RoofLikeAreaM2,
        SurfaceElementKind.OpaqueFloor => boundary.FloorLikeAreaM2,
        _ => element.AreaM2,
    };

    private static IEnumerable<string> ResolveSubtractedOpenings(SurfaceElementRecord opaque, IReadOnlyList<OpeningRecord> openings)
    {
        foreach (var opening in openings.Where(x => string.Equals(x.HostBoundaryId, opaque.ParentBoundaryId, StringComparison.Ordinal) && x.AreaM2 > 1e-9))
        {
            var sameRole = opaque.Kind switch
            {
                SurfaceElementKind.OpaqueWall => opening.Kind is SurfaceElementKind.Window or SurfaceElementKind.Door,
                SurfaceElementKind.OpaqueRoof => opening.Kind == SurfaceElementKind.Rooflight,
                _ => false,
            };
            if (sameRole && !string.IsNullOrWhiteSpace(opening.SurfaceElementId)) yield return opening.SurfaceElementId;
        }
    }
}
