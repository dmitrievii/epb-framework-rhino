#!/usr/bin/env python3
"""Reproduce experimental disk-backed accepted evidence qualification (Linux/.NET 8).
Default: archive contracts, native transactional fault injection, and 24/168/744-hour
matched integrated cases. Add --annual and/or --native for longer campaigns.
"""
import argparse, hashlib, json, os, pathlib, subprocess, zipfile
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--annual',action='store_true');p.add_argument('--native',action='store_true');a=p.parse_args()
r=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
if any(out.iterdir()):raise SystemExit('Output folder must be empty.')
spool=out/'spool';spool.mkdir();env=os.environ.copy();env['DOTNET_PROCESSOR_COUNT']='4'
for k in tuple(env):
    if k.startswith(('R7H6_E4E1_','R7H6_E4E2_','R7H6_E4E2B_','R7H6_E1_','IVANCALC_E4D3_')):env.pop(k)
bin=out/'bin';proj=r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll=bin/'IVANCALC.Eaw.R7H3.Topology.Tests.dll'
def run(args,log,e=env):
    with log.open('w') as f:subprocess.run(args,cwd=r,env=e,stdout=f,stderr=subprocess.STDOUT,check=True)
run([a.dotnet,'build',str(proj),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],out/'build.log')
run([a.dotnet,'run','--project',str(r/'tests/IVANCALC.Eaw.R7H6.EvidenceArchive.Tests/EvidenceArchive.Tests.csproj'),'-c','Release'],out/'archive_contract.log')
run([a.dotnet,str(dll)],out/'native_faults.log',env|{'R7H6_E4E2B_PROBE':str(spool)})
assert 'E4E2B ARCHIVE CONTRACT 16/16 PASS' in (out/'archive_contract.log').read_text()
assert 'E4E2B PROBE FINAL 20 PASS' in (out/'native_faults.log').read_text()
assert not any(spool.iterdir())
hours=[24,168,744]+([8760] if a.annual else [])
for h in hours:
    records=[]
    for mode in ('memory','disk'):
        e=env|{'R7H6_E4E1_HOURS':str(h),'R7H6_E4E1_OUTPUT':str(out/f'{mode}{h}.json')}
        if mode=='disk':e['R7H6_E4E2B_DISK']=str(spool)
        run([a.dotnet,str(dll)],out/f'{mode}{h}.log',e)
        data=json.loads((out/f'{mode}{h}.json').read_text());assert data['Status']=='PASS';records.append(data)
        assert not any(spool.iterdir())
    x,y=records;assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
if a.native:
    for case in ('heating','e2b-envelope','e2b-buffer-coil'):
        folders=[]
        for mode in ('memory','disk'):
            d=out/f'{mode}_{case}';d.mkdir();folders.append(d)
            e=env|{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(d)}
            if mode=='disk':e['R7H6_E4E2B_DISK']=str(spool)
            run([a.dotnet,str(dll)],out/f'{mode}_{case}.log',e)
            assert json.loads((d/(case+'.json')).read_text())['Status']=='PASS';assert not any(spool.iterdir())
        with zipfile.ZipFile(folders[0]/(case+'.physical.zip')) as x,zipfile.ZipFile(folders[1]/(case+'.physical.zip')) as y:
            assert set(x.namelist())==set(y.namelist());assert all(hashlib.sha256(x.read(n)).digest()==hashlib.sha256(y.read(n)).digest() for n in x.namelist())
print('E4E2B focused qualification PASS')
