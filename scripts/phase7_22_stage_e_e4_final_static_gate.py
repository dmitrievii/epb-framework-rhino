#!/usr/bin/env python3
from pathlib import Path
import json, re, sys
r=Path(__file__).resolve().parents[1]
files={
'comp':r/'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActiveFacadeControlComponent.cs',
'avf':r/'src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AvfIntegration.cs',
'rt':r/'src/IVANCALC.Eaw.BuildingIntegration/Envelope/AdaptiveEnvelopeRuntime.cs',
'mat':r/'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs',
'calc':r/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs',
'sc':r/'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
'old':r/'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActivelyVentilatedFacadeControlComponent.cs',
'proj':r/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj',
'cold':r/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs',
'e4test':r/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageE4.Tests/Program.cs',
'pub':r/'specification/phase7_22/stage_e_final_public_component_snapshot.json',
'mono':r/'specification/phase7_22/stage_e_final_monolithic_component_snapshot.json',
}
t={k:p.read_text() for k,p in files.items()}
checks=[]
def A(cond,name): checks.append((bool(cond),name))
# component contract 1-24
A(files['comp'].exists(),'E4 normal component exists')
A('class StageEActiveFacadeControlComponent' in t['comp'],'E4 component class')
A('"Active Facade Control"' in t['comp'],'canonical E4 name')
A('StageFUiNormalization.AdaptivePanel' in t['comp'],'E4 palette group')
A('GH_Exposure.quarternary' in t['comp'],'E4 component grouped in Adaptive / Active Facade')
A('c7bb9b30-1bfe-578e-8e53-913d4fcd18ec' in t['comp'],'E4 GUID frozen')
for x in ['Active Facade States','Part1 Cavity Air Path','RAD Low','RAD High','Neutral Mode','Control Source','HC Method','Property Convergence Tolerance','Maximum Property Iterations']:
 A(f'"{x}"' in t['comp'],f'E4 input {x}')
for x in ['Control Signals','Previous 24h Heating Need','Previous 24h Cooling Need','Solar Height','Incident Plane Irradiance']:
 A(f'AddGenericParameter("{x}"' not in t['comp'] and f'AddNumberParameter("{x}"' not in t['comp'],f'normal E4 omits raw input {x}')
A('NONE' in t['comp'] and 'SUPPLY' in t['comp'] and 'EXTRACT' in t['comp'] and 'SUPPLY_AND_EXTRACT' in t['comp'],'physical Part1 cavity path choices')
A('Table 33 does not provide a universal AVF RAD threshold' in t['comp'],'RAD provenance boundary explicit')
A('Hourly DAY/HC/RAD arrays: NONE' in t['comp'],'normal E4 report says no raw arrays')
A('HFLOW: same-hour ISO 52016-1' in t['comp'],'normal E4 report states same-hour HFLOW')
# resolver/plan 25-39
A('class Iso52016Part3AvfTable34PreferenceResolver' in t['avf'],'Table34 preference resolver exists')
A('supplyAirViaCavity' in t['avf'],'resolver owns supply path')
A('extractAirViaCavity' in t['avf'],'resolver owns extract path')
A('AVF_EI' in t['avf'],'resolver supports supply EI alternative')
A('AVF_IE' in t['avf'],'resolver supports extract IE alternative')
A('CandidateAvfModes' in t['avf'],'resolver constrained to Table34 candidates')
A('Resolved mode' in t['avf'] and 'not a Table 34 candidate' in t['avf'],'resolver validates candidate membership')
A('NeutralModeIdentifier=null' in t['avf'],'AVF plan adds explicit neutral policy')
A('RequireTable17ClimateForNaturalVentilation=true' in t['avf'],'AVF plan has climate requirement ownership')
A('mode=CanonicalMode(mode)' in t['avf'],'Table34 preferred modes canonicalized')
A('AVF neutral mode' in t['avf'],'neutral physical binding validated')
A('signal.HcMode=="NE"' in t['avf'],'neutral HC branch exists')
A('T34-NE-OUTSIDE-TABLE34' in t['avf'],'neutral trace explicitly outside Table34')
A('no heating/cooling Table-34 row is invented' in t['avf'],'neutral row not invented')
A('_selectedMode is null||_input is null' in t['avf'],'neutral property resolution permitted without fake Table34 rule')
# runtime definition/history 40-56
A('record EawStageEAvfControlDefinition' in t['rt'],'typed E4 definition exists')
A('PreferredModeByTable34RuleId => Iso52016Part3AvfTable34PreferenceResolver.Resolve' in t['rt'],'typed definition derives Table34 map')
A('RadiationLowThresholdWattsPerSquareMetre' in t['rt'],'RAD low typed')
A('RadiationHighThresholdWattsPerSquareMetre' in t['rt'],'RAD high typed')
A('RAD High must be finite and greater than RAD Low' in t['rt'],'RAD thresholds validate')
A('HC=NE is outside Table 34' in t['rt'],'neutral policy required')
A('Automatic Table-34 control resolves' in t['rt'],'resolved modes must exist physically')
A('Iso52016Part3Iso52022AvfPhysicsProvider' in t['rt'],'normal E4 accepts native ISO52022 provider')
A('Iso52016Part3BufferAvfPhysicsProvider' in t['rt'],'normal E4 accepts BUF provider')
A('Advanced/Validation external-physics route' in t['rt'],'external resolved physics rejected from normal E4')
A('class EawStageEAvfRuntimeState' in t['rt'],'E4 runtime state exists')
A('Queue<EawStageEHistoryHour>' in t['rt'],'E4 owns rolling completed history')
A('HasCompleted24Hours' in t['rt'],'E4 enforces completed 24h history')
A('Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize' in t['rt'],'E4 DAY/HC materialized automatically')
A('Iso52016Part3ModeDerivation.Radiation' in t['rt'],'E4 RAD derived automatically')
A('AVF RAD threshold deadband requires a previous RL/RH state' in t['rt'],'E4 RAD persistence fails closed')
A('class EawStageEAvfCompositeController' in t['rt'],'E4 same-hour composite controller exists')
# executor 57-75
A('IReadOnlyList<EawStageEAvfControlDefinition>? avfControls=null' in t['mat'],'hourly executor accepts E4 typed controls')
A('PrepareAvfControls(materialization,avfControls' in t['mat'],'E4 ownership prepared inside runtime')
A('sharedElements' in t['mat'],'adaptive/AVF same-element collision checked')
A('conflictingZones' in t['mat'],'adaptive/AVF same-zone ownership conflict checked')
A('currently cannot coexist in the same ISO 52016-1 zone solve' in t['mat'],'mixed control seam fail closed')
A('(adaptiveByZone.Count>0||avfByZone.Count>0) && first.InitializationHours<24' in t['mat'],'E4 requires >=24h initialization')
A('automatic AVF Table-34 control did not establish' in t['mat'],'annual boundary E4 fail closed')
A('zoneAvfControls' in t['mat'],'zone-level E4 ownership consumed')
A('ExecuteStageEAvfHour' in t['mat'],'E4 same-hour executor exists')
A('foreach(var c in zoneAvfControls)c.Commit(' in t['mat'],'completed E4 hours committed to rolling history')
A('STAGE_E_E4_AUTOMATIC_AVF' in t['mat'],'E4 runtime diagnostics emitted')
A('Table34=runtime' in t['mat'],'diagnostic identifies runtime Table34')
A('raw-signal-input=NONE' in t['mat'],'diagnostic asserts no raw signal input')
A('STAGE_E_E4_AVF_CONTROL_OWNERSHIP' in t['mat'],'E4 ownership diagnostic exists')
A('TransparentExterior' in t['mat'],'E4 restricts to transparent exterior')
A('owned by more than one Stage-E control' in t['mat'],'duplicate E4 ownership fails closed')
A('def.NeutralModeIdentifier,false' in t['mat'],'runtime plan uses explicit neutral and no Table17 climate for native E3 provider')
A('pair.Signal.RadMode is "RL" or "RH"' in t['mat'],'runtime preserves resolved RAD persistence')
A('LastTable34RuleId=trace.Table34RuleId' in t['mat'] and 'LastAvfMode=trace.AvfModeIdentifier' in t['mat'],'runtime records Table34/mode trace')
# Calculate / StageC 76-84
A('"Active Facade Control","AVF Control"' in t['calc'],'Calculate has E4 tail')
A('avfIndex' in t['calc'] and 'Optional=true' in t['calc'],'Calculate E4 tail optional')
A('avfRaw.Any(x => x is not EawStageEAvfControlDefinition)' in t['calc'],'Calculate rejects raw/non-E4 AVF objects')
A('raw Table-34 signal plans' in t['calc'],'Calculate explicitly rejects raw Table34 plans')
A('Adaptive/AVF controls belong to ISO52016 hourly calculation' in t['calc'],'non-ISO52016 routes fail closed for E4')
A('ExecuteAsync(model, adaptiveControls, avfControls' in t['calc'],'Calculate forwards E2+E4 controls')
A('AvfAdaptiveCalculationProfileId' in t['sc'],'distinct E4 calculation profile')
A('EAW-STAGEE-E4-CALC-100' in t['sc'],'E4 calculation diagnostic')
A('avfControls = avf.Select' in t['sc'],'E4 controls included in calculation fingerprint')
# release/snapshots/compat 85-90
mver=re.search(r'<Version>0\.7\.22-alpha\.(\d+)</Version>',t['proj']); A(bool(mver and int(mver.group(1))>=11 and 'phase7.22' in t['proj']),'Stage-E final closure retained in Alpha11-or-later cumulative release')
pub=json.loads(t['pub']); mono=json.loads(t['mono'])
A(len(pub['production'])==5 and any(x['class']=='StageEActiveFacadeControlComponent' for x in pub['production']),'final public snapshot has five production Stage-E concepts')
A(mono['concreteComponentCount']==115 and len(mono['concreteComponentTypes'])==115 and len(set(mono['concreteComponentTypes']))==115,'final monolithic snapshot exact unique 115 types')
A('IVANCALC.Eaw.Grasshopper.Components.StageEActiveFacadeControlComponent' in mono['concreteComponentTypes'],'final monolithic census contains E4 component')
A('stageEFinalCensus' in t['cold'],'cold-load retains exact Stage-E/Stage-F census support')
A('GH_Exposure.septenary' in t['old'] and 'StageFUiNormalization.AdaptivePanel' in t['old'],'explicit hourly Table34 control grouped in Adaptive / Validation')
assert len(checks)==90, len(checks)
fail=[]
for ok,name in checks:
 print(('PASS' if ok else 'FAIL')+' | '+name)
 if not ok: fail.append(name)
print(f'PHASE 7.22 STAGE E E4 FINAL STATIC GATE: {90-len(fail)}/90 PASS')
if fail:
 print('FAILED: '+'; '.join(fail),file=sys.stderr);sys.exit(1)
