from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding="utf-8")
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read("src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs")
pv=read("src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs")
h5050=read("src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs")
start=infra.index("private static EawLiveReferencedSurfaceProxy? TryResolveDocumentSurfaceProxy")
end=infra.index("private static EawLiveReferencedSurfaceProxy? TryCreateSurfaceProxy", start)
resolver=infra[start:end]
ck("ObjRef.Face is primary live face source", 'ObjRef.Face/WholeObject' in resolver and 'GetMethod("Face"' in resolver)
ck("ObjRef.Face is evaluated before parent Brep fallback", resolver.index('GetMethod("Face"') < resolver.index('GetMethod("Brep"'))
ck("parent Brep face remains compatibility fallback", 'ObjRef.Brep/FacesFallback' in resolver and 'fallbackRef' in resolver)
ck("active normal still follows McNeel BrepFace rule", 'OrientationIsReversed' in infra and 'if(reversed){nx=-nx;ny=-ny;nz=-nz;}' in infra)
ck("PV diagnostic names ObjRef.Face primary path", 'snapshotted from live ObjRef.Face()' in pv and 'parent-Brep face lookup is compatibility fallback only' in pv)
ck("PV orientation trace retained", 'EAW-STAGED-PV-108' in pv and 'natural=' in infra and 'signed=' in infra)
ck("Brep fallback is explicitly warned", 'EAW-STAGED-PV-015' in pv and 'ObjRef.Brep/FacesFallback' in pv)
ck("orientation token uses same resolved active normal", 'EawGeometryAdapter.ResolveSurface(resolved)' in infra and 'descriptor.ActiveNormalX' in infra)
ck("downstream climate owns PV orientation", 'new SurfaceOrientation(x.SurfaceId, x.AzimuthDegrees, x.TiltDegrees)' in h5050)
ck("PV generation consumes oriented climate surface", 'climate.GetSurface(surface.SurfaceId).MonthlyIrradiationKWhPerSquareMetre' in h5050 and 'PhotovoltaicGrossYield(' in h5050)
ck("no mesh workaround introduced", 'Mesh.CreateFrom' not in pv and 'Mesh.CreateFrom' not in infra[start:end])
for n,o in checks: print(("PASS" if o else "FAIL"),n)
failed=[n for n,o in checks if not o]
print(f"PHASE 7.23.11 REPAIR9 PV OBJREF.FACE DIRECTION STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS")
sys.exit(1 if failed else 0)
