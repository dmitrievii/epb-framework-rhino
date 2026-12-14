from pathlib import Path
import json, re, sys
ROOT=Path(__file__).resolve().parents[1]
OLD=ROOT.parent/'IVANCALC_Eaw_v0_6_0_alpha_6_h5056_numerical_closure'
checks=[]
def ck(name, condition, detail=''):
    checks.append((name,bool(condition),detail))
def text(rel): return (ROOT/rel).read_text(encoding='utf-8-sig')

factors=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ConversionFactorCatalog.cs')
for carrier,row in {
 'SolidFossil':'1.46, 1.46, 0.00, 360.0', 'LiquidFossil':'1.20, 1.20, 0.00, 271.0',
 'GaseousFossil':'1.10, 1.10, 0.00, 201.0', 'SolidBiogenic':'1.13, 0.10, 1.03, 9.0',
 'Electricity':'1.43, 0.43, 1.00, 74.0', 'DistrictHeatRenewable':'1.27, 0.07, 1.20, 25.0',
 'DistrictHeatNonRenewable':'1.19, 0.80, 0.39, 118.0', 'DistrictHeatChp':'0.71, 0.05, 0.66, 22.0',
 'WasteHeat':'0.30, 0.00, 0.30, 22.0'}.items():
    ck('factor '+carrier, f'H5050EnergyCarrier.{carrier} => new({row}' in factors)

coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050NormativeCoverage.cs')
ck('H5050 executable/source separation','IsExecutableSourceSurfaceClosed' in coverage and 'IsSourceSurfaceClosed' in coverage)
ck('H5050 numerical acceptance false','public static bool IsNumericallyAccepted => false;' in coverage)
ck('H5050 open BSB row','"H5050-5-BSB"' in coverage and 'true, false' in coverage)
ck('H5050 open scenario materialization','all RK real/reference/max scenarios are not yet produced' in coverage)

flow=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs')
ck('no arbitrary NWG 10 fallback','return 10.0' not in flow and ': 10.0' not in flow)
ck('missing BSB diagnostic','EAW-H5050-UPSTREAM-BSB' in flow)
scenario=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ScenarioCalculator.cs')
ck('monthly onsite generation allocation','netElectricity' in scenario and 'electricityGeneration' in scenario and 'export[month]' in scenario)
ck('monthly factor profile','factorResolver(carrier)[month]' in scenario)
final=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050FinalEnergyCalculator.cs')
ck('typed six scenario API','CalculateScenarioSet' in final and 'Enum.GetValues<H5050ScenarioKind>()' in final)
ck('current scenario only not substituted','new[] { scenario }' in final and 'does not assert' not in final)
ck('no fixed electricity primary factor allowance','allowableFinal * 1.43' not in final and 'dominantFactor' not in final)

exact=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ExactDefaultCatalog.cs')
ck('H5056 no blanket exact closure','metadata.PreBalanceInputTranscribed && metadata.FullSystemInputTranscribed && defaults.SourceInputsClosed' in exact)
full=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
ck('H5056 physical emission power','RoomControlLossWattsPerSquareMetre' in full and 'EmitterLossWattsPerSquareMetre' in full)
ck('H5056 physical pipe loss','PipeHeatEmissionWattsPerMetreKelvin' in full and 'heatingPipeLength' in full)

orch=text('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs')
pos56=orch.find('CompleteSystemCalculation')
pos50=orch.find('H 5050 Final aggregation')
ck('orchestration order H5056 before H5050',pos56>=0 and pos50>pos56)
ck('H5050 internal no public component',not (ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/H5050Component.cs').exists())

new_components=sorted(p.name for p in (ROOT/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs'))
old_components=sorted(p.name for p in (OLD/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs'))
ck('public component file set unchanged',new_components==old_components,f'new={len(new_components)}, old={len(old_components)}')

manifest=json.loads((ROOT/'validation/H5050_2_2025/h5050-2-validation-manifest.json').read_text())
ck('H5050-2 44 variants registered',manifest['summary']['validationVariantsRegistered']==44)
ck('H5050-2 targets not fabricated',manifest['summary']['numericTargetsTranscribed']==0 and manifest['summary']['numericallyAccepted']==0)

# Production source must not read validation folders or known target JSON.
production='\n'.join(p.read_text(encoding='utf-8-sig',errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
ck('no validation target lookup in production','validation/H5050_2_2025' not in production and 'h5050-2-validation-manifest.json' not in production)

props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ck('alpha7 version props','<VersionSuffix>alpha.7</VersionSuffix>' in props)
ck('alpha7 GHA version','0.6.0-alpha.7' in gh and 'IVANCALC.Eaw-0.6.0-alpha.7-rhino8-net8.gha' in gh)

failed=[x for x in checks if not x[1]]
for name,ok,detail in checks: print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
print(f'Checks: {len(checks)}, failed: {len(failed)}')
sys.exit(1 if failed else 0)
