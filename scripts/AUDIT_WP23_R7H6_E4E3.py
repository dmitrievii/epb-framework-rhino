#!/usr/bin/env python3
"""Audit physical and diagnostic equality of native exports; no numeric tolerance relaxation."""
import argparse, pathlib, json, zipfile, itertools, hashlib
p=argparse.ArgumentParser();p.add_argument('--evidence',type=pathlib.Path,required=True);a=p.parse_args();E=a.evidence;results=[]
for case in ('heating','e2b-envelope','e2b-buffer-coil','e2b-changeover'):
 paths={m:E/f'{m}_{case}'/f'{case}.physical.zip' for m in ('base','ram','disk')}
 if not paths['ram'].exists() or not paths['disk'].exists():continue
 summaries={m:json.loads((E/f'{m}_{case}'/f'{case}.json').read_text()) for m in paths if paths[m].exists()}
 assert all(x['Status']=='PASS' and x['AcceptedHours']==9504 for x in summaries.values())
 with zipfile.ZipFile(paths['ram']) as y,zipfile.ZipFile(paths['disk']) as z:
  assert y.namelist()==z.namelist() and len(y.namelist())==15 and y.testzip() is None and z.testzip() is None
  assert all(y.read(n)==z.read(n) for n in y.namelist()),case
  result=dict(Case=case,RamDiskExact=15,Summaries=summaries,ArchiveSha256={m:hashlib.sha256(p.read_bytes()).hexdigest() for m,p in paths.items() if p.exists()})
  if paths['base'].exists():
   with zipfile.ZipFile(paths['base']) as x:
    assert x.namelist()==y.namelist() and x.testzip() is None
    same=[];changed=[];count=0;delta=0
    for n in x.namelist():
     if x.read(n)==y.read(n):same.append(n);continue
     changed.append(n)
     if n=='hourly/thermal.jsonl':
      with x.open(n) as l,y.open(n) as r:
       for u,v in itertools.zip_longest(l,r):
        j,k=json.loads(u),json.loads(v);q=j['state'].pop('hourEnergyBalanceResidualJoules');s=k['state'].pop('hourEnergyBalanceResidualJoules');assert abs(q)<=.001 and abs(s)<=.001 and j==k,(case,n,count);count+=1;delta=max(delta,abs(q-s))
      assert count==9504
     elif n in ('manifest.json','reporting/at_reference_projection.json','reporting/at_national_contract.json'):
      j,k=json.loads(x.read(n)),json.loads(y.read(n));old=j.pop('acceptedEvidenceFingerprint');new=k.pop('acceptedEvidenceFingerprint');assert j==k and old==json.loads(x.read('manifest.json'))['acceptedEvidenceFingerprint'] and new==json.loads(y.read('manifest.json'))['acceptedEvidenceFingerprint']
     elif n=='summary.json':
      j,k=json.loads(x.read(n)),json.loads(y.read(n));q=j.pop('maximumThermalResidualJoules');s=k.pop('maximumThermalResidualJoules');assert abs(q)<=.001 and abs(s)<=.001 and j==k
     else:raise AssertionError((case,n,'unexpected difference'))
    result.update(Reference='E4A',ReferenceExactDatasets=same,DiagnosticOnlyDatasets=changed,ThermalRowsCompared=count,MaximumResidualDeltaJ=delta)
  results.append(result)
(E/'native_comparison.json').write_text(json.dumps(results,indent=2)+'\n');print('Audited cases:',[r['Case'] for r in results])
