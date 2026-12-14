#!/usr/bin/env python3
from pathlib import Path
import hashlib, json, sys, re

root = Path(__file__).resolve().parents[1]
errors=[]; checks=[]
def ok(name, cond, detail=''):
    checks.append((name,cond,detail))
    if not cond: errors.append(f'{name}: {detail}')

def text(rel): return (root/rel).read_text(encoding='utf-8')

# Immutable oracle lock.
oracle=root/'validation/AT2025_IMMUTABLE_ORACLE'
lock=oracle/'ORACLE_LOCK.sha256'
locked=0
if lock.exists():
    for line in lock.read_text().splitlines():
        if not line.strip(): continue
        digest, rel=line.split(maxsplit=1); f=oracle/rel.strip(); locked += 1
        actual=hashlib.sha256(f.read_bytes()).hexdigest() if f.exists() else 'MISSING'
        ok('oracle-lock:'+rel.strip(), actual==digest, f'expected={digest} actual={actual}')
else: errors.append('ORACLE_LOCK.sha256 missing')

# Oracle isolation: immutable target names/paths must not enter production C#.
for f in (root/'src').rglob('*.cs'):
    s=f.read_text(encoding='utf-8',errors='replace')
    banned=['AT2025_IMMUTABLE_ORACLE','oracle-cells.csv','H5056_2_2025/oracle','H5058_2_2025/oracle','H5050_2_2025/oracle']
    hits=[x for x in banned if x in s]
    ok('oracle-isolation:'+str(f.relative_to(root)), not hits, ','.join(hits))

# Monthly time foundation.
policy=text('src/IVANCALC.Eaw.Core/Calculation/MonthlyTimeBasisPolicy.cs')
ok('time-production-source', 'Production = MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours' in policy)
for rel in [
 'src/IVANCALC.Eaw.Core/Calculation/HeatLosses/MonthlyHeatLossContracts.cs',
 'src/IVANCALC.Eaw.Core/Calculation/InternalGains/InternalHeatGainContracts.cs',
 'src/IVANCALC.Eaw.Core/Calculation/Ventilation/VentilationContracts.cs',
 'src/IVANCALC.Eaw.Core/Calculation/Indicators/EnergyIndicatorContracts.cs']:
    s=text(rel); ok('time-default:'+rel, 'At2025MonthlyTimeBasis.Production' in s)
for rel in [
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossCalculator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/InternalGains/B8110InternalHeatGainCalculator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110VentilationConductanceCalculator.cs']:
    ok('time-central-resolver:'+rel, 'At2025MonthlyTime.ResolveHours' in text(rel))

# H5050 reference ventilation: no legacy fixed 0.40 in materializer and Eq9 resolver is used.
mat=text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs')
resolver=text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ReferenceVentilationResolver.cs')
refconv=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceVentilationConventions.cs')
ok('h5050-no-legacy-040', 'ReferenceVentilationAirChangeRatePerHour = 0.40' not in mat)
ok('h5050-resolver-used', 'H5050ReferenceVentilationResolver.Resolve' in mat)
ok('h5050-eq9-volume', 'ReferenceVentilationConductance(nLRef, projectZone.ConditionedGrossFloorAreaSquareMetres)' in resolver and 'ReferenceEffectiveAirVolumeCubicMetres' in resolver and 'ReferenceRoomHeightMetres = 2.6' in refconv and 'EffectiveVolumeFactor = 0.8' in refconv)
ok('h5050-profile-route', 'ResolveReferenceUsageProfile' in resolver and 'WG_3_9' in refconv and 'WG_10_PLUS' in refconv and '<= 1000.0' in refconv)
ok('h5050-reference-removes-infiltration', 'InfiltrationAirChangeRatePerHour = 0.0' in resolver and 'InfiltrationConductance = MonthlyValues<ThermalConductanceWattsPerKelvin>.Zero' in resolver)
ok('h5050-reference-trace', 'H5050_EQ9_REFERENCE_VENTILATION' in resolver and 'OENORM_H_5050-1' in resolver)
ok('h5050-reference-compiled-contract', 'ResolveReferenceUsageProfile(1000.0)' in text('tests/IVANCALC.Eaw.Core.ContractTests/Program.cs') and 'ReferenceEffectiveAirVolumeCubicMetres(1000.0)' in text('tests/IVANCALC.Eaw.Core.ContractTests/Program.cs') and 'HygienicAirChangePerHour, 0.38' in text('tests/IVANCALC.Eaw.Core.ContractTests/Program.cs'))

# Explicit scenario identity.
contracts=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs')
identity=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioIdentity.cs')
ok('h5050-state-identity', 'StateIdentity => H5050ScenarioIdentity.Describe(Scenario)' in contracts and identity.count('H5050ScenarioKind.') >= 6)
ok('h5050-gain-conflicts-remain-explicit', 'GainStateSourceResolved' in text('src/IVANCALC.Eaw.Core/Calculation/At2025FoundationContracts.cs') and 'AT25-H50-001' in identity and 'AT25-H50-002' in identity and identity.count(', false,') >= 4)

# H5056 heating-period contract.
period=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingPeriodCalculator.cs')
period_eq=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingPeriodEquations.cs')
ok('h5056-dheiz-calendar', 'dHeiz = isHeatingMonth ? B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[m] : 0.0' in period)
ok('h5056-gamma-limit', 'Equation60GammaLimit' in period_eq and 'return (numericalParameterA + 1.0) / numericalParameterA' in period_eq)
ok('h5056-fh-eq62', '0.5 * (gammaLimit - gamma1) / denominator' in period_eq)
ok('h5056-fh-eq63', '0.5 + 0.5 * (gammaLimit - currentGamma) / denominator' in period_eq)
ok('h5056-production-uses-pure-helper', 'H5056HeatingPeriodEquations.Equations62And63' in period)
ok('h5056-theta-remains-open', 'HeatingBoundaryTemperatureCelsius: null' in period and 'HeatingBoundarySourceClosed: false' in period)
ok('h5056-fail-visible-edge', 'EAW-H5056-PERIOD-009' in period and 'EdgePolicyId' in period)
contract_tests=text('tests/IVANCALC.Eaw.Core.ContractTests/Program.cs')
ok('h5056-compiled-contract-eq60', 'H 5056 Eq.60 heating-limit ratio is explicit' in contract_tests and 'Equation60GammaLimit(2.0)' in contract_tests)
ok('h5056-compiled-contract-eq62-63', 'H 5056 Eq.62-63 heating fraction separates dHeiz from fH' in contract_tests and '0.75' in contract_tests)

# Typed cross-standard energy boundaries.
foundation=text('src/IVANCALC.Eaw.Core/Calculation/At2025FoundationContracts.cs')
transfer=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057CrossStandardTransfers.cs')
coupling=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs')
for token in ['UsefulEnergyLevel','FinalEnergyLevel','AuxiliaryElectricityLevel','OnSiteGenerationLevel','RecoverableLossEnergyLevel']:
    ok('energy-level:'+token, token in foundation)
ok('h5057-h5056-air-heating-typed-boundary', 'HeatingConditioningToH5056' in coupling and 'QH,RLT,SO' in coupling and 'Eq.178' in coupling and 'UsefulHeatingConditioning' in transfer)
ok('h5057-no-air-heating-demand-injection', 'ApplyUsefulHeatingToDemand' not in coupling and 'ApplyUsefulHeatingToDemand' not in text('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs') and 'ApplyUsefulHeatingToDemand' not in mat)
ok('h5057-fan-eq244-auxiliary', 'AuxiliaryEnergyHeating' in coupling and 'HeatingEnergyDemandKilowattHours = qheb' in coupling and 'Eq.(244)' in coupling)
ok('h5057-humidification-level-only', 'QSt,RLT' in transfer and 'final-energy conversion and Eq.(258) auxiliary remain fail-visible' in coupling)

# Governance claims are downgraded.
h56cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
h58cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs')
h50cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050NormativeCoverage.cs')
ok('h5056-no-source-overclaim', 'IsExecutableSourceSurfaceClosed => false' in h56cov)
ok('h5058-no-source-overclaim', 'IsFullSourceSurfaceClosed => false' in h58cov)
ok('h5050-no-source-overclaim', '"H5050-7.2", "H 5050-1 section 7.2", true, false' in h50cov)

# Phase profile and version.
profile_path=root/'specification/AT2025_RECONCILED_INTERPRETATION_PROFILE_v1_1_PHASE1.json'
try:
    prof=json.loads(profile_path.read_text())
    ok('phase1-profile-version',prof.get('version')=='1.1-phase1')
    ok('phase1-profile-status',prof.get('status')=='FOUNDATIONS_AND_CROSS_STANDARD_CONTRACTS')
    ok('phase1-profile-implemented',set(['AT25-X-001','AT25-X-002','AT25-X-003']).issubset(set(prof.get('phase1',{}).get('implementedDecisionIds',[]))))
    ok('phase1-profile-partial',set(['AT25-X-004','AT25-VAL-003']).issubset(set(prof.get('phase1',{}).get('partiallyImplementedDecisionIds',[]))))
except Exception as e: errors.append('phase1-profile: '+str(e))
props=text('Directory.Build.props'); ok('phase1-version-suffix','<VersionSuffix>alpha.34-phase1</VersionSuffix>' in props)

# Lightweight source hygiene.
for f in (root/'src').rglob('*.cs'):
    s=f.read_text(encoding='utf-8',errors='replace')
    ok('no-conflict-marker:'+str(f.relative_to(root)), not any(x in s for x in ['<<<<<<<','=======\n>>>>>>>','>>>>>>>']))

passed=sum(1 for _,c,_ in checks if c)
print(f'PHASE1 FOUNDATIONS STATIC VERIFY: {passed}/{len(checks)} checks PASS; oracle locked files={locked}')
if errors:
    print('FAILURES:')
    for e in errors: print(' -',e)
    sys.exit(1)
print('PASS')
