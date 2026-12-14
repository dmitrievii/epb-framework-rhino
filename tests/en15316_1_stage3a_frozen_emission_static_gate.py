"""Source-level gate for code deliberately excluded from Linux GH stubs.
Does NOT replace native Rhino 8 Grasshopper .gh Save/Open testing."""
from pathlib import Path
import hashlib
import sys
ROOT=Path(__file__).resolve().parents[1]
files={
 'ui':'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
 'ctx':'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs',
 'freeze':'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316C4EmissionContracts.cs',
 'resolve':'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs',
 'h5056':'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingEmissionCatalog.cs',
 'physical':'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316AnnexC4EmitterRuntime.cs',
 'hourly':'src/IVANCALC.Eaw.Grasshopper/Runtime/Generation/HourlyGenerationProductionRuntime.cs',
 'calculate':'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
}
s={k:(ROOT/v).read_text(encoding='utf8') for k,v in files.items()}
count=0
def check(ok,msg):
 global count
 count+=1
 if not ok:raise AssertionError(f'Stage3A gate {count}: {msg}')
keys=['HeatingC4Mode','HeatingC4Hydraulics','HeatingC4PowerScope',
 'HeatingC4NominalPower','HeatingC4MeanDelta','HeatingC4WaterDelta','HeatingC4Exponent',
 'HeatingC4VolumetricHeatCapacity','HeatingC4MaximumFlow','HeatingC4DutyFraction']
check('#if !GRASSHOPPER_STUBS\n    public override bool Write(GH_IWriter writer)' in s['ui'],'real GH serialization remains guarded in Linux')
for k in keys:
 check(f'writer.SetString($"StageGSystemSet{{i}}{k}"' in s['ui'] if k in keys[:3] else f'writer.SetDouble($"StageGSystemSet{{i}}{k}"' in s['ui'],f'writer persistence key {k}')
 check(f'reader.ItemExists($"StageGSystemSet{{i}}{k}")' in s['ui'],f'read key {k}')
check('HeatingC4Mode=reader.ItemExists($"StageGSystemSet{i}HeatingC4Mode")?reader.GetString($"StageGSystemSet{i}HeatingC4Mode"):"OFF"' in s['ui'],'old GH loads with OFF')
for k in ('HeatingC4Hydraulics','HeatingC4PowerScope'):
 check(f'{k}=reader.ItemExists($"StageGSystemSet{{i}}{k}")?reader.GetString($"StageGSystemSet{{i}}{k}"):"UNDECLARED"' in s['ui'],f'old GH loads {k} unresolved')
for k in keys[3:]:
 check(f'{k}=reader.ItemExists($"StageGSystemSet{{i}}{k}")?reader.GetDouble($"StageGSystemSet{{i}}{k}"):null' in s['ui'],f'old GH loads {k} nullable')
check('HeatingC4Readiness' in s['ui'],'readiness visible')
check('En15316C4NominalPowerKw' in s['ctx'] and 'En15316C4RatedPowerScope' in s['ctx'],'typed customization complete')
check('FrozenEn15316C4Emission' in (ROOT/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs').read_text(),'frozen contract lives on emission payload')
check('authored.Freeze(' in s['resolve'],'one frozen stage G source')
check('EAW-EN15316-1-3A-INCOMPLETE' in s['resolve'],'incomplete diagnostics')
check('data.Generator.GeneratorKind == H5056GeneratorKind.DirectElectric' in s['resolve'],'non-hydronic gating')
for key in ('hourly','calculate','physical','h5056'):
 check('FrozenEn15316C4Emission' not in s[key],f'{key} does not consume/modify frozen C4 before Stage 3B')
check(s['freeze'].count('record EawFrozenEn15316C4Emission')==1,'single typed executable contract')
print(f'Stage3A static gate PASS: {count}/{count}; GH native Write/Read source verified (not runtime executed)')
