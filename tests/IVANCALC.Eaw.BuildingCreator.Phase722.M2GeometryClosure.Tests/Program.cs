using IVANCALC.BuildingCreator.Core;

static void Near(double actual, double expected, double tolerance, string name)
{
    if (Math.Abs(actual - expected) > tolerance) throw new InvalidOperationException($"{name}: {actual:R} != {expected:R}");
}
static void True(bool value, string name) { if (!value) throw new InvalidOperationException(name); }

// BC-01: horizontal projection is exact for horizontal caps and correctly projects sloped/free-form cells.
Near(AnalyticalGeometryClosureMath.HorizontalProjectedArea(100.0, -1.0), 100.0, 1e-12, "horizontal floor");
Near(AnalyticalGeometryClosureMath.HorizontalProjectedArea(100.0, -0.8), 80.0, 1e-12, "sloped floor projection");
Near(AnalyticalGeometryClosureMath.HorizontalProjectedArea(new[] { (50.0, -1.0), (25.0, -0.8), (10.0, 0.0) }), 70.0, 1e-12, "cell integrated projection");
Near(AnalyticalGeometryClosureMath.HorizontalProjectedArea(20.0, 2.0), 20.0, 1e-12, "normal clamp");
Near(AnalyticalGeometryClosureMath.HorizontalProjectedArea(double.NaN, -1.0), 0.0, 0.0, "invalid area fail closed");

// BC-02: small tessellation/rounding tolerance is accepted, material duplicate ownership is rejected.
Near(AnalyticalGeometryClosureMath.SourceAreaTolerance(1.0), 0.01, 1e-12, "small source tolerance");
Near(AnalyticalGeometryClosureMath.SourceAreaTolerance(100.0), 0.5, 1e-12, "large source tolerance");
True(!AnalyticalGeometryClosureMath.ExceedsAuthoritativeSourceArea(10.0, 10.01), "within tolerance");
True(AnalyticalGeometryClosureMath.ExceedsAuthoritativeSourceArea(10.0, 10.2), "duplicate ownership detected");
True(AnalyticalGeometryClosureMath.ExceedsAuthoritativeSourceArea(10.0, double.NaN), "invalid assigned area fail closed");

var zone = new ZoneRecord { ZoneId="Z", FloorAreaM2=42, FloorAreaResolutionMethod="AnalyticalLowerBoundaryHorizontalProjection", FloorAreaIsApproximate=false, FloorAreaSupportCellCount=12 };
True(zone.FloorAreaResolutionMethod.Contains("AnalyticalLowerBoundary"), "floor provenance contract");
var opening = new OpeningRecord { OpeningId="O", SourceOpeningId="S", SourceAreaM2=2.5, AreaM2=1.25, ZoneId="Z", HostBoundaryId="B" };
Near(opening.SourceAreaM2, 2.5, 1e-12, "source area contract");


// HOTFIX11: MinimumZoneHeight and MaxTopExtension have distinct, deterministic semantics.
var residualStorey = StoreyHeightSchedule.Build(12.0, new[] { 3.40 }, 1.80, 0.50);
True(residualStorey.Bands.Count == 4, "top remainder >= MinZoneHeight becomes a real storey");
True(!residualStorey.HasUnzonedRemainder, "valid residual storey is not unzoned");
Near(residualStorey.Bands[^1].HeightM, 1.80, 1e-9, "residual storey height");
True(!residualStorey.Bands[^1].ExtendedByRemainder, "real residual storey is not tagged as extension");

var mergedTop = StoreyHeightSchedule.Build(11.50, new[] { 3.40 }, 1.80, 1.50);
True(mergedTop.Bands.Count == 3, "short top remainder does not become its own storey");
True(!mergedTop.HasUnzonedRemainder, "short remainder within MaxTopExtension is merged");
True(mergedTop.Bands[^1].ExtendedByRemainder, "merged top remainder is tagged as extension");
Near(mergedTop.Bands[^1].TopM, 11.50, 1e-9, "extended top elevation");

var unzonedTop = StoreyHeightSchedule.Build(11.50, new[] { 3.40 }, 1.80, 0.50);
True(unzonedTop.Bands.Count == 3, "short excessive remainder does not create a storey");
True(unzonedTop.HasUnzonedRemainder, "remainder above MaxTopExtension remains unzoned");
Near(unzonedTop.UnzonedRemainderTopM - unzonedTop.UnzonedRemainderBottomM, 1.30, 1e-9, "unzoned remainder height");

// HOTFIX11: automatic glazing subdivision changes only module topology, never target area.
var splitLayout = AutomaticWindowLayoutPolicy.Resolve(12.0, 12.0, 2.60, 24, true);
True(splitLayout.ModuleCount > 1 && splitLayout.ModuleCount <= 24, "dynamic automatic window count");
True(splitLayout.GapM >= 0.10 && splitLayout.GapM <= 0.30, "architectural inter-window gap");
True(splitLayout.PreferredAspectRatio > 0.65 && splitLayout.PreferredAspectRatio < 2.60, "window aspect ratio remains plausible");
var singleLayout = AutomaticWindowLayoutPolicy.Resolve(12.0, 12.0, 2.60, 24, false);
True(singleLayout.ModuleCount == 1, "SplitWindows=false preserves a single opening module");

// HOTFIX12: reproduce the Rhino atrium report's 0.73 m top remainder with 3.10 m nominal storeys.
var atriumExtendedTop = StoreyHeightSchedule.Build(25.53, new[] { 3.10 }, 1.80, 0.73);
True(atriumExtendedTop.Bands.Count == 8, "0.73 m top remainder is absorbed into storey 8");
True(!atriumExtendedTop.HasUnzonedRemainder, "0.73 m remainder at MaxTopExtension is not unzoned");
True(atriumExtendedTop.Bands[^1].ExtendedByRemainder, "atrium top storey records direct extension");
Near(atriumExtendedTop.Bands[^1].HeightM, 3.83, 1e-9, "atrium extended top-storey height");
var atriumUnzonedTop = StoreyHeightSchedule.Build(25.53, new[] { 3.10 }, 1.80, 0.72);
True(atriumUnzonedTop.HasUnzonedRemainder, "0.73 m remainder above configured extension remains unzoned");
Near(atriumUnzonedTop.UnzonedRemainderTopM - atriumUnzonedTop.UnzonedRemainderBottomM, 0.73, 1e-9, "atrium unzoned remainder height");

// HOTFIX12: equal-row window policy conserves target area and resolves one common spacing.
foreach (double width in new[] { 6.0, 8.0, 10.0, 12.0, 20.0, 30.0 })
{
    double target = width * 2.60 * 0.30;
    var row = AutomaticWindowLayoutPolicy.Resolve(target, width, 2.60, 24, true);
    True(row.ModuleCount >= 2 && row.ModuleCount <= 24, $"dynamic row module count {width}");
    Near(row.ModuleCount * row.PreferredWidthM * row.PreferredHeightM, target, 1e-8, $"row area conservation {width}");
    Near(row.ModuleCount * row.PreferredWidthM + (row.ModuleCount + 1) * row.GapM, width, 1e-8, $"equal row width closure {width}");
    True(row.GapM >= AutomaticWindowLayoutPolicy.MinimumGapM - 1e-9, $"minimum row gap {width}");

    double[] centresA = AutomaticWindowLayoutPolicy.ResolveModuleCentreDistancesM(row, width);
    double[] centresB = AutomaticWindowLayoutPolicy.ResolveModuleCentreDistancesM(row, width);
    True(centresA.Length == row.ModuleCount, $"row centre count {width}");
    True(centresA.SequenceEqual(centresB), $"row phase deterministic {width}");
    for (int i = 1; i < centresA.Length; i++)
        Near(centresA[i] - centresA[i - 1], row.PreferredWidthM + row.GapM, 1e-10, $"row pitch {width}/{i}");
    Near(centresA[0] - 0.5 * row.PreferredWidthM, row.GapM, 1e-10, $"left edge gap {width}");
    Near(width - (centresA[^1] + 0.5 * row.PreferredWidthM), row.GapM, 1e-10, $"right edge gap {width}");
}

Console.WriteLine("PHASE 7.22 M2 GEOMETRY CLOSURE PORTABLE TESTS PASS");
