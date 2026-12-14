#!/usr/bin/env python3
from pathlib import Path

root = Path(__file__).resolve().parents[1]
engine = root / 'src' / 'IVANCALC.Eaw.BuildingCreator.Rhino' / 'BuildingCreatorEngine.cs'
text = engine.read_text(encoding='utf-8')

checks = []
def check(name, cond):
    if not cond:
        raise SystemExit(f'FAIL | {name}')
    print(f'PASS | {name}')
    checks.append(name)

check('opening dimensions method exists', 'ResolveOpeningDimensionsMetres(' in text)
check('empty-face guard precedes plane use', 'if (geometry.Faces.Count <= 0)' in text)
check('plane is assigned by standalone TryGetPlane guard', 'if (!geometry.Faces[0].TryGetPlane(out Plane plane))' in text)
check('legacy short-circuit definite-assignment pattern removed', 'bool planar = geometry.Faces.Count > 0 && geometry.Faces[0].TryGetPlane(out plane);' not in text)
check('plane normal is used only after successful assignment', text.index('TryGetPlane(out Plane plane)') < text.index('Vector3d normal = plane.Normal'))

print(f'ALPHA40 NATIVE RHINO HOTFIX1 STATIC GATE: {len(checks)}/{len(checks)} PASS')
