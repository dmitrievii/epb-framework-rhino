#!/usr/bin/env python3
"""Validation-only independent census and gas combined-loss reconciliation."""
import argparse,csv,json,math,statistics
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('--parent',type=Path);ns=p.parse_args();e=ns.evidence
read=lambda f:json.loads(f.read_text())
def cases(d):return {x['id']:x for x in read(d/'H5056_2_FINAL_RECERTIFICATION_113.json')['cases']}
def cells(d):
 with (d/'H5056_2_MONTHLY_1356.csv').open() as f:return {(x['id'],int(x['month'])):x for x in csv.DictReader(f)}
a,b=cases(e/'base'),cases(e/'scoped');am,bm=cells(e/'base'),cells(e/'scoped');assert len(a)==len(b)==113 and len(am)==len(bm)==1356
assert a.keys()==b.keys() and am.keys()==bm.keys()
actual=[k for k,v in a.items() if v['semanticCase']!='MAX_REFERENCE' and v['actualAnnualSpecificKWhM2a'] is not None];maximum=[k for k,v in a.items() if v['semanticCase']=='MAX_REFERENCE' and v['actualAnnualSpecificKWhM2a'] is not None]
assert len(actual)==65 and len(maximum)==33
for k in a:
 assert a[k]['officialAnnualSpecificKWhM2a']==b[k]['officialAnnualSpecificKWhM2a']
 assert (a[k]['actualAnnualSpecificKWhM2a'] is None)==(b[k]['actualAnnualSpecificKWhM2a'] is None)
for k in am:assert am[k]['expected_heb_kwh']==bm[k]['expected_heb_kwh']
for k in actual:
 assert a[k]['actualAnnualSpecificKWhM2a']==b[k]['actualAnnualSpecificKWhM2a']
 for i in range(1,13):assert am[k,i]['actual_heb_kwh']==bm[k,i]['actual_heb_kwh']
trace=read(e/'scoped/maximum-reference-trace.json'); active=[t for t in trace if t['data']['coefficientDiagnosticOnly']];assert len(active)==14
for t in active:assert not t['data']['isComplete'] and 'OIB_REFERENCE_COEFFICIENTS_ONLY_FULL_EQUIPMENT_AND_GAIN_STATE_HOLD' in t['data']['completenessNote']
changes=[dict(id=k,before=a[k]['actualAnnualSpecificKWhM2a'],after=b[k]['actualAnnualSpecificKWhM2a'],target=a[k]['officialAnnualSpecificKWhM2a']) for k in maximum if a[k]['actualAnnualSpecificKWhM2a']!=b[k]['actualAnnualSpecificKWhM2a']];assert len(changes)==10
checks=0;maxerr=0.
def close(x,y):
 global checks,maxerr
 assert math.isfinite(x) and math.isfinite(y) and abs(x-y)<=1e-8*max(1,abs(y)),(x,y)
 checks+=1;maxerr=max(maxerr,abs(x-y))
gas=read(e/'base/gas-equation-trace.json');assert gas==read(e/'scoped/gas-equation-trace.json') and len(gas)==8
for case in gas:
 for m in case['data']['months']:
  g=m['generation'];h=g['requiredHeatingKilowattHours'];d=g['requiredDhwKilowattHours'];l=g['boilerOrHeatExchangerLossKilowattHours']+.6*(g['heatingCyclingLossKilowattHours']+g['dhwCyclingLossKilowattHours'])
  r=h/(h+d) if h+d else 0; t=d/(h+d) if h+d else 0
  for x,y in [(g['requiredCombinedKilowattHours'],h+d),(g['heatingShare'],r),(g['dhwShare'],t),(g['combinedGenerationLossBeforeAllocationKilowattHours'],l),(g['heatingGenerationLossKilowattHours'],l*r),(g['dhwGenerationLossKilowattHours'],l*t),(g['heatingGenerationLossKilowattHours']+g['dhwGenerationLossKilowattHours'],l),(m['heb'],m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw'])]:close(x,y)
parent=None
if ns.parent:
 old=cases(ns.parent);om=cells(ns.parent);assert old.keys()==a.keys() and om.keys()==am.keys()
 for k in a:assert old[k]['actualAnnualSpecificKWhM2a']==a[k]['actualAnnualSpecificKWhM2a']
 for k in am:assert om[k]['actual_heb_kwh']==am[k]['actual_heb_kwh']
 parent={'annual_values':98,'monthly_values':1176,'exact':True}
res={'actual_vectors_exact':len(actual),'actual_months_exact':len(actual)*12,'maximum_vectors':len(maximum),'reference_overlays_held':len(active),'changed_reference_vectors':len(changes),'reference_mae_before':statistics.mean(abs(a[k]['annualDeltaKWhM2a']) for k in maximum),'reference_mae_after':statistics.mean(abs(b[k]['annualDeltaKWhM2a']) for k in maximum),'gas_months':96,'allocation_checks':checks,'allocation_max_absolute_error_kwh':maxerr,'strict_acceptance':0,'parent_parity':parent,'changes':changes}
(e/'independent-audit.json').write_text(json.dumps(res,indent=2)+'\n');print(json.dumps(res,indent=2))
