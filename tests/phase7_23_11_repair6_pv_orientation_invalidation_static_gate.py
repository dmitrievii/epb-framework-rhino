from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
cold=read('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
ck('orientation token resolver exists', 'ComputeReferencedOrientationToken' in infra)
ck('orientation token uses live RhinoDoc refresh', 'ResolveLiveReferencedGeometry(source' in infra and 'wasReloaded' in infra)
ck('orientation token uses same signed PV surface resolver', 'EawGeometryAdapter.ResolveSurface(resolved)' in infra)
ck('orientation token includes active normal', 'descriptor.ActiveNormalX' in infra and 'descriptor.ActiveNormalY' in infra and 'descriptor.ActiveNormalZ' in infra)
ck('orientation token includes azimuth and tilt', 'descriptor.AzimuthDegrees' in infra and 'descriptor.TiltDegrees' in infra)
ck('PV subscribes Rhino command-end watcher', 'Rhino.Commands.Command.EndCommand += OnRhinoCommandEnded' in pv)
ck('PV unsubscribes watcher on removal', 'Rhino.Commands.Command.EndCommand -= OnRhinoCommandEnded' in pv and 'RemovedFromDocument' in pv)
ck('command-end compares live orientation token', 'ComputeReferencedOrientationToken(Params.Input[0])' in pv and '_lastReferencedOrientationToken' in pv)
ck('orientation change expires GH solution', 'ScheduleSolution(1, _ => ExpireSolution(false))' in pv)
ck('solve stores current orientation token', '_lastReferencedOrientationToken = referencedOrientationToken' in pv)
ck('new watcher diagnostic exists', 'EAW-STAGED-PV-107' in pv)
ck('106 wording no longer overclaims automatic invalidation', 'during this Grasshopper solution' in pv)
ck('Repair6 cold-load snapshot preferred', 'phase72311Repair6Census' in cold and 'File.Exists(phase72311Repair6Census) ? phase72311Repair6Census' in cold)
for n,o in checks: print(('PASS' if o else 'FAIL'), n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR6 PV ORIENTATION INVALIDATION STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
