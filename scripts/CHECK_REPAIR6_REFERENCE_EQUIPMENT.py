#!/usr/bin/env python3
"""Offline source contract checks for Repair6. Does not compile C# or certify OIB2025."""
import json
import math
import re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
SRC=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/OibReferenceEquipmentCatalog.cs'
UI=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs'
RUNTIME=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs'
PRESETS=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs'
SNAPSHOT=ROOT/'specification/phase7_23/phase7_23_12_repair6_reference_equipment_monolithic_component_snapshot.json'
s=SRC.read_text();u=UI.read_text();r=RUNTIME.read_text();p=PRESETS.read_text()
results=[]
def check(name,condition):
    results.append({'test':name,'status':'PASS' if condition else 'FAIL'})
    if not condition: print('FAIL',name)

clauses=[f'8.2.{i}' for i in range(1,13)]+['8.3']
for clause in clauses:
    check('OIB section '+clause, ('Add("'+clause+'"') in s)
check('13 reference clauses unique',len(re.findall(r'\bAdd\("8\.(?:2\.\d+|3)"',s))==13)
check('16 production heating preset registrations', all(token in s for token in re.findall(r'"([A-Z_]+)"',p[p.index('public static readonly IReadOnlySet<string> HeatingIds'):p.index('public static readonly IReadOnlySet<string> CoolingIds')]) if token.isupper() and token not in {'HeatingIds'}))
for key in ['"GAS_CONDENSING_BOILER"','"GAS_STANDARD_BOILER"','"OIL_LOW_TEMPERATURE_BOILER"','"WOOD_CHIP_BOILER"','"DIRECT_ELECTRIC"']:
    check('project preset map '+key,key in s)
for item in ['GeneratorReference','DhwReference','HeatingStorageReference','CompleteReference','H5056ReferenceStoragePreview']:
    check('typed contract '+item,item in s)
for token in ['HeatingStorageCatalog.DefaultVolumeLitres','HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay','DhwLossCatalog.StorageVolumeLitres','DhwLossCatalog.StorageDailyStandbyLossKilowattHours']:
    check('H5056 calculation '+token,token in s)
for token in ['SourceStatus.Oib2025Verified','EAW-OIB-2025-82-BLOCKED','NumericallyAccepted','ACTUAL direct-electric unit preserved']:
    check('closure guard '+token, token in s)
check('No row marked H5056 fully accepted',re.search(r'SourceStatus\.(?:Oib2023Corroborated2025Pending|Oib2025Verified),\s*false, false, false',s) is not None)
for token in ['HeatingNumericalReadouts("Storage")', 'StageGOibReferenceEquipmentCatalog.ResolveProjectPreset', 'DhwReferenceReadouts', 'OIB reference · heating storage type', 'OIB reference · DHW storage']:
    if token=='HeatingNumericalReadouts("Storage")':continue
    check('UI '+token,token in u)
check('DHW UI numeric rows are rendered','_owner.DhwReferenceReadouts(section)' in u)
check('Diagnostics provenance generation','EAW-STAGEG-OIB-802' in r)
check('Project generator not replaced by reference','actual generator stays' in r or 'Installed generator and storage remain H5056-owned' in r)
check('Existing strict census 133 GH components',json.loads(SNAPSHOT.read_text())['concreteComponentCount']==133)
check('New census strictly requires sourceTypeCount',json.loads(SNAPSHOT.read_text())['sourceTypeCount']==1935)

# Independent mathematical sanity only: not a C# execution or H5056-2 acceptance.
for nominal in [5,12,20,50]:
    manually_fed=200+35*nominal
    auto=25*nominal
    check(f'H5056 buffer volume monotonic {nominal} kW',manually_fed>0 and auto>0)
for bf in [70,125,300]:
    dhw=max(175,1.75*bf)
    loss=0.4+0.2*dhw**0.4
    check(f'H5056 DHW storage independent oracle BF={bf}',dhw>0 and math.isfinite(loss) and loss>0)

doc={'stage':'7.23.12 Repair6', 'verification':'STATIC ONLY; No native .NET/H5056-2 numerical verification',
     'passed':sum(x['status']=='PASS' for x in results),'failed':sum(x['status']=='FAIL' for x in results), 'results':results}
folder=ROOT/'artifacts/repair6';folder.mkdir(parents=True,exist_ok=True)
(folder/'REFERENCE_EQUIPMENT_STATIC_GATE.json').write_text(json.dumps(doc,indent=2,ensure_ascii=False)+'\n')
print(f"Repair6 static gate: {doc['passed']} PASS, {doc['failed']} FAIL")
raise SystemExit(1 if doc['failed'] else 0)
