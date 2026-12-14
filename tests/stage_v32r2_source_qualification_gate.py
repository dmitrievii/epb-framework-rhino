#!/usr/bin/env python3
"""Independent source qualification and fail-closed tamper checks for V3.2R2."""
from pathlib import Path
import hashlib
import json

root = Path(__file__).resolve().parents[1]
spec = root / 'specification' / 'phase7_23'
current = json.loads((spec / 'visualization_v3_2_r2_zone_manager_trace_source_locked.json').read_text())
previous = json.loads((spec / 'visualization_v3_1_trace_canvas_model_transport_source_locked.json').read_text())

assert current['previousSourceCsFingerprintSha256'] == previous['sourceCsFingerprintSha256'], 'historical lock changed'
print('PASS: prior V3.1 qualification unchanged')

entries = sorted((p.relative_to(root).as_posix(), hashlib.sha256(p.read_bytes()).hexdigest())
                 for p in (root / 'src').rglob('*.cs') if not {'obj', 'bin'}.intersection(p.parts))
assert len(entries) == current['sourceCsFileCount'] == 593, 'production source census mismatch'

def tree_hash(pairs):
    return hashlib.sha256(''.join(name + '\t' + digest + '\n' for name,digest in pairs).encode('utf-8')).hexdigest()

assert tree_hash(entries) == current['sourceCsFingerprintSha256'], 'full source hash mismatch'
print('PASS: 593-file exact full-tree source hash')

approved = current['approvedModifiedFiles']
expected = {
    'src/IVANCALC.Eaw.Grasshopper.Contracts/GrasshopperContractCatalog.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
}
assert len(approved) == 3 and {row['path'] for row in approved} == expected, 'reviewed-file allowlist mismatch'
hashes = dict(entries)
for row in approved:
    assert hashes[row['path']] == row['qualifiedSha256'], f'unqualified change: {row["path"]}'
    assert len(row['baselineSha256']) == 64 and row['baselineSha256'] != row['qualifiedSha256'], 'invalid delta evidence'
print('PASS: three exact reviewed modifications qualified')

# Simulate an off-allowlist single-file byte change: the full-tree hash MUST fail.
mutable = entries.copy()
idx = next(i for i,(name,_) in enumerate(mutable) if name.endswith('IVANCALC.Eaw.Core/Model/Zones.cs'))
mutable[idx] = (mutable[idx][0], '0' * 64)
assert tree_hash(mutable) != current['sourceCsFingerprintSha256'], 'off-allowlist tampering accepted'
print('PASS: unreviewed source mutation rejected')
print('V3.2R2 SOURCE QUALIFICATION PASS 4/4')
