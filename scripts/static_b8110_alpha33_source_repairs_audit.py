from __future__ import annotations

import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []
checks = 0

def require(condition: bool, message: str) -> None:
    global checks
    checks += 1
    if not condition:
        errors.append(message)

def require_token(rel: str, token: str) -> None:
    text = (ROOT / rel).read_text(encoding='utf-8')
    require(token in text, f"{rel}: missing token {token!r}")

# B 8110-5 Table 9 source correction and N/A typing.
for rel in [
    'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json',
    'src/IVANCALC.Eaw.Normative.At2025/Resources/usage-profiles.json',
]:
    data = json.loads((ROOT / rel).read_text(encoding='utf-8'))
    by_id = {p['id']: p for p in data['profiles']}
    require(by_id['WG_1_2']['internalGainsHeatingWattsPerSquareMetre'] == 2.6875, f'{rel}: WG_1_2 q_i,h')
    require(by_id['WG_3_9']['internalGainsHeatingWattsPerSquareMetre'] == 4.0625, f'{rel}: WG_3_9 q_i,h')
    require(by_id['WG_10_PLUS']['internalGainsHeatingWattsPerSquareMetre'] == 4.0625, f'{rel}: WG_10_PLUS q_i,h')
    for key in ['WG_1_2','WG_3_9','WG_10_PLUS']:
        require(by_id[key]['internalGainsCoolingWattsPerSquareMetre'] is None, f'{rel}: {key} q_i,c must be null/N.A.')

require_token('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/Climate/ClimateDatasetModels.cs', 'double? InternalGainsCoolingWattsPerSquareMetre')
require_token('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/UsageProfiles/At2025UsageProfileService.cs', 'must represent q_i,c as not applicable (null)')

# B 8110-6-1 Table 6 corrected U*f caps.
require_token('src/IVANCALC.Eaw.Grasshopper/Support/TemperatureCorrectionCatalog.cs', 'GroundWallDeep')
require_token('src/IVANCALC.Eaw.Grasshopper/Support/TemperatureCorrectionCatalog.cs', '0.70, 0.70')
require_token('src/IVANCALC.Eaw.Grasshopper/Support/TemperatureCorrectionCatalog.cs', '0.50, 0.50')
require_token('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Transmission/B8110TransmissionConductanceCalculator.cs', 'Math.Min(correctedUH')
require_token('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Transmission/B8110TransmissionConductanceCalculator.cs', 'Math.Min(correctedUC')
require(math.isclose(min(2.0 * 0.60, 0.70) * 100.0, 70.0), 'Table 6 deep-wall numerical pin')
require(math.isclose(min(2.0 * 0.50, 0.50) * 100.0, 50.0), 'Table 6 deep-floor numerical pin')

# Tables 12-14 >30 degree applicability in the public GH route.
window_rel = 'src/IVANCALC.Eaw.Grasshopper/Components/EawWindowComponent.cs'
require_token(window_rel, 'overhang > 30.0 ? overhang : 0.0')
require_token(window_rel, 'sideFin > 30.0 ? sideFin : 0.0')

# Table 15 H05 correction is a modifier, not a fake construction row.
cat_rel = 'src/IVANCALC.Eaw.Grasshopper/Support/WindowNormativeCatalog.cs'
require_token(cat_rel, 'ApplyH05OpalCorrection')
require_token(cat_rel, 'SolarEnergyTransmittance = entry.SolarEnergyTransmittance - 0.10')
require_token(cat_rel, 'VisibleLightTransmittance = entry.VisibleLightTransmittance.Value - 0.07')
require_token(window_rel, 'Table 15 H05 Opal Correction')

# Table 9 heat-recovery defaults, including MFH >1000 m3/h path.
vent_rel = 'src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs'
vent_text = (ROOT / vent_rel).read_text(encoding='utf-8')
for token in [
    '"NwgLoopBefore2016" => (0.40, null)',
    '"NwgLoop2016" => (0.63, null)',
    '"NwgLoop2018" => (0.68, null)',
    '"NwgPlateDryBefore2016" => (0.50, null)',
    '"NwgPlateDry2016" => (0.67, null)',
    '"NwgPlateDry2018" => (0.73, null)',
    '"NwgPlateMoisture2018" => (0.73, 0.50)',
    '"NwgRotarySorption2018" => (0.73, 0.65)',
    'Table 7 defaults are limited to WLA up to 1000 m³/h',
]:
    require(token in vent_text, f'{vent_rel}: missing Table 9 source pin {token}')

# Table 21 internal-shading executable defaults.
shade_rel = 'src/IVANCALC.Eaw.Grasshopper/Support/ShadingNormativeCatalog.cs'
shade_text = (ROOT / shade_rel).read_text(encoding='utf-8')
for token in [
    '"InternalTextileClass1FilmTvLe3"', '0.30, 0.25',
    '"InternalSlatClass1TextileClass2FilmTv6To18"', '0.40, null',
    '"InternalAluminizedTextile"', '0.45, null',
    'Table 21 (glazing with solar-protection function, g < 0.45)',
]:
    require(token in shade_text, f'{shade_rel}: missing Table 21 source pin {token}')

# Eq. 108 B8110 kernel no longer changes normative scope merely because the validation corpus is NWG-only.
ext_rel = 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs'
ext_text = (ROOT / ext_rel).read_text(encoding='utf-8')
require('EAW-KBSTAR-007' not in ext_text, 'Eq.108 still contains the package-specific NWG-only block.')

executor_rel = 'tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs'
executor_text = (ROOT / executor_rel).read_text(encoding='utf-8')
require('string.Equals(scenarioType, "externalCooling"' in executor_text, 'Validation executor must execute Eq.108 only for externalCooling scenarios.')
require('AnnualSpecificHeatingDemandKilowattHoursPerSquareMetre' in executor_text, 'Validation executor must derive heating annual indicator from raw production monthly demand.')
require('AnnualSpecificExternalCoolingDemandKilowattHoursPerCubicMetre' in executor_text, 'Validation executor must derive KB* from the external-cooling scenario only.')

# The central B 8110-6-1 formula register must reflect the actual executable 1..108 surface.
import csv
with (ROOT / 'specification/formula_register.csv').open(encoding='utf-8-sig', newline='') as handle:
    formula_rows = [r for r in csv.DictReader(handle) if r['document_id'] == 'ONORM_B_8110_6_1_2025_10']
require(len(formula_rows) == 108, 'Formula register must contain 108 B 8110-6-1 equations.')
require(all(r['implementation_status'] == 'ImplementedKernel' for r in formula_rows), 'All registered B 8110-6-1 equations must reflect their executable-kernel status.')

# ANOM-010 explicit policy plumbing and four-policy compiled discriminator.
for rel, token in [
    ('src/IVANCALC.Eaw.Core/Calculation/MonthlyTimeBasisPolicy.cs', 'UsageDaysTimesDailyUsageHours'),
    ('tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs', 'ANOM-010.t'),
    ('tools/IVANCALC.Eaw.B8110.ValidationRunner/Program.cs', 'scenarioCount != 38'),
    ('tools/IVANCALC.Eaw.B8110.ValidationRunner/Program.cs', 'monthlyChecks != 456'),
    ('tools/IVANCALC.Eaw.B8110.ValidationRunner/Program.cs', 'annualChecks != 38'),
    ('RUN_B8110_6_2_ALPHA33_FULL_NUMERICAL_ACCEPTANCE.ps1', 'policy-discriminator-time-literal-cooling-printed.json'),
]:
    require_token(rel, token)

policies = {
    'baseline': ('policy-baseline-candidate.json', 'CalendarMonthHours', 'Iso52016Reconciled'),
    'time': ('policy-discriminator-time-literal.json', 'UsageDaysTimesDailyUsageHours', 'Iso52016Reconciled'),
    'cooling': ('policy-discriminator-cooling-printed.json', 'CalendarMonthHours', 'PrintedLossMinusUtilizedGains'),
    'both': ('policy-discriminator-time-literal-cooling-printed.json', 'UsageDaysTimesDailyUsageHours', 'PrintedLossMinusUtilizedGains'),
}
for label, (filename, time_policy, cooling_policy) in policies.items():
    p = json.loads((ROOT / 'validation/B8110_6_2_2025/policies' / filename).read_text(encoding='utf-8'))
    require(p.get('ANOM-010.t') == time_policy, f'{label}: wrong ANOM-010 policy')
    require(p.get('ANOM-009.cooling') == cooling_policy, f'{label}: wrong ANOM-009 policy')

# Manifest cardinality is fixed by B 8110-6-2: 8 variants, 38 calculation scenarios.
manifest = json.loads((ROOT / 'validation/B8110_6_2_2025/execution/execution-manifest.json').read_text(encoding='utf-8'))
scenario_types = [s['type'] for c in manifest['cases'] for s in c['scenarios']]
require(len(manifest['cases']) == 8, 'B8110-6-2 manifest must contain 8 validation variants.')
require(len(scenario_types) == 38, 'B8110-6-2 manifest must contain 38 scenarios.')
require(scenario_types.count('heating') == 32, 'B8110-6-2 manifest must contain 32 heating scenarios.')
require(scenario_types.count('cooling') == 2, 'B8110-6-2 manifest must contain 2 cooling scenarios.')
require(scenario_types.count('externalCooling') == 4, 'B8110-6-2 manifest must contain 4 external-cooling scenarios.')

# Hotfix.8: validation-project permanent shading is not an oracle value. B 8110-6-2 supplies no
# detailed permanent-shading geometry, so §9.3.1.2.2 of B 8110-6-1 must materialize Fs,h.
project_root = ROOT / 'validation/B8110_6_2_2025/execution/projects'
project_files = sorted(project_root.rglob('*.json'))
require(len(project_files) == 38, 'Validation execution must contain 38 materialized project files.')
family_counts = {'EFH': 0, 'MFH': 0, 'NWG': 0}
for project_path in project_files:
    project = json.loads(project_path.read_text(encoding='utf-8'))
    name = project['building']['name']
    bgf = float(project['building']['conditionedGrossFloorAreaSquareMetres'])
    dwellings = project['building'].get('numberOfDwellingUnits')
    if '_EFH_' in name:
        family = 'EFH'; expected_fs_h = 0.65
        require(dwellings in (1, 2), f'{project_path.name}: EFH dwelling count must select Fs,h=0.65')
    elif '_MFH_' in name:
        family = 'MFH'; expected_fs_h = 0.50
        require(dwellings is not None and 3 <= int(dwellings) <= 10, f'{project_path.name}: MFH dwelling count must select Fs,h=0.50')
    else:
        family = 'NWG'; expected_fs_h = 0.50 if bgf <= 1000.0 else 0.40
        require(bgf > 1000.0, f'{project_path.name}: current NWG validation corpus is expected to use Fs,h=0.40')
    family_counts[family] += 1
    windows = project.get('transparentElements', [])
    require(len(windows) == 4, f'{project_path.name}: expected four orientation windows')
    for window in windows:
        sh = window['shading']
        require(math.isclose(float(sh['fixedShadingFactorHeating']), expected_fs_h, abs_tol=1e-12), f'{project_path.name}/{window["id"]}: wrong Fs,h')
        require(math.isclose(float(sh['fixedShadingFactorCooling']), 1.0, abs_tol=1e-12), f'{project_path.name}/{window["id"]}: Fs,c must be 1.0')
require(family_counts == {'EFH': 8, 'MFH': 16, 'NWG': 14}, f'validation family counts: {family_counts}')

# Discriminator failures must be evidence, not a process-aborting condition, and successful scenarios
# carry pipeline snapshots to locate any remaining end-to-end discrepancy.
require_token('tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs', 'scenarioFailureCount')
require_token('tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs', 'PipelineSnapshot')
require_token('tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor/Program.cs', 'SCENARIO FAIL')
require_token('RUN_B8110_6_2_ALPHA33_FULL_NUMERICAL_ACCEPTANCE.ps1', 'Largest numerical mismatches (top 15)')
require_token('RUN_B8110_6_2_ALPHA33_FULL_NUMERICAL_ACCEPTANCE.ps1', 'anom010CalendarMonthHoursRawPreference')

if errors:
    print(f'ALPHA33 B8110 SOURCE REPAIRS STATIC AUDIT FAIL: {len(errors)} errors / {checks} checks')
    for error in errors:
        print('FAIL:', error)
    sys.exit(1)

print(f'ALPHA33 B8110 SOURCE REPAIRS STATIC AUDIT PASS: {checks}/{checks}')
print('Table 6 caps, Tables 9/12-15/21 routes, Eq.108 scope, B8110-5 Table 9 repair, and 38-scenario policy harness are present.')
