#!/usr/bin/env python3
"""Stage4B.3 source-preservation and release-interface gate, no Rhino runtime."""
from pathlib import Path
import hashlib,zipfile,json,re
root=Path(__file__).resolve().parents[1]
base=Path('/mnt/data/IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_EN15316_2_STAGE4B2_ANNEX_B_NATIVE_MONTHLY_SOURCE.zip')
assert base.exists(),'baseline source ZIP required'
count=0
def check(v,msg):
 global count
 count+=1
 if not v:raise AssertionError(f'GATE #{count}: {msg}')
 return True
with zipfile.ZipFile(base) as z:
    check(z.testzip() is None,'Stage4B2 reference ZIP integrity')
    names=set(z.namelist())
    tracked=[]
    for relative in sorted(names):
        file=root/relative
        if not file.is_file():continue
        if file.read_bytes()!=z.read(relative):tracked.append(relative)
    approved={
        'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2MonthlyHeatingRuntime.cs',
        'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
        'src/IVANCALC.Eaw.Grasshopper/Components/Results/ThermalBalanceResultsComponent.cs',
        'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs',
    }
    check(set(tracked)==approved,'changes limited to Stage4B3 integration files; observed:'+str(tracked))
    for protected in [
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316AnnexC4EmitterRuntime.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part1Runtime.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Generation/HourlyGenerationProductionRuntime.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Hydronics/HourlyHeatingCircuitRuntime.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
        'src/IVANCALC.Eaw.Grasshopper/Resources/EN15316_2_2017_Annex_B_v08.json',
    ]:
        check((root/protected).read_bytes()==z.read(protected),f'protected kernel immutable: {protected}')
    python='reference/BS_EN_15316_2_2017_v0.8_companion_TR_validation_and_final_cross_clause_audit.zip'
    with zipfile.ZipFile(Path('/mnt/data/BS_EN_15316_2_2017_v0.8_companion_TR_validation_and_final_cross_clause_audit.zip')) as ref:
        check(z.read('src/IVANCALC.Eaw.Grasshopper/Resources/EN15316_2_2017_Annex_B_v08.json')==ref.read('standard_package/data/annex_b_defaults.json'), 'embedded exact reference tables')
ui=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
ct=(root/'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs').read_text()
reader=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Results/ThermalBalanceResultsComponent.cs').read_text()
aux=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AuxiliaryRuntime.cs').read_text()
for token in ['"AuxiliaryConfiguration"=>draft with','En2("AuxiliaryConfiguration"','HeatingEn2AuxiliaryConfiguration','CoolingEn2AuxiliaryConfiguration']:
    check(token in ui,'Zone Manager freeze/source/UI wiring '+token)
for token in ['public string AuxiliaryConfiguration','Auxiliary=aux','public IVANCALC.Eaw.Grasshopper.Runtime.StageGEn15316Part2AuxiliaryRuntime.FrozenAuxiliary? Auxiliary']:
    check(token in ct,'frozen unique auxiliary source contract '+token)
for token in ['EQ(13)-(14)','equipment_boundary','design_load_scope','TABLE_B.12_REFERENCE_POWER_ONLY_NOT_ENERGY','B13','B14']:
    check(token in aux,'auxiliary source/double count boundary: '+token)
for token in ['EN 15316-2 Monthly Heating','EN 15316-2 Auxiliary Electricity','EN 15316-2 Coverage','da.SetDataList(6,heatingRows)','da.SetDataList(7,auxiliaryRows)','da.SetData(8,']:
    check(token in reader,'read-only append-only GH output '+token)
check(reader.index('p.AddTextParameter("Report"')<reader.index('p.AddTextParameter("EN 15316-2 Monthly Heating"'), 'old outputs precede append-only new outputs')
check('new("E9831715-35BD-593B-8D96-46794653988E")' in reader,'GH component stable GUID')
snapshot=json.loads((root/'specification/phase7_23/phase7_23_12_en15316_2_stage4b3_remaining_categories_auxiliary_results_monolithic_component_snapshot.json').read_text())
check(snapshot['sourceTypeCount']==2031 and snapshot['assemblyTypeCount']==3308,'new release source/type census')
check(snapshot['concreteComponentCount']==133,'stable GH component count')
print(f'EN15316-2 Stage4B3 source preservation PASS: {count}/{count}')
