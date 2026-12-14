#!/usr/bin/env python3
from __future__ import annotations
import csv, hashlib, json, re, sys, xml.etree.ElementTree as ET
from pathlib import Path

root=Path(__file__).resolve().parents[1]
art=root/'artifacts/phase5.6-h5056-air-heating-rlt-frost-humidification'; art.mkdir(parents=True,exist_ok=True); (art/'logs').mkdir(exist_ok=True)
release='0.6.0-alpha.84-phase5.6-h5056-air-heating-rlt-frost-humidification'
checks=[]; errors=[]
def check(name,cond,detail=''):
    checks.append({'name':name,'passed':bool(cond),'detail':detail})
    if not cond: errors.append(f'{name}: {detail}')
def text(rel): return (root/rel).read_text(encoding='utf-8-sig')

def contains(rel, token, name=None): check(name or ('contains_'+hashlib.md5((rel+token).encode()).hexdigest()[:10]), token in text(rel), token)

def absent(rel, token, name=None): check(name or ('absent_'+hashlib.md5((rel+token).encode()).hexdigest()[:10]), token not in text(rel), token)

# Release / XML inventory.
props=ET.parse(root/'Directory.Build.props').getroot(); suffix=next((x.text for x in props.iter() if x.tag.endswith('VersionSuffix')),None)
check('release_suffix',suffix=='alpha.84-phase5.6-h5056-air-heating-rlt-frost-humidification',repr(suffix))
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
check('runtime_release',f'public const string Release = "{release}"' in runtime,release)
check('runtime_enum_count','public const int EnumCount = 53;' in runtime,'53')
check('solution_projects',len(re.findall(r'^Project\(',text('history/solutions/Phase56.All.sln'),re.M))==88,'history/solutions/Phase56.All.sln')
check('phase56_project','IVANCALC.Eaw.H5056.Phase56.Tests' in text('history/solutions/Phase56.All.sln'),'dedicated tests')
for rel in ['Directory.Build.props','src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','tests/IVANCALC.Eaw.H5056.Phase56.Tests/IVANCALC.Eaw.H5056.Phase56.Tests.csproj']:
    try: ET.parse(root/rel); ok=True; detail='valid XML'
    except Exception as e: ok=False; detail=str(e)
    check('xml_'+Path(rel).name,ok,detail)
ghproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
for token in ['<Version>0.6.0-alpha.84</Version>','<FileVersion>0.6.0.84</FileVersion>','0.6.0-alpha.84-phase5.6-h5056-air-heating-rlt-frost-humidification-rhino8-net8.gha']:
    check('gh_version_'+hashlib.md5(token.encode()).hexdigest()[:8],token in ghproj,token)

# Frozen GH contracts.
critical=['grasshopper_component_contract_v1.json','grasshopper_typed_goo_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_catalog_id_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_clean_runtime_policy_v1.json']
loaded={}
for n in critical:
    try:
        d=json.loads(text('specification/phase4/'+n));loaded[n]=d;check('json_release_'+n,d.get('release')==release,repr(d.get('release')))
    except Exception as e:check('json_release_'+n,False,str(e))
comp=loaded['grasshopper_component_contract_v1.json']; enums=loaded['grasshopper_enum_contract_v1.json']; goo=loaded['grasshopper_typed_goo_contract_v1.json']
check('gh_components',len(comp['components'])==51,str(len(comp['components'])))
check('gh_goo',len(goo['gooTypes'])==43,str(len(goo['gooTypes'])))
check('gh_enums',len(enums['enums'])==53,str(len(enums['enums'])))
param_count=sum(len(c['inputs'])+len(c['outputs']) for c in comp['components']);check('gh_parameters',param_count==407,str(param_count))
rlt=next(c for c in comp['components'] if c['contractId']=='eaw.system.advanced.rlt-unit')
expected_rlt=['Zones','System Kind','Conditioning','Design Air Flow','Heat Recovery Type','Supply SFP','Extract SFP','Operating Profile ID','Humidity Requirement','Humidifier Kind','Evaporative Type','Evaporative Control','Humidity Setpoint','Steam Technology','Heat Recovery Efficiency','Moisture Recovery Efficiency','Air Heating Topology','Air Distribution Loss','External Duct Surface','Air Heating Emission Efficiency','Air Heating Transfer Efficiency','Direct Second Stage Share','Frost Preheater Control','Frost Air Leakage Efficiency','Frost Design Outdoor Temperature','Frost Runtime']
check('gh_rlt_26_inputs',[x['name'] for x in rlt['inputs']]==expected_rlt,str([x['name'] for x in rlt['inputs']]))
for enum_id,values in {
 'AirHeatingTopology':['None','CentralOutdoorAirIndirect','CentralOutdoorAirDirect','CentralOutdoorAirCombined','CentralMixedAir','CentralRecirculation'],
 'AirDistributionLossKind':['InsideConditionedZone','OutsideConditionedExactSurface','OutsideConditionedInsulatedDefault','OutsideConditionedUnknownInsulationDefault'],
 'FrostPreheaterControlKind':['None','Uncontrolled','Controlled']}.items():
    row=next((x for x in enums['enums'] if x['enumId']==enum_id),None);check('gh_enum_'+enum_id,row is not None and [v['name'] for v in row['values']]==values,str(row))
# contract fingerprint
names=sorted(['grasshopper_clean_runtime_policy_v1.json','grasshopper_component_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_typed_goo_contract_v1.json']);h=hashlib.sha256()
for n in names:h.update(n.encode());h.update(b'\0');h.update((root/'specification/phase4'/n).read_bytes())
fp=h.hexdigest();m=re.search(r'CoreContractFingerprint = "([0-9a-f]{64})"',runtime);check('gh_fingerprint',m is not None and m.group(1)==fp,f'{m.group(1) if m else None} / {fp}')

# H5057 Eq104 and source closure.
h57='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs'; calc57='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs'; contracts57='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057Contracts.cs'
for token in ['Eq104AirHeatingDemandCorrection','totalRltVolumeFlowCubicMetresPerHour','hygienicVolumeFlowCubicMetresPerHour','nightVentilationVolumeFlowCubicMetresPerHour','nightVentilationDays / calendarDays','dailyRltHours * usageDays','(1.0 - heatRecoveryFraction)','EAW-H5057-EQ104-001']:
    contains(h57,token,'h5057_eq104_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['qCorrRouteClosed','H5057EquationKernel.Eq104AirHeatingDemandCorrection','EAW-H5057-EQ104-002','periodResult.SourceInputsClosed && qCorrRouteClosed','HeatingOperatingVolumeFlowCubicMetresPerHour=hOperatingFlow','DailyRltRuntimeHours=dailyRltVector','MonthlyUsageDays=usageDaysVector']:
    contains(calc57,token,'h5057_calc_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['H5057AirHeatingTopology','CentralOutdoorAirIndirect','CentralOutdoorAirDirect','CentralOutdoorAirCombined','CentralMixedAir','CentralRecirculation','H5057AirDistributionLossKind','H5057FrostPreheaterControlKind','MonthlyControlledIntervals','EAW-H5056-AIR-030']:
    contains(contracts57,token,'h5057_contract_'+hashlib.md5(token.encode()).hexdigest()[:8])

# H5056 §11 / frost equations.
kern='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs'; air='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AirHeatingCalculator.cs'; sem='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AirRltSourceSemantics.cs'
for n in [178,179,180,181,182,183,184,187,188,190,193,194,195,192,196,258]:
    contains(kern,'Eq'+str(n),'kernel_eq_'+str(n))
for token in ['SourceExactIndirectProfileId','EAW-H5057-XSTD-015','EAW-H5056-AIR-024','EAW-H5056-AIR-028','EAW-H5056-AIR-029','EAW-H5056-AIR-030','Eq180AirHeatingEmissionLoss','Eq181AirDistributionLossInsideConditionedZone','Eq182AirDistributionLossOutsideConditionedZone','Eq183AirDistributionLossDefault','Eq184AirHeatingTransferLoss','recoverable[m] = emission[m] + distribution[m]','Eq188IndirectAirHeatingSupply','CalculateFrostEvidence','Eq190To191FrostMinimumSupplyTemperature','Eq193FrostPreheaterPowerKilowatts','Eq192UncontrolledFrostPreheaterEnergy','Eq196ControlledFrostPreheaterEnergy']:
    contains(air,token,'air_'+hashlib.md5(token.encode()).hexdigest()[:8])
absent(kern,'AirHeatingFinalEnergy(','no_generic_air_efficiency_product')
for finding in ['AUD-H5056-024','AUD-H5056-025','AUD-H5056-026','AUD-H5056-027','AUD-H5056-028','AUD-H5056-029','AUD-H5056-030','AUD-H5056-039','AUD-H5056-040','AUD-H5056-041','AUD-H5057-015','PH56-H5056-002']:
    contains(sem,finding,'semantic_'+finding)

# Integration before generator/final balance and Eq26/Eq74 propagation.
hcalc='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs'; full='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs'; hc='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs'
for token in ['H5056AirHeatingCalculator.Resolve','rltDefinitions','H5057RltResult? rlt']:
    contains(hcalc,token,'integration_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['H5056AirHeatingCalculation? airHeating','airHeating.RecoverableLoss','airHeating.TotalLoss','airHeating.DirectSupply','airHeating.IndirectSupply','airHeating.SourceClosed','AirHeating = airHeating']:
    contains(full,token,'full_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['AirHeatingLosses','AirHeatingRecoverableLosses','AirHeatingDirectSupply','AirHeatingIndirectSupply','FrostProtectionFinalEnergyElectricity','HumidificationFinalEnergyDistrictSteam','HumidificationSourceClosed']:
    contains(hc,token,'ledger_'+token)

# Humidification exact tables/routes.
rltc='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs'
for token in ['ContactOrTrickle','RecirculatingSpray','HighPressure','0.01','0.20','0.04','0.35','0.50','6.0','8.0','EAW-H5056-HUM-061']:
    contains(rltc,token,'table61_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['1.16','1.51','1.45','1.44','1.55','GaseousFossil','LiquidFossil','DistrictSteam','Eq258EvaporativeHumidifierPumpEnergy','SteamHumidificationFinalEnergy','HumidificationFinalEnergyElectricity','HumidificationFinalEnergyGaseousFossil','HumidificationFinalEnergyLiquidFossil','HumidificationFinalEnergyDistrictSteam','independently of QSt,RLT']:
    contains(rltc,token,'humid_'+hashlib.md5(token.encode()).hexdigest()[:8])
absent(rltc,'ElectricSteamEndEnergyFactor','no_global_116_constant')
# H5050 carrier handoff.
h50='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs'
# Cross-standard H5057 closure must include the source-surface state at the final H5050 predicate.
h50mat='src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs'
contains(h50mat,'&& h5057.SourceSurfaceClosed','h5057_final_closure_source_surface')

for token in ['AddHumidificationCarrierFlows','HumidificationFinalEnergyElectricity','HumidificationFinalEnergyGaseousFossil','HumidificationFinalEnergyLiquidFossil','HumidificationFinalEnergyDistrictSteam','EAW-H5050-HUM-STEAM-CARRIER','EAW-H5050-HUM-CONSERVATION','The energy is not relabelled as district heat']:
    contains(h50,token,'h5050_'+hashlib.md5(token.encode()).hexdigest()[:8])

# Annex D preservation of init-only fields.
ad='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs'
for token in ['AirHeatingLosses','AirHeatingRecoverableLosses','AirHeatingDirectSupply','AirHeatingIndirectSupply','FrostProtectionFinalEnergyElectricity','HumidificationFinalEnergyElectricity','HumidificationFinalEnergyGaseousFossil','HumidificationFinalEnergyLiquidFossil','HumidificationFinalEnergyDistrictSteam','GenerationFinalEnergyHydrogenHeating','PhotovoltaicDirectUse','PhotovoltaicStorageDischarge','PhotovoltaicExport','PhotovoltaicAllocation','H5056PhotovoltaicAllocationLedger? Scale']:
    contains(ad,token,'annexd_'+hashlib.md5(token.encode()).hexdigest()[:8])

# GH runtime binding.
ghr='src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'; goo_rel='src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs'; enums_rel='src/IVANCALC.Eaw.Grasshopper/Enums/FrozenEnums.cs'
for token in ['H5057AirHeatingDefinition? AirHeating','H5057FrostProtectionDefinition? FrostProtection']:
    contains(goo_rel,token,'ghgoo_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['public enum AirHeatingTopology','public enum AirDistributionLossKind','public enum FrostPreheaterControlKind']:
    contains(enums_rel,token,'ghenum_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['Heat Recovery Efficiency','H5057AirHeatingDefinition','H5057FrostProtectionDefinition','data.AirHeating','data.FrostProtection','H5056HumidificationCatalog.ResolveTable61','EAW-H5056-AIR-028','EAW-H5056-AIR-029','EAW-H5056-AIR-030']:
    contains(ghr,token,'ghruntime_'+hashlib.md5(token.encode()).hexdigest()[:8])

# Dedicated discriminator source and no target fitting.
test='tests/IVANCALC.Eaw.H5056.Phase56.Tests/Program.cs'
for token in ['1884.96','4.794','479.4','4.0','1.16','1.51','1.45','1.44','1.55','EAW-H5056-AIR-028','EAW-H5056-AIR-029','EAW-H5056-AIR-030','EAW-H5057-XSTD-015']:
    contains(test,token,'test_'+hashlib.md5(token.encode()).hexdigest()[:8])
for token in ['ExpectedMonthlyHEBKWh','Table50','target-derived','target fitting']:
    check('phase56_no_target_'+hashlib.md5(token.encode()).hexdigest()[:8],token not in text(test),token)

# Package/source hygiene now; bin/obj are cleaned before final packaging and checked again by gate wrapper.
pdf=[p for p in root.rglob('*.pdf') if 'artifacts' not in p.parts]
# The package may contain user-authored/non-normative PDFs historically; hard block only Austrian Standards filenames.
licensed=[p for p in pdf if re.search(r'(H\s*5056|OENORM|ÖNORM|Austrian)',p.name,re.I)]
check('licensed_normative_pdf_absent',not licensed,str([str(p.relative_to(root)) for p in licensed]))

out={'schemaVersion':'AT2025-H5056-Phase5.6-SourceGate-v1','release':release,'passed':not errors,'checkCount':len(checks),'passedCount':sum(x['passed'] for x in checks),'failedCount':len(errors),'checks':checks,'errors':errors,'grasshopperContractFingerprint':fp}
(art/'PHASE5_6_SOURCE_AUDIT.json').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
log='\n'.join([f"{'PASS' if c['passed'] else 'FAIL'} | {c['name']} | {c['detail']}" for c in checks])+('\n' if checks else '')
(art/'logs/source-static-gate.log').write_text(log,encoding='utf-8')
print(f"PHASE 5.6 SOURCE GATE {'PASS' if not errors else 'FAIL'} | {sum(x['passed'] for x in checks)}/{len(checks)}")
if errors:
    for e in errors: print('FAIL |',e)
    sys.exit(1)
