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
    ck(name+' alpha.18','alpha.18' in text(rel))
props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'); build=text('build.bat')
ck('VersionSuffix alpha.18','<VersionSuffix>alpha.18</VersionSuffix>' in props)
ck('GHA version alpha.18','<Version>0.6.0-alpha.18</Version>' in gh)
ck('GHA filename alpha.18','IVANCALC.Eaw-0.6.0-alpha.18-rhino8-net8.gha' in gh)
ck('GHA file version alpha.18','<FileVersion>0.6.0.18</FileVersion>' in gh)
ck('build launcher alpha.18','0.6.0-alpha.18' in build)
for rel in [
 'validation/H5057_2_2025/h5057-2-alpha12-targets.json',
 'validation/H5058_2_2025/h5058-2-alpha12-targets.json',
 'validation/H5057_2_2025/h5057-2-alpha18-acceptance.json',
 'validation/H5058_2_2025/h5058-2-alpha18-acceptance.json',
 'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs',
 'scripts/RUN_STAGE6_H5057_H5058_ALPHA18_COMPILED_NUMERICAL_CLOSURE.bat',
 'scripts/RUN_STAGE6_H5057_H5058_ALPHA18_COMPILED_NUMERICAL_CLOSURE.sh',
 'scripts/static_alpha18_compiled_numerical_closure_audit.py',
 'scripts/static_alpha18_release_audit.py',
 'scripts/promote_alpha18_compiled_acceptance.py',
  'artifacts/alpha18-dotnet-runtime-gate.txt',
 'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat',
 'ALPHA18_STATUS.md']:
    ck('required '+rel,(ROOT/rel).is_file())

a57=load('validation/H5057_2_2025/h5057-2-alpha18-acceptance.json'); a58=load('validation/H5058_2_2025/h5058-2-alpha18-acceptance.json')
ck('H5057 target source complete',a57.get('validationOracleClosed') is True and a57.get('validationClimateTargetSetsTranscribed')==8 and a57.get('inputIdentitiesClosed')==4)
ck('H5058 target source complete',a58.get('validationOracleClosed') is True and a58.get('validationFinalTargetSetsTranscribed')==8 and a58.get('inputIdentitiesClosed')==4)
def consistent(a,key,rel):
    p=ROOT/rel
    if a.get(key) is True:
        if not p.is_file(): return False
        d=load(rel); return d.get('allVariantsPassed') is True and d.get('passedVariants')==4 and a.get('compiledProductionExecutions')==8 and a.get('numericallyAccepted')==4
    return a.get('compiledProductionExecutions')==0 and a.get('numericallyAccepted')==0 and a.get(key) is False
ck('H5057 acceptance evidence-consistent',consistent(a57,'H5057_2NumericallyAccepted','validation/H5057_2_2025/h5057-2-alpha18-production-results.json'))
ck('H5058 acceptance evidence-consistent',consistent(a58,'H5058_2NumericallyAccepted','validation/H5058_2_2025/h5058-2-alpha18-production-results.json'))
compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'; ck('public GH component source count 16',len(list(compdir.glob('*.cs')))==16,len(list(compdir.glob('*.cs'))))

# alpha.18 operational version propagation: no independent release literals in packaging scripts
build_gha=text('scripts/BUILD_GHA.bat')
install_gha=text('scripts/INSTALL_GHA.bat')
stage_gha=text('scripts/STAGE_GHA_PAYLOAD.ps1')
get_version=text('scripts/GET_PACKAGE_VERSION.ps1')
report=text('src/IVANCALC.Eaw.Grasshopper/Support/EawReportFormatter.cs')
subreport=text('src/IVANCALC.Eaw.Grasshopper/Support/EawSubReportFormatter.cs')
ck('GET_PACKAGE_VERSION project source', 'IVANCALC.Eaw.Grasshopper.csproj' in get_version and 'PropertyGroup.Version' in get_version)
ck('BUILD_GHA derives version', 'GET_PACKAGE_VERSION.ps1' in build_gha and 'set \"VERSION=0.6.0-alpha.' not in build_gha)
ck('INSTALL_GHA derives version', 'GET_PACKAGE_VERSION.ps1' in install_gha and 'set \"VERSION=0.6.0-alpha.' not in install_gha)
ck('payload manifest derives version', 'package_version = $packageVersion' in stage_gha and "package_version = '0.6.0-alpha." not in stage_gha)
ck('main report release aligned', 'Release: 0.6.0-alpha.18' in report)
ck('subreport releases aligned', subreport.count('Release: 0.6.0-alpha.18') >= 4)

runner=text('scripts/RUN_STAGE6_H5057_H5058_ALPHA18_COMPILED_NUMERICAL_CLOSURE.bat')
ck('stage6 runner calls noninteractive BUILD_GHA directly','call scripts\\BUILD_GHA.bat' in runner)
ck('stage6 runner does not call interactive root build','call build.bat' not in runner)
launcher=text('RUN_H5057_H5058_NUMERICAL_CLOSURE.bat')
ck('root numerical launcher captures transcript','alpha18-compiled-numerical-closure-run.log' in launcher)
ck('root numerical launcher calls alpha18 stage6 runner','RUN_STAGE6_H5057_H5058_ALPHA18_COMPILED_NUMERICAL_CLOSURE.bat' in launcher)
failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
