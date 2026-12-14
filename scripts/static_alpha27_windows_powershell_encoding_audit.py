from pathlib import Path
import sys
root = Path(__file__).resolve().parents[1]
checks=[]
def ok(name, cond, detail=''):
    checks.append((name, bool(cond), detail))

stage = root/'scripts'/'RUN_STAGE6_H5057_H5058_ALPHA27_COMPILED_NUMERICAL_CLOSURE.ps1'
root_ps1 = root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1'
cmd = root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd'
bat = root/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat'
for p in (stage, root_ps1, cmd, bat):
    ok(f'exists:{p.name}', p.is_file())

for p in (stage, root_ps1):
    b=p.read_bytes()
    ok(f'single-leading-utf8-bom:{p.name}', b.startswith(b'\xef\xbb\xbf') and not b.startswith(b'\xef\xbb\xbf\xef\xbb\xbf'), b[:12].hex())
    ok(f'no-embedded-utf8-bom:{p.name}', b[3:].find(b'\xef\xbb\xbf') < 0)
    payload=b[3:].decode('utf-8')
    ok(f'first-token-cmdletbinding:{p.name}', payload.lstrip('\r\n').startswith('[CmdletBinding()]') if p==stage else True)
    ok(f'crlf:{p.name}', b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
for p in (cmd, bat):
    b=p.read_bytes()
    ok(f'ascii:{p.name}', all(x < 128 for x in b))
    ok(f'no-bom:{p.name}', not b.startswith((b'\xef\xbb\xbf',b'\xff\xfe',b'\xfe\xff')))
    ok(f'crlf:{p.name}', b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
    ok(f'alpha27-stage-reference:{p.name}', b'ALPHA27_COMPILED_NUMERICAL_CLOSURE.ps1' in b)

stage_text=stage.read_bytes()[3:].decode('utf-8')
ok('stage-alpha27-log', 'alpha27-compiled-numerical-closure-run.log' in stage_text)
ok('stage-alpha27-results57', 'h5057-2-alpha27-production-results.json' in stage_text)
ok('stage-alpha27-results58', 'h5058-2-alpha27-production-results.json' in stage_text)
ok('stage-alpha27-acceptance57', 'h5057-2-alpha27-acceptance.json' in stage_text)
ok('stage-alpha27-acceptance58', 'h5058-2-alpha27-acceptance.json' in stage_text)
ok('stage-runs-alpha27-functional-audit', 'static_alpha27_eq108_validation_context_audit.py' in stage_text)
ok('stage-runs-alpha27-encoding-audit', 'static_alpha27_windows_powershell_encoding_audit.py' in stage_text)

props=(root/'Directory.Build.props').read_text(encoding='utf-8')
csproj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
ok('versionsuffix-alpha27','<VersionSuffix>alpha.27</VersionSuffix>' in props)
ok('gha-version-alpha27','<Version>0.6.0-alpha.27</Version>' in csproj)
ok('gha-fileversion-27','<FileVersion>0.6.0.27</FileVersion>' in csproj)
ok('distribution-alpha27','IVANCALC.Eaw-0.6.0-alpha.27-rhino8-net8.gha' in csproj)

passed=sum(x[1] for x in checks)
for name, cond, detail in checks:
    print(('PASS' if cond else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
print(f'alpha27 encoding/release audit: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
