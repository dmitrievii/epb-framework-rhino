# HF4 Native Acceptance Checklist

- [ ] Fast build: .NET 8 or qualified SDK, 0 compilation errors, expected 137 Grasshopper component identities
- [ ] Standard build: monthly boundary and Zone Manager regressions pass; note any pre-existing tests assuming former toggle-off UI
- [ ] SIA monthly: manual adiabatic wall and HF2 junction pass; Unresolved still held
- [ ] Single-zone custom Functional Set: exact single selection in UI, GH Selected Zones and preview
- [ ] Functional Default: correct complementary membership
- [ ] Single-zone custom System Set: exact single selection; System Default contains all zones
- [ ] Clicking active Set twice does not silently deselect it
- [ ] Leaving/deleting custom Set returns to Default and persists across save/reopen
- [ ] Cooling Not installed with retained 0.1 W emitter power: no hold from the inactive scalar alone
- [ ] Cooling re-enabled: draft reappears and must be admitted or excluded explicitly
- [ ] Generator/storage active draft still held even when cooling disabled
- [ ] Temperature chart reports ISO-hourly source and acknowledges ideal-load policy
- [ ] Baseline accepted EPW + SIA monthly needs unchanged for models without adiabatic edits
