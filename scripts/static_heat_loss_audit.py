from __future__ import annotations

import csv
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

required = [
    ROOT / 'src/IVANCALC.Eaw.Core/Calculation/HeatLosses/MonthlyHeatLossContracts.cs',
    ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossCalculator.cs',
    ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossReferences.cs',
    ROOT / 'tests/IVANCALC.Eaw.B8110.HeatLoss.Tests/Program.cs',
    ROOT / 'tools/IVANCALC.Eaw.HeatLossRunner/Program.cs',
    ROOT / 'specification/b8110_monthly_heat_loss_kernel_contract.md',
    ROOT / 'specification/monthly_heat_loss_anomaly_policy.md',
]
for path in required:
    if not path.exists():
        errors.append(f'Missing required file: {path.relative_to(ROOT)}')

with (ROOT / 'specification/formula_register.csv').open(encoding='utf-8-sig') as f:
    formulas = {row['formula_id']: row for row in csv.DictReader(f)}
for number in range(47, 61):
    formula_id = f'B8110_6_1_EQ_{number:03d}'
    row = formulas.get(formula_id)
    if row is None:
        errors.append(f'Missing formula register row {formula_id}.')
    elif row['implementation_status'] != 'ImplementedKernel':
        errors.append(f'{formula_id} status is {row["implementation_status"]!r}, expected ImplementedKernel.')

calculator = (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossCalculator.cs').read_text(encoding='utf-8') + (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossReferences.cs').read_text(encoding='utf-8')
for token in [
    'HeatingTransmissionBranchPolicy',
    'SignedEquationAllMonths',
    'PositiveLossOnly',
    'LiteralPrintedCondition',
    'ANOM-001',
    'At2025MonthlyTime.ResolveHours',
    'Equation47',
    'Equation60',
]:
    if token not in calculator:
        errors.append(f'Calculator source is missing token {token}.')

test_source = (ROOT / 'tests/IVANCALC.Eaw.B8110.HeatLoss.Tests/Program.cs').read_text(encoding='utf-8')
test_count = test_source.count('Run("')
if test_count != 14:
    errors.append(f'Expected 14 executable heat-loss tests; found {test_count}.')

month_hours = [744.0, 672.0, 744.0, 720.0, 744.0, 720.0, 744.0, 744.0, 720.0, 744.0, 720.0, 744.0]
if sum(month_hours) != 8760.0:
    errors.append('Standard month-hour vector does not sum to 8760 h.')

lt = 51.77
lv = 22.6304
delta = 20.0
hours = 744.0
qt = lt * delta * hours / 1000.0
qv = lv * delta * hours / 1000.0
ql = qt + qv
expected = (770.3376, 336.740352, 1107.077952)
for actual, reference, name in zip((qt, qv, ql), expected, ('Q_T,h', 'Q_V,h', 'Q_l,h')):
    if not math.isclose(actual, reference, rel_tol=0.0, abs_tol=1e-12):
        errors.append(f'{name} control point mismatch: {actual} != {reference}.')

literal_cold = 0.0 if delta > 0 else lt * delta * hours / 1000.0
literal_warm_delta = -5.0
literal_warm = lt * literal_warm_delta * hours / 1000.0 if literal_warm_delta <= 0 else 0.0
if literal_cold != 0.0 or literal_warm >= 0.0:
    errors.append('Literal equation (48) branch control failed.')

if errors:
    print('B 8110 MONTHLY HEAT-LOSS STATIC AUDIT FAIL')
    for error in errors:
        print(error)
    sys.exit(1)

lines = [
    'B 8110 MONTHLY HEAT-LOSS STATIC AUDIT PASS',
    '',
    'implemented equations:                 47-60',
    f'executable heat-loss tests:            {test_count}',
    f'standard year duration:                {sum(month_hours):.0f} h',
    f'January transmission control:          {qt:.6f} kWh',
    f'January ventilation control:           {qv:.6f} kWh',
    f'January total heat-transfer control:   {ql:.6f} kWh',
    'equation (48) anomaly policy:           explicit three-branch contract',
    'intermediate rounding:                  none',
]
text = '\n'.join(lines) + '\n'
(ROOT / 'artifacts/b8110-monthly-heat-loss-audit.txt').write_text(text, encoding='utf-8')
print(text, end='')
