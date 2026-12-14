#!/usr/bin/env python3
"""Apply R5 SHA-preimage guarded patch; requires exact original R4E source ZIP.
Usage: python apply_patch.py <R4E-full.zip> <R5-patch.zip> <NEW-out-directory>
"""
from pathlib import Path
import sys,hashlib,zipfile,json,shutil,tempfile

def sha(b):return hashlib.sha256(b).hexdigest()
def safe(path):
    return path and not path.startswith('/') and '\\' not in path and '..' not in Path(path).parts
if __name__=='__main__':
    if len(sys.argv)!=4:raise SystemExit(__doc__)
    baseline,patch,out=map(Path,sys.argv[1:]);out=out.resolve()
    if out.exists():raise SystemExit('Destination exists: '+str(out))
    with zipfile.ZipFile(baseline) as b,zipfile.ZipFile(patch) as p:
        m=json.loads(p.read('WP23_R5_PATCH_MANIFEST.json'))
        assert sha(baseline.read_bytes())==m['baseline_zip_sha256'],'Wrong R4E preimage ZIP'
        old={n:b.read(n) for n in b.namelist() if not n.endswith('/')}
        entries=m['entries'];d={e['path']:e for e in entries}
        assert len(d)==len(entries),'Duplicate patch paths'
        assert all(safe(n) for n in set(old)|set(d)),'Unsafe archive path'
        for n,e in d.items():
            if e['operation']=='replace':assert n in old and sha(old[n])==e['before_sha256'],'Preimage mismatch '+n
            elif e['operation']=='add':assert n not in old,'Already exists '+n
            else:raise AssertionError('Unknown patch operation')
            assert sha(p.read('files/'+n))==e['after_sha256'],'Damaged patch '+n
        with tempfile.TemporaryDirectory(prefix='wp23_r5_') as td:
            root=Path(td)/'source';root.mkdir()
            for n in sorted(set(old)|set(d)):
                dst=root/n;dst.parent.mkdir(parents=True,exist_ok=True)
                dst.write_bytes(p.read('files/'+n) if n in d else old[n])
            assert sum(1 for f in root.rglob('*') if f.is_file())==m['output_file_count']
            shutil.move(str(root),out)
    print('WP23-R5 VERIFIED PATCH PASS',len(d),'files, restored into',out)
