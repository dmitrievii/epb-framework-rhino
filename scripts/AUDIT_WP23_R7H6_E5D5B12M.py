#!/usr/bin/env python3
"""Independent arithmetic replay; targets used only for comparison, never as operator inputs."""
import csv, json, math, sys, hashlib
from pathlib import Path
R=Path(__file__).resolve().parents[1]; E=Path(sys.argv[1]); P=Path(sys.argv[2]); checks=0; maxerr=0
cal=[31,28,31,30,31,30,31,31,30,31,30,31]
def load(n):return json.loads((E/f'B12M_{n}.json').read_text())
def write(n,rows):
    with (E/f'B12M_{n}.csv').open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(dict.fromkeys(k for r in rows for k in r)));w.writeheader();w.writerows(rows)
def eq(a,b):
    global checks,maxerr
    d=abs(a-b);assert d<=1e-7*max(1,abs(b)),(a,b);checks+=1;maxerr=max(maxerr,d)
def require(v):
    global checks
    assert v;checks+=1
T=json.loads((R/'validation/H5057_2_2025/h5057-2-alpha12-targets.json').read_text())['variants']; targets={v['variant']:v['targets'] for v in T}
compiled=load('COMPILED'); post=load('POSTBALANCE'); night=load('NIGHT'); bounds=load('FAN_BOUNDARIES'); baseline={(r['id'],r['climate']):r for r in compiled if r['mode']=='baseline'}
fields={'fanH':'QLFh','fanC':'QLFc','coilH':'QHrlt','coilC':'QCrlt','steam':'QStrlt'}; monthly=[];annual=[];gates=[]
def compare(r,mode,keys=fields):
    target=targets[r['variant']][r['climate'].lower()]
    for k in keys:
        a=r[k];b=target[fields[k]]; require(len(a)==len(b)==12)
        z=[x-y for x,y in zip(a,b)]; match=sum(abs(x)<=.00501 for x in z)
        annual.append(dict(id=r['id'],variant=r['variant'],climate=r['climate'],mode=mode,service=k,calculated=sum(a),published_sum=sum(b),delta=sum(z),monthly_display_matches=match,max_monthly_error=max(map(abs,z))))
        for m,(x,y) in enumerate(zip(a,b),1):monthly.append(dict(id=r['id'],variant=r['variant'],climate=r['climate'],mode=mode,month=m,service=k,calculated=x,published=y,delta=x-y,display_match=abs(x-y)<=.00501))
for r in compiled:
    compare(r,r['mode']); require(r['period'] is not None)
    for i,p in enumerate(r['period']['Months']):
        eq(p['RltHeatingDays']+p['RltCoolingDays'],cal[i]);eq(p['UsageDaysHeating']+p['UsageDaysCooling'],p['UsageDays']);eq(p['UsageDaysHeating'],p['UsageDays']*p['RltHeatingDays']/cal[i]);
        f=r['fan'][i];eq(r['fanH'][i]+r['fanC'][i],f['SupplyEnergy']+f['ExtractEnergy']);
        if r['fanPosted'] is not None:eq(r['fanPosted'][i],r['fanH'][i]);require(r['auxH'][i]+1e-8>=r['fanPosted'][i])
    if r['scenario']:
        eq(sum(sum(f['energy']) for f in r['scenario']['flows'])/r['area'],r['scenario']['FinalEnergyKilowattHoursPerSquareMetreYear']);
        for i in range(12):eq(sum(f['energy'][i] for f in r['scenario']['flows'] if f['use']=='Ventilation'),r['fanH'][i]);
    if r['id']=='42' and r['heb'] is not None:
        h=r['airHeating'];
        for i,m in enumerate(h['UsefulAirHeating']):
            eq(h['UsefulAirHeating'][m],r['coilH'][i]);eq(h['EmissionLoss'][m],0);eq(h['DistributionLoss'][m],0);eq(h['TransferLoss'][m],.05*r['coilH'][i]);eq(h['IndirectSupply'][m],1.05*r['coilH'][i]);eq(h['TotalLoss'][m],h['AirHeatingCorrection'][m]+h['TransferLoss'][m]);eq(h['DirectSupply'][m],0)
    gates.append(dict(id=r['id'],climate=r['climate'],mode=r['mode'],rlt_source_closed=r['rltSource'],h5056_executable=r['heb'] is not None,h5050_materialized=r['scenario'] is not None,h5050_complete=(r['scenario'] or {}).get('IsComplete',False),note=r['rltNote'],exception=r['exception'],strict_admission=False))
for r in post:
    compare(r,'postbalance-fraction-zero-veto');
    for i in range(12):eq(r['alternativeDays'][i],0 if r['heatingFractions'][i]<=1e-12 else r['heatingDays'][i]);
    if r['variant'] in [1,3]:eq(sum(r['fanH'])+sum(r['fanC']),sum(baseline[r['id'],r['climate']]['fanH'])+sum(baseline[r['id'],r['climate']]['fanC']))
nightcsv=[]
for a in night:
    r=a['receipt'];q=r['CoolingDemand'];d=r['CoolingDays'];den=sum(x for x,y in zip(q,d) if y>0);eq(den,r['EligibleCoolingDemand']);
    if den==0:require(r['NightDays'] is None and not r['CalendarAdmissible']);continue
    n=[55*x/den if y>0 else 0 for x,y in zip(q,d)];eq(sum(n),55);require(r['CalendarAdmissible']==all(x<=y+1e-9 for x,y in zip(n,d)))
    for i,x in enumerate(n):eq(x,r['NightDays'][i]);nightcsv.append(dict(id=a['id'],climate=a['climate'],month=i+1,cooling_demand=q[i],cooling_days=d[i],night_days=x,admissible=r['CalendarAdmissible']))
fb=[]
for r in bounds:
    power=r['volume']*max(r['process'],r['nightAch'])*(r['supply']+r['extract'])/3600000;eq(power,r['power']);
    den=sum(r['qcool']) if r['nightMode']=='annual-55' else sum(x for x,y in zip(r['qcool'],r['coolingDays']) if y>0);eq(den,r['den']);budget=min(55,sum(r['coolingDays'])) if r['nightMode']=='eligible-available-budget' else 55;eq(budget,r['budget']);require(r['valid']==all(x<=y+1e-9 for x,y in zip(r['nightDays'],r['coolingDays'])))
    for i in range(12):
        h=r['heatingDays'][i];c=r['coolingDays'][i];eq(h+c,cal[i]);n=budget*r['qcool'][i]/den if c>0 else 0;eq(n,r['nightDays'][i]);fh=power*r['hours'][i]*r['usage'][i]*h/cal[i];fc=power*(r['hours'][i]*r['usage'][i]*c/cal[i]+r['nightHours']*n);eq(fh,r['fanH'][i]);eq(fc,r['fanC'][i]);eq(r['fanCHygiene'][i],r['volume']*r['hygienicAch']*(r['supply']+r['extract'])/3600000*r['hours'][i]*r['usage'][i]*c/cal[i]+power*r['nightHours']*n)
    x=dict(r,variant=2);compare(x,'fan-'+r['periodMode']+'-'+r['nightMode'],['fanH','fanC']);fb.append(dict(climate=r['climate'],period=r['periodMode'],night_mode=r['nightMode'],valid=r['valid'],design=r['design'],power=power,cooling_days=sum(r['coolingDays']),night_days=sum(r['nightDays']),fanH=sum(r['fanH']),fanC=sum(r['fanC']),fanC_hygiene=sum(r['fanCHygiene'])))
# H5050 service indicators; independent intersection of electricity conversion rounding intervals.
O=json.loads((R/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text())['resultSets']; oracle={r['combination']:r for r in O if r['combination'] in ['36','37','41','42']}; factors={'PEB_total':1.43,'PEB_nonrenewable':.43,'PEB_renewable':1.,'CO2eq':.074};services=[]
for r in compiled:
    if r['mode'] not in ['baseline','indirect-topology-counterfactual']:continue
    t=oracle[r['id']]['tables'][r['climate'].lower()];
    for field in ['HEB_RH_HE','BefEB']:
        vals=t['rows'];area=r['area'];lo=max(0,max((vals[k][field]-.005)*area/f for k,f in factors.items()));hi=min((vals[k][field]+.005)*area/f for k,f in factors.items());require(lo<=hi)
        if field=='HEB_RH_HE':v=None if r['auxH'] is None else sum(r['auxH']);kind='compiled_H5056'
        elif r['id']=='37':v=1.16*sum(r['steam']);kind='conditional_electric_steam_Eq259_no_posting'
        else:v=None if r['humidPosted'] is None else sum(r['humidPosted']);kind='compiled_H5056'
        services.append(dict(id=r['id'],climate=r['climate'],mode=r['mode'],table=t['tableNumber'],service=field,kind=kind,calculated=v,lower=lo,upper=hi,match=None if v is None else lo<=v<=hi))
reg=[]
for mode in ['default','consolidated','conventional','h5050']:
    for a in sorted((P/mode).glob('*.csv')):
        b=E/mode/a.name; A=list(csv.DictReader(a.open()));B=list(csv.DictReader(b.open()));require(A==B);reg.append(dict(mode=mode,file=a.name,records=len(A),byte_identical=a.read_bytes()==b.read_bytes(),sha_parent=hashlib.sha256(a.read_bytes()).hexdigest(),sha_current=hashlib.sha256(b.read_bytes()).hexdigest()))
for n,rows in [('MONTHLY',monthly),('ANNUAL',annual),('NIGHT_MONTHLY',nightcsv),('FAN_POLICIES',fb),('SERVICE_INTERVALS',services),('GATES',gates),('REGRESSION',reg)]:write(n,rows)
sumry=dict(checks=checks,max_arithmetic_error=maxerr,compiled_routes=len(compiled),postbalance_routes=len(post),fan_counterfactuals=len(bounds),monthly_service_comparisons=len(monthly),regression_records=sum(r['records'] for r in reg),regression_files=len(reg),regression_byte_identical=sum(r['byte_identical'] for r in reg),strict_admission=0)
(E/'B12M_SUMMARY.json').write_text(json.dumps(sumry,indent=2));print(json.dumps(sumry,indent=2))
