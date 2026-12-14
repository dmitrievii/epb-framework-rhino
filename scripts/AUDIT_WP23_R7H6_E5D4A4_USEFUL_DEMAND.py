#!/usr/bin/env python3
"""Independent validation-only audit. Never reads expected data as solver inputs."""
import argparse, csv, json, math, statistics
from pathlib import Path
p=argparse.ArgumentParser(); p.add_argument('root',type=Path); p.add_argument('evidence',type=Path); ns=p.parse_args(); root=ns.root; e=ns.evidence
read=lambda f:json.loads(Path(f).read_text())
cal=[31,28,31,30,31,30,31,31,30,31,30,31]; office=[23,20,23,22,23,22,23,23,22,23,22,23]
base=read(e/'h5056-base/H5056_2_FINAL_RECERTIFICATION_113.json'); diag=read(e/'h5056-refdiag/H5056_2_FINAL_RECERTIFICATION_113.json'); cases={c['id']:c for c in base['cases']}; alt={c['id']:c for c in diag['cases']}
checks=0; maxerr=0.0
def close(a,b,tol=1e-7):
 global checks,maxerr
 assert math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol,(a,b,tol)
 checks+=1; maxerr=max(maxerr,abs(a-b))
trace=read(e/'h5056-base/service-balance-trace.json'); assert len(trace)==65
for c in trace:
 family=cases[c['id']]['family']; wh=9 if family=='NWG' else 28 if family=='MFH' else 21
 for i,m in enumerate(c['data']['months']): close(m['balance']['usefulDhw'], c['data']['area']*wh*(office if family=='NWG' else cal)[i]/1000)
dhw_checks=checks; dhw_max=maxerr
# Full independent NWG recovery from H5056-1 Eq.(21),(28),(32),(34), Tables 7-11, Part 2 Table 42.
bgf=3033.8676; bf=0.8*bgf; hours=[d*14 for d in office]; emission=0.083*bf; branch=.06*bf*2.42
nw=[]
for mode,k in [('raw',.20),('diagnostic',.24)]:
 candidate=read(e/f'{mode}-candidate.json'); rows=[]
 for c in candidate['cases']:
  for h in c['heatingCases']:
   if '_NWG_' not in c['caseId'] or h['caseNumber'] not in (3,4): continue
   z=h['rawUpstreamReplay']['h5056']; power=40*(.05*bf+.05*bf)*k*1.35
   for i,t in enumerate(hours): close(z['monthlyRecoverableDhwLossesKWh'][i], (emission+branch+power)*t/1000)
   for i,d in enumerate(office): close(z['monthlyUsefulDhwKWh'][i],bgf*9*d/1000)
   close(z['recoverableBreakdown']['ConditionedDistributionAndRiserEquivalentPowerWatts'],power)
   rows.append((c['caseId'],h['caseNumber']))
 assert len(rows)==4
 nw.append({'mode':mode,'q_W_mK':k,'annualRecoveryKWh':(emission+branch+power)*sum(hours)/1000,'cases':rows})
# Compare only matching service/fuel columns. Published PEB rows rounded to 0.01; inversion is approximate.
oracle=read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']; mapping={6:'2',10:'6',29:'17',35:'23'}; service=[]
for x in read(e/'h5056-base/gas-equation-trace.json'):
 c=cases[x['id']]; combination=mapping[c['table']]; r=next(z for z in oracle if z['combination']==combination); cl='site' if c['semanticCase']=='REAL_SITE' else 'reference'; v=r['tables'][cl]['rows']['PEB_total']; area=x['data']['area']; m=x['data']['months']; names=['heating','dhw','heatingAux','dhwAux']; actual=[sum(t[k] for t in m)/area for k in ['heatingComponent','dhwComponent','auxHeating','auxDhw']]; target=[v[k]/f for k,f in [('HEB_RH',1.1),('HEB_TW',1.1),('HEB_RH_HE',1.43),('HEB_TW_HE',1.43)]]
 assert abs(sum(target)-c['officialAnnualSpecificKWhM2a']) <= .025
 close(sum(actual),c['actualAnnualSpecificKWhM2a'])
 service.append(dict(id=c['id'],combination=combination,h5050Table=r['tables'][cl]['tableNumber'],actual=dict(zip(names,actual)),targetApprox=dict(zip(names,target)),delta=dict(zip(names,[a-b for a,b in zip(actual,target)])),officialHEB=c['officialAnnualSpecificKWhM2a'],actualHEB=c['actualAnnualSpecificKWhM2a'],publishedComponentRoundingClosure=sum(target)-c['officialAnnualSpecificKWhM2a']))
assert len(service)==8
refs=[]
for t in read(e/'h5056-refdiag/maximum-reference-trace.json'):
 d=t['data']; row=d['referenceCoefficientDiagnostic'];
 if not d['coefficientDiagnosticOnly']: continue
 z=row['row']; expected=[100,1,106.7,1,1.2,.5] if z['fuelClass']==0 else [87.2,1,85.7,1,1.8,.5]
 for k,v in zip(['a','b','c','d','e','f'],expected): close(z[k],v)
 a=cases[t['id']]; b=alt[t['id']]; refs.append(dict(id=t['id'],preset=a['preset'],before=a['actualAnnualSpecificKWhM2a'],after=b['actualAnnualSpecificKWhM2a'],target=a['officialAnnualSpecificKWhM2a']))
assert len(refs)==14
for k,c in cases.items():
 if c['semanticCase']!='MAX_REFERENCE': assert c['actualAnnualSpecificKWhM2a']==alt[k]['actualAnnualSpecificKWhM2a']
assert base['sourceExactPassCount']==diag['sourceExactPassCount']==0
summary={'status':'PASS_INDEPENDENT_ARITHMETIC_ONLY','dhwSourceChecks':dhw_checks,'dhwSourceMaxAbsKWh':dhw_max,'totalNumericChecks':checks,'maxAbsArithmeticDifference':maxerr,'nwgRecovery':nw,'gasServiceAttribution':service,'referenceCoefficientCases':refs,'referenceCasesChanged':sum(r['before']!=r['after'] for r in refs),'referenceMAE':{name:statistics.mean(abs(c['annualDeltaKWhM2a']) for c in data['cases'] if c['semanticCase']=='MAX_REFERENCE' and c['annualDeltaKWhM2a'] is not None) for name,data in [('base',base),('diagnostic',diag)]},'sourceAdmission':'HOLD','notes':['No claim of source-exact installation era','H5050 published PEB service components are independently rounded; recovered final-energy targets approximate','Reference boiler diagnostic changes coefficients only, not the unresolved gain state or all reference equipment','No hourly physical source changed']}
(e/'e5d4a4-independent-audit.json').write_text(json.dumps(summary,indent=2)+'\n')
with (e/'gas-service-attribution.csv').open('w') as f:
 w=csv.writer(f); w.writerow(['id','combination','service','actual_kwh_m2a','target_approx_kwh_m2a','residual_kwh_m2a'])
 for r in service:
  for k in r['actual']:w.writerow([r['id'],r['combination'],k,r['actual'][k],r['targetApprox'][k],r['delta'][k]])
print(json.dumps({k:v for k,v in summary.items() if k not in ('gasServiceAttribution','referenceCoefficientCases')},indent=2))
