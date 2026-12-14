#!/usr/bin/env python3
"""Targeted E4D1 qualification from separately compiled ordinary stub binaries.
Run with --bench --baseline --candidate to reproduce, or with just --output to audit.
DOTNET_PROCESSOR_COUNT is a process-level CPU budget, not a pure thread-count ablation.
"""
import argparse, json, pathlib, subprocess, os, zipfile, hashlib
p=argparse.ArgumentParser();p.add_argument('--output',required=True,type=pathlib.Path);p.add_argument('--dotnet',default='dotnet');p.add_argument('--bench',type=pathlib.Path);p.add_argument('--baseline',type=pathlib.Path);p.add_argument('--candidate',type=pathlib.Path);a=p.parse_args();E=a.output.resolve();E.mkdir(parents=True,exist_ok=True)
fixtures=[(4,168,'chain',[]),(24,168,'grid',['changing','hot']),(48,168,'grid',['changing']),(64,168,'pairs',['changing']),(128,168,'chain',['changing']),(200,48,'grid',['changing']),(256,48,'chain',['changing'])]
cases=['e2b-buffer-coil','e2-steam','e2b-changeover']
if a.bench:
 assert a.baseline and a.candidate
 def execute(dll,args,log,env=None):
  with log.open('w') as f:subprocess.run([a.dotnet,str(dll.resolve()),*args],stdout=f,stderr=subprocess.STDOUT,env={**os.environ,**(env or {})},check=True)
 execute(a.bench,['ahu'],E/'ahu_probe.json')
 (E/'matrix').mkdir(exist_ok=True)
 for z,h,g,flags in fixtures:
  for n in [1,2,4]:execute(a.bench,[str(z),str(h),'5',g,'stable-Auto',*flags],E/'matrix'/f'{g}_{z}_p{n}.json',{'DOTNET_PROCESSOR_COUNT':str(n)})
 for case in cases:
  for side,dll in [('base',a.baseline),('candidate',a.candidate)]:
   d=E/side;d.mkdir(exist_ok=True);execute(dll,[],d/(case+'.log'),{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(d)})
 for n in [1,2,4]:execute(a.candidate,[],E/f'integrated_p{n}.log',{'DOTNET_PROCESSOR_COUNT':str(n),'R7H6_E4D1_MULTIZONE_OUTPUT':str(E/f'integrated_p{n}.json')})
read=lambda f:json.loads(f.read_text())
probe=read(E/'ahu_probe.json');assert probe['Status']=='PASS' and probe['Outcomes']==1320
matrix=[]
for z,h,g,flags in fixtures:
 data=[read(E/'matrix'/f'{g}_{z}_p{n}.json') for n in [1,2,4]]
 assert all(x['Status']=='PASS' and x['Residual']<=1e-3 and x['ProcessorCount']==n for x,n in zip(data,[1,2,4]))
 assert len({x['ResultSha256'] for x in data})==1
 matrix.append(dict(case=f'{g}_{z}',modes=data))
(E/'matrix_comparison.json').write_text(json.dumps(matrix,indent=2)+'\n')
annual=[]
for case in cases:
 b,c=[read(E/side/(case+'.json')) for side in ['base','candidate']]
 assert b['Status']==c['Status']=='PASS' and b['AcceptedHours']==c['AcceptedHours']==9504
 assert all(b[k]==c[k] for k in b if k not in ['Seconds','PeakWorkingSetBytes'])
 with zipfile.ZipFile(E/'base'/(case+'.physical.zip')) as x,zipfile.ZipFile(E/'candidate'/(case+'.physical.zip')) as y:
  assert x.testzip() is None and y.testzip() is None and x.namelist()==y.namelist() and len(x.namelist())==15
  identical=[n for n in x.namelist() if x.read(n)==y.read(n)];assert len(identical)==15,(case,identical)
 phases=[]
 for side in ['base','candidate']:
  rows=read(E/side/(case+'.profile.json'));phases.append({r['Name']:r for r in rows})
 annual.append(dict(case=case,baseline=b,candidate=c,identicalDatasets=identical,baselinePhases=phases[0],candidatePhases=phases[1]))
(E/'annual_comparison.json').write_text(json.dumps(annual,indent=2)+'\n')
if all((E/f'integrated_p{n}.json').exists() for n in [1,2,4]):
 runs=[read(E/f'integrated_p{n}.json') for n in [1,2,4]]
 assert all(x['Status']=='PASS' and x['Hours']==24 and x['ThermalResidual']<=1e-3 and x['LedgerResidual']<=1e-8 for x in runs)
 for key in ['ThermalSha256','PlantSha256','LedgerSha256','Carrier','Heating','ThermalResidual','LedgerResidual']:assert len({x[key] for x in runs})==1,key
 (E/'integrated_comparison.json').write_text(json.dumps(runs,indent=2)+'\n')
 print('Integrated plant/thermal/ledger parity PASS',flush=True)
print('AHU projection, matrix and annual qualification PASS',flush=True)
