#!/usr/bin/env python3
import copy,json,unittest,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from reconcile import build,validate,anchor

class DomainTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.root=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).resolve().parents[2]
  cls.r1=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else cls.root/'WP23_R1_RESULTS'
  cls.clean=build(cls.root,cls.r1)
 def mutate(self,fn,code):
  x=copy.deepcopy(self.clean);fn(x);self.assertIn(code,validate(x))
 def test_clean(self):self.assertEqual(validate(self.clean),[])
 def test_all_historical_types_held(self):self.assertEqual(len(self.clean['migration']),188)
 def test_all_r1_edges_kept(self):self.assertEqual(len(self.clean['physical_edges']),83)
 def test_delayed_co2_excluded(self):self.assertEqual(sum(e['temporal']=='lag_one_hour' and not e['same_hour_algebraic_candidate'] for e in self.clean['physical_edges']),3)
 def test_32_source_anchored_ops(self):self.assertEqual(len(self.clean['operations']),32)
 def test_15_exclusivity_source_guards(self):self.assertEqual(sum(o['qualification']=='SOURCE_GUARD' for o in self.clean['operations']),15)
 def test_false_all_mode_proof(self):self.mutate(lambda x:x['quantity_owners'][0].update(runtime_exclusive_producer='VERIFIED'), 'FALSE_RUNTIME_EXCLUSIVITY')
 def test_duplicate_quantity(self):self.mutate(lambda x:x['quantity_owners'].append(copy.deepcopy(x['quantity_owners'][0])),'QUANTITY_CENSUS')
 def test_missing_domain(self):self.mutate(lambda x:x['quantity_owners'][0].update(canonical_domain='UNLISTED'),'OWNER_DOMAIN')
 def test_duplicate_operation(self):self.mutate(lambda x:x['operations'].append(copy.deepcopy(x['operations'][0])),'OPERATION_CENSUS')
 def test_missing_edge(self):self.mutate(lambda x:x['physical_edges'].pop(),'EDGE_CENSUS')
 def test_hidden_same_hour_lag(self):
  self.mutate(lambda x:next(e for e in x['physical_edges'] if e['temporal']=='lag_one_hour').update(same_hour_algebraic_candidate=True),'LAG_AS_ALGEBRAIC')
 def test_bypass_gh_guid_gate(self):
  def change(x):next(e for e in x['migration'] if e['gate']=='GH_GUID_AND_SAVED_DEFINITION_NATIVE_GATE').update(mode='INTERNAL_RENAME_LATER')
  self.mutate(change,'GH_GATE_BYPASS')
 def test_unapproved_rename(self):self.mutate(lambda x:x['migration'][0].update(decision='RENAMED'),'UNAUTHORIZED_RENAME')
 def test_false_national_owner(self):
  self.mutate(lambda x:next(e for e in x['operations'] if e['qualification']=='NATIONAL_HOLD').update(physical_ownership_status='SOURCE_GUARD_PRESENT'),'FALSE_NATIONAL_OWNER')
 def test_false_pump_heat_carrier(self):
  def change(x):next(e for e in x['quantity_owners'] if e['quantity_id']=='HYD-PUMP-WATER').update(physical_energy_role='ACCEPTED_CARRIER_CANDIDATE')
  self.mutate(change,'PUMP_HEAT_DOUBLE_PURCHASE_RISK')
 def test_identifier_not_purchased_kwh(self):
  def change(x):next(e for e in x['quantity_owners'] if e['quantity_id']=='LIGHT-ACCEPTED-CONTROLLER').update(physical_energy_role='ACCEPTED_CARRIER_CANDIDATE')
  self.mutate(change,'PURCHASED_ENERGY_MUST_HAVE_ENERGY_DIMENSION')
 def test_false_national_carrier(self):
  def change(x):next(e for e in x['quantity_owners'] if e['canonical_domain']!='NATIONAL').update(physical_energy_role='NATIONAL_INDICATOR_NOT_PHYSICAL_CARRIER')
  self.mutate(change,'NATIONAL_PURCHASE_CONFUSION')
 def test_missing_anchor_fail_closed(self):
  with self.assertRaisesRegex(ValueError,'STALE_SOURCE_ANCHOR'):
   anchor(self.root,'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs','SHOULD_NEVER_FIND_WP23_R2')
 def test_absent_source_fail_closed(self):
  with self.assertRaisesRegex(ValueError,'MISSING_SOURCE'):anchor(self.root,'src/MISSING.cs','a')

if __name__=='__main__':unittest.main(argv=[sys.argv[0]],verbosity=2)
