#!/usr/bin/env python3
"""Matched independent Release builds: emitter outcomes, static/changing matrix and annual evidence."""
import argparse,json,os,pathlib,subprocess,tempfile,shutil
from AUDIT_R7H6_E4_PERFORMANCE import annual
p=argparse.ArgumentParser();p.add_argument('--baseline-dll',type=pathlib.Path,required=True);p.add_argument('--candidate-dll',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--dotnet',default='dotnet');p.add_argument('--case',action='append',default=[]);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True);cases=a.case or ['heating','e2b-envelope','e2b-buffer-coil']
env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')}
entries=[('base',a.baseline_dll.resolve()),('candidate',a.candidate_dll.resolve())]
for mode,dll in entries:
 dest=out/mode;dest.mkdir(exist_ok=True)
 def run(args,name,env=env):
  with (dest/(name+'.log')).open('w') as f:r=subprocess.run(args,env=env,cwd=root,stdout=f,stderr=subprocess.STDOUT,timeout=1800)
  (dest/(name+'.exit')).write_text(str(r.returncode)+'\n');r.check_returncode()
 run([a.dotnet,str(dll)],'regression');assert '457/457 PASS' in (dest/'regression.log').read_text()
 for kind in ('Emitter','Matrix'):
  with tempfile.TemporaryDirectory() as tmp:
   b=pathlib.Path(tmp)/'bench';shutil.copytree(root/('tests/IVANCALC.Eaw.R7H6.Performance.'+kind),b,ignore=shutil.ignore_patterns('bin','obj'))
   run([a.dotnet,'build',str(b/(kind+'Bench.csproj')),'-c','Release','-p:AssemblyDir='+str(dll.parent),'-o',str(b/'out')],kind.lower()+'_build')
   if kind=='Emitter':
    with (dest/'emitter.json').open('w') as f:subprocess.run([a.dotnet,str(b/'out/EmitterBench.dll')],cwd=root,stdout=f,check=True,timeout=1800)
   else:
    for label,z,change in [('static2',2,''),('static16',16,''),('changing8',8,'changing'),('hold24',24,'')]:
     with (dest/(label+'.json')).open('w') as f:subprocess.run([a.dotnet,str(b/'out/MatrixBench.dll'),str(z),'168','5',change],cwd=root,stdout=f,check=True,timeout=1800)
 print(mode,'regression and microbench complete',flush=True)
x,y=[json.loads((out/m/'emitter.json').read_text()) for m,_ in entries]
for k in ('Cases','SuccessfulCalls','ExceptionalCalls','CallsPerRepetition','ResultSha256'):assert x[k]==y[k],k
matrix=[]
for label in ('static2','static16','changing8','hold24'):
 b,c=[json.loads((out/m/(label+'.json')).read_text()) for m,_ in entries];assert b['Status']==c['Status']
 if b['Status']=='PASS':
  for k in ('ResultSha256','Residual','Hours','Zones'):assert b[k]==c[k],(label,k)
 else:assert b['Reason']==c['Reason']
 matrix.append(dict(case=label,baseline=b,candidate=c))
result=dict(emitter=dict(baseline=x,candidate=y,speedup=x['MedianSeconds']/y['MedianSeconds']),matrix=matrix,annual=[])
(out/'comparison.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n');print('Microbenchmark parity PASS',flush=True)
for case in cases:
 for mode,dll in entries:
  dest=out/mode
  runenv=dict(env,R7H6_E1_CASE=case,R7H6_E1_OUTPUT=str(dest))
  with (dest/(case+'.log')).open('w') as f:r=subprocess.run([a.dotnet,str(dll)],env=runenv,cwd=root,stdout=f,stderr=subprocess.STDOUT,timeout=1800)
  (dest/(case+'.exit')).write_text(str(r.returncode)+'\n');r.check_returncode()
  print(mode,case,'completed',flush=True)
 result['annual'].append(annual(out/'base',out/'candidate',case));(out/'comparison.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n');print(case,'parity PASS',flush=True)
