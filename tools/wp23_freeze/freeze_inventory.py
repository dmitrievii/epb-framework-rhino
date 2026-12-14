#!/usr/bin/env python3
"""WP-23 R0: deterministic inventory of immutable C# source, GH, public, serialization and assembly contract surfaces.
Read-only to core code. Inputs are source scanner JSON + optional actual GH API-stub snapshot.
"""
import argparse,csv,hashlib,json,re,xml.etree.ElementTree as ET
from collections import Counter,defaultdict
from pathlib import Path

EXCLUDE={'bin','obj','.git','.vs','__pycache__','.pytest_cache'}
MILESTONE=re.compile(r'^(?:Stage(?:[A-Z]\d*|\d+[A-Z]?\d*)|Phase\d+|WP\d+R?\d*|Repair\d+|Hotfix\d+)',re.I)
TARGET={
 'StageCCalculateRuntime':('BuildingEnergyCalculationCoordinator','HIGH','mixed physical/national orchestration; isolate responsibilities first'),
 'Phase44ComponentRuntime':('AustrianEnergyAssessmentCoordinator','HIGH','legacy public route; preserve adapter'),
 'WP21R2CSameHourHydronicSource':('FixedSpeedSingleBranchHydronicHourSource','HIGH','one-branch scope only; preserve legacy type until migration'),
 'StageGEn15316C3SharedHydraulicsRuntime':('HydronicNetworkSolver','HIGH','solver capability must be checked before naming as generic network'),
 'StageGEn15316AnnexC4PhysicalRuntime':('HydronicEmitterModel','HIGH','keep normative Annex C.4 provenance in contract'),
 'StageHUniversalHourlyGenerationRuntime':('HourlyHeatingPlantDispatcher','HIGH','check cooling/DHW support before approval'),
 'WP21R2E1UnifiedPhysicalMonth':('PhysicalDeviceEnergyMonthlyProjector','MEDIUM','read-only projection; no second energy ledger'),
 'En16798Part51StageJCalculateBridge':('VentilationHourlyCouplingAdapter','HIGH','lagged vs same-hour semantics'),
 'StageCEpbModelComponent':('EpbModelComponent','CRITICAL','Grasshopper GUID, ports, persistence and gh migration'),
}

def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for chunk in iter(lambda:f.read(1<<20),b''):h.update(chunk)
 return h.hexdigest()
def source_files(root):
 files=[]
 for folder in ('src','tests','tools','specification'):
  d=root/folder
  if not d.exists():continue
  for p in d.rglob('*'):
   if p.is_file() and not EXCLUDE.intersection(p.relative_to(root).parts):files.append(p)
 for p in (root/'Directory.Build.props',root/'IVANCALC.Eaw.sln'):
  if p.is_file():files.append(p)
 return sorted(set(files),key=lambda p:p.relative_to(root).as_posix())
def csvwrite(p,fields,rows):
 with p.open('w',newline='',encoding='utf-8') as f:
  w=csv.DictWriter(f,fieldnames=fields,extrasaction='ignore');w.writeheader();w.writerows(rows)
def jsonwrite(p,obj):p.write_text(json.dumps(obj,ensure_ascii=False,indent=2,sort_keys=True)+'\n',encoding='utf-8')
def projects(root):
 result=[]
 for p in sorted(root.rglob('*.csproj')):
  if EXCLUDE.intersection(p.relative_to(root).parts):continue
  try: tree=ET.parse(p).getroot()
  except ET.ParseError:continue
  props={}
  for tag in ('AssemblyName','RootNamespace','TargetFramework','TargetFrameworks','Version','AssemblyVersion','FileVersion','InformationalVersion','TargetExt','UseGrasshopperStubs','MonolithicGhaBuild','DistributionGhaName'):
   vals=[n.text.strip() for n in tree.iter() if n.tag.rsplit('}',1)[-1]==tag and n.text]
   if vals:props[tag]=vals
  refs=[]
  for e in tree.iter():
   name=e.tag.rsplit('}',1)[-1]
   if name in ('ProjectReference','PackageReference','EmbeddedResource','AdditionalFiles','Compile') and e.attrib.get('Include'):
    refs.append({'kind':name,'include':e.attrib['Include'],'condition':e.attrib.get('Condition','')})
  result.append({'project':p.relative_to(root).as_posix(),'properties':props,'references':refs})
 return result

def comparison(a,b):
 bynamea={v['owner']:v for v in a['gh']};bynameb={v['owner']:v for v in b['gh']}
 ga={x['owner']:x['guid'] for x in a['gh']};gb={x['owner']:x['guid'] for x in b['gh']}
 porta={x['owner']:[(p['direction'],p['index'],p['register'],p['name'],p['nickname'],p['access'],p['arguments']) for p in x['ports']] for x in a['gh']}
 portb={x['owner']:[(p['direction'],p['index'],p['register'],p['name'],p['nickname'],p['access'],p['arguments']) for p in x['ports']] for x in b['gh']}
 apiA={x['id'] for x in a['api']};apiB={x['id'] for x in b['api']}
 def serr(x):return {(v['owner'],v['category'],v['method'],v['key_literal'],v['expression']) for v in x['serialization']}
 return {'r2_gh_guids_added':sorted(gb.keys()-ga.keys()),'r2_gh_guids_removed':sorted(ga.keys()-gb.keys()),'r2_gh_guids_changed':sorted(k for k in ga.keys()&gb.keys() if ga[k]!=gb[k]),'r2_gh_registration_changes':sorted(k for k in porta.keys()&portb.keys() if porta[k]!=portb[k]),'r2_public_api_added':len(apiB-apiA),'r2_public_api_removed':len(apiA-apiB),'r2_serialization_sites_added':len(serr(b)-serr(a)),'r2_serialization_sites_removed':len(serr(a)-serr(b))}

def main():
 ag=argparse.ArgumentParser();ag.add_argument('root');ag.add_argument('scan_json');ag.add_argument('out');ag.add_argument('--r2-scanner');ag.add_argument('--r2-zip');ag.add_argument('--gh-snapshot');args=ag.parse_args()
 root=Path(args.root).resolve();out=Path(args.out).resolve();out.mkdir(parents=True,exist_ok=True)
 scan=json.loads(Path(args.scan_json).read_text());baseline=json.loads(Path(args.r2_scanner).read_text()) if args.r2_scanner else None
 ghstub=json.loads(Path(args.gh_snapshot).read_text()) if args.gh_snapshot else {}
 files=source_files(root);file_rows=[{'path':p.relative_to(root).as_posix(),'sha256':sha(p),'size_bytes':p.stat().st_size} for p in files]
 digest=hashlib.sha256(''.join(x['path']+'\0'+x['sha256']+'\n' for x in file_rows).encode()).hexdigest()
 csvwrite(out/'WP23_R0_SOURCE_SHA256.csv',['path','sha256','size_bytes'],file_rows)
 jsonwrite(out/'WP23_R0_PUBLIC_API.json',scan['api'])
 jsonwrite(out/'WP23_R0_TYPES.json',scan['types'])
 jsonwrite(out/'WP23_R0_GH_STATIC.json',scan['gh'])
 jsonwrite(out/'WP23_R0_SERIALIZATION_SITES.json',scan['serialization'])
 jsonwrite(out/'WP23_R0_GH_HEADLESS_RUNTIME.json',ghstub)
 pj=projects(root);jsonwrite(out/'WP23_R0_PROJECT_GRAPH.json',pj)
 csvwrite(out/'WP23_R0_PROJECT_EDGES.csv',['project','kind','include','condition'],[dict(project=p['project'],**r) for p in pj for r in p['references']])
 types={x['id']:x for x in scan['types']};gh_ids={v['owner'] for v in scan['gh']};public_ids={a['owner'] for a in scan['api'] if a['kind']=='type'}
 ser_types={a['owner'] for a in scan['serialization'] if a['owner']};refs=Counter()
 # Dependency counts from fully qualified call-site tokens (heuristic; not semantic Roslyn dependency resolution).
 for p in files:
  if p.suffix!='.cs' or 'tools/' in p.relative_to(root).as_posix():continue
  text=p.read_text(errors='replace');names=[t['name'] for t in scan['types'] if MILESTONE.match(t['name'])]
  # One scan of tokenized words per file rather than re-reading per type.
  words=set(re.findall(r'\b[A-Za-z_][A-Za-z0-9_]*\b',text))
  for n in words:refs[n]+=1
 renamed=[]
 for type_id,t in sorted(types.items()):
  n=t['name'];
  if not MILESTONE.match(n) and n not in TARGET:continue
  proposal=TARGET.get(n)
  gh=n in gh_ids or type_id in gh_ids
  api=type_id in public_ids
  serialization=type_id in ser_types
  if gh:risk='CRITICAL'
  elif api or serialization:risk='HIGH'
  else:risk='MEDIUM'
  if proposal:risk=proposal[1] if proposal[1]=='CRITICAL' or risk!='CRITICAL' else 'CRITICAL'
  renamed.append({'type_id':type_id,'old_name':n,'candidate_name':proposal[0] if proposal else '', 'review_status':'PROPOSAL_REVIEW_REQUIRED' if proposal else 'UNASSESSED', 'risk':risk,'public_type':api,'gh_component_or_param':gh,'has_serialization_calls':serialization,'source_file':t['file'],'declared_line':t['line'],'references_in_source_files_heuristic':refs[n], 'migration_note':proposal[2] if proposal else 'Determine precise physical responsibility; no automatic rename'})
 csvwrite(out/'WP23_R0_RENAME_CROSSWALK.csv',list(renamed[0]) if renamed else [],renamed)
 # Also find historically labelled file names without matching named type.
 histfiles=[r for r in file_rows if re.search(r'(?i)(stage\w*|phase\d+|wp\d+|repair\d+|hotfix\d+)',Path(r['path']).stem) and r['path'].startswith('src/') and r['path'].endswith('.cs')]
 csvwrite(out/'WP23_R0_HISTORICAL_FILES.csv',['path','sha256','size_bytes'],histfiles)
 byguid=defaultdict(list)
 for x in scan['gh']:
  if x['guid']:byguid[x['guid']].append(x['owner'])
 dup={g:v for g,v in byguid.items() if len(v)>1}
 gh_zero=[x for x in scan['gh'] if not x['ports']]
 resolved_gh=[x for x in scan['gh'] if x['ports'] and not x['unresolved_port_registrations']]
 runtime_items=ghstub.get('items',[])
 summary={'schema':'wp23-r0-freeze-v1','baseline_state':'WP22-R2_RELEASE_SOURCE + WP22-R3_WORKTREE_TEST_CANDIDATE',
  'root_hash_source_files':digest,'source_file_count':len(file_rows),'src_cs_files':scan['source_count'],
  'public_api_declarations':scan['public_api_count'],'source_type_declarations':scan['type_count'],
  'gh_componentguid_declarations':scan['gh_guid_declarations'],'gh_unique_guids':len(byguid),'gh_guid_collisions':dup,
  'gh_static_explicit_port_calls':sum(x['port_count'] for x in scan['gh']),
  'gh_owners_with_no_direct_port_calls':len(gh_zero),'gh_statically_resolved_owner_ports':len(resolved_gh),
  'gh_headless_runtime_objects':len(runtime_items),'gh_headless_runtime_failures':ghstub.get('failures',[]),
  'serialization_sites':scan['serialization_calls'],'serialization_dynamic_indirect_sites':sum(x['key_kind']=='dynamic_or_indirect' for x in scan['serialization']),
  'csproj_count':len(pj),'historical_type_names':len(renamed),'historically_tagged_src_files':len(histfiles),
  'r2_release_zip_sha256':sha(Path(args.r2_zip)) if args.r2_zip else None,
  'r2_vs_r3_static_contracts':comparison(baseline,scan) if baseline else None,
  'caveats':['GH static ports unresolved for helper-based registrations: use runtime stubs as additional evidence, not native Rhino truth.',
   'A full .gh saved-file binary compatibility test must run separately in native Rhino/Grasshopper.',
   'Source-contract inventory cannot prove same-hour physical SCC, convergence or ledger ownership; WP-22 remains authority.',
   'No source code has been renamed or modified under src/ by R0.']}
 jsonwrite(out/'WP23_R0_BASELINE_MANIFEST.json',summary)
 # baseline schema contains no paths or lines, preserving refactor migration flexibility while detecting breaking changes
 frozen_gh={v['owner']:{'guid':v['guid'],'ports':[{k:p[k] for k in ('direction','index','register','name','nickname','access','arguments')} for p in v['ports']], 'registration_bodies':v['registration_bodies'], 'has_unresolved_port_registrations':bool(v['unresolved_port_registrations'])} for v in scan['gh']}
 frozen_stub={v['type']:{'kind':v['kind'],'guid':v['guid'],'inputs':v['inputs'],'outputs':v['outputs'], 'name':v['name'], 'nickname':v['nickname'], 'description':v.get('description'), 'category':v.get('category'), 'sub_category':v.get('sub_category')} for v in runtime_items}
 frozen_api=sorted(x['id'] for x in scan['api'])
 frozen_serial=sorted(set((x['owner'],x['category'],x['method'],x['key_literal'],x['expression']) for x in scan['serialization']))
 frozen_proj={p['project']:{'properties':p['properties'],'refs':p['references']} for p in pj}
 frozen_specs={v['path']:v['sha256'] for v in file_rows if v['path'].startswith('specification/')}
 jsonwrite(out/'WP23_R0_COMPATIBILITY_LOCK.json',{'schema':'wp23-r0-compatibility-lock-v1','source_hash':digest,'gh':frozen_gh,'gh_runtime_stub':frozen_stub,'api':frozen_api,'serialization':frozen_serial,'projects':frozen_proj,'specification_sha256':frozen_specs})
 print(json.dumps(summary,ensure_ascii=False,indent=2))
if __name__=='__main__':main()
