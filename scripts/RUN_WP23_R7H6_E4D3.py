#!/usr/bin/env python3
"""Targeted E4D3 fixed-runtime qualification. Existing E4D2 annual evidence is compared separately.
Run with a .NET 8 SDK; optional --reference-bin points to frozen E4D1 assemblies.
"""
import argparse, json, os, pathlib, subprocess
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',required=True,type=pathlib.Path);p.add_argument('--reference-bin',type=pathlib.Path);p.add_argument('--annual',action='store_true');a=p.parse_args()
r=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
base={k:v for k,v in os.environ.items() if not(k.startswith('IVANCALC_E4D3_') or k.startswith('R7H6_E4D3_') or k.startswith('R7H6_E4D2_') or k.startswith('R7H6_E1_'))};base['DOTNET_PROCESSOR_COUNT']='4'
def run(args,log,**env):
    with open(out/log,'w',encoding='utf-8') as f:subprocess.run([a.dotnet,*map(str,args)],cwd=r,env={**base,**{k:str(v) for k,v in env.items()}},stdout=f,stderr=subprocess.STDOUT,check=True)
test=r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';bench=r/'tests/IVANCALC.Eaw.R7H6.Performance.E4D2/E4D2Bench.csproj';binary=out/'bin';benchbin=out/'bench'
run(['build',test,'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',binary],'build.log')
run(['build',bench,'-c','Release','-m:1',f'-p:AssemblyDir={binary}','-o',benchbin],'bench_build.log')
tdll=binary/'IVANCALC.Eaw.R7H3.Topology.Tests.dll';bdll=benchbin/'E4D2Bench.dll'
physical=out/'physical';physical.mkdir(exist_ok=True);matrix=out/'matrix';matrix.mkdir(exist_ok=True)
for n in [8,16,32]:
    for w in [1,4,2,'auto']:
        stem=f'n{n}_w{w}';run([tdll],f'physical/{stem}.log',IVANCALC_E4D3_WORKERS=w,R7H6_E4D3_TIMING=1,R7H6_E4D3_TERMINALS=n,R7H6_E4D2_EXTENDED=1,R7H6_E4D2_OUTPUT=physical/stem)
    for kind in ['emitter','cooling']:
        data=[json.loads((physical/f'n{n}_w{w}.{kind}.json').read_text()) for w in [1,2,4,'auto']];assert len({d['ResultSha256'] for d in data})==1
for z,h,g,flags in [(24,48,'grid',['changing','hot']),(48,48,'grid',['changing']),(64,48,'pairs',['changing']),(128,48,'chain',['changing']),(256,24,'chain',['changing'])]:
    for w in [1,4,2,'auto']:
        run([bdll,z,h,5,g,'stable-Auto',*flags],f'matrix/{g}_{z}_w{w}.json',R7H6_E4D3_TIMING=1,IVANCALC_E4D3_BLOCKS=0,IVANCALC_E4D3_WORKERS=w)
    data=[json.loads((matrix/f'{g}_{z}_w{w}.json').read_text()) for w in [1,2,4,'auto']];assert all(d['Status']=='PASS' and d['Residual']<=.001 for d in data) and len({d['ResultSha256'] for d in data})==1
for w in [1,2,4,'auto']:
    run([bdll,64,168,5,'blocks','stable-Auto','changing'],f'matrix/blocks_64_w{w}.json',R7H6_E4D3_TIMING=1,IVANCALC_E4D3_OPERATOR='matrix_block_parallel_batch',IVANCALC_E4D3_WORKERS=w)
if a.reference_bin:
    ref=out/'refbench';run(['build',bench,'-c','Release','-m:1',f'-p:AssemblyDir={a.reference_bin.resolve()}','-o',ref],'reference_build.log')
    run([ref/'E4D2Bench.dll',64,168,5,'blocks','stable-Auto','changing'],'matrix/blocks_64_e4d1.json',R7H6_E4D3_TIMING=1)
for w in [1,2,4,'auto']:
    run([tdll],f'physical/profile_w{w}.log',IVANCALC_E4D3_PROFILE=1,IVANCALC_E4D3_WORKERS=w,R7H6_E4D2_EXTENDED=1,R7H6_E4D2_OUTPUT=physical/f'profile_w{w}')
run([bdll,64,48,3,'blocks','stable-Auto','changing'],'matrix/blocks_64_profile.json',IVANCALC_E4D3_PROFILE=1,IVANCALC_E4D3_WORKERS=4,IVANCALC_E4D3_OPERATOR='matrix_block_parallel_batch')
run([bdll,256,24,3,'chain','stable-Auto','changing'],'matrix/chain_256_profile.json',IVANCALC_E4D3_PROFILE=1,IVANCALC_E4D3_WORKERS=4,IVANCALC_E4D3_BLOCKS=0)
if a.annual:
    annual=out/'annual';annual.mkdir(exist_ok=True)
    for case in ['e2-steam','e2b-changeover']:run([tdll],f'annual/{case}.log',R7H6_E1_CASE=case,R7H6_E1_OUTPUT=annual)
print('E4D3 targeted execution complete; compare reports/fingerprints against exact references.')
