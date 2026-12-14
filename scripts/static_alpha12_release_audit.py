#!/usr/bin/env python3
from pathlib import Path
import json,sys
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok,detail=''):
    checks.append((name,bool(ok),detail)); print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+str(detail)) if detail else ''))
def text(rel): return (ROOT/rel).read_text(encoding='utf-8',errors='ignore')
def load(rel): return json.loads(text(rel))
for name,rel in [('README','README.md'),('STATUS','STATUS.md'),('RELEASE_NOTES','RELEASE_NOTES.md'),('GHA_STATUS','STATUS_GHA.md'),('QUICK_START','GRASSHOPPER_QUICK_START.md')]:
    ck(name+' alpha.12','alpha.12' in text(rel))
props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'); build=text('build.bat')
ck('VersionSuffix alpha.12','<VersionSuffix>alpha.12</VersionSuffix>' in props)
ck('GHA version alpha.12','<Version>0.6.0-alpha.12</Version>' in gh)
ck('GHA filename alpha.12','IVANCALC.Eaw-0.6.0-alpha.12-rhino8-net8.gha' in gh)
ck('build launcher alpha.12','0.6.0-alpha.12' in build)
for rel in ['validation/H5057_2_2025/h5057-2-alpha12-targets.json','validation/H5057_2_2025/h5057-2-alpha12-acceptance.json','validation/H5058_2_2025/h5058-2-alpha12-targets.json','validation/H5058_2_2025/h5058-2-alpha12-acceptance.json','validation/H5058_2_2025/h5058-2-table8-transcription-alpha12.json','scripts/static_h5057_h5058_alpha12_validation_oracle_closure.py','scripts/RUN_STAGE6_H5057_H5058_ALPHA12_VALIDATION_ORACLE_CLOSURE.bat','ALPHA12_STATUS.md']:
    ck('required '+rel,(ROOT/rel).is_file())
h57=load('validation/H5057_2_2025/h5057-2-alpha12-acceptance.json'); h58=load('validation/H5058_2_2025/h5058-2-alpha12-acceptance.json'); t58=load('validation/H5058_2_2025/h5058-2-alpha12-targets.json')
ck('H5057 validation oracle closed 8/8',h57.get('validationOracleClosed') is True and h57.get('validationClimateTargetSetsTranscribed')==8)
ck('H5058 validation oracle closed 8/8',h58.get('validationOracleClosed') is True and h58.get('validationFinalTargetSetsTranscribed')==8)
ck('H5057 numerical remains false',h57.get('compiledProductionExecutions')==0 and h57.get('numericallyAccepted')==0 and h57.get('H5057_2NumericallyAccepted') is False)
ck('H5058 numerical remains false',h58.get('compiledProductionExecutions')==0 and h58.get('numericallyAccepted')==0 and h58.get('H5058_2NumericallyAccepted') is False)
v2=next(v for v in t58['variants'] if v['id']=='H5058-V2')
ck('Table8 source tag',v2.get('sourceTables',{}).get('reference')=='Table 8')
ck('Table8 reference present',v2['finalTargets']['reference'] is not None)
ck('Table8 only Jun-Aug active',all(v2['finalTargets']['reference']['QKEB'][i]==0 for i in [0,1,2,3,4,8,9,10,11]))
ck('Table8 annual QKEB',abs(sum(v2['finalTargets']['reference']['QKEB'])-107886.20)<1e-9)
prod='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs')).lower()
for marker in ['h5058-2-alpha12-targets','31147.77','41527.05','35211.38','107886.20']:
    ck('oracle absent from production '+marker,marker.lower() not in prod)
compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'; ck('public GH component source count 16',len(list(compdir.glob('*.cs')))==16,len(list(compdir.glob('*.cs'))))
runner=text('scripts/RUN_STAGE6_H5057_H5058_ALPHA12_VALIDATION_ORACLE_CLOSURE.bat')
for token in ['where dotnet','call build.bat','IVANCALC.Eaw.H5057H5058.Validation.Tests','IVANCALC.Eaw.H5050.Validation.Tests','IVANCALC.Eaw.H5056.Validation.Tests','static_h5057_h5058_alpha12_validation_oracle_closure.py','static_source_compile_preflight.py','static_alpha12_release_audit.py']:
    ck('runner contains '+token,token.lower() in runner.lower())
failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
