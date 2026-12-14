"""Independent *reference* physical owner gate for WP23 R2.
Not wired into production Calculate, and tests here use explicitly synthetic receipts.
The rules describe what a subsequent native accepted-hour gate must enforce.
"""
from dataclasses import dataclass,asdict
from collections import defaultdict
import hashlib,json,math,re

CARRIER_FAMILIES={'Electricity','NaturalGas','HeatingOil','Biomass','DistrictHeat','Other'}
KINDS={'Generator','Pump','Fan','Luminaire','Auxiliary'}
@dataclass(frozen=True)
class FrozenDevice:
    device_id:str
    kind:str
    carrier:str
    owner:str
    zone_id:str

@dataclass(frozen=True)
class AcceptedDeviceHour:
    prepared_hour:int
    device_id:str
    carrier:str
    owner:str
    purchased_kwh:float
    useful_heat_kwh:float
    physical_source_sha256:str
    phase:str='accepted'

@dataclass(frozen=True)
class ServiceAllocation:
    prepared_hour:int
    generator_id:str
    service_id:str
    useful_heat_kwh:float

@dataclass(frozen=True)
class NationalEstimate:
    method:str
    zone_id:str
    month:int
    estimate_kwh:float

def fail(msg):raise ValueError('WP23-R2-OWNER-HOLD:'+msg)

def close_physical_year(devices,receipts,*,initialization_hours,annual_hours,month_by_prepared_hour,
                        physical_source_sha256,service_allocations=(),national_estimates=()):
    if not isinstance(initialization_hours,int) or initialization_hours<0 or annual_hours not in (8760,8784):
        fail('INVALID_PHYSICAL_YEAR')
    total=initialization_hours+annual_hours
    if len(month_by_prepared_hour)!=total or any(not isinstance(m,int) or not 1<=m<=12 for m in month_by_prepared_hour):
        fail('INVALID_CALENDAR')
    if not re.fullmatch(r'[0-9a-f]{64}',physical_source_sha256):fail('INVALID_RECEIPT_PROOF')
    roster={}
    for d in devices:
        if not d.device_id or not d.owner or not d.zone_id or d.kind not in KINDS or d.carrier not in CARRIER_FAMILIES:
            fail('INVALID_FROZEN_DEVICE')
        if d.kind in ('Pump','Fan','Luminaire') and d.carrier!='Electricity':fail('INVALID_ELECTRICAL_CARRIER')
        if d.device_id in roster:fail('DUPLICATE_FROZEN_ID:'+d.device_id)
        roster[d.device_id]=d
    if not roster:fail('EMPTY_DEVICE_ROSTER')
    seen={};monthly=defaultdict(lambda:[0.0]*12)
    for r in receipts:
        d=roster.get(r.device_id)
        if d is None:fail('UNREGISTERED_DEVICE:'+r.device_id)
        if r.phase!='accepted':fail('TRIAL_POSTED_AS_ACCEPTED:'+r.device_id)
        if not isinstance(r.prepared_hour,int) or r.prepared_hour<0 or r.prepared_hour>=total:
            fail('HOUR_OUT_OF_RANGE:'+r.device_id)
        if (r.prepared_hour,r.device_id) in seen:fail('DUPLICATE_DEVICE_HOUR:'+r.device_id)
        if r.owner!=d.owner or r.carrier!=d.carrier:fail('REASSIGNED_DEVICE_OWNER_OR_CARRIER:'+r.device_id)
        if r.physical_source_sha256!=physical_source_sha256:fail('RECEIPT_SOURCE_MISMATCH:'+r.device_id)
        if not all(math.isfinite(v) and v>=0 for v in (r.purchased_kwh,r.useful_heat_kwh)):
            fail('NONFINITE_OR_NEGATIVE_ENERGY:'+r.device_id)
        if d.kind!='Generator' and r.useful_heat_kwh>0:fail('TRANSFER_IN_PURCHASE_LEDGER:'+r.device_id)
        seen[(r.prepared_hour,r.device_id)]=r
        if r.prepared_hour>=initialization_hours:
            monthly[(d.device_id,d.carrier)][month_by_prepared_hour[r.prepared_hour]-1]+=r.purchased_kwh
    if len(seen)!=total*len(roster):fail('INCOMPLETE_ACCEPTED_DEVICE_HOURS')
    allocations={};by_gen_hour=defaultdict(float)
    for a in service_allocations:
        d=roster.get(a.generator_id)
        if d is None or d.kind!='Generator':fail('ALLOCATION_WITHOUT_GENERATOR')
        if not isinstance(a.prepared_hour,int) or not 0<=a.prepared_hour<total:fail('ALLOCATION_HOUR_OUT_OF_RANGE')
        if not a.service_id or not math.isfinite(a.useful_heat_kwh) or a.useful_heat_kwh<0:
            fail('INVALID_SERVICE_ALLOCATION')
        key=(a.prepared_hour,a.generator_id,a.service_id)
        if key in allocations:fail('DUPLICATE_SERVICE_ALLOCATION')
        allocations[key]=a
        by_gen_hour[(a.prepared_hour,a.generator_id)]+=a.useful_heat_kwh
    for key,allocated in by_gen_hour.items():
        generated=seen[key].useful_heat_kwh
        if abs(allocated-generated)>1e-8*max(1,generated):fail('GENERATOR_SERVICE_ALLOCATION_NOT_CLOSED')
    for n in national_estimates:
        if n.method=='' or n.zone_id=='' or not 1<=n.month<=12 or not math.isfinite(n.estimate_kwh):
            fail('INVALID_NATIONAL_ESTIMATE')
    # National estimates are intentionally NOT added to the physical ledger.
    ordered=[{'device_id':x,'carrier':c,'monthly_kwh':monthly[(x,c)]} for x,c in sorted(monthly)]
    totals=defaultdict(float)
    for row in ordered:totals[row['carrier']]+=sum(row['monthly_kwh'])
    lineage={'physical_source_sha256':physical_source_sha256,'annual_hours':annual_hours,
             'initialization_hours':initialization_hours,'devices':ordered,
             'carrier_totals_kwh':dict(sorted(totals.items())),'service_allocation_count':len(allocations)}
    serial=json.dumps(lineage,sort_keys=True,ensure_ascii=False,separators=(',',':'))
    lineage['projection_sha256']=hashlib.sha256(serial.encode()).hexdigest()
    lineage['status']='REFERENCE_GATE_PASS_NOT_NATIVE_RUNTIME_QUALIFICATION'
    return lineage
