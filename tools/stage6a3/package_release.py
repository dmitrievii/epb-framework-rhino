#!/usr/bin/env python3
"""Deterministic source overlay release: preserve every untouched Stage6A2 ZIP entry."""
from __future__ import annotations
from pathlib import Path
import zipfile,csv,hashlib,io,json
BASE=Path('/mnt/data/IVANCALC_Eaw_EPB_EN15316_4_1_STAGE6A2_PHYSICAL_BOILER_CLOSURE_FULL_SOURCE.zip')
WORK=Path('/mnt/data/epb_stage6a3_work')
OUT=Path('/mnt/data/IVANCALC_Eaw_EPB_EN15316_4_1_STAGE6A3_ONOFF_MONTHLY_NATIVE_RECONCILIATION_FULL_SOURCE.zip')
modified=[
'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part4BoilerContracts.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part4BoilerContractRuntime.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part4BoilerPhysicalRuntime.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs',
]
added=[
'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part4BoilerMonthlyRuntime.cs',
 'tests/IVANCALC.Eaw.EN15316Part4.Stage6A3.Cycling.Tests/IVANCALC.Eaw.EN15316Part4.Stage6A3.Cycling.Tests.csproj',
 'tests/IVANCALC.Eaw.EN15316Part4.Stage6A3.Cycling.Tests/Program.cs',
 'EN15316_4_STAGE6A3_ONOFF_MONTHLY_H505X_INTEGRATION_REPORT_RU.md',
 'EN15316_4_STAGE6A3_VERIFICATION.md',
 'tools/stage6a3/RUN_STAGE6A3_OFFLINE_TESTS.sh',
 'tools/stage6a3/package_release.py',
 'EN15316_4_STAGE6A3_CHANGE_MANIFEST.csv',
 'EN15316_4_STAGE6A3_RELEASE_MANIFEST.json',
]
sha=lambda b:hashlib.sha256(b).hexdigest()
with zipfile.ZipFile(BASE) as z:
    names=set(z.namelist())
    assert all(p in names for p in modified)
    assert not any(p in names for p in added)
    changes={p:(WORK/p).read_bytes() for p in modified+added[:7]}
    manifest_rows=[]
    for p in modified:
        old=z.read(p); new=changes[p]
        assert new!=old,p
        manifest_rows.append([p,'MODIFIED',sha(old),sha(new)])
    for p in added[:7]:manifest_rows.append([p,'ADDED','',sha(changes[p])])
    csvbuf=io.StringIO();wr=csv.writer(csvbuf);wr.writerow(['path','action','baseline_sha256','release_sha256']);wr.writerows(manifest_rows)
    changes[added[-2]]=csvbuf.getvalue().encode()
    release_manifest={
        'stage':'Stage6A3',
        'base_zip':BASE.name,'base_sha256':sha(BASE.read_bytes()),
        'base_entries':len(z.namelist()), 'modified':len(modified), 'added':len(added),
        'immutable_base_entries':len(names)-len(modified),
        'source_status':'Physical ON/OFF+monthly complete when explicit source state; H505x posting HOLD',
        'test_status':{'stage6A3':50,'stage6A2':35,'stage6A1':50,'stage4C2_5F':333,'python_reference':468},
        'normative_final_energy_posting':'NOT_REPLACED',
        'native_Rhino8_GH_roundtrip':'NOT_TESTED',
        'changed_files':[{'path':p,'sha256':sha(changes[p])} for p in modified+added[:7]]}
    changes[added[-1]]=json.dumps(release_manifest,ensure_ascii=False,indent=2).encode()
    unchanged=0
    with zipfile.ZipFile(OUT,'w') as dst:
        for item in z.infolist():
            name=item.filename
            if name in changes:
                dst.writestr(item,changes.pop(name))
            else:
                dst.writestr(item,z.read(item))
                unchanged+=1
        for name in added:
            assert name in changes
            dst.writestr(name,changes.pop(name),compress_type=zipfile.ZIP_DEFLATED,compresslevel=8)
    assert not changes
with zipfile.ZipFile(OUT) as z:
    assert z.testzip() is None
    assert len(z.namelist())==len(names)+len(added)
    assert len(set(z.namelist()))==len(z.namelist())
    with zipfile.ZipFile(BASE) as old:
        for name in names-set(modified):
            assert sha(z.read(name))==sha(old.read(name)),name
assert unchanged==len(names)-len(modified)
(OUT.parent/'STAGE6A3_RELEASE_SHA256.txt').write_text(f'{sha(OUT.read_bytes())}  {OUT.name}\n')
print(json.dumps({'output':str(OUT),'bytes':OUT.stat().st_size,'sha256':sha(OUT.read_bytes()),
                  'entries':len(names)+len(added),'modified':len(modified),'added':len(added),
                  'unchanged_sha_verified':unchanged,'crc':'PASS'},indent=2))
