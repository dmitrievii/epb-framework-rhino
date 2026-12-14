from pathlib import Path
import json, sys, hashlib
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
def text(rel,enc='utf-8'): return (R/rel).read_text(encoding=enc)
props=text('Directory.Build.props')
gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ck('VersionSuffix alpha28','<VersionSuffix>alpha.28</VersionSuffix>' in props)
ck('GHA version alpha28','<Version>0.6.0-alpha.28</Version>' in gh)
ck('GHA FileVersion 28','<FileVersion>0.6.0.28</FileVersion>' in gh)
ck('GHA informational alpha28','<InformationalVersion>0.6.0-alpha.28+' in gh)
ck('GHA distribution alpha28','IVANCALC.Eaw-0.6.0-alpha.28-rhino8-net8.gha' in gh)
for rel in ['README.md','STATUS.md','STATUS_GHA.md','ALPHA28_STATUS.md']:
    ck(rel+' current release','alpha.28' in text(rel))
for rel in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    t=(R/rel).read_text(encoding='ascii')
    ck(rel+' stage alpha28','ALPHA28_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
    ck(rel+' log alpha28','alpha28-compiled-numerical-closure-run.log' in t)
ps=text('scripts/RUN_STAGE6_H5057_H5058_ALPHA28_COMPILED_NUMERICAL_CLOSURE.ps1','utf-8-sig')
for needle in ['h5057-2-alpha28-production-results.json','h5058-2-alpha28-production-results.json','h5057-2-alpha28-acceptance.json','h5058-2-alpha28-acceptance.json','static_alpha28_h5057_volume_le_audit.py','static_alpha28_windows_powershell_encoding_audit.py']:
    ck('stage has '+needle,needle in ps)
harness=text('tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs')
ck('harness release alpha28','release = "v0.6.0-alpha.28"' in harness)
ck('harness H5057 result alpha28','h5057-2-alpha28-production-results.json' in harness)
ck('harness H5058 result alpha28','h5058-2-alpha28-production-results.json' in harness)
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha28-acceptance.json'; ck(str(p.relative_to(R))+' exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text())
        ck(prefix+' release alpha28',d.get('release')=='v0.6.0-alpha.28')
        ck(prefix+' fail closed',d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False and d.get('compiledExecutionPerformed') is False)
src='\n'.join(p.read_text(errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 validation target filename in production','h5057-2-alpha12-targets.json' not in src)
ck('no H5058 validation target filename in production','h5058-2-alpha12-targets.json' not in src)
ck('alpha27 user evidence preserved',(R/'artifacts/alpha27-user-compiled-numerical-closure-run.log').exists() and (R/'artifacts/h5057-2-alpha27-user-production-results.json').exists() and (R/'artifacts/h5058-2-alpha27-user-production-results.json').exists())
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha28 release consistency: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
