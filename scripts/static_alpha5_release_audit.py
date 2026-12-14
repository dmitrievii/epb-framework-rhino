#!/usr/bin/env python3
import pathlib,sys,json,re
root=pathlib.Path(__file__).resolve().parents[1]
checks=[]
def add(n,o,d=''): checks.append((n,bool(o),d))
def has(rel,token):
 p=root/rel
 return p.exists() and token in p.read_text(encoding='utf-8',errors='replace')
for rel in ['README.md','RELEASE_NOTES.md','STATUS.md','STATUS_GHA.md','GRASSHOPPER_QUICK_START.md']:
 add(rel+' alpha.5',has(rel,'0.6.0-alpha.5'))
add('alpha5 architecture',(root/'ARCHITECTURE_STAGE3_H5056_ALPHA5.md').exists())
add('alpha5 acceptance json',(root/'validation/H5056_2_2025/full/h5056-2-alpha5-acceptance.json').exists())
add('alpha5 validation batch',(root/'scripts/RUN_STAGE3_H5056_ALPHA5_VALIDATION.bat').exists())
for rel,token in [
 ('Directory.Build.props','<VersionSuffix>alpha.5</VersionSuffix>'),
 ('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','<Version>0.6.0-alpha.5</Version>'),
 ('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','IVANCALC.Eaw-0.6.0-alpha.5-rhino8-net8.gha'),
 ('scripts/BUILD_GHA.bat','set "VERSION=0.6.0-alpha.5"'),
 ('scripts/INSTALL_GHA.bat','set "VERSION=0.6.0-alpha.5"'),
 ('scripts/STAGE_GHA_PAYLOAD.ps1','0.6.0-alpha.5'),
 ('build.bat','0.6.0-alpha.5'),
 ('dist/README.txt','0.6.0-alpha.5')]: add('version '+rel+' '+token,has(rel,token))
h=root/'src/IVANCALC.Eaw.Normative.At2025/H5056_1'
add('H5056 source module',h.is_dir(),str(len(list(h.glob('*.cs')))))
for f in ['H5056NormativeDefaults.cs','H5056FullSystemCalculator.cs','H5056NormativeCoverage.cs','H5056NormativeEquationKernel.cs']:
 add('source '+f,(h/f).exists())
# Compact canvas: one primary H5056 physical component and hidden legacy.
comp=root/'src/IVANCALC.Eaw.Grasshopper/Components'
ht=has('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs','GH_Exposure.primary')
legacy=has('src/IVANCALC.Eaw.Grasshopper/Components/EawDhwRecoverableComponent.cs','GH_Exposure.hidden')
add('single public H5056 component',ht)
add('legacy recoverable hidden',legacy)
add('stable H5056 component GUID',has('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313'))
public_h=[p.name for p in comp.glob('*.cs') if p.name=='EawHeatingDhwComponent.cs' and 'GH_Exposure.primary' in p.read_text(encoding='utf-8',errors='replace')]
add('exactly one primary H5056 physical component',public_h==['EawHeatingDhwComponent.cs'],','.join(public_h))
# No accidental compiled payload in source release.
bad=[]
for p in root.rglob('*'):
 if any(part in {'bin','obj'} for part in p.parts): bad.append(str(p.relative_to(root)))
 elif p.is_file() and p.suffix.lower() in {'.dll','.gha','.pdb'}: bad.append(str(p.relative_to(root)))
add('no accidental compiled payload',not bad,', '.join(bad[:10]))
# Current root inventory must be regenerated; old root inventory forbidden at final gate.
old=[p.name for p in root.glob('PACKAGE_INVENTORY_v0.6.0-alpha.4.csv')]+[p.name for p in root.glob('SHA256SUMS_v0.6.0-alpha.4.txt')]
add('old alpha4 root inventory removed',not old,', '.join(old))
# Acceptance boundary.
a=json.loads((root/'validation/H5056_2_2025/full/h5056-2-alpha5-acceptance.json').read_text(encoding='utf-8'))
add('source coverage 18/18',a['h5056_1ExecutableSourceCoverage']['implemented']==18==a['h5056_1ExecutableSourceCoverage']['total'])
add('numeric acceptance not promoted',a['h5056_2ValidationCorpus']['fullHebNumericallyAcceptedCases']==0 and a['productionSafety']['numericalAcceptanceAutoPromoted'] is False)
failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.5 release audit']
for n,o,d in checks: lines.append(('PASS' if o else 'FAIL')+' | '+n+((' | '+d) if d else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n';print(text,end='')
(root/'artifacts/alpha5-release-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
