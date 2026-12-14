#!/usr/bin/env python3
from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok): checks.append((name,bool(ok))); print(('PASS' if ok else 'FAIL')+' | '+name)
def txt(rel): return (R/rel).read_text(encoding='utf-8')

gh=txt('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
props=txt('Directory.Build.props')
launcher=txt('RUN_H5057_H5058_NUMERICAL_CLOSURE.bat')
ps=txt('scripts/RUN_STAGE6_H5057_H5058_ALPHA19_COMPILED_NUMERICAL_CLOSURE.ps1')
prog=txt('tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs')
ck('version alpha19','<Version>0.6.0-alpha.19</Version>' in gh)
ck('file version 19','<FileVersion>0.6.0.19</FileVersion>' in gh)
ck('suffix alpha19','<VersionSuffix>alpha.19</VersionSuffix>' in props)
ck('distribution alpha19','IVANCALC.Eaw-0.6.0-alpha.19-rhino8-net8.gha' in gh)
ck('root launcher exists',(R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat').is_file())
ck('PowerShell runner exists',(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA19_COMPILED_NUMERICAL_CLOSURE.ps1').is_file())
ck('launcher creates transcript before PowerShell','>"%RUN_LOG%" echo Launcher entered' in launcher and launcher.index('>"%RUN_LOG%" echo Launcher entered') < launcher.index('powershell.exe'))
ck('launcher always pauses','pause >nul' in launcher)
ck('launcher names transcript','alpha19-compiled-numerical-closure-run.log' in launcher)
ck('PS creates transcript before dotnet','Set-Content -LiteralPath $log' in ps and ps.index('Set-Content -LiteralPath $log') < ps.index('Get-Command dotnet.exe'))
ck('build isolated cmd process',"Invoke-NativeStep -Name 'self-contained Grasshopper build'" in ps and '$cmd' in ps)
ck('compiled env gate',"$env:H5057_H5058_NUMERICAL_CLOSURE = '1'" in ps)
ck('compiled harness invoked','IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj' in ps)
ck('diagnostic failure preserves results','Upload this transcript plus the two production-results JSON files.' in ps)
ck('PowerShell-native promotion','function Promote-Acceptance' in ps and 'ConvertFrom-Json' in ps and 'ConvertTo-Json' in ps)
ck('Python optional','OPTIONAL STATIC AUDITS SKIPPED' in ps)
ck('H5057 alpha19 result filename','h5057-2-alpha19-production-results.json' in prog)
ck('H5058 alpha19 result filename','h5058-2-alpha19-production-results.json' in prog)
ck('result release alpha19','release = "v0.6.0-alpha.19"' in prog)
for rel,key in [('validation/H5057_2_2025/h5057-2-alpha19-acceptance.json','H5057_2NumericallyAccepted'),('validation/H5058_2_2025/h5058-2-alpha19-acceptance.json','H5058_2NumericallyAccepted')]:
    p=R/rel; ck(rel+' exists',p.is_file())
    if p.is_file():
        d=json.loads(p.read_text(encoding='utf-8'))
        ck(rel+' release',d.get('release')=='v0.6.0-alpha.19')
        ck(rel+' fail closed',d.get('numericallyAccepted')==0 and d.get(key) is False)
ck('alpha19 status exists',(R/'ALPHA19_STATUS.md').is_file())
ck('README launcher alpha19','alpha19-compiled-numerical-closure-run.log' in txt('README.md'))
failed=[n for n,o in checks if not o]
print(f'checks={len(checks)} failed={len(failed)}')
sys.exit(1 if failed else 0)
