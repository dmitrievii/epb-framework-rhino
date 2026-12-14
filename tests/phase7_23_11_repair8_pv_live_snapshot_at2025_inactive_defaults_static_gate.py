from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
manager=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
workflow=read('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')

at_start=workflow.index('private static EawWorkflowDefinition At2025()')
at_end=workflow.index('private static EawWorkflowDefinition Hourly()',at_start)
at=workflow[at_start:at_end]
ck('AT2025 contains Photovoltaic node','N("pv","staged.pv"' in at)
ck('AT2025 Roof feeds PV','L("zone","Roof","pv","PV Surfaces")' in at)
ck('AT2025 PV feeds Zone Manager','L("pv","Photovoltaic","manager","Photovoltaic")' in at)
ck('AT2025 Assignment Plan still feeds EPB Model','L("manager","Assignment Plan","model","Assignment Plan")' in at)

ck('functional active set starts null','private string? _activeSetName=null;' in manager)
ck('system active set starts null','private string? _activeSystemSetName=null;' in manager)
ck('Default remains explicitly selectable while startup stays inactive','if(_systemSets.Any(x=>x.Name==name))' in manager and 'else if(_sets.Any(x=>x.Name==name))' in manager and 'state.IsDefault?null:' not in manager)
ck('deleting custom set returns to no active set','_systemSets.Remove(a);_activeSystemSetName=null;' in manager and '_sets.Remove(a);_activeSetName=null;' in manager)
ck('missing persisted active state defaults null','StageGActiveSet")?NullIfEmpty(reader.GetString("StageGActiveSet")):null' in manager and 'StageGActiveSystemSet")?NullIfEmpty(reader.GetString("StageGActiveSystemSet")):null' in manager)

ck('live immutable PV surface proxy exists','EawLiveReferencedSurfaceProxy : IEawSurfaceGeometryProxy' in infra)
ck('live face snapshot happens before disposal','TryResolveDocumentSurfaceProxy' in infra and 'TryCreateSurfaceProxy(' in infra[infra.index('TryResolveDocumentSurfaceProxy'):infra.index('private static EawLiveReferencedSurfaceProxy? TryCreateSurfaceProxy')] and infra.index('TryCreateSurfaceProxy(',infra.index('TryResolveDocumentSurfaceProxy')) < infra.index('?.Dispose()',infra.index('TryResolveDocumentSurfaceProxy')))
ck('snapshot reads OrientationIsReversed','OrientationIsReversed' in infra and 'if(reversed){nx=-nx;ny=-ny;nz=-nz;}' in infra)
ck('snapshot records natural and signed normals','natural=' in infra and 'signed=' in infra)
ck('PV emits live orientation trace','EAW-STAGED-PV-108' in pv and 'OrientationTrace' in pv)
ck('PV no longer depends on mesh conversion','Mesh.CreateFrom' not in pv and 'Mesh.CreateFrom' not in infra[infra.index('public static class EawRawGrasshopperInput'):infra.index('public interface IEawZoneGeometryProxy')])

for n,o in checks: print(('PASS' if o else 'FAIL'),n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR8/11 PV LIVE SNAPSHOT + AT2025 + INACTIVE-ON-START DEFAULTS STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
