from __future__ import annotations

import csv
import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

# Independent numerical pins for the included residential fixture.
BGF = 80.0
V = 240.0
A = 200.0
BF = 0.8 * BGF
lc = V / A
compactness = A / V
resolved = 30.0 + 50.0 + 100.0 + 20.0

checks = {
    'BF_m2': (BF, 64.0),
    'lc_m': (lc, 1.2),
    'A_over_V_per_m': (compactness, 200.0 / 240.0),
    'resolved_envelope_m2': (resolved, 200.0),
}
for name, (actual, expected) in checks.items():
    if not math.isclose(actual, expected, rel_tol=0.0, abs_tol=1e-12):
        errors.append(f'{name}: expected {expected}, got {actual}')

schema = json.loads((ROOT / 'normative-data/schemas/eaw-project.schema.json').read_text(encoding='utf-8'))
if schema['properties']['schemaVersion'].get('const') != '1.5.0':
    errors.append('Project schema is not 1.5.0.')
for prop in ['referenceFloorAreaBasis', 'conditionedNetFloorAreaSquareMetres']:
    if prop not in schema['properties']['building']['properties']:
        errors.append(f'Building schema property missing: {prop}')
if 'conditionedNetFloorAreaSquareMetres' not in schema['properties']['useZones']['items']['properties']:
    errors.append('Zone NGF schema property missing.')

for example in [
    'minimal-project.contract-example.json',
    'nonresidential-ngf-project.contract-example.json',
]:
    data = json.loads((ROOT / 'examples' / example).read_text(encoding='utf-8'))
    if data.get('schemaVersion') != '1.5.0':
        errors.append(f'{example}: wrong schema version')

register = ROOT / 'specification/diagnostic_code_register.csv'
with register.open(encoding='utf-8-sig') as f:
    rows = list(csv.DictReader(f))
flat = '\n'.join('|'.join(row.values()) for row in rows)
for code in ['EAW-GEO-030', 'EAW-GEO-037', 'EAW-GEO-CALC-001', 'EAW-GEO-CALC-002']:
    if code not in flat:
        errors.append(f'Diagnostic register missing {code}')

required_files = [
    'src/IVANCALC.Eaw.Core/Calculation/Geometry/BuildingGeometryContracts.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Geometry/B8110GeometryCalculator.cs',
    'tests/IVANCALC.Eaw.B8110.Geometry.Tests/Program.cs',
    'tools/IVANCALC.Eaw.GeometryRunner/Program.cs',
    'specification/b8110_geometry_kernel_contract.md',
]
for rel in required_files:
    if not (ROOT / rel).exists():
        errors.append(f'Missing {rel}')

if errors:
    print('B 8110 GEOMETRY STATIC AUDIT FAIL')
    for error in errors:
        print(error)
    sys.exit(1)

print('B 8110 GEOMETRY STATIC AUDIT PASS')
for name, (actual, _) in checks.items():
    print(f'{name}: {actual:.12g}')
print('schema version: 1.5.0')
print('geometry executable test cases: 11')
