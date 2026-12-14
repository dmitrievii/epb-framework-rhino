#!/usr/bin/env python3
"""Static source-lock and protection check for WP-23 R7F4 HF4.
Does not replace .NET build, numerical parity or native Rhino verification.
"""
from __future__ import annotations
import hashlib, json
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
LOCK = ROOT/'specification/phase7_23/wp23_r7f4_hf4_monthly_admission_ui_source_lock.json'
lock = json.loads(LOCK.read_text(encoding='utf-8'))
count = 0

def check(ok: bool, description: str) -> None:
    global count
    count += 1
    if not ok: raise AssertionError(description)
    print('PASS', description)

def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()

files = sorted(p.relative_to(ROOT).as_posix() for p in (ROOT/'src').rglob('*.cs')
    if not any(d in ('bin','obj','.git','.vs') for d in p.relative_to(ROOT).parts))
rows = ''.join(f'{name}\t{digest(ROOT/name)}\n' for name in files)
check(len(files) == lock['sourceCsFileCount'] == 682, '682 locked production source files')
check(hashlib.sha256(rows.encode('ascii')).hexdigest() == lock['sourceCsFingerprintSha256'], 'exact source fingerprint')
for entry in lock['changedFiles']:
    check(digest(ROOT/entry['path']) == entry['candidateSha256'], 'reviewed delta '+entry['path'])

monthly=(ROOT/'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalMonthlyThermalSolver.cs').read_text(encoding='utf-8')
zone=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
charts=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs').read_text(encoding='utf-8')
build=(ROOT/'scripts/BUILD_PERF.ps1').read_text(encoding='utf-8')
check('IsAdiabaticMonthlyBoundary(b.Condition,b.ThermalTreatment)' in monthly, 'monthly boundary uses explicit thermal treatment')
check('BoundaryConditionKind.Unresolved or BoundaryConditionKind.InteriorUnmodelledSpace or BoundaryConditionKind.AdjacentBuilding' in monthly, 'unowned monthly states still fail closed')
check('adiabatic boundary contains an opening' in monthly, 'adiabatic opening guard')
check('zone heat-capacity source' in monthly, 'effective capacity ownership untouched by zero-flux shortcut')
check('IsServiceInactiveForDraft' in zone and 'if(key.StartsWith("Heating"' in zone, 'disabled heating/cooling scalar authoring excluded from draft admission')
check('inactiveTerminals' in zone and 'activeCircuits' in zone and 'effectiveProjection' in zone, 'disabled terminal filtering with shared circuit protection')
check('Set Cooling to Not installed (retain draft settings)' in zone, 'cooling installation action in emitter editor')
check('if(!_sets.Any(x=>x.Name==name) || _activeSetName==name)return;' in zone, 'single-click set selection idempotent')
check('ActiveSystemState()?.ZoneIds' in zone and 'da.SetDataList(2,selectedRefs)' in zone, 'selected output uses the active membership')
check('Ideal-load control may remain active' in charts and 'result.MethodOwner' in charts, 'temperature chart reports source and operating-policy limitation')
check('wp23_r7f4_hf4_monthly_admission_ui_source_lock.json' in build, 'fast build uses HF4 lock')
check("'monthly-adiabatic'" in build, 'standard build runs monthly boundary regression')
print('STATIC HF4 CONTRACT PASS',count,'checks; no native build implied')
