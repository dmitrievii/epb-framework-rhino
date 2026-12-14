#!/usr/bin/env python3
"""Build full source and SHA-preimage guarded patch. Usage: package_release.py D.zip E_dir out_dir"""
from pathlib import Path
import zipfile,hashlib,json,sys

def sha(b):return hashlib.sha256(b).hexdigest()
def eligible(root):
    for p in sorted(root.rglob('*')):
        if p.is_file() and not set(p.relative_to(root).parts)&{'bin','obj','__pycache__','.git','.vs'} and p.suffix!='.pyc':
            yield str(p.relative_to(root)).replace('\\','/'),p
if len(sys.argv)!=4:raise SystemExit(__doc__)
base,root,out=map(Path,sys.argv[1:]);out.mkdir(exist_ok=True,parents=True)
with zipfile.ZipFile(base) as z:
    before={q:z.read(q) for q in z.namelist() if not q.endswith('/')}
now={q:p.read_bytes() for q,p in eligible(root)}
if before.keys()-now.keys():raise ValueError('Baseline deleted: '+str(before.keys()-now.keys()))
entries=[]
for path in sorted(now):
    old=before.get(path)
    if old!=now[path]:entries.append({'path':path,'operation':'add' if old is None else 'replace',
      'before_sha256':None if old is None else sha(old),'after_sha256':sha(now[path]),'after_size':len(now[path])})
manifest={'baseline_zip_sha256':sha(base.read_bytes()),'baseline_file_count':len(before),'output_file_count':len(now),
          'entries':entries,'patch_file_count':len(entries),'changed_existing':sum(e['operation']=='replace' for e in entries),
          'added_files':sum(e['operation']=='add' for e in entries)}
full=out/'WP23_R4E_FULL_SOURCE_CANDIDATE_20261118.zip';patch=out/'WP23_R4E_PATCH_D_TO_E_20261118.zip'
with zipfile.ZipFile(full,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for path in sorted(now):z.writestr(path,now[path])
with zipfile.ZipFile(patch,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    z.writestr('WP23_R4E_PATCH_MANIFEST.json',json.dumps(manifest,indent=2)+'\n')
    for entry in entries:z.writestr('files/'+entry['path'],now[entry['path']])
(out/'WP23_R4E_PATCH_MANIFEST.json').write_text(json.dumps(manifest,indent=2)+'\n')
print(json.dumps({'full_zip':str(full),'full_sha256':sha(full.read_bytes()),'patch_zip':str(patch),
 'patch_sha256':sha(patch.read_bytes()),'baseline_files':len(before),'total_files':len(now),
 'changed':manifest['changed_existing'],'added':manifest['added_files']},indent=2))
