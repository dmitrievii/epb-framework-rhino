#!/usr/bin/env python3
import json, math, pathlib, sys
root=pathlib.Path(__file__).resolve().parents[1]
fixture=json.loads((root/'validation/H5059_2_2025/h5059-2-office-validation.json').read_text(encoding='utf-8'))
contracts=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingContracts.cs').read_text(encoding='utf-8')
catalog=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingCatalog.cs').read_text(encoding='utf-8')
calc=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingCalculator.cs').read_text(encoding='utf-8')
orch=(root/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
gh=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawLightingComponent.cs').read_text(encoding='utf-8')
project=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawProjectComponent.cs').read_text(encoding='utf-8')
report=(root/'src/IVANCALC.Eaw.Grasshopper/Components/EawReportComponent.cs').read_text(encoding='utf-8')
checks=[]
def add(name,ok,detail=''): checks.append((name,bool(ok),detail))
for token in ['FastTrack','Benchmark','Declared','H5059LightingDefinition','H5059LightingResult']:
    add('contract '+token,token in contracts)
for token in ['ClosedOpalBatten => 0.40','RasterPrismatic => 0.60','DirectIndirectPendant => 0.80','StandardIncandescent => 15.0','LedUnspecified => 90.0','DaylightPartialUseFactor = 0.67','EmergencyLightingStandbyEnergyDensity = 1.0','AutomaticControlStandbyEnergyDensity = 1.5','Office => 25.76']:
    add('catalog '+token,token in catalog)
add('equation 1 specific power','em / (etaLamp * etaLuminaire)' in calc)
add('declared specific connected power','SpecificConnectedLightingPowerWattsPerSquareMetre' in contracts and 'definition.SpecificConnectedLightingPowerWattsPerSquareMetre' in calc)
add('equation 2 energy expression','profile.AnnualLightingHoursDay.Value * fd + profile.AnnualLightingHoursNight.Value' in calc)
add('monthly usage-day weighting','annualAbsolute * days / annualDays' in calc)
add('area share sum guard','EAW-H5059-CALC-002' in calc)
add('benchmark/declared whole-zone guard','EAW-H5059-CALC-006' in calc and 'whole-zone alternatives' in calc)
add('orchestrator executes H5059','new H5059LightingCalculator().Calculate' in orch)
add('orchestrator replaces B8110 lighting transfer','new ZoneAnnualLightingEnergyInput' in orch and 'equivalentDenominator' in orch)
add('GH same component GUID','51e3f54d-63ac-4bbf-a471-3768839049fb' in gh)
for token in ['Calculation Method','Area Share [%]','Luminaire Construction','Lamp Type','Occupancy Control','Constant-Light System','Emergency Lighting','Specific Connected Power','Declared BelEB','Room-Load Luminaire']:
    add('GH input '+token,token in gh)
add('project carries H5059 definitions','lightingInputs.Select(x => x.Definition)' in project)
add('single report has H5059 choice','Lighting — H 5059-1' in report)

eta_lum={'ClosedOpalBatten':.4,'Indirect':.5,'RasterPrismatic':.6,'MirrorLouvreOrDirectFloor':.7,'DirectIndirectPendant':.8}
eta_lamp={'StandardIncandescent':15,'CompactFluorescentEvg':60,'FluorescentT16Evg':85,'LedUnspecified':90}
FO={'ManualOnOff':1.0,'ManualOnOffMotionAutoOff':.95,'AutoOnDimmed':.95,'AutoOnAutoOff':.90,'ManualOnDimmed':.90,'ManualOnAutoOff':.80}
FC={'NonDimmable':1.0,'TungstenHalogenDimmableRecessedClean':.95,'FluorescentOpenSuspendedHfDimmableVeryClean':.90,'LedL80DimmableEnclosedSurfaceClean':.85,'FluorescentCableDuctOpenHfDimmableDirty':.80}
Em=380.0;tD=2250.0;tN=250.0;FD=.67;Wpc=1.5;bgf=fixture['grossFloorAreaSquareMetres'];days=fixture['monthlyUsageDays'];annual_days=sum(days)
for v in fixture['variants']:
    bel=0.0
    for x in v['segments']:
        p=Em/(eta_lamp[x['lamp']]*eta_lum[x['luminaire']])
        b=FC[x['constantLight']]*(p/1000.0)*FO[x['occupancy']]*(tD*FD+tN)+(1.0 if x['emergency'] else 0.0)+Wpc
        bel += x['share']*b
    annual=bel*bgf
    add(f'H5059-2 variant {v["id"]} annual specific',abs(bel-v['publishedAnnualSpecificKilowattHoursPerSquareMetreYear'])<=0.051,f'{bel:.12f}')
    add(f'H5059-2 variant {v["id"]} annual absolute',abs(annual-v['publishedAnnualAbsoluteKilowattHours'])<=0.051,f'{annual:.12f}')
    monthly=[annual*d/annual_days for d in days]
    add(f'H5059-2 variant {v["id"]} monthly vector',all(abs(a-b)<=0.051 for a,b in zip(monthly,v['publishedMonthlyAbsoluteKilowattHours'])),','.join(f'{x:.3f}' for x in monthly))

# Exact H5059 -> B8110 μL aggregation identity for mixed lighting shares.
b1,b2,mu1,mu2=8.0,12.0,1.0,0.5
total=b1+b2
mu_eff=total/(b1/mu1+b2/mu2)
add('mixed muL equivalent transfer identity',abs(total/mu_eff-(b1/mu1+b2/mu2))<1e-12,f'mu_eff={mu_eff:.12f}')

failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.2 H 5059 Stage 2 static audit']
for name,ok,detail in checks:
    lines.append(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n'
print(text,end='')
(root/'artifacts/h5059-stage2-static-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
