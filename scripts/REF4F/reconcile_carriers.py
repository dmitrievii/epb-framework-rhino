#!/usr/bin/env python3
"""Non-posting inverse feasibility audit, not a normative solver or a calibration.
Reference rounding bounds constrain only this audit. Actual electrical flows stay frozen.
Wood allocation is deliberately relaxed, including unresolved cycling/readiness ownership.
"""
import csv, json, math, sys
from pathlib import Path
from collections import defaultdict
import numpy as np
from scipy.optimize import linprog
root,replay,ownership,solar,out=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
def read(p):return list(csv.DictReader(p.open()))
def save(p,rows):
 with p.open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def group(rows):
 g=defaultdict(list)
 for r in rows:g[r['plan'],r['case_id']].append(r)
 return {k:sorted(v,key=lambda r:int(r['month'])) for k,v in g.items()}
monthly=group(read(replay/'audit/monthly-comparison.csv'))
refs={(r['case_id'],r['service'],r['carrier']):(float(r['minimum']),float(r['maximum'])) for r in read(replay/'audit/reference-carrier-regions.csv')}
boilers=group(read(ownership));solars=group(read(solar));assert len(boilers)==6 and len(solars)==6
oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text());o={str(r['combination']):r['tables'] for r in oracle['resultSets']}
f={r['carrier']:[r['primaryTotal'],r['primaryNonRenewable'],r['primaryRenewable'],r['co2eq_g_per_kWh']/1000] for r in json.loads((root/'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json').read_text())['rows']}
metrics=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];area=192.;checks=0
summary=[];monthbounds=[];lp_rows=[];indicators=[]
def check(a,b,tol=1e-7):
 global checks
 assert math.isfinite(a) and abs(a-b)<=tol,(a,b);checks+=1

def distance(x,lo,hi):return max(lo-x,0,x-hi)
for (plan,case),rows in {**boilers,**solars}.items():
 bi=case.startswith('T48');ms=monthly[plan,case];assert len(ms)==len(rows)==12
 vec=lambda key:np.array([float(r[key]) for r in ms]);rvec=lambda key:np.array([float(r[key]) for r in rows]);
 target=vec('official');eh=vec('HEB_RH_Electricity');ew=vec('HEB_TW_Electricity');ah=vec('HEB_RH_HE_Electricity');aw=vec('HEB_TW_HE_Electricity');fixed=eh+ew+ah+aw
 actualh=vec('HEB_RH_SolidBiogenic');actualw=vec('HEB_TW_SolidBiogenic');actual=actualh+actualw
 if bi:
  usefulh=rvec('boiler_H');usefulw=rvec('boiler_DHW');op=rvec('legacy_operating');cycle=rvec('legacy_cycling');ready=rvec('legacy_standby');
  lower_h=usefulh+op;lower_w=usefulw;lower_total=usefulh+usefulw+op+cycle;upper_total=lower_total+ready
  for a,b in zip(actual,upper_total):check(a,b)
  for a,b in zip(actualh,rvec('legacy_H_wood')):check(a,b)
  for a,b in zip(actualw,rvec('legacy_DHW_wood')):check(a,b)
  scope='all existing standby may be removed; all cycling/readiness may be reassigned; frozen thermal inputs'
 else:
  usefulh=rvec('boiler_required_H_kWh');usefulw=rvec('boiler_required_DHW_kWh');hot=rvec('boiler_hot_zero_demand_counterfactual_kWh');lower_h=usefulh;lower_w=usefulw;lower_total=actual;upper_total=actual+hot
  for a,b,c in zip(actual,usefulh+usefulw,rvec('boiler_principal_loss_kWh')+rvec('combined_cycling_loss_kWh')):check(a,b+c)
  scope='existing conversion retained; zero-demand hot-readiness may be added; wood service split unrestricted'
 for a,b in zip(vec('EPB'),actual+fixed):check(a,b)
 hbounds=refs[case,'HEB_RH','SolidBiogenic'];wbounds=refs[case,'HEB_TW','SolidBiogenic'];
 minwood=target-.005-fixed;maxwood=target+.005-fixed
 for i in range(12):monthbounds.append(dict(plan=plan,case_id=case,month=i+1,fixed_electricity_kWh=fixed[i],existing_wood_kWh=actual[i],required_wood_min_kWh=minwood[i],required_wood_max_kWh=maxwood[i],allowed_wood_min_kWh=lower_total[i],allowed_wood_max_kWh=upper_total[i],standalone_month_residual_min_kWh=max(0,lower_total[i]-maxwood[i],minwood[i]-upper_total[i]),posting=False))
 # Variables wood H[0:12], wood TW[12:24], nonnegative interval distance[24:36].
 A=[];B=[]
 def add(v,b):A.append(v);B.append(b)
 for i in range(12):
  v=np.zeros(36);v[i]=v[12+i]=1;add(v,upper_total[i]);add(-v,-lower_total[i]);
  u=v.copy();u[24+i]=-1;add(u,maxwood[i]);u=-v;u[24+i]=-1;add(u,-minwood[i]);
 baseA=list(A);baseB=list(B);bounds=[(float(a),None) for a in lower_h]+[(float(a),None) for a in lower_w]+[(0,None)]*12;c=np.r_[np.zeros(24),np.ones(12)]
 def solve(label,extraA,extraB):
  fit=linprog(c,A_ub=np.asarray(extraA),b_ub=np.asarray(extraB),bounds=bounds,method='highs')
  if fit.success:
   maxviolation=max(0,float(np.max(np.asarray(extraA)@fit.x-np.asarray(extraB))))
   assert maxviolation<1e-6;check(fit.fun,sum(fit.x[24:]),1e-6)
   res=float(fit.fun)
  else:
   assert fit.status==2,(label,fit.message);res=None
  lp_rows.append(dict(plan=plan,case_id=case,constraint_set=label,feasible_constraints=fit.success,min_monthly_absolute_interval_residual_kWh=res,all_months_match=fit.success and res<1e-7,posting=False))
  return res
 best=solve('monthly_only',A,B); analytical=sum(max(0,a-b,c-d) for a,b,c,d in zip(lower_total,maxwood,minwood,upper_total));check(best,analytical,1e-6)
 for start,br in [(0,hbounds),(12,wbounds)]:
  v=np.zeros(36);v[start:start+12]=1;add(v,br[1]);add(-v,-br[0])
 wood=solve('annual_wood_marginal_intervals',A,B)
 # Full correlated indicator inequalities, not just marginal carrier bounds.
 A=list(baseA);B=list(baseB);table=o['33' if bi else '34']['reference' if 'F1' in case else 'site']['rows'];
 for service,start,el in [('HEB_RH',0,eh),('HEB_TW',12,ew),('HEB_RH_HE',None,ah),('HEB_TW_HE',None,aw)]:
  for j,metric in enumerate(metrics):
   v=np.zeros(36);woodactual=0.
   if start is not None:v[start:start+12]=f['SolidBiogenic'][j];woodactual=float((actualh if start==0 else actualw).sum())
   t=table[metric][service];e=float(el.sum())*f['Electricity'][j];add(v,(t+.005)*area-e);add(-v,-(t-.005)*area+e)
   indicators.append(dict(plan=plan,case_id=case,service=service,metric=metric,actual_specific=(woodactual*f['SolidBiogenic'][j]+e)/area,reference_specific=t,reference_min=t-.005,reference_max=t+.005,actual_within_rounding=abs((woodactual*f['SolidBiogenic'][j]+e)/area-t)<=.005+1e-10))
 full=solve('full_H5050_indicators_frozen_electricity',A,B)
 summary.append(dict(plan=plan,case_id=case,scope=scope,actual_wood_H_kWh=actualh.sum(),actual_wood_DHW_kWh=actualw.sum(),reference_wood_H_min=hbounds[0],reference_wood_H_max=hbounds[1],reference_wood_DHW_min=wbounds[0],reference_wood_DHW_max=wbounds[1],actual_wood_total_kWh=actual.sum(),allowed_wood_total_min_kWh=lower_total.sum(),allowed_wood_total_max_kWh=upper_total.sum(),reference_wood_total_min_kWh=hbounds[0]+wbounds[0],reference_wood_total_max_kWh=hbounds[1]+wbounds[1],monthly_only_min_residual_kWh=best,wood_annual_constraints_feasible=wood is not None,wood_annual_min_monthly_residual_kWh=wood,full_H5050_constraints_feasible=full is not None,posting=False))
for name,rows in [('carrier-reconciliation.csv',summary),('monthly-wood-bounds.csv',monthbounds),('optimization-status.csv',lp_rows),('H5050-indicator-reconstruction.csv',indicators)]:save(out/name,rows)
s=dict(vectors=len(summary),monthly_states=len(monthbounds),optimization_problems=len(lp_rows),checks=checks,monthly_only_feasible=sum(r['monthly_only_min_residual_kWh']<1e-7 for r in summary),wood_annual_constraints_feasible=sum(r['wood_annual_constraints_feasible'] for r in summary),wood_and_monthly_feasible=sum(r['wood_annual_constraints_feasible'] and r['wood_annual_min_monthly_residual_kWh']<1e-7 for r in summary),full_H5050_feasible=sum(r['full_H5050_constraints_feasible'] for r in summary),admissions=0,source='Compiled REF2 scenario receipts; relaxed mathematical feasibility only. No target used in a forward calculation.')
(out/'reconciliation-summary.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
