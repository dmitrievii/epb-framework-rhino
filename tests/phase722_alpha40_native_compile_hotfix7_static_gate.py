from pathlib import Path
import sys
R=Path(__file__).resolve().parents[1]
p=R/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs'
s=p.read_text(encoding='utf-8')
checks=[]
def req(name, cond): checks.append((name,bool(cond)))
header=s.split('namespace IVANCALC.Eaw.Grasshopper.Components;',1)[0]
native=s.split('#if !GRASSHOPPER_STUBS',1)[1] if '#if !GRASSHOPPER_STUBS' in s else ''
req('Stage C imports BuildingCreator boundary-condition contract namespace', 'using IVANCALC.Analysis.Contracts;' in header)
req('native ground recovery still tests Ground boundary condition', 'BoundaryConditionKind.Ground' in native)
req('native ground recovery still tests AdjacentBuilding boundary condition', 'BoundaryConditionKind.AdjacentBuilding' in native)
req('BoundaryConditionKind normative declaration remains in BuildingCreator.Contracts', 'public enum BoundaryConditionKind' in (R/'src/IVANCALC.Eaw.BuildingCreator.Contracts/SurfaceContracts.cs').read_text(encoding='utf-8'))
req('Hotfix6 exact-geometry native ground recovery retained', 'RecoverGroundContactRegionsFromNativeGeometry' in native and 'DuplicateEdgeCurves(true)' in native)
failed=[n for n,ok in checks if not ok]
for n,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
print(f'ALPHA40 HOTFIX7 NATIVE COMPILE STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
