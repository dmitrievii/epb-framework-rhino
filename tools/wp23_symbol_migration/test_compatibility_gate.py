#!/usr/bin/env python3
"""Fail-closed fault injection for source API/GH persistence gate."""
import json,subprocess,sys,tempfile
from pathlib import Path
base,root,ev=map(Path,sys.argv[1:])
checker=Path(__file__).parent/'verify_compatibility.py'
r=json.loads((ev/'R4_CONTRACT_SCAN.json').read_text()); b=(ev/'R31_CONTRACT_SCAN.json').read_bytes()
passed=0
mutations={
    'public_api_removed':lambda d: d.__setitem__('api',[x for x in d['api'] if x['owner']!='IVANCALC.Eaw.Grasshopper.Runtime.StageCCalculateRuntime']),
    'gh_guid_changed':lambda d: d['gh'][0].__setitem__('guid','11111111-2222-3333-4444-555555555555'),
    'gh_port_changed':lambda d: next(x for x in d['gh'] if x['ports'])['ports'][0].__setitem__('name','NOT_THE_ORIGINAL_PORT'),
    'serialization_key_changed':lambda d: next(x for x in d['serialization'] if x['key_literal'])['__setitem__']('key_literal','FAULTED_KEY'),
}
# Replace mutation lambda for a plain dict.
mutations['serialization_key_changed']=lambda d: next(x for x in d['serialization'] if x['key_literal']).__setitem__('key_literal','FAULTED_KEY')
for label,modify in mutations.items():
 data=json.loads(json.dumps(r));modify(data)
 with tempfile.TemporaryDirectory() as tmp:
  p=Path(tmp);(p/'R31_CONTRACT_SCAN.json').write_bytes(b)
  (p/'R4_CONTRACT_SCAN.json').write_text(json.dumps(data))
  x=subprocess.run([sys.executable,str(checker),str(base),str(root),str(p)],capture_output=True,text=True)
  if x.returncode==0:raise RuntimeError('Gate accepted invalid mutation: '+label+'\n'+x.stdout)
  passed+=1;print('PASS '+label)
print(f'WP23 R4 negative contract tests {passed}/{len(mutations)} PASS')
