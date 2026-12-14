from pathlib import Path
import json, re, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
vent=(R/'src/IVANCALC.Eaw.Core/Model/Ventilation.cs').read_text(encoding='utf-8')
prog=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text(encoding='utf-8')
pm=(R/'tests/IVANCALC.Eaw.ProjectModel.Tests/Program.cs').read_text(encoding='utf-8')
ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA23_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8')
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
ck('VentilationDefinition has one JsonConstructor', vent.count('[JsonConstructor]')==2) # AirTightness + Ventilation
# Extract Ventilation JsonConstructor only
vstart=vent.index('[JsonConstructor]', vent.index('public sealed record VentilationDefinition'))
vend=vent.index('    {', vstart)
sig=vent[vstart:vend]
ck('JSON mechanical fraction type is non-nullable double', 'double mechanicalVentilatedVolumeFraction = double.NaN' in sig)
ck('JSON constructor preserves omitted mode default', 'double.IsNaN(mechanicalVentilatedVolumeFraction)' in vent and 'VentilationMode.Mechanical => 1.0' in vent)
ck('source-compatible nullable convenience parameter', 'double? mechanicalVentilatedVolumeFraction = null' in vent)
ck('no IncludeFields workaround', 'IncludeFields' not in (R/'src/IVANCALC.Eaw.Serialization/EawJson.cs').read_text(encoding='utf-8'))
ck('round-trip regression test', 'JSON round-trip preserves ventilation mechanical volume fraction' in pm)
ck('legacy omission regression test', 'Legacy JSON without mechanical volume fraction restores mode-derived default' in pm)
ck('H5057 alpha23 results', 'h5057-2-alpha23-production-results.json' in prog)
ck('H5058 alpha23 results', 'h5058-2-alpha23-production-results.json' in prog)
ck('result release alpha23', 'release = "v0.6.0-alpha.23"' in prog)
ck('PS alpha23 transcript', 'alpha23-compiled-numerical-closure-run.log' in ps)
ck('PS alpha23 result paths', 'h5057-2-alpha23-production-results.json' in ps and 'h5058-2-alpha23-production-results.json' in ps)
ck('PS alpha23 audit path', 'static_alpha23_ventilation_json_contract_audit.py' in ps)
ck('PS success banner alpha23', 'ALPHA.23 COMPILED NUMERICAL CLOSURE PASS' in ps)
ck('version alpha23', '<Version>0.6.0-alpha.23</Version>' in gh)
ck('file version 23', '<FileVersion>0.6.0.23</FileVersion>' in gh)
ck('suffix alpha23', '<VersionSuffix>alpha.23</VersionSuffix>' in props)
for std,prefix in [('H5057_2_2025','h5057-2'),('H5058_2_2025','h5058-2')]:
    p=R/'validation'/std/f'{prefix}-alpha23-acceptance.json'
    ck(prefix+' acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' release alpha23',d.get('release')=='v0.6.0-alpha.23')
        ck(prefix+' fail closed',d.get('numericallyAccepted')==0 and d.get('compiledProductionExecutions')==0)
for name in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    p=R/name
    ck(name+' exists',p.exists())
    if p.exists():
        b=p.read_bytes(); t=b.decode('ascii')
        ck(name+' CRLF', b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
        ck(name+' alpha23', 'alpha23' in t and 'RUN_STAGE6_H5057_H5058_ALPHA23_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS ' if c else 'FAIL ')+n)
print(f'Checks: {len(checks)}, failed: {len(failed)}')
sys.exit(1 if failed else 0)
