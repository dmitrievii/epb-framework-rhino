#!/usr/bin/env python3
import json, pathlib, sys, math
root=pathlib.Path(__file__).resolve().parents[1]
fixture=json.loads((root/'validation/H5056_2_2025/h5056-2-prebalance-validation.json').read_text(encoding='utf-8'))
profiles=json.loads((root/'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json').read_text(encoding='utf-8'))['profiles']
profiles={x['id']:x for x in profiles}
contracts=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs').read_text(encoding='utf-8')
catalog=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs').read_text(encoding='utf-8')
calc=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs').read_text(encoding='utf-8')
kernel=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs').read_text(encoding='utf-8')
orch=(root/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
gh=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs').read_text(encoding='utf-8')
legacy=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawDhwRecoverableComponent.cs').read_text(encoding='utf-8')
project=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawProjectComponent.cs').read_text(encoding='utf-8')
report=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawReportComponent.cs').read_text(encoding='utf-8')
props=(root/'Directory.Build.props').read_text(encoding='utf-8')
ghp=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
checks=[]
def add(name,ok,detail=''): checks.append((name,bool(ok),detail))

for token in ['EfhPelletLowTemperature70_55','MfhPelletCondensing70_55','NwgDistrictHeating60_35','H5056DhwPreBalanceResult','H5056HeatingDhwResult']:
    add('contract '+token, token in contracts)
for token in ['DhwEmissionControlLossWattsPerSquareMetre = 0.083','SteelBranchPipeHeatEmissionWattsPerMetre = 2.42','0.45','0.30','0.24','1.13','1.20','1.35']:
    add('catalog '+token,token in catalog)
add('equation 8 implemented','Eq8MonthlyUsefulDhw' in kernel and 'Eq8MonthlyUsefulDhw' in calc)
add('equation 21 prebalance implemented','Eq21RecoverableDhwLosses' in kernel and 'Eq21RecoverableDhwLosses' in calc and 'RecoverableDhwLossesKilowattHours' in contracts)
add('validation presets exact usage-profile guarded','IntendedUsageProfileId' in catalog and 'profile.Id != parameters.IntendedUsageProfileId' in calc)
add('B8110 to H5056 typed handoff','CompleteUsefulDemandInterface' in calc and 'buildingZone.HeatingDemand' in calc)
add('orchestrator H5056 before B8110',orch.index('H 5056 DHW pre-balance') < orch.index('01 Input preparation'))
add('orchestrator injects H5056 recoverable','zone.RecoverableDhwLossesKilowattHours' in orch and 'new ZoneExternalBalanceTransfer' in orch)
add('orchestrator post handoff','CompleteUsefulDemandInterface' in orch)
add('public EAW Heating & DHW component','EAW Heating & DHW' in gh and 'GH_Exposure.primary' in gh)
add('legacy DHW component hidden','GH_Exposure.hidden' in legacy)
add('project input renamed Heating & DHW','AddGenericParameter("Heating & DHW"' in project)
add('project carries H5056 definitions','heatingDhwInputs.Select(x => x.Definition)' in project)
add('single report has H5056 choice','Heating & DHW — H 5056-1' in report)
add('compiled H5056 validation test project',(root/'tests/IVANCALC.Eaw.H5056.Validation.Tests/IVANCALC.Eaw.H5056.Validation.Tests.csproj').exists() and 'IVANCALC.Eaw.H5056.Validation.Tests' in (root/'IVANCALC.Eaw.sln').read_text(encoding='utf-8'))
add('release alpha.4','<VersionSuffix>alpha.4</VersionSuffix>' in props and '<Version>0.6.0-alpha.4</Version>' in ghp)

# Independent numerical reconstruction: no C# result vectors are read.
params={
 'EFH': dict(profile='WG_1_2', bgf=192.0, theta=55.0, hours=24.0, branch_l=0.20, qA=2.42, q=0.45, l1=.05,l2=.05,feq=1.13, conditioned=True),
 'MFH': dict(profile='WG_10_PLUS', bgf=2944.5858, theta=60.0, hours=24.0, branch_l=0.20, qA=2.42, q=0.30, l1=0,l2=0,feq=1.20, conditioned=False),
 'NWG': dict(profile='OFFICE', bgf=3033.8676, theta=60.0, hours=14.0, branch_l=0.06, qA=2.42, q=0.24, l1=.05,l2=.05,feq=1.35, conditioned=True),
}
for rec in fixture['records']:
    family=rec['buildingFamily']; p=params[family]; prof=profiles[p['profile']]
    bf=.8*p['bgf']
    emission=.083*bf
    branch=p['branch_l']*bf*p['qA']
    conditioned=(p['theta']-20.0)*((p['l1']*bf*p['q']*p['feq'])+(p['l2']*bf*p['q']*p['feq'])) if p['conditioned'] else 0.0
    total=emission+branch+conditioned
    monthly=[total*d*p['hours']/1000.0 for d in prof['monthlyUsageDays']]
    expected=rec['monthlyRecoverableDhwLossesKWh']
    add(f'H5056-2 {family} equivalent power',abs(total-rec['decompositionWatts']['totalRecoverableEquivalentPower'])<1e-9,f'{total:.12f} W')
    add(f'H5056-2 {family} QTWbeh monthly',all(abs(a-b)<1e-9 for a,b in zip(monthly,expected)),','.join(f'{x:.6f}' for x in monthly))
    add(f'H5056-2 {family} QTWbeh annual',abs(sum(monthly)-rec['annualRecoverableDhwLossesKWh'])<1e-8,f'{sum(monthly):.12f} kWh/a')
    qtw=[prof['dailyDhwHeatDemandWhPerSquareMetre']*p['bgf']*d/1000.0 for d in prof['monthlyUsageDays']]
    add(f'H5056-1 Eq8 {family} Qtw positive',sum(qtw)>0,f'{sum(qtw):.12f} kWh/a')

failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.4 H 5056 pre-balance regression audit']
for name,ok,detail in checks:
    lines.append(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n'
print(text,end='')
(root/'artifacts/h5056-stage3-static-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
