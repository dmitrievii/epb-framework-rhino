from pathlib import Path

root = Path(__file__).resolve().parents[1]
path = root / 'src' / 'IVANCALC.Eaw.BuildingCreator.Rhino' / 'GeometryAlgorithms.cs'
src = path.read_text(encoding='utf-8')

checks = []
def require(label, cond):
    checks.append((label, bool(cond)))
    print(('PASS' if cond else 'FAIL') + ' | ' + label)

method_start = src.index('private static IReadOnlyList<AnalyticalWindowPatch> CreateCurvedAdaptiveWindowPatches(')
method_end = src.index('private static Mesh? CreateCurvedMaskPreviewMesh', method_start)
curved_allocator = src[method_start:method_end]

require('curved allocator removes the historical 0.999 capacity reserve',
        'hostArea * 0.999' not in curved_allocator and 'availableArea * 0.999' not in curved_allocator)
require('curved target clamps only to requested and actual unblocked normalized capacity',
        'double target = Math.Min(targetAreaModel2, availableArea);' in src)
require('exact/full-band curved glazing has an explicit numerical closure tolerance',
        'double fullBandTolerance = Math.Max(tolerance * tolerance, availableArea * 5.0e-6);' in src)
require('full-band glazing is used only when the requested band reaches actual available capacity',
        'targetAreaModel2 >= availableArea - fullBandTolerance' in src)
require('full-band glazing respects manual-opening blockers rather than glazing through them',
        'blockers.Count == 0' in src)
require('full-band analytical ownership is still allocated by local orientation cells',
        'SurfaceAreaMath.AllocateFractionalOrientationOwnership' in src and
        'available.OrderBy(x => x.Key)' in src)
require('full-band curved glazing exposes continuous preview support',
        'CreateCurvedMaskPreviewMesh(available)' in src and 'PreviewMesh = fullPreview' in src)
require('full-band representation has an explicit HOTFIX16 layout identity',
        'CAM16FULLBAND' in src)
require('generic curved/arch UV authoring receives the owner-resolved face-normal sign',
        'domain.ReverseFaceNormalsAgainstOwner == true' in src)
require('trim-aware UV search carries an explicit reverse-face-normal contract',
        'bool reverseFaceNormal,' in src)
require('generic UV candidate normal is corrected with the owner-resolved sign',
        'if (reverseFaceNormal) normal.Reverse();' in src)
require('trim-aware UV area/band coverage applies the same owner-resolved sign',
        'EstimateTrimAwareUvArea(' in src and
        'minimumWallTiltDegrees, reverseFaceNormal)' in src)
require('preview Brep no longer redefines analytical opening orientation ownership',
        'OrientationProfile previewProfile = AnalyzeOrientation(' not in src)
require('preview remains visually oriented to authoritative owner-corrected analytical normal',
        'preview = OrientSurfaceToReference(preview, weighted, tolerance);' in src)
require('full-band preview does not fabricate a separate Brep analytical host',
        'PreviewGeometry = null,' in src and 'Representation = OpeningRepresentationKind.CurvedAdaptiveMask' in src)

failed = [label for label, ok in checks if not ok]
if failed:
    raise SystemExit(f'HOTFIX16 CURVED FULL-BAND/ARCH STATIC GATE FAIL: {len(failed)}/{len(checks)} failed: ' + '; '.join(failed))
print(f'HOTFIX16 CURVED FULL-BAND/ARCH STATIC GATE PASS: {len(checks)}/{len(checks)}')
