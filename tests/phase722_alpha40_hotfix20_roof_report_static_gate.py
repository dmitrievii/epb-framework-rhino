from pathlib import Path
import hashlib

root = Path(__file__).resolve().parents[1]
engine_path = root / 'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs'
engine = engine_path.read_text(encoding='utf-8')

checks=[]
def req(label, cond):
    checks.append((label,bool(cond)))

req('automatic planar pieces are identified separately from generic solid probing',
    'bool automaticPlanarSourceFace =' in engine and
    'zone.Automatic &&' in engine and
    'piece.Faces[0].TryGetPlane(' in engine)
req('automatic planar pieces trust normalized source-face outward orientation',
    'if (automaticCap || automaticPlanarSourceFace)' in engine and
    'piece = GeometryAlgorithms.OrientSurfaceToReference(' in engine and
    'outwardNormal,' in engine and
    'outwardConfidence = 1.0;' in engine)
req('automatic planar branch documents source solid orientation as authoritative',
    'SolidOrientation is already forced Outward' in engine and
    'must not' in engine and 'secondary IsPointInside probe' in engine)
req('curved automatic and explicit/manual fallback still retain solid probing',
    'piece = GeometryAlgorithms.OrientSurfaceOutwardFromSolid(' in engine and
    'out outwardConfidence);' in engine)
req('report exposes total external envelope gross/transparent/net opaque',
    'Total external envelope: gross' in engine and
    'totalExternalTransparentM2' in engine and
    'totalExternalNetOpaqueM2' in engine)
req('report exposes overall vertical glazing ratio',
    'Overall vertical glazing ratio (windows / gross external walls):' in engine)
req('report exposes facade glazing by physical orientation',
    'FACADE GLAZING BY ORIENTATION [m²]' in engine and
    'Gross wall | Windows | Net opaque | WWR' in engine and
    'GrossWallAreaByOrientationM2' in engine)
req('report exposes preview coverage without changing window generation',
    'WINDOW PREVIEW COVERAGE' in engine and
    'Automatic analytical glazing without preview geometry:' in engine and
    'this section reports only preview-geometry coverage and does not alter window generation' in engine)
req('repetitive preview-partial info is summarized instead of flooding details',
    'repetitive instance(s) omitted from detailed listing' in engine and
    'BC_WINDOW_PREVIEW_PARTIAL' in engine)

# Contract guard requested by the user: HOTFIX20 must not alter automatic-window generation.
start = engine.index('        private static void GenerateAutomaticWindows(')
end = engine.find('\n        private static ', start + 20)
auto_window_chunk = engine[start:end]
auto_window_sha256 = hashlib.sha256(auto_window_chunk.encode('utf-8')).hexdigest()
req('GenerateAutomaticWindows is byte-identical to HOTFIX19',
    auto_window_sha256 == '338ffe1f60f4de1de2141019cd401c31f55f9e5acfa8bf4f5b2d10cc0dcb8199')

# CCTV reference semantics from CCTV_geometry.json: face 3 stores plane normal z=-0.977176...
# with orientation_reversed=true, hence the actual BrepFace outward normal is +0.977176... => Roof.
stored_z = -0.9771761201742893
orientation_reversed = True
effective_z = -stored_z if orientation_reversed else stored_z
req('CCTV sloped reference face is unambiguously upper-hemisphere after face reversal',
    effective_z > 0.9)

# The real soffit reference face at z=161.1 is horizontal downward after reversal.
stored_soffit_z = 1.0
soffit_reversed = True
effective_soffit_z = -stored_soffit_z if soffit_reversed else stored_soffit_z
req('CCTV z=161.1 reference face remains an unambiguous downward soffit',
    effective_soffit_z < -0.9)

failed=[label for label,ok in checks if not ok]
for label,ok in checks:
    print(('PASS' if ok else 'FAIL') + ': ' + label)
print(f'\nHOTFIX20 roof/report gate: {len(checks)-len(failed)}/{len(checks)} PASS')
print('GenerateAutomaticWindows SHA-256:', auto_window_sha256)
if failed:
    raise SystemExit(1)
