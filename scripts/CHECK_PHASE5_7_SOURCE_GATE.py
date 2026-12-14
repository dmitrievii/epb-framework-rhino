#!/usr/bin/env python3
from pathlib import Path
import json, re, sys
root=Path(__file__).resolve().parents[1]
release='0.6.0-alpha.85-phase5.7-h5056-pv-allocation-xmax-battery-boundary'
checks=[]
def chk(name, ok, detail=''):
    checks.append({'name':name,'pass':bool(ok),'detail':str(detail)})
def txt(rel): return (root/rel).read_text(encoding='utf-8')
def has(rel, token):
    s=txt(rel); chk('token_'+rel.replace('/','_')+'_'+str(abs(hash(token)))[:8], token in s, token)

# release/build surface
chk('runtime_release', release in txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs'), release)
chk('version_suffix', 'alpha.85-phase5.7-h5056-pv-allocation-xmax-battery-boundary' in txt('Directory.Build.props'))
for token in ['<Version>0.6.0-alpha.85</Version>','<FileVersion>0.6.0.85</FileVersion>',release+'+OIB-RL6-2025+AT2025-rebaseline',release+'-rhino8-net8.gha']:
    chk('gh_version_'+str(abs(hash(token)))[:8], token in txt('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'), token)
for name in ['grasshopper_component_contract_v1.json','grasshopper_typed_goo_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_catalog_id_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_clean_runtime_policy_v1.json']:
    j=json.loads(txt('specification/phase4/'+name)); chk('json_release_'+name,j.get('release')==release,j.get('release'))
sol=txt('history/solutions/Phase57.All.sln'); chk('solution_entries_90',sol.count('\nProject(')==90,sol.count('\nProject('))
chk('csproj_count_87',len([p for p in root.rglob('*.csproj') if 'bin' not in p.parts and 'obj' not in p.parts])==87,len([p for p in root.rglob('*.csproj') if 'bin' not in p.parts and 'obj' not in p.parts]))

# AUD-031 topology + Eq35 rows
cat='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs'
dhw='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056DhwLossCatalog.cs'
for preset in ['EfhPvDirectElectric','EfhPvDirectElectricBattery','EfhPvDirectElectricBatterySolarMandate','EfhPvDirectElectricBatterySolarMandateMonthlyConversion']:
    has(cat,preset); has(dhw,preset)
has(cat,'H5056SystemFeature.DhwStorage')
chk('pv_dhw_direct_electric_rows_4',txt(dhw).count('H5056DhwStorageType.DirectElectricPost1994') >= 4,txt(dhw).count('H5056DhwStorageType.DirectElectricPost1994'))
for token in ['immersion heater, insulated connections, conditioned location','same direct-electric DHW storage topology as Table 51']:
    has(dhw,token)

# H5056 PV source semantics / 3 parts
pv='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056PhotovoltaicSourceSemantics.cs'
for token in ['SourceExactPartitionProfileId','Part2PartitionReconciliationProfileId','OptimizationShareReconciliationProfileId','H5050AllocationBoundaryProfileId','SolargebotPeakPowerKilowatts','CompensationPeakPowerKilowatts','OptimizationPeakPowerKilowatts','1.44, 5.0, 0.0','0.0, 5.0, 0.0','no Part-2 target is read','overrides any validation-preset default']:
    has(pv,token)
chk('no_validation_default_kWp_constraint','authored PPK partitions total' not in txt(pv))
full='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs'
for token in ['PhotovoltaicAllocation = pvAllocation','MonthlyValues<EnergyKWh>? pvUsable','? null : MonthlyValues<EnergyKWh>.Zero','GrossSolargebot','GrossCompensation','GrossOptimization']:
    has(full,token)
contracts='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs'
has(contracts,'MonthlyValues<EnergyKWh>? PhotovoltaicUsableYield')

# H5050 typed flows and Eq205-222 boundary
hc='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050Contracts.cs'
for token in ['PhotovoltaicSolargebotGeneration','PhotovoltaicCompensationGeneration','PhotovoltaicOptimizationGeneration','PhotovoltaicMaximumCoverageFraction','PhotovoltaicElectricalStoragePresent','PhotovoltaicAllocationSourceClosed','H5050PhotovoltaicAllocationResult','CompensationOnlyFinalEnergyDemand','CompensationOnlyPrimaryEnergyDemand']:
    has(hc,token)
hf='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs'
for token in ['0.60','0.70','EAW-H5050-PV-XMAX-NWG','PhotovoltaicSolargebotGeneration','PhotovoltaicCompensationGeneration','PhotovoltaicOptimizationGeneration','EAW-H5050-PV-037']:
    has(hf,token)
hs='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs'
for token in ['EAW-H5050-PV-033','EAW-H5050-PV-032','Math.Min(grossTotal[month], coverable[month])','Math.Min(grossKomp[month], coverable[month])','0.80 *','MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero','!input.Ledger.PhotovoltaicElectricalStoragePresent','CompensationOnlyFinalEnergyDemand','PhotovoltaicAllocation = pvAllocation']:
    has(hs,token)
mat='src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs'
for token in ['CompensationOnlyFinalEnergy','CompensationOnlyPrimaryEnergy','Solargebot']:
    has(mat,token)

# GH materialization + audit
p43='src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'
for token in ['EAW-GH-PV-057','Phase 5.7','PeakPowerPartition']:
    has(p43,token)
p44='src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs'
for token in ['EEB_Komp','PVGrossSolG','PVGrossKomp','PVGrossOpt','PVCoverable','PVNetKomp']:
    has(p44,token)
p45='src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/AuditEvidenceComponentRuntime.cs'
for token in ['H5050_PV_EQ197_203','H5050_PV_EQ215_216','H5050_PV_EQ209_210','H5050_PV_EQ221_222','H5050_EEB_KOMP_EQ211_214']:
    has(p45,token)

# Discriminating tests
pt='tools/IVANCALC.Eaw.H5056.Phase57PvAllocationTests/Program.cs'
for token in ['857.0279970006179','xmax0.60.netPV','xmax0.70.netPV','separated.path2Final','moreSolargebot.path2Invariant','proportional.EEB','authoredArbitrary.totalKwp','legacy aggregate blocked','unresolved xmax blocked']:
    has(pt,token)
integ='tools/IVANCALC.Eaw.H5056.Phase57PvIntegrationValidation/Program.cs'
for token in ['4 presets x 2 climates','48 H5050 states','xmax','CompensationOnly','DhwStorage','857.027997']:
    has(integ,token)

# Retained phase invariants (representative source guards)
for rel,tokens in {
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCalculator.cs':['EAW-H5056-WS-033','Math.Pow'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpCalculator.cs':['EAW-H5056-HP-RUNTIME-139'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AirHeatingRltCalculator.cs':['EAW-H5056-AIR-028','EAW-H5056-AIR-030'],
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HumidificationCalculator.cs':['1.16','1.51','1.45','1.44','1.55'],
}.items():
    if (root/rel).exists():
        for t in tokens: has(rel,t)

# no licensed standard PDFs / build outputs in release candidate (build dirs allowed pre-clean; only report them now)
pdf_bad=[p for p in root.rglob('*.pdf') if ('OENORM' in p.name.upper() or 'ÖNORM' in p.name.upper() or 'standards' in [q.lower() for q in p.parts])]
chk('licensed_normative_pdfs_zero',len(pdf_bad)==0,[str(p.relative_to(root)) for p in pdf_bad])
legacy_hits=[]
for p in [root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs',root/'src/IVANCALC.Eaw.Orchestration']:
    files=[p] if p.is_file() else list(p.rglob('*.cs'))
    for f in files:
        s=f.read_text(encoding='utf-8')
        if 'H5050EnergyUse.PhotovoltaicGeneration' in s and f.name!='H5050ScenarioCalculator.cs': legacy_hits.append(str(f.relative_to(root)))
chk('no_legacy_aggregate_pv_producer',len(legacy_hits)==0,legacy_hits)

failed=[c for c in checks if not c['pass']]
out={'schemaVersion':'1.0','release':release,'status':'PASS' if not failed else 'FAIL','checksPassed':len(checks)-len(failed),'checksTotal':len(checks),'failures':failed,'checks':checks}
art=root/'artifacts/phase5.7-h5056-pv-allocation-xmax-battery-boundary'; art.mkdir(parents=True,exist_ok=True); (art/'logs').mkdir(exist_ok=True)
(art/'PHASE5_7_SOURCE_AUDIT.json').write_text(json.dumps(out,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
log='\n'.join(('PASS' if c['pass'] else 'FAIL')+' | '+c['name']+' | '+c['detail'] for c in checks)+'\nSUMMARY | %d/%d PASS\n'%(len(checks)-len(failed),len(checks))
(art/'logs/source-static-gate.log').write_text(log,encoding='utf-8')
print(log,end='')
sys.exit(1 if failed else 0)
