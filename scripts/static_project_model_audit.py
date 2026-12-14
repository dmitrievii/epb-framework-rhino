from pathlib import Path
import csv,json,re,sys
from jsonschema import Draft202012Validator,FormatChecker
root=Path(__file__).resolve().parents[1]
errors=[]
schema=json.loads((root/'normative-data/schemas/eaw-project.schema.json').read_text(encoding='utf-8'))
validator=Draft202012Validator(schema,format_checker=FormatChecker())
for name in ('minimal-project.contract-example.json','invalid-project.semantic-example.json'):
    value=json.loads((root/'examples'/name).read_text(encoding='utf-8'))
    found=sorted(validator.iter_errors(value),key=lambda x:list(x.path))
    if found: errors.append(f'{name} schema: {found[0].message}')
valid=json.loads((root/'examples/minimal-project.contract-example.json').read_text(encoding='utf-8'))
if valid.get('schemaVersion')!='1.5.0': errors.append('valid example schema version')
if not isinstance(valid.get('projectId'),str): errors.append('identifiers are not scalar strings')
if 'zoneTransfers' not in valid.get('externalBalanceTransfers',{}): errors.append('zone-specific transfer contract missing')
if abs(sum(x['conditionedGrossFloorAreaSquareMetres'] for x in valid['useZones'])-valid['building']['conditionedGrossFloorAreaSquareMetres'])>1e-12: errors.append('valid example area closure')
if abs(sum(x['conditionedGrossVolumeCubicMetres'] for x in valid['useZones'])-valid['building']['conditionedGrossVolumeCubicMetres'])>1e-12: errors.append('valid example volume closure')
external_area=sum(x['areaSquareMetres'] for x in valid['opaqueElements'] if not x['boundaryType'].startswith('conditionedAdjacent'))+sum(x['grossAreaSquareMetres'] for x in valid['transparentElements'] if not x['boundaryType'].startswith('conditionedAdjacent'))
if abs(external_area-valid['building']['thermalEnvelopeAreaSquareMetres'])>1e-12: errors.append('valid example envelope closure')
if not any(x['linearThermalTransmittanceWattsPerMetreKelvin']<0 for x in valid['linearThermalBridges']): errors.append('signed psi example missing')
if not any(x['pointThermalTransmittanceWattsPerKelvin']<0 for x in valid['pointThermalBridges']): errors.append('signed chi example missing')
with (root/'specification/diagnostic_code_register.csv').open(encoding='utf-8-sig',newline='') as f: register=list(csv.DictReader(f))
registered={x['code'] for x in register}
if len(registered)!=len(register): errors.append('duplicate diagnostic registry codes')
source_codes=set()
for p in (root/'src').rglob('*.cs'):
    source_codes.update(re.findall(r'"(EAW-[A-Z]+(?:-[A-Z]+)*-\d{3})"',p.read_text(encoding='utf-8')))
if source_codes-registered: errors.append('unregistered source diagnostics: '+','.join(sorted(source_codes-registered)))
if registered-source_codes: errors.append('registry diagnostics absent from source: '+','.join(sorted(registered-source_codes)))
expected=json.loads((root/'examples/invalid-project.expected-diagnostics.json').read_text(encoding='utf-8'))
if set(expected['expectedErrorCodes'])-registered: errors.append('invalid-example expected diagnostics are unregistered')
test_text=(root/'tests/IVANCALC.Eaw.ProjectModel.Tests/Program.cs').read_text(encoding='utf-8')
for code in expected['expectedErrorCodes']:
    if code not in test_text: errors.append('missing executable assertion for '+code)
required=[
'src/IVANCALC.Eaw.Core/Model/EawProject.cs',
'src/IVANCALC.Eaw.Core/Preparation/EawProjectNormalizer.cs',
'src/IVANCALC.Eaw.Core/Preparation/EawProjectPreparationService.cs',
'src/IVANCALC.Eaw.Core/Validation/EawProjectValidator.cs',
'tools/IVANCALC.Eaw.ProjectValidator/Program.cs',
'tests/IVANCALC.Eaw.ProjectModel.Tests/Program.cs',
'specification/eaw_project_model_contract.md',
'specification/input_validation_contract.md',
]
for rel in required:
    if not (root/rel).exists(): errors.append('missing '+rel)
if 'RequireFinite(e.LinearThermalTransmittanceWattsPerMetreKelvin' not in (root/'src/IVANCALC.Eaw.Core/Validation/EnvelopeValidationRules.cs').read_text(encoding='utf-8'): errors.append('psi sign-preserving validation missing')
if errors:
    print('\n'.join('PROJECT MODEL AUDIT FAIL: '+e for e in errors));sys.exit(1)
print('PROJECT MODEL AUDIT PASS')
print(f'project schema: 1.5.0')
print(f'diagnostic codes: {len(registered)}')
test_count=test_text.count('Run("')
print(f'project-model executable test cases: {test_count}')
print('valid and semantic-invalid examples: schema PASS')
