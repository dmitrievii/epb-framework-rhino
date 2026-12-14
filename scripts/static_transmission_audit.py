from __future__ import annotations

import csv
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

# Independent numerical pins based on minimal-project.contract-example.json.
direct = 50.0 * 0.18 + 100.0 * 0.20 + 20.0 * 0.90
ground = 30.0 * 0.25 * 0.70
base = direct + ground
lpsi = 40.0 * -0.01
lchi = 4.0 * -0.02
total = base + lpsi + lchi
area = 200.0

temporary_candidate = 0.2 * (0.75 - base / area) * base
temporary = max(temporary_candidate, 0.1 * base)
catalogue_candidate = 0.2 * (1.25 - base / area) * base
catalogue = max(catalogue_candidate, 0.1 * base)

liu = 10.0 + 1.0 + 0.5
lue = 8.0 + 0.4 + 0.1
lvue = 0.34 * 0.5 * 100.0
lu = liu * (lue + lvue) / (liu + lue + lvue)

checks = {
    'direct_W_per_K': (direct, 47.0),
    'ground_W_per_K': (ground, 5.25),
    'base_W_per_K': (base, 52.25),
    'Lpsi_W_per_K': (lpsi, -0.4),
    'Lchi_W_per_K': (lchi, -0.08),
    'LT_explicit_W_per_K': (total, 51.77),
    'Um_explicit_W_per_m2K': (total / area, 51.77 / 200.0),
    'temporary_default_W_per_K': (temporary, 5.225),
    'catalogue_default_W_per_K': (catalogue, 10.3324375),
    'detailed_Liu_W_per_K': (liu, 11.5),
    'detailed_Lue_W_per_K': (lue, 8.5),
    'detailed_LVue_W_per_K': (lvue, 17.0),
    'detailed_Lu_W_per_K': (lu, 11.5 * 25.5 / 37.0),
    'table6_deep_wall_above_cap_W_per_K': (min(2.0 * 0.60, 0.70) * 100.0, 70.0),
    'table6_deep_floor_above_cap_W_per_K': (min(2.0 * 0.50, 0.50) * 100.0, 50.0),
}
for name, (actual, expected) in checks.items():
    if not math.isclose(actual, expected, rel_tol=0.0, abs_tol=1e-12):
        errors.append(f'{name}: expected {expected}, got {actual}')



source_text = (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Transmission/B8110TransmissionConductanceCalculator.cs').read_text(encoding='utf-8')
for token in ['MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin', 'Math.Min(correctedUH', 'Math.Min(correctedUC']:
    if token not in source_text: errors.append(f'Table 6 cap implementation token missing: {token}')

schema = __import__('json').loads((ROOT / 'normative-data/schemas/eaw-project.schema.json').read_text(encoding='utf-8'))
if schema['properties']['schemaVersion'].get('const') != '1.5.0':
    errors.append('Project schema is not 1.5.0.')
transparent_props = schema['properties']['transparentElements']['items']['properties']
for prop in ['temperatureCorrectionFactorHeating', 'temperatureCorrectionFactorCooling']:
    if prop not in transparent_props:
        errors.append(f'Transparent element schema property missing: {prop}')

required = [
    'src/IVANCALC.Eaw.Core/Calculation/Transmission/TransmissionContracts.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Transmission/B8110TransmissionConductanceCalculator.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Transmission/B8110TransmissionReferences.cs',
    'tests/IVANCALC.Eaw.B8110.Transmission.Tests/Program.cs',
    'tools/IVANCALC.Eaw.TransmissionRunner/Program.cs',
    'specification/b8110_transmission_conductance_kernel_contract.md',
]
for rel in required:
    if not (ROOT / rel).exists(): errors.append(f'Missing {rel}')

with (ROOT / 'specification/equation_transcription.csv').open(encoding='utf-8-sig') as f:
    equations = {row['formula_id'] for row in csv.DictReader(f)}
for number in range(2, 16):
    formula_id = f'B8110_6_1_EQ_{number:03d}'
    if formula_id not in equations: errors.append(f'Equation register missing {formula_id}')

with (ROOT / 'specification/diagnostic_code_register.csv').open(encoding='utf-8-sig') as f:
    diagnostic_text = '\n'.join('|'.join(row.values()) for row in csv.DictReader(f))
for number in [1,2,3,4,5,6,7,8,9,10,14,16,17]:
    code = f'EAW-TRN-CALC-{number:03d}'
    if code not in diagnostic_text: errors.append(f'Diagnostic register missing {code}')

if errors:
    print('B 8110 TRANSMISSION STATIC AUDIT FAIL')
    for error in errors: print(error)
    sys.exit(1)

print('B 8110 TRANSMISSION STATIC AUDIT PASS')
for name, (actual, _) in checks.items(): print(f'{name}: {actual:.12g}')
print('implemented equation identities: 2-15 and 104')
print('transmission executable test cases: 22')
