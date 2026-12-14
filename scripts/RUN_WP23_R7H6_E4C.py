#!/usr/bin/env python3
"""E4C matched isolated dense/sparse campaign. Build reference and candidate
against the exact corresponding binary directories; do not raise production
admission solely on the basis of these synthetic results.
"""
import argparse, hashlib, json, os, pathlib, shutil, subprocess, tempfile, zipfile
p=argparse.ArgumentParser()
p.add_argument('--baseline-dll',type=pathlib.Path,required=True)
p.add_argument('--candidate-dll',type=pathlib.Path,required=True)
p.add_argument('--output',type=pathlib.Path,required=True)
p.add_argument('--dotnet',default='dotnet')
p.add_argument('--forced-candidate-dll',type=pathlib.Path,help='Optional dedicated qualification build, only selector changed to bool sparse=scalable; not a release binary')
p.add_argument('--annual-reference',type=pathlib.Path,help='Optional E4B3 annual evidence directory containing the three original exports')
a=p.parse_args();root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')}
bench=root/'tests/IVANCALC.Eaw.R7H6.Performance.Sparse'
def run(args,dest,extra=None):
    with dest.open('w') as f:subprocess.run([str(x) for x in args],cwd=root,env=env if extra is None else dict(env,**extra),stdout=f,stderr=subprocess.STDOUT,check=True,timeout=1800)
with tempfile.TemporaryDirectory() as tmp:
    bins={}
    for mode,dll in [('dense',a.baseline_dll),('sparse',a.candidate_dll)]:
        b=pathlib.Path(tmp)/mode;shutil.copytree(bench,b,ignore=shutil.ignore_patterns('bin','obj'))
        cmd=[a.dotnet,'build',b/'SparseBench.csproj','-c','Release','-p:AssemblyDir='+str(dll.resolve().parent),'-o',b/'out']
        if mode=='dense':cmd.append('-p:DefineConstants=E4B3_REFERENCE')
        run(cmd,out/(mode+'_build.log'));bins[mode]=b/'out/SparseBench.dll'
    def sample(name,z,h,reps,graph,mode,*flags):
        dest=out/(name+'.json');run([a.dotnet,bins['dense' if mode=='dense' else 'sparse'],z,h,reps,graph,mode,*flags],dest);return json.loads(dest.read_text())
    def parity(b,c):
        assert b['Status']==c['Status']=='PASS'
        for k in ('ResultSha256','Residual','HeatingKwh','CoolingKwh','Zones','Nodes','Hours','Edges'):assert b[k]==c[k],k
    results={'matched':[],'scale':[],'holds':[]}
    for name,z,h,reps,graph,flags in [('chain_4_static',4,168,5,'chain',[]),('chain_12_changing',12,168,3,'chain',['changing']),('grid_24_static',24,168,3,'grid',[]),('grid_48_changing',48,48,3,'grid',['changing']),('pairs_64_static',64,48,3,'pairs',[]),('grid_64_static',64,48,3,'grid',[]),('chain_128_static',128,24,3,'chain',[]),('grid_24_hot',24,168,3,'grid',['changing','hot'])]:
        b=sample(name+'_dense',z,h,reps,graph,'dense',*flags);c=sample(name+'_sparse',z,h,reps,graph,'sparse',*flags);parity(b,c);results['matched'].append({'case':name,'baseline':b,'candidate':c})
    for name,z,h,graph in [('grid_128_auto',128,168,'grid'),('grid_200_auto',200,24,'grid'),('chain_256_auto',256,24,'chain'),('pairs_256_auto',256,24,'pairs')]:
        c=sample(name,z,h,3,graph,'auto');assert c['Status']=='PASS' and c['Residual']<=1e-3;results['scale'].append(c)
    for name,z,h,graph,mode in [('legacy_hold',24,24,'grid','legacy'),('resource_hold',300,1,'grid','auto')]:
        c=sample(name,z,h,1,graph,mode);assert c['Status']=='HOLD';results['holds'].append(c)
    run([a.dotnet,bins['sparse'],'probe'],out/'probe.json');results['probe']=json.loads((out/'probe.json').read_text());assert results['probe']['Status']=='PASS'
run([a.dotnet,a.candidate_dll.resolve()],out/'regression.log');assert '457/457 PASS' in (out/'regression.log').read_text()
if a.annual_reference:
    results['annual']=[]
    for case,dll,mode in [('heating',a.candidate_dll,'default'),('e2b-envelope',a.forced_candidate_dll,'forced'),('e2b-buffer-coil',a.forced_candidate_dll,'forced')]:
        if dll is None:continue
        dest=out/('annual_'+mode);dest.mkdir(exist_ok=True)
        run([a.dotnet,dll.resolve()],dest/(case+'.log'),{'R7H6_E1_CASE':case,'R7H6_E1_OUTPUT':str(dest)})
        q=json.loads((dest/(case+'.json')).read_text());assert q['Status']=='PASS' and q['AcceptedHours']==9504
        with zipfile.ZipFile(dest/(case+'.physical.zip')) as z,zipfile.ZipFile(a.annual_reference/(case+'.physical.zip')) as ref:
            assert sorted(z.namelist())==sorted(ref.namelist());hashes={n:hashlib.sha256(z.read(n)).hexdigest() for n in z.namelist()};assert all(hashlib.sha256(ref.read(n)).hexdigest()==v for n,v in hashes.items())
        results['annual'].append({'case':case,'mode':mode,'datasets':len(hashes),'entry_sha256':hashes})
(out/'comparison.json').write_text(json.dumps(results,indent=2)+'\n');print('E4C targeted qualification PASS')
