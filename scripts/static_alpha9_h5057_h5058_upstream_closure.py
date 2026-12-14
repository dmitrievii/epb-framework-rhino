#!/usr/bin/env python3
from pathlib import Path
import json, re, sys
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name, ok, detail=''):
    checks.append((name,bool(ok),detail))
    print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
def text(rel): return (ROOT/rel).read_text(encoding='utf-8')

# Release identity
props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ck('alpha9 version props','<VersionSuffix>alpha.9</VersionSuffix>' in props)
ck('alpha9 GHA version','0.6.0-alpha.9' in gh and 'IVANCALC.Eaw-0.6.0-alpha.9-rhino8-net8.gha' in gh)

# alpha.8 reconstruction / H5050 six-state contract
mat=text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs')
for token in ['RealReferenceClimate','ReferenceVentilationReferenceClimate','AllowableReferenceClimate','RealSiteClimate','ReferenceVentilationSiteClimate','AllowableSiteClimate']:
    ck('six-state '+token, token in mat)
ck('reference ventilation n=0.40','ReferenceVentilationAirChangeRatePerHour = 0.40' in mat)
ck('Fall2 explicitly uses reference-ventilation state','fall2 = calculated[H5050ScenarioKind.ReferenceVentilationReferenceClimate]' in mat)
ck('allowable state independently selected','allowable = calculated[H5050ScenarioKind.AllowableReferenceClimate]' in mat)
ck('maximum transmission iteration exists','SolveMaximumTransmissionScale' in mat and 'for (var k = 0; k < 64; k++)' in mat)
ck('allowable iteration strips recoverable DHW','RemoveRecoverableDhwGains' in mat and 'RecoverableDomesticHotWaterLosses = MonthlyValues<EnergyKWh>.Zero' in mat)
ck('final state still uses normal prepared project','CalculateState(request, effectiveProject, prepared' in mat)
ck('H5057 post runs per H5050 state','CompletePostBalance(project, request.RltDefinitions' in mat)
ck('H5056 runs per H5050 state','CompleteSystemCalculation' in mat)
ck('H5057 heating fan coupled to H5056','H5056RltCoupling.Apply' in mat)
ck('H5058 runs per H5050 state','H5058CoolingCalculator().Calculate' in mat)
ck('BSB runs per H5050 state','H5050OperationalElectricityCalculator().Calculate' in mat)
ck('H5050 no validation target read','validation/H5050_2_2025' not in mat and 'Expected' not in mat)

# Exact BSB Eq (4) route
bsb=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050OperationalElectricityCalculator.cs')
ck('BSB uses heating and cooling internal gains','InternalGainsHeatingWattsPerSquareMetre' in bsb and 'InternalGainsCoolingWattsPerSquareMetre' in bsb)
ck('BSB uses equipment fraction','EquipmentGainFraction' in bsb)
ck('BSB uses calendar days','CalendarDays' in bsb and 'MonthlyUsageDays' not in bsb)
ck('BSB uses 24 h and /1000','* 24.0 / 1000.0' in bsb)
profiles=json.loads(text('src/IVANCALC.Eaw.Normative.At2025/Resources/usage-profiles.json'))['profiles']
expected={'OFFICE':16.95936,'EDUCATION':2.1024,'HOSPITAL':11.72745,'HOME':18.9216,'HOTEL':23.0607,'RESTAURANT':5.1903,'EVENT':2.03013,'SPORTS':1.02492,'RETAIL':4.94064}
for p in profiles:
    if p['id'] in expected:
        val=.5*(p['internalGainsHeatingWattsPerSquareMetre']+p['internalGainsCoolingWattsPerSquareMetre'])*p['equipmentGainFraction']*365*24/1000
        ck('BSB profile '+p['id'],abs(val-expected[p['id']])<1e-9,f'{val:.6f}')
ck('all 9 NWG BSB profiles audited',sum(1 for p in profiles if p['id'] in expected)==9)

# H5057 integration
h57c=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057Contracts.cs')
h57k=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs')
h57=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs')
h57cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs')
ck('H5057 typed system kinds',all(x in h57c for x in ['AirRenewal','ConstantVolumeProcess','VariableVolumeProcess']))
ck('H5057 Eq10 kernel','Eq10AirRenewalMonthlyAirChange' in h57k and '/ (24.0 * calendarDays)' in h57k)
ck('H5057 Eq36/37 3600 conversion','Eq36To37FanPowerKilowatts' in h57k and '/ (3600.0 * 1000.0)' in h57k)
ck('H5057 SFP unit corrected to W/(m3/s)','WattsPerCubicMetrePerSecond' in h57c and 'WattsPerCubicMetrePerHour' not in h57c)
ck('H5057 pre-balance emits B8110 transfer','NonResidentialRltAirChangeTransfer' in h57 and 'CalculatePreBalance' in h57)
ck('H5057 compatibility override remains typed-definition aware','overrideDefinition?.SystemKind' in h57 and 'overrideDefinition?.Conditioning' in h57)
ck('H5057 post-balance fan energy','FanFinalEnergyHeating' in h57 and 'FanFinalEnergyCooling' in h57)
ck('H5057 moisture is fail-visible','moisture' in h57.lower() and 'qst[m] = 0.0' in h57)
ck('H5057 validation variants=4','ValidationVariantCount = 4' in h57cov)
ck('H5057 full source remains false','IsFullSourceSurfaceClosed => false' in h57cov)
ck('H5057 numerical acceptance false','IsNumericallyAccepted => false' in h57cov)

# H5058 integration
h58c=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs')
h58=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs')
h58cov=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs')
for x in ['AirCooledRoomCompression','WaterCooledCentralCompression','RltPlusFanCoilCompression','AbsorptionActivatedSlab','DistrictCooling']:
    ck('H5058 typed '+x,x in h58c)
ck('H5058 missing system does not invent energy','no cooling final energy is invented' in h58)
ck('H5058 includes Q_LF,c structurally','FanFinalEnergyCooling' in h58 and 'final[m] = generation[m] + aux[m] + Math.Max(0.0, fanC[m])' in h58)
ck('H5058 carrier-resolved H5050 handoff','H5050MonthlyEnergyFlow' in h58 and 'CarrierResolvedFlows' in h58)
ck('H5058 validation variants=4','ValidationVariantCount = 4' in h58cov)
ck('H5058 full source remains false','IsFullSourceSurfaceClosed => false' in h58cov)
ck('H5058 numerical acceptance false','IsNumericallyAccepted => false' in h58cov)

# Cross-module contracts
coup=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs')
ck('H5057 QLF,h enters H5056 auxiliary','AuxiliaryEnergyHeating' in coup and 'FanFinalEnergyHeating' in coup)
external=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs') if (ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs').exists() else ''.join(p.read_text() for p in (ROOT/'src/IVANCALC.Eaw.Normative.At2025/H5050_1').glob('*.cs'))
ck('H5050 external gates carry H5057/H5058/BSB','H5057FinalEnergyIntegrated' in external and 'H5058FinalEnergyIntegrated' in external and 'NwgBsbSourceClosed' in external)
coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050NormativeCoverage.cs')
ck('H5050 internal source surface now closed',coverage.count('true, false')==0 and 'IsSourceSurfaceClosed' in coverage)

# Validation-only registries and no auto-pass
for rel,count,key in [
 ('validation/H5057_2_2025/h5057-2-alpha9-acceptance.json',4,'H5057_2NumericallyAccepted'),
 ('validation/H5058_2_2025/h5058-2-alpha9-acceptance.json',4,'H5058_2NumericallyAccepted')]:
    d=json.loads(text(rel)); ck(rel+' variants',d['validationVariantsRegistered']==count); ck(rel+' numerical false',d[key] is False and d['numericallyAccepted']==0)
a=json.loads(text('validation/H5050_2_2025/h5050-2-alpha9-acceptance.json'))
ck('H5050 44 variants remain registered',a['numericalClosure']['validationVariantsRegistered']==44)
ck('H5050 numerical acceptance remains false',a['H5050_2NumericallyAccepted'] is False and a['numericalClosure']['numericallyAccepted']==0)
ck('alpha9 upstream integration flags',all(a['upstreamIntegration'][x] for x in ['h5057PrePostIntegrated','h5057CoolingFanTransferredToH5058','h5057HeatingFanTransferredToH5056','h5058FinalEnergyCarrierIntegrated','nwgBsbEquation4Closed']))
ck('alpha9 source gates not falsely promoted',a['upstreamIntegration']['h5057FullSourceSurfaceClosed'] is False and a['upstreamIntegration']['h5058FullSourceSurfaceClosed'] is False)

# Public-canvas constraint / stable GUIDs
components=list((ROOT/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs'))
ck('public component source count remains 16',len(components)==16,str(len(components)))
joined='\n'.join(p.read_text() for p in components)
ck('no public H5057 component','class EawH5057' not in joined)
ck('no public H5058 component','class EawH5058' not in joined)
ck('no public H5050 component','class EawH5050' not in joined)
vent=text('src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs')
ck('EAW Ventilation GUID preserved','2b6d8f48-c7b7-47e4-b48f-c1b2cf94d516' in vent)
heat=text('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs')
ck('EAW Heating&DHW GUID preserved','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in heat)
ck('GH SFP label uses W/(m3/s)','W/(m³/s)' in vent and 'W/(m³/h)' not in vent)

# Known compile hazard repaired
allcs='\n'.join(p.read_text(errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
ck('invalid BuildingCategory.ResidentialBuilding absent','BuildingCategory.ResidentialBuilding' not in allcs)
# Production target isolation
prod_paths=[p for p in (ROOT/'src').rglob('*.cs')]
prod='\n'.join(p.read_text(errors='ignore') for p in prod_paths)
ck('no production H5057/H5058 validation result lookup','validation/H5057_2_2025' not in prod and 'validation/H5058_2_2025' not in prod)

failed=[x for x in checks if not x[1]]
print('\nchecks=%d failed=%d' % (len(checks),len(failed)))
if failed:
    for x in failed: print('FAILED:',x[0],x[2])
    sys.exit(1)
print('RESULT: 0')
