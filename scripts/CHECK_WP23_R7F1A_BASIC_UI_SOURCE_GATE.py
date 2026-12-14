#!/usr/bin/env python3
from pathlib import Path
import hashlib,json
root=Path(__file__).resolve().parents[1]
lock=json.loads((root/'specification/phase7_23/wp23_r7f1a_basic_ui_source_lock.json').read_text())
sha=lambda b:hashlib.sha256(b).hexdigest()
source=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'obj','bin'}.intersection(p.relative_to(root).parts))
assert len(source)==lock['sourceCsFileCount']
assert sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in source).encode())==lock['sourceCsFingerprintSha256']
for row in lock['modifiedParentFiles']:assert sha((root/row['path']).read_bytes())==row['candidateSha256']
print('WP23 R7F1A SOURCE LOCK PASS',len(source),'C# files')
