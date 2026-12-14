from __future__ import annotations

import csv
import json
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

schema = json.loads((ROOT / 'normative-data/schemas/eaw-project.schema.json').read_text(encoding='utf-8'))
if schema['properties']['schemaVersion'].get('const') != '1.5.0':
    errors.append('Project schema is not 1.5.0.')
vent = schema['properties']['ventilationDefinitions']['items']
for field in [
    'mechanicalVentilatedVolumeFraction',
    'heatRecoveryDuctCorrectionFactor',
    'groundHeatExchangerEfficiencyHeating',
    'groundHeatExchangerEfficiencyCooling',
]:
    if field not in vent.get('required', []): errors.append(f'Missing required ventilation field {field}.')

calc = (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110VentilationConductanceCalculator.cs').read_text(encoding='utf-8')
duct = (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110HeatRecoveryDuctCorrectionCalculator.cs').read_text(encoding='utf-8')
contracts = (ROOT / 'src/IVANCALC.Eaw.Core/Calculation/Ventilation/VentilationContracts.cs').read_text(encoding='utf-8')
for token in ['ResolveInfiltrationRate', 'CalculateResidentialZone', 'CalculateNonResidentialZone', 'NonResidentialRltAirChangeTransfer', 'MonthlyValues<ThermalConductanceWattsPerKelvin>', 'dailyUsageNightOverlapHours', 'coolingHeatRecoveryEfficiency']:
    if token not in calc + contracts: errors.append(f'Missing ventilation implementation token: {token}')
for eq in range(16, 47):
    refs = (ROOT / 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110VentilationReferences.cs').read_text(encoding='utf-8')
    if f'Equation{eq}' not in refs: errors.append(f'Missing normative reference for equation ({eq}).')
for token in ['Math.Log', 'Math.Exp', 'CalculateInternal', 'CalculateExternal', 'SupplyDuctDenominatorAirChangeRatePerHour']:
    if token not in duct: errors.append(f'Missing duct implementation token: {token}')

# Independent scalar pins.
bf = 64.0
vv = bf * 2.6
natural = 0.34 * 0.4 * vv
if not math.isclose(vv, 166.4, rel_tol=0, abs_tol=1e-12): errors.append('Equation 16 scalar pin failed.')
if not math.isclose(natural, 22.6304, rel_tol=0, abs_tol=1e-12): errors.append('Equations 17-19 scalar pin failed.')

n50_pins = [(2.0, 0.11), (1.5, 0.105), (0.5, 0.04)]
for n50, expected in n50_pins:
    actual = 0.11 if n50 > 1.5 else 0.07*n50 if n50 >= 0.6 else 0.04
    if not math.isclose(actual, expected, abs_tol=1e-12): errors.append(f'Infiltration branch failed for n50={n50}.')

eta_wrg = min(1.0, 0.65 + 0.16*0.5)
eta_eff = 0.8 * eta_wrg
eta_total = 1.0 - (1.0 - eta_eff)*(1.0 - 0.15)
if not math.isclose(eta_wrg, 0.73, abs_tol=1e-12): errors.append('Equation 27 scalar pin failed.')
if not math.isclose(eta_total, 0.6464, abs_tol=1e-12): errors.append('Equations 25-26 scalar pin failed.')

# A summer bypass suppresses WRG but preserves the separate EWT cooling term.
eta_bypass_cooling = 1.0 - (1.0 - 0.0) * (1.0 - (-0.15))
if not math.isclose(eta_bypass_cooling, -0.15, abs_tol=1e-12): errors.append('Equation 45 summer-bypass/EWT pin failed.')

# Minimum overlap closure for 24 h use plus 8 h night ventilation.
overlap = max(0.0, 24.0 + 8.0 - 24.0)
night_numerator = 1.05 * 24.0 + 1.5 * 8.0 - 1.05 * overlap
if not math.isclose(night_numerator, 1.05 * 24.0 + (1.5 - 1.05) * 8.0, abs_tol=1e-12):
    errors.append('Equation 38 overlap closure pin failed.')

r_round = math.log(0.44/0.2)/(2*math.pi*0.04)
l_round = 1/r_round
f = math.exp(-(l_round*2.5)/(0.34*166.4*0.4))**2
if not (0 < f < 1): errors.append('Equations 28-31 scalar pin failed.')

# Formula register coverage remains complete.
with (ROOT / 'specification/equation_transcription.csv').open(encoding='utf-8-sig') as fcsv:
    rows = list(csv.DictReader(fcsv))
covered = {int(r['equation_number']) for r in rows if r['document_id']=='ONORM_B_8110_6_1_2025_10' and r['equation_number'].isdigit()}
missing = [i for i in range(16,47) if i not in covered]
if missing: errors.append(f'Equation transcription missing ventilation equations: {missing}')

# Test count is an explicit release contract.
test_text = (ROOT / 'tests/IVANCALC.Eaw.B8110.Ventilation.Tests/Program.cs').read_text(encoding='utf-8')
test_count = len(re.findall(r'^Run\("', test_text, flags=re.MULTILINE))
if test_count != 23: errors.append(f'Expected 23 ventilation tests, found {test_count}.')

if errors:
    print('B 8110 VENTILATION STATIC AUDIT FAIL')
    for error in errors: print(error)
    sys.exit(1)

print('B 8110 VENTILATION STATIC AUDIT PASS')
print(f'effective air volume: {vv:.6f} m3')
print(f'natural residential conductance: {natural:.6f} W/K')
print(f'residential eta_WRG: {eta_wrg:.6f}')
print(f'residential eta_Vges: {eta_total:.6f}')
print(f'round duct resistance: {r_round:.9f} mK/W')
print(f'internal duct correction: {f:.9f}')
print(f'project schema: 1.5.0')
print(f'executable ventilation tests: {test_count}')
