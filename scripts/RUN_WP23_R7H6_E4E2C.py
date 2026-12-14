#!/usr/bin/env python3
"""Reproduce E4E2C focused qualification with .NET 8 and ordinary GH stubs.
Use --native for three annual native cases, --annual for the integrated year.
Optional --reference-dll points to a separately compiled E4E2B topology harness.
Without it, comparisons use the same E4E2C assembly's JSON storage route.
"""
import argparse, hashlib, json, os, pathlib, subprocess, zipfile
p=argparse.ArgumentParser()
p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True)
p.add_argument('--reference-dll',type=pathlib.Path);p.add_argument('--annual',action='store_true');p.add_argument('--native',action='store_true');p.add_argument('--codec-benchmark',action='store_true')
a=p.parse_args();r=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
if any(out.iterdir()):raise SystemExit('Output folder must be empty.')
spool=out/'spool';spool.mkdir();env=os.environ.copy();env['DOTNET_PROCESSOR_COUNT']='4'
for k in tuple(env):
    if k.startswith(('R7H6_E4E1_','R7H6_E4E2_','R7H6_E4E2B_','R7H6_E4E2C_','R7H6_E1_','IVANCALC_E4D3_')):env.pop(k)
bin=out/'bin';proj=r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll=bin/'IVANCALC.Eaw.R7H3.Topology.Tests.dll';ref=a.reference_dll.resolve() if a.reference_dll else dll

def run(args,log,e=env):
    with log.open('w') as f:subprocess.run(args,cwd=r,env=e,stdout=f,stderr=subprocess.STDOUT,check=True)

def integrated(h,mode,assembly):
    e=env|{'R7H6_E4E1_HOURS':str(h),'R7H6_E4E1_OUTPUT':str(out/f'{mode}{h}.json'),'R7H6_E4E2B_DISK':str(spool)}
    if mode=='binary':e['R7H6_E4E2C_BINARY']='1'
    run([a.dotnet,str(assembly)],out/f'{mode}{h}.log',e)
    data=json.loads((out/f'{mode}{h}.json').read_text());assert data['Status']=='PASS' and data['Hours']==h;assert not any(spool.iterdir());return data

run([a.dotnet,'build',str(proj),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],out/'build.log')
run([a.dotnet,'run','--project',str(r/'tests/IVANCALC.Eaw.R7H6.EvidenceArchive.Tests/EvidenceArchive.Tests.csproj'),'-c','Release'],out/'archive_contract.log')
run([a.dotnet,str(dll)],out/'native_faults.log',env|{'R7H6_E4E2C_BINARY':'1','R7H6_E4E2B_PROBE':str(spool),'R7H6_E4E2C_RESOURCE_PROBE':str(spool)})
assert 'E4E2C ARCHIVE CONTRACT 26/26 PASS' in (out/'archive_contract.log').read_text()
log=(out/'native_faults.log').read_text();assert 'E4E2B PROBE FINAL 20 PASS' in log and 'E4E2C RESOURCE FINAL 6 PASS' in log and '457/457 PASS' in log
assert not any(spool.iterdir())
for h in [24,168,744]+([8760] if a.annual else []):
    x,y=integrated(h,'reference',ref),integrated(h,'binary',dll);assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
if a.native:
    for case in ('heating','e2b-envelope','e2b-buffer-coil'):
        folders=[]
        for mode,assembly in [('reference',ref),('binary',dll)]:
            d=out/f'{mode}_{case}';d.mkdir();folders.append(d)
            e=env|{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(d),'R7H6_E4E2B_DISK':str(spool)}
            if mode=='binary':e['R7H6_E4E2C_BINARY']='1'
            run([a.dotnet,str(assembly)],out/f'{mode}_{case}.log',e)
            assert json.loads((d/(case+'.json')).read_text())['Status']=='PASS';assert not any(spool.iterdir())
        with zipfile.ZipFile(folders[0]/(case+'.physical.zip')) as x,zipfile.ZipFile(folders[1]/(case+'.physical.zip')) as y:
            assert set(x.namelist())==set(y.namelist());assert all(hashlib.sha256(x.read(n)).digest()==hashlib.sha256(y.read(n)).digest() for n in x.namelist())
if a.codec_benchmark:
    run([a.dotnet,str(dll)],out/'codec.log',env|{'R7H6_E4E1_HOURS':'24','R7H6_E4E1_OUTPUT':str(out/'codec_fixture.json'),'R7H6_E4E2C_CODEC_BENCH':str(out/'codec.json')})
    assert 'E4E2C CODEC BENCH PASS' in (out/'codec.log').read_text()
print('E4E2C focused qualification PASS')
