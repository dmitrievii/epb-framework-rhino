#!/usr/bin/env python3
"""Forensic saved-cache comparison and census equivalence; no reference inputs to production."""
import argparse,csv,calendar,json,math
from pathlib import Path
from collections import Counter
p=argparse.ArgumentParser();p.add_argument('prior_evidence',type=Path);p.add_argument('census',type=Path);p.add_argument('out',type=Path);p.add_argument('--baseline-census',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
def rows(p):
 with p.open(newline='') as f:return list(csv.DictReader(f))
def write(p,rr):
 with p.open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rr[0]));w.writeheader();w.writerows(rr)
rr=rows(a.prior_evidence/'numeric_records_2025.csv'); arrays=rows(a.prior_evidence/'monthly_array_slots_2025.csv'); ix={(x['project'],x['table'],x['ordinal'],x['blob_field'],int(x['array_index'])):x for x in arrays}; saved=[]; annualchecks=[]
for x in rr:
 if x['table']!='EAW_AUT_TW':continue
 key=tuple(x[k] for k in ('project','table','ordinal')); get=lambda b,i:ix[key+(b,i)]; L=[get('blbArrQ_WA_WV_WS',i) for i in range(3)]; Q=[get('BlbarrQ_TW_x',i) for i in range(4)]; bf=float(x['BF']); declared=x['Zirkulation']=='1'; assert x['Zirkulation'] in ('1','2')
 for arr,name in zip(L+Q[1:3],['Q_TW_WA','Q_TW_WV','Q_TW_WS','Q_tw_wwwb','Q_HE']):
  delta=float(arr['sum_slots_1_to_12'])-float(x[name]);assert abs(delta)<1e-8;annualchecks.append(delta)
 for m in range(1,13):
  d=calendar.monthrange(2025,m)[1]; e,di,st=[float(z[f'slot_{m}']) for z in L]; required,u,c,w=[float(z[f'slot_{m}']) for z in Q]; norm=(27+.011*bf)/1000*24*d; calc=max(0,u+e+di+st-.5*(c+w)); assert abs(c-norm)<1e-8 and abs(calc-required)<1e-8
  saved.append(dict(project=x['project'],ordinal=x['ordinal'],month=m,bf=bf,days=d,circulation_declared=int(declared),useful=u,emission=e,distribution=di,storage=st,saved_circ=c,saved_exchanger=w,saved_required=required,eq226_installed=norm,eq226_declared=norm if declared else 0,eq38_calculated=calc,eq38_error=calc-required,record_sha256=x['record_sha256'],required_blob_sha256=Q[0]['blob_sha256']))
write(a.out/'saved_dhw_months.csv',saved)
modes=['consolidated','conventional','printed','hp-default-rating']; annual={}; monthly={}; comp=[]
for mode in modes:
 an='H5056_2_FINAL_RECERTIFICATION_113.csv';mo='H5056_2_MONTHLY_1356.csv'; annual[mode]={x['id']:x for x in rows(a.census/mode/an)}; monthly[mode]=rows(a.census/mode/mo);assert len(monthly[mode])==12*len(annual[mode]); assert len(annual[mode])==113 if mode=="consolidated" else True
 if a.baseline_census:
  for name,fields in [(an,['official_annual_specific','actual_annual_specific','annual_delta','actual_annual_specific_hteb','monthly_max_delta_kwh','monthly_pass']),(mo,['expected_heb_kwh','actual_heb_kwh','delta_kwh','numeric_pass'])]:
   x=rows(a.census/mode/name);y=rows(a.baseline_census/mode/name);assert len(x)==len(y); n=sum(all(i[k]==j[k] for k in fields+['id']+(['month'] if name==mo else [])) for i,j in zip(x,y));assert n==len(x);comp.append(dict(mode=mode,file=name,equal_rows=n,total=len(x)))
prior={r['id']:r for r in rows(a.prior_evidence/'baseline-case-ledger.csv')}; ledger=[]
for k in annual[modes[0]]:
 ex=[m for m in modes if k in annual[m] and annual[m][k]['actual_annual_specific']]; matches=[m for m in ex if annual[m][k]['monthly_pass'].lower()=='true'];status='MATCH' if matches else 'RESIDUAL' if ex else 'BLOCKED'; ledger.append(dict(id=k,status=status,group=prior[k]['group'],executed_modes=';'.join(ex),matching_modes=';'.join(matches),previous_status=prior[k]['status']));assert status==prior[k]['status']
write(a.out/'case-ledger.csv',ledger)
if comp:write(a.out/'census-comparison.csv',comp)
ref={}
for x in monthly[modes[0]]:ref[x['id']]=ref.get(x['id'],0)+float(x['expected_heb_kwh'])
cache=[]
for x in rr:
 if x['table']!='EAW_AUT_Erg' or not x.get('HEB'):continue
 v=float(x['HEB']);
 if v<=0:continue
 k=min(ref,key=lambda k:abs(ref[k]-v));cache.append(dict(project=x['project'],ordinal=x['ordinal'],stored_HEB=v,nearest_any_case=k,nearest_annual_kwh=ref[k],absolute_gap=abs(ref[k]-v),within_1kWh=int(abs(ref[k]-v)<=1),record_sha256=x['record_sha256']))
if cache:write(a.out/'cache_identity_comparison.csv',cache)
s=dict(saved_records=len(saved)//12,monthly_rows=len(saved),annual_scalar_checks=len(annualchecks),max_annual_scalar_error=max(map(abs,annualchecks)),eq38_max_abs_error=max(abs(x['eq38_error']) for x in saved),declared_circulation_consistent=sum(abs(x['saved_circ']-x['eq226_declared'])<1e-8 for x in saved),declared_circulation_conflicts=sum(abs(x['saved_circ']-x['eq226_declared'])>=1e-8 for x in saved),cache_heb_positive_records=len(cache),cache_heb_within_1kwh=sum(x['within_1kWh'] for x in cache),case_status=dict(Counter(x['status'] for x in ledger)),comparison=comp)
(a.out/'audit-summary.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
