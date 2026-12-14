from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[1]

def load(rel):
    return json.loads((ROOT / rel).read_text(encoding='utf-8'))

def text(rel):
    return (ROOT / rel).read_text(encoding='utf-8')

old = load('specification/phase7_22/hotfix10_native_build_repair6_monolithic_component_snapshot.json')
new = load('specification/phase7_22/hotfix11_atrium_window_geometry_monolithic_component_snapshot.json')
cold = text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
policy = text('src/IVANCALC.Eaw.BuildingCreator.Core/AutomaticWindowLayoutPolicy.cs')

checks = []
def check(label, cond):
    checks.append((label, bool(cond)))

check('Historical Repair6 census remains frozen at 2803 / 133',
      old.get('assemblyTypeCount') == 2803 and old.get('concreteComponentCount') == 133)
check('Hotfix11 cumulative census is 2805 / 133',
      new.get('assemblyTypeCount') == 2805 and new.get('concreteComponentCount') == 133)
check('Hotfix11 concrete GH component list still contains exactly 133 entries',
      len(new.get('concreteComponentTypes', [])) == 133)
check('Hotfix11 GH component census is byte-semantic equivalent to Repair6 component set',
      new.get('concreteComponentTypes') == old.get('concreteComponentTypes'))
check('Hotfix11 CLR type-count delta is exactly +2',
      new.get('assemblyTypeCount') - old.get('assemblyTypeCount') == 2)
check('The +2 implementation types are the automatic window layout decision and policy',
      'public sealed class AutomaticWindowLayoutDecision' in policy and
      'public static class AutomaticWindowLayoutPolicy' in policy)
check('Cold-load gate declares the Hotfix11 census path',
      'hotfix11_atrium_window_geometry_monolithic_component_snapshot.json' in cold)
check('Cold-load gate prioritizes Hotfix11 census before Repair6 census',
      cold.find('File.Exists(hotfix11Census) ? hotfix11Census') >= 0 and
      cold.find('File.Exists(hotfix11Census) ? hotfix11Census') < cold.find('File.Exists(repair6Census) ? repair6Census'))
check('Hotfix11 census participates in the alpha40 release-family gate',
      'var alpha40 = string.Equals(censusPath, hotfix11Census' in cold)
check('Hotfix11 release identity remains under alpha40 multimethod validation trace',
      str(new.get('release', '')).startswith('0.7.22-alpha.40-phase7.22-multimethod-validation-trace'))

failed = [label for label, ok in checks if not ok]
for label, ok in checks:
    print(('PASS' if ok else 'FAIL') + ' | ' + label)
if failed:
    print(f'HOTFIX11 REPAIR1 COLD-LOAD CENSUS STATIC GATE FAIL: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'HOTFIX11 REPAIR1 COLD-LOAD CENSUS STATIC GATE PASS: {len(checks)}/{len(checks)}')
