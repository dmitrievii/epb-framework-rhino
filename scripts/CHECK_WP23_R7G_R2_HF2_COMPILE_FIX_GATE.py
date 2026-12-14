#!/usr/bin/env python3
"""Static release-identity and exact C# syntax-error correction check.

This is not a substitute for Roslyn compilation or Rhino execution.
"""
from pathlib import Path
import hashlib, json
root = Path(__file__).resolve().parents[1]
sha = lambda data: hashlib.sha256(data).hexdigest()
read = lambda p: (root/p).read_bytes()
lock = json.loads(read('specification/phase7_23/wp23_r7g_r2_hf2_monthly_compile_source_lock.json'))
parent = json.loads(read('specification/phase7_23/wp23_r7g_r2_hf1_visible_hvac_scope_source_lock.json'))
original_r2 = json.loads(read('specification/phase7_23/wp23_r7g_r2_sia_at_monthly_source_lock.json'))
cs = 'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalMonthlyThermalSolver.cs'
files = sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs')
               if not {'bin','obj'}.intersection(p.relative_to(root).parts))
assert len(files) == lock['sourceCsFileCount'] == parent['sourceCsFileCount'] == 683
assert lock['parentSourceCsFingerprintSha256'] == parent['sourceCsFingerprintSha256']
assert lock['concreteComponentCount'] == parent['concreteComponentCount'] == 137
assert lock['concreteComponentTypes'] == parent['concreteComponentTypes']
source = read(cs)
fixed = b'Climate source: "+climateProvenance,\n'
old = b'Climate source: "+climateProvenance,"\n'
assert source.count(fixed) == 1, 'fixed diagnostic missing or duplicated'
assert old not in source, 'C# CS1010 newline-in-constant defect has returned'
parent_source = source.replace(fixed,old)
assert len(parent_source) == len(source)+1, 'change must remove exactly one stray quote'
r2_changed = {item['path']:item for item in original_r2['changedFiles']}
assert cs in r2_changed
assert sha(parent_source) == r2_changed[cs]['candidateSha256'], 'unexpected solver changes beyond 1-character correction'
assert lock['changedFiles'] == [{
    'path':cs,'parentSha256':sha(parent_source),'candidateSha256':sha(source)
}]
fp = lambda substituted: sha(''.join(
    '{}\t{}\n'.format(name,sha(substituted if name == cs else path.read_bytes()))
    for name,path in files).encode('ascii'))
assert fp(source) == lock['sourceCsFingerprintSha256'], 'HF2 source lock mismatch'
assert fp(parent_source) == parent['sourceCsFingerprintSha256'], 'HF1 parent source fingerprint mismatch'
text=source.decode('utf-8-sig')
block=text.split('var diagnostics=new[]{',1)[1].split('var result=new',1)[0]
assert block.count('"P3_') == 5, 'expected five monthly diagnostic strings'
assert '"P3_METHOD_OWNER:' in block and '"P3_SOLAR_CONTROL_SOURCE:' in block
assert '"P3_BOUNDARY:' in block and '"P3_NO_DOUBLE_COUNTING:' in block
# Keep the actual HF1 UI fix and R7G temperature-policy controls unchanged.
ui=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').decode('utf-8-sig')
assert 'workspace is "Heating" or "Cooling" || draft is {HasDraft:true}' in ui
assert 'new("R7G:HourlyMode","Hourly HVAC temperature response"' in ui
script=read('scripts/BUILD_PERF.ps1').decode('utf-8-sig')
assert "wp23_r7g_r2_hf2_monthly_compile_source_lock.json" in script
assert "BUILD-PERF R7G R2 HF2" in script
assert 'CHECK_WP23_R7G_R2_HF2_COMPILE_FIX_GATE.py' in read('scripts/CHECK_WP23_BUILD_PERF_R1.py').decode('utf-8-sig')
print('WP-23 R7G R2 HF2 EXACT-SOURCE STATIC GATE PASS: one-character C# syntax fix, 683 files, 137 components; native compilation unverified')
