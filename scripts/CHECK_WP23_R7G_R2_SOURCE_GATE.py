#!/usr/bin/env python3
"""R7G R2 exact source and monthly-ownership wiring STATIC gate; not native execution."""
from pathlib import Path
import hashlib, json
root=Path(__file__).resolve().parents[1]
read=lambda s:(root/s).read_text(encoding='utf-8-sig')
sha=lambda b:hashlib.sha256(b).hexdigest()
lock=json.loads(read('specification/phase7_23/wp23_r7g_r2_sia_at_monthly_source_lock.json'))
rows=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'bin','obj'}.intersection(p.relative_to(root).parts))
assert len(rows)==lock['sourceCsFileCount']==683,(len(rows),lock['sourceCsFileCount'])
fingerprint=sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in rows).encode('ascii'))
assert fingerprint==lock['sourceCsFingerprintSha256'],'source hash differs from R2 qualified candidate'
for changed in lock['changedFiles']:
    assert (root/changed['path']).exists(),changed['path']
    assert sha((root/changed['path']).read_bytes())==changed['candidateSha256'],changed['path']
old=json.loads(read('specification/phase7_23/wp23_r7g_r1_hf1_chart_provenance_source_lock.json'))
assert old['concreteComponentTypes']==lock['concreteComponentTypes'] and lock['concreteComponentCount']==137
assert "wp23_r7g_r2_sia_at_monthly_source_lock.json" in read('scripts/BUILD_PERF.ps1')
checks={
 'monthly building context': ('src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024AtNormativeMonthlyContext.cs',[
    'Sia2024AtNormativeMonthlyContext','HasNormativeComparisonPair','CalculateFromMonthlySiteClimate','SitePlaneIrradiation','At2025SurfaceIrradiationCalculator.CalculateSite']),
 'source calendar evaluation': ('src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs',['MaterializeCalendarHour','MaterializeHour']),
 'monthly schedule without EPW': ('src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalMonthlyOperatingInputs.cs',[
    'MaterializeFromAtNormative','StationaryWeekDays','profile.DaysPerWeek','MaterializeCalendarHour','DaysInMonth(2025']),
 'dual source climate/solar monthly kernel': ('src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalMonthlyThermalSolver.cs',[
    'CalculateCore','monthlySolar','SitePlaneIrradiation','Iso52010Calculator.CalculateMonthlySharedSky']),
 'AT monthly input creation in EPB Model': ('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',[
    'Sia2024AtNormativeMonthlyMaterializer.Create','SiaAtNormativeMonthly=monthly','AuthoringRoute="AT_NORMATIVE_SIA_MONTHLY"']),
 'Calculate capability enumeration and nonAT routing': ('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs',[
    'if(model.SiaAtNormativeMonthly is { MonthlyAtBridgeReady:true }) return new[]{"MONTHLY"};',
    'requested=="MONTHLY"','ExecuteSiaCanonicalMonthly']),
 'Calculate monthly execution uses site and EPW distinct branches': ('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',[
    'var atMonthly=model.SiaAtNormativeMonthly','MaterializeFromAtNormative(atMonthly)',
    'Sia2024CanonicalMonthlyThermalSolver.Calculate(atMonthly,monthlyUse,sourceShading)',
    'EAW-R7G-R2-CLIMATE-OWNER','AT_NORMATIVE SITE']),
 'monthly calendar tests': ('tests/IVANCALC.Eaw.PerformanceP3.Monthly.Tests/Program.cs',[
    'R7G R2 calendar weights cover all 8760 nominal hours',
    'R7G R2 honors source six-day operating week',
    'MaterializeCalendarHour','MaterializeHour']),
}
for title,(file,needles) in checks.items():
    txt=read(file)
    assert all(n in txt for n in needles),title
    print('PASS',title)
# Avoid accidentally giving the monthly AT route an hourly synthetic dataset.
s=read('src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024AtNormativeMonthlyContext.cs')
assert 'new EpbClimateDataset' not in s and 'EpbWeatherSample(' not in s
print(f'WP-23 R7G R2 STATIC SOURCE GATE PASS: {len(rows)} production C# files, {len(lock["changedFiles"])} changed/new files, 137 Grasshopper types; no native compilation claimed')
