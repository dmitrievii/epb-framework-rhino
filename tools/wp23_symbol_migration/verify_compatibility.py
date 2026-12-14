#!/usr/bin/env python3
"""WP23 R4 strict public/GH/serialization compatibility gate vs frozen R3.1 scanner output."""
import json,hashlib,re,collections,sys
from pathlib import Path
broot=Path(sys.argv[1]);root=Path(sys.argv[2]);evidence=Path(sys.argv[3]); evidence.mkdir(parents=True,exist_ok=True)
b=json.loads((evidence/'R31_CONTRACT_SCAN.json').read_text()); n=json.loads((evidence/'R4_CONTRACT_SCAN.json').read_text())
legacy=set((x['id'],x['signature']) for x in b['api']);current=set((x['id'],x['signature']) for x in n['api'])
types={x['id']:x['modifiers'] for x in b['types']}
def is_effectively_public(x):
    owner=x['owner'];names=owner.split('.')
    # Subtypes of internal types are not externally addressable even when own members public.
    for k in range(1,len(names)+1):
        ty='.'.join(names[:k]); mods=types.get(ty)
        if mods and ('internal' in mods.split() or 'file' in mods.split()):return False
    return True
required=set((x['id'],x['signature']) for x in b['api'] if is_effectively_public(x))
missing=sorted(required-current)
addition=sorted(current-legacy)
# GH contract: exclude source locations, and trivia from code containing type references;
# preserve identifiers, names, port order/access and raw registration arguments.
def gh(x):
 return (x['owner'],x['guid'],x['resolution'],tuple(x['base_types']),
    tuple((p['direction'],p['index'],p['register'],p['name'],p['nickname'],p['description'],p['access'],p['arguments']) for p in x['ports']))
gb={x['owner']:gh(x) for x in b['gh']};gn={x['owner']:gh(x) for x in n['gh']}
gh_changed=sorted(k for k in gb.keys()|gn.keys() if gb.get(k)!=gn.get(k))
assert len(gb)==180 and len(gn)==180 and len(set(x['guid'] for x in n['gh'] if x['guid']))==len([x for x in n['gh'] if x['guid']]),'GUID collision'
def serial(x):
 return (x['owner'],x['method'],x['receiver'],x['key_literal'],x['expression'],x['key_kind'],x['category'])
s0=collections.Counter(serial(x) for x in b['serialization']);s1=collections.Counter(serial(x) for x in n['serialization'])
serial_changed=list((s0-s1).elements())[:20]
# Existing project definitions unchanged. New test/tool project files allowed.
baseprojects={str(p.relative_to(broot)):hashlib.sha256(p.read_bytes()).hexdigest() for p in broot.rglob('*.csproj') if '/obj/' not in str(p)}
project_changed=[q for q,h in baseprojects.items() if not (root/q).exists() or hashlib.sha256((root/q).read_bytes()).hexdigest()!=h]
# Identify source changes for exact patch and review.
def srcmap(r):
 return {str(p.relative_to(r)):hashlib.sha256(p.read_bytes()).hexdigest() for p in (r/'src').rglob('*.cs') if '/obj/' not in str(p) and '/bin/' not in str(p)}
bsm=srcmap(broot);nsm=srcmap(root)
modified=sorted(q for q in bsm.keys()&nsm.keys() if bsm[q]!=nsm[q]);deleted=sorted(bsm.keys()-nsm.keys());added=sorted(nsm.keys()-bsm.keys())
# Preserved externally visible public API, no removed GH modules, no changed serialization.
report={'status':'PASS' if not missing and not gh_changed and not serial_changed and not project_changed and n['parse_errors']==0 else 'FAIL',
 'scope':'C# source contract, not native Rhino .gh replay',
 'baseline_api_count':len(legacy),'current_api_count':len(current),'required_external_api_count':len(required),
 'missing_external_public_signatures':missing,'additional_public_api_signatures':addition,
 'grasshopper_guids_base':len(gb),'grasshopper_guids_current':len(gn),'grasshopper_contract_changes':gh_changed,
 'serialization_sites_base':sum(s0.values()),'serialization_sites_current':sum(s1.values()),'serialization_removed_or_changed':serial_changed,
 'existing_csproj_modified':project_changed,'old_source_count':len(bsm),'new_source_count':len(nsm),
 'modified_sources':modified,'deleted_sources':deleted,'added_sources':added,
 'qualification_boundary':'reflection, saved .gh native loading, binary external assembly consumers and full model modes require separate qualification'}
(evidence/'WP23_R4_COMPATIBILITY_GATE.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n')
print('WP23 R4 compatibility',report['status'],'external missing',len(missing),'GH changed',len(gh_changed),'serial changed',len(serial_changed),'csproj changed',len(project_changed),'source modified/deleted/added',len(modified),len(deleted),len(added))
if missing:print('MISSING',missing[:12])
if gh_changed:print('GH CHANGED',gh_changed[:8])
if serial_changed:print('SERIAL CHANGED',serial_changed[:5])
sys.exit(0 if report['status']=='PASS' else 1)
