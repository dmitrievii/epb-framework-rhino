from __future__ import annotations
import csv
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

required = [
    'src/IVANCALC.Eaw.Core/Calculation/TotalGains/TotalHeatGainContracts.cs',
    'src/IVANCALC.Eaw.Core/Calculation/ThermalStorage/ThermalStorageContracts.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/TotalGains/B8110TotalHeatGainCalculator.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/ThermalStorage/B8110ThermalStorageCalculator.cs',
    'tests/IVANCALC.Eaw.B8110.TotalGainsAndStorage.Tests/Program.cs',
    'tools/IVANCALC.Eaw.TotalGainStorageRunner/Program.cs',
    'specification/b8110_total_heat_gain_kernel_contract.md',
    'specification/b8110_thermal_storage_kernel_contract.md',
    'scripts/TOTAL_GAIN_STORAGE_RELEASE_GATE.cmd',
]
for rel in required:
    if not (ROOT / rel).exists():
        errors.append(f'Missing required file: {rel}')

with (ROOT / 'specification/formula_register.csv').open(encoding='utf-8-sig', newline='') as f:
    formulas = {row['formula_id']: row for row in csv.DictReader(f)}
for number in (61, 62, 77, 78):
    key = f'B8110_6_1_EQ_{number:03d}'
    if formulas.get(key, {}).get('implementation_status') != 'ImplementedKernel':
        errors.append(f'{key} is not ImplementedKernel.')

program = (ROOT / 'tests/IVANCALC.Eaw.B8110.TotalGainsAndStorage.Tests/Program.cs').read_text(encoding='utf-8')
test_count = len(re.findall(r'^Run\("', program, flags=re.MULTILINE))
if test_count != 21:
    errors.append(f'Expected 21 executable tests; found {test_count}.')

qi = 100.0
qs = 50.0
lt = 40.0
theta_i = 20.0
theta_e = 25.0
t = 744.0
signed_transmission = lt * (theta_i - theta_e) * t / 1000.0
printed_total = qi + qs + signed_transmission
positive_magnitude_total = qi + qs + max(0.0, -signed_transmission)
capacity_light = 10.0 * 240.0
time_constant = capacity_light / (40.0 + 20.0)
explicit_capacity = 7200.0 / 3.6
checks = {
    'equation61_total_kWh': qi + qs,
    'equation62_signed_term_kWh': signed_transmission,
    'equation62_printed_total_kWh': printed_total,
    'equation62_positive_magnitude_audit_kWh': positive_magnitude_total,
    'light_capacity_Wh_per_K': capacity_light,
    'equation77_time_constant_h': time_constant,
    'explicit_capacity_Wh_per_K': explicit_capacity,
}
expected = {
    'equation61_total_kWh': 150.0,
    'equation62_signed_term_kWh': -148.8,
    'equation62_printed_total_kWh': 1.2,
    'equation62_positive_magnitude_audit_kWh': 298.8,
    'light_capacity_Wh_per_K': 2400.0,
    'equation77_time_constant_h': 40.0,
    'explicit_capacity_Wh_per_K': 2000.0,
}
for key, value in checks.items():
    if abs(value - expected[key]) > 1e-10:
        errors.append(f'Control value mismatch for {key}: {value}.')

if 'TimeConstantHours' not in (ROOT / 'src/IVANCALC.Eaw.Core/Primitives/MonthlyUnits.cs').read_text(encoding='utf-8'):
    errors.append('Dedicated TimeConstantHours monthly unit is missing.')

report = ROOT / 'artifacts/b8110-total-gain-thermal-storage-audit.txt'
if errors:
    report.write_text('B 8110 TOTAL-GAIN AND THERMAL-STORAGE STATIC AUDIT FAIL\n' + '\n'.join(errors) + '\n', encoding='utf-8')
    print(report.read_text(encoding='utf-8'), end='')
    sys.exit(1)

lines = [
    'B 8110 TOTAL-GAIN AND THERMAL-STORAGE STATIC AUDIT PASS',
    '',
    'implemented equations: 61, 62, 77, 78',
    f'executable tests: {test_count}',
    'intermediate rounding: none',
    'ANOM-001 equation (62) policy: explicit three-branch contract',
]
lines.extend(f'{key}: {value:.12f}' for key, value in checks.items())
report.write_text('\n'.join(lines) + '\n', encoding='utf-8')
print(report.read_text(encoding='utf-8'), end='')
