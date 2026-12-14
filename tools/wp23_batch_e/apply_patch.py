#!/usr/bin/env python3
"""SHA-guarded application of WP-23 R4 Batch D to E source patch.
Usage: apply_patch.py <qualified_batch_d_zip> <r4e_patch_zip> <empty_output_directory>
Failure does not mutate the baseline archive or leave a completed target.
"""
from pathlib import Path
import sys,json,hashlib,zipfile,tempfile,shutil

def sha(b):return hashlib.sha256(b).hexdigest()
def safe(n):
    parts=Path(n).parts
    return n and not n.startswith('/') and '..' not in parts and '\\' not in n
if len(sys.argv)!=4:raise SystemExit(__doc__)
base,patch,out=map(Path,sys.argv[1:]);out=out.resolve()
if out.exists():raise SystemExit('Output path must not exist: '+str(out))
with zipfile.ZipFile(base) as b,zipfile.ZipFile(patch) as p:
    m=json.loads(p.read('WP23_R4E_PATCH_MANIFEST.json'))
    assert sha(base.read_bytes())==m['baseline_zip_sha256'],'wrong Batch D source preimage'
    original={x.filename:x for x in b.infolist() if not x.is_dir()}
    changes={e['path']:e for e in m['entries']}
    assert all(safe(x) for x in list(original)+list(changes)),'unsafe path'
    for name,entry in changes.items():
        if entry['operation']=='replace':
            assert name in original and sha(b.read(name))==entry['before_sha256'],'preimage changed: '+name
        elif entry['operation']=='add':
            assert name not in original,'new file already exists: '+name
        else:raise ValueError('unknown operation')
        assert sha(p.read('files/'+name))==entry['after_sha256'],'patch payload damaged: '+name
    with tempfile.TemporaryDirectory(prefix='wp23_r4e_patch_') as t:
        root=Path(t)/'source';root.mkdir()
        for name in sorted(original):
            dest=root/name;dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_bytes(p.read('files/'+name) if name in changes else b.read(name))
        for name in sorted(changes.keys()-original.keys()):
            dest=root/name;dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(p.read('files/'+name))
        assert sum(1 for f in root.rglob('*') if f.is_file())==m['output_file_count'],'file count mismatch'
        shutil.move(str(root),str(out))
print('WP23 R4E patch PASS:',len(changes),'SHA-guarded files; output:',out)
