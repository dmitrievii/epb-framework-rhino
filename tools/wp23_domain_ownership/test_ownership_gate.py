"""Adversarial tests: every fixture is synthetic, never a claimed building result."""
import unittest,sys
from pathlib import Path
from dataclasses import replace
sys.path.insert(0,str(Path(__file__).resolve().parent))
from ownership_gate import *

SHA='a'*64
class OwnershipGateTests(unittest.TestCase):
    def setUp(self):
        self.n=8760;self.init=2
        self.d=[FrozenDevice('G1','Generator','NaturalGas','GenerationDispatch','Z-A'),
                FrozenDevice('P1','Pump','Electricity','HydronicPump','Z-A'),
                FrozenDevice('F1','Fan','Electricity','AHUFan','AHU'),
                FrozenDevice('L1','Luminaire','Electricity','Lighting','Z-A')]
        self.m=[1]*(self.init+self.n)
        self.r=[]
        for h in range(self.init+self.n):
            for d in self.d:self.r.append(AcceptedDeviceHour(h,d.device_id,d.carrier,d.owner,1.0 if h>=self.init else 5.0,
                2.0 if d.kind=='Generator' else 0.0,SHA))
    def call(self,**kwargs):
        return close_physical_year(kwargs.get('devices',self.d),kwargs.get('receipts',self.r),
            initialization_hours=kwargs.get('initialization_hours',self.init),annual_hours=kwargs.get('annual_hours',self.n),
            month_by_prepared_hour=kwargs.get('month_by_prepared_hour',self.m),physical_source_sha256=kwargs.get('physical_source_sha256',SHA),
            service_allocations=kwargs.get('service_allocations',()),national_estimates=kwargs.get('national_estimates',()))
    def bad(self,pattern,**kwargs):
        with self.assertRaisesRegex(ValueError,pattern):self.call(**kwargs)
    def test_valid_annual_and_warmup_excluded(self):
        o=self.call();self.assertEqual(o['carrier_totals_kwh']['Electricity'],3*8760)
        self.assertEqual(o['carrier_totals_kwh']['NaturalGas'],8760)
        self.assertEqual(len(o['devices']),4)
    def test_repeat_deterministic(self):self.assertEqual(self.call()['projection_sha256'],self.call()['projection_sha256'])
    def test_duplicate_roster_id(self):self.bad('DUPLICATE_FROZEN_ID',devices=self.d+[replace(self.d[1],owner='Other')])
    def test_duplicate_device_hour(self):self.bad('DUPLICATE_DEVICE_HOUR',receipts=self.r+[self.r[0]])
    def test_missing_hour(self):self.bad('INCOMPLETE_ACCEPTED_DEVICE_HOURS',receipts=self.r[1:])
    def test_reassigned_carrier(self):self.bad('REASSIGNED_DEVICE_OWNER_OR_CARRIER',receipts=[replace(self.r[0],carrier='Electricity')]+self.r[1:])
    def test_reassigned_owner(self):self.bad('REASSIGNED_DEVICE_OWNER_OR_CARRIER',receipts=[replace(self.r[0],owner='Other')]+self.r[1:])
    def test_trial_rejected(self):self.bad('TRIAL_POSTED_AS_ACCEPTED',receipts=[replace(self.r[0],phase='trial')]+self.r[1:])
    def test_source_hash(self):self.bad('RECEIPT_SOURCE_MISMATCH',receipts=[replace(self.r[0],physical_source_sha256='b'*64)]+self.r[1:])
    def test_unregistered(self):self.bad('UNREGISTERED_DEVICE',receipts=[replace(self.r[0],device_id='X')]+self.r[1:])
    def test_nonfinite(self):self.bad('NONFINITE_OR_NEGATIVE_ENERGY',receipts=[replace(self.r[0],purchased_kwh=float('nan'))]+self.r[1:])
    def test_negative(self):self.bad('NONFINITE_OR_NEGATIVE_ENERGY',receipts=[replace(self.r[0],purchased_kwh=-1)]+self.r[1:])
    def test_pump_heat_double_post(self):self.bad('TRANSFER_IN_PURCHASE_LEDGER',receipts=[replace(self.r[1],useful_heat_kwh=1)]+self.r[2:])
    def test_invalid_annual(self):self.bad('INVALID_PHYSICAL_YEAR',annual_hours=8759)
    def test_invalid_month(self):self.bad('INVALID_CALENDAR',month_by_prepared_hour=[13]+self.m[1:])
    def test_out_of_range_hour(self):self.bad('HOUR_OUT_OF_RANGE',receipts=[replace(self.r[0],prepared_hour=-1)]+self.r[1:])
    def test_fan_wrong_carrier(self):self.bad('INVALID_ELECTRICAL_CARRIER',devices=[replace(self.d[2],carrier='NaturalGas')]+self.d[:2]+self.d[3:])
    def test_national_estimate_never_posts(self):
        base=self.call();other=self.call(national_estimates=[NationalEstimate('H5059-FastTrack','Z-A',1,999999)])
        self.assertEqual(base['carrier_totals_kwh'],other['carrier_totals_kwh'])
        self.assertEqual(base['projection_sha256'],other['projection_sha256'])
    def test_shared_generator_single_purchased_receipt_two_services(self):
        a=[]
        for h in range(self.init+self.n):
            a.extend([ServiceAllocation(h,'G1','AHU',1.0),ServiceAllocation(h,'G1','ROOM_HEATING',1.0)])
        o=self.call(service_allocations=a)
        self.assertEqual(o['carrier_totals_kwh']['NaturalGas'],8760)
        self.assertEqual(o['service_allocation_count'],2*(self.init+self.n))
    def test_duplicate_generator_service_allocation(self):
        a=[ServiceAllocation(0,'G1','AHU',1),ServiceAllocation(0,'G1','AHU',1)]
        self.bad('DUPLICATE_SERVICE_ALLOCATION',service_allocations=a)
    def test_allocation_does_not_conserve_useful_heat(self):
        self.bad('GENERATOR_SERVICE_ALLOCATION_NOT_CLOSED',service_allocations=[ServiceAllocation(0,'G1','AHU',3)])
    def test_allocation_no_generator(self):
        self.bad('ALLOCATION_WITHOUT_GENERATOR',service_allocations=[ServiceAllocation(0,'P1','AHU',1)])
    def test_same_physical_id_two_services_not_two_carriers(self):
        self.bad('DUPLICATE_FROZEN_ID',devices=self.d+[replace(self.d[0],kind='Auxiliary',carrier='Electricity')])
    def test_missing_receipt_proof(self):self.bad('INVALID_RECEIPT_PROOF',physical_source_sha256='')

if __name__=='__main__':unittest.main(verbosity=2)
