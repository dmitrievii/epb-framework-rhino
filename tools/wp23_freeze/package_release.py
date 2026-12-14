#!/usr/bin/env python3
"""Create reproducible WP23 R0 full source, delta and evidence ZIPs.
No production source mutation. R2 release is the last sealed version, R3 is test-worktree candidate.
"""
import argparse,hashlib,json,os,zipfile
from pathlib import Path
EXCLUDE={'.git','.vs','bin','obj','__pycache__','.pytest_cache'}
def source_files(root):
 for p in sorted(root.rglob('*')):
  if p.is_file() and not EXCLUDE.intersection(p.relative_to(root).parts):
   if p.relative_to(root).parts[0] not in ('dist','packages'):yield p

def main():
 p=argparse.ArgumentParser();p.add_argument('repo_root');p.add_argument('r2_root');p.add_argument('evidence');p.add_argument('output_dir');args=p.parse_args()
 repo=Path(args.repo_root).resolve();r2=Path(args.r2_root).resolve();evidence=Path(args.evidence).resolve();dest=Path(args.output_dir).resolve();dest.mkdir(parents=True,exist_ok=True)
 prefix='WP23_R0_';paths={
 'full':dest/(prefix+'FULL_SOURCE_CANDIDATE_20261117.zip'),
 'patch':dest/(prefix+'PATCH_OVER_WP22_R2_20261117.zip'),
 'evidence':dest/(prefix+'COMPATIBILITY_EVIDENCE_20261117.zip')}
 entries=list(source_files(repo));changed=[]
 for f in entries:
  rel=f.relative_to(repo);prev=r2/rel
  if not prev.is_file() or hashlib.sha256(f.read_bytes()).digest()!=hashlib.sha256(prev.read_bytes()).digest():changed.append(f)
 def make_zip(path,files,base,extra=None):
  with zipfile.ZipFile(path,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
   for f in files:
    r=f.relative_to(base).as_posix();z.write(f,r)
   if extra:
    for f,r in extra:z.write(f,r)
  with zipfile.ZipFile(path) as z:
   bad=z.testzip()
   if bad:raise RuntimeError(f'{path}: CRC failed at {bad}')
  return {'file':str(path),'bytes':path.stat().st_size,'files':len(files)+(len(extra) if extra else 0),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'crc_pass':True}
 full=make_zip(paths['full'],entries,repo)
 patch=make_zip(paths['patch'],changed,repo)
 ev=make_zip(paths['evidence'],[x for x in sorted(evidence.iterdir()) if x.is_file()],evidence)
 result={'full':full,'patch':patch,'evidence':ev,'r2_to_r3_changed_or_added_files':len(changed), 'note':'Patch includes WP22 R3 worktree test files as well as WP23 R0 read-only tools; src C# intentionally unchanged.'}
 (dest/'WP23_R0_PACKAGE_MANIFEST.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n')
 print(json.dumps(result,ensure_ascii=False,indent=2))
if __name__=='__main__':main()
