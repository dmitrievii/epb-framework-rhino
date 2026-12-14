from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]

def text(rel: str) -> str:
    return (ROOT / rel).read_text(encoding='utf-8')

settings = text('src/IVANCALC.Eaw.BuildingCreator.Core/Settings.cs')
policy = text('src/IVANCALC.Eaw.BuildingCreator.Core/AutomaticWindowLayoutPolicy.cs')
engine = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
geom = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
gh = text('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
tests = text('tests/IVANCALC.Eaw.BuildingCreator.Phase722.M2GeometryClosure.Tests/Program.cs')

checks = []
def check(label, cond):
    checks.append((label, bool(cond)))

# Storey scheduling / top extension.
check('MinimumZoneHeight is consulted for residual top bands',
      'remainder + 1.0e-9 >= minimumZoneHeightM' in settings)
check('usable top remainder becomes a real storey',
      'TopM = totalHeightM' in settings and 'not an UnzonedVolume' in settings)
check('short remainder still uses MaxTopExtension',
      'remainder <= maximumTopExtensionM + 1.0e-9' in settings and 'ExtendedByRemainder = true' in settings)
check('top extension reconstructs from original building solid',
      'TryMergeTopRemainder(result, building, schedule, request)' in engine and
      'GeometryAlgorithms.IntersectSolidWithBand(' in engine)
check('top reconstruction validates volume before replacing zones',
      'bool volumeOk' in engine and 'Math.Abs(rebuiltVolume - expectedVolume) / expectedVolume <= 0.01' in engine)
check('legacy BooleanUnion remains only a conservative fallback',
      'Conservative legacy fallback' in engine)

# Atrium floor normal / floor area.
check('planar trimmed faces use underlying constant normal path',
      'Trimmed planar caps around atria/courtyards' in geom and 'face.TryGetPlane(out planar' in geom)
check('planar normal respects BrepFace reversal',
      'if (face.OrientationIsReversed) planarNormal.Reverse();' in geom)
check('complex face sampling has render-mesh fallback',
      'Mesh.CreateFromBrep(surface, MeshingParameters.FastRenderMesh)' in geom)
check('floor area keeps deterministic section probes',
      'TryHorizontalSectionArea' in geom and 'probeOffsets' in geom)

# One-to-many inter-storey adjacency.
check('automatic adjacency is iterative for fragmented atrium interfaces',
      'for (int automaticPass = 0; automaticPass < 16; automaticPass++)' in engine)
check('automatic candidates are rebuilt inside each pass',
      engine.find('var automaticCandidates = new List<Tuple<MutableBoundary, MutableBoundary>>();', engine.find('for (int automaticPass')) > engine.find('for (int automaticPass'))
check('unpaired validator requires exact planar contact',
      'BC_AUTOMATIC_STOREY_INTERFACE_UNPAIRED' in engine and 'TryPlanarContactProfile(' in engine)

# Window subdivision policy.
check('automatic window splitting defaults OFF',
      'public bool SplitAutomaticWindows { get; set; } = false;' in settings)
check('automatic window module safety cap is 24',
      'MaximumAutomaticWindowModulesPerFacade { get; set; } = 24;' in settings and 'AbsoluteMaximumModules = 24' in policy)
check('architectural target aspect ratio is 1.50',
      'PreferredAspectRatio = 1.50' in policy)
check('preferred window height is 1.50 m',
      'PreferredWindowHeightM = 1.50' in policy)
check('inter-window gap policy is 0.30 m with 0.10 m lower bound',
      'DefaultGapM = 0.30' in policy and 'Math.Max(0.10, usableWidthM * 0.04)' in policy)
check('module count is dynamically optimized rather than fixed',
      'for (int n = 1; n <= cap; n++)' in policy and 'double idealCount' in policy and 'bestScore' in policy)
check('SplitWindows=false resolves exactly one module',
      'if (!splitEnabled' in policy and 'ModuleCount = 1' in policy)
check('planar layout enforces physical gap between generated modules',
      'InflateRect(x, gapModel)' in geom)
check('curved analytical masks use the same dynamic layout policy',
      'AutomaticWindowLayoutPolicy.Resolve(' in geom and 'CreateCurvedAdaptiveWindowPatches' in geom)
check('curved preview prefers trim-aware surface-following quasi-rectangles',
      'quasiRectangularPreview' in geom and 'FindTrimAwareUvPatch(' in geom)
check('curved preview can target module-specific world centres',
      'Point3d? preferredWorldPoint' in geom and 'DistanceTo(preferred)' in geom)
check('curved computational cells remain authoritative for area ownership',
      'Keep cached computational cells authoritative for area/orientation ownership' in geom)

# Grasshopper public control / cache identity.
check('Zones exposes optional SplitWindows boolean input',
      'new("SplitWindows", "SplitWindows"' in gh and 'EawDynamicInputKind.Boolean' in gh)
check('SplitWindows default is false in component SolveInstance',
      'bool splitWindows = false;' in gh)
check('SplitWindows participates in topology/cache fingerprint',
      'SPLIT_WINDOWS_ON' in gh and 'SPLIT_WINDOWS_OFF' in gh)
check('engine report exposes window split state',
      'Split automatic windows:' in engine)

# Compiled portable regression presence.
check('portable regression covers three top-remainder cases',
      'top remainder >= MinZoneHeight becomes a real storey' in tests and
      'short remainder within MaxTopExtension is merged' in tests and
      'remainder above MaxTopExtension remains unzoned' in tests)
check('portable regression covers dynamic window splitting',
      'dynamic automatic window count' in tests and 'SplitWindows=false preserves a single opening module' in tests)

failed = [label for label, ok in checks if not ok]
for label, ok in checks:
    print(('PASS' if ok else 'FAIL') + ' | ' + label)
if failed:
    print(f'HOTFIX11 ATRIUM/WINDOW STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX11 ATRIUM/WINDOW STATIC GATE PASS: {len(checks)}/{len(checks)}')
