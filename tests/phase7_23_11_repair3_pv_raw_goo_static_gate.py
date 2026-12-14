from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding="utf-8")
def check(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read("src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs")
pv=read("src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs")
repair2=read("tests/phase7_23_11_repair2_pv_orientation_static_gate.py")
check("raw GH input reader exists", "public static class EawRawGrasshopperInput" in infra)
check("reader inspects source parameters", "ReadEnumerableProperty(inputParameter, \"Sources\")" in infra)
check("reader inspects VolatileData", "GetProperty(\"VolatileData\"" in infra)
check("reader flattens AllData", "string.Equals(x.Name, \"AllData\"" in infra)
raw_call = "EawRawGrasshopperInput.ReadVolatileObjects(Params.Input[0])" if "EawRawGrasshopperInput.ReadVolatileObjects(Params.Input[0])" in pv else "EawRawGrasshopperInput.ReadVolatileObjectsDetailed(Params.Input[0])"
check("PV reads raw volatile geometry before DataAccess fallback", raw_call in pv and pv.index(raw_call) < pv.index("EawDataAccess.ObjectList(da, 0)"))
check("PV prefers volatile geometry", "volatileSurfaces.Count > 0 ? volatileSurfaces : fallbackSurfaces" in pv)
check("PV reports raw orientation path", "EAW-STAGED-PV-105" in pv)
check("PV reports object-cast fallback", "EAW-STAGED-PV-013" in pv)
check("Repair2 signed-normal guard retained", "EAW-STAGED-PV-104" in pv and "EAW-STAGED-PV-012" in pv)
check("Repair2 gate retained", "OrientationIsReversed" in infra and "Math.Acos(Math.Clamp(nz, -1.0, 1.0))" in infra)
for name,ok in checks:
    print(("PASS" if ok else "FAIL"), name)
failed=[n for n,ok in checks if not ok]
print(f"PHASE 7.23.11 REPAIR3 PV RAW GOO STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS")
sys.exit(1 if failed else 0)
