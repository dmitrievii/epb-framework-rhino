from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
goo=read('src/IVANCALC.Eaw.Grasshopper/Goo/TypedGoo.cs')
ck('detailed raw input result exists', 'EawRawGrasshopperInputResult' in infra)
ck('referenced geometry detected', 'IsReferencedGeometry' in infra and 'ReferenceID' in infra)
ck('current RhinoDoc geometry fetched', 'Rhino.RhinoDoc, RhinoCommon' in infra and 'FindGeometry' in infra)
ck('GH_Surface live face index retained', 'FaceIndex' in infra and 'GH_Surface' in infra)
ck('PV uses detailed raw reader before DataAccess fallback', 'ReadVolatileObjectsDetailed(Params.Input[0])' in pv and pv.index('ReadVolatileObjectsDetailed(Params.Input[0])') < pv.index('EawDataAccess.ObjectList(da, 0)'))
ck('PV reports live RhinoDoc path', 'EAW-STAGED-PV-106' in pv)
ck('PV warns unresolved reference refresh', 'EAW-STAGED-PV-014' in pv)
ck('GH_Surface Face preferred before Value', 'sourceType.Name, "GH_Surface"' in infra and infra.index('GetProperty("Face"') < infra.index('GetProperty("Value"', infra.index('private static object Unwrap')))
ck('orientation reversal retained', 'OrientationIsReversed' in infra)
ck('signed tilt retained', 'Math.Acos(Math.Clamp(nz, -1.0, 1.0))' in infra)
ck('diagnostics goo prints entry codes', 'public override string ToString()' in goo and '[{entry.Code}]' in goo)
ck('diagnostics goo prints entry messages', 'entry.Message' in goo)
for n,o in checks: print(('PASS' if o else 'FAIL'), n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR4 PV LIVE REFERENCE STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
