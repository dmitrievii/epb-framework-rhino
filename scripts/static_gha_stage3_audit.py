#!/usr/bin/env python3
import pathlib,sys,re
root=pathlib.Path(__file__).resolve().parents[1]
comp=root/'src/IVANCALC.Eaw.Grasshopper/Components'
files=sorted(comp.glob('*.cs'))
texts={p.name:p.read_text(encoding='utf-8') for p in files}
project=texts['EawProjectComponent.cs']; heating=texts['EawHeatingDhwComponent.cs']; legacy=texts['EawDhwRecoverableComponent.cs']; report=texts['EawReportComponent.cs']; calc=texts['EawCalculateComponent.cs']
models=(root/'src/IVANCALC.Eaw.Grasshopper/Models/GhModels.cs').read_text(encoding='utf-8')
runner=(root/'src/IVANCALC.Eaw.Grasshopper/Support/B8110PipelineRunner.cs').read_text(encoding='utf-8')
request=(root/'src/IVANCALC.Eaw.Orchestration/Contracts/EawCalculationRequest.cs').read_text(encoding='utf-8')
checks=[]
def add(n,o,d=''): checks.append((n,bool(o),d))
add('component count 16',len(files)==16,str(len(files)))
add('EAW Heating & DHW source exists','EawHeatingDhwComponent.cs' in texts)
add('EAW Heating & DHW public','GH_Exposure.primary' in heating)
add('EAW Heating & DHW stable GUID','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in heating)
add('legacy DHW Recoverable hidden','GH_Exposure.hidden' in legacy)
add('Project public input Heating & DHW','AddGenericParameter("Heating & DHW"' in project)
add('Project no public DHW Recoverable parameter','AddGenericParameter("DHW Recoverable"' not in project)
add('Project carries typed H5056 definitions','GhHeatingDhwInput' in project and 'heatingDhwDefinitions' in project)
add('request carries typed H5056 definitions','IReadOnlyList<H5056HeatingDhwDefinition>' in request)
add('runner passes H5056 definitions','input.HeatingDhwDefinitions' in runner)
add('report H5056 option','Heating & DHW — H 5056-1' in report)
add('complete calculation H5056 integration','H 5056' in calc and 'H 5059' in calc)
add('no public transfer named component',all('TransferComponent' not in x for x in texts))
# primary public components: legacy helpers intentionally hidden
public=[n for n,t in texts.items() if 'GH_Exposure.primary' in t]
add('legacy component excluded from public primary', 'EawDhwRecoverableComponent.cs' not in public)
props=(root/'Directory.Build.props').read_text(encoding='utf-8')
ghp=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
build=(root/'scripts/BUILD_GHA.bat').read_text(encoding='utf-8')
add('release alpha.4','<VersionSuffix>alpha.4</VersionSuffix>' in props and '<Version>0.6.0-alpha.4</Version>' in ghp and 'set "VERSION=0.6.0-alpha.4"' in build)
failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.4 Grasshopper Stage 3 hardening contract audit']
for n,o,d in checks: lines.append(('PASS' if o else 'FAIL')+' | '+n+((' | '+d) if d else ''))
lines.append('public-primary='+','.join(public))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n'; print(text,end=''); (root/'artifacts/gha-stage3-static-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
