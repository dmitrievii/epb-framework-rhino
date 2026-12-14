#!/usr/bin/env python3
"""Independent gate mutation campaign. Every mutation must be rejected."""
import unittest,copy,csv,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from validate import check
ROOT=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]
OUT=Path(sys.argv[2]) if len(sys.argv)>2 else ROOT/'WP23_R1_RESULTS'
D=json.loads((OUT/'WP23_R1_CANONICAL_DICTIONARY.json').read_text())
E=list(csv.DictReader((OUT/'WP23_R1_LINEAGE_EDGES.csv').open()))
S=json.loads((OUT/'WP23_R1_SEMANTIC_NON_EQUIVALENCES.json').read_text())
class AuditTests(unittest.TestCase):
 def test_clean_dictionary(self):self.assertEqual(check(ROOT,D,E,S),[])
 def mutation(self,code,func):
  d,e,s=copy.deepcopy(D),copy.deepcopy(E),copy.deepcopy(S);func(d,e,s)
  outcomes=check(ROOT,d,e,s,strict_source=False)
  self.assertIn(code,[v[0] for v in outcomes],outcomes)
 def test_duplicate_quantity(self):self.mutation('DUPLICATE_ID',lambda d,e,s:d['dictionary'].append(copy.deepcopy(d['dictionary'][0])))
 def test_bad_dimension(self):self.mutation('DIMENSION_MISMATCH',lambda d,e,s:d['dictionary'][0].update(dimension='wrong'))
 def test_bad_si_unit(self):self.mutation('DIMENSION_MISMATCH',lambda d,e,s:d['dictionary'][0].update(canonical_si_unit='kWh'))
 def test_missing_owner(self):self.mutation('OWNER_MISSING',lambda d,e,s:d['dictionary'][0].update(physical_owner=''))
 def test_missing_normative_provenance(self):self.mutation('NORMATIVE_PROVENANCE_MISSING',lambda d,e,s:d['dictionary'][0].update(normative_provenance=''))
 def test_invalid_lifecycle(self):self.mutation('INVALID_LIFECYCLE',lambda d,e,s:d['dictionary'][0].update(temporal_scope='stage_unknown'))
 def test_falsified_runtime_closure(self):self.mutation('UNSUPPORTED_RUNTIME_CLAIM',lambda d,e,s:d['dictionary'][0].update(full_producer_consumer_closure='VERIFIED_RUNTIME_ALL_MODES'))
 def test_bad_energy_scale(self):
  def mut(d,e,s): next(x for x in d['dictionary'] if x['source_unit']=='kWh')['conversion']['to_si_scale']=3600
  self.mutation('ENERGY_CONVERSION',mut)
 def test_bad_celsius_offset(self):
  def mut(d,e,s): next(x for x in d['dictionary'] if x['source_unit']=='°C')['conversion']['to_si_offset']=0
  self.mutation('CELSIUS_OFFSET',mut)
 def test_lag_in_same_hour(self):
  def mut(d,e,s):next(x for x in e if x['temporal']=='lag_one_hour')['lifecycle']='same_hour_candidate'
  self.mutation('LAG_IN_SAME_HOUR',mut)
 def test_false_national_certification(self):
  def mut(d,e,s):next(x for x in e if x['consumer_node']=='h5050' and x['confidence']=='UNQUALIFIED_ROUTE')['certification']='NATIONAL_CERTIFIED'
  self.mutation('FALSE_NATIONAL_CERTIFICATION',mut)
 def test_duplicate_edge(self):self.mutation('DUPLICATE_EDGE',lambda d,e,s:e.append(copy.deepcopy(e[0])))
 def test_false_equivalence(self):self.mutation('FALSE_QUANTITY_EQUIVALENCE',lambda d,e,s:s[0].update(equivalent=True))
 def test_dropped_semantic_quantity(self):self.mutation('UNRESOLVED_SEMANTIC_PAIR',lambda d,e,s:d['dictionary'].__setitem__(slice(None),[x for x in d['dictionary'] if x['id']!=s[0]['a']]))
 def test_monthly_power(self):
  def mut(d,e,s):
   z=next(x for x in d['dictionary'] if x['dimension']=='power');z['temporal_scope']='physical_month'
  self.mutation('MONTHLY_POWER_WITHOUT_INTEGRATION',mut)
 def test_same_hour_hidden_lag(self):
  def mut(d,e,s):next(x for x in e if x['temporal']=='same_hour')['lifecycle']='previous_accepted_state'
  self.mutation('SAME_HOUR_SEMANTICS',mut)
 def test_missing_source_anchor(self):
  d=copy.deepcopy(D);d['dictionary'][0]['source']['line']=999999
  self.assertIn('STALE_SOURCE_ANCHOR',[x[0] for x in check(ROOT,d,E,S,strict_source=True)])
 def test_false_source_hash(self):
  d=copy.deepcopy(D);d['dictionary'][0]['source_sha256']='0'*64
  self.assertIn('SOURCE_HASH_DRIFT',[x[0] for x in check(ROOT,d,E,S,strict_source=True)])
if __name__=='__main__':
 suite=unittest.defaultTestLoader.loadTestsFromTestCase(AuditTests)
 res=unittest.TextTestRunner(verbosity=2).run(suite)
 sys.exit(0 if res.wasSuccessful() else 1)
