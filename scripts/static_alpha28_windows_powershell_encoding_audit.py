from pathlib import Path
import sys
root = Path(__file__).resolve().parents[1]
checks=[]
def ok(name, cond, detail=''): checks.append((name, bool(cond), detail))
stage=root/'scripts'/'RUN_STAGE6_H5057_H5058_ALPHA28_COMPILED_NUMERICAL_CLOSURE.ps1'
root_ps1=root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1'
cmd=root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd'
bat=root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat'
for p in (stage,root_ps1,cmd,bat): ok(f'exists:{p.name}',p.is_file())
for p in (stage,root_ps1):
    b=p.read_bytes()
    ok(f'single-leading-utf8-bom:{p.name}',b.startswith(b'\xef\xbb\xbf') and not b.startswith(b'\xef\xbb\xbf\xef\xbb\xbf'),b[:12].hex())
    ok(f'no-embedded-utf8-bom:{p.name}',b[3:].find(b'\xef\xbb\xbf')<0)
    payload=b[3:].decode('utf-8')
    ok(f'first-token-cmdletbinding:{p.name}',payload.lstrip('\r\n').startswith('[CmdletBinding()]') if p==stage else True)
    ok(f'crlf:{p.name}',b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
for p in (cmd,bat):
    b=p.read_bytes()
    ok(f'ascii:{p.name}',all(x<128 for x in b))
    ok(f'no-bom:{p.name}',not b.startswith((b'\xef\xbb\xbf',b'\xff\xfe',b'\xfe\xff')))
    ok(f'crlf:{p.name}',b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
    ok(f'alpha28-stage-reference:{p.name}',b'ALPHA28_COMPILED_NUMERICAL_CLOSURE.ps1' in b)
st=stage.read_bytes()[3:].decode('utf-8')
ok('stage-alpha28-log','alpha28-compiled-numerical-closure-run.log' in st)
ok('stage-alpha28-results57','h5057-2-alpha28-production-results.json' in st)
ok('stage-alpha28-results58','h5058-2-alpha28-production-results.json' in st)
ok('stage-alpha28-acceptance57','h5057-2-alpha28-acceptance.json' in st)
ok('stage-alpha28-acceptance58','h5058-2-alpha28-acceptance.json' in st)
ok('stage-runs-alpha28-functional-audit','static_alpha28_h5057_volume_le_audit.py' in st)
ok('stage-runs-alpha28-encoding-audit','static_alpha28_windows_powershell_encoding_audit.py' in st)
props=(root/'Directory.Build.props').read_text()
cs=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
ok('versionsuffix-alpha28','<VersionSuffix>alpha.28</VersionSuffix>' in props)
ok('gha-version-alpha28','<Version>0.6.0-alpha.28</Version>' in cs)
ok('gha-fileversion-28','<FileVersion>0.6.0.28</FileVersion>' in cs)
ok('distribution-alpha28','IVANCALC.Eaw-0.6.0-alpha.28-rhino8-net8.gha' in cs)
for p in root.rglob('*.ps1'):
    b=p.read_bytes()
    ok('no-double-bom-any-ps1:'+str(p.relative_to(root)),not b.startswith(b'\xef\xbb\xbf\xef\xbb\xbf'))
passed=sum(c for _,c,_ in checks)
for n,c,d in checks: print(('PASS' if c else 'FAIL')+' | '+n+((' | '+d) if d else ''))
print(f'alpha28 encoding/release audit: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
