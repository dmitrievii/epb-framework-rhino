#!/usr/bin/env python3
"""Build exact R4E->R5 SHA-preimage patch and R5 full source ZIP.
Usage: python tools/wp23_r5/package_release.py <R4E-full.zip> <R5-source> <output-dir>
"""
from pathlib import Path
import sys,hashlib,json,zipfile

def sha(b):return hashlib.sha256(b).hexdigest()
def gather(root):
    return {p.relative_to(root).as_posix():p.read_bytes() for p in root.rglob('*')
            if p.is_file() and not set(p.relative_to(root).parts)&{'bin','obj','__pycache__','.git','.vs'} and p.suffix!='.pyc'}
if __name__=='__main__':
    if len(sys.argv)!=4:raise SystemExit(__doc__)
    base,root,out=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(base) as z:old={n:z.read(n) for n in z.namelist() if not n.endswith('/')}
    now=gather(root)
    if set(old)-set(now):raise ValueError('Pre-existing source removed: '+repr(sorted(set(old)-set(now))[:10]))
    entries=[]
    for n in sorted(now):
        before=old.get(n); after=now[n]
        if before!=after:
            entries.append({'path':n,'operation':'add' if before is None else 'replace',
                            'before_sha256':sha(before) if before is not None else None,
                            'after_sha256':sha(after),'after_size':len(after)})
    manifest={'schema':'WP23_R5_PATCH_V1','baseline_zip_sha256':sha(base.read_bytes()),
              'baseline_file_count':len(old),'output_file_count':len(now),
              'patch_file_count':len(entries),'entries':entries}
    full=out/'WP23_R5_FULL_SOURCE_CANDIDATE_20261118.zip'
    patch=out/'WP23_R5_PATCH_R4E_TO_R5_20261118.zip'
    with zipfile.ZipFile(full,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for n in sorted(now):z.writestr(n,now[n])
    with zipfile.ZipFile(patch,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        z.writestr('WP23_R5_PATCH_MANIFEST.json',json.dumps(manifest,indent=2)+'\n')
        for e in entries:z.writestr('files/'+e['path'],now[e['path']])
    (out/'WP23_R5_PATCH_MANIFEST.json').write_text(json.dumps(manifest,indent=2)+'\n')
    print(json.dumps({'status':'PACKAGED','baseline_sha256':manifest['baseline_zip_sha256'],
        'full_zip':str(full),'full_sha256':sha(full.read_bytes()),
        'patch_zip':str(patch),'patch_sha256':sha(patch.read_bytes()),
        'baseline_count':len(old),'output_count':len(now),
        'changed':sum(e['operation']=='replace' for e in entries),
        'added':sum(e['operation']=='add' for e in entries)},indent=2))
