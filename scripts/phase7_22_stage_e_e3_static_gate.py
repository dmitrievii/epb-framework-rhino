#!/usr/bin/env python3
from pathlib import Path
import sys
root=Path(__file__).resolve().parents[1]
checks=[]
def C(x,n): checks.append((bool(x),n))
def text(p): return (root/p).read_text(encoding='utf-8')
comp=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActiveFacadeComponent.cs'))
state=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActivelyVentilatedFacadeStateComponent.cs'))
control=text(Path('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActivelyVentilatedFacadeControlComponent.cs'))
avf=text(Path('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AvfIntegration.cs'))
csproj=text(Path('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))

C('class StageEActiveFacadeComponent' in comp,'normal Active Facade component exists')
C('"Active Facade","Active Facade"' in comp,'canonical Active Facade name')
C('StageFUiNormalization.AdaptivePanel' in comp,'AVF grouped in consolidated 04 Adaptive')
C('GH_Exposure.quarternary' in comp,'Active Facade grouped in Adaptive / Active Facade band')
C('cb4650e1-77a6-56f9-a675-a8224807eb26' in comp,'Active Facade GUID frozen')
input_block=comp.split('RegisterInputParams',1)[1].split('RegisterOutputParams',1)[0]
for required in ['Detailed State','AVF Mode','Ventilation Type','M2-8 Physical System','Natural Opening Skin','Natural Opening Location','Natural Opening Area','Mechanical Air Flow','Fan Specific Power']:
    C(required in input_block,'physical input '+required)
for forbidden in ['Resolved qV','Node Heat Flux','Zone Convective Heat Flux','Cavity Temperature','Cavity Velocity','Pressure Difference','Buoyancy Resolved','Wind Pressure Resolved','Mechanical Flow Resolved']:
    C(forbidden not in input_block,'normal input omits calculated '+forbidden)
C('Iso52016Part3AvfNativeCapability.Evaluate' in comp,'normal authoring capability-gated')
C('Iso52016Part3Iso52022AvfPhysicsProvider' in comp,'supported normal route uses native ISO52022 M2-8 provider')
C('Iso52016Part3BufferAvfPhysicsProvider' in comp,'BUF uses runtime zero-flow provider')
C('AVF_NAT requires physical natural-opening geometry' in comp,'NAT geometry fail closed')
C('AVF_MECH II/EE requires Mechanical Air Flow > 0' in comp,'mechanical flow declaration fail closed')
C('select HYB explicitly (currently unsupported)' in comp,'mixed NAT+MECH not silently reclassified')
C('calculated qV/pressure/cavity/heat terms=RUNTIME_ONLY' in comp,'report states calculated values are runtime-only')
C('Iso52016Part3AvfNativeCapabilityStatus' in avf,'native AVF capability contract exists')
for code in ['AVF_NATIVE_BUF','AVF_NATIVE_HYB_UNSUPPORTED','AVF_NATIVE_THROUGHFLOW_UNSUPPORTED','AVF_NATIVE_M2_8_SYSTEM_REQUIRED','AVF_NATIVE_M2_8_SYSTEM_INVALID','AVF_NATIVE_SINGLE_GAP_REQUIRED','AVF_NATIVE_NAT_STACK_ONLY','AVF_NATIVE_MECH']:
    C(code in avf,'capability code '+code)
C('Wind pressure is not resolved by this bridge' in avf,'natural native route does not claim wind pressure')
C('class Iso52016Part3BufferAvfPhysicsProvider' in avf,'buffer runtime provider exists')
C('new double[context.DetailedPropertySnapshot.Table8.NumberOfNodes]' in avf,'BUF returns matrix-compatible zero node terms')
C('Native ISO 52022-3 bridge does not invent HYB' in avf,'legacy native provider still fail-closes HYB')
C('cannot model IE/EI through-flow' in avf,'legacy native provider still fail-closes through-flow')
C('GH_Exposure.septenary' in state and 'StageFUiNormalization.AdaptivePanel' in state,'resolved AVF state binding grouped in Adaptive / Validation')
C('Resolved qV' in state and 'Pressure Difference' in state and 'Node Heat Flux' in state,'validation route preserves resolved physics inputs')
C('GH_Exposure.septenary' in control and 'StageFUiNormalization.AdaptivePanel' in control,'explicit AVF control grouped in Adaptive / Validation')
C('Hourly DAY/HC/RAD series' in control,'explicit raw AVF signals remain validation-only route')
C('<Version>0.7.22-alpha.10</Version>' in csproj or '<Version>0.7.22-alpha.11</Version>' in csproj or '<Version>0.7.22-alpha.12</Version>' in csproj or '<Version>0.7.22-alpha.13</Version>' in csproj or '<Version>0.7.22-alpha.14</Version>' in csproj or '<Version>0.7.22-alpha.15</Version>' in csproj or '<Version>0.7.22-alpha.16</Version>' in csproj,'E3 retained in Alpha10-or-later Stage-E successor')
C('stage-e-e3-avf-physical-authoring' in csproj or 'stage-e-final-adaptive-control-closure' in csproj or 'stage-f-f1-ui-normalization' in csproj or 'stage-f-f2-reports-provenance-diagnostics' in csproj or 'stage-f-climate-unification' in csproj or 'stage-f-palette-consolidation' in csproj or 'stage-g-zone-authoring-assignments' in csproj,'E3 retained in Stage-E final informational version')

failed=[n for ok,n in checks if not ok]
for ok,n in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
print(f'STAGE E E3 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED: '+', '.join(failed));sys.exit(1)
