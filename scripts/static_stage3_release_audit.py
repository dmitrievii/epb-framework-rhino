#!/usr/bin/env python3
import pathlib, sys
root=pathlib.Path(__file__).resolve().parents[1]
checks=[]
def add(name, ok, detail=''): checks.append((name,bool(ok),detail))

def has(rel, token):
    p=root/rel
    return p.exists() and token in p.read_text(encoding='utf-8',errors='replace')

for rel in ['README.md','RELEASE_NOTES.md','STATUS.md','STATUS_GHA.md','GRASSHOPPER_QUICK_START.md']:
    add(rel+' alpha.4', has(rel,'0.6.0-alpha.4'))
add('alpha4 architecture', (root/'ARCHITECTURE_STAGE3_H5056_ALPHA4.md').exists())
add('full validation manifest', (root/'validation/H5056_2_2025/full/h5056-2-full-validation-manifest.json').exists())
add('compiled alpha4 validation batch', (root/'scripts/RUN_STAGE3_H5056_ALPHA4_VALIDATION.bat').exists())
reg=(root/'specification/normative_document_register.csv').read_text(encoding='utf-8-sig')
add('H5056-1 register hardening boundary','ONORM_H_5056_1_2025_10' in reg and 'full numerical closure not yet claimed' in reg)
add('H5056-2 register branch acceptance','ONORM_H_5056_2_2025_10' in reg and '22 equipment configurations' in reg)
for rel,token in [
 ('Directory.Build.props','<VersionSuffix>alpha.4</VersionSuffix>'),
 ('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','IVANCALC.Eaw-0.6.0-alpha.4-rhino8-net8.gha'),
 ('scripts/BUILD_GHA.bat','set "VERSION=0.6.0-alpha.4"'),
 ('scripts/INSTALL_GHA.bat','set "VERSION=0.6.0-alpha.4"'),
 ('scripts/STAGE_GHA_PAYLOAD.ps1','0.6.0-alpha.4'),
 ('build.bat','0.6.0-alpha.4'),('dist/README.txt','0.6.0-alpha.4')]: add('version '+rel,has(rel,token))
h5056=root/'src/IVANCALC.Eaw.Normative.At2025/H5056_1'
add('H5056 hardening source module', h5056.is_dir() and len(list(h5056.glob('*.cs'))) == 5, str(len(list(h5056.glob('*.cs')))))
add('coverage register', (h5056/'H5056NormativeCoverage.cs').exists())
add('equation kernel', (h5056/'H5056NormativeEquationKernel.cs').exists())
add('H5056 compiled tests', (root/'tests/IVANCALC.Eaw.H5056.Validation.Tests/IVANCALC.Eaw.H5056.Validation.Tests.csproj').exists())
add('H5056 test in solution','IVANCALC.Eaw.H5056.Validation.Tests' in (root/'IVANCALC.Eaw.sln').read_text(encoding='utf-8'))
# No accidental compiled payload in source package.
bad=[]
for p in root.rglob('*'):
    if any(part in {'bin','obj'} for part in p.parts): bad.append(str(p.relative_to(root)))
    elif p.is_file() and p.suffix.lower() in {'.dll','.gha','.pdb'}: bad.append(str(p.relative_to(root)))
add('no accidental compiled payload',not bad,', '.join(bad[:10]))
# current root metadata will be generated as alpha4 only
old=[p.name for p in root.glob('PACKAGE_INVENTORY_v0.6.0-alpha.3.csv')]+[p.name for p in root.glob('SHA256SUMS_v0.6.0-alpha.3.txt')]
add('old alpha3 root inventory removed',not old,', '.join(old))
failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.4 Stage 3 hardening release audit']
for n,o,d in checks: lines.append(('PASS' if o else 'FAIL')+' | '+n+((' | '+d) if d else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n'; print(text,end='')
(root/'artifacts/stage3-alpha4-release-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
