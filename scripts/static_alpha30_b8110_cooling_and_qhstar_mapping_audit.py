from pathlib import Path
import json, hashlib, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
def tree_hash(path):
    h=hashlib.sha256()
    for p in sorted(path.rglob('*')):
        if p.is_file():
            h.update(p.relative_to(path).as_posix().encode()+b'\0'+hashlib.sha256(p.read_bytes()).digest())
    return h.hexdigest()

props=(R/'Directory.Build.props').read_text()
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
demand=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandCalculator.cs').read_text()
dt=(R/'tests/IVANCALC.Eaw.B8110.MonthlyDemand.Tests/Program.cs').read_text()
h=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text()

ck('version alpha30','<VersionSuffix>alpha.30</VersionSuffix>' in props and '<Version>0.6.0-alpha.30</Version>' in gh and '<FileVersion>0.6.0.30</FileVersion>' in gh)
ck('extra qGain>qLoss hard gate removed','if (!(qGain > qLoss))' not in demand)
ck('inverse-gamma cooling gate retained','1.0 / gamma > 2.0' in demand and 'CoolingZeroInverseGammaAbove2' in demand)
ck('explicit validation-candidate balance retained','correction * (qGain - eta * qLoss)' in demand)
ck('gamma=0.5 regression added','Cooling shoulder month executes at inverse gamma equal two' in dt and 'GainLossRatioCooling.January, 0.5' in dt)
ck('inverse-gamma>2 regression retained','Cooling remains zero when inverse gamma is above two' in dt and 'CoolingZeroInverseGammaAbove2' in dt)
ck('monthly demand suite count 27','B 8110 MONTHLY DEMAND TESTS PASS: 27 cases' in dt)
ck('direct NWG V1 cooling regression added','B8110-6-2 NWG V1 reference cooling regression' in h and 'RunB8110NwgV1CoolingRegression' in h)
ck('direct regression reads validation fixture','validation/B8110_6_2_2025/B8110_6_2_NWG_V1.json' in h)
ck('H5057 n50 check added','H5057-2 validation fixture n50 = 0.60 h-1' in h and 'Math.Abs(x - 0.60)' in h)
ck('raw B8110 Qh no longer acceptance key','["QhStar"] = MaxFiniteDelta' not in h)
ck('raw B8110 Qh retained diagnostic','RawB8110Qh_vs_published_QhStar' in h)
ck('H5056 Qh candidate retained diagnostic','H5056HeatingEnergy_vs_published_QhStar' in h)
ck('QhStar mapping explicitly open','PublishedQhStarMapped: false' in h and 'AcceptanceBlocked: true' in h)
ck('H5057 cannot PASS while QhStar mapping open','BLOCKED_QHSTAR_MAPPING' in h and 'FAIL_NORMATIVE_CALC_QHSTAR_MAPPING_OPEN' in h)
ck('H5056 diagnostic snapshot present','sealed record H5056DiagnosticSnapshot' in h and 'HeatingEnergyDemandCandidate' in h and 'RecoverableDhwLosses' in h)
ck('validation input snapshot present','sealed record ValidationInputSnapshot' in h and 'AirChangeRateAt50PascalPerHour' in h)
ck('no duplicate local Snapshot overload','SnapshotB8110(' in h and 'SnapshotH5056(' in h and 'B8110DiagnosticSnapshot? Snapshot(' not in h and 'H5056DiagnosticSnapshot? Snapshot(' not in h)
ck('alpha30 H5057 result filename','h5057-2-alpha30-production-results.json' in h)
ck('alpha30 H5058 result filename','h5058-2-alpha30-production-results.json' in h)
ck('alpha30 release string','release = "v0.6.0-alpha.30"' in h)
ck('alpha29 evidence replay script exists',(R/'scripts/static_alpha30_alpha29_evidence_replay.py').exists())
ck('H5058 source tree unchanged from alpha29',tree_hash(R/'src/IVANCALC.Eaw.Normative.At2025/H5058_1')=='abab30f1bdcc5061387f05e9ce878ea6757c58a31f41c6e4df203be78979e1b0')
ck('H5057 oracle byte-identical alpha29',hashlib.sha256((R/'validation/H5057_2_2025/h5057-2-alpha12-targets.json').read_bytes()).hexdigest()=='d1646f4477905546e8735a18057bc8aaa0f8ff4fffa640ce44a1815775530d61')
ck('H5058 oracle byte-identical alpha29',hashlib.sha256((R/'validation/H5058_2_2025/h5058-2-alpha12-targets.json').read_bytes()).hexdigest()=='a25d78a2f6c751febf6b5502f679421e9b1de57ef5633a21fb4d9284cffccef6')
src='\n'.join(p.read_text(errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle filename in production','h5057-2-alpha12-targets.json' not in src)
ck('no H5058 oracle filename in production','h5058-2-alpha12-targets.json' not in src)
ck('alpha29 user transcript preserved',(R/'artifacts/alpha29-user-compiled-numerical-closure-run.log').exists())
ck('alpha29 user H5057 evidence preserved',(R/'artifacts/h5057-2-alpha29-user-production-results.json').exists())
ck('alpha29 user H5058 evidence preserved',(R/'artifacts/h5058-2-alpha29-user-production-results.json').exists())
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha30-acceptance.json'
    ck(prefix+' alpha30 acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text())
        ck(prefix+' alpha30 fail closed',d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False and d.get('compiledExecutionPerformed') is False)
        ck(prefix+' alpha30 release',d.get('release')=='v0.6.0-alpha.30')
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha30 B8110 cooling/QhStar mapping audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
