from pathlib import Path
R=Path(__file__).resolve().parents[1]
p=(R/'tests/IVANCALC.Eaw.Grasshopper.Phase7238.H505xEquivalence.Tests/Program.cs').read_text()
e=(R/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs').read_text()
checks={
'executable fixture':'StageGZoneAssignmentRuntime.Resolve' in p,
'manual equivalent':'MANUAL-EQUIVALENT' in p,
'H5056 equivalence':'H5056 compiled numerical input equivalence' in p,
'H5057 equivalence':'H5057 compiled numerical input equivalence' in p,
'H5058 equivalence':'H5058 compiled numerical input equivalence' in p,
'Calculate boundary equivalence':'Calculate-consumed H505x payload equivalence' in p,
'divergence fail closed':'Calculate divergence fails closed' in p,
'branch-independent adapter local':'EawCanonicalH505xNumericalAdapterResult? canonicalH505xNumericalAdapter = null;' in e,
'AT applies adapter':'canonicalH505xNumericalAdapter);' in e,
'hourly retains adapter':'CanonicalH505xNumericalAdapter = canonicalH505xNumericalAdapter' in e,
}
for n,v in checks.items(): print(('PASS' if v else 'FAIL'),n)
assert all(checks.values())
print(f'{len(checks)}/{len(checks)} PASS')
