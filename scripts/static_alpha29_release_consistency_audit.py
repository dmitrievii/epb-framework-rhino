from pathlib import Path
import json,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c):checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text(); gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(); h=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text(); ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA29_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
ck('VersionSuffix alpha29','<VersionSuffix>alpha.29</VersionSuffix>' in props)
ck('GHA Version alpha29','<Version>0.6.0-alpha.29</Version>' in gh)
ck('GHA FileVersion 29','<FileVersion>0.6.0.29</FileVersion>' in gh)
ck('GHA informational alpha29','<InformationalVersion>0.6.0-alpha.29+' in gh)
ck('GHA distribution alpha29','IVANCALC.Eaw-0.6.0-alpha.29-rhino8-net8.gha' in gh)
for rel in ['README.md','STATUS.md','STATUS_GHA.md','ALPHA29_STATUS.md']:
 ck(rel+' current release',(R/rel).exists() and 'alpha.29' in (R/rel).read_text())
for rel in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
 t=(R/rel).read_text(encoding='ascii'); ck(rel+' stage alpha29','ALPHA29_COMPILED_NUMERICAL_CLOSURE.ps1' in t); ck(rel+' log alpha29','alpha29-compiled-numerical-closure-run.log' in t)
for needle in ['h5057-2-alpha29-production-results.json','h5058-2-alpha29-production-results.json','h5057-2-alpha29-acceptance.json','h5058-2-alpha29-acceptance.json','static_alpha29_h5057_period_and_b8110_diagnostic_audit.py','static_alpha29_windows_powershell_encoding_audit.py']:
 ck('stage '+needle,needle in ps)
ck('harness release alpha29','release = "v0.6.0-alpha.29"' in h)
ck('harness result filenames','h5057-2-alpha29-production-results.json' in h and 'h5058-2-alpha29-production-results.json' in h)
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
 p=R/'validation'/std/f'{prefix}-alpha29-acceptance.json'; ck(prefix+' acceptance exists',p.exists())
 if p.exists():
  d=json.loads(p.read_text()); ck(prefix+' acceptance release',d.get('release')=='v0.6.0-alpha.29'); ck(prefix+' fail closed',d.get(key) is False and d.get('numericallyAccepted')==0 and d.get('compiledProductionExecutions')==0)
failed=[n for n,c in checks if not c]
for n,c in checks:print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha29 release consistency: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed:print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
