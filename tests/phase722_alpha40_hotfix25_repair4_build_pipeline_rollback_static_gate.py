from pathlib import Path
import hashlib
ROOT = Path(__file__).resolve().parents[1]
build = ROOT / 'scripts' / 'BUILD_GHA.bat'
stageg = ROOT / 'src' / 'IVANCALC.Eaw.Grasshopper' / 'Components' / 'ZoneManagerAndAssignmentComponents.cs'
expected_build_sha = '597ac2e36e65b46ff55ee30ae8e0b7bb05fdf872291dd66306f29d5a9663c3bb'
checks = []
def check(name, ok):
    checks.append((name, bool(ok)))
    print(('PASS' if ok else 'FAIL') + ' ' + name)
b = build.read_bytes()
s = stageg.read_text(encoding='utf-8')
check('BUILD_GHA byte-identical to Hotfix24 Repair1 known-good pipeline', hashlib.sha256(b).hexdigest() == expected_build_sha)
check('no Repair3 restore helper remains', b':restore_project' not in b)
check('no per-restore build-server shutdown loop remains', b'Restore attempt ' not in b)
check('native tab handler uses canonical SetMode Functional', '_owner.SetMode("Functional")' in s)
check('native tab handler uses canonical SetMode Systems', '_owner.SetMode("Systems")' in s)
check('no stale SetSystemMode call remains', 'SetSystemMode(' not in s)
check('Hotfix25 set scrollbar retained', '_setScrollThumb' in s and 'ScrollSets' in s)
check('Hotfix25 DHW retained', 'SetDefaultDhw' in s and 'Dhw' in s)
check('Hotfix25 Solar Thermal input retained', '"Solar Thermal"' in s)
check('Hotfix25 Photovoltaic input retained', '"Photovoltaic"' in s)
failed = [n for n, ok in checks if not ok]
if failed:
    raise SystemExit('HOTFIX25 REPAIR4 STATIC GATE FAIL: ' + ', '.join(failed))
print(f'HOTFIX25 REPAIR4 BUILD PIPELINE ROLLBACK STATIC GATE PASS: {len(checks)}/{len(checks)}')
