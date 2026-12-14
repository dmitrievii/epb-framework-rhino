from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
infra=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
zone=read('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
workflow=read('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
pvtest=read('tests/IVANCALC.Eaw.Grasshopper.Phase67.PvWorkflow.Tests/Program.cs')
ck('GH_Surface document face resolved through live ObjRef face path', (('TryResolveDocumentFace(activeDoc, referenceId, faceIndex)' in infra) or ('TryResolveDocumentSurfaceProxy(activeDoc, referenceId, faceIndex)' in infra)) and 'GetMethod("Face"' in infra)
ck('document face targets BrepFace component index', 'Rhino.Geometry.ComponentIndexType, RhinoCommon' in infra and 'Enum.Parse(componentIndexEnumType, "BrepFace"' in infra)
ck('document ObjRef uses doc + guid + component index', 'ps.Length == 3' in infra and 'ps[2].ParameterType == componentIndexType' in infra)
ck('whole-object ObjRef fallback retained', 'ps.Length == 2' in infra and 'ps[1].ParameterType == typeof(Guid)' in infra)
ck('FindGeometry compatibility fallback retained', 'GetMethod("FindGeometry"' in infra)
ck('signed normal still applies OrientationIsReversed', 'OrientationIsReversed' in infra and 'nx = -nx; ny = -ny; nz = -nz;' in infra)
ck('PV diagnostic describes live document-face path', 'ObjRef.Face()' in pv and ('OrientationIsReversed' in pv or 'active-normal' in pv))
# Verify public ordering locally in source: Roof immediately before Ground.
ck('Zones exposes Roof immediately above Ground', zone.index('p.AddBrepParameter("Roof"') < zone.index('p.AddBrepParameter("Ground"') and zone.index('p.AddBrepParameter("Ground"') - zone.index('p.AddBrepParameter("Roof"') < 500)
ck('Roof is opaque outdoor roof surface-element geometry', 'SurfaceElementKind.OpaqueRoof' in zone and 'BoundaryConditionKind.Outdoors' in zone and 'SurfaceElementGeometry.TryGetValue' in zone)
ck('Roof recipient enables surface-element materialization', 'Params.Output[6].Recipients.Count > 0' in zone and 'MaterializeSurfaceElementBreps' in zone)
ck('stub exposes Roof before Ground', workflow.index('p.AddBrepParameter("Roof","Roof"') < workflow.index('p.AddBrepParameter("Ground","Ground"'))
ck('Systems Renewables connects Roof to PV', 'L("zone","Roof","pv","PV Surfaces")' in workflow)
ck('Systems Renewables connects PV to Zone Manager', 'L("pv","Photovoltaic","manager","Photovoltaic")' in workflow)
ck('Systems Renewables connects Solar Thermal to Zone Manager', 'L("solar-thermal","Solar Thermal","manager","Solar Thermal")' in workflow)
ck('Zone Manager Assignment Plan reaches EPB Model', 'L("manager","Assignment Plan","model","Assignment Plan")' in workflow)
ck('runtime PV workflow test asserts Roof source', 'roofIn.Sources[0].Name == "Roof"' in pvtest)
for n,o in checks: print(('PASS' if o else 'FAIL'), n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR7 PV DOCUMENT FACE + ROOF WORKFLOW STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
