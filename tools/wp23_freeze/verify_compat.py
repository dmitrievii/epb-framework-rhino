#!/usr/bin/env python3
"""Conservative fail-closed contract gate for WP23 rename-only changes.
Usage: verify_compat.py FREEZE_LOCK.json SCANNED_CANDIDATE.json --project-graph PROJECTS.json [--gh-stub CANDIDATE.json] [--spec-root PATH]
No implicit waiver for GUID/port/serialization drift. R0 cannot prove native .gh compatibility.
"""
import argparse,json,sys
from pathlib import Path

def verify(frozen,candidate,projects=None,ghstub=None,spec_root=None):
 findings=[]
 def issue(k,d):findings.append({'gate':k,'detail':d})
 gh={v['owner']:{'guid':v['guid'],'ports':[{k:p[k] for k in ('direction','index','register','name','nickname','access','arguments')} for p in v['ports']], 'registration_bodies':v['registration_bodies'], 'has_unresolved_port_registrations':bool(v['unresolved_port_registrations'])} for v in candidate['gh']}
 if frozen['gh']!=gh:
  for name in sorted(set(frozen['gh'])|set(gh)):
   if frozen['gh'].get(name)!=gh.get(name):issue('GH_GUID_OR_PORT_DRIFT',name)
 api=sorted(x['id'] for x in candidate['api'])
 if api!=frozen['api']:
  a=set(frozen['api']);b=set(api)
  for x in sorted(a-b)[:100]:issue('PUBLIC_API_REMOVED',x)
  for x in sorted(b-a)[:100]:issue('PUBLIC_API_ADDED',x)
 serial=sorted(set(tuple(x[k] for k in ('owner','category','method','key_literal','expression')) for x in candidate['serialization']))
 stored=sorted(tuple(x) for x in frozen['serialization'])
 if serial!=stored:
  a=set(stored);b=set(serial)
  for x in sorted(a-b)[:100]:issue('SERIALIZATION_SITE_REMOVED',repr(x))
  for x in sorted(b-a)[:100]:issue('SERIALIZATION_SITE_ADDED',repr(x))
 if projects is not None:
  pp={p['project']:{'properties':p['properties'],'refs':p['references']} for p in projects}
  if pp!=frozen['projects']:
   for x in sorted(set(pp)|set(frozen['projects'])):
    if pp.get(x)!=frozen['projects'].get(x):issue('ASSEMBLY_OR_PROJECT_CONTRACT_DRIFT',x)
 if ghstub is not None:
  gr={v['type']:{'kind':v['kind'],'guid':v['guid'],'inputs':v['inputs'],'outputs':v['outputs'], 'name':v['name'], 'nickname':v['nickname'], 'description':v.get('description'), 'category':v.get('category'), 'sub_category':v.get('sub_category')} for v in ghstub.get('items',[])}
  if gr!=frozen['gh_runtime_stub']:
   for x in sorted(set(gr)|set(frozen['gh_runtime_stub'])):
    if gr.get(x)!=frozen['gh_runtime_stub'].get(x):issue('GH_STUB_RUNTIME_SIGNATURE_DRIFT',x)
 if spec_root:
  import hashlib
  for rel,want in sorted(frozen['specification_sha256'].items()):
   f=Path(spec_root)/rel
   if not f.exists() or hashlib.sha256(f.read_bytes()).hexdigest()!=want:issue('SPECIFICATION_CHANGED',rel)
 return findings

def main():
 p=argparse.ArgumentParser();p.add_argument('lock');p.add_argument('candidate');p.add_argument('--project-graph');p.add_argument('--gh-stub');p.add_argument('--spec-root');p.add_argument('--output');args=p.parse_args()
 lock=json.loads(Path(args.lock).read_text());candidate=json.loads(Path(args.candidate).read_text());proj=json.loads(Path(args.project_graph).read_text()) if args.project_graph else None
 gh=json.loads(Path(args.gh_stub).read_text()) if args.gh_stub else None
 issues=verify(lock,candidate,proj,gh,args.spec_root)
 verdict='BLOCK' if issues else 'STATIC_COMPATIBILITY_GATE_PASS'
 result={'verdict':verdict,'findings_count':len(issues),'findings':issues[:300], 'requires_native_rhino_test':True,'note':'A static PASS does not establish saved .gh binary compatibility, behavior, physical-energy equivalence or ABI identity.'}
 if args.output:Path(args.output).write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n')
 print(verdict,'findings=',len(issues));[print(x['gate'],x['detail'][:150]) for x in issues[:10]]
 return 1 if issues else 0
if __name__=='__main__':sys.exit(main())
