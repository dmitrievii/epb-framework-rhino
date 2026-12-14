#!/usr/bin/env python3
from pathlib import Path
import json, re, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok):
    checks.append((name,bool(ok))); print(('PASS' if ok else 'FAIL')+' | '+name)
def txt(rel): return (R/rel).read_text(encoding='utf-8-sig')
prog=txt('tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs')
ps=txt('scripts/RUN_STAGE6_H5057_H5058_ALPHA20_COMPILED_NUMERICAL_CLOSURE.ps1')
launcher=txt('RUN_H5057_H5058_NUMERICAL_CLOSURE.bat')
gh=txt('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
props=txt('Directory.Build.props')
ck('version alpha20','<Version>0.6.0-alpha.20</Version>' in gh)
ck('file version 20','<FileVersion>0.6.0.20</FileVersion>' in gh)
ck('suffix alpha20','<VersionSuffix>alpha.20</VersionSuffix>' in props)
ck('H5057 explicit enumerator call','EnumerateH5057Targets(v.Targets)' in prog)
ck('H5058 explicit enumerator call','EnumerateH5058Targets(v.FinalTargets)' in prog)
ck('H5057 explicit enumerator definition','EnumerateH5057Targets(H5057Targets targets)' in prog)
ck('H5058 explicit enumerator definition','EnumerateH5058Targets(H5058Targets targets)' in prog)
ck('no ambiguous Enumerate call','Enumerate(v.Targets)' not in prog and 'Enumerate(v.FinalTargets)' not in prog)
ck('no duplicate local Enumerate definitions',len(re.findall(r'\bEnumerate\s*\(',prog))==0)
ck('H5058 target typed correctly','H5058Target Target' in prog)
for m in ['QKKM','QRejection','QStaticPump','QRltPump','QRoomFan','QLFc','QKEB']:
    ck('H5058 compare '+m,('target.'+m) in prog)
ck('alpha20 H5057 result','h5057-2-alpha20-production-results.json' in prog)
ck('alpha20 H5058 result','h5058-2-alpha20-production-results.json' in prog)
ck('alpha20 result release','release = "v0.6.0-alpha.20"' in prog)
ck('PowerShell runner alpha20','alpha20-compiled-numerical-closure-run.log' in ps)
ck('launcher alpha20','alpha20-compiled-numerical-closure-run.log' in launcher)
ck('launcher pauses','pause >nul' in launcher)
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha20-acceptance.json'
    ck(str(p.relative_to(R))+' exists',p.is_file())
    if p.is_file():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' release alpha20',d.get('release')=='v0.6.0-alpha.20')
        ck(prefix+' fail closed',d.get('numericallyAccepted')==0 and d.get(key) is False)
failed=[n for n,o in checks if not o]
print(f'checks={len(checks)} failed={len(failed)}')
sys.exit(1 if failed else 0)
