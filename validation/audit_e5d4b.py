"""Independent receipt-to-oracle comparison. Targets are never solver inputs."""
import json, sys, math
from pathlib import Path
root,evidence=map(Path,sys.argv[1:3]); checks=0; cells=0; ledger=0; max_diff=0.; rows=[]
def near(a,b):
 global checks,max_diff
 assert math.isfinite(a) and math.isfinite(b)
 d=abs(a-b); max_diff=max(max_diff,d); assert d<=1e-7,(a,b,d);checks+=1
for std in ('5057','5058'):
 t=json.loads((root/f'validation/H{std}_2_2025/h{std}-2-alpha12-targets.json').read_text())
 d=json.loads((evidence/f'h{std}-2-alpha32-production-results.json').read_text())
 for r,v in zip(d['results'],t['variants']):
  assert r['Variant']==v['variant']
  for c in r['Climates']:
   e=c['Evidence'];target=v['targets' if std=='5057' else 'finalTargets'][c['Climate']];
   if std=='5057':
    values={k:e[k] for k in ('QLFh','QLFc','QHrlt','QCrlt','QStrlt')}; values['Qc']=c['B8110']['CoolingDemand']
   else:
    values={'QKKM':e['RawAbsorption'] or e['Generation'],'QKEB':e['RawMachineBoundaryQkeb'] or e['Final'],'QRejection':e['Rejection'],'QStaticPump':e['StaticPump'],'QRltPump':e['RltPump'],'QRoomFan':e['RoomFan'],'QLFc':e['FanCooling']}
    for i in range(12):
     near(e['Final'][i],sum(e[k][i] for k in ('Generation','Rejection','StaticPump','RltPump','RoomFan','FanCooling')));ledger+=1
     if e['AnnexB']:
      a=e['AnnexB']; near(a['Provision'][i],1.05*e['RawAbsorption'][i]);near(a['Incremental'][i],a['Rerun'][i]-a['Baseline'][i]);near(a['Adjusted'][i],a['Provision'][i]+a['Incremental'][i]);near(values['QKEB'][i],e['Final'][i]-a['Adjusted'][i]+e['RawAbsorption'][i]);ledger+=4
   for k,arr in values.items():
    assert len(arr)==len(target[k])==12
    diff=[abs(a-b) for a,b in zip(arr,target[k])]; cells+=12;near(max(diff),c['ComponentMaxDeltasKWh'][k]);
   rows.append({'standard':std,'variant':r['Variant'],'climate':c['Climate'],'sourceClosed':e['SourceInputsClosed'],'status':c['Status'],'components':len(values),'maxResidualKWh':max(c['ComponentMaxDeltasKWh'].values())})
print(json.dumps(dict(comparisonChecks=checks,monthlyCells=cells,ledgerChecks=ledger,maxArithmeticDifference=max_diff,branches=rows),indent=2))
