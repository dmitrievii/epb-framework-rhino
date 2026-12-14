#!/usr/bin/env python3
"""Windows-native conditional sources and physical-kernel freeze gate (source audit, NOT native Rhino validation)."""
import hashlib
import os
import pathlib
import zipfile
r=pathlib.Path(__file__).resolve().parents[1]
baseline=pathlib.Path(os.environ.get('STAGE3C_BASELINE_ZIP', '/mnt/data/IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_EN15316_1_STAGE3C_INTEGRATED_CONSERVATION_SOURCE.zip'))
if not baseline.is_file(): raise SystemExit('Set STAGE3C_BASELINE_ZIP to the original Stage 3C Source ZIP to check protected numerical cores.')
ui=(r/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
rt=(r/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
contract=(r/'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs').read_text()
calc=(r/'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs').read_text()
counts=0
def check(ok,n):
 global counts
 counts+=1
 if not ok:raise AssertionError('EN15316-2 Stage 4A STATIC FAIL '+str(counts)+': '+n)
with zipfile.ZipFile(baseline) as z:
 for src in [
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316AnnexC4EmitterRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316C4ConservationAuditRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Generation/HourlyGenerationProductionRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Hydronics/HourlyHeatingCircuitRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/HourlyStorageResolver.cs',
 ]:
  original=z.read(src)
  current=(r/src).read_bytes()
  check(current==original,'physical/normative Calculate owner changed: '+src)
for suffix in ['HeatingEn2Json','CoolingEn2Json']:
 check(f'writer.SetString($"StageGSystemSet{{i}}{suffix}"' in ui,'GH writer '+suffix)
 check(f'ReadEn2(reader,$"StageGSystemSet{{i}}{suffix}")' in ui,'GH reader '+suffix)
 check(f'ItemExists(key)' in ui,'legacy optional read')
check('invalid saved EN 15316-2 authoring' in ui,'corrupt GH data fail closed')
for item in ['Mode','Method','Applicability','DataBasis','AuthorityReference','Jurisdiction',
             'EmitterCategory','ControllerCategory','AutomationCategory','HydraulicCategory',
             'RoomHeightByZone','AuxiliaryOwnership','AuxiliaryDeviceId',
             'DeclaredTemperatureVariationK','VariationSourceReference','Readiness']:
 for svc in ['Heating','Cooling']:
  check(('"'+svc+'En2'+item+'"') in ui or ('en2Key+"'+item+'"') in ui,'UI row '+svc+' '+item)
check('if(c.En15316Part2Authoring is { Mode:"PREPARE" } en2Heating)' in rt,'heating StageG freeze')
check('if(c.En15316Part2Authoring is { Mode:"PREPARE" } en2Cooling)' in rt,'cooling StageG freeze')
check('FrozenEn15316Part2Emission=snapshot' in rt,'heating frozen property')
check('FrozenEn15316Part2Emission = en2CoolingSnapshot' in rt,'cooling frozen property')
check('En15316Part2Authoring' not in calc,'no Calculate EN2 dynamic dispatch')
for token in ['STATIC_FROZEN_ONLY','UNRESOLVED_NO_EXECUTABLE_COOLING_FORMULA',
 'EN15316_1_STAGE3C_UNCHANGED','EN15316_2_STAGE4B_NOT_EXECUTABLE','INFORMATIVE',
 'RoomHeightByZone','AuthorityReference','ParseHeights','DataBasis']:
 check(token in contract,'contract fail-closed '+token)
check('AssemblyVersion>0.6.0.0<' in (r/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(),'stable assembly binary version')
print(f'EN15316-2 Stage4A STATIC SOURCE PASS: {counts}/{counts}')
