"""Stage 4B.2 release static gates relative to Stage 4B.1 complete source baseline."""
from pathlib import Path
import zipfile,hashlib,re,json,sys
root=Path(__file__).resolve().parents[1]
base=Path('/mnt/data/IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_EN15316_2_STAGE4B1_MONTHLY_YEARLY_HEATING_SOURCE.zip')
ref=Path('/mnt/data/BS_EN_15316_2_2017_v0.8_companion_TR_validation_and_final_cross_clause_audit.zip')
checks=0

def test(truth,name):
 global checks
 checks+=1
 assert truth, f'FAIL #{checks} {name}'

def payload(p):return (root/p).read_bytes()

with zipfile.ZipFile(base) as z,zipfile.ZipFile(ref) as py:
 base_names=set(z.namelist())
 unchanged=['src/IVANCALC.Eaw.Grasshopper/Runtime/'+n for n in (
 'En15316AnnexC4EmitterRuntime.cs','En15316C4StorageCouplingRuntime.cs',
 'En15316C4HourlyCouplingRuntime.cs','En15316Part1Runtime.cs',
 'En15316C4ConservationAuditRuntime.cs','BuildingEnergyCalculationCoordinator.cs',
 'HourlyGenerationProductionRuntime.cs','HourlyHeatingCircuitRuntime.cs',)]
 for p in unchanged:
  test(p in base_names, f'{p}: baseline exists')
  test(z.read(p)==payload(p),f'{p}: byte identical to Stage4B.1')
 for p in ['src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs',
  'src/IVANCALC.Eaw.Grasshopper/Resources/EN15316_2_2017_Annex_B_v08.json',
  'tests/IVANCALC.Eaw.EN15316Part2.Stage4B2.AnnexBClimate.Tests/Program.cs']:
  test(p not in base_names,f'{p}: new')
  test((root/p).is_file(),f'{p}: exists')
 p='src/IVANCALC.Eaw.Grasshopper/Resources/EN15316_2_2017_Annex_B_v08.json'
 expected='standard_package/data/annex_b_defaults.json'
 test(expected in py.namelist(),'reference exact normalized data exists')
 test(py.read(expected)==payload(p),'embedded Annex B JSON byte identical to Python v0.8')
 data=json.loads(payload(p))
 test('tables' in data and len(data['tables'])>0,'normalized provenance table set')
 for t in ['src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2MonthlyHeatingRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj']:
  test(t in base_names,f'{t}: existing source touched')
  test(z.read(t)!=payload(t),f'{t}: intentionally changed')
 components=payload('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').decode()
 test('HeatingEn2AnnexBCategorySelection' in components,'new UI field wired')
 test('HeatingEn2Json' in components,'existing GH JSON serialization retained')
 goo=payload('src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs').decode()
 for x in ['AnnexBCategorySelection','AnnexBResolutionProvenance','StageGEn15316Part2AnnexBResolver.Resolve','MonthlyHeatingComponentsK']:
  test(x in goo,'frozen declaration '+x)
 runtime=payload('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2MonthlyHeatingRuntime.cs').decode()
 for x in ['FromNativeAtMonthly','HasNormativeComparisonPair','ClimateBasis.Site','ClimateBasis.Reference','ResolveUsageProfile','ProfileOverrides','TryFromCalculate','System.IO.InvalidDataException','KeyNotFoundException']:
  test(x in runtime,'native/monthly provenance '+x)
 proj=payload('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').decode()
 test('EmbeddedResource Include="Resources/EN15316_2_2017_Annex_B_v08.json"' in proj,'resource is embedded in GHA')
 resolver=payload('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs').decode()
 for x in ['B.2','B.3','Read(', 'PRODUCT:', 'NATIONAL:', 'GetManifestResourceStream', 'PathValue']:
  test(x in resolver,'Annex B exact/source-resolver '+x)
 test("path.Split('/')" in resolver,'decimal JSON keys remain intact')
 release=json.loads(payload('specification/phase7_23/phase7_23_12_en15316_2_stage4b2_annex_b_native_monthly_monolithic_component_snapshot.json'))
 test(release['concreteComponentCount']==133,'133 GH public components preserved')
 test(release['assemblyTypeCount']==3299,'assembly type count tracked')
 test(release['sourceTypeCount']==2027,'source types tracked')
print(f'EN 15316-2 Stage 4B.2 static preservation: {checks}/{checks} PASS')
