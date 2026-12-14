from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def ck(name, cond): checks.append((name,bool(cond)))
checks=[]
zone=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
pv=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
ck('zone list has explicit 16-row cap', 'MaxVisibleZoneRowCount = 16' in zone)
ck('visible zone rows are capped', 'Math.Min(' in zone and 'MaxVisibleZoneRowCount' in zone[zone.index('private int VisibleZoneRowCount'):zone.index('private readonly ZoneManagerComponent')])
ck('adaptive panel content is capped', 'Math.Clamp(_owner.VisibleRows.Count, 3, MaxVisibleZoneRowCount)' in zone)
ck('zone rows still use scroll offset', '.Skip(_scrollOffset).Take(VisibleZoneRowCount)' in zone)
ck('zone scrollbar maximum still covers hidden rows', '_owner.VisibleRows.Count - VisibleZoneRowCount' in zone)
ck('PV fallback warning only when raw geometry absent', 'volatileSurfaces.Count == 0 && fallbackSurfaces.Count > 0' in pv)
ck('PV raw success diagnostic retained', 'EAW-STAGED-PV-105' in pv)
ck('PV live RhinoDoc diagnostic retained', 'EAW-STAGED-PV-106' in pv)
ck('PV unresolved reference warning retained', 'EAW-STAGED-PV-014' in pv)
for n,o in checks: print(('PASS' if o else 'FAIL'), n)
failed=[n for n,o in checks if not o]
print(f'PHASE 7.23.11 REPAIR5 ZONE LIST / PV DIAGNOSTICS STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
