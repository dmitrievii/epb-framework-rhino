#!/usr/bin/env python3
from __future__ import annotations
import csv,hashlib,json,subprocess,sys
from pathlib import Path
root=Path(sys.argv[1] if len(sys.argv)>1 else Path(__file__).resolve().parents[1])
inv=root/'PACKAGE_INVENTORY_PHASE4_0.csv'; sums=root/'SHA256SUMS_PHASE4_0.txt'; smoke=root/'CLEAN_PACKAGE_SMOKE_PHASE4_0.json'
errors=[]
def check(c,m):
    if not c: errors.append(m)
check(inv.exists(),'inventory missing'); check(sums.exists(),'checksum file missing'); check(smoke.exists(),'smoke file missing')
rows=list(csv.DictReader(inv.open(encoding='utf-8')))
manifest={r['path']:r for r in rows}
excluded={'PACKAGE_INVENTORY_PHASE4_0.csv','SHA256SUMS_PHASE4_0.txt'}
actual={p.relative_to(root).as_posix():p for p in root.rglob('*') if p.is_file() and p.name not in excluded}
check(set(manifest)==set(actual),f'inventory set mismatch missing={sorted(set(manifest)-set(actual))[:5]} extra={sorted(set(actual)-set(manifest))[:5]}')
for rel,p in actual.items():
    r=manifest.get(rel)
    if not r: continue
    data=p.read_bytes(); digest=hashlib.sha256(data).hexdigest()
    check(int(r['size_bytes'])==len(data),f'size mismatch {rel}')
    check(r['sha256']==digest,f'hash mismatch {rel}')
parsed={}
for line in sums.read_text(encoding='utf-8').splitlines():
    if not line.strip(): continue
    digest,rel=line.split('  ',1); parsed[rel]=digest
check(parsed=={rel:r['sha256'] for rel,r in manifest.items()},'SHA256SUMS mismatch')
sm=json.loads(smoke.read_text())
check(sm['status']=='PASS','smoke status')
check(sm['inventoryFiles']==len(rows),f'smoke inventory count {sm["inventoryFiles"]}!={len(rows)}')
check(sm['binObjDirectories']==0,'smoke bin/obj count')
binobj=[p.relative_to(root).as_posix() for p in root.rglob('*') if p.is_dir() and p.name in {'bin','obj'}]
check(not binobj,f'bin/obj present {binobj[:5]}')
pdfs=[p.relative_to(root).as_posix() for p in root.rglob('*.pdf')]
check(pdfs==sm['allowedOriginalPdfArtifacts'],f'PDF set mismatch {pdfs}')
check(sm['licensedStandardsPdfs']==0,'licensed PDF count')
static=subprocess.run([sys.executable,str(root/'scripts/verify_phase4_0_grasshopper_contract.py'),str(root)],capture_output=True,text=True)
check(static.returncode==0,'static verifier failed: '+static.stdout+static.stderr)
if errors:
    for e in errors: print('FAIL:',e,file=sys.stderr)
    raise SystemExit(1)
print('PHASE 4.0 CLEAN PACKAGE VERIFY PASS')
print(f'files={len(rows)} binobj=0 pdfs={len(pdfs)}')
