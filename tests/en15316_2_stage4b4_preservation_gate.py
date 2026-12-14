from pathlib import Path
import zipfile, hashlib
root=Path(__file__).resolve().parents[1]
# Inject baseline zip path via argv; file not bundled recursively into source.
import sys
if len(sys.argv)!=2: raise SystemExit('usage: python tests/en15316_2_stage4b4_preservation_gate.py /path/to/Stage4B3_FULL_SOURCE.zip')
allow={
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs',
 'src/IVANCALC.Eaw.Grasshopper/Goo/EawEn15316Part2EmissionContracts.cs',
 'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs',
}
with zipfile.ZipFile(sys.argv[1]) as z:
 baseline={n:z.read(n) for n in z.namelist() if not n.endswith('/')}
changed=[n for n,old in baseline.items() if not (root/n).is_file() or (root/n).read_bytes()!=old]
if set(changed)!=allow: raise SystemExit('FAIL: unexpected Stage4B3 baseline mutation '+repr(changed))
untouched=sum(1 for n in baseline if n not in allow)
print(f'EN15316-2 Stage4B4 baseline preservation PASS: {untouched}/{untouched} untouched baseline files, {len(allow)} approved modified files')
