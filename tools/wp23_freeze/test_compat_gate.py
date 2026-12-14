#!/usr/bin/env python3
import copy,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from verify_compat import verify

def main():
 lock=json.loads(Path(sys.argv[1]).read_text());cand=json.loads(Path(sys.argv[2]).read_text())
 cases=[]
 def check(name,mutator,expect):
  value=copy.deepcopy(cand);mutator(value);result=verify(lock,value)
  valid=(bool(result)==expect);cases.append((name,valid,[x['gate'] for x in result[:2]]))
 check('baseline-static-no-changes',lambda v:None,False)
 check('changed-GH-GUID',lambda v:v['gh'][0].__setitem__('guid','00000000-0000-0000-0000-000000000001'),True)
 check('removed-GH-owner',lambda v:v['gh'].pop(),True)
 check('changed-port-registration',lambda v:next(g for g in v['gh'] if g['ports'])['ports'][0].__setitem__('name','BREAKING CHANGE'),True)
 check('removed-public-method',lambda v:v['api'].pop(),True)
 check('modified-public-API',lambda v:v['api'][0].__setitem__('id','BREAKING API'),True)
 check('changed-GH-persistence-key',lambda v:next(x for x in v['serialization'] if x['category']=='GH_persistence' and x['key_literal']).__setitem__('key_literal','BREAKING_KEY'),True)
 check('serialization-operation-removed',lambda v:v['serialization'].pop(),True)
 check('removed-public-enum-member',lambda v:v['api'].remove(next(x for x in v['api'] if x['kind']=='enum_member')),True)
 check('altered-GH-registration-body',lambda v:next(x for x in v['gh'] if x['registration_bodies'])['registration_bodies'][0].__setitem__('source','CHANGE'),True)
 for n,ok,gates in cases:print(('PASS' if ok else 'FAIL'),n,','.join(gates))
 print(sum(x[1] for x in cases),'/',len(cases),'PASS')
 return 0 if all(x[1] for x in cases) else 1
if __name__=='__main__':sys.exit(main())
