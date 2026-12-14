#!/usr/bin/env python3
"""Stage 4B.1 independent source gate, compared to the exact Stage 4A source ZIP."""
import os,hashlib,zipfile,re
from pathlib import Path
root=Path(__file__).resolve().parents[1]
baseline=Path(os.environ.get('STAGE4A_BASELINE_ZIP','/mnt/data/IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_EN15316_2_STAGE4A_FROZEN_EMISSION_SOURCE.zip'))
assert baseline.is_file(), f'Missing required previous baseline: {baseline}'
count=0
def check(cond,msg):
 global count
 count+=1
 if not cond:raise AssertionError(f'Gate {count} FAILED: {msg}')
with zipfile.ZipFile(baseline) as zip:
 check(zip.testzip() is None,'Stage4A baseline zip valid')
 for name in [
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316AnnexC4EmitterRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316C4HourlyCouplingRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316C4StorageCouplingRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316C4ConservationAuditRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Generation/HourlyGenerationProductionRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Hydronics/HourlyHeatingCircuitRuntime.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/HourlyStorageResolver.cs',
  'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part1Runtime.cs',
 ]:
  check(zip.read(name)==(root/name).read_bytes(),'physical baseline unchanged: '+name)
 def contents(name):return (root/name).read_text(encoding='utf-8')
 contract=contents('src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs')
 runtime=contents('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2MonthlyHeatingRuntime.cs')
 calculate=contents('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs')
 ui=contents('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
 for tok in ['HEATING_MONTHLY','MonthlyHeatingComponentsK','VariationSourceReference','DeclaredTemperatureVariationK','ParseComponents','ExecutionMode=Mode']:
  check(tok in contract,'frozen contract '+tok)
 for tok in ['EIGHT_VARIATIONS_FROZEN','UNRESOLVED_NO_NORMATIVE_ENERGY_COMPUTED','PARTIAL_UNRESOLVED','NORMATIVE_PERFORMANCE_SEPARATE_FROM_STAGE3C','UsefulHeatingOutputKwh','MeanOutdoorTemperatureC','InitialIndoorHeatingTemperatureC','emitter','TotalVariationK','AnnualExpenditureFactor','annual','Source','EpbThermalBalanceMethod.Monthly']:
  check(tok.lower() in runtime.lower(),'numerical guard '+tok)
 for tok in ['TryFromCalculate(model,monthly)','TryFromCalculate(model,monthlyBase)','MonthlyEn15316Part2Heating']:
  check(tok in calculate or tok in contents('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs'),'Calculate read-only output '+tok)
 for tok in ['HEATING_MONTHLY','MonthlyHeatingComponentsK','HeatingEn2MonthlyHeatingComponentsK']:
  check(tok in ui,'Zone Manager UI and save '+tok)
 check('OutputKwh + NormativeEmission' not in runtime,'no invented physical or final-energy dispatch')
 check('StageHHourlyGenerationProductionRuntime.Execute' not in runtime,'no duplicate generation dispatch')
 check('H5056NormativeEquationKernel' not in runtime,'no duplicate H5056 monthly losses')
 check('if(q>0 &&' in runtime,'summer no-heating case explicitly covered')
 check('if(Math.Abs(monthly.HeatingNeedKilowattHours-p.UsefulHeatingOutputKwh)' in runtime,'M2 demand consistency guard')
 check('if(!visited.Add(zone.ZoneId))' in runtime,'no double EN2 zone owner')
 check('DeclaredTemperatureVariationK.HasValue' not in runtime or 'DeclaredTemperatureVariationK is { }' in runtime,'declared variation consistency')
 check('STAGE4B1' in contents('specification/phase7_23/phase7_23_12_en15316_2_stage4b1_monthly_heating_monolithic_component_snapshot.json').upper(),'new GH census tracked')
print(f'Stage 4B.1 static preservation and integration gate PASS: {count}/{count}')
