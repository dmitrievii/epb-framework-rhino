#!/usr/bin/env python3
"""Verify or reconstruct the complete pre-CLEAN source tree from the immutable package."""
import argparse, hashlib, json, pathlib, shutil, tarfile, sys
from history_fallback import HistoricalActiveFiles
ROOT=pathlib.Path(__file__).resolve().parents[2]; HIST=ROOT/'history'; p=argparse.ArgumentParser(); p.add_argument('--restore',type=pathlib.Path,help='New separate directory, must not exist'); a=p.parse_args(); out=a.restore.resolve() if a.restore else None
sha=lambda b:hashlib.sha256(b).hexdigest()
def need(c,m):
 if not c:raise RuntimeError(m)
def safe(root,n):
 p=root/pathlib.PurePosixPath(n);need(p.resolve().is_relative_to(root.resolve()) and not pathlib.PurePosixPath(n).is_absolute(),'Unsafe archive path');return p
def write(path,b):path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(b)
try:
 index=json.loads((HIST/'original-index.json').read_text(encoding='utf-8')); files=index['files']; need(len(files)==index['originalEntries'],'Wrong file roster')
 if out:need(not out.exists(),'Restoration requires a new directory');need(not out.is_relative_to(ROOT),'Restore outside the compact package');out.mkdir(parents=True)
 blobs={}; checked=0; active=HistoricalActiveFiles(ROOT)
 for n,r in files.items():
  if r['activePath'] is not None:
   data=active.read(r)
   if out:write(safe(out,n),data)
   checked+=1
  else:blobs.setdefault(r['blob'],[]).append((n,r))
 for archive in sorted(HIST.glob('*-blobs.tar.xz')):
  with tarfile.open(archive,'r|xz') as t:
   for x in t:
    need(x.isfile() and x.name in blobs,'Unknown or duplicate historical blob: '+x.name);b=t.extractfile(x).read();need(sha(b)==x.name,'Historical SHA mismatch');rows=blobs.pop(x.name)
    for n,r in rows:
     need(r['sha256']==x.name and r['bytes']==len(b),'Historical index mismatch: '+n)
     if out:write(safe(out,n),b)
     checked+=1
 need(not blobs and checked==len(files),'Missing historical content');print(json.dumps({'status':'PASS','original_files_verified':checked,'restored_to':str(out) if out else None},indent=2))
except Exception as e: print('FAIL:',e,file=sys.stderr);sys.exit(1)
