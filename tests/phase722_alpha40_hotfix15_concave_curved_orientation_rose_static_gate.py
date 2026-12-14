from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
def text(rel): return (ROOT / rel).read_text(encoding='utf-8')

geom = text('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
stagec = text('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs')
phase44 = text('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
phase44_tests = text('tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests/Program.cs')
contracts = text('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
cold = text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
import json
census = json.loads((ROOT / 'specification/phase7_22/hotfix15_concave_curved_orientation_rose_monolithic_component_snapshot.json').read_text(encoding='utf-8'))

checks=[]
def check(label, cond): checks.append((label, bool(cond)))

check('owner-resolved curved face normal sign is retained in runtime',
      'ReverseFaceNormalsAgainstOwner' in geom and
      'ReverseFaceNormalsAgainstOwner = reverseCurvedNormalsAgainstOwner' in geom)
check('deterministic concave carrier receives authoritative face sign',
      'domain.ReverseFaceNormalsAgainstOwner' in geom and
      'bool? reverseFaceNormalsAgainstOwner' in geom)
check('curved carrier stores one reusable face normal sign',
      'public bool ReverseFaceNormal' in geom and
      'ReverseFaceNormal = reverseFaceNormal' in geom)
check('concave UV band coverage uses the same owner-corrected sign',
      'carrier.ReverseFaceNormal' in geom and
      'bool reverseFaceNormal = false' in geom and
      'if (reverseFaceNormal) normal.Reverse();' in geom)
check('old cross-station normal-dot heuristic is explicitly rejected',
      'normals at different points on a' in geom and
      'requested orientation band' in geom)

check('EawModel carries exact envelope orientation ownership',
      'EnvelopeOrientationAreasM2ByElementId' in contracts and
      'EnvelopeHorizontalUpAreaSquareMetres' in contracts and
      'EnvelopeHorizontalDownAreaSquareMetres' in contracts)
check('StageC materializes BuildingCreator local-normal orientation ownership',
      'BuildEnvelopeOrientationAreas(buildingModel)' in stagec and
      'boundary.NetOpaqueAreaByOrientationM2' in stagec and
      'opening.AreaByOrientationM2' in stagec)
check('StageC includes exact orientation ownership in cache fingerprint',
      'EnvelopeOrientationAreas = envelopeOrientationAreas' in stagec and
      'EnvelopeHorizontalUpArea = horizontalUpArea' in stagec)
check('StageC attaches exact orientation ownership to EawModel',
      'EnvelopeOrientationAreasM2ByElementId = envelopeOrientationAreas' in stagec and
      'EnvelopeHorizontalUpAreaSquareMetres = horizontalUpArea' in stagec)
check('orientation rose prefers exact N/NE/E/SE/S/SW/W/NW areas',
      'AddExactOrientationAreas' in phase44 and
      'model.EnvelopeOrientationAreasM2ByElementId.TryGetValue' in phase44)
check('exact curved opaque areas are not gated by Wall summary class',
      'including curved boundaries whose dominant' in phase44 and
      'if (AddExactOrientationAreas(id, surface.AreaSquareMetres, transparent))' in phase44)
check('mixed-use partition filters exact orientation metadata',
      'EnvelopeOrientationAreasM2ByElementId = host.EnvelopeOrientationAreasM2ByElementId' in phase44 and
      'EnvelopeHorizontalUpAreaSquareMetres = null' in phase44)

check('HOTFIX15 monolithic census is 2807 / 133',
      census.get('assemblyTypeCount') == 2807 and census.get('concreteComponentCount') == 133)
check('HOTFIX15 does not add or remove concrete GH components',
      len(census.get('concreteComponentTypes', [])) == 133)
check('cold-load prefers HOTFIX15 census before HOTFIX11',
      'File.Exists(hotfix15Census) ? hotfix15Census' in cold and
      cold.find('File.Exists(hotfix15Census) ? hotfix15Census') < cold.find('File.Exists(hotfix11Census) ? hotfix11Census'))
check('HOTFIX15 census remains in alpha40 release family',
      str(census.get('release', '')).startswith('0.7.22-alpha.40-phase7.22-multimethod-validation-trace'))

check('compiled Phase44 regression enforces exact curved opaque split',
      'HOTFIX15 exact curved opaque orientation split' in phase44_tests and
      'exactOpaqueFixture.AreaSquareMetres * 0.5' in phase44_tests)
check('compiled Phase44 regression enforces exact curved window split',
      'HOTFIX15 exact curved window orientation split' in phase44_tests and
      'exactTransparentFixture.GrossAreaSquareMetres * 0.5' in phase44_tests)

failed=[label for label,ok in checks if not ok]
for label,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+label)
if failed:
    print(f'HOTFIX15 CONCAVE-CURVED/ORIENTATION-ROSE STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX15 CONCAVE-CURVED/ORIENTATION-ROSE STATIC GATE PASS: {len(checks)}/{len(checks)}')
