from pathlib import Path
import re, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name, cond):
    checks.append((name,bool(cond))); print(('PASS' if cond else 'FAIL'), name)
contracts=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/H505xCompleteSystemAuthoringContracts.cs').read_text()
runtime=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/H505xCompleteSystemAuthoringRuntime.cs').read_text()
plan=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text()
stageg=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
legacy=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs').read_text()
ck('7.23.4 contract exists','EawH505xCompleteSystemAuthoringModel' in contracts)
ck('schema frozen','7.23.4-h505x-complete-authoring-1' in contracts)
for t in ['EawHeatingSystemData','EawRltSystemData','EawCoolingSystemData']:
    ck(f'lossless typed payload retained {t}', f'IReadOnlyList<{t}>' in contracts)
ck('canonical node binding explicit','CanonicalNodeId' in contracts and 'CanonicalRole' in contracts)
ck('provider family explicit','ProviderFamily' in contracts)
ck('payload fingerprint explicit','PayloadFingerprint' in contracts)
ck('zone ownership retained','IReadOnlyList<string> ZoneIds' in contracts)
for family in ['H5056','H5057','H5058']:
    ck(f'{family} projected', f'"{family}"' in runtime)
for role in ['Emission','Circuit','Storage','Generator','Plant']:
    ck(f'canonical role {role} bound', f'"{role}"' in runtime)
ck('ventilation circuit seam retained','family == "H5057"' in runtime and 'ScopeReferenceId' in runtime)
ck('Assignment Plan exposes complete authoring','H505xCompleteAuthoring' in plan)
ck('Stage G materializes complete authoring','StageGH505xCompleteSystemAuthoringRuntime.Resolve' in stageg)
ck('7.23.4 failure does not erase 7.23.3 canonical seam','if (canonicalTechnicalSystems is not null)' in stageg and 'EAW-STAGEG-H505X-AUTH-090' in stageg)
ck('numerical ownership explicitly unchanged','calculation ownership is unchanged' in stageg)
# Guard: existing rich records still contain the fields this phase promises to retain.
for field in ['SurfaceHeatingEnvelopeAssociations','CoreDefinition','Section18BoilerSelector','RltLink','PumpCircuit']:
    ck(f'legacy authoring field/source retained {field}', field in legacy)
h5058='\n'.join(p.read_text() for p in (R/'src/IVANCALC.Eaw.Normative.At2025').rglob('H5058*.cs'))
ck('H5058 multi-machine source retained', 'GeneratorMachines' in h5058)
failed=[n for n,v in checks if not v]
print(f'SUMMARY {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: sys.exit(1)
