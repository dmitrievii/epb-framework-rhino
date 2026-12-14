#!/usr/bin/env python3
from pathlib import Path
import json, hashlib, re, sys
ROOT=Path(__file__).resolve().parents[1]
ART=ROOT/'artifacts/phase5.9-h5056-annex-ab-section18-cross-standard-coupling'
ART.mkdir(parents=True,exist_ok=True)
checks=[]
def check(name, cond, detail=''):
    checks.append({'name':name,'pass':bool(cond),'detail':detail})
def text(rel): return (ROOT/rel).read_text(encoding='utf-8',errors='ignore')
def exists(rel): return (ROOT/rel).exists()
release='0.6.0-alpha.87-phase5.9-h5056-annex-ab-section18-cross-standard-coupling'
# Release / solution
check('release Directory.Build.props', '<VersionPrefix>0.6.0</VersionPrefix>' in text('Directory.Build.props') and '<VersionSuffix>alpha.87-phase5.9-h5056-annex-ab-section18-cross-standard-coupling</VersionSuffix>' in text('Directory.Build.props'))
check('release GH csproj', release in text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
check('alpha87 version', '<Version>0.6.0-alpha.87</Version>' in text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
check('alpha87 fileversion', '<FileVersion>0.6.0.87</FileVersion>' in text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
check('Phase59 solution', exists('history/solutions/Phase59.All.sln'))
check('Phase59 validation project', exists('tools/IVANCALC.Eaw.H5056.Phase59AnnexABSection18Validation/IVANCALC.Eaw.H5056.Phase59AnnexABSection18Validation.csproj'))
# Annex A
annexa='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexASurfaceHeatingCoupling.cs'
a=text(annexa)
for tok in ['AT2025-H5056-ANNEX-A-SURFACE-HEATING-v1','EqA2EquivalentSurfaceTemperature','EqA1CorrectionFactor','ReducedCorrectionFactor','TransmissionHeatTransferHeating','TotalHeatTransferHeating','BoundaryType.OutdoorAir']:
    check('Annex A '+tok, tok in a)
for code in range(1,7): check(f'Annex A blocker {code:03d}',f'EAW-H5056-ANNEXA-{code:03d}' in a)
check('Annex A old helper removed', 'SurfaceHeatingCorrectionFactor' not in text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs'))
check('Annex A orchestrator integration', 'H5056AnnexASurfaceHeatingCoupling.Apply' in text('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs'))
check('Annex A H5050 integration', 'H5056AnnexASurfaceHeatingCoupling.Apply' in text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs'))
check('Annex A H5050 diagnostics fail closed', 'annexAErrors' in text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs') and 'DiagnosticSeverity.Error' in text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs'))
# Annex B
annexb='src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexBAbsorptionFeedback.cs'
b=text(annexb)
for tok in ['AT2025-H5056-ANNEX-B-ABSORPTION-TWO-PASS-v1','1.05','BuildAdditionalGenerationHeat','ComputeMonthlyFeedback','IncrementalGenerationLossKilowattHours','AdjustedAbsorptionHeatKilowattHours','EAW-H5056-ANNEXB-002']:
    check('Annex B '+tok, tok in b)
fs=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
hd=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs')
check('Annex B generation-only FullSystem input', 'annexBAdditionalGenerationHeat' in fs)
check('Annex B generation load adds extra', 'requiredH[i] + Math.Max(0.0, annexBAdditionalGenerationHeat[i])' in fs)
check('Annex B building Eq14/15 not directly altered by name', fs.count('annexBAdditionalGenerationHeat') >= 3)
check('Annex B AnnexD propagation', 'annexBAdditionalGenerationHeat' in hd)
orch=text('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs')
scen=text('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs')
for label,src in [('orchestrator',orch),('H5050 scenarios',scen)]:
    check('Annex B '+label+' build extra','BuildAdditionalGenerationHeat' in src)
    check('Annex B '+label+' apply feedback','H5056AnnexBAbsorptionFeedbackCalculator.Apply' in src)
check('Annex B old fake helper removed','AbsorptionChillerDrivingHeat' not in text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs'))
# Section 18
s18=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056Section18BoilerDefaults.cs')
row_ids=re.findall(r'"(T(?:65|66|67)-[A-Z0-9+\-]+)"',s18)
check('§18 42 source rows',len(row_ids)==42,f'rows={len(row_ids)}')
check('§18 42 unique rows',len(set(row_ids))==42,f'unique={len(set(row_ids))}')
for table,expected in [(65,16),(66,11),(67,15)]: check(f'Table {table} row count',sum(x.startswith(f'T{table}-') for x in row_ids)==expected)
for fam in ['Standard','LowTemperature','Condensing','CombinationInstantaneous','SolidHandFed','PelletAutomatic','PelletCondensing','WoodChipAutomatic']:
    check('§18 family '+fam, fam in s18)
for tok in ['Math.Clamp(selector.NominalPowerKilowatts, 10.0, 400.0)','Math.Log10(p)','row.A + row.B * log','row.C.Value + row.D.Value * log','row.E - row.F * log','EAW-H5056-S18-001','EAW-H5056-S18-004']:
    check('§18 '+tok,tok in s18)
check('§18 nullable eta30','double? EfficiencyAtThirtyPercent' in s18)
check('§18 missing C/D source-open','eta30.HasValue' in s18 and 'SourceInputsClosed' in s18)
check('Full system §18 selector', 'Section18BoilerSelector' in fs)
check('Full system §18 fuel mismatch blocker', 'EAW-H5056-S18-005' in fs)
check('Full system §18 missing eta30 blocker', 'EAW-H5056-S18-002' in fs)
# Oil/Table18
contracts=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs')
defs=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs')
check('HeatingOil H5056 carrier','HeatingOil' in contracts)
check('Table18 oil 1.06','H5056EnergyCarrier.HeatingOil => 1.06' in defs)
check('HeatingOil H5050 mapping','H5056EnergyCarrier.HeatingOil' in text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs') and 'LiquidFossil' in text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs'))
# GH boiler physical contract
gh=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs')
enums=text('src/IVANCALC.Eaw.Grasshopper/Enums/FrozenEnums.cs')
check('GH BoilerType enum','public enum BoilerType' in enums)
for v in ['Standard','LowTemperature','Condensing','CombinationInstantaneous','SolidHandFed','PelletAutomatic','PelletCondensing','WoodChipAutomatic']:
    check('GH BoilerType '+v, v in enums[enums.find('public enum BoilerType'):enums.find('public enum ChpLoadControl')])
for idx,name in [(0,'ghFuel'),(1,'boilerType'),(2,'year'),(3,'power'),(4,'combined'),(5,'smallStorage'),(6,'location')]:
    check(f'GH boiler input {idx} {name}', f'da, {idx}' in gh[gh.find('private static void SolveBoiler'):gh.find('private static void SolveHeatPump')])
check('GH old Boiler Type ID gone','Boiler Type ID' not in gh[gh.find('private static void SolveBoiler'):gh.find('private static void SolveHeatPump')])
check('GH old Year Class ID gone','Year Class ID' not in gh[gh.find('private static void SolveBoiler'):gh.find('private static void SolveHeatPump')])
check('GH §18 selector propagated','Section18BoilerSelector = selector' in gh)
check('GH oil fail-closed warning','EAW-GH-BOILER-019' in gh)
# Contract counts and fingerprint
comp=json.loads(text('specification/phase4/grasshopper_component_contract_v1.json'))
enumj=json.loads(text('specification/phase4/grasshopper_enum_contract_v1.json'))
goo=json.loads(text('specification/phase4/grasshopper_typed_goo_contract_v1.json'))
# handle structures flexibly
components=comp.get('components',[]); enumsj=enumj.get('enums',[]); goos=goo.get('gooTypes',goo.get('types',[]))
check('GH components 51',len(components)==51,f'{len(components)}')
check('GH enums 55',len(enumsj)==55,f'{len(enumsj)}')
check('GH goo 43',len(goos)==43,f'{len(goos)}')
params=sum(len(c.get('inputs',[]))+len(c.get('outputs',[])) for c in components)
check('GH parameters 409',params==409,f'{params}')
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
check('GH runtime enum count 55','EnumCount = 55' in runtime)
check('GH fingerprint alpha87','7a997856dff1c65d47ad2e0c4bb2466f58cd0910a87d005840566571bd6019b0' in runtime)
# Coverage / Annex E
coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
for cid,state in [('H5056-A','ImplementedParametric'),('H5056-B','ImplementedParametric'),('H5056-S18','ImplementedParametric'),('H5056-E','RegisteredFailClosed')]:
    check(f'coverage {cid} {state}', cid in coverage and state in coverage)
check('Annex E no production inference','NAQ-H5056-025' in coverage or 'normative/informative' in coverage.lower())
# Dedicated tests
p59=text('tools/IVANCALC.Eaw.H5056.Phase59AnnexABSection18Validation/Program.cs')
for token in ['Rows.Count == 42','29.375','1.46875','697.5','ComputeMonthlyFeedback(100, 10, 13)','105','108','RegisteredFailClosed']:
    check('Phase59 discriminator '+token, token in p59)
# prior invariants representative
for rel,toks in [
 ('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs',['125']),
 ('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056Section15ChpCalculator.cs',['CarrierConservation']),
 ('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056Section16BuildingElectricity.cs',['Chp','Photovoltaic']),
]:
    if exists(rel):
        src=text(rel)
        check('prior invariant '+rel, all(t in src for t in toks), ','.join(toks))
# no forbidden bundled material in source tree
normpdf=[p for p in ROOT.rglob('*.pdf') if 'OENORM_' in p.name.upper() or 'ÖNORM' in p.name.upper()]
check('no licensed normative PDFs',len(normpdf)==0,f'count={len(normpdf)}')
sdk=[p for p in ROOT.rglob('dotnet-sdk-*.tar.gz')]
check('no bundled SDK',len(sdk)==0,f'count={len(sdk)}')
# project/solution counts
csprojs=[p for p in ROOT.rglob('*.csproj') if 'bin' not in p.parts and 'obj' not in p.parts]
entries=sum(1 for l in text('history/solutions/Phase59.All.sln').splitlines() if l.startswith('Project('))
check('89 csproj',len(csprojs)==89,f'{len(csprojs)}')
check('92 solution entries',entries==92,f'{entries}')
passed=sum(c['pass'] for c in checks)
result={'schemaVersion':'AT2025-Phase5.9-SourceAudit-v1','release':release,'status':'PASS' if passed==len(checks) else 'FAIL','checksPassed':passed,'checksTotal':len(checks),'checks':checks}
(ART/'PHASE5_9_SOURCE_AUDIT.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
for c in checks:
    print(('PASS' if c['pass'] else 'FAIL'), '|', c['name'], ('| '+c['detail'] if c['detail'] else ''))
print(f"PHASE5.9 SOURCE AUDIT {result['status']} {passed}/{len(checks)}")
sys.exit(0 if result['status']=='PASS' else 1)
