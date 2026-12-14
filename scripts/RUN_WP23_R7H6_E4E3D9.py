#!/usr/bin/env python3
"""D9 frozen-source headless campaign. No native Rhino or Building Creator execution.
Default sequential execution to avoid overlapping timing measurements. Multiple
invocations with disjoint output directories are allowed for qualification only.
"""
import argparse, os, pathlib, subprocess, sys, json
CASES=('heating','cooling','pump','buffer','dhw','shared','curve','ahu','lighting-comfort','e2-shortage','e2-bivalent','e2-mixed','e2-shared-ahu','e2-wet-reheat','e2-steam','e2-evaporative','e2-dhw-shortage','e2b-changeover','e2b-rh','e2b-buffer-coil','e2b-dhw-coil','e2b-envelope')
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--test-dll',type=pathlib.Path,required=True);p.add_argument('--out',type=pathlib.Path,required=True);p.add_argument('--mode',choices=('all','native','annual-ram','annual-disk','direct'),default='all');p.add_argument('--processors',type=int,default=4);p.add_argument('--timeout',type=int,default=1800);p.add_argument('--case',choices=CASES,action='append');a=p.parse_args();a.out=a.out.resolve();a.test_dll=a.test_dll.resolve();assert a.test_dll.is_file();assert a.processors>=1
if os.name=="posix":
 import resource
 resource.setrlimit(resource.RLIMIT_CORE,(0,0))
base={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')};base['DOTNET_PROCESSOR_COUNT']=str(a.processors)
def run(name,folder,settings,result=None):
 folder.mkdir(parents=True,exist_ok=True);log=folder/(name+'.log');exit=folder/(name+'.exit')
 if log.exists() or exit.exists() or result is not None and result.exists():raise FileExistsError(f'existing evidence: {name}')
 print(name,'START',flush=True)
 with log.open('x') as f:
  try:rc=subprocess.run([a.dotnet,str(a.test_dll)],env=base|settings,stdout=f,stderr=subprocess.STDOUT,timeout=a.timeout).returncode
  except subprocess.TimeoutExpired:rc=124
 exit.write_text(str(rc)+'\n');status='PASS' if rc==0 and (result is None or (result.is_file() and json.loads(result.read_text()).get('Status')=='PASS')) else 'HOLD'
 print(name,status,rc,flush=True);return status=='PASS'
ok=[]
if a.mode in ('all','direct'):
 ok.append(run('direct',a.out/'integrated',dict.fromkeys(('R7H6_E4E3C_PROBE','R7H6_E4E3D2_PROBE','R7H6_E4E3D3_PROBE','R7H6_E4E3D5_PROBE','R7H6_E4E3D7_PROBE','R7H6_E4E3D8_PROBE'),'1')))
if a.mode in ('all','native'):
 for c in a.case or CASES:
  folder=a.out/'native';ok.append(run(c,folder,{'R7H6_E1_CASE':c,'R7H6_E1_OUTPUT':str(folder)},folder/(c+'.json')))
for mode in ('ram','disk'):
 if a.mode not in ('all','annual-'+mode):continue
 folder=a.out/'integrated';name='original_annual_'+mode;result=folder/(name+'.json');settings=dict.fromkeys(('R7H6_E4E3B_SEASONAL','R7H6_E4E3B_RETURN_TO_WINTER','R7H6_E4E3C_DRAIN','R7H6_E4E3D3_FROST','R7H6_E4E3C_FROST_SUBZERO','R7H6_E4E3D_PREHEAT','R7H6_E4E3D2_PREDICTIVE','R7H6_E4E3D4_MULTI_FREEZE','R7H6_E4E3D5_MIXED','R7H6_E4E3D6_PROLONGED','R7H6_E4E3D8_BULK'),'1');settings.update(R7H6_E4E3_ZONES='48',R7H6_E4E1_HOURS='8760',R7H6_E4E3D6_INTERVAL='0.5',R7H6_E4E3D6_SURFACE_ZONES='4',R7H6_E4E3D7_MOISTURE_HOURS='24',R7H6_E4E1_OUTPUT=str(result))
 if mode=='disk':
  spool=folder/'spool';spool.mkdir(parents=True,exist_ok=True);settings.update(R7H6_E4E2B_DISK=str(spool),R7H6_E4E2C_BINARY='1')
 ok.append(run(name,folder,settings,result))
raise SystemExit(0 if all(ok) else 1)
