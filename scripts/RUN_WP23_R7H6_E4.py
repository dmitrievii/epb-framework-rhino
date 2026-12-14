#!/usr/bin/env python3
"""Matched E3B/E4 performance campaign using explicitly supplied Release binaries.
Build the topology test projects in each source checkout before invocation.
Uses separate process per fixture; do not run other benchmarks concurrently.
"""
import argparse, json, os, pathlib, shutil, subprocess, sys, tempfile, time
root=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--baseline-dll',required=True,type=pathlib.Path);p.add_argument('--candidate-dll',required=True,type=pathlib.Path);p.add_argument('--output',required=True,type=pathlib.Path);p.add_argument('--dotnet',default='dotnet');p.add_argument('--case',action='append',choices=('heating','e2-steam','e2b-envelope','e2b-buffer-coil','pump','shared'));p.add_argument('--timeout',type=int,default=1800);a=p.parse_args()
output=a.output.resolve();output.mkdir(parents=True,exist_ok=False);cases=a.case or ['heating','e2-steam'];assert len(set(cases))==len(cases)
for mode,dll in [('base',a.baseline_dll.resolve()),('candidate',a.candidate_dll.resolve())]:
    assert dll.is_file() and dll.name=='IVANCALC.Eaw.R7H3.Topology.Tests.dll'
    dest=output/mode;dest.mkdir()
    for case in cases:
        env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')};env.update(R7H6_E1_CASE=case,R7H6_E1_OUTPUT=str(dest))
        started=time.perf_counter()
        with (dest/(case+'.log')).open('x') as f:r=subprocess.run([a.dotnet,str(dll)],cwd=root,env=env,stdout=f,stderr=subprocess.STDOUT,timeout=a.timeout)
        (dest/(case+'.exit')).write_text(str(r.returncode)+'\n');(dest/(case+'.process_seconds')).write_text(str(time.perf_counter()-started)+'\n');r.check_returncode()
        assert json.loads((dest/(case+'.json')).read_text())['Status']=='PASS'
    with tempfile.TemporaryDirectory(prefix='r7h6-matrix-') as tmp:
        bench=pathlib.Path(tmp)/'bench';shutil.copytree(root/'tests/IVANCALC.Eaw.R7H6.Performance.Matrix',bench,ignore=shutil.ignore_patterns('bin','obj'))
        with (dest/'matrix_build.log').open('x') as log:subprocess.run([a.dotnet,'build',str(bench/'MatrixBench.csproj'),'-c','Release','-p:AssemblyDir='+str(dll.parent),'-o',str(bench/'out')],stdout=log,stderr=subprocess.STDOUT,check=True,timeout=a.timeout)
        with (dest/'matrix_bench.jsonl').open('x') as log,(dest/'matrix_bench.err').open('x') as err:
            for z in (2,4,8,16,24,32):subprocess.run([a.dotnet,str(bench/'out/MatrixBench.dll'),str(z),'168','3'],stdout=log,stderr=err,check=True,timeout=a.timeout)
cmd=[sys.executable,str(root/'scripts/AUDIT_R7H6_E4_PERFORMANCE.py'),'--baseline',str(output/'base'),'--candidate',str(output/'candidate'),'--output',str(output/'comparison.json')]
for c in cases:cmd.extend(['--case',c])
subprocess.run(cmd,check=True)
