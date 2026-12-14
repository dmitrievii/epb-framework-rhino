from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
cmd=R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd'
bat=R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat'
psroot=R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1'
ps=R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA21_COMPILED_NUMERICAL_CLOSURE.ps1'
prog=R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs'
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
for p in (cmd,bat,psroot,ps,prog): ck(p.name+' exists',p.exists())
for p in (cmd,bat):
    b=p.read_bytes()
    ck(p.suffix+' CRLF',b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
    ck(p.suffix+' ASCII',all(x<128 for x in b))
    t=b.decode('ascii')
    ck(p.suffix+' precreates transcript','echo Launcher entered' in t and 'alpha21-compiled-numerical-closure-run.log' in t)
    ck(p.suffix+' unconditional pause','pause >nul' in t)
    ck(p.suffix+' alpha21 PS runner','RUN_STAGE6_H5057_H5058_ALPHA21_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
pt=ps.read_text(encoding='utf-8')
ck('PS alpha21 transcript','alpha21-compiled-numerical-closure-run.log' in pt)
ck('PS success banner alpha21','ALPHA.21 COMPILED NUMERICAL CLOSURE PASS' in pt)
ck('no stale alpha19 success banner','ALPHA.19 COMPILED NUMERICAL CLOSURE PASS' not in pt)
ck('correct optional alpha21 audit','static_alpha21_windows_launcher_audit.py' in pt and 'static_alpha21_harness_audit.py' not in pt)
rootps=psroot.read_text(encoding='utf-8-sig')
ck('root PS uses child process','Start-Process' in rootps and '-Wait' in rootps and '-PassThru' in rootps)
ck('root PS final prompt','Read-Host "Press Enter to close"' in rootps)
pr=prog.read_text(encoding='utf-8')
ck('H5057 distinct enumerator','EnumerateH5057Targets' in pr)
ck('H5058 distinct enumerator','EnumerateH5058Targets' in pr)
ck('no overloaded local Enumerate','static IEnumerable<(string Climate, H5057Target Target)> Enumerate(' not in pr and 'static IEnumerable<(string Climate, H5058Target Target)> Enumerate(' not in pr)
ck('alpha21 H5057 results','h5057-2-alpha21-production-results.json' in pr)
ck('alpha21 H5058 results','h5058-2-alpha21-production-results.json' in pr)
ck('alpha21 result release','release = "v0.6.0-alpha.21"' in pr)
ck('version alpha21','<Version>0.6.0-alpha.21</Version>' in gh)
ck('file version 21','<FileVersion>0.6.0.21</FileVersion>' in gh)
ck('suffix alpha21','<VersionSuffix>alpha.21</VersionSuffix>' in props)
for std,prefix in [('H5057_2_2025','h5057-2'),('H5058_2_2025','h5058-2')]:
    p=R/'validation'/std/f'{prefix}-alpha21-acceptance.json'
    ck(prefix+' acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' release alpha21',d.get('release')=='v0.6.0-alpha.21')
        ck(prefix+' fail closed',d.get('numericallyAccepted')==0)
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS ' if c else 'FAIL ')+n)
print(f'Checks: {len(checks)}, failed: {len(failed)}')
sys.exit(1 if failed else 0)
