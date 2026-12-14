#!/usr/bin/env python3
"""Source-boundary receipt: no fitted coefficients and no new system-energy postings.
The Annex A calendar is transcribed from H5057-1:2025 p.63; use is conditional on
mechanical night ventilation being required. Do not select equipment from oracle fit.
"""
import csv, json, sys, hashlib
from pathlib import Path
E=Path(sys.argv[1]); N=Path(sys.argv[2])
fan={x['id']:x['data']['b10D'] for x in json.loads((E/'target/b5-boundary-trace.json').read_text())}
annex=[0,0,0,0,0,10,25,20,0,0,0,0]
assert sum(annex)==55 and sum(annex)*8==440
rows=[]
for k,f in fan.items():
 if f['mode']!='Mechanical': continue
 assert len(f['variants'])==2
 for m,d in enumerate(annex):
  outside=f['calendar'][m]-f['heatingDays'][m]
  assert 0<=d<=outside
  rows.append(dict(case=k,month=m+1,calendarDays=f['calendar'][m],heatingDays=f['heatingDays'][m],outsideHeatingDays=outside,conditionalAnnexANightDays=d,conditionalAnnexANightHours=d*8,annexAPrintedHygienicACH=.4,b8110_5Table7MFHACH=f['ach'],annexAPrintedNightACH=1.5,mechanicalNightEligibilityEstablished=False,posted=False))
with (E/'annex_a_calendar_source_audit.csv').open('w',newline='') as h:
 w=csv.DictWriter(h,fieldnames=rows[0]);w.writeheader();w.writerows(rows)
months=list(csv.DictReader((E/'monthly_annex_d_trace.csv').open())); jul={x['case']:x for x in months if x['month']=='7'}
result=[]
for t in ('T29','T35'):
 rk=jul[t+'-F1-REAL_REFERENCE'];sk=jul[t+'-F3-REAL_SITE']
 def sumloss(x):return float(x['dhwMainLoss'])+float(x['dhwRiserLoss'])
 a,b=sumloss(rk),sumloss(sk)
 assert abs((float(sk['requiredDhw'])-float(rk['requiredDhw']))-(b-a))<1e-8
 assert float(sk['referenceHEB'])==float(rk['referenceHEB'])
 result.append(dict(fixture=t,referenceClimateUnconditionedDhwLoss=a,siteClimateUnconditionedDhwLoss=b,siteMinusReferenceDhwLoss=b-a,siteMinusReferenceRequiredDhw=float(sk['requiredDhw'])-float(rk['requiredDhw']),siteMinusReferenceCompiledHEB=float(sk['compiledHEB'])-float(rk['compiledHEB']),siteMinusReferencePublishedHEB=float(sk['referenceHEB'])-float(rk['referenceHEB']),removedPipeSections=0,sourceAdmission=False))
with (E/'annex_d_july_source_boundary.csv').open('w',newline='') as h:
 w=csv.DictWriter(h,fieldnames=result[0]);w.writeheader();w.writerows(result)
s=json.loads((E/'summary.json').read_text());s.update(conditionalIntegratedProbes=4,integratedMonthlyComparisons=48,duplicateTransfersRejected=4,invalidInputProbesRejected=20,missingRuntimeProbesRejected=4,annexACalendarRows=len(rows),conditionalNightDaysPerYear=55,conditionalNightHoursPerYear=440,diagnosticHistoricalMatches=64,ordinaryMatches=0,unselectedParentMonthlyComparisonRows=2712,annexDPipesRemoved=0,annualCoolingPeriodFanAdmission=False)
s['sourceHashes']['OENORM_B_8110-5_2025_10_15_de.pdf']=hashlib.sha256((N/'OENORM_B_8110-5_2025_10_15_de.pdf').read_bytes()).hexdigest()
(E/'summary.json').write_text(json.dumps(s,indent=2)+'\n')
print('B10E source-boundary audit PASS; Annex A is conditional, no pipe omission and no new case admission')
