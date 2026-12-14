#!/usr/bin/env python3
"""Replay the CLEAN A audit against the frozen baseline. Requires Python and .NET 8 SDK."""
import argparse, datetime, json, os, pathlib, subprocess, sys
ROOT=pathlib.Path(__file__).resolve().parents[2]; TOOLS=ROOT/'tools/clean_a'; D=os.environ.get('DOTNET','dotnet')
p=argparse.ArgumentParser();p.add_argument('--output',type=pathlib.Path);p.add_argument('--base-zip',type=pathlib.Path,help='Optional ZIP with original entries for compressed-duplicate estimate');a=p.parse_args();out=(a.output or ROOT/'runs/audit'/datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S_%fZ')).resolve();out.mkdir(parents=True,exist_ok=False);raw=out/'raw';raw.mkdir();result=out/'inventory'
def run(*args,stdout=None):
 print('RUN',*map(str,args),flush=True);subprocess.run(list(map(str,args)),cwd=ROOT,check=True,stdout=stdout)
run(sys.executable,TOOLS/'verify_freeze.py');gh=ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'
run(D,'build',gh,'-c','Release','-p:Platform=amd64','-p:UseGrasshopperStubs=true','-p:UseSharedCompilation=false','-m:2')
for project in ('ContractScanner','ManagedMetadata'):
 run(D,'build',TOOLS/project/(project+'.csproj'),'-c','Release','-o',out/'build'/project,'-p:UseSharedCompilation=false')
for mode,flags in [('managed',['-p:Platform=amd64','-p:UseGrasshopperStubs=true']),('native',['-p:Platform=AnyCPU','-p:UseGrasshopperStubs=false','-p:MonolithicGhaBuild=true'])]:
 with (raw/('msbuild-'+mode+'.json')).open('wb') as f:run(D,'msbuild',gh,'-nologo','-p:Configuration=Release',*flags,'-getProperty:DefineConstants,TargetFramework,AssemblyName','-getItem:ProjectReference,EmbeddedResource,Compile',stdout=f)
 defines=json.loads((raw/('msbuild-'+mode+'.json')).read_text())['Properties']['DefineConstants'].split(';');defines+=['WINDOWS'] if mode=='native' else []
 run(D,out/'build/ContractScanner/ContractScanner.dll',ROOT,raw/('contracts-'+mode+'.json'),*defines)
run(D,out/'build/ManagedMetadata/ManagedMetadata.dll',ROOT/'src/IVANCALC.Eaw.Grasshopper/bin/amd64/Release/net8.0',raw/'managed-il.json')
args=['--manifest',ROOT/'audit/clean_a/BASE_MANIFEST.json']
if a.base_zip:args+=['--base-zip',a.base_zip.resolve()]
run(sys.executable,TOOLS/'build_inventory.py',ROOT,raw,result,*args);print('CLEAN A replay:',result)
