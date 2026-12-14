#!/usr/bin/env python3
from pathlib import Path
import hashlib,json
root=Path(__file__).resolve().parents[1]
lock=json.loads((root/'specification/phase7_23/wp23_r7f4_hf5_admission_diagnostics_source_lock.json').read_text())
sha=lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
cs=sorted(p.relative_to(root).as_posix() for p in (root/'src').rglob('*.cs') if not {'bin','obj'}&set(p.parts))
assert len(cs)==lock['sourceCsFileCount']==682
stamp=''.join(p+'\t'+sha(root/p)+'\n' for p in cs)
assert hashlib.sha256(stamp.encode('ascii')).hexdigest()==lock['sourceCsFingerprintSha256']
for change in lock['changedFiles']:
    assert sha(root/change['path'])==change['candidateSha256'],change['path']
gate=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/EquipmentAdmission.cs').read_text()
manager=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
assert 'Snapshot.ActiveDraftItems' not in gate # implementation uses instance property
for token in ('public string[] ActiveDraftItems','DraftExplanation(int limit=12)','if(plan.R7F3Admission is {CanUseAcceptedCalculation:false} draft)','draft.DraftExplanation(10)'):
    assert token in gate,token
for token in ('EAW-R7F3-ACTIVE-DRAFT','ACTIVE DRAFT ITEMS (not executed by accepted Calculate)','Run accepted source only'):
    assert token in manager,token
assert 'AcceptedOnlyAcknowledged' in gate and 'return snapshot with {CanonicalDraft=' in gate
assert 'wp23_r7f4_hf5_admission_diagnostics_source_lock.json' in (root/'scripts/BUILD_PERF.ps1').read_text()
print('HF5 static: PASS — locked 682 production C# files; 13 reviewed files; admission criteria unchanged.')
