#!/usr/bin/env python3
"""Protect numerical evidence before regenerating per-commit package manifests."""
import argparse, hashlib, json, pathlib, subprocess
ROOT = pathlib.Path(__file__).resolve().parents[1]
LOCK = 'docs/engineering/baseline-lock.json'
def verify(base=None):
    p = ROOT / LOCK
    raw = p.read_bytes()
    if base:
        previous = subprocess.check_output(['git','show',base+':'+LOCK], cwd=ROOT)
        if raw != previous:
            raise RuntimeError('Baseline lock changed relative to PR target; require separate human-approved baseline migration.')
    obj = json.loads(raw)
    if obj['format'] != 'EPB-GIT-BASELINE-1': raise RuntimeError('Unexpected baseline format')
    rows = obj['files']; names=set()
    for r in rows:
        n = r['path']; path=(ROOT/n).resolve()
        if n in names or not path.is_relative_to(ROOT) or not path.is_file(): raise RuntimeError('Missing or invalid locked path: '+n)
        names.add(n); data=path.read_bytes()
        if len(data)!=r['bytes'] or hashlib.sha256(data).hexdigest()!=r['sha256']:
            raise RuntimeError('Frozen qualification input changed: '+n)
    print(json.dumps({'status':'PASS_BASELINE_LOCK','files':len(rows),'baseRef':base},indent=2))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--base',help='PR target commit SHA; its lock must remain unchanged');a=p.parse_args();verify(a.base)
