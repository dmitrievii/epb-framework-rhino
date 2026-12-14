#!/usr/bin/env python3
from pathlib import Path
import re, sys
root=Path(__file__).resolve().parents[1]
checks=[]
def C(cond,name): checks.append((bool(cond),name))
def text(p): return (root/p).read_text(encoding='utf-8')

comp=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlComponent.cs'))
calc=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs'))
rt=text(Path('src/IVANCALC.Eaw.BuildingIntegration/Envelope/AdaptiveEnvelopeRuntime.cs'))
mat=text(Path('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs'))
cr=text(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs'))
csproj=text(Path('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
legacy=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeAutoControlComponent.cs'))

# Production control surface.
C('class StageEAdaptiveControlComponent' in comp,'E2 Adaptive Control component exists')
C('"Adaptive Control","Adaptive Control"' in comp,'E2 canonical component name')
C('public override GH_Exposure Exposure=>GH_Exposure.primary' in comp,'E2 component is primary')
inp=comp.split('protected override void RegisterInputParams',1)[1].split('protected override void RegisterOutputParams',1)[0]
C(inp.count('p.AddGenericParameter(')==2,'E2 component has exactly two generic inputs')
C('"Adaptive Product"' in comp and '"Adaptive Settings"' in comp,'E2 inputs are product + settings')
for forbidden in ['Previous 24h Heating Need','Previous 24h Cooling Need','Previous 24h Mean Operative T','Previous 24h Mean Outdoor T','Incident Plane Irradiance','Solar Height','Occupancy Factor','Internal Desk Illuminance']:
    C(forbidden not in comp,f'normal E2 component omits raw input: {forbidden}')
C('ResolveExecutableStateSource()' in comp,'E2 requires source-backed executable physical state source')
C('CNTRL_INTEGR remains fail-closed' in comp,'integrated predictive control remains fail closed')
C('PreviousCompleted24hNeedsAndOperativeTemperatureAM1' in comp,'E2 owns source-defined AM1 HC method')
C('Raw signals: NONE' in comp,'E2 report states raw signals absent')
C('TINT/HFLOW: same-hour solver-coupled' in comp,'E2 report preserves same-hour TINT/HFLOW ownership')

# Calculate seam: optional tail only, raw plans rejected, legacy route fail-closed.
C('AddGenericParameter("Adaptive Control"' in calc,'Calculate has Adaptive Control tail input')
C('GH_ParamAccess.list' in calc and 'Optional=true' in calc,'Calculate adaptive tail is optional list')
C('RegisterContractInputs(pManager, Id);' in calc,'frozen Calculate Model/Run contract retained before tail')
C('adaptiveRaw.Any(x => x is not EawStageEAdaptiveControlDefinition)' in calc,'Calculate rejects non-Stage-E/raw control objects')
C('raw signal plans and arbitrary objects are not accepted' in calc,'Calculate raw signal plans explicitly rejected')
C(('Stage-E adaptive controls require the generic EPB Model / ISO 52016 hourly route' in calc) or ('Stage-E adaptive/AVF controls require the generic EPB Model / ISO 52016 hourly route' in calc),'legacy AT2025 route fails closed')
C('StageCCalculateRuntime.ExecuteAsync(model, adaptiveControls' in calc,'Calculate forwards typed controls to Stage-C runtime')

# Runtime control definition/history.
C('record EawStageEAdaptiveControlDefinition' in rt,'typed E2 control definition exists in BuildingIntegration')
C('hourly DAY/OCC/HC/RAD/GLARE/DAYL' in rt,'typed definition explicitly excludes hourly signal storage')
C('Queue<EawStageEHistoryHour>' in rt,'rolling completed-hour history is runtime-owned')
C('HasCompleted24Hours' in rt,'runtime tests completed 24 h history')
C('_history.Sum(x=>x.DurationHours)>=24d-1e-9' in rt,'24h gate uses physical duration, not row count')
C('HeatingNeedKilowattHours' in rt and 'CoolingNeedKilowattHours' in rt,'HC history derives from completed ISO52016 loads')
C('OperativeTemperatureCelsius' in rt and 'OutdoorTemperatureCelsius' in rt,'HC history includes completed thermal state')
C('signedLoadWatts>0' in rt and 'signedLoadWatts<0' in rt,'history splits signed load into heating/cooling needs')
C('Iso52016Part3Completed24hControlHistory' in rt,'runtime materializes typed Annex-C completed-24h history')
C('Iso52016Part3AutomaticControlSignalSeriesMaterializer.Materialize' in rt,'automatic signals use ISO52016-3 materializer')
C('LastOccupancyMode=signal.OccupancyMode' in rt and 'LastHcMode=signal.HcMode' in rt,'runtime records resolved OCC/HC modes')

# Hourly executor ownership and fail-closed initialization.
C('first.InitializationHours<24' in mat,'automatic route rejects <24h initialization')
C('requires at least 24 initialization hours' in mat,'short initialization has explicit fail-closed diagnostic')
C('zoneControls.Any(x=>!x.HasCompleted24Hours)' in mat,'base solver bootstrap continues until completed 24h')
C('foreach(var c in zoneControls)c.BootstrapHours++' in mat,'bootstrap hours are explicitly tracked')
C('foreach(var c in zoneControls)c.Commit(' in mat,'each completed solver hour is committed to rolling history')
C('MaterializeSignal(solarHeight,irr,operating.OccupancyFactor,null)' in mat,'DAY/RAD/GLARE/OCC derive inside hourly executor; DAYL remains null/LX')
C('materialization.SolarHeightDegrees[globalStep]' in mat,'DAY uses resolved ISO52010 solar-height time basis')
C('one.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre' in mat,'RAD/GLARE use incident-plane irradiation')
C('operating.OccupancyFactor' in mat,'OCC uses resolved operating/use context')
C('InteractiveTransparentStateController=composite' in mat,'simplified adaptive control is same-hour solver-coupled')
C('InteractiveDetailedTransparentStateController=detailedComposite' in mat,'detailed adaptive control is same-hour solver-coupled')
C('RAD threshold deadband' in mat and 'requires a previous occupied state' in mat,'unknown persistence warm-up cases are handled without invented state')
C('Annual output cannot begin with an invented or unresolved prior adaptive state' in mat,'annual boundary fails closed if no executable adaptive state established')
C('never obtained an executable Annex-C state during initialization' in mat,'post-run fail-closed guard for unresolved initialization')
C('DAYL=LX unless a source-backed desk-illuminance model is supplied' in mat,'DAYL source gap is explicit and not synthesized')
C('TINT/HFLOW same-hour solver-coupled' in mat,'runtime diagnostics preserve TINT/HFLOW same-hour ownership')
C('raw-signal-input=NONE' in mat,'runtime diagnostics assert no raw signal input')
C('mixes simplified and detailed adaptive products' in mat,'mixed adaptive element models fail closed per zone')
C("element.Kind!=Iso52016ElementKind.TransparentExterior" in mat,'adaptive controls restricted to transparent exterior element ownership')
C('owned by more than one Stage-E control' in mat,'duplicate adaptive ownership fails closed')

# Stage-C calculation provenance/profile.
C('M2-ISO52016-HOURLY-STAGE-E-E2-v1' in cr,'E2 calculation profile id is distinct')
C('DAY/OCC/HC/RAD/GLARE/DAYL were materialized inside the hourly runtime' in cr,'Calculate diagnostics expose automatic signal ownership')
C('TINT/HFLOW remained same-hour solver-coupled' in cr,'Calculate diagnostics expose same-hour signals')
C('adaptiveControls = controls.Select' in cr,'calculation fingerprint includes adaptive controls')

# Compatibility route stays Advanced.
C('GH_Exposure.tertiary' in legacy,'explicit raw-signal auto control grouped in Adaptive / Control Overrides')


# Exact E2 component/cold-load census.
mono_snapshot=text(Path('specification/phase7_22/stage_e_e2_monolithic_component_snapshot.json'))
public_snapshot=text(Path('specification/phase7_22/stage_e_e2_public_component_snapshot.json'))
cold=text(Path('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs'))
C('"concreteComponentCount": 113' in mono_snapshot,'E2 exact monolithic census is 113 concrete components')
C('StageEAdaptiveControlComponent' in mono_snapshot,'E2 monolithic census includes Adaptive Control')
C('"production"' in public_snapshot and 'StageEAdaptiveControlComponent' in public_snapshot,'E2 public snapshot contains production Adaptive Control')
C('AdaptiveEnvelopeAutoControlComponent' in public_snapshot and 'advancedCompatibility' in public_snapshot,'explicit raw-signal Auto Control is recorded as Advanced compatibility')
C('stage_e_e2_monolithic_component_snapshot.json' in cold,'cold-load prefers exact E2 census')
C('0.7.22-alpha.9-phase7.22-stage-e-e2-automatic-runtime-signals' in cold,'cold-load validates Alpha9 E2 census release')

# Version.
C(any(v in csproj for v in ['<Version>0.7.22-alpha.9</Version>','<Version>0.7.22-alpha.10</Version>','<Version>0.7.22-alpha.11</Version>','<Version>0.7.22-alpha.12</Version>','<Version>0.7.22-alpha.13</Version>','<Version>0.7.22-alpha.14</Version>','<Version>0.7.22-alpha.15</Version>','<Version>0.7.22-alpha.16</Version>']),'E2 retained in alpha9-or-later Stage-E successor')
C('stage-e-e2-automatic-runtime-signals' in csproj or 'stage-e-e3-avf-physical-authoring' in csproj or 'stage-e-final-adaptive-control-closure' in csproj or 'stage-f-f1-ui-normalization' in csproj or 'stage-f-f2-reports-provenance-diagnostics' in csproj or 'stage-f-climate-unification' in csproj or 'stage-f-palette-consolidation' in csproj or 'stage-g-zone-authoring-assignments' in csproj,'E2 retained in Stage-E successor informational version')

failed=[n for ok,n in checks if not ok]
for ok,n in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
print(f'STAGE E E2 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed:
    print('FAILED: '+', '.join(failed)); sys.exit(1)
