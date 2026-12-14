#!/usr/bin/env python3
"""R7G R2 HF3 source-exact regressions for reported CS0103/CS0136 errors.

This is a STATIC negative/positive gate. It cannot prove Roslyn compilation.
Actual production.compile must pass on a .NET-enabled host before release.
"""
from pathlib import Path
from hashlib import sha256
import json
root=Path(__file__).resolve().parents[1]
lock=json.loads((root/'specification/phase7_23/wp23_r7g_r2_hf3_monthly_compile_source_lock.json').read_text())
parent=json.loads((root/'specification/phase7_23/wp23_r7g_r2_hf2_monthly_compile_source_lock.json').read_text())
sha=lambda data:sha256(data).hexdigest()
cs=sorted((x for x in (root/'src').rglob('*.cs') if not {'obj','bin'} & set(x.relative_to(root).parts)), key=lambda x:x.relative_to(root).as_posix())
assert len(cs)==lock['sourceCsFileCount']==683
assert lock['parentSourceCsFingerprintSha256']==parent['sourceCsFingerprintSha256']
assert lock['concreteComponentCount']==parent['concreteComponentCount']==137
assert lock['concreteComponentTypes']==parent['concreteComponentTypes']
changes={d['path']:d for d in lock['changedFiles']}
a='src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024AtNormativeMonthlyContext.cs'
b='src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs'
assert set(changes)=={a,b}
new={fn:(root/fn).read_bytes() for fn in (a,b)}
assert all(sha(new[fn])==changes[fn]['candidateSha256'] for fn in (a,b))
# CS0103: enum comes from the authored namespace of BuildingCreator.Contracts.SurfaceContracts.cs.
contracts=(root/'src/IVANCALC.Eaw.BuildingCreator.Contracts/SurfaceContracts.cs').read_text(encoding='utf-8-sig')
assert 'namespace IVANCALC.Analysis.Contracts' in contracts and 'enum BoundaryConditionKind' in contracts
assert new[a].count(b'using IVANCALC.Analysis.Contracts;\n')==1
assert new[a].count(b'BoundaryConditionKind.Ground')==2
# CS0136: names in the nested R7G branch must not shadow the later AT branch.
text=new[b].decode('utf-8-sig')
start=text.index('                var siaMonthlyEntries=stageDSystemDiagnostics.ToList();')
end=text.index('                return;\n            }\n\n            var at = StageCAt2025AuthoringRuntime.',start)
branch=text[start:end]
for x in ('siaMonthlyEntries','siaMonthlyDiagnostics','siaMonthlyModel'):
    assert 'var '+x+'=' in branch
assert 'var entries=' not in branch and 'var diagnostics=' not in branch and 'var model=' not in branch
assert 'new EawModelGoo(siaMonthlyModel)' in branch
assert 'new EawDiagnosticsGoo(siaMonthlyDiagnostics)' in branch
assert 'AuthoringDiagnostics=siaMonthlyDiagnostics.Entries' in branch
assert 'var entries = at.Diagnostics.Concat' in text[end:]
assert 'var diagnostics = EawDiagnosticsFactory.Build("EPB Model · AT_NORMATIVE"' in text[end:]
# Reconstruct the exact parent C# sources by reverting ONLY the two fixes.
original_a=new[a].replace(b'using IVANCALC.Analysis.Contracts;\n',b'',1)
original_b=bytearray(new[b])
section=branch.replace('siaMonthlyEntries','entries').replace('siaMonthlyDiagnostics','diagnostics').replace('siaMonthlyModel','model')
original_b=bytes(new[b][:len(text[:start].encode('utf-8'))]) + section.encode('utf-8') + bytes(new[b][len(text[:end].encode('utf-8')):])
assert sha(original_a)==changes[a]['parentSha256']
assert sha(original_b)==changes[b]['parentSha256']
fp=lambda overrides:sha(''.join('{}\t{}\n'.format(p.relative_to(root).as_posix(),sha(overrides.get(p.relative_to(root).as_posix(),p.read_bytes()))) for p in cs).encode('ascii'))
assert fp(new)==lock['sourceCsFingerprintSha256']
assert fp({a:original_a,b:original_b})==parent['sourceCsFingerprintSha256']
script=(root/'scripts/BUILD_PERF.ps1').read_text(encoding='utf-8-sig')
assert 'wp23_r7g_r2_hf3_monthly_compile_source_lock.json' in script
assert 'BUILD-PERF R7G R2 HF3' in script
assert 'CHECK_WP23_R7G_R2_HF3_COMPILER_REGRESSIONS.py' in (root/'scripts/CHECK_WP23_BUILD_PERF_R1.py').read_text()
print('HF3 SOURCE-EXACT REGRESSION PASS: 5 reported compiler errors addressed, 2-file delta exact; native Roslyn build NOT executed')
