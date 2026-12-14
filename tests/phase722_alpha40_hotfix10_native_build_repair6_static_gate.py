#!/usr/bin/env python3
from pathlib import Path
import csv, json, re, sys
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def req(name, cond, detail=''):
    ok=bool(cond); checks.append((name,ok,detail)); print(('PASS' if ok else 'FAIL')+': '+name+((' -- '+detail) if detail else ''))
    return ok
def txt(rel): return (ROOT/rel).read_text(encoding='utf-8', errors='replace')
stubs=txt('tools/IVANCALC.Eaw.Grasshopper.ApiStubs/GrasshopperApiStubs.cs')

# 1 Calculate default Run=true: frozen contract + public parameter registry.
contract=json.loads(txt('specification/phase4/grasshopper_component_contract_v1.json'))
components=contract.get('components', contract if isinstance(contract,list) else [])
calc=next((c for c in components if isinstance(c,dict) and c.get('contractId')=='eaw.calculate.complete'),None)
run=next((i for i in (calc or {}).get('inputs',[]) if i.get('name')=='Run'),None)
req('Calculate frozen contract defaults Run=true', run is not None and run.get('default') is True)
with open(ROOT/'specification/phase4/grasshopper_parameter_registry_v1.csv', newline='', encoding='utf-8-sig') as f:
    rows=list(csv.DictReader(f))
reg=next((r for r in rows if r.get('ContractId')=='eaw.calculate.complete' and r.get('Direction')=='Input' and r.get('Name')=='Run'),None)
# Registry headers varied historically; fall back to raw row if needed.
raw_registry=txt('specification/phase4/grasshopper_parameter_registry_v1.csv')
req('Calculate parameter registry defaults Run=true', reg is not None and any(str(v).strip().lower()=='true' for v in reg.values()) or 'eaw.calculate.complete,Input,1,Run,Run,Boolean,,,Item,true,,true,false' in raw_registry)

# 2 Zone Generator defaults and dynamic Glazing Ratio.
zone=txt('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
for label,needle in [
 ('Zone Generator default Window mode is FacadeWWR','string windowModeText = "FacadeWWR";'),
 ('Zone Generator default Ground elevation is 0 m','double groundElevationM = 0.0;'),
 ('Zone Generator default North is 0 deg','double northAngle = 0.0;'),
 ('Zone Generator default Adjacency gap is 0.40 m','double adjacencyGap = 0.40;'),
 ('Zone Generator default Wall minimum tilt is 60 deg','double wallMinTilt = 60.0;'),
 ('Zone Generator uses physically dynamic native input schema','StageFDynamicInputs.Ensure(this, desiredInputs' ),
]: req(label, needle in zone)
req('Glazing Ratio physically exists only for GFR modes',
    'mode == WindowCreationMode.GlazingToFloorRatio || mode == WindowCreationMode.ManualAndGlazingToFloorRatio' in zone and 'if (glazingToFloor) result.Add(GlazingRatioInput);' in zone and 'input.Hidden' not in zone)
req('Glazing Ratio automatic slider is created only after the dynamic GFR input exists',
    'private void ScheduleGlazingRatioController' in zone and 'if (!glazingToFloor) return;' in zone and 'CreateSlider(doc, "GlazingRatio"' in zone)
controller_body=zone[zone.find('private void ScheduleDefaultControllers'):zone.find('private void UpdateGlazingRatioInput')]
req('No automatic Ground/North/Adjacency/Wall-min-tilt sliders are created',
    all(x not in controller_body for x in ['"GroundElevation"','"NorthAngle"','"AdjacencyGap"','"WallMinTilt"']))
req('FacadeWWR is selected in the automatic Window Mode list',
    'new[] { "None", "FacadeWWR", "GlazingToFloorRatio", "Manual", "Manual+FacadeWWR", "Manual+GlazingToFloorRatio" }, 1' in controller_body)

# 3 Window-set ownership semantics.
env=txt('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs')
window_helper=env[env.find('public static EawWindowSet ResolveWindowSet'):env.find('public static EawOpaqueSet ResolveOpaqueSet')]
window_class=env[env.find('public sealed class WindowSetComponent'):]
req('Empty Window Set no longer implicitly selects all windows', 'if(selectors.Length>0)foreach' in window_helper and 'if(selectors.Length==0)selected.UnionWith(refs.Keys)' not in window_helper)
req('Empty Window Set + Invert remains explicit all-window selection', 'all.ExceptWith(selected);selected=all;' in window_helper and 'Empty selects no windows; use Invert=true with an empty selection to select all windows.' in window_class)

# 4 3D Viewer owns settings; redundant legacy socket is removed.
viewer=txt('src/IVANCALC.Eaw.Grasshopper/Components/Results/Energy3DViewerComponent.cs')
legacy=txt('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyViewSettingsComponent.cs')
workflow=txt('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
req('3D Viewer exposes integrated former View Settings controls', all(x in viewer for x in ['"Display Mode"','"Metric"','"Period"','"Normalization"','"Range Mode"','"Palette"','"Transparency"','"Show Legend"','"Preview"']))
req('3D Viewer has no redundant legacy Settings socket', 'p.AddGenericParameter("View Settings"' not in viewer and 'Params.Input[2].Hidden' not in viewer)
req('Standalone View Settings component is hidden legacy compatibility only', 'public override GH_Exposure Exposure => GH_Exposure.hidden;' in legacy)
req('New workflow does not instantiate standalone View Settings', workflow.count('new EnergyViewSettingsComponent()')==1 and workflow.count('utility.energy-view-settings')==1)
phase64=txt('tests/IVANCALC.Eaw.Grasshopper.Phase64.Energy3DViewer.Tests/Program.cs')
req('Phase 6.4 regression enforces merged Viewer architecture', 'viewer owns integrated settings' in phase64 and 'workflow no standalone View Settings' in phase64)

# 5 Solar Protection low-gTot provenance + ISO13790 runtime execution.
construction=txt('src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs')
stagec=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs')
stageh=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs')
req('Solar Protection override carries source-backed low-gTot justification', 'SolarProtectionLowGtotJustification' in construction)
req('Monthly AT materialization forwards low-gTot justification', 'SolarProtectionLowGtotJustification' in stagec and 'new SolarShadingDefinition' in stagec)
req('EPW-monthly materialization forwards low-gTot justification', 'SolarProtectionLowGtotJustification' in stageh and 'new SolarShadingDefinition' in stageh)
legacy13790=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/ISO13790/Iso13790LegacyRuntime.cs')
req('ISO13790 executes shared stateful simple Solar Protection controller', 'EawSimpleSolarProtectionReferenceControl.ResolveClosed' in legacy13790 and 'ISO13790_SIMPLE_SOLAR_PROTECTION_OWNERSHIP' in legacy13790)
hourly_test=txt('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs')
req('ISO13790 ordinary Solar Protection has compiled regression', 'ISO13790 ordinary Solar Protection reduces hourly solar gains' in hourly_test and 'ISO13790 Solar Protection execution is auditable' in hourly_test)

# 6 Reflection Class and EPW MONTHLY ordinary shading regressions.
stageb_test=txt('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageB.Tests/Program.cs')
req('Reflection Class has numeric external blind/shutter regressions', 'Reflection Class changes external-blind Table 19 gTot' in stageb_test and 'Reflection Class changes external-shutter Table 19 gTot' in stageb_test)
stageh_test=txt('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs')
req('EPW + MONTHLY Solar Protection regression exists', 'EPW + MONTHLY Solar Protection changes monthly solar gains' in stageh_test)
req('EPW + MONTHLY Overhang regression exists', 'EPW + MONTHLY Overhang changes monthly solar gains' in stageh_test)
req('EPW + MONTHLY Side Fin regression exists', 'EPW + MONTHLY Side Fin changes monthly solar gains' in stageh_test)

# 7 External raytracing -> monthly path, ownership, value fingerprint.
req('MONTHLY external field is consumed instead of rejected', 'MaterializeMonthlyClimate(source, incidentSolarField)' in stageh or 'MaterializeMonthlyClimate(' in stageh and 'incidentSolarField' in stageh)
all_cs='\n'.join(txt(str(p.relative_to(ROOT))) for p in (ROOT/'src/IVANCALC.Eaw.Grasshopper').rglob('*.cs'))
req('Old MONTHLY external-solar unsupported hard-block is absent from active Grasshopper components', 'External per-surface hourly raytracing is not an input to the AT2025 MONTHLY demand route' not in all_cs)
req('External raytracing owns fixed shading and prevents double Fs multiplication', 'incidentSolarField?.FixedShadingGeometryIncluded == true' in stageh and 'externalOwnsFixedShading ? 1d : fixedShading.HeatingFactor' in stageh and 'externalOwnsFixedShading ? 1d : fixedShading.CoolingFactor' in stageh)
req('Monthly bridge cache fingerprint includes materialized climate value arrays', 'BridgeClimateValueFingerprint(climate)' in stageh and 'Monthly=x.MonthlyIrradiationKWhPerSquareMetre.ToArray()' in stageh)
req('External MONTHLY low/high field regression exists', 'REPAIR6_EXTERNAL_MONTHLY_FIXTURE' in stageh_test and 'var lowField=ExternalField(80.0,true);' in stageh_test and 'var highField=ExternalField(500.0,true);' in stageh_test and 'external MONTHLY incident field changes native monthly solar gains' in stageh_test)

# 8 Solar Exchange preview and physical net opaque export.
solar=txt('src/IVANCALC.Eaw.Grasshopper/Components/Solar/ExternalSolarComponents.cs')
req('Solar Exchange geometry preview is disabled by default through native IGH_PreviewObject contract', 'p[0] is IGH_PreviewObject targetPreview' in solar and 'p[1] is IGH_PreviewObject contextPreview' in solar)
req('Native Solar Exchange physically materializes net opaque targets', 'bindings = MaterializeNetOpaqueTargets(model, bindings, extractionDiagnostics).ToList();' in solar and '#if !GRASSHOPPER_STUBS' in solar)
req('Native planar net cut uses Rhino planar region construction', 'Brep.CreatePlanarBreps(loops,tol)' in solar and 'Curve.ProjectToPlane' in solar)
req('Unsupported net-cut geometry fails closed through manifest diagnostics', 'ERROR:EXTERNAL_SOLAR_NET_CUT_FAILED' in solar and 'overlapping opaque/window targets are refused instead of being raytraced twice' in solar)
manifest=txt('src/IVANCALC.Eaw.BuildingIntegration/Solar/SolarExchangeManifestFactory.cs')
req('Physical net opaque manifest contract bypasses post-raytrace algebraic window subtraction', 'NetOpaqueGeometry' in manifest and 'SubtractedSurfaceElementIds' in manifest)
external_test=txt('tests/IVANCALC.Eaw.ExternalSolarExchange.Tests/Program.cs')
req('External exchange compiled regression covers physical net opaque target', 'physical net opaque target bypasses algebraic reconstruction' in external_test)

# 9 Native Rhino/Grasshopper API compile-safety regression after Windows Repair6 failure.
req('Native parameter preview flags never call Hidden on IGH_Param directly', all(x not in zone+viewer+solar for x in ['input.Hidden =','Params.Input[2].Hidden =','p[0].Hidden =','p[1].Hidden =']))
req('External Solar imports SurfaceElementKind from authoritative Analysis.Contracts namespace', 'using IVANCALC.Analysis.Contracts;' in solar)
dynamic=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/DynamicInputs.cs')
req('Dynamic input synchronizer supports native Boolean parameters', 'EawDynamicInputKind.Boolean' in dynamic and 'Param_Boolean' in dynamic)

# 9b Native Windows compiler-host hardening. The project targets net8.0, but the
# acceptance machine may legitimately use a newer installed SDK (currently 9.0.200).
# The failure mode being mitigated is Roslyn compiler-server/process instability, not
# target-framework incompatibility.
build_bat=txt('scripts/BUILD_GHA.bat')
global_sdk=json.loads(txt('global.json'))
req('global.json preserves the historical major roll-forward policy',
    global_sdk.get('sdk',{}).get('version')=='8.0.100' and global_sdk.get('sdk',{}).get('rollForward')=='major')
req('Windows build accepts installed SDK 8+ while keeping net8.0 target frameworks',
    'SDK 8+ accepted' in build_bat and 'Active SDK %ACTIVE_DOTNET_SDK% is too old' in build_bat and '.NET 9 fallback is intentionally disabled' not in build_bat and 'ENSURE_DOTNET8.ps1' not in build_bat)
req('All build invocations disable shared Roslyn compilation and project-reference parallelism',
    build_bat.count('-p:UseSharedCompilation=false') >= 15 and build_bat.count('-p:BuildInParallel=false') >= 15 and build_bat.count('--disable-build-servers') >= 15)
req('Compiler-host process globally disables MSBuild server, Dynamic PGO and tiered compilation',
    'set "DOTNET_CLI_USE_MSBUILD_SERVER=0"' in build_bat and 'set "DOTNET_TieredPGO=0"' in build_bat and 'set "COMPlus_TieredPGO=0"' in build_bat and 'set "DOTNET_TieredCompilation=0"' in build_bat and 'set "COMPlus_TieredCompilation=0"' in build_bat)

# 10 Repair6 cumulative cold-load snapshot.
census_path=ROOT/'specification/phase7_22/hotfix10_native_build_repair6_monolithic_component_snapshot.json'
census=json.loads(census_path.read_text())
req('Repair6 cumulative census is 2803 CLR types / 133 GH components', census.get('assemblyTypeCount')==2803 and census.get('concreteComponentCount')==133)
cold=txt('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
req('Cold-load gate prefers Repair6 census over Hotfix10 census', cold.find('hotfix10_native_build_repair6_monolithic_component_snapshot.json') < cold.find('hotfix10_shading_hourly_external_solar_monolithic_component_snapshot.json'))

req('Strict stubs model native preview ownership separately from IGH_Param', 'public interface IGH_PreviewObject' in stubs and 'public abstract class GH_Param : IGH_Param, IGH_PreviewObject' in stubs and 'bool Hidden { get; set; }' not in stubs[stubs.index('public interface IGH_Param'):stubs.index('public interface IGH_PreviewObject')])
passed=sum(ok for _,ok,_ in checks)
print(f'REPAIR6 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
