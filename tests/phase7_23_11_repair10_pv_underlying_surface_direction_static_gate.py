from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
start=infra.index('private static EawLiveReferencedSurfaceProxy? TryCreateSurfaceProxy')
end=infra.index('private static double MidInterval', start)
proxy=infra[start:end]
rep_start=infra.index('private static (double Nx, double Ny, double Nz, double U, double V) ResolveRepresentativeNormal')
rep_end=infra.index('private static double ComputeMassProperty', rep_start)
rep=infra[rep_start:rep_end]
ck('live PV proxy resolves underlying surface', 'UnderlyingSurface' in proxy and 'TryResolveUnderlyingNaturalNormal' in proxy)
ck('underlying natural normal is evaluated with NormalAt', 'underlyingType.GetMethod("NormalAt"' in proxy)
ck('face proxy normal is diagnostic only', 'proxyNormal=' in proxy and 'natural=TryResolveUnderlyingNaturalNormal' in proxy)
ck('OrientationIsReversed is applied to underlying normal', 'var nx=naturalX;var ny=naturalY;var nz=naturalZ;' in proxy and 'if(reversed){nx=-nx;ny=-ny;nz=-nz;}' in proxy)
ck('PV-108 exposes proxy and underlying natural normals', 'proxy=(' in proxy and 'natural=(' in proxy and 'signed=(' in proxy)
ck('fallback basis is explicit', 'basis="UnderlyingSurface"' in proxy and 'BrepFaceProxyFallback' in proxy)
ck('PV warns if underlying surface cannot be resolved', 'EAW-STAGED-PV-016' in pv and 'basis=BrepFaceProxyFallback' in pv)
ck('generic Brep adapter also uses underlying surface', 'UnderlyingSurface' in rep and 'normal ??= type.GetMethod("NormalAt"' in rep)
ck('generic Brep adapter applies reversal after underlying normal', 'OrientationIsReversed' in rep and 'if (reversedValue is bool reversed && reversed)' in rep)
ck('no mesh conversion workaround', 'Mesh.CreateFrom' not in proxy and 'Mesh.CreateFrom' not in rep)
for n,o in checks: print(('PASS' if o else 'FAIL'), n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR10 PV UNDERLYING-SURFACE DIRECTION STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
