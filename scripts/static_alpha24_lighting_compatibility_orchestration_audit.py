from pathlib import Path
import json, sys, hashlib
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
orch=(R/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
prog=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text(encoding='utf-8')
ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA24_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8')
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')

ck('alpha24 suffix', '<VersionSuffix>alpha.24</VersionSuffix>' in props)
ck('alpha24 GHA version', '<Version>0.6.0-alpha.24</Version>' in gh)
ck('alpha24 file version', '<FileVersion>0.6.0.24</FileVersion>' in gh)
ck('alpha24 informational version', '0.6.0-alpha.24+OIB-RL6-2025' in gh)
ck('alpha24 distribution GHA name', 'IVANCALC.Eaw-0.6.0-alpha.24-rhino8-net8.gha' in gh)
ck('legacy monthly lighting compatibility helper exists', 'HasPreparedMonthlyLightingCoverage' in orch)
ck('legacy compatibility uses ExternalBalanceTransfers', 'request.PreBalanceTransfers.ExternalBalanceTransfers' in orch)
ck('legacy compatibility branch status is explicit', 'prepared monthly lighting-gain compatibility transfers' in orch)
ck('compatibility requires source identifier', 'string.IsNullOrWhiteSpace(row.SourceId)' in orch)
ck('compatibility rejects non-finite lighting', 'lighting.Any(x => !double.IsFinite(x) || x < 0.0)' in orch)
ck('compatibility requires positive lighting evidence', '!lighting.Any(x => x > 1e-12)' in orch)
ck('typed lighting suppresses stale monthly gains', 'WithoutLegacyLightingGains' in orch)
ck('suppression clears only LightingHeatGains', 'x with { LightingHeatGains = MonthlyValues<EnergyKWh>.Zero }' in orch)
ck('DHW value is not overwritten in suppression helper', 'RecoverableDomesticHotWaterLosses =' not in orch[orch.index('private static ExternalBalanceTransfers WithoutLegacyLightingGains'):orch.index('private static EawPreBalanceTransfers? ResolveH5056PreBalanceTransfers')])
ck('H5056 still preserves incoming lighting transfer', 'var lighting = existing.TryGetValue(zone.ZoneId, out var old)' in orch and 'old.LightingHeatGains' in orch)
ck('harness emits detailed outcome diagnostics', 'DescribeOutcome(EawOrchestrationResult r)' in prog)
ck('harness reports orchestration stage', 'stage={r.Stage}' in prog)
ck('harness reports H5057 counts', 'H5057Zones={r.H5057Rlt?.Zones.Count ?? -1}' in prog)
ck('harness reports monthly demand count', 'monthlyDemandZones={r.MonthlyDemand?.Zones.Count ?? -1}' in prog)
ck('harness reports module statuses', 'modules=[' in prog and 'r.ModuleStatuses.Values' in prog)
ck('harness reports error diagnostics', 'r.Diagnostics' in prog and 'DiagnosticSeverity.Error' in prog)
ck('H5057 result name alpha24', 'h5057-2-alpha24-production-results.json' in prog)
ck('H5058 result name alpha24', 'h5058-2-alpha24-production-results.json' in prog)
ck('harness release alpha24', 'release = "v0.6.0-alpha.24"' in prog)
ck('runner transcript alpha24', 'alpha24-compiled-numerical-closure-run.log' in ps)
ck('runner H5057 alpha24 result path', 'h5057-2-alpha24-production-results.json' in ps)
ck('runner H5058 alpha24 result path', 'h5058-2-alpha24-production-results.json' in ps)
ck('runner alpha24 acceptance path', 'h5057-2-alpha24-acceptance.json' in ps and 'h5058-2-alpha24-acceptance.json' in ps)
ck('runner current static audit path', 'static_alpha24_lighting_compatibility_orchestration_audit.py' in ps)
ck('runner success banner alpha24', 'ALPHA.24 COMPILED NUMERICAL CLOSURE PASS' in ps)

for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha24-acceptance.json'
    ck(prefix+' alpha24 acceptance exists', p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' alpha24 release', d.get('release')=='v0.6.0-alpha.24')
        ck(prefix+' fail closed', d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False)

for name in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    p=R/name
    ck(name+' exists', p.exists())
    if p.exists():
        b=p.read_bytes(); t=b.decode('ascii')
        ck(name+' strict CRLF', b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
        ck(name+' calls alpha24 stage runner', 'RUN_STAGE6_H5057_H5058_ALPHA24_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
        ck(name+' alpha24 transcript', 'alpha24-compiled-numerical-closure-run.log' in t)

fixture=R/'validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/heating-1.json'
ck('NWG V1 fixture exists', fixture.exists())
if fixture.exists():
    d=json.loads(fixture.read_text(encoding='utf-8'))
    ck('fixture non-residential', d['regulatoryContext']['buildingCategory']=='nonResidentialBuilding')
    transfers=d['externalBalanceTransfers']['zoneTransfers']
    ck('fixture has one prepared transfer', len(transfers)==1)
    if transfers:
        vals=list(transfers[0]['lightingHeatGains'].values())
        ck('fixture monthly lighting finite nonnegative', len(vals)==12 and all(isinstance(x,(int,float)) and x>=0 for x in vals))
        ck('fixture monthly lighting positive', any(x>1e-12 for x in vals))
        ck('fixture lighting source identified', bool(transfers[0].get('sourceId')))

# Guard against validation oracle leakage into production source.
src_text='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle filename in production source', 'h5057-2-alpha12-targets.json' not in src_text)
ck('no H5058 oracle filename in production source', 'h5058-2-alpha12-targets.json' not in src_text)
ck('no alpha24 validation result filename in production source', 'alpha24-production-results.json' not in src_text)

# H5057/H5058 normative implementation should be byte-identical to alpha23 baseline directory.
base=R.parent/'IVANCALC_Eaw_v0_6_0_alpha_23_ventilation_json_contract_fix'
def tree_hash(path):
    h=hashlib.sha256()
    for p in sorted(path.rglob('*.cs')):
        h.update(str(p.relative_to(path)).encode()); h.update(p.read_bytes())
    return h.hexdigest()
if base.exists():
    for rel in ['src/IVANCALC.Eaw.Normative.At2025/H5057_1','src/IVANCALC.Eaw.Normative.At2025/H5058_1']:
        ck(rel+' unchanged from alpha23', tree_hash(R/rel)==tree_hash(base/rel))
else:
    ck('alpha23 baseline available for normative hash comparison', False)

failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS ' if c else 'FAIL ')+n)
print(f'Checks: {len(checks)}, failed: {len(failed)}')
sys.exit(1 if failed else 0)
