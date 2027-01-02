#!/usr/bin/env python3
"""Verify actual PE metadata in the managed dependency closure or complete solution."""
import argparse,json,os,pathlib,re,subprocess,sys,xml.etree.ElementTree as ET
ROOT=pathlib.Path(__file__).resolve().parents[1]
DOTNET=[sys.executable,str(ROOT/'build/local_dotnet.py')] if os.environ.get('EPB_LOCAL_SDK')=='1' else [os.environ.get('DOTNET','dotnet')]
def require(c,m):
 if not c:raise RuntimeError(m)
def project(p):
 e=ET.parse(p).getroot();name=e.findtext('.//AssemblyName') or p.stem;identity=e.findtext('.//AssemblyVersion') or ET.parse(ROOT/'Directory.Build.props').getroot().findtext('.//AssemblyVersion');return name,identity
p=argparse.ArgumentParser();p.add_argument('--solution',action='store_true');a=p.parse_args()
version=ET.parse(ROOT/'build/Version.props').getroot().find('PropertyGroup');suffix=version.findtext('EpbVersionSuffix') or '';product=version.findtext('EpbVersionPrefix')+('-'+suffix if suffix else '');filever=version.findtext('EpbFileVersion')
projects=[ROOT/x.replace('\\','/') for x in re.findall(r'^Project\([^\n]*?\) = "[^"]+", "([^"\n]+\.csproj)"', (ROOT/'EPB.sln').read_text(encoding='utf-8-sig'),re.M)];names={project(q)[0]:project(q)[1] for q in projects};require(len(names)==len(projects),'Solution assembly name collision')
gateproj=ROOT/'tools/IVANCALC.Eaw.BuildPerfGate/BuildPerfGate.csproj';gate=gateproj.parent/('bin/Release/net8.0/BuildPerfGate.dll' if a.solution else 'bin/amd64/Release/net8.0/BuildPerfGate.dll')
if not a.solution:
 subprocess.run([*DOTNET,'build',str(gateproj),'-c','Release','-p:Platform=amd64','-p:UseSharedCompilation=false','-v:q'],check=True,cwd=ROOT,stdout=sys.stderr)
if a.solution:
 dlls=[q.parent/'bin/Release/net8.0'/(project(q)[0]+'.dll') for q in projects]
else:
 path=ROOT/'src/IVANCALC.Eaw.Grasshopper/bin/amd64/Release/net8.0';dlls=sorted(path.glob('*.dll'));require((path/'IVANCALC.Eaw.Grasshopper.dll').is_file(),'Missing managed GH build')
rows=[]
for dll in dlls:
 require(dll.is_file() and dll.stem in names,'Missing or unexpected assembly: '+str(dll))
 result=subprocess.run([*DOTNET,str(gate),'--release-version',str(dll),product,filever,names[dll.stem]],check=True,capture_output=True,text=True,cwd=ROOT)
 rows.append(json.loads(result.stdout))
# Deliberately wrong product/file/identity must be rejected; these tests do not alter any binary.
for idx,bad in [(0,'0.0.0-invalid'),(1,'0.0.0.0'),(2,'0.0.0.0')]:
 expected=[product,filever,names[dlls[0].stem]];expected[idx]=bad
 r=subprocess.run([*DOTNET,str(gate),'--release-version',str(dlls[0]),*expected],capture_output=True,text=True,cwd=ROOT);require(r.returncode!=0 and 'mismatch' in r.stderr,'Negative version test did not reject mismatch')
print(json.dumps({'status':'PASS','productVersion':product,'fileVersion':filever,'scope':'solution' if a.solution else 'managed dependency closure','assemblies':len(rows),'negative_checks':3,'details':rows}))
