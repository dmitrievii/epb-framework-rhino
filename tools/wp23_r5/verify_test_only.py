#!/usr/bin/env python3
"""Fail-closed R4E -> R5 source immutability gate.
Usage: python verify_test_only.py <R4E-full-source.zip> <R5-source-dir> [proof.json]
Only five existing test .csproj edits and additive tools/docs/tests allowed;
all physical source, existing tests, GH component ports, stable DTOs remain byte-identical.
"""
from pathlib import Path
import hashlib, json, sys, zipfile, xml.etree.ElementTree as ET

FIXED_TESTS = [
    "IVANCALC.Eaw.Repair9_3.FiniteExchanger.Tests",
    "IVANCALC.Eaw.Repair9_4.TankInTank.Tests",
    "IVANCALC.Eaw.Repair9_5.DhwDrawPriority.Tests",
    "IVANCALC.Eaw.EN15316Part2.Stage4B3.EmissionAuxiliary.Tests",
    "IVANCALC.Eaw.EN15316Part5Stage6C7.Tests",
]

def sha(b): return hashlib.sha256(b).hexdigest()
def files(root):
    return {p.relative_to(root).as_posix():p.read_bytes() for p in root.rglob('*')
            if p.is_file() and not set(p.relative_to(root).parts) & {'bin','obj','.vs','.git','__pycache__'}
            and p.suffix != '.pyc'}
def main(baseline, target):
    with zipfile.ZipFile(baseline) as z:
        old = {name:z.read(name) for name in z.namelist() if not name.endswith('/')}
    new=files(target)
    gone=sorted(set(old)-set(new))
    changed=sorted(k for k in old.keys() & new.keys() if old[k]!=new[k])
    added=sorted(set(new)-set(old))
    exact={f'tests/{p}/{p}.csproj' for p in FIXED_TESTS}
    assert not gone, f'deleted prior files: {gone[:10]}'
    assert set(changed)==exact, f'unexpected changed files: {changed}'
    assert not [x for x in added if not (x.startswith('tools/wp23_r5/') or x.startswith('tests/IVANCALC.Eaw.WP23R5.') or x.startswith('docs/WP23_R5_') or x.startswith('WP23_R5_'))],f'unexpected added: {added[:12]}'
    assert not [x for x in added if x.startswith('src/')], 'added physical production source'
    for proj in FIXED_TESTS:
        name=f'tests/{proj}/{proj}.csproj'
        a=ET.fromstring(old[name]);b=ET.fromstring(new[name]);
        prop=b.find('./PropertyGroup')
        assert prop is not None and prop.findtext('MonolithicGhaBuild')=='false',f'{proj} not modular'
        assert prop.findtext('UseGrasshopperStubs')=='true',f'{proj} not headless'
        refs=b.findall('./ItemGroup/ProjectReference')
        gh=[r for r in refs if 'IVANCALC.Eaw.Grasshopper.csproj' in r.get('Include','')]
        assert len(gh)==1 and 'MonolithicGhaBuild=false' in gh[0].get('AdditionalProperties',''),f'{proj} GH reference is not modular'
        assert len(a.findall('./ItemGroup/ProjectReference'))==len(refs),f'{proj} reference count changed'
        before_set=[r.get('Include') for r in a.findall('./ItemGroup/ProjectReference')]
        assert before_set==[r.get('Include') for r in refs],f'{proj} reference targets changed'
    assert all(k not in changed for k in old if k.startswith('src/'))
    assert all(k not in changed for k in old if k.endswith('/Program.cs'))
    return {'gate':'PASS','baseline_sha256':sha(Path(baseline).read_bytes()),
            'baseline_files':len(old),'candidate_files':len(new),'changed_files':changed,
            'added_files':added,'physical_source_changed':0,'legacy_test_program_modified':0,
            'modular_test_assemblies_repaired':len(FIXED_TESTS),
            'native_rhino_qualification':False}
if __name__=='__main__':
    if len(sys.argv) not in (3,4): raise SystemExit(__doc__)
    proof=main(Path(sys.argv[1]),Path(sys.argv[2]))
    if len(sys.argv)==4:Path(sys.argv[3]).write_text(json.dumps(proof,indent=2)+'\n')
    print(f"WP23 R5 TEST-ONLY SOURCE GATE PASS: {proof['modular_test_assemblies_repaired']} test projects; 0 production source changes")
