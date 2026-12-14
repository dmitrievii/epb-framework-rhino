from pathlib import Path
import hashlib

ROOT=Path(__file__).resolve().parents[1]
comp=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
goo=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text(encoding='utf-8')
test=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG1.Tests/Program.cs').read_text(encoding='utf-8')
engine=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
checks=[]
def C(ok,msg):
    checks.append((ok,msg));print(('PASS: ' if ok else 'FAIL: ')+msg)

C('GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)' in comp,'Zone Set/Manager display lookup no longer assumes unique display text')
C("Zone selector '{token}' is ambiguous" in comp,'ambiguous text selector fails closed instead of choosing a duplicate arbitrarily')
C(('var rawExternal=EawDataAccess.ObjectList(da,4);' in comp and 'rawExternal.Count==0' in comp) or ('p.AddGenericParameter("Building Model","Model"' in comp and 'p.AddGenericParameter("Selection"' not in comp),'Zone Manager avoids external Selection resolution (Hotfix24 removes the external Selection input entirely)')
C('siblings.Length <= 1' in goo and '· Zone' in goo,'duplicate automatic-zone ExternalKeys are disambiguated in display names')
C('BLD_TEST_L09' in test and 'duplicate automatic-storey ExternalKeys receive unique display names' in test,'runtime regression fixture covers split storey duplicate ExternalKey')
C('Zone Manager accepts duplicate level ExternalKeys without dictionary collision' in test,'runtime regression explicitly covers reported dictionary collision')
# Scope guard: window engine file is not part of HOTFIX21 changes; compare to HOTFIX20 expected source hash.
expected='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab'
actual=hashlib.sha256(engine).hexdigest()
C(actual==expected,f'BuildingCreatorEngine/window-generation source remains byte-identical to HOTFIX20 ({actual})')

failed=[m for ok,m in checks if not ok]
if failed:
    raise SystemExit(f'HOTFIX21 gate FAILED: {len(failed)}/{len(checks)}')
print(f'\nHOTFIX21 Zone Manager duplicate-key gate: {len(checks)}/{len(checks)} PASS')
