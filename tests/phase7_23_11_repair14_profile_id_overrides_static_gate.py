from pathlib import Path
root=Path(__file__).resolve().parents[1]
core=(root/'src/IVANCALC.Eaw.Core/Model/Zones.cs').read_text()
usectx=(root/'src/IVANCALC.Eaw.BuildingIntegration/Envelope/GroundAudit.cs').read_text()
stageg=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/IndoorConditionsProviders.cs').read_text()
stagec=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs').read_text()
staged=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetMaterializer.cs').read_text()
phase46=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ResultPresentationComponentRuntime.cs').read_text()
h5050ref=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050ReferenceDemandConventions.cs').read_text()
paths={
'vent':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110VentilationConductanceCalculator.cs',
'loss':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/HeatLosses/B8110MonthlyHeatLossCalculator.cs',
'gains':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/InternalGains/B8110InternalHeatGainCalculator.cs',
'total':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/TotalGains/B8110TotalHeatGainCalculator.cs',
'h5056':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs',
'h5057':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs',
'h5058':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs',
'h5058a':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058AnnexACapacityResolver.cs',
'h5059':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingCalculator.cs',
'h5050':root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050OperationalElectricityCalculator.cs',
'orch':root/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs',
'period':root/'src/IVANCALC.Eaw.Orchestration/National/H5056/H5056H5057PeriodCoupling.cs',
'scenario':root/'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs',
}
texts={k:p.read_text() for k,p in paths.items()}
checks={
'canonical override contract exists': 'record UsageProfileOverrides(' in core,
'EawUseZone stores overrides not materialized profile': 'public UsageProfileOverrides? ProfileOverrides { get; init; }' in core and 'EffectiveUsageProfile' not in core,
'canonical resolver loads source identity first': 'var source = sourceProfiles.Resolve(zone.UsageProfileId);' in core,
'canonical resolver applies overrides transiently': 'UsageProfileOverrideResolution.Apply(source, zone.ProfileOverrides)' in core,
'use context carries overrides separately': 'public UsageProfileOverrides? ProfileOverrides { get; init; }' in usectx,
'Stage-G keeps source profile immutable': 'Profile=source.Profile' in stageg and 'ProfileOverrides=overrides' in stageg,
'Stage-C carries only overrides': 'ProfileOverrides=use.ProfileOverrides' in stagec and 'EffectiveUsageProfile' not in stagec,
'Stage-C exposes override diagnostic': 'EAW-STAGEC-AT-PROFILE-OVERRIDE-130' in stagec,
'Stage-D temporary zones carry overrides': 'ProfileOverrides=use.ProfileOverrides' in staged and 'EffectiveUsageProfile' not in staged,
'Phase46 ventilation consumes resolved overridden ACH': 'ResolveUsageProfile(UsageProfiles).HygienicAirChangePerHour' in phase46,
'B8110 ventilation uses canonical resolver': 'ResolveUsageProfile' in texts['vent'],
'B8110 heat-loss uses canonical resolver': 'ResolveUsageProfile' in texts['loss'],
'B8110 internal gains uses canonical resolver': 'ResolveUsageProfile' in texts['gains'],
'B8110 total gains uses canonical resolver': 'ResolveUsageProfile' in texts['total'],
'H5056 uses canonical resolver': 'ResolveUsageProfile' in texts['h5056'],
'H5057 uses canonical resolver': 'ResolveUsageProfile' in texts['h5057'],
'H5058 + Annex A use canonical resolver': 'ResolveUsageProfile' in texts['h5058'] and 'ResolveUsageProfile' in texts['h5058a'],
'H5059 uses canonical resolver': 'ResolveUsageProfile' in texts['h5059'],
'H5050 uses canonical resolver': 'ResolveUsageProfile' in texts['h5050'],
'orchestration uses canonical resolver': all('ResolveUsageProfile' in texts[k] for k in ('orch','period','scenario')),
'H5050 residential analogue explicitly clears project overrides': 'UsageProfileId = profile, ProfileOverrides = null, IsCooled = false' in h5050ref,
'no old effective-profile seam remains in production source': not any('EffectiveUsageProfile' in p.read_text(errors='ignore') or 'ResolveEffectiveUsageProfile' in p.read_text(errors='ignore') for p in (root/'src').rglob('*.cs')),
'no direct zone ProfileId re-resolution remains in normative/orchestration': all('Resolve(zone.UsageProfileId)' not in t and 'Resolve(z.UsageProfileId)' not in t and 'Resolve(projectZone.UsageProfileId)' not in t for t in texts.values()),
}
failed=[name for name,ok in checks.items() if not ok]
for name,ok in checks.items(): print(('PASS' if ok else 'FAIL'), name)
if failed: raise SystemExit(f'REPAIR14 STATIC GATE FAILED: {len(failed)}/{len(checks)}')
print(f'PHASE 7.23.11 REPAIR14 PROFILE OVERRIDE CALCULATION STATIC GATE PASS: {len(checks)}/{len(checks)}')
