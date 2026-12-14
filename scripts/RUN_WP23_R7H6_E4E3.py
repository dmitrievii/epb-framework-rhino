#!/usr/bin/env python3
"""Reproduce E4E3 qualification. Sequential timing (unlike the overlapping initial run).
Optional --reference-dll must be a verified E4A (not E3B) reference build.
This script deliberately does not promote the fixture-specific estimator into production.
"""
import argparse, hashlib, json, os, pathlib, subprocess, zipfile, itertools
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--reference-dll',type=pathlib.Path);p.add_argument('--native',action='store_true');p.add_argument('--annual',action='store_true');p.add_argument('--annual-ram',type=pathlib.Path);p.add_argument('--annual-disk',type=pathlib.Path);a=p.parse_args();r=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
if any(out.iterdir()):raise SystemExit('Output folder must be empty')
spool=out/'spool';spool.mkdir();env={k:v for k,v in os.environ.items() if not k.startswith(('R7H6_','IVANCALC_E4D3_'))};env['DOTNET_PROCESSOR_COUNT']='4'
proj=r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll=out/'bin'/'IVANCALC.Eaw.R7H3.Topology.Tests.dll'
def run(args,log,e=env):
 with log.open('w') as f:subprocess.run(args,cwd=r,env=e,stdout=f,stderr=subprocess.STDOUT,check=True)
def execution(assembly,e,log):
 run([a.dotnet,str(assembly)],log,e);assert not any(spool.iterdir()),'scratch not cleaned'
def storage(mode):return {'R7H6_E4E2B_DISK':str(spool),'R7H6_E4E2C_BINARY':'1'} if mode=='disk' else {}
def integrated(z,h,mode):
 f=out/f'scale_{z}_{h}_{mode}';e=env|storage(mode)|{'R7H6_E4E3_ZONES':str(z),'R7H6_E4E1_HOURS':str(h),'R7H6_E4E1_OUTPUT':str(f.with_suffix('.json')),'R7H6_E4E1_PROFILE':'1'};execution(dll,e,f.with_suffix('.log'));d=json.loads(f.with_suffix('.json').read_text());assert d['Status']=='PASS' and d['Zones']==z and d['Hours']==h;return d
run([a.dotnet,'build',str(proj),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(dll.parent)],out/'build.log')
for z,h in [(24,24),(48,24),(96,24),(192,24),(48,168),(192,168)]+([(24,8760)] if a.annual else []):
 x,y=integrated(z,h,'ram'),integrated(z,h,'disk');assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
if a.native:
 for case in ('heating','e2b-envelope','e2b-buffer-coil','e2b-changeover'):
  modes=[('base',a.reference_dll.resolve())] if a.reference_dll else []
  modes.extend([('ram',dll),('disk',dll)])
  for mode,assembly in modes:
   d=out/f'{mode}_{case}';d.mkdir();execution(assembly,env|storage(mode)|{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(d)},d/'run.log');assert json.loads((d/f'{case}.json').read_text())['Status']=='PASS'
if a.annual:
 annual_ram=out/'scale_24_8760_ram.json';annual_disk=out/'scale_24_8760_disk.json'
else:annual_ram=a.annual_ram;annual_disk=a.annual_disk
if annual_ram and annual_disk:
 c=out/'calibration.json';run(['python3',str(r/'scripts/CALIBRATE_WP23_R7H6_E4E3.py'),'--evidence',str(out),'--annual-ram',str(annual_ram.resolve()),'--annual-disk',str(annual_disk.resolve()),'--output',str(c)],out/'calibration.log');execution(dll,env|{'R7H6_E4E3_RESOURCE_CALIBRATION':str(c)},out/'calibration_probe.log');assert 'E4E3 RESOURCE FINAL 16/16 PASS' in (out/'calibration_probe.log').read_text()
if a.native:run(['python3',str(r/'scripts/AUDIT_WP23_R7H6_E4E3.py'),'--evidence',str(out)],out/'native_audit.log')
print('E4E3 requested qualification completed')
