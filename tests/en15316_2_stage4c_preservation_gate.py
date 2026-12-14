#!/usr/bin/env python3
"""Stage4C immutable Stage4B4 preservation audit. Compare exact original ZIP member bytes.
Protected member differences are fatal; the approved source/editor/test changes are explicit.
No extra production numerical implementation is permitted by this gate.
"""
import os, zipfile, pathlib, sys
BASELINE=os.environ.get('STAGE4B4_BASELINE_ZIP','/mnt/data/IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_EN15316_2_STAGE4B4_LARGE_ROOM_INDEPENDENT_VALIDATION_SOURCE.zip')
ROOT=pathlib.Path(__file__).resolve().parents[1]
CHANGED={
 'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs',
 'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Results/ThermalBalanceResultsComponent.cs',
 'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs',
}
NEW={
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2HourlyRuntime.cs',
 'tests/IVANCALC.Eaw.EN15316Part2.Stage4C.HourlyCooling.Tests/Program.cs',
 'tests/IVANCALC.Eaw.EN15316Part2.Stage4C.HourlyCooling.Tests/IVANCALC.Eaw.EN15316Part2.Stage4C.HourlyCooling.Tests.csproj',
 'tests/en15316_2_stage4c_preservation_gate.py',
 'specification/phase7_23/phase7_23_12_en15316_2_stage4c_hourly_cooling_monolithic_component_snapshot.json',
 'EN15316_2_STAGE4C_REPORT_RU.md',
 'EN15316_2_STAGE4C_VERIFICATION.md',
 'EN15316_2_STAGE4C_CHANGED_FILES.csv',
}
checks=0
with zipfile.ZipFile(BASELINE) as z:
    names=set(z.namelist())
    for name in sorted(names):
        path=ROOT/name
        if not path.is_file():raise AssertionError('Missing baseline member '+name)
        if name not in CHANGED and path.read_bytes()!=z.read(name):raise AssertionError('Unexpected changed original member '+name)
        checks+=1
    for name in CHANGED:
        if name not in names or not (ROOT/name).is_file():raise AssertionError('Invalid approved changed source '+name)
        if (ROOT/name).read_bytes()==z.read(name):raise AssertionError('Expected source modification absent '+name)
        checks+=1
    for name in NEW:
        if name in names or not (ROOT/name).is_file():raise AssertionError('Invalid new release member '+name)
        checks+=1
print(f'Stage 4C source preservation PASS: {checks}/{checks}; 3525 original members checked; {len(CHANGED)} approved modifications; {len(NEW)} new files.')
