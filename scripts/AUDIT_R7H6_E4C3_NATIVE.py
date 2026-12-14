import argparse, json, math, pathlib, zipfile, itertools, hashlib
p=argparse.ArgumentParser();p.add_argument('--baseline',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True);a=p.parse_args();E=a.output
results=[]
for case,sub in [('heating','annual_default'),('e2b-envelope','annual_forced'),('e2b-buffer-coil','annual_forced')]:
 b=a.baseline/sub/(case+'.physical.zip');c=E/'annual_native'/(case+'.physical.zip')
 if not c.exists():continue
 try:
  with zipfile.ZipFile(b) as x,zipfile.ZipFile(c) as y:
   assert x.namelist()==y.namelist() and y.testzip() is None
   same=[];changed=[];nrows=0;max_delta=0
   for n in x.namelist():
    if x.read(n)==y.read(n):same.append(n);continue
    changed.append(n)
    if n=='hourly/thermal.jsonl':
     with x.open(n) as xx,y.open(n) as yy:
      for l,r in itertools.zip_longest(xx,yy):
       j,k=json.loads(l),json.loads(r);q=j['state'].pop('hourEnergyBalanceResidualJoules');s=k['state'].pop('hourEnergyBalanceResidualJoules');assert abs(q)<=1e-3 and abs(s)<=1e-3 and j==k,(case,n,nrows);nrows+=1;max_delta=max(max_delta,abs(q-s))
     assert nrows==9504
    elif n in ['manifest.json','reporting/at_reference_projection.json','reporting/at_national_contract.json']:
     j,k=json.loads(x.read(n)),json.loads(y.read(n));old=j.pop('acceptedEvidenceFingerprint');new=k.pop('acceptedEvidenceFingerprint');assert old!=new and j==k,(case,n)
     assert old==json.loads(x.read('manifest.json'))['acceptedEvidenceFingerprint'] and new==json.loads(y.read('manifest.json'))['acceptedEvidenceFingerprint']
    elif n=='summary.json':
     j,k=json.loads(x.read(n)),json.loads(y.read(n));q=j.pop('maximumThermalResidualJoules');s=k.pop('maximumThermalResidualJoules');assert abs(q)<=1e-3 and abs(s)<=1e-3 and j==k,(case,n)
    else:raise AssertionError((case,n,'unexpected difference'))
   assert nrows==9504 and len(same)==10 and len(changed)==5
   baseline=json.loads((a.baseline/sub/(case+'.json')).read_text());candidate=json.loads((E/'annual_native'/(case+'.json')).read_text());assert candidate['Status']=='PASS'
   results.append(dict(case=case,identicalDatasets=same,changedDatasets=changed,thermalRowsCompared=nrows,maximumResidualChangeJ=max_delta,baseline=baseline,candidate=candidate,baselineZipSha256=hashlib.sha256(b.read_bytes()).hexdigest(),candidateZipSha256=hashlib.sha256(c.read_bytes()).hexdigest()))
 except zipfile.BadZipFile:continue
assert len(results)==3, 'incomplete native annual campaign'
(E/'native_comparison.json').write_text(json.dumps(results,indent=2)+'\n')
for r in results:
 print(r['case'],r['candidate']['Status'],r['candidate']['Carrier'],r['baseline']['MaximumThermalResidualJoules'],r['candidate']['MaximumThermalResidualJoules'],len(r['identicalDatasets']),len(r['changedDatasets']))
