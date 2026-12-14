#!/usr/bin/env python3
"""Check shared maximum-reference source identity, actual receipts and guarded reporting."""
import csv,json,sys,math,hashlib
from pathlib import Path
root,ev=map(Path,sys.argv[1:]);oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json').read_text());print('oracle SHA256',hashlib.sha256((root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json').read_bytes()).hexdigest())
print('oracle keys',list(oracle))
ref={}
for t in oracle['resultTables']:
 if t['tableNumber'] in (46,48):
  ref[t['tableNumber']]=next(x for x in t['vectors'] if x['semanticCase']=='MAX_REFERENCE')
assert ref[46]['monthlyHEBKWh']==ref[48]['monthlyHEBKWh']
# Annual manifest and independent monthly table agree on the reference identity.
manifest=json.loads((root/'validation/H5056_2_2025/phase5_10/h5056-2-final-recertification-cases.json').read_text())['cases'];m=[x for x in manifest if x['table'] in (46,48) and x['semanticCase']=='MAX_REFERENCE'];assert len(m)==2 and m[0]['officialAnnualSpecificKWhM2a']==m[1]['officialAnnualSpecificKWhM2a']==13.45
parent=list(csv.DictReader((ev/'parent/cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv').open()));assert len(parent)==12
rows=[];annual=[]
for kw in (12,8):
 p=ev/f'max-reference-{kw}';v=list(csv.DictReader((p/'B11I_T48_REFERENCE_MONTHLY_12.csv').open()));assert len(v)==12
 z=json.loads((p/'maximum-reference-trace.json').read_text());assert len(z)==1 and z[0]['id']=='T48-F2-MAX_REFERENCE' and not z[0]['data']['statutoryAdmission'];data=z[0]['data'];assert data['referenceRatingKw']==kw and data['parent']['statutoryAdmission']==False
 receipt=data['parent']['b11D'];assert receipt['combinedPowerKw']==kw and not receipt['statutoryAdmission'];
 q=receipt['heating']['zones'][0]['heatingEnergyDemandKilowattHours'];q=list(q.values()) if isinstance(q,dict) else q
 report=list(csv.DictReader((p/'B11I_T48_REFERENCE_1.csv').open()))[0];assert report['classification']=='SOURCE_GAP' and report['production_execution_allowed']=='false'
 err=[];val=[]
 for i,(r,b) in enumerate(zip(v,parent)):
  assert r['id']=='T48-F2-MAX_REFERENCE' and int(r['month'])==i+1 and r['execution_state']=='EXECUTED_B11I_SHARED_REFERENCE_DIAGNOSTIC';a=float(r['actual_heb_kwh']);target=float(r['expected_heb_kwh']);assert abs(a-q[i])<1e-8 and abs(target-ref[48]['monthlyHEBKWh'][i])<1e-8
  if kw==12:assert abs(a-float(b['actual_heb_kwh']))<1e-9
  err.append(abs(a-target));val.append(a);rows.append(dict(reference_rating_kw=kw,month=i+1,expected_kwh=target,actual_kwh=a,delta_kwh=a-target,statutory_admission=False))
 assert abs(sum(val)/192-float(report['actual_annual_specific']))<1e-10
 annual.append(dict(reference_rating_kw=kw,HEB_specific=sum(val)/192,target=13.45,max_monthly_abs_error=max(err),monthly_matches=sum(x<=.011 for x in err),statutory_admission=False))
for name,rr in [('B11I_MAX_REFERENCE_MONTHLY.csv',rows),('B11I_MAX_REFERENCE_ANNUAL.csv',annual)]:
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rr[0]));w.writeheader();w.writerows(rr)
print(json.dumps(dict(published_common_vector_matches=13,compiled_reference_months=len(rows),cross_archetype_months_identical=12,annual=annual,statutory_admission='HOLD'),indent=2))
