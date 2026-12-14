#!/usr/bin/env python3
from pathlib import Path
import json,hashlib
root=Path(__file__).resolve().parents[1]
lock=json.loads((root/'specification/phase7_23/wp23_r7f4_hf3_manual_boundary_source_lock.json').read_text())
sha=lambda b:hashlib.sha256(b).hexdigest()
source=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'obj','bin'}.intersection(p.relative_to(root).parts))
assert len(source)==lock['sourceCsFileCount']
assert sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in source).encode())==lock['sourceCsFingerprintSha256']
for row in lock['changedFiles']:assert sha((root/row['path']).read_bytes())==row['candidateSha256'],row['path']
assert lock['sourceBaseline']=='WP23_R7F4_HF2'
print('WP23 R7F4 HF3 SOURCE LOCK PASS',len(source),'C# files')
