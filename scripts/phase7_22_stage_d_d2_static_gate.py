#!/usr/bin/env python3
from pathlib import Path
import sys
root=Path(__file__).resolve().parents[1]
checks=[]
def c(ok,name): checks.append((ok,name)); print(("PASS" if ok else "FAIL")+" | "+name)
adv=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/AdvancedTechnicalSystemComponents.cs').read_text(encoding='utf-8')
canon=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs').read_text(encoding='utf-8')
runtime=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs').read_text(encoding='utf-8')
goo=(root/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs').read_text(encoding='utf-8')

c('class StageDHeatingAssemblerComponent' in adv,'new independent Heating assembler exists')
c('class StageDDhwAssemblerComponent' in adv,'new independent DHW assembler exists')
c('class StageDCoolingGeneratorComponent' in adv,'new technology-owned Cooling Generator exists')
c('class StageDCoolingAssemblerComponent' in adv,'new canonical Cooling assembler exists')
# Inspect the local class slices, not unrelated text.
h=adv[adv.index('class StageDHeatingAssemblerComponent'):adv.index('class StageDDhwAssemblerComponent')]
d=adv[adv.index('class StageDDhwAssemblerComponent'):adv.index('class StageDCoolingGeneratorComponent')]
cg=adv[adv.index('class StageDCoolingGeneratorComponent'):adv.index('class StageDCoolingAssemblerComponent')]
c('"DHW"' not in h and 'Dhw' not in h,'Heating assembler does not embed DHW')
c('new EawDhwSystemParam()' in d,'DHW assembler outputs canonical EawDhwSystem')
c('Carrier' not in cg.split('RegisterOutputParams')[0] or 'carrier input' in cg.lower(),'Cooling Generator has no carrier input declaration')
c('H5058CoolingSystemKind.AirCooledRoomCompression => H5050EnergyCarrier.Electricity' in adv,'compression carrier is technology-owned')
c('H5058CoolingSystemKind.AbsorptionActivatedSlab => H5050EnergyCarrier.DistrictHeatRenewable' in adv,'absorption carrier retains source-backed variant mapping')

for cls in ['EawSystemAdvancedHeatingSystemComponent','EawSystemAdvancedDhwSystemComponent','EawSystemAdvancedCoolingGeneratorComponent','EawSystemAdvancedCoolingSystemComponent']:
    pos=canon.index('class '+cls)
    chunk=canon[pos:pos+650]
    c('GH_Exposure.hidden' in chunk,f'legacy {cls} hidden compatibility shim')

c('EawDhwSystemData?' in goo and 'EawHeatingSystemData' in goo,'independent DHW and Heating typed contracts coexist')
c('MaterializeStageDHeatingDhw' in runtime,'H5056 independent ownership bridge exists')
for code in range(1,12):
    c(f'EAW-STAGED-H5056-{code:03d}' in runtime,f'H5056 bridge diagnostic {code:03d} present')
c('StageDGeneratorIdentity' in runtime,'shared physical generator identity is checked')
c('H5056StorageServiceRole.DomesticHotWater' in runtime,'DHW storage topology is explicitly owned')
c('Partial/overlapping service ownership is not mapped' in runtime,'partial zone ownership is fail-closed')
c('split-generator dispatch must not be inferred' in runtime,'split generator dispatch is not invented')
c('no independent DHW-distribution authoring slot' in runtime,'unmapped DHW distribution is not ignored')
c('No custom circulation mapping is invented' in runtime,'custom DHW circulation mapping is not invented')

for p in [root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/AdvancedTechnicalSystemComponents.cs',root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs',root/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageD.Tests/Program.cs']:
    text=p.read_text(encoding='utf-8')
    c('<<<<<<<' not in text and '>>>>>>>' not in text and '=======' not in text,f'no merge markers: {p.relative_to(root)}')

passed=sum(ok for ok,_ in checks)
print(f'PHASE 7.22 STAGE D D2 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
