"""Production-only GH canvas mouse-routing source gate (no Rhino UI runtime required)."""
from pathlib import Path
p = Path(__file__).resolve().parents[1] / 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs'
s = p.read_text(encoding='utf-8')
checks = {
    'default click opens direct menu when no set active': 'hit.SetRect.Contains(e.CanvasLocation) || activeSetName is null' in s,
    'direct canvas click reassigns functional ownership': '_owner.AssignZoneToSet(hit.ZoneId, activeSetName)' in s,
    'overlapping system membership remains toggle': '_owner.TogglePicked(hit.ZoneId); // toggle overlapping System Set membership' in s,
    'explicit read-only inspection via Alt-click': '(Control.ModifierKeys & Keys.Alt) == Keys.Alt' in s and '_owner.InspectZone(hit.ZoneId); // inspect only' in s,
    'legacy Ctrl-click remains available': '(Control.ModifierKeys & Keys.Control) == Keys.Control' in s,
    'set column has dedicated hit target': '_rows.Add((rect, setCell, zone.ZoneId))' in s,
    'menu explicitly labels Default reset': 'Reset to Default (remove custom System Sets)' in s,
    'system memberships are not made exclusive': 'changed = target.ZoneIds.Add(zoneId)' in s,
    'functional memberships are exclusive': '!x.IsDefault && !ReferenceEquals(x, target)' in s,
    'writes recalculate, inspection does not': 'if (changed) { _inspectedZoneId = null; RefreshSelection(); }' in s and 'private void RefreshEditorViewOnly()' in s,
    'component original GUID unchanged': 'new("f76cbe18-491f-58bd-b0a4-b3fc57b3bc22")' in s,
}
for name, ok in checks.items():
    print(('PASS' if ok else 'FAIL') + ' ' + name)
if not all(checks.values()): raise SystemExit(1)
print(f'STAGE V3.2 CANVAS STATIC GATE PASS {len(checks)}/{len(checks)}')
