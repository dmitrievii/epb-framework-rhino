"""Production-only Grasshopper namespace gate for Trace Settings canvas.

Catches the V3.2 Windows CS0246 GH_CanvasMouseEvent regression without claiming
a Linux stubs build validates against the proprietary Rhino/Grasshopper SDK.
"""
from pathlib import Path

base = Path(__file__).resolve().parents[1]
trace = (base / 'src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs').read_text(encoding='utf-8')
working = (base / 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
assert 'using Grasshopper.GUI;' in working and 'GH_CanvasMouseEvent e)' in working
checks = {
    'Trace canvas imports Grasshopper.GUI containing GH_CanvasMouseEvent':
        'using Grasshopper.GUI;' in trace.split('#endif',1)[0],
    'Trace canvas retains Grasshopper.GUI.Canvas for GH_Canvas':
        'using Grasshopper.GUI.Canvas;' in trace.split('#endif',1)[0],
    'Trace canvas imports Grasshopper.Kernel.Attributes':
        'using Grasshopper.Kernel.Attributes;' in trace.split('#endif',1)[0],
    'Trace canvas mouse handler retained':
        'RespondToMouseDown(GH_Canvas sender,GH_CanvasMouseEvent e)' in trace,
    'Trace capture filter controls not removed':
        all(s in trace for s in ('_owner.ToggleCategory(cat.Id)', '_owner.ToggleSignal(_owner.FocusedCategory,signal.Id)', '_owner.ToggleZone(zone.Id)')),
}
for label, ok in checks.items():
    print(('PASS' if ok else 'FAIL') + ': ' + label)
assert all(checks.values())
print(f'V3.2R1 Trace canvas API gate: {len(checks)}/{len(checks)} PASS')
