from pathlib import Path
root=Path(__file__).resolve().parents[1]
s=(root/'src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs').read_text(encoding='utf-8')
checks=[
    ('null-safe full-band blocker gate', '(blockers?.Count ?? 0) == 0' in s),
    ('unsafe HOTFIX16 full-band blocker dereference removed', 'targetAreaModel2 >= availableArea - fullBandTolerance &&\n                blockers.Count == 0' not in s),
    ('HOTFIX16 exact-capacity clamp retained', 'double target = Math.Min(targetAreaModel2, availableArea);' in s),
    ('full-band layout retained', 'CAM16FULLBAND' in s),
]
for name,ok in checks:
    print(('PASS' if ok else 'FAIL'), '|', name)
if not all(ok for _,ok in checks): raise SystemExit(1)
print(f'HOTFIX16 REPAIR1 NATIVE NULLABILITY STATIC GATE PASS: {len(checks)}/{len(checks)}')
