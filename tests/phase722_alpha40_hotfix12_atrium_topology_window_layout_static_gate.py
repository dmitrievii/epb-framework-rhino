from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
def text(rel): return (ROOT / rel).read_text(encoding='utf-8')

settings = text('src/IVANCALC.Eaw.BuildingCreator.Core/Settings.cs')
policy = text('src/IVANCALC.Eaw.BuildingCreator.Core/AutomaticWindowLayoutPolicy.cs')
engine = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
geom = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
tests = text('tests/IVANCALC.Eaw.BuildingCreator.Phase722.M2GeometryClosure.Tests/Program.cs')

checks=[]
def check(label, cond): checks.append((label, bool(cond)))

check('top extension schedule is used directly by geometry split',
      'StoreyHeightSchedule.Build(\n                totalHeightM' in engine and
      'request.Settings.MaximumTopStoreyExtensionM);' in engine)
check('old post-split top merge is not called from automatic zoning',
      'TryMergeTopRemainder(result, building, schedule, request)' not in engine)
check('0.73 m atrium top-extension regression exists',
      '0.73 m top remainder is absorbed into storey 8' in tests and '25.53' in tests)
check('topology detector checks source face inner loops',
      'solid.Faces.Any(face => face.Loops.Count > 1)' in geom)
check('topology detector probes horizontal section loops',
      'RequiresTopologySafeBandIntersection' in geom and 'closedLoops > 1' in geom and 'Intersection.BrepPlane' in geom)
check('atrium bands use closed Boolean intersection',
      'preserveTopologicalVoids: true' in geom and 'Brep.CreateBooleanIntersection' in geom)
check('topology-safe Boolean normalization forbids capping',
      'NormalizeBooleanSolidPreserveVoids' in geom and 'must never repair an open Boolean result by capping it' in geom)
check('zoning volume conservation gate exists',
      'BC_ZONE_SPLIT_VOLUME_NONCONSERVATIVE' in engine and 'splitVolumeModel3' in engine)
check('topology-safe empty result fails closed',
      'BC_ZONE_SPLIT_TOPOLOGY_FAILED' in engine)
check('normal evaluation accepts Rhino geometry tolerance',
      'MeanFaceNormal(BrepFace face, double tolerance)' in geom and 'planeTolerance = Math.Max(Math.Abs(tolerance)' in geom)
check('preliminary floor projection uses tolerance-aware normal',
      'Vector3d normal = MeanFaceNormal(face, tolerance);' in geom)
check('runtime report exposes MinZoneHeight and MaxTopExtension',
      'Minimum zone height:' in engine and 'Maximum top extension:' in engine)
check('window policy is a uniform row with equal gaps',
      'n+1 equal gaps' in policy and 'double gap = (usableWidthM - n * width) / (n + 1);' in policy)
check('window policy strongly prefers ~0.30 m spacing',
      '1.50 * Math.Abs(Math.Log' in policy and 'gap / DefaultGapM' in policy)
check('portable row tests enforce area and width closure',
      'row area conservation' in tests and 'equal row width closure' in tests)
check('planar equal-row path accepts any trimmed host only after inside test',
      'rectangleInsideHost = simpleRectangularHost || RectangleInsidePlanarFace' in geom)
check('split planar mode cannot fall back to unequal greedy modules',
      'Split mode promises architectural modules' in geom and
      'if (splitAutomaticWindows)\n                return Array.Empty<PlanarWindowPatchData>();' in geom)
check('split curved windows prohibit triangular preview fallback',
      'quasiRectangularPreview == null && !splitAutomaticWindows' in geom)
check('curved split windows require near-complete directional-band ownership',
      'splitAutomaticWindows ? 0.98 : 0.20' in geom and 'estimate.BandCoverage + 1.0e-9 < minimumBandCoverage' in geom)
check('curved UV rectangle must remain fully inside trims',
      'UvRectangleFullyInsideFace(face, rect)' in geom)
check('curved window patches must stay single-face/single-loop',
      'exact.Faces.Count != 1 || exact.Faces[0].Loops.Count != 1' in geom)
check('curved UV occupancy enforces physical gap',
      'minimumGapModel' in geom and 'RectOverlapsAny(rect, occupiedUv, uvMarginU, uvMarginV)' in geom)
check('cross-host preview intersections are rejected before shading',
      'BC_WINDOW_PREVIEW_INTERSECTION_REJECTED' in engine and
      'SurfacePatchesIntersect' in engine and 'public static bool SurfacePatchesIntersect' in geom)

failed=[x for x,ok in checks if not ok]
for label,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+label)
if failed:
    print(f'HOTFIX12 ATRIUM/TOPOLOGY/WINDOW STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX12 ATRIUM/TOPOLOGY/WINDOW STATIC GATE PASS: {len(checks)}/{len(checks)}')
