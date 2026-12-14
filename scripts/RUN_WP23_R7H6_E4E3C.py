#!/usr/bin/env python3
"""E4E3C targeted qualification. Use --annual to additionally repeat the 48-zone year.
The freezing humidifier negative fixture and the isolated frost case are distinct.
No weather smoothing or relaxation of numerical acceptance is used.
"""
import argparse, hashlib, json, os, pathlib, subprocess
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--annual',action='store_true');p.add_argument('--native-regression',action='store_true');p.add_argument('--processors',type=int,default=4);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
if any(out.iterdir()):raise SystemExit('Output must be empty')
spool=out/'spool';spool.mkdir();bin=out/'bin';project=root/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll=bin/'IVANCALC.Eaw.R7H3.Topology.Tests.dll'
env={k:v for k,v in os.environ.items() if not k.startswith(('R7H6_','IVANCALC_E4D3_'))};env['DOTNET_PROCESSOR_COUNT']=str(a.processors)
def execute(argv,name,e=env,negative=None):
    log=out/(name+'.log')
    with log.open('w') as f:r=subprocess.run(argv,cwd=root,env=e,stdout=f,stderr=subprocess.STDOUT)
    if negative:
        text=log.read_text(errors='replace');assert r.returncode!=0 and negative in text,(name,r.returncode)
    else:r.check_returncode()
    return log
execute([a.dotnet,'build',str(project),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],'build')
(out/'assembly_sha256.json').write_text(json.dumps({f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in sorted(bin.glob('*.dll'))},indent=2)+'\n')
execute([a.dotnet,str(dll)],'direct',env|{'R7H6_E4E3C_PROBE':'1'});assert 'E4E3C DIRECT PHYSICS 8/8 PASS' in (out/'direct.log').read_text()
def integrated(name,mode='ram',hours=168,extra=None,negative=None):
    path=out/(name+'.json');e=env|{'R7H6_E4E3B_SEASONAL':'1','R7H6_E4E3B_RETURN_TO_WINTER':'1','R7H6_E4E3_ZONES':'48','R7H6_E4E1_HOURS':str(hours),'R7H6_E4E3C_DRAIN':'1','R7H6_E4E1_OUTPUT':str(path)}
    if mode=='disk':e|={'R7H6_E4E2B_DISK':str(spool),'R7H6_E4E2C_BINARY':'1'}
    if extra:e|=extra
    log=execute([a.dotnet,str(dll)],name,e,negative)
    assert not any(spool.iterdir()),'Unexpected retained scratch archive'
    if negative:assert not path.exists();return log
    d=json.loads(path.read_text());assert d['Status']=='PASS' and d['Zones']==48 and d['Hours']==hours+(744 if hours==8760 else 0)
    return d
def compare(x,y):assert all(x[k]==y[k] for k in x if k.endswith('Sha256'))
ram=integrated('abrupt_ram',extra={'R7H6_E4E3C_AUDIT':'1'});disk=integrated('abrupt_disk','disk');compare(ram,disk);assert ram['RecoveryCondensate']>0 and ram['TransitionAudit']['DrainEvents']>0
log=integrated('no_drain',extra={'R7H6_E4E3C_DRAIN':'0'},negative='Exhaust recovery requires explicit condensation/frost model');assert 'accepted prefix=126' in log.read_text()
shoulder=integrated('dry_shoulder',extra={'R7H6_E4E3B_DRY_SHOULDER':'1'});assert shoulder['RecoveryCondensate']==0
frost=integrated('threshold_bypass',extra={'R7H6_E4E3C_FROST_BYPASS':'1'});assert frost['AutomaticFrostBypassHours']==84
cold={'R7H6_E4E3C_FROST_BYPASS':'1','R7H6_E4E3C_FROST_SUBZERO':'1'}
integrated('freezing_humidifier_negative',extra=cold,negative='Exact liquid-water treatment requires nonfreezing inlet')
frost=integrated('freezing_bypass_isolated',extra=cold|{'R7H6_E4E3C_ISOLATE_FROST':'1'});assert frost['AutomaticFrostBypassHours']==84 and frost['Water']==0
if a.annual:
    ram=integrated('annual_ram',hours=8760);disk=integrated('annual_disk','disk',8760);compare(ram,disk);assert ram['RecoveryCondensate']>0 and ram['ReplayHoursVerified']==disk['ReplayHoursVerified']==744
if a.native_regression:
    target=out/'native_changeover';target.mkdir();execute([a.dotnet,str(dll)],'native_changeover',env|{'R7H6_E1_CASE':'e2b-changeover','R7H6_E1_OUTPUT':str(target)});assert json.loads((target/'e2b-changeover.json').read_text())['Status']=='PASS'
print('E4E3C requested qualification completed')
