#!/usr/bin/env python3
"""Verify CLEAN C's functional layout, source roster and preserved content hashes."""
import collections, hashlib, json, pathlib
R=pathlib.Path(__file__).resolve().parents[2]; A=R/'audit/clean_c'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def need(ok,message):
 if not ok:raise RuntimeError(message)
rows=json.loads((A/'source-comparison.json').read_text()); move=json.loads((A/'source-move-map.json').read_text()); actual={p.relative_to(R).as_posix() for p in (R/'src').rglob('*') if p.is_file() and not any(x in ('bin','obj') for x in p.relative_to(R).parts)}
need(actual=={r['new'] for r in rows},'Source roster differs from CLEAN C snapshot')
need(len({r['new'].casefold() for r in rows})==len(rows),'Case-insensitive path collision')
for row in rows:
 need(move.get(row['old'],row['old'])==row['new'],'Move map mismatch: '+row['old'])
 need(sha(R/row['new'])==row['after'],'Source changed: '+row['new'])
for path in ('src/IVANCALC.Eaw.Grasshopper/Runtime','src/IVANCALC.Eaw.Grasshopper/Components','src/IVANCALC.Eaw.Orchestration','src/IVANCALC.Eaw.BuildingIntegration'):
 need(not list((R/path).glob('*.cs')),'Flat source file: '+path)
lock=json.loads((R/'validation/REF18E_HF4_HF4_RECOVERY/source-lock.json').read_text(encoding='utf-8-sig'))
need(lock['stage']=='EPB_CLEAN_C' and lock['parent']=='EPB_CLEAN_B2','Wrong source-lock stage')
need(actual=={x['path'] for x in lock['files'] if x['path'].startswith('src/')},'Native lock source roster mismatch')
for x in lock['files']:need(sha(R/x['path'])==x['sha256'],'Native lock hash mismatch: '+x['path'])
print(json.dumps({'status':'PASS_SOURCE_STRUCTURE','source_files':len(rows),'moved':len(move),'byte_exact':sum(x['byteExact'] for x in rows),'native_source_lock_records':len(lock['files']),'changed_source_files':[r['new'] for r in rows if not r['byteExact']]},indent=2))
