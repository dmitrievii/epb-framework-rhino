#!/usr/bin/env python3
import json, pathlib, re, sys, math
root=pathlib.Path(__file__).resolve().parents[1]
manifest=json.loads((root/'validation/H5056_2_2025/full/h5056-2-full-validation-manifest.json').read_text(encoding='utf-8'))
contracts=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs').read_text(encoding='utf-8')
catalog=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs').read_text(encoding='utf-8')
kernel=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs').read_text(encoding='utf-8')
coverage=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs').read_text(encoding='utf-8')
calc=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs').read_text(encoding='utf-8')
gh=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs').read_text(encoding='utf-8')
checks=[]
def add(name, ok, detail=''): checks.append((name,bool(ok),detail))

# Complete H5056-2 equipment register, distinct from numerical acceptance.
expected_presets={x['preset'] for x in manifest['equipmentConfigurations']}
for p in sorted(expected_presets):
    add('preset registered '+p, p in contracts and p in catalog and p in gh)
add('equipment register count', len(expected_presets)==22, str(len(expected_presets)))
add('validation-combination sections registered', len(manifest['validationCombinations'])==16, str(len(manifest['validationCombinations'])))

# Production source must not contain published full HEB monthly vectors.
source_text='\n'.join(p.read_text(encoding='utf-8',errors='replace') for p in (root/'src').rglob('*.cs'))
for token in ['17557.42','21072.47','870.62','4172.12']:
    add('no validation target in production '+token, token not in source_text)

# Principal equation-surface controls. These are lexical + independent numerical checks, not a C# runtime substitute.
for token in ['Eq8MonthlyUsefulDhw','Eq15MonthlyHeatingEnergyDemand','Eq16MonthlyDhwHeatingEnergyDemand','Eq17To18UtilizationFactor',
              'Eq21RecoverableDhwLosses','Eq34DhwBranchCoolingLoss','Eq40BoilerOperatingLoss','Eq68UnconditionedHeatingPipeEquivalentPower',
              'Eq76DefaultHeatingBoilerNominalPowerKilowatts','Eq77HeatingBoilerOperatingLoss','Eq78HeatingBoilerStandbyLoss','Eq79HeatingBoilerRuntimeHours',
              'Eq95DirectElectricGenerationLoss','Eq96InfraredGenerationLoss','Eq101CombinedRequiredHeat','Eq103CombinedNominalPowerStorage',
              'Eq104CombinedNominalPowerHeatExchanger','Eq105CombinedBoilerOperatingLoss','Eq161To166AllocateSolarYield',
              'Eq205ResidentialDemandBeforePv','Eq206NonResidentialDemandBeforePv','Eq207To208MaximumCoverableDemand','Eq209To210NetPvForCompensation',
              'Eq211To212DemandWithPv','Eq213To214EndEnergyCompliance','Eq234DhwOilPreheatingAuxiliary','Eq235DhwBiomassScrewAuxiliary',
              'Eq236DhwBiomassBlowerAuxiliary','Eq251HeatingOilPreheatingAuxiliary','Eq252HeatingBiomassScrewAuxiliary',
              'Eq253HeatingBiomassBlowerAuxiliary','Eq317AnnualUsefulDhw','Eq318SpecificAnnualUsefulDhw','Eq319SpecificAnnualHeatingEnergyDemand',
              'Eq320MonthlyHeatingTechnologyEnergyDemand','Eq321MonthlyReferenceHeatingTechnologyEnergyDemand']:
    add('equation kernel '+token, token in kernel)

# Scalar oracle checks reconstructed independently.
def close(a,b,tol=1e-12): return abs(a-b)<=tol
add('oracle Eq8', close(40.0*192.0*31/1000.0,238.08), str(40.0*192.0*31/1000.0))
# Eq17 gamma=1 branch
add('oracle Eq18', close(3/(3+1),0.75))
# Eq40
q40=12.0*(1.08/0.90-1.0)*100.0
add('oracle Eq40', close(q40,240.0), str(q40))
# Eq76
q76=(150+50)*(20-(-13.4))/1000.0
add('oracle Eq76', close(q76,6.68), str(q76))
# Eq95
add('oracle Eq95', close(.005*1000,5.0))
# Eq205/207/209/211 chain
before=100+20; cover=before*.3; net=min(50,cover); after=max(0,before-net)
add('oracle PV chain', close(after,84.0), str(after))
# Eq318
add('oracle Eq318', close(1471.68/192.0,7.665), str(1471.68/192.0))

# Preserve exact alpha.3 pre-balance acceptance from independent fixture.
pre=json.loads((root/'validation/H5056_2_2025/h5056-2-prebalance-validation.json').read_text(encoding='utf-8'))
profiles=json.loads((root/'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json').read_text(encoding='utf-8'))['profiles']
profiles={x['id']:x for x in profiles}
params={
 'EFH': dict(profile='WG_1_2', bgf=192.0, theta=55.0, hours=24.0, branch_l=.20, qA=2.42, q=.45, l1=.05,l2=.05,feq=1.13,conditioned=True),
 'MFH': dict(profile='WG_10_PLUS', bgf=2944.5858, theta=60.0, hours=24.0, branch_l=.20, qA=2.42, q=.30, l1=0,l2=0,feq=1.20,conditioned=False),
 'NWG': dict(profile='OFFICE', bgf=3033.8676, theta=60.0, hours=14.0, branch_l=.06, qA=2.42, q=.24, l1=.05,l2=.05,feq=1.35,conditioned=True),
}
for rec in pre['records']:
    f=rec['buildingFamily']; p=params[f]; prof=profiles[p['profile']]; bf=.8*p['bgf']
    emission=.083*bf; branch=p['branch_l']*bf*p['qA']
    cond=(p['theta']-20)*((p['l1']*bf*p['q']*p['feq'])+(p['l2']*bf*p['q']*p['feq'])) if p['conditioned'] else 0
    total=emission+branch+cond
    monthly=[total*d*p['hours']/1000 for d in prof['monthlyUsageDays']]
    add('prebalance '+f+' annual', close(sum(monthly),rec['annualRecoverableDhwLossesKWh'],1e-8), f"{sum(monthly):.12f}")

# Published vectors transcribed from H5056-2 are checked for shape/annual consistency only here.
num=manifest['numericEvidence']
published=[x for x in num if x['type']=='published-full-HEB']
for e in published:
    for case in e['cases']:
        add(f"published vector shape {e['id']} Fall {case['fall']}", len(case['monthlyKWh'])==12)
        monthly_specific=sum(case['monthlyKWh'])/e['grossFloorAreaM2']
        # Published annual values are calculated before display rounding of monthly values; allow 0.05 kWh/m2a.
        add(f"published annual consistency {e['id']} Fall {case['fall']}", abs(monthly_specific-case['annualSpecificKWhM2a'])<=0.05, f"monthly-displayed={monthly_specific:.4f}, published={case['annualSpecificKWhM2a']:.4f}")

# Coverage register must expose incompleteness rather than claim a false pass.
registered_fail_closed=coverage.count('H5056CoverageState.RegisteredFailClosed')
implemented=coverage.count('H5056CoverageState.ImplementedParametric')+coverage.count('H5056CoverageState.Implemented,')
add('coverage register exists', 'IsFullNormativeCoverage' in coverage)
add('fail-closed gaps remain explicit', registered_fail_closed>0, f'{registered_fail_closed} registered fail-closed rows')
add('calculator does not assert unaccepted full HEB', 'metadata.FullSystemInputTranscribed && metadata.H5056_2NumericallyAccepted' in calc)

failed=[x for x in checks if not x[1]]
status='PASS' if not failed else 'FAIL'
lines=[f'{status} — H 5056 alpha.4 full-coverage hardening audit']
for name,ok,detail in checks:
    lines.append(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
lines += [
    f'checks={len(checks)} failed={len(failed)}',
    f'equipment configurations registered={len(expected_presets)}',
    f'published full-HEB evidence blocks transcribed={len(published)}',
    f'coverage fail-closed rows={registered_fail_closed}',
    'IMPORTANT: PASS here means the hardening/evidence architecture is internally consistent. It does NOT mean full H 5056-1 normative closure or full H 5056-2 numerical acceptance.',
]
text='\n'.join(lines)+'\n'
print(text,end='')
(root/'artifacts/h5056-alpha4-full-coverage-hardening-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
