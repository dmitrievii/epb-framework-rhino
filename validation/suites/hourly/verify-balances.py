#!/usr/bin/env python3
"""Independent audit of public Stage C CSV exports (not a thermal-matrix re-solve or hash-chain reconstruction)."""
import csv, json, math, sys
from collections import defaultdict, Counter
from pathlib import Path
p=Path(sys.argv[1]); warm=True; dhw=sys.argv[2]=='dhw'; heat_kind='district_heat' if dhw else 'gas'
def read(n):
    with (p/n).open() as f:return list(csv.DictReader(f))
a=read('public-ahu.csv'); z=read('public-zones.csv'); g=read('public-plant.csv'); d=read('public-devices.csv'); meta=json.loads((p/'public-runtime-export.json').read_text()); run=json.loads((p/'public-calculate.json').read_text())
N=9504; init=744; annual=8760; eps=1e-8
owner_zones=({'CAV':{'Z1'},'CAV2':{'Z2'},'VAV':{'Z3'}} if (p/'three-owner-topology.json').exists() else {'CAV':{'Z1'},'VAV':{'Z2','Z3'}} if (p/'variable-topology.json').exists() else {'CAV':{'Z1','Z2'},'VAV':{'Z3'}})
K=len(owner_zones); ND=5+3*K
assert run['Status']=='Completed' and not run['Complete'] and meta['IsComplete']==False
assert len(g)==N and len(a)==K*N and len(z)==3*N and len(d)==ND*N
assert all(int(x['prepared_hour'])==i and int(x['year_hour'])==(i-init)%annual for i,x in enumerate(g))
for records,identity,expected in [(a,'ahu',set(owner_zones)),(z,'zone',{'Z1','Z2','Z3'})]:
    ids=defaultdict(set)
    for r in records:
        h=int(r['prepared_hour']); assert 0<=h<N and int(r['year_hour'])==(h-init)%annual and r[identity] not in ids[h];ids[h].add(r[identity])
    assert len(ids)==N and all(v==expected for v in ids.values())
D=defaultdict(lambda:defaultdict(float)); device_ids=defaultdict(set); kinds=defaultdict(Counter)
for r in d:
    h=int(r['prepared_hour']); key=r['device_id']; assert 0<=h<N and key not in device_ids[h];device_ids[h].add(key);kinds[h][r['kind']]+=1;v=float(r['kwh']);assert math.isfinite(v) and v>=-eps;D[h][r['kind']]+=v
expected=Counter(compressor=1,ahu_fan=2*K,fc_fan=3,pump=K); expected[heat_kind]=1
assert all(device_ids[h]==device_ids[0] and kinds[h]==expected for h in range(N))
assert set(f['DeviceId'] for f in meta['Fans'])=={r['device_id'] for r in d[:ND] if r['kind']=='ahu_fan'}
assert {r['device_id'] for r in d[:ND] if r['kind']=='fc_fan'}=={'FAN_COIL:'+x+':FAN' for x in ('Z1','Z2','Z3')}
A=defaultdict(lambda:defaultdict(float)); Z=defaultdict(lambda:defaultdict(float)); mx=defaultdict(float)
def err(k,x):
    assert math.isfinite(x);mx[k]=max(mx[k],abs(x))
def v(r,k):
    n=float(r[k]);assert math.isfinite(n);return n
for r in a:
    h=int(r['prepared_hour']);
    for k in ('heat_kwh','cool_kwh','cold_gen_kwh','condensate_kg','pump_kwh'):assert v(r,k)>=-eps;A[h][k]+=v(r,k)
    for k in ('moist_energy_residual_kwh','moist_vapor_residual_kg'):err(k,v(r,k))
for r in z:
    h=int(r['prepared_hour']);
    for k in ('fc_net_kwh','fc_coil_kwh','fc_fan_kwh','fc_gross_kwh','fc_latent_kwh','fc_condensate_kg','j2_condensate_kg'):assert v(r,k)>=-eps;Z[h][k]+=v(r,k)
    err('fc_coil_balance_kwh',v(r,'fc_coil_kwh')-v(r,'fc_gross_kwh')-v(r,'fc_latent_kwh'));err('fc_net_balance_kwh',v(r,'fc_net_kwh')-v(r,'fc_gross_kwh')+v(r,'fc_fan_kwh'));err('fc_zone_delivered_kwh',v(r,'fc_net_kwh')-max(0,-v(r,'load_w'))/1000);err('fc_condensate_kg',v(r,'fc_condensate_kg')-v(r,'j2_condensate_kg'));Z[h]['room_heat']+=max(0,v(r,'load_w'))/1000
    assert v(r,'humidity_kgkg')>=0 and v(r,'co2_ppm')>=0
s=defaultdict(float); c=Counter(); peak_h=peak_c=0.
wdraw=read('public-dhw.csv') if dhw else None
if dhw: assert len(wdraw)==N
for h,r in enumerate(g):
    n={k:v(r,k) for k in r if k not in ('year_hour','prepared_hour')};
    q_dhw=v(wdraw[h],'delivered_kwh') if dhw else 0.
    if dhw:
        assert int(wdraw[h]['prepared_hour'])==h and int(wdraw[h]['year_hour'])==int(r['year_hour'])
        err('dhw_delivery_kwh',q_dhw-v(wdraw[h],'required_kwh'));err('dhw_unmet_kwh',v(wdraw[h],'unmet_kwh'));err('dhw_draw_heat_kwh',q_dhw-v(wdraw[h],'draw_litres')*.998*.001163*35);err('dhw_shared_carrier_kwh',v(wdraw[h],'shared_carrier_kwh')-n['heating_carrier_kwh'])
    err('heating_balance_kwh',n['generated_heat_kwh']-n['room_heat_kwh']-n['heat_ahu_kwh']-n['heat_loss_kwh']-q_dhw);err('carrier_conversion_kwh',n['generated_heat_kwh']-(1 if dhw else .9)*n['heating_carrier_kwh']);err('cooling_balance_kwh',n['chiller_kwh']-n['ahu_cold_gen_kwh']-n['fc_cold_gen_kwh']);err('eer_kwh',n['compressor_kwh']-n['chiller_kwh']/meta['ChillerEer']);err('rejection_kwh',n['rejection_kwh']-n['chiller_kwh']-n['compressor_kwh']);err('heat_capacity_excess_kw',max(0,n['generated_heat_kwh']-meta['HeatingNameplate']));err('cold_capacity_excess_kw',max(0,n['chiller_kwh']-meta['ColdNameplate']));err('reserved_capacity_excess_kw',max(0,n['ahu_reserved_kw']+n['fc_peak_kw']-meta['ColdNameplate']));err('humidity_residual_kg',n['humidity_residual_kg']);err('co2_residual_kg',n['co2_residual_kg']);err('room_heat_zone_kwh',n['room_heat_kwh']-Z[h]['room_heat']);
    for x,y in [('ahu_cooling_kwh','cool_kwh'),('ahu_cold_gen_kwh','cold_gen_kwh'),('pump_kwh','pump_kwh')]:err('ahu_sum_'+x,n[x]-A[h][y])
    for x,y in [('fc_net_kwh','fc_net_kwh'),('fc_cold_gen_kwh','fc_coil_kwh'),('fc_fan_kwh','fc_fan_kwh')]:err('fc_sum_'+x,n[x]-Z[h][y])
    for kind,key in [(heat_kind,'heating_carrier_kwh'),('compressor','compressor_kwh'),('ahu_fan','ahu_fan_kwh'),('fc_fan','fc_fan_kwh'),('pump','pump_kwh')]:err('device_sum_'+kind,D[h][kind]-n[key])
    if h>=init:
        for k,x in n.items():s[k]+=x
        if dhw:
            s['dhw_delivered_kwh']+=q_dhw;s['draw_litres']+=v(wdraw[h],'draw_litres');c['joint_room_ahu_dhw_hours']+=q_dhw>eps and n['room_heat_kwh']>eps and n['heat_ahu_kwh']>eps
        peak_h=max(peak_h,n['generated_heat_kwh']);peak_c=max(peak_c,n['chiller_kwh']);ah=n['ahu_cold_gen_kwh']>eps;fc=n['fc_cold_gen_kwh']>eps;c['joint_cooling_hours']+=ah and fc;c['ahu_only_hours']+=ah and not fc;c['fc_only_hours']+=fc and not ah;c['fc_active_hours']+=fc;c['cold_nameplate_hours']+=abs(n['chiller_kwh']-meta['ColdNameplate'])<eps;c['joint_heating_hours']+=n['room_heat_kwh']>eps and n['heat_ahu_kwh']>eps
assert all(x<=eps for x in mx.values()),dict(mx)
assert c['joint_heating_hours']>0
assert (c['joint_cooling_hours']>0 if warm else c['fc_active_hours']==0)
for k,f in [('AnnualRoomHeatKwh','room_heat_kwh'),('AnnualGeneratorHeatKwh','generated_heat_kwh'),('AnnualOtherCarrierKwh','heating_carrier_kwh')]:assert abs(run['Audit'][k]-s[f])<1e-7
s['electricity_kwh']=sum(s[k] for k in ['compressor_kwh','ahu_fan_kwh','fc_fan_kwh','pump_kwh'])
# Independent device/month aggregation from accepted hour CSV, never from result totals.
from datetime import datetime,timedelta
from hashlib import sha256
month_index=[(datetime(2001,1,1)+timedelta(hours=i)).month-1 for i in range(annual)]
monthly=defaultdict(lambda:[0.]*12)
for r in d:
    h=int(r['prepared_hour'])
    if h>=init:monthly[r['device_id']][month_index[h-init]]+=float(r['kwh'])
proof=json.loads((p/'device-months.json').read_text()); rows=proof['Devices']; assert proof['AnnualHours']==annual and proof['InitializationHours']==init and proof['AcceptedDeviceHourReceipts']==len(d) and proof['PhysicalMonthConserved'] and not proof['NationalPostingAdmitted']
assert set(monthly)=={x['Device']['DeviceId'] for x in rows} and len(rows)==ND
for row in rows:
    key=row['Device']['DeviceId']; assert len(row['MonthsKwh'])==12
    for a0,b0 in zip(monthly[key],row['MonthsKwh']):err('monthly_device_kwh',a0-b0)
    err('annual_device_kwh',sum(monthly[key])-row['AnnualKwh'])
    if row['Device']['Carrier']=='Electricity':assert row['H5050CarrierClassification']=='Electricity'
    elif dhw:assert row['H5050CarrierClassification'] is None and row['H5050CandidateUse']=='SharedHeatingDhwPlant'
    else:assert row['H5050CarrierClassification']=='GaseousFossil'
    if row['H5057Owner']:
        f=row['H5057Owner']; assert not f['NativeComponentBound'] and set(f['ZoneIds'])==owner_zones[f['AhuId']]
assert sum(x['H5057Owner'] is not None for x in rows)==2*K
assert all(x<=eps for x in mx.values()),dict(mx)
if dhw:assert abs(s['draw_litres']-4380)<eps and c['joint_room_ahu_dhw_hours']>0
# Check that the chain identifiers are exactly the already-published accepted transactions.
import re
chains={re.search(r'audit-chain SHA256=([0-9A-F]+)',x['Message']).group(1) for x in run['Entries'] if 'audit-chain SHA256=' in x['Message']}
assert chains=={proof['PlantChainSha256'],proof['CrossServiceChainSha256']}
print(json.dumps(dict(monthly_vectors=12*ND,monthly_max_error=mx['monthly_device_kwh'],national_posting=False,dhw=dhw,status='PASS_EXPORTED_PUBLIC_PHYSICAL_BALANCES',warm=warm,through_component=meta.get('ComponentExecutionQualified',False),prepared_hours=N,annual_hours=annual,device_receipts=len(d),unique_device_ids=sorted(device_ids[0]),ahu_receipts=len(a),zone_receipts=len(z),annual_kwh=dict(s),hours=dict(c),peaks_kw=dict(heating=peak_h,cooling=peak_c),maximum_residuals=dict(mx),accepted_hour_digest=run['Audit']['AcceptedHourVectorSha256'],limits='CSV projection audit; not independent thermal-matrix re-solve, independent commit-digest reconstruction or national certification'),indent=2))
