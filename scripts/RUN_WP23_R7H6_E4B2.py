#!/usr/bin/env python3
"""Matched headless plant qualification. Build each source tree before running."""
import argparse,json,os,pathlib,subprocess,tempfile,shutil
from AUDIT_R7H6_E4_PERFORMANCE import annual
p=argparse.ArgumentParser();p.add_argument('--baseline-dll',type=pathlib.Path,required=True);p.add_argument('--candidate-dll',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--dotnet',default='dotnet');p.add_argument('--case',action='append',default=[]);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=False);cases=a.case or ['heating','e2b-envelope','e2b-buffer-coil']
for mode,dll in [('base',a.baseline_dll.resolve()),('candidate',a.candidate_dll.resolve())]:
 dest=out/mode;dest.mkdir();env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')}
 def run(args,name,env=env):
  with (dest/(name+'.log')).open('w') as f:r=subprocess.run(args,env=env,cwd=root,stdout=f,stderr=subprocess.STDOUT,timeout=1800)
  (dest/(name+'.exit')).write_text(str(r.returncode)+'\n');r.check_returncode()
 run([a.dotnet,str(dll)],'regression')
 with tempfile.TemporaryDirectory() as tmp:
  b=pathlib.Path(tmp)/'bench';shutil.copytree(root/'tests/IVANCALC.Eaw.R7H6.Performance.Plant',b,ignore=shutil.ignore_patterns('bin','obj'))
  run([a.dotnet,'build',str(b/'PlantBench.csproj'),'-c','Release','-p:AssemblyDir='+str(dll.parent),'-o',str(b/'out')],'plant_build')
  # The actual implementation and every dependency are from the matching binary tree.
  with (dest/'plant.json').open('w') as f:subprocess.run([a.dotnet,str(b/'out/PlantBench.dll')],cwd=root,stdout=f,check=True,timeout=1800)
 for case in cases:
  run([a.dotnet,str(dll)],case,dict(env,R7H6_E1_CASE=case,R7H6_E1_OUTPUT=str(dest)))
 print(mode,'PASS',flush=True)
x,y=[json.loads((out/m/'plant.json').read_text()) for m in ('base','candidate')]
assert not x['Prepared'] and y['Prepared']
for k in ('Cases','SuccessfulCalls','ExceptionalCalls','ResultSha256','CallsPerRepetition'):assert x[k]==y[k],k
result=dict(annual=[annual(out/'base',out/'candidate',c) for c in cases],plant=dict(baseline=x,candidate=y,speedup=x['MedianSeconds']/y['MedianSeconds']))
(out/'comparison.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n');print('E4B2 matched parity PASS',flush=True)
