#!/usr/bin/env python3
"""Build Stage 6A.1 full-source ZIP from a known Stage5F1B baseline and modified worktree.

Never archive accidental bin/obj/build outputs; preserve each unchanged source member byte-for-byte.
Usage: python tools/package_stage6a1.py <baseline-full.zip> <worktree> <output.zip>
"""
import csv,hashlib,json,sys,zipfile
from pathlib import Path

def sha(payload):return hashlib.sha256(payload).hexdigest()
def run(baseline,root,output):
    base=Path(baseline);root=Path(root);out=Path(output)
    additions=[
        'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part4BoilerContracts.cs',
        'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part4BoilerContractRuntime.cs',
        'tests/IVANCALC.Eaw.EN15316Part4.Stage6A1.FrozenBoiler.Tests/IVANCALC.Eaw.EN15316Part4.Stage6A1.FrozenBoiler.Tests.csproj',
        'tests/IVANCALC.Eaw.EN15316Part4.Stage6A1.FrozenBoiler.Tests/Program.cs',
        'specification/phase6a1/stage6a1_frozen_generation_contract.json',
        'references/EN15316-4-1/BS_EN_15316-4-1_2017_v1.0_final_audit_validated.zip',
        'reports/phase6a1/STAGE6A1_EQUATION_CROSSWALK.csv',
        'reports/phase6a1/STAGE6A1_TABLE_CROSSWALK.csv',
        'reports/phase6a1/STAGE6A1_SOURCE_CONFLICTS.csv',
        'EN15316_4_STAGE6A1_NORMATIVE_AUDIT_AND_FROZEN_CONTRACT_REPORT_RU.md',
        'EN15316_4_STAGE6A1_VERIFICATION.md',
        'tools/package_stage6a1.py',
        'EN15316_4_STAGE6A1_CHANGED_SOURCE_MANIFEST.csv',
        'EN15316_4_STAGE6A1_RELEASE_MANIFEST.json'
    ]
    with zipfile.ZipFile(base) as z:
        orig={a.filename:a for a in z.infolist()}
        assert len(orig)==len(z.infolist()),'duplicate archive entries'
        modifications={};changes=[]
        for path,info in orig.items():
            f=root/path
            if f.is_file():
                new=f.read_bytes();old=z.read(info)
                if new!=old:
                    modifications[path]=new
                    changes.append((path,'MODIFIED',sha(old),sha(new)))
        for path in additions:
            assert path not in orig,path
            if path not in ('EN15316_4_STAGE6A1_CHANGED_SOURCE_MANIFEST.csv','EN15316_4_STAGE6A1_RELEASE_MANIFEST.json'):
                assert (root/path).is_file(),path
        manifest_path=root/'EN15316_4_STAGE6A1_CHANGED_SOURCE_MANIFEST.csv'
        with open(manifest_path,'w',newline='',encoding='utf-8') as f:
            w=csv.writer(f);w.writerow(['Path','Change','BaselineSHA256','NewSHA256'])
            for x in sorted(changes):w.writerow(x)
            for path in sorted(additions):
                if path not in ('EN15316_4_STAGE6A1_CHANGED_SOURCE_MANIFEST.csv','EN15316_4_STAGE6A1_RELEASE_MANIFEST.json'):
                    w.writerow([path,'ADDED','',sha((root/path).read_bytes())])
        manifest={
            'stage':'EN 15316-4-1 Stage 6A.1',
            'baseline_file':base.name,'baseline_sha256':sha(base.read_bytes()),
            'baseline_entries':len(orig),'unchanged_entries':len(orig)-len(modifications),
            'modified_entries':len(modifications),'added_entries':len(additions),
            'new_archive_entries':len(orig)+len(additions),
            'modified_source_paths':sorted(modifications),
            'new_paths':sorted(additions),
            'verification':{'python_reference_tests':'468/468 PASS','stage6a1_contract_tests':'50/50 PASS',
             'stage4c2_regression':'333/333 PASS','native_rhino8':'NOT_EXECUTED','fresh_zip_rebuild':'RESTORE_PASS_BUILD_TIMEOUT',
             'en15316_4_1_numerical_implementation':'NOT_ACTIVE','h5050_gate':'KNOWN_FAIL_UNCHANGED'},
            'release_scope':'frozen authoring and cross-ledger read-only audit; no EN4 numerical solver'
        }
        (root/'EN15316_4_STAGE6A1_RELEASE_MANIFEST.json').write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
        out.parent.mkdir(parents=True,exist_ok=True)
        with zipfile.ZipFile(out,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6,allowZip64=True) as w:
            for info in z.infolist():
                w.writestr(info,modifications.get(info.filename,z.read(info)))
            for path in additions:
                w.write(root/path,arcname=path)
    # full CRC and SHA for every unchanged member
    with zipfile.ZipFile(base) as original,zipfile.ZipFile(out) as updated:
        assert updated.testzip() is None
        assert len(updated.infolist())==manifest['new_archive_entries']
        unchanged=0
        for path in orig:
            if path not in modifications:
                assert sha(updated.read(path))==sha(original.read(path)),path
                unchanged+=1
        assert unchanged==manifest['unchanged_entries']
    print(json.dumps({'archive':str(out),'bytes':out.stat().st_size,'sha256':sha(out.read_bytes()),
        'entries':manifest['new_archive_entries'],'changed':len(modifications),
        'added':len(additions),'unchanged_verified':unchanged,'zip_crc':'PASS'},indent=2))
if __name__=='__main__':
    if len(sys.argv)!=4:raise SystemExit(__doc__)
    run(*sys.argv[1:])
