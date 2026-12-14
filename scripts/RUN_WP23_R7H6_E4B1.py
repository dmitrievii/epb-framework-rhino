#!/usr/bin/env python3
"""Targeted E4/E4B1 comparison: actual production assemblies, one annual case and emitter sweep.
Build each topology test project in Release (UseGrasshopperStubs=true). Run on an idle machine.
"""
import argparse, json, os, pathlib, shutil, subprocess, tempfile
from AUDIT_R7H6_E4_PERFORMANCE import annual
p=argparse.ArgumentParser(); p.add_argument('--baseline-dll',type=pathlib.Path,required=True);p.add_argument('--candidate-dll',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--dotnet',default='dotnet');p.add_argument('--case',action='append',choices=('heating','e2-steam','e2b-envelope','e2b-buffer-coil','pump','shared'));a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=False);cases=a.case or ['heating']
for mode,dll in [('base',a.baseline_dll.resolve()),('candidate',a.candidate_dll.resolve())]:
    dest=out/mode;dest.mkdir();assert dll.is_file()
    for case in cases:
        env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')};env.update(R7H6_E1_CASE=case,R7H6_E1_OUTPUT=str(dest))
        with (dest/(case+'.log')).open('w') as f:r=subprocess.run([a.dotnet,str(dll)],env=env,cwd=root,stdout=f,stderr=subprocess.STDOUT,timeout=1800)
        (dest/(case+'.exit')).write_text(str(r.returncode)+'\n');r.check_returncode()
    with tempfile.TemporaryDirectory() as tmp:
        b=pathlib.Path(tmp)/'bench';shutil.copytree(root/'tests/IVANCALC.Eaw.R7H6.Performance.Emitter',b,ignore=shutil.ignore_patterns('obj','bin'))
        with (dest/'emitter_build.log').open('w') as f:subprocess.run([a.dotnet,'build',str(b/'EmitterBench.csproj'),'-c','Release','-p:AssemblyDir='+str(dll.parent),'-o',str(b/'out')],stdout=f,stderr=subprocess.STDOUT,check=True,timeout=1800)
        with (dest/'emitter.json').open('w') as f:subprocess.run([a.dotnet,str(b/'out/EmitterBench.dll')],stdout=f,check=True,timeout=1800)
x,y=[json.loads((out/m/'emitter.json').read_text()) for m in ('base','candidate')]
for k in ('Cases','SuccessfulCalls','ExceptionalCalls','CallsPerRepetition','ResultSha256'):assert x[k]==y[k],k
result={'annual':[annual(out/'base',out/'candidate',c) for c in cases],'emitter':{'baseline':x,'candidate':y,'speedup':x['MedianSeconds']/y['MedianSeconds']}}
(out/'comparison.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n');print('E4B1 exact parity PASS')
