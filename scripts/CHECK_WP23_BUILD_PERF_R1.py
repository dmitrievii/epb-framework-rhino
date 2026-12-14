#!/usr/bin/env python3
"""Static package-contract checks only; not a PowerShell or .NET execution test."""
from pathlib import Path
import json, hashlib, re, xml.etree.ElementTree as ET, subprocess, sys
root = Path(__file__).resolve().parents[1]
read = lambda p: (root/p).read_text(encoding='utf-8-sig')
checks = []
def check(name, cond):
    if not cond: raise AssertionError(name)
    checks.append(name)
    print('PASS', name)
subprocess.run([sys.executable, str(root/'scripts/CHECK_WP23_R7H2_SOURCE_GATE.py')],check=True)
check('R7H2 building registry source and frozen 137-component census',True)
script=read('scripts/BUILD_PERF.ps1')
for name,mode in [('build','Standard'),('build_fast','Fast'),('build_qualification','Qualification')]:
    check(f'{name} launcher routes {mode}',f'-Mode {mode}' in read(name+'.bat'))
props=ET.parse(root/'Directory.Build.props').getroot()
lanes=[p for p in props.findall('PropertyGroup') if 'EawBuildPerfLane' in p.get('Condition','')]
check('Conditional isolation only',len(lanes)==1)
check('Isolated intermediates',lanes[0].findtext('BaseIntermediateOutputPath')=='obj/build-perf/$(EawBuildPerfLane)/')
check('Isolated outputs',lanes[0].findtext('BaseOutputPath')=='bin/build-perf/$(EawBuildPerfLane)/')
check('All bin/obj excluded from default items','bin/**;obj/**' in lanes[0].findtext('DefaultItemExcludes'))
for path in sorted(set(re.findall(r"'([^'\n]+\.csproj)'",script))):
    if '*' not in path: check('Referenced project exists: '+path,(root/path).is_file())
check('Native production property pair',"@('-p:UseGrasshopperStubs=false','-p:MonolithicGhaBuild=true')" in script)
check('Stub property pair',"@('-p:UseGrasshopperStubs=true','-p:MonolithicGhaBuild=true','-p:UseAppHost=false')" in script)
check('Auto publication disabled',"'-p:PublishDistributionGha=false'" in script)
check('Native shape gate precedes publish',script.index("Run-Gate 'native-shape'")<script.index("Step 'publish-and-checksum'"))
check('Original qualification entry point retained',"cmd.exe /d /c 'scripts\\BUILD_GHA.bat'" in script)
check('No forced restore or global build server shutdown in routine mode','--force-evaluate' not in script and 'build-server shutdown' not in script)
check('Safe policy default',"[string]$CompilerPolicy = 'Safe'" in script)
check('Host fallback constrained to compiler signature','MSB6006' in script and 'Set-Compiler Safe' in script)
check('Install/build common lock','.build-gha.lock' in read('scripts/INSTALL_GHA.bat') and '.build-gha.lock' in script)
check('Install checksum before deleting existing installed GHA',read('scripts/INSTALL_GHA.bat').index('VERIFY_DISTRIBUTION_SHA256.ps1')<read('scripts/INSTALL_GHA.bat').index('del /q'))
check('Native metadata gate independent of Rhino packages',not ET.parse(root/'tools/IVANCALC.Eaw.BuildPerfGate/BuildPerfGate.csproj').getroot().findall('.//PackageReference'))
check('Native GH/Rhino references and no external IVANCALC',all(x in read('tools/IVANCALC.Eaw.BuildPerfGate/Program.cs') for x in ['RhinoCommon','Grasshopper','StartsWith("IVANCALC."']))
check('Per-run CSV JSON evidence',all(x in script for x in ['timings.csv','summary.json','New-TimeSpan','-bl:']))
check('Clean and warm benchmark cases',all(x in read('scripts/BENCHMARK_BUILD_PERF.ps1') for x in ['fast_safe_clean','fast_safe_warm_1','fast_safe_warm_2','qualification_baseline']))
# HF1: compatibility inspection, not a substitute for running Windows PowerShell.
for name in ('scripts/BUILD_PERF.ps1','scripts/BENCHMARK_BUILD_PERF.ps1'):
    body=read(name)
    check(name+' no non-core static method calls', all(x.lower()=='string' for x in re.findall(r'\[([\w.]+)\]::',body)))
    check(name+' no restricted collections or object method calls',not any(x in body for x in ('New-Object','[pscustomobject]','StringBuilder','Stopwatch','.ToArray(','.SelectNodes(','.SelectSingleNode(','.ToString(','.Add(')))
check('Ordinal sort preserved', '[string]::CompareOrdinal' in script)
check('ASCII byte-exact fingerprint serialization', '-Encoding Ascii -NoNewline' in script and 'Non-ASCII fingerprint input' in script)
check('Failure stage name no longer shadows caller name', 'function Step([string]$stageName' in script)
check('Language mode and failure position captured', 'languageMode=$languageMode' in script and 'failurePosition=$failurePosition' in script)
# HF2: explicit native substitution; historical headless census remains immutable.
lock=json.loads(read('specification/phase7_23/wp23_r7f4_hf3_manual_boundary_source_lock.json'))
headless='IVANCALC.Eaw.Grasshopper.Components.ZoneGeneratorWorkflowStubComponent'
native='IVANCALC.Eaw.Grasshopper.Components.ZoneGeneratorComponent'
check('Frozen headless inventory has exactly one stub Zone Generator',lock['concreteComponentTypes'].count(headless)==1 and native not in lock['concreteComponentTypes'])
check('Native substitution retains required names and rejects stub leakage',all(x in read('tools/IVANCALC.Eaw.BuildPerfGate/Program.cs') for x in [headless,native,'n == stubZone ? nativeZone : n','!definitions.Contains(stubZone)','foreach (var name in expected) Require(definitions.Contains(name)']))
workflow=read('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
zone=read('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
check('Zone Generator conditional source and shared GUID','#if GRASSHOPPER_STUBS\ninternal sealed class ZoneGeneratorWorkflowStubComponent' in workflow and zone.startswith('#if !GRASSHOPPER_STUBS') and all('A37A4E9A-AB61-4D9F-9BB1-2E183C06F6D3' in x for x in [workflow,zone]))
print(f'STATIC CONTRACT CHECKS PASS: {len(checks)}/{len(checks)} (no build execution)')
