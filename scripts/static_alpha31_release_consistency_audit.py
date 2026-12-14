from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text(); gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
ck('Directory version suffix','<VersionSuffix>alpha.31</VersionSuffix>' in props)
ck('GHA version','<Version>0.6.0-alpha.31</Version>' in gh)
ck('GHA file version','<FileVersion>0.6.0.31</FileVersion>' in gh)
ck('GHA info version','0.6.0-alpha.31+' in gh)
ck('GHA dist name','IVANCALC.Eaw-0.6.0-alpha.31-rhino8-net8.gha' in gh)
for f in ['README.md','STATUS.md','STATUS_GHA.md','ALPHA31_STATUS.md']:
    ck(f+' alpha31','v0.6.0-alpha.31' in (R/f).read_text())
for f in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    t=(R/f).read_text(errors='ignore')
    ck(f+' stage31','RUN_STAGE6_H5057_H5058_ALPHA31_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
    ck(f+' transcript31','alpha31-compiled-numerical-closure-run.log' in t)
ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA31_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
for token in ['v0.6.0-alpha.31','alpha31-compiled-numerical-closure-run.log','h5057-2-alpha31-production-results.json','h5058-2-alpha31-production-results.json','h5057-2-alpha31-acceptance.json','h5058-2-alpha31-acceptance.json','ALPHA.31 COMPILED NUMERICAL CLOSURE PASS','static_alpha31_h5057_dheiz_contract_audit.py']:
    ck('stage:'+token,token in ps)
# Active launchers must not point backward.
active='\n'.join([(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd').read_text(errors='ignore'),(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat').read_text(errors='ignore'),(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig'),ps])
ck('no active alpha30 refs','alpha30' not in active.lower() and 'alpha.30' not in active.lower())
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha31-acceptance.json'
    d=json.loads(p.read_text())
    ck(prefix+' acceptance release',d['release']=='v0.6.0-alpha.31')
    ck(prefix+' acceptance false',d[key] is False and d['numericallyAccepted']==0 and d['compiledProductionExecutions']==0)
# Current-package inventory/hashes intentionally generated after this audit.
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha31 release consistency audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
