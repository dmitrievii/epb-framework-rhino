from pathlib import Path
import hashlib, json, re, sys
R = Path(__file__).resolve().parents[1]
A31 = Path('/mnt/data/IVANCALC_Eaw_v0_6_0_alpha_31_h5057_dheiz_contract_failclosed')
checks=[]
def ck(name, cond): checks.append((name, bool(cond)))
def tree_hash(path):
    h=hashlib.sha256()
    for p in sorted(path.rglob('*')):
        if p.is_file():
            h.update(p.relative_to(path).as_posix().encode('utf-8')+b'\0'+hashlib.sha256(p.read_bytes()).digest())
    return h.hexdigest()

annex_p = R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/Climate/B8110_5SemiSyntheticTemperatureCalculator.cs'
period_p = R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingPeriodCalculator.cs'
full_p = R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs'
calc_p = R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs'
contract_p = R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs'
orch_p = R/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs'
coupling_p = R/'src/IVANCALC.Eaw.Orchestration/National/H5056/H5056H5057PeriodCoupling.cs'
scenario_p = R/'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs'
harness_p = R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs'
report_p = R/'src/IVANCALC.Eaw.Grasshopper/Support/EawReportFormatter.cs'
subreport_p = R/'src/IVANCALC.Eaw.Grasshopper/Support/EawSubReportFormatter.cs'

for p in [annex_p, period_p, coupling_p]: ck('exists:'+p.name, p.exists())
annex=annex_p.read_text(encoding='utf-8')
period=period_p.read_text(encoding='utf-8')
full=full_p.read_text(encoding='utf-8')
calc=calc_p.read_text(encoding='utf-8')
contract=contract_p.read_text(encoding='utf-8')
orch=orch_p.read_text(encoding='utf-8')
coupling=coupling_p.read_text(encoding='utf-8')
scenario=scenario_p.read_text(encoding='utf-8')
harness=harness_p.read_text(encoding='utf-8')
report=report_p.read_text(encoding='utf-8')
subreport=subreport_p.read_text(encoding='utf-8')

# B 8110-5:2025-10 Annex C: equation surface and interpolation contract.
ck('Annex C 12 calendar months', '31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31' in annex)
ck('Annex C Eq C1 monthly sine', 'Math.Sin(dayOfMonth / (double)calendarDaysInMonth * 2.0 * Math.PI)' in annex)
ck('Annex C Eq C1 daily cosine', 'dailyAmplitudeKelvin * Math.Cos(hourOfDay / 24.0 * 2.0 * Math.PI)' in annex)
ck('Annex C Eq C2 exact subtraction', 'monthlyAmplitudeKelvin[month] - Math.Abs(monthlyMeanOutdoorTemperatureCelsius[month] - firstDayBase)' in annex)
ck('Annex C C2 not silently clamped', 'Math.Max(0.0, modifiedMonthlyAmplitude' not in annex and 'Math.Max(0.0, monthlyAmplitudeKelvin' not in annex)
ck('Annex C line through day 15', '(dayOfMonth - 15.0) * monthlySlopeKelvinPerDay' in annex)
ck('Annex C cyclic month-line system', 'CalendarDaysPerMonth[i] - 15.0' in annex and 'a[i, next] += 15.0' in annex)
ck('Annex C deterministic 12x12 solve', 'partial-pivot Gaussian elimination' in annex and 'const int n = 12' in annex)
ck('Annex C 365-day completion guard', '== 365' in annex)
ck('Annex C purpose limitation retained', 'not as a replacement weather year for dynamic building simulation' in annex)

# H 5056 period typed boundary: final-2025 θed / dHeiz / fH deliberately unresolved.
for token in ['H5056HeatingPeriodMonthResult','H5056ZoneHeatingPeriodResult','H5056HeatingPeriodResult']:
    ck('typed '+token, token in period)
ck('site Annex-C materialization gated by Site climate', 'climate.Basis == ClimateBasis.Site' in period and 'B8110_5SemiSyntheticTemperatureCalculator.Materialize' in period)
ck('reference Annex-C mapping remains explicit open', 'Reference-climate Annex-C regional amplitude mapping is not explicitly defined' in period)
ck('θed unresolved', 'HeatingBoundaryTemperatureCelsius: null' in period and 'HeatingBoundarySourceClosed: false' in period)
ck('dHeiz unresolved', 'HeatingDays: null' in period and 'HeatingDaysSourceClosed: false' in period)
ck('fH unresolved', 'HeatingFraction: null' in period and 'HeatingFractionSourceClosed: false' in period)
ck('final-2025 blocker state', 'BLOCKED_FINAL2025_HEATING_BOUNDARY_DHEIZ_FH_MAPPING' in period)
ck('negative Annex-C modified-amplitude anomaly is fail-visible', 'EAW-H5056-PERIOD-006' in period and 'without adding an unprinted zero clamp' in period)
ck('no demand-sign / annual-day inference claim', 'not inferred from B 8110 demand sign, annual profile heating days, or validation targets' in period)
# Guard against accidentally hard-coding a guessed H5056 heating-boundary formula in the new mapper.
ck('no guessed θed coefficient formula in period mapper', not re.search(r'\b(?:15|16|30|32)\s*\+\s*(?:tau|timeConstant|TimeConstant)', period, flags=re.I))

# H 5056 production no longer fabricates period inputs.
ck('H5056 full solver requires typed heating period', 'H5056ZoneHeatingPeriodResult heatingPeriod' in full)
ck('H5056 full solver requires dHeiz', 'heatingPeriod.MonthlyHeatingDays' in full and 'EAW-H5056-PERIOD-003' in full)
ck('H5056 full solver requires fH', 'heatingPeriod.MonthlyHeatingFractions' in full and 'EAW-H5056-PERIOD-004' in full)
ck('legacy MonthlyHeatingDays proxy deleted', 'private static double[] MonthlyHeatingDays' not in full)
ck('AnnualHeatingDays proxy absent from H5056 full solver', 'AnnualHeatingDays' not in full)
ck('heating-demand-sign fH proxy absent', 'HeatingDemand[i] > 0' not in full and 'HeatingDemand[i]>0' not in full)
ck('typed fH used in losses/gains', 'var fH = heatingFractions[i];' in full)
ck('H5056 result carries heating periods', 'HeatingPeriods { get; init; }' in contract and 'HeatingPeriod { get; init; }' in contract)
ck('H5056 complete calculation consumes typed period result', 'H5056HeatingPeriodResult? heatingPeriods = null' in calc and 'fullCalculator.Calculate(pre, buildingZone, definition, climate, profile, heatingPeriod)' in calc)

# Typed orchestration hand-off H5056 -> H5057 and fail-closed H5050.
ck('typed H5056-H5057 coupling', 'H5057OperatingPeriodSchedule.Unresolved' in coupling and 'period.MonthlyHeatingDays' in coupling)
ck('orchestrator materializes H5056 period before H5057', orch.find('H 5056 heating-period materialization') < orch.find('H 5057 RLT post-balance'))
ck('orchestrator passes typed H5057 schedule', 'H5056H5057PeriodCoupling.BuildSchedules' in orch and 'profiles, periodSchedules' in orch)
ck('orchestrator passes same H5056 period to full solver', 'profiles, outcome.H5056HeatingPeriods' in orch)
ck('H5050 materializes period independently per scenario', 'var h5056Periods = new H5056HeatingPeriodCalculator().Calculate' in scenario)
ck('H5050 passes typed period to H5057 and H5056', 'BuildSchedules(project, h5056Periods, profiles)' in scenario and 'profiles, h5056Periods' in scenario)
ck('H5050 fails closed on incomplete H5056 period', 'H 5050 scenario materialization is blocked because H 5056 monthly heating-period inputs (dHeiz/fH) are not source-closed' in scenario)

# Validation harness is diagnostic-only and does not promote while mappings are open.
for token in ['B8110 Annex C complete 365-day materialization','B8110 Annex C constant-climate monthly slope','B8110 Annex C Eq C2 modified amplitude','B8110 Annex C hourly cosine has zero daily mean','B8110 Annex C cyclic interpolation residual']:
    ck('compiled scalar:'+token, token in harness)
ck('alpha32 scalar count', 'scalarChecks={32}' in harness)
ck('alpha32 result names', 'h5057-2-alpha32-production-results.json' in harness and 'h5058-2-alpha32-production-results.json' in harness)
ck('alpha32 release string', 'release = "v0.6.0-alpha.32"' in harness)
ck('QhStar remains fail closed', 'PublishedQhStarMapped: false' in harness and 'AcceptanceBlocked: true' in harness)
ck('H5058 V2/V3 upstream period block retained', 'BLOCKED_UPSTREAM_H5057_DHEIZ' in harness)

# Report transparency.
ck('main report exposes H5056 period source status', 'H 5056 heating period: mapping=' in report and 'dHeiz closed=' in report and 'θed closed=' in report)
ck('subreport exposes H5056 period source status', 'H 5056 HEATING-PERIOD SOURCE STATUS' in subreport and 'modified monthly amplitude' in subreport)

# Production safety and independent regression boundaries.
src='\n'.join(p.read_text(encoding='utf-8', errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle filename in production', 'h5057-2-alpha12-targets.json' not in src)
ck('no H5058 oracle filename in production', 'h5058-2-alpha12-targets.json' not in src)
ck('no production validation path lookup', 'validation/H5057_2_2025' not in src and 'validation/H5058_2_2025' not in src)
if A31.exists():
    ck('H5057 normative source byte-identical alpha31', tree_hash(R/'src/IVANCALC.Eaw.Normative.At2025/H5057_1') == tree_hash(A31/'src/IVANCALC.Eaw.Normative.At2025/H5057_1'))
    ck('H5058 normative source byte-identical alpha31', tree_hash(R/'src/IVANCALC.Eaw.Normative.At2025/H5058_1') == tree_hash(A31/'src/IVANCALC.Eaw.Normative.At2025/H5058_1'))
    ck('H5057 alpha12 oracle byte-identical alpha31', (R/'validation/H5057_2_2025/h5057-2-alpha12-targets.json').read_bytes() == (A31/'validation/H5057_2_2025/h5057-2-alpha12-targets.json').read_bytes())
    ck('H5058 alpha12 oracle byte-identical alpha31', (R/'validation/H5058_2_2025/h5058-2-alpha12-targets.json').read_bytes() == (A31/'validation/H5058_2_2025/h5058-2-alpha12-targets.json').read_bytes())

for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha32-acceptance.json'
    ck(prefix+' alpha32 acceptance exists', p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8'))
        ck(prefix+' alpha32 acceptance fail closed', d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False and d.get('compiledExecutionPerformed') is False)
        ck(prefix+' alpha32 release', d.get('release')=='v0.6.0-alpha.32')

failed=[name for name,ok in checks if not ok]
for name,ok in checks: print(('PASS | ' if ok else 'FAIL | ')+name)
print(f'alpha32 heating-period / Annex-C audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED: ' + ' || '.join(failed))
sys.exit(1 if failed else 0)
