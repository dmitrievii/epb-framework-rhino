from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
program = (root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text(encoding='utf-8')
snapshot_path = root/'specification/phase7_22/hotfix21_repair1_coldload_census_monolithic_component_snapshot.json'
snapshot = json.loads(snapshot_path.read_text(encoding='utf-8'))
checks=[]
def ck(name, ok):
    checks.append((name, bool(ok)))

ck('HOTFIX21 Repair1 census exists', snapshot_path.exists())
ck('HOTFIX21 Repair1 census is selected before historical HOTFIX15 census',
   'File.Exists(hotfix21Repair1Census) ? hotfix21Repair1Census' in program and
   program.find('File.Exists(hotfix21Repair1Census) ? hotfix21Repair1Census') < program.find('File.Exists(hotfix15Census) ? hotfix15Census'))
ck('compiler-generated types are excluded from strict stable census',
   'CompilerGeneratedAttribute' in program and 'sourceDefinedTypes' in program)
ck('sourceTypeCount drives strict current census when present',
   'TryGetProperty("sourceTypeCount"' in program and 'source-defined type count differs' in program)
ck('legacy census exact raw count remains supported',
   'else if (types.Length != declaredAssemblyTypeCount)' in program)
ck('current stable source-defined type census is 1818', snapshot.get('sourceTypeCount') == 1818)
ck('current concrete component census remains 133', snapshot.get('concreteComponentCount') == 133 and len(snapshot.get('concreteComponentTypes',[])) == 133)
ck('raw assembly count is explicitly informational/compiler-dependent',
   snapshot.get('assemblyTypeCountPolicy','').startswith('informational'))
ck('HOTFIX21 Repair1 release remains Alpha40',
   snapshot.get('release','').startswith('0.7.22-alpha.40-phase7.22-multimethod-validation-trace'))

for name, ok in checks:
    print(('PASS' if ok else 'FAIL') + ': ' + name)
if not all(ok for _,ok in checks):
    raise SystemExit(1)
print(f'PASS: HOTFIX21 Repair1 cold-load census static gate ({len(checks)}/{len(checks)})')
