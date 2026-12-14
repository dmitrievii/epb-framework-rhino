#!/usr/bin/env python3
"""Offline metadata-gate unit fixtures. Fake SDK assemblies are never release binaries."""
import argparse, json, os, pathlib, subprocess, tempfile, shutil, hashlib
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');p.add_argument('--gate',type=pathlib.Path,required=True);p.add_argument('--stub',type=pathlib.Path,required=True);a=p.parse_args()
root=pathlib.Path(__file__).resolve().parents[1];gate=a.gate.resolve();stub=a.stub.resolve();env=dict(os.environ);env.pop('PLATFORM',None);env.pop('VERSION',None);env['DOTNET_PROCESSOR_COUNT']='4'
with tempfile.TemporaryDirectory(prefix='e5a-gate-fixture-') as d:
 t=pathlib.Path(d); (t/'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>')
 def proj(name,cs,refs='',extra='',assembly=None):
  x=t/name;x.mkdir();(x/'Program.cs').write_text(cs);f=x/(name+'.csproj');f.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><AssemblyName>{assembly or name}</AssemblyName></PropertyGroup>{refs}{extra}</Project>');return f
 gh=proj('Grasshopper','namespace Grasshopper.Kernel { public abstract class GH_Component {} public abstract class GH_TaskCapableComponent<T> : GH_Component {} }')
 rh=proj('RhinoCommon','namespace Rhino { public class RhinoDoc {} }')
 res=['normative-package-manifest.json','equation-specification.json','component.json','goo.json','enums.json','serialization.json','clean-policy.json']
 refs=f'<ItemGroup><ProjectReference Include="{gh}"/><ProjectReference Include="{rh}"/>'+''.join(f'<EmbeddedResource Include="{x}"/>' for x in res)+'</ItemGroup>'
 extra='<Target Name="RecordReferences" BeforeTargets="CoreCompile"><WriteLinesToFile File="$(MSBuildProjectDirectory)/refs.txt" Lines="@(ReferencePath->\'%(FullPath)\')" Overwrite="true" Encoding="UTF-8"/></Target>'
 candidate=proj('candidate','namespace IVANCALC.Eaw.Grasshopper.Components { public class ZoneGeneratorComponent : global::Grasshopper.Kernel.GH_Component { public Rhino.RhinoDoc Host = new Rhino.RhinoDoc(); } public abstract class Base<T> : global::Grasshopper.Kernel.GH_TaskCapableComponent<T> {} public class Calc : Base<int> {} }',refs,extra,'IVANCALC.Eaw.Grasshopper')
 for r in res:(candidate.parent/r).write_text('{}')
 cmd=[a.dotnet,'build',str(candidate),'-c','Release','-m:1','-p:RestoreConfigFile='+str(t/'NuGet.Config')];subprocess.run(cmd,check=True,env=env)
 binary=candidate.parent/'bin/Release/net8.0/IVANCALC.Eaw.Grasshopper.dll';refpaths=candidate.parent/'refs.txt';assets=t/'assets.json';project=t/'production.csproj';lock=t/'lock.json';v='8.33.26188.13001';project.write_text(f'<Project><PropertyGroup><RhinoSdkPackageVersion>{v}</RhinoSdkPackageVersion></PropertyGroup></Project>')
 validassets={'libraries':{f'Grasshopper/{v}':{'type':'package','sha512':'fixture-only'},f'RhinoCommon/{v}':{'type':'package','sha512':'fixture-only'}}};assets.write_text(json.dumps(validassets));names=['IVANCALC.Eaw.Grasshopper.Components.ZoneGeneratorWorkflowStubComponent','IVANCALC.Eaw.Grasshopper.Components.Calc'];lock.write_text(json.dumps({'concreteComponentTypes':names,'concreteComponentCount':2}))
 def check(name,ok,*args):
  r=subprocess.run([a.dotnet,str(gate),*map(str,args)],capture_output=True,text=True,env=env);assert (r.returncode==0)==ok,(name,r.stdout,r.stderr);print(name,'PASS',r.stderr.strip() or r.stdout.splitlines()[0] if (r.stderr or r.stdout) else '')
 check('exact roster incl generic inheritance',True,'--native-build-perf-shape',binary,lock)
 check('resolved identities and SHA256 inventory',True,'--native-dependencies',binary,assets,project,refpaths)
 lock.write_text(json.dumps({'concreteComponentTypes':names[:1],'concreteComponentCount':1}));check('unexpected concrete component rejected',False,'--native-build-perf-shape',binary,lock)
 check('headless stub rejected as native',False,'--native-build-perf-shape',stub,lock)
 assets.write_text(json.dumps({'libraries':{f'Grasshopper/{v}':{'type':'package','sha512':'fixture-only'}}}));check('missing Rhino package rejected',False,'--native-dependencies',binary,assets,project,refpaths);assets.write_text(json.dumps(validassets))
 bad=t/'badrefs.txt';bad.write_text('\n'.join(x for x in refpaths.read_text(encoding='utf-8-sig').splitlines() if pathlib.Path(x).name!='RhinoCommon.dll'));check('missing resolved dependency rejected',False,'--native-dependencies',binary,assets,project,bad)
 bad.write_text(refpaths.read_text(encoding='utf-8-sig')+'\n'+str(stub)+'\n');check('unused extra reference harmless',True,'--native-dependencies',binary,assets,project,bad)
 dist=t/'candidate.gha';check('staged publication',True,'--publish',binary,dist);check('checksum',True,'--finalize',dist);assert dist.read_bytes()==binary.read_bytes() and pathlib.Path(str(dist)+'.sha256').read_text().strip()==hashlib.sha256(dist.read_bytes()).hexdigest();print('published bytes and checksum PASS')
print('SYNTHETIC GATE TESTS PASS; no real Rhino SDK or native runtime exercised')
