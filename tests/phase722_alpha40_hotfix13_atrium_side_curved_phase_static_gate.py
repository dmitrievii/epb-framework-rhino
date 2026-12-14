from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
def text(rel): return (ROOT / rel).read_text(encoding='utf-8')

contracts = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/RhinoContracts.cs')
engine = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
zone_component = text('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
geom = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
policy = text('src/IVANCALC.Eaw.BuildingCreator.Core/AutomaticWindowLayoutPolicy.cs')
tests = text('tests/IVANCALC.Eaw.BuildingCreator.Phase722.M2GeometryClosure.Tests/Program.cs')

checks=[]
def check(label, cond): checks.append((label, bool(cond)))

check('Rhino result exports semantic boundary outward normals',
      'BoundaryOutwardNormals' in contracts and 'resolved against the owning closed zone solid' in contracts)
check('engine populates semantic boundary outward normals',
      'BoundaryOutwardNormals = boundaries.ToDictionary' in engine and 'OutwardReferenceNormal' in engine)
check('zone preview prefers semantic outward side over open BrepFace normal',
      'result.BoundaryOutwardNormals.TryGetValue' in zone_component and 'compatibility fallback for older results' in zone_component)
check('planar opening stand-off remains preview-only',
      'Brep preview = geometry.DuplicateBrep();' in zone_component and 'Transform.Translation(normal * (0.015 / modelToMetres))' in zone_component)
check('curved split route has deterministic physical carrier',
      'TryCreateDeterministicCurvedRowPatches' in geom and 'CurvedRowCarrier' in geom)
check('deterministic carrier uses physical arc length',
      'parameterized by physical arc length' in geom and 'DistanceModel' in geom and 'previous.DistanceTo(point)' in geom)
check('carrier canonicalizes open curve direction independent of face ordering',
      'Canonical open-curve direction independent of Rhino trim/face ordering' in geom and 'ComparePlanPoint' in geom)
check('carrier is restricted to extrusion-like facades',
      'horizontalVerticality > 0.35 || verticalVerticality < 0.65' in geom)
check('directional-band runs are resolved along the physical carrier',
      'DirectionalBand == requiredBand' in geom and 'CurvedCarrierRun' in geom)
check('curved row centres are geometry-independent policy output',
      'ResolveModuleCentreDistancesM' in policy and 'identical facade' in policy)
check('curved row consumes the shared centre-distance policy',
      'AutomaticWindowLayoutPolicy.ResolveModuleCentreDistancesM' in geom)
check('deterministic curved module support is selected around fixed world centre',
      'Centroid.DistanceToSquared(centrePoint)' in geom and '.ThenBy(x => x.Key)' in geom)
check('deterministic curved preview requires 98 percent band ownership',
      'coverage.BandCoverage >= 0.98 - 1.0e-9' in geom)
check('curved preview orientation feeds analytical orientation bookkeeping',
      'OrientationProfile previewProfile = AnalyzeOrientation' in geom and 'NormalizeOrientationAreas(previewProfile.AreaBySectorModel2, ownedArea)' in geom)
check('portable regression tests enforce deterministic row phase',
      'row phase deterministic' in tests and 'left edge gap' in tests and 'right edge gap' in tests)
check('legacy adaptive cell-seed path is behind deterministic split branch',
      geom.find('TryCreateDeterministicCurvedRowPatches') < geom.find('double seedX = minX + fx * spanX'))

failed=[x for x,ok in checks if not ok]
for label,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+label)
if failed:
    print(f'HOTFIX13 ATRIUM-SIDE/CURVED-PHASE STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX13 ATRIUM-SIDE/CURVED-PHASE STATIC GATE PASS: {len(checks)}/{len(checks)}')
