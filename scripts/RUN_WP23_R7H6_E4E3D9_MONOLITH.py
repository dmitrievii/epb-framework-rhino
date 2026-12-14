#!/usr/bin/env python3
"""Rebuild the D9 headless monolith and verify its calculation core, not native Rhino.
Run from an extracted release tree. No production source is edited.
"""
import argparse,os,pathlib,subprocess,tempfile,shutil,sys,xml.sax.saxutils as xml
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--out',type=pathlib.Path,required=True);p.add_argument('--processors',type=int,default=4);p.add_argument('--offline',action='store_true');a=p.parse_args();root=pathlib.Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True,exist_ok=True)
env={k:v for k,v in os.environ.items() if not k.startswith('R7H6_')};env.update(DOTNET_PROCESSOR_COUNT=str(a.processors),MSBUILDDISABLENODEREUSE='1',DOTNET_CLI_TELEMETRY_OPTOUT='1');env.pop('VERSION',None)
def invoke(name,args,extra=None):
 log=out/(name+'.log');code=out/(name+'.exit');assert not log.exists() and not code.exists(),name
 with log.open('x') as f:r=subprocess.run([a.dotnet,*map(str,args)],cwd=root,env=env|(extra or {}),stdout=f,stderr=subprocess.STDOUT)
 code.write_text(str(r.returncode)+'\n');print(name,r.returncode,flush=True);return r.returncode==0
with tempfile.TemporaryDirectory(prefix='.d9_monolithic_',dir=root) as tmp:
 t=pathlib.Path(tmp);cfg=[]
 if a.offline:
  config=t/'NuGet.Config';config.write_text('<?xml version="1.0"?><configuration><packageSources><clear /></packageSources></configuration>');cfg=['-p:RestoreConfigFile='+str(config)]
 gh=root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj';cold=root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj';m=out/'monolith';c=out/'coldload'
 flags=['-p:UseGrasshopperStubs=true','-p:MonolithicGhaBuild=true','-p:UseSharedCompilation=false','-p:BuildInParallel=false']
 ok=invoke('monolith_build',['build',gh,'-c','Release','-m:1','-o',m,*flags,*cfg]);
 if not ok:sys.exit(1)
 ok=invoke('coldload_build',['build',cold,'-c','Release','-m:1','-o',c,'-p:UseSharedCompilation=false',*cfg]) and ok
 if not ok:sys.exit(1)
 ok=invoke('monolith_coldload_final',[c/'IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll','--cold-load',m/'IVANCALC.Eaw.Grasshopper.dll']) and ok
 def project(folder,source,assembly,refs):
  d=t/folder;d.mkdir();shutil.copy2(source,d/'Program.cs');reference=''.join(f'<Reference Include="{xml.escape(f.stem)}"><HintPath>{xml.escape(str(f))}</HintPath></Reference>' for f in refs);proj=d/(folder+'.csproj');proj.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><AssemblyName>{xml.escape(assembly)}</AssemblyName><RootNamespace>{xml.escape(assembly)}</RootNamespace></PropertyGroup><ItemGroup>{reference}</ItemGroup></Project>');return proj
 stub=m/'IVANCALC.Eaw.Grasshopper.ApiStubs.dll';mono=m/'IVANCALC.Eaw.Grasshopper.dll'
 shape=project('shape',root/'tests/IVANCALC.Eaw.R7H6.Performance.D9Shape/Program.cs','D9.Shape',[stub]);sb=out/'shape'
 if invoke('shape_build',['build',shape,'-c','Release','-m:1','-o',sb,'-p:UseSharedCompilation=false',*cfg]):ok=invoke('shape',[sb/'D9.Shape.dll',mono,root/'specification/phase7_23/wp23_r7h6e4e3d8_bulk_air_source_lock.json']) and ok
 else:ok=False
 test=project('direct',root/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/Program.cs','IVANCALC.Eaw.R7H3.Topology.Tests',[mono,stub]);tb=out/'direct'
 if invoke('monolith_direct_build',['build',test,'-c','Release','-m:1','-o',tb,'-p:UseSharedCompilation=false',*cfg]):
  probes=dict.fromkeys(('R7H6_E4E3C_PROBE','R7H6_E4E3D2_PROBE','R7H6_E4E3D3_PROBE','R7H6_E4E3D5_PROBE','R7H6_E4E3D7_PROBE','R7H6_E4E3D8_PROBE'),'1');ok=invoke('monolith_direct',[tb/'IVANCALC.Eaw.R7H3.Topology.Tests.dll'],probes) and ok
 else:ok=False
raise SystemExit(0 if ok else 1)
