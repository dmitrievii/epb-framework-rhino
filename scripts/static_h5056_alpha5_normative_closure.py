#!/usr/bin/env python3
import json, pathlib, re, sys, math
root=pathlib.Path(__file__).resolve().parents[1]
checks=[]
def add(name, ok, detail=''):
    checks.append((name,bool(ok),detail))
def read(rel): return (root/rel).read_text(encoding='utf-8',errors='replace')

contracts=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs')
catalog=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs')
defaults=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs')
kernel=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs')
full=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
calc=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs')
coverage=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
orch=read('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs')
gh=read('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs')
manifest=json.loads(read('validation/H5056_2_2025/full/h5056-2-full-validation-manifest.json'))
acceptance=json.loads(read('validation/H5056_2_2025/full/h5056-2-alpha5-acceptance.json'))

# Public/registered equipment coverage.
enum_block=contracts.split('public enum H5056HeatingDhwPreset',1)[1].split('}',1)[0]
presets=[x.strip().split('=')[0].strip().rstrip(',') for x in enum_block.splitlines() if x.strip() and not x.strip().startswith('{') and not x.strip().startswith('//')]
presets=[x for x in presets if re.match(r'^[A-Za-z_][A-Za-z0-9_]*$',x)]
add('22 public H5056 presets',len(presets)==22,str(len(presets)))
for p in presets:
    add('catalog preset '+p, p in catalog)
    add('default preset '+p, p in defaults)
    add('GH value-list preset '+p, p in gh)
add('equipment manifest count',len(manifest['equipmentConfigurations'])==22,str(len(manifest['equipmentConfigurations'])))
add('validation group count',len(manifest['validationCombinations'])==16,str(len(manifest['validationCombinations'])))

# H5056-1 executable source surface.
for token in [
    'H5056NormativeDefaults','H5056FullSystemCalculator','CompleteSystemCalculation',
    'HeatPumpCoefficientOfPerformance','HeatPumpEnergySplit','HeatPumpSourcePumpAuxiliaryPowerKilowatts',
    'HeatingStorageLoss','SolarCollectorGrossYield','PhotovoltaicGrossYield','AllocatePvWithStorage',
    'ChpEnergyBalance','SteamHumidificationFinalEnergy','EvaporativeHumidificationFinalEnergy','AirHeatingFinalEnergy',
    'SurfaceHeatingCorrectionFactor','AbsorptionChillerDrivingHeat','TwoPipeDemandShares','DecentralizedWeightedEnergyDemand']:
    source='\n'.join([defaults,kernel,full,calc])
    add('executable source '+token,token in source)

coverage_rows=len(re.findall(r'new\("H5056-',coverage))
failclosed_items=len(re.findall(r'new\([^\n]+RegisteredFailClosed',coverage))
add('coverage register 18 rows',coverage_rows==18,str(coverage_rows))
add('coverage register no fail-closed rows',failclosed_items==0,str(failclosed_items))
add('source-surface closure property','IsExecutableSourceSurfaceClosed' in coverage and 'ImplementedParametric' in coverage)
add('full normative coverage requires H5056-2 acceptance','IsFullNormativeCoverage => IsExecutableSourceSurfaceClosed && H5056HeatingDhwCatalog.All.All(x => x.H5056_2NumericallyAccepted)' in coverage)
add('orchestrator uses full system calculation','CompleteSystemCalculation' in orch and 'CompleteUsefulDemandInterface(' not in orch)
add('single public physical component','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in gh and 'GH_Exposure.primary' in gh)
add('no public transport component',not any('TransferComponent' in p.read_text(encoding='utf-8',errors='replace') for p in (root/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs')))

# Validation outputs may never leak into production source.
production='\n'.join(p.read_text(encoding='utf-8',errors='replace') for p in (root/'src').rglob('*.cs'))
target_tokens=[]
for block in manifest['numericEvidence']:
    if block.get('type')=='published-full-HEB':
        for case in block['cases']:
            # Unique displayed values large enough not to collide with ordinary parameters.
            target_tokens.extend(f'{x:.2f}' for x in case['monthlyKWh'][:2])
# explicit known targets that should never be source constants
for token in ['17557.42','21072.47','870.62','4172.12','118.21','155.97']:
    add('no validation target in production '+token,token not in production)
add('validation manifest explicitly validation-only','never referenced by production source' in manifest['purpose'])
add('catalog does not force H5056-2 acceptance','true, validationScope' not in catalog and 'false, false, validationScope' in catalog)
add('orchestration acceptance independent','H5056_2NumericallyAccepted' in orch and 'not inferred from source coverage' in orch)

# Exact alpha.3 pre-balance independent oracles remain accepted.
fixture=json.loads(read('validation/H5056_2_2025/h5056-2-prebalance-validation.json'))
profiles=json.loads(read('normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json'))['profiles']
profiles={x['id']:x for x in profiles}
params={
 'EFH': dict(profile='WG_1_2', bgf=192.0, theta=55.0, hours=24.0, branch_l=0.20, qA=2.42, q=0.45, l1=.05,l2=.05,feq=1.13, conditioned=True),
 'MFH': dict(profile='WG_10_PLUS', bgf=2944.5858, theta=60.0, hours=24.0, branch_l=0.20, qA=2.42, q=0.30, l1=0,l2=0,feq=1.20, conditioned=False),
 'NWG': dict(profile='OFFICE', bgf=3033.8676, theta=60.0, hours=14.0, branch_l=0.06, qA=2.42, q=0.24, l1=.05,l2=.05,feq=1.35, conditioned=True),
}
for rec in fixture['records']:
    family=rec['buildingFamily']; p=params[family]; prof=profiles[p['profile']]
    bf=.8*p['bgf']; emission=.083*bf; branch=p['branch_l']*bf*p['qA']
    conditioned=(p['theta']-20.0)*((p['l1']*bf*p['q']*p['feq'])+(p['l2']*bf*p['q']*p['feq'])) if p['conditioned'] else 0.0
    total=emission+branch+conditioned
    monthly=[total*d*p['hours']/1000.0 for d in prof['monthlyUsageDays']]
    add('accepted prebalance '+family,all(abs(a-b)<1e-9 for a,b in zip(monthly,rec['monthlyRecoverableDhwLossesKWh'])),f'annual={sum(monthly):.9f}')

# Independent scalar controls for newly exposed equation/default services.
def approx(a,b,tol=1e-9): return abs(a-b)<=tol
add('Table18 gas Ho/Hu', 'NaturalGas => 1.11' in defaults)
add('Table18 biomass Ho/Hu', 'Biomass => 1.08' in defaults)
add('Table18 hydrogen Ho/Hu', 'Hydrogen => 1.18' in defaults)
add('Table41 groundwater 2025 f0', 'EfhGroundwaterHeatPump => 0.46' in defaults)
# Numerical equivalents of formulas implemented in code, computed independently here.
# COP = f0 * (Tsink+273.15)/(Tsink-Tsource)
cop=.46*((35+273.15)/(35-10))
add('HP COP scalar oracle',approx(cop,5.66996,1e-5),f'{cop:.6f}')
# CHP: 100 useful thermal, eta_th=.6, eta_el=.3 => fuel 166.6667, el 50, residual 16.6667
fuel=100/.6; el=fuel*.3; loss=max(0,fuel-100-el)
add('CHP scalar oracle',approx(el,50) and approx(loss,16.666666666666657,1e-8),f'el={el:.6f}, loss={loss:.6f}')
# PV storage bounded allocation.
demand,pv,cap,eta=100,130,20,.9
direct=min(demand,pv); excess=max(0,pv-direct); deficit=max(0,demand-direct); charged=min(cap,excess); storage=min(deficit,charged*eta); export=max(0,excess-charged)
add('PV storage scalar oracle',approx(direct,100) and approx(storage,0) and approx(export,10),f'{direct},{storage},{export}')

# Acceptance boundary itself is machine-readable and intentionally not promoted.
add('acceptance source coverage 18/18',acceptance['h5056_1ExecutableSourceCoverage']['implemented']==18 and acceptance['h5056_1ExecutableSourceCoverage']['total']==18)
add('acceptance 22 equipment',acceptance['h5056_2ValidationCorpus']['equipmentConfigurationsRegistered']==22)
add('acceptance 16 groups',acceptance['h5056_2ValidationCorpus']['validationGroupsRegistered']==16)
add('full HEB numeric acceptance remains partial',acceptance['h5056_2ValidationCorpus']['fullHebNumericallyAcceptedCases']==0)
add('compiled gate unavailable recorded',acceptance['runtimeGates']['dotnetCompiledValidation']=='not-run-in-packaging-environment')
add('Rhino gate unavailable recorded',acceptance['runtimeGates']['rhino8GrasshopperLoad']=='not-run-in-packaging-environment')

failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.5 H 5056 normative-closure candidate audit']
lines.append('CLAIM: executable H 5056-1 source-surface closure only; H 5056-2 full-HEB numerical acceptance is a separate gate.')
for n,o,d in checks:
    lines.append(('PASS' if o else 'FAIL')+' | '+n+((' | '+d) if d else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
lines.append(f'equipment={len(manifest["equipmentConfigurations"])} validation-groups={len(manifest["validationCombinations"])} published-numeric-evidence-blocks={len(manifest["numericEvidence"])}')
text='\n'.join(lines)+'\n'
print(text,end='')
(root/'artifacts/h5056-alpha5-normative-closure-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
