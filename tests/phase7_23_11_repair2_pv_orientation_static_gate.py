from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def check(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
unwrap=infra[infra.index('private static object Unwrap(object source)'):infra.index('private static (double FloorAreaSquareMetres', infra.index('private static object Unwrap(object source)'))]
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
phase44=read('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
contracts=read('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')

check('GH geometric goo orientation-aware Face/Value is preserved before ScriptVariable',
      'preserve Grasshopper geometric-goo orientation metadata' in unwrap
      and 'GetProperty("Value"' in unwrap
      and unwrap.index('GetProperty("Value"') < unwrap.index('goo.ScriptVariable()')
      and ('GetProperty("Face"' not in unwrap or unwrap.index('GetProperty("Face"') < unwrap.index('GetProperty("Value"')))
check('BrepFace reversal flag is explicitly honored',
      'OrientationIsReversed' in infra and 'if (reversedValue is bool reversed && reversed)' in infra)
check('Signed normal is used for tilt', 'Math.Acos(Math.Clamp(nz, -1.0, 1.0))' in infra and 'Math.Abs(nz)' not in infra)
check('Active normal participates in geometry fingerprint', 'ActiveNormal = new[] { nx, ny, nz }' in infra)
check('PV descriptor preserves active normal xyz', all(x in contracts for x in ['ActiveNormalX','ActiveNormalY','ActiveNormalZ','ActiveFaceDirection']))
check('Stage-D PV reports resolved orientation per surface', 'EAW-STAGED-PV-104' in pv and 'active normal=' in pv and 'direction=' in pv)
check('Stage-D PV fails closed on downward active face', 'EAW-STAGED-PV-012' in pv and 'Dir → Flip' in pv)
check('Downward PV remains guarded at calculation materialization seam', 'PV active face points downward' in phase44 and 'surface.ActiveNormalZ is < -1e-9' in phase44)
check('PV materialization fingerprint retains active normal', all(x in phase44 for x in ['surface.ActiveNormalX','surface.ActiveNormalY','surface.ActiveNormalZ']))

for name,ok in checks:
    print(('PASS' if ok else 'FAIL'), name)
failed=[n for n,ok in checks if not ok]
print(f'PHASE 7.23.11 REPAIR2 PV ORIENTATION STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
