#!/usr/bin/env python3
"""WP23 R2 source-anchored domain ownership audit. Does not modify source code."""
import argparse,csv,hashlib,json,collections
from pathlib import Path
import spec

def write_json(p,obj):p.write_text(json.dumps(obj,ensure_ascii=False,indent=2,sort_keys=True)+'\n',encoding='utf-8')
def write_csv(p,rows,cols):
 with p.open('w',newline='',encoding='utf-8') as f:
  w=csv.DictWriter(f,fieldnames=cols,extrasaction='ignore');w.writeheader();w.writerows(rows)
def src_sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def anchor(root,filepath,excerpt):
 p=root/filepath
 if not p.is_file():raise ValueError('MISSING_SOURCE:'+filepath)
 lines=p.read_text(encoding='utf-8-sig').splitlines()
 hits=[i+1 for i,s in enumerate(lines) if excerpt in s]
 if not hits:raise ValueError('STALE_SOURCE_ANCHOR:'+filepath+' '+excerpt)
 return {'file':filepath,'line':hits[0],'matching_lines':len(hits),'excerpt':excerpt,'sha256':src_sha(p)}

def build(root,r1):
 root=Path(root);r1=Path(r1)
 dr=json.loads((r1/'WP23_R1_CANONICAL_DICTIONARY.json').read_text())['dictionary']
 with (r1/'WP23_R1_LINEAGE_EDGES.csv').open(newline='',encoding='utf-8') as f:edges=list(csv.DictReader(f))
 domains=[{'id':a,'title':b,'responsibility':c,'default_lifecycle':d} for a,b,c,d in spec.DOMAINS]
 domain_ids={d['id'] for d in domains}
 if len(domains)!=len(domain_ids):raise ValueError('DUPLICATE_DOMAIN')
 if len(dr)!=67 or len(edges)!=83:raise ValueError('UNEXPECTED_R1_CONTRACT_BASELINE')
 ops=[]
 for id,domain,path,excerpt,operation,lifecycle,kind in spec.OPERATIONS:
  if domain not in domain_ids:raise ValueError('INVALID_OPERATION_DOMAIN:'+id)
  ops.append(dict(id=id,domain=domain,operation=operation,lifecycle=lifecycle,
   source=anchor(root,path,excerpt),qualification=kind,physical_ownership_status=
    'SOURCE_GUARD_PRESENT' if kind=='SOURCE_GUARD' else
    'EXPLICIT_LIMITATION' if kind in ('LIMITED_CAPABILITY','NATIONAL_HOLD') else
    'READ_ONLY_NOT_CARRIER_OWNER' if kind in ('ASSESSMENT_ONLY','PROJECTION_ONLY') else
    'SOURCE_PATH_PRESENT_NOT_ALL_MODES_QUALIFIED'))
 if len({x['id'] for x in ops})!=len(ops):raise ValueError('DUPLICATE_OPERATION_ID')
 quantities=[]
 for q in dr:
  node=q['physical_node'];domain=spec.NODE_TO_DOMAIN.get(node)
  if not domain:raise ValueError('UNMAPPED_PHYSICAL_NODE:'+node)
  if domain not in domain_ids:raise ValueError('UNMAPPED_DOMAIN:'+node)
  # Source owner is a candidate, not a globally proven exclusive producer.
  row=dict(quantity_id=q['id'],physical_node=node,canonical_domain=domain,
   candidate_owner=q['physical_owner'],unit=q['source_unit'],dimension=q['dimension'],
   temporal_scope=q['temporal_scope'],source_file=q['source']['file'],
   source_line=q['source']['line'],source_sha256=q['source_sha256'],
   runtime_exclusive_producer='NOT_ESTABLISHED',
   source_member_status=q['symbol_validation'],
   physical_energy_role='INTERNAL_HEAT_TRANSFER_NOT_PURCHASED' if q['id']=='HYD-PUMP-WATER' else
     'DEVICE_IDENTITY_NOT_ENERGY' if q['id']=='LIGHT-ACCEPTED-CONTROLLER' else
     'ACCEPTED_CARRIER_CANDIDATE' if node in ('gencommit','pumpcommit','fanenergy','lightelectric') and q['dimension']=='energy' else
     'READ_ONLY_AGGREGATE' if node=='month' else
     'NATIONAL_INDICATOR_NOT_PHYSICAL_CARRIER' if domain=='NATIONAL' else 'PHYSICAL_SOURCE_OR_TRANSFER')
  if src_sha(root/row['source_file'])!=row['source_sha256']:
   raise ValueError('SOURCE_SHA_DRIFT:'+q['id'])
  quantities.append(row)
 flow=[]
 for e in edges:
  p,c=e['producer_node'],e['consumer_node']
  pd,cd=spec.NODE_TO_DOMAIN[p],spec.NODE_TO_DOMAIN[c]
  flow.append(dict(edge_id=e['edge_id'],from_node=p,to_node=c,from_domain=pd,to_domain=cd,
     temporal=e['temporal'],relation=e['physical_relation'],source_status=e['source_status'],
     confidence=e['confidence'],qualifier=e.get('feature',''),
     same_hour_algebraic_candidate=e['temporal']=='same_hour' and e['confidence']=='SOURCE_CONFIRMED'))
 changes=collections.Counter((x['from_domain'],x['to_domain']) for x in flow)
 domain_edges=[dict(from_domain=a,to_domain=b,edge_count=n) for (a,b),n in sorted(changes.items())]
 with (r1/'WP23_R1_RENAME_RISK.csv').open(newline='',encoding='utf-8') as f:risk=list(csv.DictReader(f))
 migration=[]
 for row in risk:
  old=row['old_name'];matched=[o for o in ops if old in o['source']['file'] or old in o['source']['excerpt']]
  migration.append(dict(old_name=old,candidate_name=row.get('candidate_name',''),source_file=row['source_file'],
       risk=row['risk'],gate=row['r1_gate'],mode='REQUIRE_GH_SAVED_DEFINITION_GATE' if row['gh_component_or_param']=='True' else
       'KEEP_PUBLIC_FACADE_OR_ADAPTER' if row['public_type']=='True' else 'INTERNAL_RENAME_LATER',
       linked_operation_ids=';'.join(o['id'] for o in matched),
       decision='NOT_AUTHORIZED_TO_RENAME_R2'))
 gap=[]
 for a,b,c,d,e,f,g in spec.GAPS:gap.append(dict(id=a,severity=b,domain=c,issue=d,status=e,evidence_or_limit=f,admission_criterion=g))
 return dict(domains=domains,operations=ops,quantity_owners=quantities,physical_edges=flow,
             domain_edges=domain_edges,migration=migration,gaps=gap)

def validate(result):
 issues=[];ds={x['id'] for x in result['domains']};qs=result['quantity_owners'];es=result['physical_edges'];ops=result['operations']
 if len(qs)!=67 or len({x['quantity_id'] for x in qs})!=67:issues.append('QUANTITY_CENSUS')
 if len(es)!=83 or len({x['edge_id'] for x in es})!=83:issues.append('EDGE_CENSUS')
 if len(ops)!=len(spec.OPERATIONS) or len({o['id'] for o in ops})!=len(ops):issues.append('OPERATION_CENSUS')
 if len(result['migration'])!=188:issues.append('RENAME_CENSUS')
 if any(q['canonical_domain'] not in ds for q in qs):issues.append('OWNER_DOMAIN')
 if any(q['runtime_exclusive_producer']!='NOT_ESTABLISHED' for q in qs):issues.append('FALSE_RUNTIME_EXCLUSIVITY')
 if any(o['qualification']=='NATIONAL_HOLD' and o['physical_ownership_status']=='SOURCE_GUARD_PRESENT' for o in ops):issues.append('FALSE_NATIONAL_OWNER')
 if any(e['temporal']=='lag_one_hour' and e['same_hour_algebraic_candidate'] for e in es):issues.append('LAG_AS_ALGEBRAIC')
 if any(x['mode']!='REQUIRE_GH_SAVED_DEFINITION_GATE' and x['gate']=='GH_GUID_AND_SAVED_DEFINITION_NATIVE_GATE' for x in result['migration']):issues.append('GH_GATE_BYPASS')
 if any(x['decision']!='NOT_AUTHORIZED_TO_RENAME_R2' for x in result['migration']):issues.append('UNAUTHORIZED_RENAME')
 if any(x['physical_energy_role']=='NATIONAL_INDICATOR_NOT_PHYSICAL_CARRIER' and x['canonical_domain']!='NATIONAL' for x in qs):issues.append('NATIONAL_PURCHASE_CONFUSION')
 if any(x['physical_energy_role']=='ACCEPTED_CARRIER_CANDIDATE' and x['dimension']!='energy' for x in qs):issues.append('PURCHASED_ENERGY_MUST_HAVE_ENERGY_DIMENSION')
 if any(x['quantity_id']=='HYD-PUMP-WATER' and x['physical_energy_role']!='INTERNAL_HEAT_TRANSFER_NOT_PURCHASED' for x in qs):issues.append('PUMP_HEAT_DOUBLE_PURCHASE_RISK')
 return issues

def main():
 p=argparse.ArgumentParser();p.add_argument('--root',required=True);p.add_argument('--r1',required=True);p.add_argument('--out',required=True);a=p.parse_args()
 root=Path(a.root).resolve();out=Path(a.out).resolve();out.mkdir(parents=True,exist_ok=True)
 r=build(root,a.r1);issues=validate(r)
 write_json(out/'WP23_R2_DOMAIN_GRAPH.json',{k:r[k] for k in ('domains','operations','physical_edges','domain_edges')})
 write_json(out/'WP23_R2_CANONICAL_OWNERS.json',r['quantity_owners'])
 write_json(out/'WP23_R2_OPERATION_PROVENANCE.json',r['operations'])
 write_csv(out/'WP23_R2_OWNER_RECONCILIATION.csv',r['quantity_owners'],list(r['quantity_owners'][0]))
 write_csv(out/'WP23_R2_DOMAIN_EDGES.csv',r['domain_edges'],list(r['domain_edges'][0]))
 write_csv(out/'WP23_R2_MIGRATION_GATE.csv',r['migration'],list(r['migration'][0]))
 write_csv(out/'WP23_R2_GAP_REGISTER.csv',r['gaps'],list(r['gaps'][0]))
 census={'domain_count':len(r['domains']),'source_anchored_operations':len(r['operations']),
         'r1_physical_quantities_mapped':len(r['quantity_owners']),'r1_physical_edges_reconciled':len(r['physical_edges']),
         'cross_domain_edges':sum(e['from_domain']!=e['to_domain'] for e in r['physical_edges']),
         'lagged_edges_not_algebraic':sum(e['temporal']=='lag_one_hour' and not e['same_hour_algebraic_candidate'] for e in r['physical_edges']),
         'historical_rename_items_held':len(r['migration']),'open_architectural_qualifications':len(r['gaps']),
         'source_guard_operations':sum(o['qualification']=='SOURCE_GUARD' for o in r['operations']),
         'full_all_mode_ownership_qualified':False,
         'source_only_census_verdict':'PASS' if not issues else 'BLOCK',
         'issues':issues}
 write_json(out/'WP23_R2_CENSUS.json',census)
 print('WP23_R2_DOMAIN_GATE',census['source_only_census_verdict'],json.dumps(census,ensure_ascii=False))
 return int(bool(issues))
if __name__=='__main__':raise SystemExit(main())
