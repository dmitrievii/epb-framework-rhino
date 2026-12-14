#!/usr/bin/env python3
"""Seven deliberate independent API-contract mutations must fail lock verification."""
import sys,json,copy
from pathlib import Path
from api_lock import verify
if len(sys.argv)!=4:raise SystemExit('negative_api_tests.py <lock> <scan> <proof.json>')
lock=json.loads(Path(sys.argv[1]).read_text());candidate=json.loads(Path(sys.argv[2]).read_text())
assert not verify(lock,candidate),'original scan must pass'
mutations={
 'DELETE_OLD_PUBLIC_METHOD':lambda d:d['api'].pop(next(i for i,x in enumerate(d['api']) if 'StageHPhysicalStorageRuntime::method' in x['id'])),
 'ADD_UNAUTHORIZED_API':lambda d:d['api'].append({'id':'Bogus.PublicApi','owner':'Bogus','kind':'type','signature':'class Bogus'}),
 'GH_GUID_CHANGE':lambda d:d['gh'][0].__setitem__('guid','11111111-1111-1111-1111-111111111111'),
 'GH_PORT_CHANGE':lambda d:d['gh'][0].__setitem__('registration_bodies',[{'tamper':True}]),
 'SERIALIZATION_CHANGE':lambda d:d['serialization'][0].__setitem__('key_literal','MUTATED_KEY'),
 'DROP_SERIALIZATION_SITE':lambda d:d['serialization'].pop(),
 'PARSE_ERROR_INJECTED':lambda d:d['errors'].append({'file':'src/demo.cs','message':'synthetic syntax error'}),
}
proof=[]
for name,mutate in mutations.items():
 test=copy.deepcopy(candidate);mutate(test)
 rejected=verify(lock,test)
 if not rejected:raise AssertionError('negative mutation escaped lock: '+name)
 proof.append({'mutant':name,'rejected':True,'cause':rejected[:3]})
Path(sys.argv[3]).write_text(json.dumps({'status':'7/7 deliberately mutated contracts rejected','mutants':proof},indent=2)+'\n')
print('R4E NEGATIVE API LOCK PASS',len(proof),'/',len(proof))
