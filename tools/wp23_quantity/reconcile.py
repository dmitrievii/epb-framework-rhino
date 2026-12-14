#!/usr/bin/env python3
"""WP-23 R1: evidence-gated canonical quantity dictionary and physical edge reconciliation.

No modifications to src. Does NOT infer ownership, dimensions or execution from a
name-only heuristic. Qualified R1 source anchors are kept separate from the
R2 runtime-evidenced route, and unresolved dependencies are NOT marked PASS.
"""
import argparse,csv,hashlib,json,sys,re,collections
from pathlib import Path
import networkx as nx
from specs import UNITS,CONVERSIONS,NODE_DOMAIN,SCOPE,OWNER,NORM,EXTRA,RISKS

def js(path,obj):Path(path).write_text(json.dumps(obj,ensure_ascii=False,indent=2,sort_keys=True)+'\n',encoding='utf-8')
def csvout(path,rows,keys):
 with open(path,'w',encoding='utf-8',newline='') as fh:
  w=csv.DictWriter(fh,fieldnames=keys,extrasaction='ignore');w.writeheader();w.writerows(rows)
def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def main():
 ap=argparse.ArgumentParser();ap.add_argument('--root',required=True);ap.add_argument('--r0-results');ap.add_argument('--r1-graph');ap.add_argument('--out',required=True);args=ap.parse_args()
 root=Path(args.root).resolve();reference=Path(__file__).resolve().parent/'reference';r0=Path(args.r0_results).resolve() if args.r0_results else reference;r1graph=Path(args.r1_graph).resolve() if args.r1_graph else reference/'WP22_R1_MASTER_GRAPH.json';out=Path(args.out).resolve();out.mkdir(parents=True,exist_ok=True)
 physical_path=root/'reports/archive/wp22/WP22_R1_PHYSICAL_CONTRACTS.csv'
 if not physical_path.is_file():physical_path=root/'WP22_R1_PHYSICAL_CONTRACTS.csv'
 physical=list(csv.DictReader(physical_path.open(encoding='utf-8-sig')))
 graph=json.loads(r1graph.read_text());public=json.loads((r0/'WP23_R0_PUBLIC_API.json').read_text())
 types=json.loads((r0/'WP23_R0_TYPES.json').read_text());rename=list(csv.DictReader((r0/'WP23_R0_RENAME_CROSSWALK.csv').open(encoding='utf-8-sig')))
 known_nodes={n['id'] for n in graph['nodes']}
 lines={};matches={};findings=[];dictionary=[];source_drift=[]
 def flag(code,severity,item,detail,gate='REVIEW_REQUIRED'):
  findings.append(dict(code=code,severity=severity,item=item,detail=detail,gate=gate))
 def locate(file,token,original_line=None):
  p=root/file
  if not p.exists():return None,'SOURCE_FILE_NOT_FOUND'
  if file not in lines:lines[file]=p.read_text(encoding='utf-8-sig').splitlines()
  ss=lines[file];old=original_line
  if old and 1<=old<=len(ss) and token in ss[old-1]:idx=old
  else:
   positions=[i for i,s in enumerate(ss,1) if token in s]
   if not positions:return None,'MEMBER_NOT_IN_SOURCE'
   idx=min(positions,key=lambda v:abs(v-(old or 1)))
  return {'file':file,'line':idx,'excerpt':ss[idx-1].strip()[:230]},'EXACT_SOURCE_ANCHOR' if idx==old or old is None else 'SOURCE_LINE_RELOCATED'
 def rec(cid,node,member,unit,scope,file,old_line,note,origin):
  if node not in known_nodes:flag('UNKNOWN_PHYSICAL_NODE','CRITICAL',cid,node,gate='BLOCK');return
  if unit not in UNITS:flag('UNREGISTERED_UNIT','CRITICAL',cid,unit,gate='BLOCK');return
  evidence,status=locate(file,member,old_line)
  if not evidence:flag('MISSING_SOURCE_MEMBER','CRITICAL',cid,f'{file}:{member}',gate='BLOCK');return
  if status=='SOURCE_LINE_RELOCATED':source_drift.append(dict(id=cid,old_line=old_line,new_line=evidence['line'],file=file))
  d,si=UNITS[unit]; domain=NODE_DOMAIN[node]
  # The phase describes the *producer member's* source-lifecycle, not the life of a consumer using it.
  scope_id=SCOPE.get(scope)
  if not scope_id:flag('UNKNOWN_LIFECYCLE','CRITICAL',cid,scope,gate='BLOCK');return
  result=dict(id=cid,physical_node=node,domain=domain,source_member=member,source_unit=unit,canonical_si_unit=si,
    dimension=d,temporal_scope=scope_id,physical_owner=OWNER[node],normative_provenance=NORM[domain],
    identity_scope='device' if node in ('gencommit','pumpcommit','fanenergy','lightelectric') else ('paired_surface' if node in ('wall','pair') else 'zone_or_global'),
    conversion=CONVERSIONS.get(unit,{'to_si_scale':1,'to_si_offset':0}),
    source=evidence,source_evidence='SOURCE_MEMBER_ANCHORED',full_producer_consumer_closure='NOT_ESTABLISHED',
    note=note,origin=origin)
  dictionary.append(result)
 for old in physical:
  rec(old['ContractId'],old['PhysicalNode'],old['SourceMember'],old['Unit'],old['TemporalScope'],old['File'],int(old['Line']),
   old['ConsumerPurpose'],'WP22_R1_SOURCE_FIELD')
 for cid,node,member,unit,scope,filename,note in EXTRA:
  ps=[p for p in (root/'src').rglob(filename)]
  if len(ps)!=1:
   flag('AMBIGUOUS_SOURCE_FILE','CRITICAL',cid,f'{filename} paths={len(ps)}',gate='BLOCK');continue
  f=ps[0].relative_to(root).as_posix();rec(cid,node,member,unit,scope,f,None,note,'WP23_R1_REVIEWED_FIELD')
 ids=[r['id'] for r in dictionary]
 if len(ids)!=len(set(ids)):flag('DUPLICATE_QUANTITY_ID','CRITICAL','dictionary',str([x for x,n in collections.Counter(ids).items() if n>1]),'BLOCK')
 # Source symbol cross-check with R0 public API scanner; a raw line can be an internal symbol or call site.
 api_by_file=collections.defaultdict(list)
 for item in public:api_by_file[item['file']].append(item)
 for row in dictionary:
  q=row['source_member'];pub=[i for i in api_by_file[row['source']['file']] if q in i['signature']]
  row['r0_public_api_matches']=len(pub)
  row['symbol_validation']='PUBLIC_SIGNATURE_CONFIRMED' if pub else 'SOURCE_ANCHORED_ONLY'
  row['source_sha256']=sha(root/row['source']['file'])
  if row['temporal_scope']=='physical_month' and row['dimension']=='power':
   flag('POWER_EXPOSED_AS_MONTHLY','CRITICAL',row['id'],'No explicit accepted-hour integration',gate='BLOCK')
 # Edges are sourced from existing WP22 R1 graph; no claim that they reproduce the runtime.
 bynode=collections.defaultdict(list)
 for row in dictionary:bynode[row['physical_node']].append(row['id'])
 lineage=[]
 lag_count=0
 for i,edge in enumerate(graph['edges'],1):
  src,tgt=edge['source'],edge['target'];ev=edge.get('evidence')
  if ev:
   evidence,status=locate(ev['file'],ev['excerpt'],int(ev['line']))
   if not evidence:
    flag('STALE_EDGE_SOURCE','CRITICAL',f'edge:{i}',f'{ev}',gate='BLOCK')
    state='STALE_SOURCE'
   else:state='SOURCE_EDGE_ANCHORED'
  else:
   evidence=None;state='OPEN_BY_DESIGN'
  temporal=edge['temporal'];lag_count+=temporal=='lag_one_hour'
  lifecycle='same_hour_candidate' if temporal=='same_hour' else ('previous_accepted_state' if temporal=='lag_one_hour' else 'non_iteration')
  lineage.append(dict(edge_id=f'WP22-E{i:03}',producer_node=src,consumer_node=tgt,
    producer_quantities=';'.join(bynode[src]),consumer_quantities=';'.join(bynode[tgt]),
    physical_relation=edge['kind'],temporal=temporal,lifecycle=lifecycle,
    feature=edge.get('feature',''),confidence=edge['confidence'],source_status=state,
    source_file=evidence['file'] if evidence else '',source_line=evidence['line'] if evidence else '',
    note=edge.get('note','')))
  # Explicitly identify EN/ÖNORM transitions: physically accepted ledger cannot acquire a new second owner.
  if tgt in ('h5050','h5056','h5059') and edge.get('confidence')!='SOURCE_CONFIRMED':
   flag('NATIONAL_LINEAGE_NOT_CERTIFIED','HIGH',f'edge:{i}',f'{src}->{tgt}, status={edge.get("confidence")}',gate='HOLD_NATIONAL_AC')
 # The single-hour SCC excludes all lagged and all merely hypothetical edges.
 same=[e for e in graph['edges'] if e['temporal']=='same_hour' and e['confidence']=='SOURCE_CONFIRMED']
 same_g=nx.DiGraph();same_g.add_nodes_from(known_nodes);same_g.add_edges_from((e['source'],e['target']) for e in same)
 scc=[sorted(c) for c in nx.strongly_connected_components(same_g) if len(c)>1]
 scc.sort(key=lambda a:(-len(a),a))
 lag=[e for e in graph['edges'] if e['temporal']=='lag_one_hour']
 for row in lineage:
  if row['temporal']=='lag_one_hour' and row['lifecycle']!='previous_accepted_state':flag('LAG_IN_SAME_HOUR','CRITICAL',row['edge_id'],'lag incorrectly treated as trial',gate='BLOCK')
 # Detect an actual source quality concern: old WP22 evidence had 5 off-by-line anchors.
 for x in source_drift:
  flag('STALE_WP22_SOURCE_LINE','LOW',x['id'],f"{x['file']} old {x['old_line']} -> new {x['new_line']}",gate='CORRECTED_R1')
 for rid,severity,domain,kind,subject,remediation in RISKS:
  flag(kind,severity,rid,subject+'; '+remediation,gate='REQUIRES_PHYSICAL_TEST')
 # Multiple sources of similar source-unit values are NOT automatically one physical variable.
 # Declare explicit separation: useful thermal service, physical purchased carrier,
 # physical light heat, recovered energy and separate regulatory assessment.
 semantics=[
  {'a':'VENT-COIL-HEAT','b':'GEN-CAR','relation':'useful_heat_vs_purchased_carrier','equivalent':False,'reason':'AHU useful heat may consume a shared plant, requires unique dispatch and conversion'},
  {'a':'LIGHT-HEAT-W','b':'LIGHT-RATED-W','relation':'thermal_heat_gain_vs_electrical_rating','equivalent':False,'reason':'Heat gain and electric rating differ under controls and convective/radiant split'},
  {'a':'CLIMATE-GHI','b':'SOLAR-G','relation':'horizontal_global_vs_oriented_surface','equivalent':False,'reason':'Requires validated ISO 52010 orientation and sky transposition'},
  {'a':'CON-U','b':'NODE-G','relation':'steady_u_vs_layer_node_conductance','equivalent':False,'reason':'U-value not sufficient to reconstruct layered transient heat capacity'},
  {'a':'GEN-CAR','b':'MONTH-E','relation':'accepted_hour_to_month','equivalent':'aggregation_only','reason':'Same accepted device energy; calendar aggregation only; no monthly generator dispatch'},
  {'a':'LIGHT-ACCEPTED-CONTROLLER','b':'MONTH-DEVICE-ID','relation':'controller_receipt_vs_unique_device_identity','equivalent':False,'reason':'Controller receipt list alone does not prove globally unique frozen luminaire ID'},
 ]
 existing=set(ids)
 for s in semantics:
  if s['a'] not in existing or s['b'] not in existing:flag('SEMANTIC_PAIR_MISSING','CRITICAL',str(s), 'dictionary pair incomplete',gate='BLOCK')
 # Migration risk crosswalk is only strengthened; NO rename target automatically adopted.
 anchored_types=set()
 for row in dictionary:
  for item in api_by_file[row['source']['file']]:
   if row['source_member'] in item['signature']:anchored_types.add(item['owner'])
 rename_rows=[]
 for row in rename:
  d=dict(row);d['r1_quantity_type_overlap']='YES' if row['type_id'] in anchored_types else 'UNKNOWN'
  d['r1_gate']='PUBLIC_COMPATIBILITY_ADAPTER_REQUIRED' if row['public_type']=='True' else 'INTERNAL_RENAME_UNDER_SHA_GATE'
  if row['gh_component_or_param']=='True':d['r1_gate']='GH_GUID_AND_SAVED_DEFINITION_NATIVE_GATE'
  rename_rows.append(d)
 # Source corpus coverage metadata. Being in public API is not sufficient to populate physical meaning.
 census={
  'r0_public_api_declarations':len(public),
  'r0_type_declarations':len(types),
  'wp22_physical_nodes':len(graph['nodes']),
  'wp22_physical_edges':len(graph['edges']),
  'canonical_source_anchored_quantities':len(dictionary),
  'source_anchored_public_signature_quantities':sum(x['symbol_validation']=='PUBLIC_SIGNATURE_CONFIRMED' for x in dictionary),
  'r1_source_line_relocations':len(source_drift),
  'graph_lagged_edges_excluded_from_scc':len(lag),
  'source_confirmed_same_hour_edges':len(same),
  'same_hour_scc_count':len(scc),
  'historical_type_rename_candidates':len(rename_rows),
  'physical_gap_or_review_findings':len(findings),
  'blocking_structural_errors':sum(x['gate']=='BLOCK' for x in findings),
 }
 src_hashes=sorted((row['source']['file'],row['source_sha256']) for row in dictionary)
 source_digest=hashlib.sha256('\n'.join(f'{f}:{h}' for f,h in src_hashes).encode()).hexdigest()
 result=dict(schema='wp23_r1_physical_quantity_v1',source_archive='WP23_R0_FULL_SOURCE_CANDIDATE_20261117.zip',
  baseline_physics_preserved=True,source_evidence_hash=source_digest,census=census,
  dictionary=sorted(dictionary,key=lambda x:x['id']),temporal_scc=scc,
  caution='Source anchors do not prove full producer/consumer ownership, runtime activation, native Rhino compatibility or all C# quantities classified')
 js(out/'WP23_R1_CANONICAL_DICTIONARY.json',result)
 keys=['id','physical_node','domain','source_member','source_unit','canonical_si_unit','dimension','temporal_scope','physical_owner','normative_provenance','identity_scope','source_file','source_line','symbol_validation','full_producer_consumer_closure','origin','note']
 rows=[]
 for r in sorted(dictionary,key=lambda x:x['id']):
  d=dict(r);d.update(source_file=r['source']['file'],source_line=r['source']['line']);rows.append(d)
 csvout(out/'WP23_R1_CANONICAL_DICTIONARY.csv',rows,keys)
 csvout(out/'WP23_R1_LINEAGE_EDGES.csv',lineage, list(lineage[0]))
 csvout(out/'WP23_R1_GAP_REGISTER.csv',findings,list(findings[0]))
 csvout(out/'WP23_R1_RENAME_RISK.csv',rename_rows,list(rename_rows[0]))
 js(out/'WP23_R1_SEMANTIC_NON_EQUIVALENCES.json',semantics)
 js(out/'WP23_R1_RECONCILIATION.json',dict(schema='wp23_r1_reconciliation_v1',census=census,
   corrected_source_lines=source_drift,feature_conditional_scc=graph['conditional_solver_scc'],
   physical_same_hour_scc=scc,lagged_edges=[{k:e.get(k) for k in ('source','target','temporal','feature','confidence')} for e in lag],
   semantic_non_equivalences=semantics,quality='PARTIAL_SOURCE_RECONCILIATION_NO_FULL_RUNTIME_LINEAGE'))
 print('WP23_R1_RECONCILIATION',json.dumps(census,ensure_ascii=False))
 return 1 if census['blocking_structural_errors'] else 0
if __name__=='__main__':sys.exit(main())
