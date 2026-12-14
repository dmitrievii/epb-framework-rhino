#!/usr/bin/env python3
from pathlib import Path
import csv, json, re, sys
root=Path(__file__).resolve().parents[1]
release='0.6.0-alpha.86-phase5.8-h5056-chp-fuel-cell-multi-generator-carrier-allocation'
fingerprint='4e566a1295897ecfd9a58ab1656ba3908b1be6272a0dbdfb257f4a6bb410caa3'
checks=[]
def chk(name, ok, detail=''):
    checks.append({'name':name,'pass':bool(ok),'detail':str(detail)})
def txt(rel): return (root/rel).read_text(encoding='utf-8')
def has(rel, token, name=None):
    s=txt(rel); chk(name or ('token_'+rel.replace('/','_')+'_'+re.sub(r'[^A-Za-z0-9]+','_',token)[:40]), token in s, token)
def absent(rel, token, name=None):
    s=txt(rel); chk(name or ('absent_'+rel.replace('/','_')+'_'+re.sub(r'[^A-Za-z0-9]+','_',token)[:40]), token not in s, token)

# release/version surface
has('Directory.Build.props','<VersionSuffix>alpha.86-phase5.8-h5056-chp-fuel-cell-multi-generator-carrier-allocation</VersionSuffix>','version_suffix')
rt='src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs'
for t in [release,fingerprint,'CanonicalComponentCount = 51','TypedGooCount = 43','EnumCount = 54','LegacyComponentCount = 0']:
    has(rt,t)
cs='src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'
for t in ['<Version>0.6.0-alpha.86</Version>','<FileVersion>0.6.0.86</FileVersion>',release+'+OIB-RL6-2025+AT2025-rebaseline',release+'-rhino8-net8.gha']:
    has(cs,t)
for name in ['grasshopper_component_contract_v1.json','grasshopper_typed_goo_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_catalog_id_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_clean_runtime_policy_v1.json']:
    j=json.loads(txt('specification/phase4/'+name)); chk('json_release_'+name,j.get('release')==release,j.get('release'))
comp=json.loads(txt('specification/phase4/grasshopper_component_contract_v1.json'))
goo=json.loads(txt('specification/phase4/grasshopper_typed_goo_contract_v1.json'))
enums=json.loads(txt('specification/phase4/grasshopper_enum_contract_v1.json'))
chk('gh_component_count_51',len(comp['components'])==51,len(comp['components']))
chk('gh_goo_count_43',len(goo['gooTypes'])==43,len(goo['gooTypes']))
chk('gh_enum_count_54',len(enums['enums'])==54,len(enums['enums']))
params=list(csv.DictReader((root/'specification/phase4/grasshopper_parameter_registry_v1.csv').open(encoding='utf-8-sig')))
chk('gh_parameter_count_408',len(params)==408,len(params))
chp=next(c for c in comp['components'] if c.get('contractId')=='eaw.renewable.chp-fuel-cell')
chk('gh_chp_input_count_7',len(chp['inputs'])==7,len(chp['inputs']))
chk('gh_chp_slot_layout',[x['name'] for x in chp['inputs']]==['Technology','Fuel','Thermal Power','Electrical Power','Backup Generator','Load Control','Operating Mode'],[x['name'] for x in chp['inputs']])
chk('gh_chp_load_control_required',chp['inputs'][5].get('required') is True and chp['inputs'][5].get('enumId')=='ChpLoadControl',chp['inputs'][5])
chk('gh_chp_load_control_enum',any(e.get('enumId')=='ChpLoadControl' and [v.get('name') for v in e.get('values',[])]==['NonModulating','Modulating'] for e in enums['enums']))
has('specification/phase4/GRASSHOPPER_COMPONENT_CONTRACT_FREEZE_v1.md','| 5 | Load Control | Enum `ChpLoadControl`')
has('src/IVANCALC.Eaw.Grasshopper/Enums/FrozenEnums.cs','public enum ChpLoadControl')
p43='src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'
for t in ['EAW-GH-CHP-044','ChpLoadControl.Modulating','loadControl.ToString(), mode.ToString(), false']:
    has(p43,t)

# Section 15 source semantics / AUD-042..044
chps='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ChpSourceSemantics.cs'
for t in ['Section15ProfileId','Table58BlockedProfileId','EAW-H5056-CHP-044','AUD-H5056-044','AUD-H5056-045','AUD-H5056-046','AUD-H5056-047','Table68FuelCellFullLoad','Eq292CombinedOperatingTimeHours','Eq297CombinedLoadFactor','Eq285CombinedLossNonModulating','Eq306CombinedElectricityGeneration','CalculateNonModulatingCombinedMonth','CalculateModulatingCombinedMonthBlocked','CarrierConservationResidualKilowattHours','generated electricity is a co-product','No Table-59 target-derived coefficient is admitted']:
    has(chps,t)
full='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs'
has(full,'H5056ChpSourceSemantics.RequireProductionExecutionAllowed(definition.Preset);')
has(full,'EAW-H5056-CHP-CONTRACT')
absent(full,'hydrogenInput = fuelCellThermal /','old_table58_hydrogen_heuristic_removed')
absent(full,'gasEfficiency = Math.Clamp(0.5 *','old_table58_average_backup_removed')
absent(full,'ChpEnergyBalance(requiredTotal','old_scalar_chp_proxy_not_used')
cat='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs'
for t in ['H5056ChpSourceSemantics.OpenFindingIdsForPreset(Preset)','H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(Preset)']:
    has(cat,t)
chk('repaired_findings_not_open_in_fuelcell_catalog','AUD-H5056-042' not in txt(cat) and 'AUD-H5056-043' not in txt(cat),'042/043 absent from open readiness list')
has('PHASE3_33_HYDROGEN_FUEL_CELL_STATUS.md','HISTORICAL / SUPERSEDED BY PHASE 5.8')

# §16 aggregate CHP + PV allocation / AUD-048
ons='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050OnSiteElectricitySemantics.cs'
for t in ['Eq.(311)-(316)','chpGrossGenerationKilowattHours + photovoltaicGrossGenerationKilowattHours','Math.Max(0.0, produced - buildingElectricityDemandKilowattHours)','var direct = produced - exported','componentClosed','component attribution remains source-open','ChpTechnicalExport','PhotovoltaicTechnicalExport']:
    has(ons,t)
hc='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs'
for t in ['OnSiteElectricityAllocation','TechnicalOnSiteElectricityExport','ChpTechnicalExport']:
    has(hc,t)
hs='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs'
for t in ['H5050OnSiteElectricitySemantics.AllocateMonth','OnSiteElectricityAllocation = section16Allocation','TechnicalOnSiteElectricityExport','ChpTechnicalExport = section16Allocation.ChpTechnicalExport']:
    has(hs,t)
# Carrier-resolved multi-generator handoff already present and guarded
hf='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs'
for t in ['HasExplicitGenerationCarrierLedger','AddExplicitGenerationCarrierFlows','GenerationFinalEnergyHydrogenHeating','GenerationFinalEnergyHydrogenDhw','H5050EnergyCarrier.Hydrogen','H5050EnergyCarrier.GaseousFossil']:
    has(hf,t)

# §17 Eq322-324 / AUD-049
kern='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs'
for t in ['Eq322SpecificAnnualHeatingTechnologyEnergyDemand','Eq323SpecificAnnualSpaceHeatingTechnologyEnergyDemand','Eq324SpecificAnnualDhwTechnologyEnergyDemand']:
    has(kern,t)
contracts='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs'
for t in ['H5056Section17Indicators','Section17Indicators']:
    has(contracts,t)
has(full,'Section17Indicators = section17')
has('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs','Section17Indicators = full.Section17Indicators')

# coverage claims are narrowed to the Phase-5.8 evidence boundary
cov='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs'
for t in ['Phase-5.8 typed §15 source boundary','full Eq.261-310 Table-59 acceptance is not claimed','Phase-5.8 Eq.311-316 aggregate CHP+PV','Eq.317-324 equation kernel']:
    has(cov,t)

# Table59 validation boundary / AUD-TEST-009
bpath=root/'artifacts/phase5.8-h5056-chp-fuel-cell-multi-generator-carrier-allocation/TABLE59_VALIDATION_BOUNDARY.json'
chk('table59_boundary_exists',bpath.exists(),bpath)
if bpath.exists():
    b=json.loads(bpath.read_text(encoding='utf-8'))
    chk('table59_validation_only',b.get('validationOnly') is True,b.get('validationOnly'))
    chk('table59_lookup_forbidden',b.get('productionLookupForbidden') is True,b.get('productionLookupForbidden'))
    chk('table59_monthly_24',b.get('monthlyCellCount')==24,b.get('monthlyCellCount'))
    chk('table59_annual_2',b.get('annualIndicatorCount')==2,b.get('annualIndicatorCount'))
    chk('table59_acceptance_blocked',b.get('strictNumericalAcceptance')=='BLOCKED_BY_NAQ_H5056_022',b.get('strictNumericalAcceptance'))
    chk('table59_rk_sum',abs(b['publishedMonthlyAnnualSumsKWh']['REAL_REFERENCE']-22697.05)<1e-8,b['publishedMonthlyAnnualSumsKWh'])
    chk('table59_sk_sum',abs(b['publishedMonthlyAnnualSumsKWh']['REAL_SITE']-29946.73)<1e-8,b['publishedMonthlyAnnualSumsKWh'])
    chk('table59_specific_values',b['publishedSpecificAnnualKWhPerM2a']=={'REAL_REFERENCE':118.21,'REAL_SITE':155.97},b['publishedSpecificAnnualKWhPerM2a'])
    chk('table59_cross_standard_conflict',abs(b['crossStandardConflict']['delta_kWhPerM2a']-0.06)<1e-12,b['crossStandardConflict'])

# discriminating compiled test source
pt='tests/IVANCALC.Eaw.H5056.Phase58.Tests/Program.cs'
for t in ['phase58Checks','57.232704402516','39.016814573465','fuel=heat+electricity+loss','modulating fuel-cell missing 50% efficiencies blocks','AUD-H5056-044','Eq313 CHP-only export','mixed CHP/PV component export remains source-open','Eq322','Eq323','Eq324']:
    has(pt,t)

# project/solution integrity
sol=txt('history/solutions/Phase58.All.sln')
chk('solution_entries_91',sol.count('\nProject(')==91,sol.count('\nProject('))
csprojs=[p for p in root.rglob('*.csproj') if 'bin' not in p.parts and 'obj' not in p.parts]
chk('csproj_count_88',len(csprojs)==88,len(csprojs))
chk('phase58_project_in_solution','IVANCALC.Eaw.H5056.Phase58.Tests' in sol,'Phase58 test project')

# retained high-value invariants from Phase 5.2-5.7
for rel,tokens in {
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs':['EAW-H5056-WS-033','Math.Pow'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpSourceSemantics.cs':['EAW-H5056-HP-RUNTIME-139'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AirHeatingCalculator.cs':['EAW-H5056-AIR-028','EAW-H5056-AIR-030'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs':['1.16','1.51','1.45','1.44','1.55'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056PhotovoltaicSourceSemantics.cs':['SolargebotPeakPowerKilowatts','CompensationPeakPowerKilowatts','OptimizationPeakPowerKilowatts'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs':['CompensationOnlyFinalEnergyDemand'],
}.items():
    for t in tokens: has(rel,t)

# licensed source hygiene; user-created technical query PDF is permitted
bad=[]
for p in root.rglob('*.pdf'):
    u=p.name.upper()
    if u.startswith('OENORM_') or u.startswith('ÖNORM_') or u.startswith('ONORM_'):
        bad.append(str(p.relative_to(root)))
chk('licensed_normative_pdfs_zero',not bad,bad)
sdk=[str(p.relative_to(root)) for p in root.rglob('dotnet-sdk-*.tar.gz')]
chk('sdk_not_bundled',not sdk,sdk)

failed=[c for c in checks if not c['pass']]
out={'schemaVersion':'1.0','release':release,'status':'PASS' if not failed else 'FAIL','checksPassed':len(checks)-len(failed),'checksTotal':len(checks),'failures':failed,'checks':checks}
art=root/'artifacts/phase5.8-h5056-chp-fuel-cell-multi-generator-carrier-allocation'; (art/'logs').mkdir(parents=True,exist_ok=True)
(art/'PHASE5_8_SOURCE_AUDIT.json').write_text(json.dumps(out,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
log='\n'.join(('PASS' if c['pass'] else 'FAIL')+' | '+c['name']+' | '+c['detail'] for c in checks)+'\nSUMMARY | %d/%d PASS\n'%(len(checks)-len(failed),len(checks))
(art/'logs/source-static-gate.log').write_text(log,encoding='utf-8')
print(log,end='')
sys.exit(1 if failed else 0)
