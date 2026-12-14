#!/usr/bin/env python3
"""Seasonal integrated 48-zone qualification. All modes run sequentially.
Annual means 744 replay hours plus 8,760 reporting hours. Short windows compress
winter, warm/dry and warm/humid regimes; do not extrapolate physical energy.
Requires .NET 8 SDK, no external weather data. No solver/source edits.
"""
import argparse,json,os,pathlib,subprocess,hashlib
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--output',required=True,type=pathlib.Path);p.add_argument('--hours',type=int,choices=[24,168,744,8760],default=8760);p.add_argument('--mode',choices=['ram','disk','both'],default='both');p.add_argument('--processors',type=int,default=4);p.add_argument('--scenario',choices=['original','abrupt','bypass','dry-shoulder'],default='dry-shoulder');p.add_argument('--reference-calibration',type=pathlib.Path);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
if a.scenario=='dry-shoulder' and a.hours==24:p.error('Use at least 168 hours for the 24-hour drying shoulder; the 24-hour pilot uses --scenario original')
if a.reference_calibration is None:a.reference_calibration=root/'reports/R7H6E4E3B_prior_resource_calibration.json'
if any(out.iterdir()):raise SystemExit('Output must be empty')
spool=out/'spool';spool.mkdir();bin=out/'bin';proj=root/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj';dll=bin/'IVANCALC.Eaw.R7H3.Topology.Tests.dll'
env={k:v for k,v in os.environ.items() if not k.startswith(('R7H6_','IVANCALC_E4D3_'))};env['DOTNET_PROCESSOR_COUNT']=str(a.processors)
def run(args,log,e=env):
 with log.open('w') as f:subprocess.run(args,cwd=root,env=e,stdout=f,stderr=subprocess.STDOUT,check=True)
run([a.dotnet,'build',str(proj),'-c','Release','-m:1','-p:UseGrasshopperStubs=true','-o',str(bin)],out/'build.log')
(out/'assembly_sha256.json').write_text(json.dumps({x.name:hashlib.sha256(x.read_bytes()).hexdigest() for x in sorted(bin.glob('*.dll'))},indent=2)+'\n')
results={};prefix=('shoulder_' if a.scenario=='dry-shoulder' else '')+('annual' if a.hours==8760 else 'week' if a.hours==168 else str(a.hours))
for mode in (['ram','disk'] if a.mode=='both' else [a.mode]):
 path=out/f'{prefix}_{mode}.json';e=env|{'R7H6_E4E3B_SEASONAL':'1','R7H6_E4E3_ZONES':'48','R7H6_E4E1_HOURS':str(a.hours),'R7H6_E4E1_OUTPUT':str(path),'R7H6_E4E1_PROFILE':'1'}
 if a.scenario!='original':e['R7H6_E4E3B_RETURN_TO_WINTER']='1'
 if a.scenario=='dry-shoulder':e['R7H6_E4E3B_DRY_SHOULDER']='1'
 if a.scenario=='bypass':e['R7H6_E4E3B_AUTUMN_BYPASS']='1'
 if mode=='disk':e|={'R7H6_E4E2B_DISK':str(spool),'R7H6_E4E2C_BINARY':'1'}
 run([a.dotnet,str(dll)],out/f'{prefix}_{mode}.log',e);d=json.loads(path.read_text());assert d['Status']=='PASS' and d['Zones']==48 and d['Seasonal'] and d['Hours']==a.hours+(744 if a.hours==8760 else 0);assert not any(spool.iterdir()),'Scratch not cleaned';results[mode]=d
if len(results)==2:
 assert all(results['ram'][k]==results['disk'][k] for k in results['ram'] if k.endswith('Sha256'))
 if a.reference_calibration:
  report=out/'seasonal_calibration.json';run(['python3',str(root/'scripts/CALIBRATE_WP23_R7H6_E4E3B.py'),'--prior',str(a.reference_calibration.resolve()),'--evidence',str(out),'--output',str(report)],out/'calibration.log');run([a.dotnet,str(dll)],out/'calibration_probe.log',env|{'R7H6_E4E3_RESOURCE_CALIBRATION':str(report)})
print('Requested seasonal qualification completed')
