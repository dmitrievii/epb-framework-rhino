#!/usr/bin/env python3
"""Reproduce targeted E4D2 headless qualification from independently extracted trees."""
import argparse, hashlib, json, os, pathlib, subprocess, zipfile
P=pathlib.Path
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument('--baseline-root',required=True,type=P)
ap.add_argument('--candidate-root',required=True,type=P)
ap.add_argument('--output',required=True,type=P)
ap.add_argument('--dotnet',default='dotnet')
a=ap.parse_args(); b=a.baseline_root.resolve(); c=a.candidate_root.resolve(); e=a.output.resolve(); e.mkdir(parents=True,exist_ok=True)
dotnet=str(P(a.dotnet).resolve()) if P(a.dotnet).exists() else a.dotnet
project='tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj'
bench='tests/IVANCALC.Eaw.R7H6.Performance.E4D2/E4D2Bench.csproj'
testdll='IVANCALC.Eaw.R7H3.Topology.Tests.dll'

def execute(args,log,cwd,env=None):
    log.parent.mkdir(parents=True,exist_ok=True)
    with log.open('w',encoding='utf8') as f:subprocess.run([dotnet,*map(str,args)],cwd=cwd,env={**os.environ,**(env or {})},stdout=f,stderr=subprocess.STDOUT,check=True)

def load(p):return json.loads(p.read_text())
def sha(data):return hashlib.sha256(data).hexdigest()
for name,tree in [('base',b),('candidate',c)]:
    execute(['build',tree/project,'-c','Release','-o',e/(name+'bin'),'-m:1'],e/(name+'_build.log'),tree)
    execute(['build',c/bench,'-c','Release','-p:AssemblyDir='+str(e/(name+'bin')),'-o',e/(name+'bench'),'-m:1'],e/(name+'_bench_build.log'),c)
# Reference and candidate run sequentially, never during compilation.
physical=[]
for n in (1,2,4):
    out=e/f'p{n}'
    execute([e/'candidatebin'/testdll],e/f'p{n}.log',c,{'DOTNET_PROCESSOR_COUNT':str(n),'R7H6_E4D2_OUTPUT':str(out),'R7H6_E4D2_EXTENDED':'1'})
    assert '457/457 PASS' in (e/f'p{n}.log').read_text() and 'E4D2 MULTICORE PASS' in (e/f'p{n}.log').read_text()
    physical.append({kind:load(e/f'p{n}.{kind}.json') for kind in ('emitter','cooling','ahu','wet')})
for kind in physical[0]:
    for k,v in physical[0][kind].items():
        if k.endswith('Sha256'):assert all(x[kind][k]==v for x in physical), (kind,k)
mat=[]
for z,h,g,flags in [(4,168,'chain',[]),(24,168,'grid',['changing','hot']),(48,168,'grid',['changing']),(64,168,'pairs',['changing']),(64,168,'blocks',['changing']),(128,168,'chain',['changing']),(256,48,'chain',['changing'])]:
    rows=[]
    for side,n in [('base',4),('candidate',1),('candidate',2),('candidate',4)]:
        out=e/'matrix'/f'{g}_{z}_{side}{n}.json'
        execute([e/(side+'bench')/'E4D2Bench.dll',z,h,3,g,'stable-Auto',*flags],out,c,{'DOTNET_PROCESSOR_COUNT':str(n)})
        d=load(out);assert d['Status']=='PASS';rows.append(d)
    assert len({d['ResultSha256'] for d in rows})==1
    mat.append({'case':f'{g}_{z}','modes':rows})
integrated=[]
for n in (1,4):
    out=e/f'integrated_p{n}.json'
    execute([e/'candidatebin'/testdll],e/f'integrated_p{n}.log',c,{'DOTNET_PROCESSOR_COUNT':str(n),'R7H6_E4D1_MULTIZONE_OUTPUT':str(out)})
    integrated.append(load(out))
for k in ('ThermalSha256','PlantSha256','LedgerSha256'):assert len({d[k] for d in integrated})==1
annual=[]
for case in ('e2-steam','e2b-changeover','e2b-buffer-coil'):
    rows=[];zips=[]
    for side,tree in [('base',b),('candidate',c)]:
        out=e/'annual'/side;out.mkdir(parents=True,exist_ok=True)
        execute([e/(side+'bin')/testdll],out/f'{case}.log',tree,{'DOTNET_PROCESSOR_COUNT':'4','R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(out)})
        d=load(out/f'{case}.json');assert d['Status']=='PASS' and d['AcceptedHours']==9504;rows.append(d);zips.append(out/f'{case}.physical.zip')
    with zipfile.ZipFile(zips[0]) as x,zipfile.ZipFile(zips[1]) as y:
        assert set(x.namelist())==set(y.namelist()) and all(x.read(k)==y.read(k) for k in x.namelist());n=len(x.namelist())
    annual.append({'case':case,'modes':rows,'byteIdenticalDatasets':n})
(e/'comparison.json').write_text(json.dumps({'physical':physical,'matrix':mat,'integrated':integrated,'annual':annual},indent=2)+'\n')
print('E4D2 targeted qualification PASS')
