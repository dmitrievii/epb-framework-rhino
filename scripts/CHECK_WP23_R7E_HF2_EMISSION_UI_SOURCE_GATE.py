#!/usr/bin/env python3
"""WP23 R7E HF2 source lock: run from any directory; no external dependencies."""
import hashlib,json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
lock=json.loads((root/'specification/phase7_23/wp23_r7e_hf2_en15316_2_emission_ui_source_lock.json').read_text())
sha=lambda b: hashlib.sha256(b).hexdigest()
source=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not any(x in ('obj','bin') for x in p.relative_to(root).parts))
assert len(source)==lock['sourceCsFileCount'], 'unexpected C# file count'
roster=''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in source)
assert sha(roster.encode())==lock['sourceCsFingerprintSha256'], 'source roster hash mismatch'
for item in lock['approvedModifiedSourceFiles']:
    assert sha((root/item['path']).read_bytes())==item['qualifiedSha256'], 'reviewed source has changed'
main=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
assert 'IsEn2OverviewFieldForUi' in main
assert '_expandedEn2SourceFields' in main
assert 'Add("HeatingEmitterLoss"' not in main
assert 'Add("HeatingControlLoss"' not in main
assert 'Add("HeatingAccountingLoss"' not in main
print('WP23 R7E HF2 SOURCE LOCK PASS',len(source),'C# source files')
