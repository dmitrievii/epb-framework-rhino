#!/usr/bin/env python3
"""Fail-closed structural checks for the WP23-R1 physical dictionary/lineage.
Does not make unproven claims of general physical closure or Rhino native behavior.
"""
import argparse,csv,json,hashlib,copy,sys
from pathlib import Path
from specs import UNITS
LIFECYCLES={'frozen_static','hour_input','hour_preparation','hour_trial','hour_accepted','physical_month','physical_year','national_month','reporting'}

def check(root, dictionary, edges, semantics, strict_source=True):
 issues=[]
 def fail(kind,item):issues.append((kind,str(item)))
 quantities=dictionary['dictionary']; byid={}
 for q in quantities:
  cid=q.get('id')
  if cid in byid:fail('DUPLICATE_ID',cid)
  byid[cid]=q
  u=q.get('source_unit'); dimension,si=UNITS.get(u,(None,None))
  if dimension!=q.get('dimension') or si!=q.get('canonical_si_unit'):fail('DIMENSION_MISMATCH',cid)
  if q.get('temporal_scope') not in LIFECYCLES:fail('INVALID_LIFECYCLE',cid)
  if not q.get('physical_owner'):fail('OWNER_MISSING',cid)
  if not q.get('normative_provenance'):fail('NORMATIVE_PROVENANCE_MISSING',cid)
  if q.get('full_producer_consumer_closure')=='VERIFIED_RUNTIME_ALL_MODES':fail('UNSUPPORTED_RUNTIME_CLAIM',cid)
  if q.get('temporal_scope') in ('physical_month','national_month') and dimension=='power':fail('MONTHLY_POWER_WITHOUT_INTEGRATION',cid)
  if u=='kWh' and q['conversion']['to_si_scale']!=3600000:fail('ENERGY_CONVERSION',cid)
  if u=='°C' and q['conversion']['to_si_offset']!=273.15:fail('CELSIUS_OFFSET',cid)
  if strict_source:
   ref=q['source'];p=Path(root)/ref['file'];line=ref['line']
   if not p.is_file():fail('MISSING_SOURCE',cid);continue
   lines=p.read_text(encoding='utf-8-sig').splitlines()
   if not 1<=line<=len(lines) or q['source_member'] not in lines[line-1]:fail('STALE_SOURCE_ANCHOR',cid)
   if hashlib.sha256(p.read_bytes()).hexdigest()!=q['source_sha256']:fail('SOURCE_HASH_DRIFT',cid)
 eids=set()
 for e in edges:
  if e['edge_id'] in eids:fail('DUPLICATE_EDGE',e['edge_id'])
  eids.add(e['edge_id'])
  if e['temporal']=='lag_one_hour' and e['lifecycle']!='previous_accepted_state':fail('LAG_IN_SAME_HOUR',e['edge_id'])
  if e['temporal']=='same_hour' and e['lifecycle']!='same_hour_candidate':fail('SAME_HOUR_SEMANTICS',e['edge_id'])
  if e['source_status']=='STALE_SOURCE':fail('STALE_GRAPH_EDGE',e['edge_id'])
  if e['consumer_node'] in ('h5050','h5056','h5059') and e['confidence'] in ('OPEN_GAP','UNQUALIFIED_ROUTE') and e.get('certification')=='NATIONAL_CERTIFIED':fail('FALSE_NATIONAL_CERTIFICATION',e['edge_id'])
 for pair in semantics:
  if pair['a'] not in byid or pair['b'] not in byid:fail('UNRESOLVED_SEMANTIC_PAIR',str(pair))
  # Different physical meanings must never become an unconditional alias.
  if pair['relation'] in ('useful_heat_vs_purchased_carrier','thermal_heat_gain_vs_electrical_rating','horizontal_global_vs_oriented_surface','steady_u_vs_layer_node_conductance','controller_receipt_vs_unique_device_identity') and pair['equivalent'] is not False:
   fail('FALSE_QUANTITY_EQUIVALENCE',pair['relation'])
 return issues

def main():
 p=argparse.ArgumentParser();p.add_argument('--root',required=True);p.add_argument('--out',required=True);a=p.parse_args()
 out=Path(a.out);d=json.loads((out/'WP23_R1_CANONICAL_DICTIONARY.json').read_text());edges=list(csv.DictReader((out/'WP23_R1_LINEAGE_EDGES.csv').open()));sem=json.loads((out/'WP23_R1_SEMANTIC_NON_EQUIVALENCES.json').read_text())
 issues=check(a.root,d,edges,sem)
 result={'verdict':'PASS' if not issues else 'BLOCK','tested_quantities':len(d['dictionary']),'tested_edges':len(edges),'issues':issues}
 (out/'WP23_R1_VALIDATION.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
 print('WP23_R1_GATE',result['verdict'],'quantities',len(d['dictionary']),'edges',len(edges),'issues',len(issues))
 for v in issues[:10]:print('FAILED',v)
 return int(bool(issues))
if __name__=='__main__':sys.exit(main())
