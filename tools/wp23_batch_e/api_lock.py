#!/usr/bin/env python3
"""WP23 R4E additive API admission and subsequent fail-closed public API lock.
  python api_lock.py create <D-contract-scan.json> <E-contract-scan.json> <lock.json>
  python api_lock.py verify <lock.json> <current-contract-scan.json>
Source-level syntax lock; native Rhino .gh and assembly metadata loading require separate tests.
"""
import json,sys,hashlib
from pathlib import Path

ALLOWED_CANONICAL={
 'IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel',
 'IVANCALC.Eaw.Grasshopper.Runtime.Storage.FiniteUaHeatExchangerPhysicalModel',
 'IVANCALC.Eaw.Grasshopper.Runtime.Storage.TankInTankPhysicalModel'
}

def protected(s):
 return {'api':sorted(x['id'] for x in s['api']),
         'gh':s['gh'], 'serialization':s['serialization'],
         'errors':s['errors'], 'counts':{'gh':len(s['gh']),'serialization':len(s['serialization'])}}
def added_allowed(api_id):
 return any(api_id==p or api_id.startswith(p+'::') for p in ALLOWED_CANONICAL)
def admission(d,e):
 a=set(x['id'] for x in d['api']);b=set(x['id'] for x in e['api'])
 removed=sorted(a-b);added=sorted(b-a)
 issues=[]
 if removed:issues.append('REMOVED_PUBLIC:'+str(removed[:8]))
 if any(not added_allowed(x) for x in added):issues.append('UNEXPECTED_ADDED_PUBLIC:'+str([x for x in added if not added_allowed(x)][:8]))
 for key in ('gh','serialization'):
  if d[key]!=e[key]:issues.append('CONTRACT_DRIFT_'+key.upper())
 if d['parse_errors'] or e['parse_errors']:issues.append('PARSE_ERRORS')
 if len(d['gh'])!=180 or len(d['serialization'])!=625:issues.append('UNEXPECTED_BASELINE_COUNTS')
 return issues,removed,added

def lock(e,d=None):
 data={'schema':'WP23_R4E_PUBLIC_SOURCE_API_FREEZE_V1','status':'HEADLESS_SOURCE_ONLY',
       'scope':'src/**/*.cs; API declaration names, GH GUID+ports, serialization call sites',
       'baseline_D_public_api_count':len(d['api']) if d else None,
       'frozen_E_public_api_count':len(e['api']),
       'native_Rhino_qualified':False,
       'limitations':['No cross-assembly binary ABI guarantee','No native saved .gh document load','No full JSON schema inference'],
       'frozen':protected(e)}
 return data

def verify(lockfile,e):
 frozen=lockfile['frozen'];current=protected(e);issues=[]
 if current['api']!=frozen['api']:
  a=set(frozen['api']);b=set(current['api'])
  issues.extend('PUBLIC_REMOVED:'+x for x in sorted(a-b)[:20]);issues.extend('PUBLIC_ADDED:'+x for x in sorted(b-a)[:20])
 for key in ('gh','serialization','errors','counts'):
  if current[key]!=frozen[key]:issues.append('FROZEN_'+key.upper()+'_DRIFT')
 return issues

if __name__=='__main__':
 if len(sys.argv)!=5 and len(sys.argv)!=4:raise SystemExit(__doc__)
 mode=sys.argv[1]
 if mode=='create' and len(sys.argv)==5:
  d=json.loads(Path(sys.argv[2]).read_text());e=json.loads(Path(sys.argv[3]).read_text())
  issues,removed,added=admission(d,e)
  if issues:raise SystemExit('BLOCK: '+str(issues))
  result=lock(e,d);result['admitted_additions']=added;result['removed_public_api']=removed
  Path(sys.argv[4]).write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n')
  print('R4E API LOCK CREATE PASS; D=',len(d['api']),'E=',len(e['api']),'additive=',len(added))
 elif mode=='verify' and len(sys.argv)==4:
  l=json.loads(Path(sys.argv[2]).read_text());e=json.loads(Path(sys.argv[3]).read_text())
  issues=verify(l,e)
  print('R4E API LOCK '+('BLOCK '+str(issues[:10]) if issues else 'PASS'))
  if issues:sys.exit(1)
 else:raise SystemExit(__doc__)
