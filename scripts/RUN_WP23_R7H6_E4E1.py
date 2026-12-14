#!/usr/bin/env python3
"""Headless connected physical-building qualification; no external downloads."""
import argparse, json, os, pathlib, shutil, subprocess
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',required=True,type=pathlib.Path);p.add_argument('--reference-bin',type=pathlib.Path,help='Frozen E4D3 compiled assembly directory');p.add_argument('--annual',action='store_true');a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
env=os.environ.copy();env['DOTNET_PROCESSOR_COUNT']='4'
for key in ['IVANCALC_E4D3_WORKERS','IVANCALC_E4D3_OPERATOR','IVANCALC_E4D3_BLOCKS','IVANCALC_E4D3_PROFILE','R7H6_E4E1_NEGATIVE','R7H6_E4E1_PROFILE','R7H6_E4E1_HOURS','R7H6_E4E1_OUTPUT']:env.pop(key,None)
bin=out/'candidate-bin';project=root/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll='IVANCALC.Eaw.R7H3.Topology.Tests.dll'
with (out/'build.log').open('w') as log:subprocess.run([a.dotnet,'build',str(project),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],cwd=root,env=env,stdout=log,stderr=subprocess.STDOUT,check=True)
variants={'candidate':bin}
if a.reference_bin:
 ref=out/'reference-bin';shutil.copytree(a.reference_bin,ref,dirs_exist_ok=True);shutil.copy2(bin/dll,ref/dll);variants['reference']=ref
for label,folder in variants.items():
 for hours in [24,168,744]+([8760] if a.annual else []):
  target=out/f'{label}{hours}.json';e=env|{'R7H6_E4E1_OUTPUT':str(target),'R7H6_E4E1_HOURS':str(hours),'R7H6_E4E1_PROFILE':'1' if hours<=168 else '0'}
  with (out/f'{label}{hours}.log').open('w') as log:subprocess.run([a.dotnet,str(folder/dll)],cwd=root,env=e,stdout=log,stderr=subprocess.STDOUT,check=True)
  assert json.loads(target.read_text())['Status']=='PASS'
 with (out/f'{label}_negative.log').open('w') as log:subprocess.run([a.dotnet,str(folder/dll)],cwd=root,env=env|{'R7H6_E4E1_OUTPUT':str(out/'unused.json'),'R7H6_E4E1_NEGATIVE':'1'},stdout=log,stderr=subprocess.STDOUT,check=True)
 assert (out/f'{label}_negative.log').read_text().count('E4E1 NEGATIVE PASS')==4
if 'reference' in variants:
 for hours in [24,168,744]+([8760] if a.annual else []):
  x,y=[json.loads((out/f'{label}{hours}.json').read_text()) for label in ('reference','candidate')]
  assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
print('E4E1 qualification PASS')
