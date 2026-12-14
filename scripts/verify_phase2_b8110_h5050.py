#!/usr/bin/env python3
from pathlib import Path
import hashlib, json, sys, re, os
root=Path(__file__).resolve().parents[1]
errors=[]; checks=[]
def ok(name,cond,detail=''):
    checks.append((name,bool(cond),detail))
    if not cond: errors.append(f'{name}: {detail}')
def text(rel): return (root/rel).read_text(encoding='utf-8',errors='replace')

# Phase0 immutable oracle lock and isolation.
oracle=root/'validation/AT2025_IMMUTABLE_ORACLE'; lock=oracle/'ORACLE_LOCK.sha256'; locked=0
for line in lock.read_text().splitlines():
    if not line.strip(): continue
    digest, rel=line.split(maxsplit=1); rel=rel.strip(); f=oracle/rel; locked+=1
    actual=hashlib.sha256(f.read_bytes()).hexdigest() if f.exists() else 'MISSING'
    ok('oracle-lock:'+rel, actual==digest, f'expected={digest} actual={actual}')
for f in (root/'src').rglob('*.cs'):
    s=f.read_text(encoding='utf-8',errors='replace')
    hits=[x for x in ['AT2025_IMMUTABLE_ORACLE','oracle-cells.csv','H5056_2_2025/oracle','H5058_2_2025/oracle','H5050_2_2025/oracle'] if x in s]
    ok('oracle-isolation:'+str(f.relative_to(root)),not hits,','.join(hits))
    ok('no-conflict-marker:'+str(f.relative_to(root)),not any(x in s for x in ['<<<<<<<','>>>>>>>']))

# Lightweight brace closure is restricted to Phase-2 changed production files; legacy Grasshopper
# interpolated-string syntax is not parsed by this lexical checker.
phase2_changed = [
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EquationKernel.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050FinalEnergyCalculator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/OibRl6_2025Requirements.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceDemandConventions.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceVentilationCalculator.cs',
 'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ReferenceVentilationResolver.cs',
 'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs',
 'tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs'
]
for rel in phase2_changed:
    s=text(rel); t=re.sub(r'//.*','',s); t=re.sub(r'/\*.*?\*/','',t,flags=re.S); t=re.sub(r'@?"(?:""|\\.|[^"\\])*"','""',t)
    ok('brace-balance:'+rel,t.count('{')==t.count('}'),f"open={t.count('{')} close={t.count('}')}")

# Phase 2.2 Part1/Part2 reconciliation: complete official corpus resolves common monthly t to calendar duration.
time=text('src/IVANCALC.Eaw.Core/Calculation/MonthlyTimeBasisPolicy.cs')
ok('time-part2-policy','Production = MonthlyTimeBasisPolicy.CalendarMonthHours' in time)

# H5050 reference-demand conventions.
conv=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceDemandConventions.cs')
ok('h5050-7.2.7-boundary','grossFloorAreaSquareMetres < 1000.0' in conv and 'WG_3_9' in conv and 'WG_10_PLUS' in conv)
ok('h5050-reference-shading','return grossFloorAreaSquareMetres < 1000.0 ? 0.50 : 0.40' in conv)
ok('h5050-two-height-factors','ReferenceStoreyHeightMetres / MeanStoreyHeightMetres' in conv and 'MeanStoreyHeightMetres(grossFloorAreaSquareMetres, conditionedGrossVolumeCubicMetres) / ReferenceStoreyHeightMetres' in conv)
ok('h5050-residential-analogue-view','BuildingCategory.MultiFamilyHouse' in conv and 'LightingHeatGains = MonthlyValues<EnergyKWh>.Zero' in conv and 'RecoverableDomesticHotWaterLosses = MonthlyValues<EnergyKWh>.Zero' in conv)

# Eq9 remains separate and exact-1000 inconsistency is intentional.
refconv=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceVentilationConventions.cs')
ok('h5050-eq9-distinct-boundary','conditionedGrossFloorAreaSquareMetres <= 1000.0' in refconv)
refcalc=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceVentilationCalculator.cs')
ok('h5050-eq9-standard-volume','ReferenceEffectiveAirVolumeCubicMetres' in refcalc and 'ReferenceVentilationConductance(nLRef, projectZone.ConditionedGrossFloorAreaSquareMetres)' in refcalc)
ok('h5050-eq9-removes-real-system','InfiltrationAirChangeRatePerHour = 0.0' in refcalc and 'MechanicalAirChangeRatesHeating = MonthlyValues<AirChangeRatePerHour>.Zero' in refcalc)

# BGF normalization, not BF.
contracts=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs')
sc=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs')
mat=text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs')
ok('h5050-contract-bgf','double GrossFloorAreaSquareMetres' in contracts)
ok('h5050-scenario-bgf','var area = input.GrossFloorAreaSquareMetres' in sc)
ok('h5050-materializer-bgf','project.Building.ConditionedGrossFloorAreaSquareMetres, sourceClosed' in mat)
ok('h5050-eq10-bgf','demand.AnnualHeatingDemandKilowattHours / Math.Max(1e-12, project.Building.ConditionedGrossFloorAreaSquareMetres)' in mat)

# Eq10 one fixed-point path, fail visible.
eq=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EquationKernel.cs')
ok('h5050-eq10-evidence','H5050TransmissionIterationResult SolveMaximumTransmissionConductance' in eq and 'Maximum Eq.(10) iteration count reached' in eq)
ok('h5050-eq10-printed-ratio','targetAnnualHeatingDemand / achieved - 1.0' in eq and 'lt / denominator' in eq)
ok('h5050-no-silent-clamp','No clamp is applied silently' in eq)
ok('h5050-old-bisection-removed','var lo = 0.05' not in mat and 'SolveMaximumTransmissionScale' not in mat)

# Foundational state/result separation and cooling compliance.
ok('h5050-building-demand-state','H5050BuildingDemandStateResult' in contracts and 'RawHeatingDemand' in contracts and 'H5050ReferenceHeatingDemandKilowattHoursPerSquareMetreYear' in contracts)
ok('h5050-raw-vs-normalized','rawHwb * demandView.ComputedReferenceHeatingDemandHeightFactor' in mat)
ok('h5050-cooling-not-hardcoded','hOk, true, fOk' not in mat and 'coolingOk' in mat and 'ExternalCoolingDemandKilowattHoursPerCubicMetreYear' in mat)

# B8110 validation executor now materializes H5050 ref state and preserves raw oracle value.
exe=text('tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs')
ok('executor-recognizes-fall2','scenarioId, "Qh_ref_RK"' in exe)
ok('executor-reference-view','H5050ReferenceDemandConventions.CreateReferenceDemandView' in exe)
ok('executor-reference-eq9','H5050ReferenceVentilationCalculator.Resolve' in exe)
ok('executor-raw-vs-h5050','rawHwbKWhPerM2A = hwb' in exe and 'h5050NormalizedReferenceHwbKWhPerM2A = h5050ReferenceHwb' in exe)
ok('executor-reconciled-time-default','ReadPolicy(p, "ANOM-010.t", "CalendarMonthHours")' in exe)

# Annex C: literal source retained; impossible centroid trial absent.
ann=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/Climate/B8110_5SemiSyntheticTemperatureCalculator.cs')
ok('annexc-literal-day15','(dayOfMonth - 15.0) * monthlySlopeKelvinPerDay' in ann)
ok('annexc-literal-cyclic','CalendarDaysPerMonth[i] - 15.0' in ann and 'a[i, next] += 15.0' in ann)
ok('annexc-no-discrete-centroid-trial','DiscreteMeanDay' not in ann and 'MeanPreservingInterpretationId' not in ann)

# Contract tests pin new distinctions.
tests=text('tests/IVANCALC.Eaw.Core.ContractTests/Program.cs')
for phrase in ['H 5050 §7.2.7 NWG reference-profile boundary is separate from Eq.9 boundary','H 5050 NWG height transforms are inverse and quantity-specific','H 5050 Eq.10 solver is fail-visible and carries convergence evidence','H 5050 scenario indicators normalize by conditioned BGF']:
    ok('contract:'+phrase,phrase in tests)

# H5050 source closure remains fail-closed.
cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050NormativeCoverage.cs')
ok('h5050-source-closure-stays-open','"H5050-7.2", "H 5050-1 section 7.2", true, false' in cov and '"H5050-7.4", "H 5050-1 section 7.4", true, false' in cov)

# Phase2 policy/profile.
policy=json.loads((root/'validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json').read_text())
ok('policy-time',policy.get('ANOM-010.t')=='CalendarMonthHours')
ok('policy-cooling',policy.get('ANOM-009.cooling')=='Iso52016Reconciled')
prof=json.loads((root/'specification/AT2025_RECONCILED_INTERPRETATION_PROFILE_v1_4_PHASE2_2.json').read_text())
ok('phase2-profile-version',prof.get('version')=='1.4-phase2.2')
dmap={d['id']:d for d in prof.get('decisions',[])}
ok('annexc-reclassified-open',dmap.get('AT25-B5-003',{}).get('classification')=='ExplicitlyOpen' and not dmap.get('AT25-B5-003',{}).get('productionEligible',True))
ok('h5050-ref-implemented',dmap.get('AT25-H50-001',{}).get('implementationStatus') in {'PHASE2_IMPLEMENTED_FOUNDATIONAL','PHASE2_2_COMPILED_AND_NUMERICALLY_RESOLVED'})
ok('h5050-bgf-decision','AT25-H50-010' in dmap)
expected_suffix=os.environ.get('EXPECTED_VERSION_SUFFIX','alpha.36-phase2.2')
ok('phase2-version-suffix',f'<VersionSuffix>{expected_suffix}</VersionSuffix>' in text('Directory.Build.props'),f'expected={expected_suffix}')

# Phase 2.2 compiled-divergence repairs.
heatloss_contracts=text('src/IVANCALC.Eaw.Core/Calculation/HeatLosses/MonthlyHeatLossContracts.cs')
heatloss_calc=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossCalculator.cs')
extcalc=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs')
ok('eq108-explicit-natural-infiltration-contract','AddExplicitInfiltration' in heatloss_contracts)
ok('eq108-explicit-natural-infiltration-applied','explicitNaturalInfiltration ? infiltrationCooling[month] : 0.0' in heatloss_calc)
ok('eq108-calculator-selects-explicit-infiltration','NaturalModeInfiltrationPolicy.AddExplicitInfiltration' in extcalc)
ok('eq108-profile-decision',dmap.get('AT25-B6-015',{}).get('classification')=='SourceResolved' and dmap.get('AT25-B6-015',{}).get('productionEligible') is True)
ok('time-profile-part2resolved',dmap.get('AT25-X-001',{}).get('classification')=='Part2Resolved')
ok('n50-profile-validation-only',dmap.get('AT25-B62-VAL-N50-001',{}).get('classification')=='Part2Resolved' and not dmap.get('AT25-B62-VAL-N50-001',{}).get('productionEligible',True))
exec_manifest=json.loads((root/'validation/B8110_6_2_2025/execution/execution-manifest.json').read_text())
assumptions={a.get('id'):a for a in exec_manifest.get('executionAssumptions',[])}
ok('n50-manifest-resolved',assumptions.get('AT25-B62-VAL-N50-001',{}).get('status')=='PART2_RESOLVED_VALIDATION_ONLY')
n50_named=[]
for pf in (root/'validation/B8110_6_2_2025/execution/projects').rglob('heating-*.json'):
    pd=json.loads(pf.read_text())
    for ad in pd.get('airTightnessDefinitions',[]):
        note=ad.get('provenance',{}).get('note','')
        if 'AT25-B62-VAL-N50-001' in note:
            n50_named.append((pf,ad.get('airChangeRateAt50PascalPerHour')))
ok('n50-nine-validation-states',len(n50_named)==9,str(len(n50_named)))
ok('n50-nine-all-0.60',all(abs(float(v)-0.60)<1e-12 for _,v in n50_named),str([v for _,v in n50_named]))

# B8110 official corpus cardinality and raw-vs-height arithmetic proof.
manifest=json.loads((root/'validation/B8110_6_2_2025/manifest.json').read_text())
# Count expected cells directly from eight fixtures.
monthly=annual=heatcases=cooling=external=0
for f in sorted((root/'validation/B8110_6_2_2025').glob('B8110_6_2_*.json')):
    d=json.loads(f.read_text()); e=d['expected']; hc=e.get('heatingCases',[]); heatcases+=len(hc); annual+=len(hc); monthly+=12*len(hc)
    if e.get('coolingDemand'):
        cooling+=1; annual+=1; monthly+=12
    for x in e.get('externalCoolingDemand',[]):
        external+=1; annual+=1; monthly+=12
ok('b8110-heatcases',heatcases==32,str(heatcases))
ok('b8110-coolingcases',cooling==2,str(cooling))
ok('b8110-externalcases',external==4,str(external))
ok('b8110-monthly-cardinality',monthly==456,str(monthly))
ok('b8110-annual-cardinality',annual==38,str(annual))
proof=json.loads((root/'artifacts/phase2/b8110-nwg-fall2-raw-vs-h5050-height-proof.json').read_text())
ok('nwg-fall2-raw-oracle',abs(proof['rawB8110Specific_kWh_m2a']-proof['publishedB8110AnnualSpecific_kWh_m2a'])<0.0050001,str(proof['rawDisplayDelta']))
ok('nwg-fall2-height-distinct',abs(proof['downstreamH5050NormalizedReferenceHWB_kWh_m2a']-proof['rawB8110Specific_kWh_m2a'])>1.0)

passed=sum(c for _,c,_ in checks)
print(f'PHASE2.2 B8110/H5050 STATIC VERIFY: {passed}/{len(checks)} checks PASS; oracle locked files={locked}; official B8110 cells={monthly}+{annual}')
if errors:
    print('FAILURES:')
    for e in errors: print(' -',e)
    sys.exit(1)
print('PASS')
