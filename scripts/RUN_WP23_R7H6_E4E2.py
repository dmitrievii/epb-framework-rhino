#!/usr/bin/env python3
"""Reproduce the E4E2 memory and native export qualification on .NET 8."""
import argparse, hashlib, json, os, pathlib, subprocess, zipfile
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--reference-bin',type=pathlib.Path,required=True,help='Frozen E4E1 compiled binary directory, including test harness');p.add_argument('--annual',action='store_true');a=p.parse_args()
r=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
env=os.environ.copy();env['DOTNET_PROCESSOR_COUNT']='4'
for k in tuple(env):
 if k.startswith(('R7H6_E4E1_','R7H6_E4E2_','R7H6_E1_','IVANCALC_E4D3_')):env.pop(k)
bin=out/'candidate-bin';proj=r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll='IVANCALC.Eaw.R7H3.Topology.Tests.dll'
def run(args,log,e=env):
 with log.open('w') as f:subprocess.run(args,cwd=r,env=e,stdout=f,stderr=subprocess.STDOUT,check=True)
run([a.dotnet,'build',str(proj),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],out/'build.log')
hours=[24,168,744]+([8760] if a.annual else [])
for label,folder in [('reference',a.reference_bin.resolve()),('candidate',bin)]:
 for h in hours:
  output=out/f'{label}{h}.json';run([a.dotnet,str(folder/dll)],out/f'{label}{h}.log',env|{'R7H6_E4E1_OUTPUT':str(output),'R7H6_E4E1_HOURS':str(h),'R7H6_E4E2_CHECK':'1' if label=='candidate' and h==24 else '0'})
  assert json.loads(output.read_text())['Status']=='PASS'
 for case in ('heating','e2b-envelope'):
  d=out/f'{label}_{case}';d.mkdir(exist_ok=True)
  run([a.dotnet,str(folder/dll)],out/f'{label}_{case}.log',env|{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(d)})
for h in hours:
 x,y=[json.loads((out/f'{label}{h}.json').read_text()) for label in ('reference','candidate')];assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
for case in ('heating','e2b-envelope'):
 with zipfile.ZipFile(out/f'reference_{case}'/(case+'.physical.zip')) as x,zipfile.ZipFile(out/f'candidate_{case}'/(case+'.physical.zip')) as y:
  assert set(x.namelist())==set(y.namelist());assert all(hashlib.sha256(x.read(n)).digest()==hashlib.sha256(y.read(n)).digest() for n in x.namelist())
assert 'E4E2 PACKED CONTRACT PASS' in (out/'candidate24.log').read_text()
print('E4E2 qualification PASS')
