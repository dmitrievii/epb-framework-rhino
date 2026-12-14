#!/usr/bin/env python3
from pathlib import Path
import json,re,sys
root=Path(__file__).resolve().parents[1]
checks=[]
def c(ok,msg): checks.append((bool(ok),msg)); print(('PASS' if ok else 'FAIL')+' | '+msg)
def text(p): return (root/p).read_text(encoding='utf-8')
resolver=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ScenarioResolver.cs')
product=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveProductComponent.cs')
strategy=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlStrategyComponent.cs')
author=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/AdaptiveEnvelopeAuthoring.cs')
auto=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeAutoControlComponent.cs')
proj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
for token in ['NotRequired','Resolved','Unresolved','Unsupported']: c(token in resolver,f'scenario status {token}')
for prefix in ['ExRoChr','InRoChr','ExShu','ExVen','InVen']: c(prefix in resolver,f'A1 Table-C.1 prefix {prefix}')
c('No A1 Table-C.1 row exists' in resolver and 'no ScenarioId was invented' in resolver,'resolver explicitly refuses synthetic ScenarioId')
c('OFFHECO' in resolver and 'OFFHE' in resolver and 'RES' in resolver,'resolver uses source-backed space/service contexts')
c('CNTRL_INTEGR' in resolver and 'Unsupported' in resolver,'CNTRL_INTEGR remains fail closed')
c('class StageEAdaptiveProductComponent' in product and 'GH_Exposure.primary' in product,'normal Adaptive Product primary')
c('"Adaptive Product","Adaptive Product"' in product,'normal Adaptive Product canonical name')
for forbidden in ['State Number','Reference State Numbers','Primary States','Secondary Option','Allowed Combinations']: c(forbidden not in product,f'normal Adaptive Product hides {forbidden}')
c('Physical States' in product and 'does not invent U/g/tau-v' in product,'normal product keeps physical state source explicit')
c('class StageEAdaptiveControlStrategyComponent' in strategy and 'GH_Exposure.primary' in strategy,'normal Adaptive Control Strategy primary')
c('scenario is resolved automatically' in strategy.lower() or 'Iso52016Part3AdaptiveScenarioResolver.Resolve' in strategy,'normal strategy internal ScenarioId resolution')
c('p.AddTextParameter("Annex C Scenario"' not in strategy and 'p.AddTextParameter("Scenario"' not in strategy,'normal strategy has no ScenarioId input')
c('Passive State' not in strategy,'normal strategy has no Passive State # input')
c('UNRESOLVED:' in strategy and 'UNSUPPORTED:' in strategy,'normal strategy exposes fail-closed resolution states')
c('StageEAdaptiveProductDefinition product' in auto and 'ResolveExecutableStateSource' in auto,'existing auto-control runtime accepts Stage-E product wrapper')
c('PhysicalStateSource is null' in author and 'does not invent U/g/tau-v' in author,'missing product states fail closed without invented properties')
legacy={
 'AdaptiveProductStatesComponent.cs':('GH_Exposure.secondary','StageFUiNormalization.AdaptivePanel'),
 'AdaptiveControlSignalsComponent.cs':('GH_Exposure.secondary','StageFUiNormalization.AdaptivePanel'),
 'AdaptiveEnvelopeControlComponent.cs':('GH_Exposure.secondary','StageFUiNormalization.AdaptivePanel')}
for fn,(exp,cat) in legacy.items():
 t=text('src/IVANCALC.Eaw.Grasshopper/Components/'+fn);c(exp in t and cat in t,f'legacy/raw {fn} moved to Advanced')
for fn,guid in [
 ('AdaptiveProductStatesComponent.cs','A7200001-9E4C-4B7F-9C49-720000000001'),
 ('AdaptiveControlSignalsComponent.cs','A7200002-9E4C-4B7F-9C49-720000000002'),
 ('AdaptiveEnvelopeAutoControlComponent.cs','A7200003-9E4C-4B7F-9C49-720000000003'),
 ('AdaptiveEnvelopeControlComponent.cs','EE6C94AD-38DB-41D9-8C14-26B9497F840B')]: c(guid in text('src/IVANCALC.Eaw.Grasshopper/Components/'+fn),f'legacy GUID retained {fn}')
c(bool(re.search(r'<Version>0\.7\.22-alpha\.(?:8|9|[1-9][0-9]+)</Version>',proj)),'Stage-E E1 features retained in alpha8-or-later successor')
mono=json.loads(text('specification/phase7_22/stage_e_e1_monolithic_component_snapshot.json'))
c(mono['concreteComponentCount']==112 and len(mono['concreteComponentTypes'])==112,'Stage-E E1 monolithic exact census 112')
for cls in ['StageEAdaptiveProductComponent','StageEAdaptiveControlStrategyComponent']: c(any(x.endswith('.'+cls) for x in mono['concreteComponentTypes']),f'monolithic census includes {cls}')
public=json.loads(text('specification/phase7_22/stage_e_e1_public_component_snapshot.json'))
c(len(public['production'])==3,'Stage-E E1 public snapshot contains three current production adaptive surfaces')
c(public['rules']['scenarioId'].startswith('resolved internally'),'public snapshot freezes internal scenario resolution')
c((root/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageE.Tests/Program.cs').exists(),'compiled Stage-E E1 gate present')
for p in ['src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveProductComponent.cs','src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlStrategyComponent.cs','src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ScenarioResolver.cs']:
 c('<<<<<<<' not in text(p) and '>>>>>>>' not in text(p),f'no merge markers {p}')
passed=sum(x for x,_ in checks);print(f'PHASE 7.22 STAGE E E1 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
