# EPB Rhino — Phase 7.23.12 Stage E RC1 Repair2
## Unified Accordion & Systems Editor UX — implementation and acceptance report

Baseline: `IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_REPAIR1_PALETTE_COLDLOAD_ALPHA40_SOURCE.zip`.
Scope: the native `ZoneManagerAttributes` UI, GH assembly release/trace labels, automated source-level control audit. **No normative numerical formulas, System Set schema, provider classes or component GUIDs were modified.**

## Root cause

Stage C introduced a separate `Systems` accordion, unlike the existing `Functional → Profiles` implementation. It used one `_systemsExpandedSection` string (only one section open), opened the edit menu on the **same click** as expansion, lacked explicit redraw, had no clipped scroll viewport/scroll thumb, and truncated lower sections via a panel-bottom `break`. The right UI also hid otherwise available editing operations behind one section-header click.

## Changes

1. Independent expand/collapse state keyed by `workspace|section`. Several sections can be open simultaneously, and switching Heating/Cooling/Ventilation/DHW/Lighting retains the expanded states of each workspace.
2. One `ToggleAccordionSection` method is reused by Functional Profiles and Systems (Profiles retains its existing rendering and scroll calculations).
3. Systems headers **only** toggle; rows inside each section activate actions. Mouse-wheel scrolling, track paging, thumb dragging, viewport clip and clipped hit targets are implemented. `Expand all / Collapse all` added.
4. Right workspace uses the same adaptive 700-pixel design target as Profiles. The actual viewport remains bounded by the GH canvas; contents are internally scrollable instead of disappearing.
5. All existing System Set controls in the left pane remain functional: Add, Rename, Delete, Deactivate, Priority, Heating template, Cooling template, Ventilation template, DHW source. Six right workspace tabs and template/detail controls remain present.
6. 22 section definitions and 44 contextual action or read-only rows are available across the five technical editors. Editing routes call existing normative setter/editor methods; unsupported capabilities are visibly read-only and generate no fabricated numerical data.
7. UI rows use separate ellipsis-clipped label and value regions; top template and details controls use adaptive widths.
8. DHW custom System Sets now display an explicit non-editable explanation when a user requests a source change, instead of silently ignoring the click.

## Control matrix

| Editor | Sections | Working actions | Read-only policy |
|---|---|---|---|
| Heating | Emission, Distribution, Generation, Storage | Supported emission/distribution overrides; heating control; generator template/inherit/not installed | Storage numerical override not implemented |
| Cooling | Emission, Distribution, Generation, Storage | Supported emission/distribution overrides; generator template/inherit/not installed | Storage numerical override not implemented |
| Ventilation | System, Airflow & Infiltration, Heat Recovery, Fans, Night Ventilation / Summer Bypass, Air Treatment, Advanced | Preset/reset; automatic or custom airflow/coverage; building n50 override/reset; temperature **and moisture** recovery; fan SFP or pressure/efficiency; bypass ON/OFF/template; air treatment; ground heat exchanger | Functional-owned hygienic ACH, schedules and night ACH; unsupported frost/humidifier topology |
| DHW | Emission, Distribution, Generation, Storage | Existing Default-system source selection: same as heating / not installed | Independent custom-set generation and E/D/S editor not supported by current H5056 adapter |
| Lighting | Equipment, Control, Energy & Method | H5059 method/inherit; lamp, luminaire, power normative/manual; occupancy control; constant-light control; emergency-lighting ON/OFF | Built-in Default/provider-owned values are immutable; explicit method required to edit equipment |

A read-only header can still expand to show a reason; it does **not** launch a disabled 'edit' popup. The ventilation `n50` is a building-level parameter edited through the Ventilation workspace, not duplicated into each RLT definition. Solar Thermal and PV remain standalone GH components.

## Verification performed in this container

| Gate | Result |
|---|---|
| Grasshopper monolithic Stub .NET 8 Build | PASS — 0 warnings, 0 errors |
| Monolithic cold-load | PASS — 3084 total / 1922 source-defined types; 133 concrete GH components; PriorityLoad Proceed |
| Stage A Architecture | 40/40 PASS |
| Stage B Numerical Binding | 29/29 PASS |
| Stage C Workspace | 30/30 PASS |
| Stage D Renewables | 39/39 PASS |
| Repair11 Zone Manager default activation | 15/15 PASS |
| Repair17 Functional/Profile workspace | 25/25 PASS |
| Phase 7.23.8 H505x equivalence | 10/10 PASS |
| Repair2 native UI source-control gate | 30/30 PASS |
| C# 12 native-branch **syntax parser** | PASS — 0 syntax errors |
| Native Rhino 8 assembly compilation / interactive GH canvas | NOT RUN — host APIs unavailable in Linux |

**Important validation boundary:** stub compilation excludes code under `#if !GRASSHOPPER_STUBS`. The independent Roslyn C#12 syntax parser checks the complete file, but cannot prove native Rhino/WinForms semantic compatibility or actual mouse/canvas operation. A Windows native build and manual Rhino 8 UI acceptance are mandatory before final release.

## Windows acceptance checklist

1. Run `scripts/BUILD_GHA.bat` under Windows with Rhino 8 SDK; require `MONOLITHIC GHA COLD-LOAD PASS` and zero errors.
2. Open both a new and an old GH document, including project System Sets; confirm no missing components and unchanged zone assignments.
3. In `Functional → Profiles`, expand several sections, scroll, edit a numeric parameter and confirm unchanged behavior.
4. In `Systems → Heating`, open multiple E–D–G–S sections, change emission, distribution, and control independently; verify each only changes its intended value.
5. In `Cooling`, verify Generation template edit and non-editable Storage; no accidental popup on header.
6. In `Ventilation`, expand all seven sections; scroll via wheel, drag thumb, use Expand/Collapse all; verify no lower section vanishes.
7. Verify n50 manual value/reset; sensible and moisture recovery; SFP and pressure/efficiency switching; summer bypass ON/OFF/template; ground heat exchanger and Air Treatment, and their numerical effects within supported routes.
8. In DHW custom System Set, ensure provider-owned options are visibly read-only; in Default, verify existing selectable source behavior.
9. In Lighting project set, test FastTrack/Benchmark/INHERIT, lamp, luminaire, power, occupancy/constant-light control, emergency lighting; check recalculation and serialization.
10. Resize GH canvas/panel, open/close menus, switch all six workspaces and both modes; confirm hit targets never activate adjacent or obscured rows and that `Save → Close → Reopen` is stable.

## Release status

`SOURCE CANDIDATE — awaiting Windows native build + Rhino interactive UI acceptance`. No claim of native compilation or user-side interaction PASS is made here.
