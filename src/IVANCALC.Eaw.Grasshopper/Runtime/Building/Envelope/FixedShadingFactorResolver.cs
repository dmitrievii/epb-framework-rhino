using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Resolves geometry-first fixed-shading authoring into the obstruction-angle contract used by
/// ÖNORM B 8110-6-1 Tables 12–14, then delegates all factor interpolation to the normative catalog.
/// </summary>
public static class FixedShadingFactorResolver
{
    private static readonly B8110SolarFactorCatalog Catalog = new();

    public sealed record Resolution(
        double HorizonAngleDegrees,
        double OverhangAngleDegrees,
        double SideFinAngleDegrees,
        double FixedShadingFactorHeating,
        double FixedShadingFactorCooling,
        string Source,
        IReadOnlyList<string> Diagnostics);

    public sealed record AdditionalGeometryAngles(
        double? HorizonAngleDegrees = null,
        double? OverhangAngleDegrees = null,
        double? SideFinAngleDegrees = null,
        string Source = "PROJECT_RHINO_GEOMETRY");

    /// <summary>
    /// Resolve physical shading for one analytical opening. Overhang/side-fin geometry is measured
    /// from the opening centre to the outer shading edge. Parametric obstacle Bottom Offset is measured
    /// from the opening lower edge, matching the Window Override preview convention.
    /// </summary>
    public static Resolution Resolve(
        EawFixedShadingData data,
        EawWindowReference window,
        AdditionalGeometryAngles? additionalGeometry = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(window);

        if (data.NormativeFactorResolutionReady || IsDeclared(data.Source))
        {
            return new Resolution(
                ClampTableAngle(data.HorizonAngleDegrees),
                ClampTableAngle(data.OverhangAngleDegrees),
                ClampTableAngle(data.SideFinAngleDegrees),
                RequireFactor(data.FixedShadingFactorHeating, nameof(data.FixedShadingFactorHeating)),
                RequireFactor(data.FixedShadingFactorCooling, nameof(data.FixedShadingFactorCooling)),
                data.Source,
                new[] { "Fixed-shading factors were supplied by an already-resolved/declared source." });
        }

        var elements = data.PhysicalElements ?? Array.Empty<EawFixedShadingElementData>();
        if (elements.Count == 0)
            return FromAngles(window, 0, 0, 0, "B8110_TABLE12_14:NO_PHYSICAL_SHADING", new[] { "No physical fixed-shading elements: Fs,h=Fs,c=1." });

        var width = window.WidthMetres;
        var height = window.HeightMetres;
        var needsWindowDimensions = elements.Any(x => x.Kind is EawFixedShadingElementKind.Overhang or EawFixedShadingElementKind.SideFin or EawFixedShadingElementKind.Obstacle);
        if (needsWindowDimensions && (!(width is > 1e-9) || !(height is > 1e-9)))
            throw new InvalidOperationException($"Opening '{window.OpeningId}' has no resolved width/height. Geometry-first B 8110-6-1 shading requires native opening geometry; no square-window fallback is invented.");

        var horizon = 0d;
        var overhang = 0d;
        var sideFin = 0d;
        var diagnostics = new List<string>();
        var leftCount = 0;
        var rightCount = 0;

        foreach (var element in elements)
        {
            switch (element.Kind)
            {
                case EawFixedShadingElementKind.Overhang:
                {
                    var depth = RequirePositive(element.ProjectionMetres, element.ElementId, "overhang depth");
                    var offset = RequireNonNegative(element.OffsetMetres ?? 0d, element.ElementId, "overhang offset");
                    var vertical = height!.Value * 0.5 + offset;
                    var angle = ToDegrees(Math.Atan2(depth, vertical));
                    overhang = Math.Max(overhang, angle);
                    diagnostics.Add($"{element.ElementId}: overhang angle={angle:0.###}° from depth={depth:0.###} m and centre-to-overhang rise={vertical:0.###} m.");
                    if ((element.Extension1Metres ?? 0d) > 0d || (element.Extension2Metres ?? 0d) > 0d)
                        diagnostics.Add($"{element.ElementId}: Left/Right Extension is retained for ISO 52016 hourly finite-plane masking, but ÖNORM B 8110-6-1 Table 13 has no independent extension dimension; the monthly table route uses the obstruction angle only.");
                    break;
                }
                case EawFixedShadingElementKind.SideFin:
                {
                    var depth = RequirePositive(element.ProjectionMetres, element.ElementId, "side-fin depth");
                    var offset = RequireNonNegative(element.OffsetMetres ?? 0d, element.ElementId, "side-fin offset");
                    var horizontal = width!.Value * 0.5 + offset;
                    var angle = ToDegrees(Math.Atan2(depth, horizontal));
                    sideFin = Math.Max(sideFin, angle);
                    var side = (element.Side ?? string.Empty).Trim().ToUpperInvariant();
                    if (side is "LEFT" or "LEFT+RIGHT" or "BOTH") leftCount++;
                    if (side is "RIGHT" or "LEFT+RIGHT" or "BOTH") rightCount++;
                    diagnostics.Add($"{element.ElementId}: side-fin angle={angle:0.###}° ({side}) from depth={depth:0.###} m and centre-to-fin run={horizontal:0.###} m.");
                    if ((element.Extension1Metres ?? 0d) > 0d || (element.Extension2Metres ?? 0d) > 0d || side is "LEFT" or "RIGHT" or "LEFT+RIGHT" or "BOTH")
                        diagnostics.Add($"{element.ElementId}: Side/Top/Bottom finite geometry is retained for ISO 52016 hourly masking. ÖNORM B 8110-6-1 Table 14 exposes one governing side-fin obstruction angle, so the monthly table route does not independently parameterize finite top/bottom extension.");
                    break;
                }
                case EawFixedShadingElementKind.Obstacle:
                {
                    var distance = RequirePositive(element.ProjectionMetres, element.ElementId, "obstacle distance");
                    var bottomFromLowerEdge = element.OffsetMetres ?? 0d;
                    if (!double.IsFinite(bottomFromLowerEdge)) throw new ArgumentOutOfRangeException(nameof(element.OffsetMetres));
                    var obstacleHeight = RequirePositive(element.HeightMetres, element.ElementId, "obstacle height");
                    var topAboveOpeningCentre = bottomFromLowerEdge + obstacleHeight - height!.Value * 0.5;
                    var angle = topAboveOpeningCentre <= 0 ? 0 : ToDegrees(Math.Atan2(topAboveOpeningCentre, distance));
                    horizon = Math.Max(horizon, angle);
                    diagnostics.Add($"{element.ElementId}: horizon angle={angle:0.###}° from obstacle top relative to opening centre and distance={distance:0.###} m.");
                    break;
                }
                case EawFixedShadingElementKind.Geometry:
                    diagnostics.Add($"{element.ElementId}: arbitrary geometry is resolved in the native Window/Construction Assignment frame when available.");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(element.Kind), element.Kind, "Unknown fixed-shading element kind.");
            }
        }

        if (additionalGeometry is not null)
        {
            horizon = Math.Max(horizon, additionalGeometry.HorizonAngleDegrees ?? 0d);
            overhang = Math.Max(overhang, additionalGeometry.OverhangAngleDegrees ?? 0d);
            sideFin = Math.Max(sideFin, additionalGeometry.SideFinAngleDegrees ?? 0d);
            diagnostics.Add($"Native arbitrary-geometry angular envelope included: H={additionalGeometry.HorizonAngleDegrees ?? 0:0.###}°, O={additionalGeometry.OverhangAngleDegrees ?? 0:0.###}°, S={additionalGeometry.SideFinAngleDegrees ?? 0:0.###}°.");
        }

        // Tables 12–14 expose one side-fin obstruction angle. LEFT+RIGHT therefore creates both
        // physical fins but resolves one table input from the governing (largest) side angle rather
        // than multiplying Table 14 twice.
        if (leftCount > 0 && rightCount > 0)
            diagnostics.Add("LEFT+RIGHT geometry is bilateral; Table 14 receives the governing side-fin angle once (max left/right), not a fabricated squared factor.");

        var source = $"B8110_TABLE12_14:GEOMETRY:H={ClampTableAngle(horizon):0.###};O={ClampTableAngle(overhang):0.###};S={ClampTableAngle(sideFin):0.###}";
        return FromAngles(window, horizon, overhang, sideFin, source, diagnostics);
    }

    private static Resolution FromAngles(EawWindowReference window, double horizon, double overhang, double sideFin, string source, IReadOnlyList<string> diagnostics)
    {
        horizon = ClampTableAngle(horizon);
        overhang = ClampTableAngle(overhang);
        sideFin = ClampTableAngle(sideFin);

        // B 8110-6-1 detailed route: overhang and lateral-projection table factors are applied only
        // above 30°. Below/equal 30° their table input is 0°. Horizon remains continuously resolved.
        var overhangForTable = overhang > 30d ? overhang : 0d;
        var sideForTable = sideFin > 30d ? sideFin : 0d;
        var tilt = Math.Clamp(window.TiltDegrees, 0d, 90d);
        var azimuth = NormalizeAzimuth(window.AzimuthDegrees);

        double Product(SolarShadingSeason season) =>
            Catalog.ResolveDetailed(SolarShadingComponent.Horizon, season, tilt, horizon, azimuth) *
            Catalog.ResolveDetailed(SolarShadingComponent.Overhang, season, tilt, overhangForTable, azimuth) *
            Catalog.ResolveDetailed(SolarShadingComponent.SideFin, season, tilt, sideForTable, azimuth);

        var h = Product(SolarShadingSeason.Winter);
        var c = Product(SolarShadingSeason.Summer);
        return new Resolution(horizon, overhang, sideFin, h, c, source, diagnostics.Concat(new[]
        {
            $"B 8110-6-1 Tables 12–14 interpolation: tilt={tilt:0.###}°, azimuth={azimuth:0.###}°, table angles H/O/S={horizon:0.###}/{overhangForTable:0.###}/{sideForTable:0.###}°.",
            $"Resolved permanent shading factors: Fs,h={h:0.######}; Fs,c={c:0.######}."
        }).ToArray());
    }

    private static bool IsDeclared(string? source) => !string.IsNullOrWhiteSpace(source) && (string.Equals(source, "Declared", StringComparison.OrdinalIgnoreCase) || source.Contains("DECLARED", StringComparison.OrdinalIgnoreCase));
    private static double NormalizeAzimuth(double value) { if(!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); value%=360d; if(value<0)value+=360d; return value; }
    private static double ClampTableAngle(double value) { if(!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value)); return Math.Clamp(value,0d,80d); }
    private static double ToDegrees(double radians)=>radians*180d/Math.PI;
    private static double RequireFactor(double value,string name){if(!double.IsFinite(value)||value<0||value>1)throw new ArgumentOutOfRangeException(name);return value;}
    private static double RequirePositive(double? value,string id,string name){if(value is not >0||!double.IsFinite(value.Value))throw new ArgumentException($"{id}: {name} must be > 0.");return value.Value;}
    private static double RequireNonNegative(double value,string id,string name){if(!double.IsFinite(value)||value<0)throw new ArgumentException($"{id}: {name} must be >= 0.");return value;}
}
