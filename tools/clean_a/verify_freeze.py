#!/usr/bin/env python3
"""Verify the CLEAN A baseline before starting any code migration. This is intentionally a pre-rename gate."""
import argparse, hashlib, json, pathlib, sys
root=pathlib.Path(__file__).resolve().parents[2]
p=argparse.ArgumentParser();p.add_argument('--json',action='store_true');a=p.parse_args()
freeze=json.loads((root/'audit/clean_a/source-freeze.json').read_text(encoding='utf-8'));failed=[];checked=0
for f in freeze['files']+freeze['numericReferences']+[freeze['nativeLock'],freeze['historyIndex'],freeze['componentRoster']]:
 path=root/f['path'];checked+=1
 if not path.is_file() or path.stat().st_size!=f['bytes'] or hashlib.sha256(path.read_bytes()).hexdigest()!=f['sha256']:failed.append(f['path'])
expected={f['path'] for f in freeze['files']};actual={p.relative_to(root).as_posix() for p in (root/'src').rglob('*') if p.is_file() and not {'bin','obj','.git','.vs','__pycache__'}.intersection(p.relative_to(root).parts)}
result={'status':'PASS' if not failed and actual==expected else 'FAIL','checked':checked,'source_roster':len(expected),'changed_or_missing':failed,'unexpected_source_files':sorted(actual-expected),'missing_source_files':sorted(expected-actual)}
print(json.dumps(result,indent=2));sys.exit(0 if result['status']=='PASS' else 1)
