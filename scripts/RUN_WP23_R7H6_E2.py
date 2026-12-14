#!/usr/bin/env python3
"""Run each E2 native GH-stub annual fixture in an isolated process. No Rhino required."""
import argparse, json, os, pathlib, subprocess, sys
CASES=('e2-shortage','e2-bivalent','e2-mixed','e2-shared-ahu','e2-wet-reheat','e2-steam','e2-evaporative','e2-dhw-shortage')
root=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--case',action='append',choices=CASES);p.add_argument('--configuration',choices=('Debug','Release'),default='Debug');p.add_argument('--no-build',action='store_true');p.add_argument('--timeout',type=int,default=1800);args=p.parse_args()
output=args.output.resolve();output.mkdir(parents=True,exist_ok=True);cases=args.case or CASES
if len(set(cases))!=len(cases):p.error('Duplicate case')
for c in cases:
    for suffix in ('.json','.log','.physical.zip','.exit'):
        if (output/(c+suffix)).exists():p.error('Evidence already exists: '+str(output/(c+suffix)))
project=root/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj'
if not args.no_build:
    with (output/'build.log').open('x') as log:
        result=subprocess.run([args.dotnet,'build',str(project),'-c',args.configuration,'-p:UseGrasshopperStubs=true','-m:2'],cwd=root,stdout=log,stderr=subprocess.STDOUT)
    if result.returncode:sys.exit(result.returncode)
# Resolve explicitly; avoid silently picking an older build or wrong architecture.
platform='windows' if os.name=='nt' else 'linux'
matching=list((project.parent/'bin'/platform/'amd64'/args.configuration/'net8.0').glob('IVANCALC.Eaw.R7H3.Topology.Tests.dll'))
if len(matching)!=1:p.error('Test executable not found at the expected platform/configuration path')
exe=matching[0];failed=False
for c in cases:
    print(f'E2 {c}: START',flush=True);env=dict(os.environ,R7H6_E1_CASE=c,R7H6_E1_OUTPUT=str(output))
    with (output/(c+'.log')).open('x') as log:
        try:code=subprocess.run([args.dotnet,str(exe)],cwd=root,env=env,stdout=log,stderr=subprocess.STDOUT,timeout=args.timeout).returncode
        except subprocess.TimeoutExpired:code=124
    (output/(c+'.exit')).write_text(str(code)+'\n')
    status='MISSING_RESULT';record=output/(c+'.json')
    if record.exists():status=json.loads(record.read_text()).get('Status','MISSING_STATUS')
    failed |= code!=0 or status!='PASS';print(f'E2 {c}: {status}, exit={code}',flush=True)
archives=[str(output/(c+'.physical.zip')) for c in cases if (output/(c+'.physical.zip')).exists()]
if archives:
    with (output/'archive_audit.jsonl').open('x') as log:
        rc=subprocess.run([sys.executable,str(root/'scripts/AUDIT_R7H6_E2_SERVICE.py'),*archives],stdout=log).returncode
    failed |= rc!=0
raise SystemExit(int(failed))
