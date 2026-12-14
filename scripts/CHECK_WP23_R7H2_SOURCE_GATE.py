#!/usr/bin/env python3
from pathlib import Path
import hashlib,json
r=Path(__file__).resolve().parents[1];h=lambda b:hashlib.sha256(b).hexdigest()
p=json.loads((r/'specification/phase7_23/wp23_r7h6e4e3d8_bulk_air_source_lock.json').read_text());v=json.loads((r/'specification/phase7_23/wp23_r7h6e4e3d9_calculation_freeze_source_lock.json').read_text())
cs=sorted((f.relative_to(r).as_posix(),f) for f in (r/'src').rglob('*.cs') if not {'obj','bin'}&set(f.relative_to(r).parts))
assert len(cs)==v['sourceCsFileCount']==715
assert p['sourceCsFingerprintSha256']==v['parentSourceCsFingerprintSha256']==v['sourceCsFingerprintSha256']
assert h(''.join(f'{n}\t{h(f.read_bytes())}\n' for n,f in cs).encode('ascii'))==v['sourceCsFingerprintSha256']
for x in v['changedFiles']:assert h((r/x['path']).read_bytes())==x['candidateSha256'],x['path']
print('WP-23 R7H6E4E3D9 SOURCE GATE PASS')
