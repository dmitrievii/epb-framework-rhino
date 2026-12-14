from pathlib import Path
import sys
R=Path(__file__).resolve().parents[1]
checks=[]
def req(name, cond): checks.append((name,bool(cond)))
def t(rel): return (R/rel).read_text(encoding='utf-8')
sp=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs')
cat=t('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/PublicResources/B8110PublicSolarProtectionCatalog.cs')
monthly=t('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/FixedShadingMonthlyRuntime.cs')
stagec=t('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs')
stageh=t('src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs')
hourly=t('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
legacy=t('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/ISO13790/Iso13790LegacyRuntime.cs')
charts=t('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs')
tb=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageB.Tests/Program.cs')
th=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs')
hp=t('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs')

req('Solar Protection legacy public state is hidden/ignored', ('Legacy State' in sp or 'Deprecated Compatibility State' in sp) and 'StageBParamVisibility.Set(this,4,false)' in sp and 'SolveInstance' in sp)
req('Solar Protection type owns source-backed active configuration', 'ActiveConfigurationForType' in cat and 'EXTERNAL_BLIND' in cat and 'FAST_CLOSED' in cat)
req('external awnings are explicit product families rather than invented generic state', all(x in cat for x in ['EXTERNAL_AWNING_ALUMINIZED_LE5','EXTERNAL_AWNING_UNCOATED_LE5','EXTERNAL_AWNING_PERFORATION_LT15','EXTERNAL_AWNING_ACRYLIC_DENSE']))
req('monthly fixed shading can rematerialize Fs from retained parametric geometry', 'REMATERIALIZED_FROM_RETAINED_PARAMETRIC_GEOMETRY' in monthly and 'StageBFixedShadingFactorResolver.Resolve' in monthly)
req('both native AT and hourly-to-monthly paths use hardened shading resolver', 'StageBFixedShadingMonthlyRuntime.Resolve' in stagec and 'StageBFixedShadingMonthlyRuntime.Resolve' in stageh)
req('monthly Solar Protection remains Eq75 control input rather than hourly permanent state', 'new SolarShadingDefinition(control, fsH, fsC, gTot' in stagec and 'new SolarShadingDefinition(control, fsH, fsC, gTot' in stageh)
req('hourly materializer leaves base glazing open while direct/Stage-E controls own transitions', 'HOURLY_BASE_STATE=OPEN' in hourly and 'HOURLY_SIMPLE_CONTROL=' in hourly and 'STAGE_E_OVERRIDES_SIMPLE_CONTROL' in hourly and 'w.SolarEnergyTransmittance' in hourly)
req('ISO13790 result preserves zone floor-area metadata', 'ZoneMetadataByZoneId=metadata' in legacy and 'FloorAreaM2' in legacy)
req('thermal temperature chart renders line series', 's.ChartType=="Thermal Temperatures"' in charts and 'DrawLines(g,plot,s,f,brush)' in charts and 'NiceFloatingAxis' in charts)
req('compiled StageB regression covers stale state + internal gTot', 'ignores stale legacy state' in tb and 'internal Solar Protection materializes active gTot' in tb)
req('compiled StageH regression covers geometry-only monthly shading + ISO13790 normalization', ('HOTFIX9_PHYSICAL_OVERHANG_GEOMETRY_ONLY' in th or 'HOTFIX10_PHYSICAL_OVERHANG_STALE_CACHE' in th) and 'ISO13790 Thermal Need chart normalizes' in th)
req('compiled hourly regression keeps open base and executes explicit transition owner', 'ordinary Solar Protection keeps ISO52016 base window OPEN' in hp and 'direct hourly Solar Protection execution is auditable' in hp)

failed=[n for n,ok in checks if not ok]
for n,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
print(f'ALPHA40 HOTFIX9 SHADING/SOLAR/CHART/ISO13790 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
