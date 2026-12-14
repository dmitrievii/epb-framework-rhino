from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
ck('Directory version suffix','<VersionSuffix>alpha.32</VersionSuffix>' in props)
ck('GHA version','<Version>0.6.0-alpha.32</Version>' in gh)
ck('GHA file version','<FileVersion>0.6.0.32</FileVersion>' in gh)
ck('GHA info version','0.6.0-alpha.32+' in gh)
ck('GHA dist name','IVANCALC.Eaw-0.6.0-alpha.32-rhino8-net8.gha' in gh)
for f in ['README.md','STATUS.md','STATUS_GHA.md','GRASSHOPPER_QUICK_START.md','ALPHA32_STATUS.md']:
    p=R/f
    ck(f+' exists',p.exists())
    if p.exists(): ck(f+' alpha32','v0.6.0-alpha.32' in p.read_text(encoding='utf-8'))
rel=(R/'RELEASE_NOTES.md').read_text(encoding='utf-8')
ck('release notes alpha32 heading',rel.startswith('# v0.6.0-alpha.32'))
dist=(R/'dist/README.txt').read_text(encoding='utf-8')
ck('dist readme alpha32','IVANCALC.Eaw-0.6.0-alpha.32-rhino8-net8.gha' in dist)
for f in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    t=(R/f).read_text(encoding='ascii')
    ck(f+' stage32','RUN_STAGE6_H5057_H5058_ALPHA32_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
    ck(f+' transcript32','alpha32-compiled-numerical-closure-run.log' in t)
rootps=(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
ck('root ps stage32','RUN_STAGE6_H5057_H5058_ALPHA32_COMPILED_NUMERICAL_CLOSURE.ps1' in rootps)
stage=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA32_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
for token in ['v0.6.0-alpha.32','alpha32-compiled-numerical-closure-run.log','h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json','h5057-2-alpha32-acceptance.json','h5058-2-alpha32-acceptance.json','ALPHA.32 COMPILED NUMERICAL CLOSURE PASS','static_alpha32_heating_period_audit.py','static_alpha32_release_consistency_audit.py']:
    ck('stage:'+token,token in stage)
active='\n'.join([(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd').read_text(encoding='ascii'),(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat').read_text(encoding='ascii'),rootps,stage])
ck('no active alpha31 refs','alpha31' not in active.lower() and 'alpha.31' not in active.lower())
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha32-acceptance.json'
    d=json.loads(p.read_text(encoding='utf-8'))
    ck(prefix+' acceptance release',d['release']=='v0.6.0-alpha.32')
    ck(prefix+' acceptance false',d[key] is False and d['numericallyAccepted']==0 and d['compiledProductionExecutions']==0 and d['compiledExecutionPerformed'] is False)
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha32 release consistency audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
