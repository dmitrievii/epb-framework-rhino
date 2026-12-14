from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text()
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
h57=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs').read_text()
harness=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text()
runner=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA29_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
ck('version alpha29','<VersionSuffix>alpha.29</VersionSuffix>' in props and '<Version>0.6.0-alpha.29</Version>' in gh and '<FileVersion>0.6.0.29</FileVersion>' in gh)
ck('H5057 fan heating uses tRLT,d','var hHours=dailyRlt*heatingUsageDays;' in h57)
ck('H5057 fan cooling uses tRLT,d','var cHours=dailyRlt*coolingUsageDays;' in h57)
ck('heating period remains production-derived','building.HeatingDemand[m]>1e-12?usageDays:0.0' in h57)
ck('cooling period remains production-derived','building.CoolingDemand[m]>1e-12?usageDays:0.0' in h57)
ck('no oracle seasonal mask in H5057 source','alpha12-targets' not in h57 and 'expected' not in h57.lower())
ck('process heating shares relevant days','ApplyOperatingTime(h12,dailyRlt,heatingUsageDays' in h57)
ck('process cooling shares relevant days','ApplyOperatingTime(c12,dailyRlt,coolingUsageDays' in h57)
ck('humidification shares heating days','ApplyOperatingTime(row.SteamHumidificationWhPerCubicMetrePerHour,dailyRlt,heatingUsageDays' in h57)
for field in ['HeatTransferHeating','HeatTransferCooling','HeatGainsHeating','HeatGainsCooling','GainLossRatioHeating','GainLossRatioCooling','NumericalParameterHeating','NumericalParameterCooling','UtilizationFactorHeating','UtilizationFactorCooling','CoolingCorrectionFactor','HeatingDemand','CoolingDemand','HeatingBranchByMonth','CoolingBranchByMonth']:
    ck('B8110 snapshot '+field, field in harness)
ck('snapshot attached H5057','Snapshot(md)' in harness)
ck('snapshot type present','sealed record B8110DiagnosticSnapshot' in harness)
ck('harness result alpha29','h5057-2-alpha29-production-results.json' in harness and 'h5058-2-alpha29-production-results.json' in harness)
ck('harness release alpha29','release = "v0.6.0-alpha.29"' in harness)
ck('runner alpha29 evidence paths','alpha29-compiled-numerical-closure-run.log' in runner and 'h5057-2-alpha29-production-results.json' in runner and 'h5058-2-alpha29-production-results.json' in runner)
ck('runner calls alpha29 focused audit','static_alpha29_h5057_period_and_b8110_diagnostic_audit.py' in runner)
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha29-acceptance.json'; ck(prefix+' alpha29 acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text())
        ck(prefix+' alpha29 fail closed',d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False and d.get('compiledExecutionPerformed') is False)
        ck(prefix+' alpha29 release',d.get('release')=='v0.6.0-alpha.29')
src='\n'.join(p.read_text(errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle filename in production','h5057-2-alpha12-targets.json' not in src)
ck('no H5058 oracle filename in production','h5058-2-alpha12-targets.json' not in src)
ck('alpha28 user transcript preserved',(R/'artifacts/alpha28-user-compiled-numerical-closure-run.log').exists())
ck('alpha28 user H5057 evidence preserved',(R/'artifacts/h5057-2-alpha28-user-production-results.json').exists())
ck('alpha28 user H5058 evidence preserved',(R/'artifacts/h5058-2-alpha28-user-production-results.json').exists())
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha29 H5057 period/B8110 diagnostic audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
