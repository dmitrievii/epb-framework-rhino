#!/usr/bin/env python3
from pathlib import Path
import json,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def c(ok,name):
    checks.append((bool(ok),name)); print(('PASS' if ok else 'FAIL')+' '+name)
def t(p): return (R/p).read_text(encoding='utf-8',errors='ignore')
cs=t('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
comp=t('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs')
goo=t('src/IVANCALC.Eaw.Grasshopper/Goo/EnvelopeAssignmentContracts.cs')
assign=t('src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs')
resolved=t('src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs')
hourly=t('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
stageb=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs')
for s,n in [
('<Version>0.7.22-alpha.' ,'cumulative Phase 7.22 version'),('phase7.22-' ,'cumulative Phase 7.22 informational version'),
('class WindowManagerComponent','Window Manager'),('class WindowSetComponent','Window Set'),('class WindowOverrideComponent','Window Override'),
('class OpaqueManagerComponent','Opaque Manager'),('class OpaqueSetComponent','Opaque Set'),('class OpaqueOverrideComponent','Opaque Override')]: c(s in (cs+comp),n)
c('OpeningIds' in goo and 'EawWindowSet' in goo,'Window Set stable OpeningId contract')
c('BoundaryIds' in goo and 'EawOpaqueSet' in goo,'Opaque Set stable BoundaryId contract')
c('AdaptiveElementIds' in goo and 'WIN:' in goo,'Window adaptive target bridge')
c('EawOpaqueEnvelopeOverride' in assign and 'EawWindowEnvelopeOverride' in assign,'addressed envelope override contracts')
c('ResolveOpaque(EawConstructionRole role,string boundaryId)' in assign,'boundary-aware opaque resolution')
c('ResolveWindow(string openingId)' in assign,'opening-aware window resolution')
c('ResolvedOpaqueOverridesByBoundaryId' in assign and 'ResolvedWindowOverridesByOpeningId' in assign,'resolved addressed dictionaries')
c('ResolveOpaque(role,boundary.BoundaryId)' in resolved,'resolved EPB model uses addressed opaque construction')
c('ResolveOpaque(role,entity)' in hourly,'ISO52016 opaque materializer uses addressed construction')
c('ResolveWindow(o.OpeningId)' in hourly,'ISO52016 window materializer uses addressed construction')
c('Opaque Overrides' in stageb and 'Window Overrides' in stageb,'Construction Set exposes G2 override inputs')
c('NormativeFactorResolutionReady' in stageb,'fixed shading remains source gated')
c('sp?.Type' in stageb and 'sp?.Control' in stageb,'solar protection ownership propagated')
c('Bake required=NO' in comp,'manager workflow does not require bake')
mono=json.loads(t('specification/phase7_22/stage_g_g2_monolithic_component_snapshot.json'))
c(mono.get('concreteComponentCount')==126,'G2 monolithic census 126')
for x in ['WindowManagerComponent','WindowSetComponent','WindowOverrideComponent','OpaqueManagerComponent','OpaqueSetComponent','OpaqueOverrideComponent']:
    c(any(v.endswith('.'+x) for v in mono.get('concreteComponentTypes',[])),f'census contains {x}')
test=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG2.Tests/Program.cs')
c('equal-priority contradictory opaque overrides fail closed' in test,'conflict acceptance test')
c('unselected window inherits default construction' in test,'window inheritance acceptance test')
c('unselected roof inherits Construction Set default' in test,'opaque inheritance acceptance test')
failed=[n for ok,n in checks if not ok]
print(f'STAGE G G2 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('\n'.join('FAIL '+x for x in failed),file=sys.stderr); sys.exit(1)
