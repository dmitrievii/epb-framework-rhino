#!/usr/bin/env python3
"""Verify/restore the complete D2 tree from content-addressed history; never overwrite active files."""
import argparse, gzip, hashlib, json, pathlib, tarfile
from history_fallback import HistoricalActiveFiles
ROOT=pathlib.Path(__file__).resolve().parents[2]; H=ROOT/'history'
def need(c,m):
 if not c: raise RuntimeError(m)
def sha(b):return hashlib.sha256(b).hexdigest()
def safe(root,n):
 p=root/pathlib.PurePosixPath(n)
 need(not pathlib.PurePosixPath(n).is_absolute() and p.resolve().is_relative_to(root.resolve()),'Unsafe snapshot path: '+n)
 return p
def main():
 p=argparse.ArgumentParser();p.add_argument('--restore',type=pathlib.Path);p.add_argument('--snapshot',choices=('D2','E'),default='D2');a=p.parse_args();out=a.restore.resolve() if a.restore else None
 with gzip.open(H/('d2-snapshot-index.json.gz' if a.snapshot=='D2' else 'e-snapshot-index.json.gz'),'rt',encoding='utf-8') as f: idx=json.load(f)
 rows=idx['files'];need(idx['format']==('EPB-D2-SNAPSHOT-1' if a.snapshot=='D2' else 'EPB-E-SNAPSHOT-1') and len(rows)==idx['entries']==len({r['path'] for r in rows}),'Snapshot roster mismatch')
 if out:
  need(not out.exists() and not out.is_relative_to(ROOT),'Restore to a new directory outside the package');out.mkdir(parents=True)
 pending={}; done=0; active=HistoricalActiveFiles(ROOT)
 def check_write(row,b):
  nonlocal done
  need(len(b)==row['bytes'] and sha(b)==row['sha256'],'Snapshot hash mismatch: '+row['path'])
  if out:
   p=safe(out,row['path']);p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(b)
  done+=1
 for row in rows:
  if 'activePath' in row:
   check_write(row,active.read(row))
  else:
   need(row['blob']==row['sha256'],'Invalid snapshot blob ID');pending.setdefault(row['blob'],[]).append(row)
 for archive in sorted(H.glob('*-blobs.tar.xz'))+[H/'d2-snapshot.tar.xz',H/'f-snapshot.tar.xz']:
  with tarfile.open(archive,'r|xz') as t:
   for item in t:
    if item.name not in pending:continue
    need(item.isfile(),'Invalid snapshot blob');b=t.extractfile(item).read()
    for row in pending.pop(item.name):check_write(row,b)
 need(not pending and done==len(rows),'Missing snapshot files')
 if out:
  need(len(list(p for p in out.rglob('*') if p.is_file()))==done,'Restored roster mismatch')
 print(json.dumps({'status':'PASS',(a.snapshot.lower()+'_files_verified'):done,'restored_to':str(out) if out else None},indent=2))
if __name__=='__main__':main()
