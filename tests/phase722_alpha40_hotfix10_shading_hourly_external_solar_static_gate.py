from pathlib import Path
import re, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def req(name,cond): checks.append((name,bool(cond)))
def t(rel): return (R/rel).read_text(encoding='utf-8')

sp=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs')
sg=t('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs')
fixed=t('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/FixedShadingMonthlyRuntime.cs')
stagec=t('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs')
stageh=t('src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs')
core=t('src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs')
simple=t('src/IVANCALC.Eaw.BuildingIntegration/Envelope/SimpleSolarProtectionRuntime.cs')
hourly=t('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
extcore=t('src/IVANCALC.Eaw.BuildingIntegration/Solar/ExternalSolarIrradiance.cs')
extgh=t('src/IVANCALC.Eaw.Grasshopper/Components/Solar/ExternalSolarComponents.cs')
workflow=t('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
goo=t('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
tb=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageB.Tests/Program.cs')
th=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs')
tg=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG2.Tests/Program.cs')
hp=t('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs')
tw=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.WorkflowTasks.Tests/Program.cs')
buildgha=t('scripts/BUILD_GHA.bat')
phase64=t('tests/IVANCALC.Eaw.Grasshopper.Phase64.Energy3DViewer.Tests/Program.cs')
phase65=t('tests/IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests/Program.cs')
alpha36=t('scripts/phase7_22_alpha36_current_snapshot_static_gate.py')

coldload=t('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
hf10census=t('specification/phase7_22/hotfix10_shading_hourly_external_solar_monolithic_component_snapshot.json')

req('monthly fixed shading recomputes retained current parametric geometry before stale Fs cache',
    'hasParametricGeometry' in fixed and 'StageBFixedShadingFactorResolver.Resolve' in fixed and 'cached factors remain the' in fixed and 'fallback only for factor-only' in fixed)
req('native MONTHLY and hourly-to-monthly projection both use hardened shading resolver',
    'StageBFixedShadingMonthlyRuntime.Resolve' in stagec and 'StageBFixedShadingMonthlyRuntime.Resolve' in stageh)
req('Repair6 Window Set empty selector means zero windows; explicit empty+Invert selects all',
    'if(selectors.Length>0)foreach(var s in selectors)switch(s)' in sg and 'if(invert){var all=refs.Keys.ToHashSet' in sg and 'Empty selects no windows; use Invert=true with an empty selection to select all windows.' in sg)
req('Solar Protection owns explicit Override and hides deprecated serialized state',
    '"Override","Override"' in sp and 'Deprecated Compatibility State' in sp and 'StageBParamVisibility.Set(this,4,false)' in sp)
req('Solar Protection Monthly Control value list defaults AUTOMATIC',
    '"Monthly Control"' in sp and 'new EawValueListItemSpec("Automatic","\\"AUTOMATIC\\"",true)' in sp)
req('Solar Protection Hourly Control defaults ISO reference irradiance',
    '"Hourly Control"' in sp and 'ISO_REFERENCE_IRRADIANCE' in sp and 'Irradiance · ISO reference 10/15 klux' in sp)
req('hourly control survives authoring into construction assignment contract',
    'SolarProtectionHourlyControl' in core and 'HourlyControl=hourlyControl' in sp and 'sp?.HourlyControl??"OFF"' in sp and 'HourlyControl' in goo)
req('Window Override positional API remains backward compatible by appending hourly field after Source',
    re.search(r'int Priority = 0,\s*string Source = "WINDOW_OVERRIDE",\s*string SolarProtectionHourlyControl = "OFF"',core,re.S) is not None)
req('ISO reference conversion uses Kv=115 and 10/15/30 klux radiation levels',
    all(x in simple for x in ['LuminousEfficacyLumensPerWatt = 115d','10000d / LuminousEfficacyLumensPerWatt','15000d / LuminousEfficacyLumensPerWatt','30000d / LuminousEfficacyLumensPerWatt']))
req('temperature-banded simplified control uses 22/24 C',
    'HighTemperatureBoundaryCelsius = 22d' in simple and 'VeryHighTemperatureBoundaryCelsius = 24d' in simple and 'ResolveTemperatureBanded' in simple)
req('simplified controller is stateful hysteresis',
    'PreviousClosed' in simple and 'previousClosed ? irradiance > low : irradiance >= high' in simple and 'Commit()' in simple)
req('hourly executor uses current incident irradiance on each controlled element plane',
    'IncidentSolarIrradianceByOrientationWattsPerSquareMetre' in hourly and 'BuildSimpleSolarProtectionHourController' in hourly)
req('explicit Stage-E / ISO52016-3 control supersedes ordinary simplified owner',
    'HOURLY_SIMPLE_SOLAR_PROTECTION_SUPERSEDED' in hourly and 'STAGE_E_OVERRIDES_SIMPLE_CONTROL' in hourly and 'PrepareSimpleSolarProtectionControls' in hourly)
req('hourly direct control execution is auditable',
    'HOURLY_SIMPLE_SOLAR_PROTECTION_EXECUTED' in hourly and 'controlled-hours=' in hourly and 'active-hours=' in hourly)
req('external Solar Geometry Exchange accepts Construction Context for placed parametric shading',
    'Construction Context' in extgh and 'CollectConstructionFixedShading' in extgh and 'TryPlaceFixedShading' in extgh)
req('external fixed-shading IDs are recorded only after actual geometry placement',
    'context.Add(placed);' in extgh and 'ids.Add(element.ElementId);' in extgh and 'ids.Add(g.ElementId);any=true;' in extgh)
req('external 1-vs-N target mismatch explains direct Targets contract and rejects Building Brep substitution',
    'do not replace them with one Building Brep' in extcore and 'exchange manifest requires' in extcore)
req('EXTERNAL_RAYTRACING discovers supplied Solar Radiation component by real GUID without compile-time project reference',
    '8f1489ea-3e07-4eba-bc05-b614ea3de206' in workflow and 'ComponentServer.EmitObject' in workflow and 'external.ivancalc-solar-radiation' in workflow)
req('native Grasshopper ComponentServer lookup is root-qualified and cannot bind to IVANCALC.Eaw.Grasshopper namespace',
    'global::Grasshopper.Instances.ComponentServer.EmitObject' in workflow and 'if(Grasshopper.Instances.ComponentServer.EmitObject' not in workflow)
req('cross-library discovery verifies public port contract',
    all(x in workflow for x in ['inputs.Contains("epw")','inputs.Contains("targets")','inputs.Contains("context")','inputs.Contains("run")','inputs.Contains("mode")','inputs.Contains("outputMode")','outputs.Contains("results")']))
req('EXTERNAL_RAYTRACING wires Targets/Context/results plus construction-owned shading',
    all(x in workflow for x in ['L("exchange","Targets","external-solar","targets")','L("exchange","Context","external-solar","context")','L("external-solar","results","solar","External Results")','L("constructions","Construction Context","exchange","Construction Context")']))
req('EXTERNAL_RAYTRACING shares the Climate EPW source with Solar Radiation',
    'ScheduleSharedExternalSolarEpw' in workflow and 'externalInput.AddSource(climateInput.Sources[0])' in workflow)
req('missing external GHA degrades to explicit placeholder rather than broken workflow creation',
    'ExternalSolarRadiationMissingComponent' in workflow and 'IVANCALC.SolarRadiation.Grasshopper is not loaded' in workflow)
req('compiled regressions cover Hotfix10 monthly Overhang + SideFin stale caches',
    'HOTFIX10_PHYSICAL_OVERHANG_STALE_CACHE' in th and 'HOTFIX10_PHYSICAL_SIDE_FIN_STALE_CACHE' in th)
req('compiled regressions cover Solar Protection defaults + direct hourly execution',
    'defaults direct Hourly Control to ISO reference irradiance hysteresis' in tb and 'direct hourly Solar Protection execution is auditable' in hp)
req('compiled regression covers Repair6 empty Window Set = zero and explicit empty+Invert = all',
    'Window Set empty selector resolves zero analytical windows' in tg and 'Window Set explicitly selects all analytical windows only via Invert=true on an empty selection' in tg)
req('compiled regression covers EXTERNAL_RAYTRACING automatic cross-library wiring contract',
    'EXTERNAL_RAYTRACING wires exchange Targets to Solar Radiation targets' in tw and 'external.ivancalc-solar-radiation' in tw)
req('compiled regression preserves old positional Window Override constructor semantics',
    'preserves Hotfix9 positional Window Override constructor semantics' in hp)

req('Windows BUILD_GHA restore gates disable project-parallel restore and MSBuild node reuse after MSB4166 worker crash',
    buildgha.count('dotnet restore ')==12 and buildgha.count('--disable-parallel')>=12 and 'set "MSBUILDDISABLENODEREUSE=1"' in buildgha)
req('Windows BUILD_GHA serializes build graphs after Phase 6.4 gate instability',
    buildgha.count('dotnet build -m:1')>=15 and 'Phase 6.4 stub build' in buildgha and 'Phase 6.4 test execution' in buildgha)
req('Windows BUILD_GHA persists exact Phase 6.4 gate diagnostics instead of only tailing the production compile log',
    'PHASE64_RUN_LOG' in buildgha and 'gate-phase64-run.log' in buildgha and 'Exact failing gate output' in buildgha and '-flp:"logfile=%LOG%;verbosity=normal;append"' in buildgha)
req('Phase 6.4 regression follows Phase 6.10/6.11 quick-workflow ownership instead of resurrecting stale Scenario/Summary components',
    'AT workflow no standalone Scenario Selector' in phase64 and 'AT workflow no standalone Result Summary' in phase64 and 'AT Charts owns Scenario selector' in phase64)
req('Phase 6.5 regression follows current quick AT workflow and keeps result/scenario presentation in Energy Charts',
    'AT2025 workflow omits standalone Scenario Selector' in phase65 and 'AT2025 workflow omits standalone Compliance' in phase65 and 'AT2025 workflow omits standalone Result Summary' in phase65 and 'routes result/scenario presentation through Energy Charts' in phase65)
req('later alpha36 architecture gate still requires Scenario/Summary/Compliance absence in AT workflow',
    all(x in alpha36 for x in ['AT workflow no Scenario Selector','AT workflow no Summary','AT workflow no Compliance']))

req('Hotfix10 owns a new cumulative cold-load census instead of rewriting immutable alpha40 baseline',
    'hotfix10_shading_hourly_external_solar_monolithic_component_snapshot.json' in coldload and 'File.Exists(hotfix10Census) ? hotfix10Census' in coldload and '"assemblyTypeCount": 2793' in hf10census and '"concreteComponentCount": 133' in hf10census)
req('Hotfix10 census includes the intentional external-solver missing placeholder component',
    'IVANCALC.Eaw.Grasshopper.Components.ExternalSolarRadiationMissingComponent' in hf10census)

failed=[n for n,ok in checks if not ok]
for n,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
print(f'ALPHA40 HOTFIX10 SHADING / HOURLY CONTROL / EXTERNAL SOLAR STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
