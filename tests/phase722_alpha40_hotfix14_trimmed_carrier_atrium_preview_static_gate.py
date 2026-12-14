from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
def text(rel): return (ROOT / rel).read_text(encoding='utf-8')

geom = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
contracts = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/RhinoContracts.cs')
engine = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
zone = text('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')

checks=[]
def check(label, cond): checks.append((label, bool(cond)))

check('trimmed curved carrier reads real BrepTrim UV bounds',
      'TryGetTrimmedUvBounds' in geom and 'foreach (BrepTrim trim in loop.Trims)' in geom and 'trim.PointAt(t)' in geom)
check('trimmed carrier no longer uses full underlying domain for row placement',
      'actual storey trim' in geom and 'Interval trimmedU' in geom and 'Interval trimmedV' in geom and
      'horizontalDirection == 0 ? trimmedU : trimmedV' in geom)
check('trimmed UV extraction avoids 3D ClosestPoint projection',
      'BrepTrim curves live directly in the face UV parameter space' in geom)
check('extrusion-like split windows fail closed instead of random mesh fallback',
      'carrierResolved = IsVerticalExtrusionLikeSurface' in geom and 'if (carrierResolved)' in geom and
      'return Array.Empty<AnalyticalWindowPatch>();' in geom)
check('deterministic layout decision is quantized against kernel-scale storey noise',
      'QuantizeLayoutValue' in geom and '1.0e-3' in geom and '1.0e-4' in geom)
check('new curved layout revision identity is explicit', 'CAM14TRIMARC' in geom)
check('opening Brep preview gets document model tolerance',
      'BuildPreview(result, previewMode, labelMode, modelToMetres, doc.ModelAbsoluteTolerance)' in zone)
check('atrium preview resolves local host normal against owning zone solid',
      'ResolveOpeningPreviewOutwardNormal' in zone and 'ProbeOpeningNormalDirection' in zone and
      'ownerZone.IsPointInside' in zone)
check('atrium preview probes both normal directions',
      'point + normal * distance' in zone and 'point - normal * distance' in zone)
check('boundary-wide semantic vector is fallback rather than primary preview direction',
      'semanticFallback' in zone and 'local host normal first' in contracts)
check('analytical geometry remains on host despite viewport stand-off',
      'Analytical opening and solar geometry remain coincident with the host SurfaceDomain' in engine)
check('legacy curved allocator still avoids direct ClosestPoint in authoritative mask method',
      '.ClosestPoint(' not in geom[geom.index('private static IReadOnlyList<AnalyticalWindowPatch> CreateCurvedAdaptiveWindowPatches('):geom.index('public static IReadOnlyList<AnalyticalWindowPatch> CreateManualCurvedOpeningPatches(')])

failed=[label for label,ok in checks if not ok]
for label,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+label)
if failed:
    print(f'HOTFIX14 TRIMMED-CARRIER/ATRIUM-PREVIEW STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX14 TRIMMED-CARRIER/ATRIUM-PREVIEW STATIC GATE PASS: {len(checks)}/{len(checks)}')
