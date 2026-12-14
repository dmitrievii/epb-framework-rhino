#!/usr/bin/env python3
"""Independent receipt-level arithmetic, parent regression and reference discrimination.
No oracle is used as input to the C# calculation; this script does not independently solve H5056.
"""
import csv,json,sys,pathlib,math
root=pathlib.Path(sys.argv[1]); parent=pathlib.Path(sys.argv[2]); tables={5,6,7,9,10,11,21,22,26,27,28,29,31,33,34,35,37,39,40,41,43,44}
months='january february march april may june july august september october november december'.split()
def rows(p,name): return list(csv.DictReader(open(p/name)))
def selected(r): return r['semantic_case']=='MAX_REFERENCE' and int(r['table']) in tables
def numpass(r): return bool(r['annual_delta']) and abs(float(r['annual_delta']))<=.00501 and bool(r['monthly_max_delta_kwh']) and float(r['monthly_max_delta_kwh'])<=.0050001
annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; monthly='H5056_2_MONTHLY_1356.csv'
pa={r['id']:r for r in rows(parent,annual)}; pm={(r['id'],r['month']):r for r in rows(parent,monthly)}
checks=[]; comparison=[]; summaries={}; monthly_cmp=[]
def check(mode,id,month,name,delta,tolerance=1e-7): checks.append(dict(mode=mode,id=id,month=month,check=name,delta=delta,pass_=math.isfinite(delta) and abs(delta)<=tolerance))
for p in sorted(root.iterdir()):
 if not (p/annual).exists():continue
 mode=p.name; a=rows(p,annual); m=rows(p,monthly); assert len(a)==113 and len(m)==1356
 changed=[r['id'] for r in a if (not selected(r) or mode=='off') and r['actual_annual_specific']!=pa[r['id']]['actual_annual_specific']]
 changed_month=[r['id']+':'+r['month'] for r in m if (not selected(r) or mode=='off') and r['actual_heb_kwh']!=pm[r['id'],r['month']]['actual_heb_kwh']]
 for r in a:
  if selected(r):comparison.append(dict(mode=mode,table=r['table'],expected=r['official_annual_specific'],actual=r['actual_annual_specific'],parent=pa[r['id']]['actual_annual_specific'],delta=r['annual_delta'],max_monthly=r['monthly_max_delta_kwh'],pass_=numpass(r),state=r['execution_state']))
 for r in m:
  if selected(r):monthly_cmp.append(dict(mode=mode,**r))
 before=len(checks)
 for t in json.load(open(p/'maximum-reference-trace.json')):
  b=t['data'].get('b9');
  if not b:continue
  id=t['id']; z=b['heating']['zones'][0]; s=b['scenario']; l=b['carrierLedger']; f=z['finalBalance'];
  for i,mon in enumerate(months,1):
   heb=s['heatingEnergyDemand'][mon]; imported=sum(x['energyKilowattHours'][mon] for x in l['flows'] if not x['isExport']);
   heating_import=sum(x['energyKilowattHours'][mon] for x in l['flows'] if not x['isExport'] and x['use'] in (0,1,2,4,19))
   check(mode,id,i,'H5050 heating/DHW imports minus H5056 HEB',heating_import-heb)
   check(mode,id,i,'H5050 subsystem final minus import',s['finalEnergyDemand'][mon]-imported)
   check(mode,id,i,'service thermal plus auxiliary minus HEB',f['heatingComponentKilowattHours'][mon]+f['dhwComponentKilowattHours'][mon]+z['ledger']['auxiliaryEnergyHeating'][mon]+z['ledger']['auxiliaryEnergyDhw'][mon]-heb)
   check(mode,id,i,'H5056 HEB minus scenario HEB',z['heatingEnergyDemandKilowattHours'][mon]-heb)
   check(mode,id,i,'reference useful demand minus zone',b['demand']['heatingDemand'][mon]-z['usefulSpaceHeatingDemandKilowattHours'][mon])
   check(mode,id,i,'native auxiliary ownership minus H5056 aux',sum(c['monthlyKilowattHours'][mon] for x in l['flows'] for c in x['nativeAuxiliaryComponents'])-z['ledger']['auxiliaryEnergyHeating'][mon]-z['ledger']['auxiliaryEnergyDhw'][mon])
  check(mode,id,0,'statutory flag',float(b['statutoryAdmission'] or s['isComplete']),0)
  check(mode,id,0,'reference owner flag',float(not b['definition']['sourceId'].startswith('B9_REFERENCE_ONLY:')),0)
  check(mode,id,0,'reference central storage units',b['definition']['dhwTopology']['lossInput']['systemUnitCount']-1,0)
 q=[r for r in a if selected(r) and r['actual_annual_specific']]; delta=[float(r['annual_delta']) for r in q]; subset=checks[before:]
 summaries[mode]=dict(target_executed=len(q),target_pass=sum(numpass(r) for r in q),census_numeric_pass=sum(numpass(r) for r in a),annual_mae=sum(map(abs,delta))/len(delta),monthly_pass=sum(bool(r['actual_heb_kwh']) and abs(float(r['delta_kwh']))<=.0050001 for r in m if selected(r)),unselected_annual_differences=changed,unselected_monthly_differences=changed_month,arithmetic_checks=len(subset),arithmetic_pass=sum(x['pass_'] for x in subset))
 def out(name,rs):
  if rs:
   with open(root/name,'w') as f:w=csv.DictWriter(f,fieldnames=rs[0].keys());w.writeheader();w.writerows(rs)
out('annual_comparison.csv',comparison);out('monthly_comparison.csv',monthly_cmp);out('receipt_checks.csv',checks)
summary=dict(stage='B9',statutory_admission='HOLD',strict_source_exact=0,mode_results=summaries,checks=len(checks),checks_pass=sum(x['pass_'] for x in checks),max_abs_check=max(abs(x['delta']) for x in checks),qualification_target=66,notes='Receipt arithmetic only; no independent H5056 equation reconstruction. H5050 maximum-reference published service indicators not qualified.')
(root/'summary.json').write_text(json.dumps(summary,indent=2)); print(json.dumps(summary,indent=2))
