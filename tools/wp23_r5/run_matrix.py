#!/usr/bin/env python3
"""WP-23 R5 headless qualification. Does not claim Rhino 8 or national FULL_AC admission.
Usage: python tools/wp23_r5/run_matrix.py --dotnet dotnet --output ./wp23_r5_evidence
Add --offline-config FILE for a local NuGet package source policy.
"""
import argparse, hashlib, json, os, re, subprocess, sys, time
from pathlib import Path

BASE_SHA_TRACE = '583c4299b4c73319eb6d7e7527c4254666266df0091caabd54da0d7ed45e14ca'
BASE_SHA_RECEIPT = '0e20c65a4b2166ff16234e3de95c0d41b7a8402da5904402b441be471c4933d0'
# Scope: 5 previously blocked compile fixtures + 1 module-identity test + 23 independent systems tests.
TESTS = [
('repair','IVANCALC.Eaw.Repair9_3.FiniteExchanger.Tests','9887/9887 PASS'),
('repair','IVANCALC.Eaw.Repair9_4.TankInTank.Tests','9046/9046'),
('repair','IVANCALC.Eaw.Repair9_5.DhwDrawPriority.Tests','3620/3620'),
('repair','IVANCALC.Eaw.EN15316Part2.Stage4B3.EmissionAuxiliary.Tests','70/70'),
('repair','IVANCALC.Eaw.EN15316Part5Stage6C7.Tests','37/37'),
('isolation','IVANCALC.Eaw.WP23R5.AssemblyIsolation.Tests','20/20'),
('freeze','IVANCALC.Eaw.WP23R4E.ApiFreeze.Tests','114/114'),
('compat','IVANCALC.Eaw.WP23R4D.Compatibility.Tests','170/170'),
('compat','IVANCALC.Eaw.WP23R4C.PhysicalFacades.Tests','41/41'),
('compat','IVANCALC.Eaw.WP23R4B.PublicFacades.Tests','64/64'),
('compat','IVANCALC.Eaw.WP23R4.SymbolCompatibility.Tests','117/117'),
('energy','IVANCALC.Eaw.WP23R3.TransactionalOwnership.Tests','37/37'),
('energy','IVANCALC.Eaw.WP21R2.TransactionalClosure.Tests','20/20'),
('energy','IVANCALC.Eaw.WP05R7.SourceExactLedger.Tests','11 checks'),
('interzone','IVANCALC.Eaw.WP05R6.Iso7730J2.Tests','PASS'),
('interzone','IVANCALC.Eaw.WP05R6.NativeControls.Tests','PASS'),
('hydronics','IVANCALC.Eaw.WP21R2.StageC.NativeHydronic.Tests','8760+744 PASS'),
('storage','IVANCALC.Eaw.EN15316Part5Stage6C8.Atomic.Tests','17/17'),
('storage','IVANCALC.Eaw.EN15316Part5Stage6C9.SharedPlant.Tests','31/31'),
('emission','IVANCALC.Eaw.EN15316Part1.AnnexC4Physical.Tests','2796/2796'),
('ventilation','IVANCALC.Eaw.StageJ4.UnifiedVentilation.Tests','33/33'),
('ventilation','IVANCALC.Eaw.StageJ5.GeneratorCoupling.Tests','17/17'),
('ventilation','IVANCALC.Eaw.StageJ6.Conditioning.Tests','20/20'),
('ventilation','IVANCALC.Eaw.StageJ6.Latent.Tests','19/19'),
('national','IVANCALC.Eaw.WP21R2.StageD.NationalPosting.Tests','8760+744 PASS'),
('national','IVANCALC.Eaw.WP21R2.StageE.ActualNational.Tests','FULL_AC_HOLD'),
('national','IVANCALC.Eaw.H5050.Validation.Tests','PASS'),
('annual','IVANCALC.Eaw.WP05R7.StageCFullYear.Tests','PASS'),
('annual','IVANCALC.Eaw.WP22R3.CouplingMatrix.Tests','physical SHA256='+BASE_SHA_RECEIPT),
]

def run(cmd, cwd, env, timeout, logfile):
    with logfile.open('w') as f:
        try:
            p=subprocess.run(cmd,cwd=cwd,env=env,text=True,stdout=f,stderr=subprocess.STDOUT,timeout=timeout)
            return p.returncode
        except subprocess.TimeoutExpired:
            f.write('\nWP23-R5 TIMEOUT\n')
            return 124

def digest(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for block in iter(lambda:f.read(1024*1024),b''):h.update(block)
    return h.hexdigest()

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root',default=str(Path(__file__).resolve().parents[2]))
    parser.add_argument('--output',default='wp23_r5_evidence')
    parser.add_argument('--dotnet',default='dotnet')
    parser.add_argument('--offline-config',type=str)
    parser.add_argument('--timeout',type=int,default=240)
    parser.add_argument('--only',nargs='*',help='Test project names to select')
    parser.add_argument('--skip-annual',action='store_true')
    parser.add_argument('--no-restore',action='store_true')
    opts=parser.parse_args()
    root=Path(opts.root).resolve(); out=Path(opts.output).resolve();out.mkdir(parents=True,exist_ok=True)
    env=os.environ.copy();env.setdefault('DOTNET_CLI_TELEMETRY_OPTOUT','1');env.setdefault('DOTNET_SKIP_FIRST_TIME_EXPERIENCE','1')
    rows=[]
    for family,name,expected in TESTS:
        if opts.only and name not in opts.only:continue
        if opts.skip_annual and family=='annual':continue
        project=root/'tests'/name/(name+'.csproj')
        if not project.is_file():raise SystemExit('Missing test project: '+str(project))
        if not opts.no_restore:
            cmd=[opts.dotnet,'restore',str(project),'-p:UseGrasshopperStubs=true','-p:MonolithicGhaBuild=false','--nologo','-v:q']
            if opts.offline_config:cmd+=['--configfile',str(Path(opts.offline_config).resolve())]
            restored=run(cmd,root,env,opts.timeout,out/(name+'.restore.log'))
            if restored:
                rows.append(dict(family=family,project=name,status='FAIL_RESTORE',exit=restored));continue
        pertest=env.copy()
        if family=='annual' and 'CouplingMatrix' in name:
            pertest['WP23_R31_FROZEN_ALL_DEVICES']='1'
            pertest['WP22_R3_TRACE_PATH']=str(out/'annual_trace.tsv')
        cmd=[opts.dotnet,'run','--project',str(project),'-c','Release','-p:UseGrasshopperStubs=true','-p:MonolithicGhaBuild=false','--no-launch-profile','--no-restore']
        code=run(cmd,root,pertest,opts.timeout,out/(name+'.log'))
        message=(out/(name+'.log')).read_text(errors='replace')
        ok=code==0 and expected in message
        status=('PASS_WITH_NATIONAL_FULL_AC_HOLD' if family=='national' and 'ActualNational' in name else 'PASS') if ok else 'FAIL'
        rows.append(dict(family=family,project=name,status=status,exit=code,marker=expected))
        print(name, status,flush=True)
    if any('CouplingMatrix' in x['project'] for x in rows):
        trace=out/'annual_trace.tsv'
        h=digest(trace) if trace.exists() else None
        valid=h==BASE_SHA_TRACE
        rows.append(dict(family='annual',project='TRACE_SHA256',status='PASS' if valid else 'FAIL',sha256=h,expected=BASE_SHA_TRACE))
        print('Annual trace SHA256',h,'PASS' if valid else 'FAIL')
    result=dict(schema='WP23_R5_QUALIFICATION_V1',source_only=True,production_baseline_unchanged=True,
                rhino_native='NOT_TESTED',full_national_ac='HOLD',sourcechain='HOLD_MISSING_FROZEN_ORIENTED_INTERZONE_LAYERS',tests=rows,
                pass_count=sum(x['status'].startswith('PASS') for x in rows),failed_count=sum(x['status']=='FAIL' or x['status']=='FAIL_RESTORE' for x in rows))
    (out/'qualification.json').write_text(json.dumps(result,indent=2)+'\n')
    return 1 if result['failed_count'] else 0
if __name__=='__main__':sys.exit(main())
