#!/usr/bin/env python3
"""Independent source equation and paired integrated receipt audit; never feeds targets to C#."""
import json, math, calendar, csv, sys
from pathlib import Path
root,ev=map(Path,sys.argv[1:3]); checks=0
load=lambda p:json.loads(p.read_text())
def ck(c,label):
 global checks
 checks+=1
 if not c: raise AssertionError(label)
def near(x,y,label,tol=1e-7): ck(math.isfinite(x) and math.isfinite(y) and abs(x-y)<=tol,label)
def heating(l,g,a):
 gamma=g/l
 if gamma>2 or (gamma<=0 and g>0):return 0.
 eta=a/(a+1) if abs(gamma-1)<=1e-12 else (1-gamma**a)/(1-gamma**(a+1)) if gamma>0 else 1.
 return l-eta*g
rows=load(ev/'e5d5a2.json'); ck(len(rows)==16,'case count'); seen=set();refs={}; detail=[]; summary=[]; comparisons=0; v1count=0; maxv1=0.; periodchanges=[]
targets=load(root/'validation/H5057_2_2025/h5057-2-alpha12-targets.json')['variants']
files={(mod,m):load(ev/f'mode{m}/h{mod[1:]}-2-alpha32-production-results.json') for mod in ('H5057','H5058') for m in (0,1)}
for f in files.values(): ck(f['passedVariants']==0,'statutory hold retained')
for r in rows:
 ident=(r['module'],r['variant'],r['climate']); ck(ident not in seen,'unique'); seen.add(ident)
 mod,v,c=ident; z=r['state']['Zones'][0]; ref=refs.setdefault(c,z); ck(z==ref,'reference invariant');ck(r['state']['Admission']=='REFERENCE_MONTH_STATE_CANDIDATE_ONLY','candidate status')
 result=[files[mod,m]['results'][v-1]['Climates'][0 if c=='Reference' else 1] for m in (0,1)]
 bf=r['bf']; hours=r['dailyHours']; room=r['room']; target=targets[v-1]['targets'][c.lower()] if mod=='H5057' else None
 for i in range(12):
  t=r['usageDays'][i]*hours/1000; d=calendar.monthrange(2025,i+1)[1]
  em=.083*bf*t; branch=.06*bf*2.42*t; pipe=(60-room)*(.05*bf+.05*bf)*.20*1.35*t; gain=em+branch+pipe; legacy=em+branch+1.2*pipe
  for x,y,k in [(em,r['emission'][i],'emission'),(branch,r['branch'][i],'branch'),(pipe,r['conditioned'][i],'conditioned'),(0,r['storage'][i],'storage'),(gain,r['gain'][i],'gain'),(legacy,r['legacyGain'][i],'legacy gain')]:near(x,y,k)
  q0=heating(r['heatTransfer'][i],r['baseGains'][i]+gain,r['a'][i]); q1=heating(r['heatTransfer'][i],r['baseGains'][i]+legacy,r['a'][i]);near(q0,r['qCurrent'][i],'reconstruct modern');near(q1,r['qLegacy'][i],'reconstruct legacy');near(q0,result[0]['B8110']['HeatingDemand'][i],'integrated modern');near(q1,result[1]['B8110']['HeatingDemand'][i],'integrated legacy')
  near(result[0]['B8110']['CoolingDemand'][i],result[1]['B8110']['CoolingDemand'][i],'cooling invariant');near(result[0]['B8110']['HeatTransferHeating'][i],result[1]['B8110']['HeatTransferHeating'][i],'transfer invariant')
  near(z['CalendarHeatingDays'][i],d if z['HeatingDemandKWh'][i]>1e-12 else 0,'reference state')
  near(z['ReferenceVentilationWPerK'][i],.34*.38*r['bgf']*2.6*.8,'H5050 Eq9 reference ventilation')
  near(heating(z['HeatTransferKWh'][i],z['GainsKWh'][i],z['NumericalParameterHeating'][i]),z['HeatingDemandKWh'][i],'independent reference heating balance')
  if z['CalendarHeatingDays'][i]!=r['existingDays'][i]:periodchanges.append(dict(module=mod,variant=v,climate=c,month=i+1,existing=r['existingDays'][i],reference=z['CalendarHeatingDays'][i]))
  if target and v==1:
   for k,actual in [('QhStar',q1),('Qc',result[1]['B8110']['CoolingDemand'][i])]+[(k,result[1]['Evidence'][k][i]) for k in ('QLFh','QLFc','QHrlt','QCrlt','QStrlt')]:
    delta=abs(actual-target[k][i]);near(actual,target[k][i],k,.0050001);v1count+=1;maxv1=max(maxv1,delta)
  detail.append(dict(module=mod,variant=v,climate=c,month=i+1,modernGain=gain,legacyGain=legacy,modernQh=q0,legacyQh=q1,publishedQh=target['QhStar'][i] if target else None,existingHeatingDays=r['existingDays'][i],referenceHeatingDays=z['CalendarHeatingDays'][i]))
  comparisons+=1
 if target:
  summary.append(dict(variant=v,climate=c,modernMax=max(abs(x-y) for x,y in zip(r['qCurrent'],target['QhStar'])),legacyMax=max(abs(x-y) for x,y in zip(r['qLegacy'],target['QhStar'])),annualModern=sum(r['qCurrent']),annualLegacy=sum(r['qLegacy']),annualPublished=sum(target['QhStar'])))
ck(v1count==168,'all seven quantities x 12 x 2');ck(comparisons==192,'monthly coverage');ck(len(periodchanges)==8 and all(x['month']==7 and x['climate']=='Site' for x in periodchanges),'period mismatch localized')
with (ev/'monthly_comparison.csv').open('w') as f:
 w=csv.DictWriter(f,fieldnames=detail[0]);w.writeheader();w.writerows(detail)
(ev/'independent_audit.json').write_text(json.dumps(dict(checks=checks,monthly=192,v1CellsPassed=v1count,v1MaxDelta=maxv1,summary=summary,periodDifferences=periodchanges,admission='HOLD'),indent=2)+'\n')
print(f'PASS {checks} independent checks; {v1count} Variant 1 monthly cells; max {maxv1:.9f} kWh; statutory HOLD')
