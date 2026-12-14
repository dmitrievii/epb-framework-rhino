# WP-23 R6 — Zone Manager equipment-first Systems authoring

**Release:** 2026-11-19 · **Base:** WP-23 R5 HF3 · **Qualification:** Headless UI/contract PASS, native Rhino 8 UI HOLD · **Production:** unchanged

## Purpose

Reduce the long technical inventories in Zone Manager (Systems > Heating / Cooling / DHW / Ventilation / Lighting / District) to an equipment-first authoring flow. Preserve the frozen source configurations, System Sets, hourly physical calculation ownership and national calculation boundaries.

## Implemented

- Keep the existing seven Systems tabs (Assignments, Heating, Cooling, DHW, Ventilation, Lighting, District) and all existing public GH GUIDs / ports.
- The equipment selection at the top is now explicitly labelled **Choose [service] system**. `NOT_INSTALLED` stops showing irrelevant Basic subsystem fields. `INHERIT` retains provider ownership and is never converted into a fictitious installed device.
- **Basic** is the default authoring view. Per-workspace allow-lists expose practical equipment and system properties only: room emission and control; pipes and design temperatures; generator type/capacity; physically relevant storage; DHW fixtures/circulation; ventilation airflows/recovery/fans/bypass/treatment; lighting equipment and controls.
- **Advanced settings** retains *every* pre-existing source-backed row (including derived readouts), system provenance, technical inventories, regulations, national reporting controls, EN 15316-2 and Annex C.4 declarations. Search spans both Basic and Advanced, and Info preserves full original text.
- Heating and Cooling now distinguish ordinary Emission from an **EN 15316-2 normative performance** subsection. Heating additionally has an **EN 15316-1 Annex C.4 physical emitter** subsection. There is no mixing of physical C.4 acceptance with monthly normative allocation.
- Sections show a concise equipment-derived summary even when collapsed. Default navigation opens current Basic sections on first visit, without resetting later manual collapse choices.
- Four-column layout, responsive Basic/Advanced/search toolbar and readable source/status labels; status distinguishes user input, inherited/source, calculated and inactive or unsupplied values.
- Lighting `LightingDimming` and calibrated desk-model editing are enabled via their existing validated setters; no new watt-to-lux coefficients or normative default is generated.
- District Energy shows source-backed delivered-carrier/supplier/meter/network/evidence summaries instead of JSON character counts. Full immutable EN 15316-4-5 contract authoring **still uses the existing validated JSON editor** for detailed factors and device arrays. District cooling national H5050 HOLD is prominently retained.
- Functional profile ownership, Zone assignments, `Zone Manager` serialized DTOs and all physical/annual ledger paths are unchanged.

## Basic sections by workspace

| Workspace | Main Basic parameters | Advanced-only examples |
| --- | --- | --- |
| Heating | emitter, control, distribution,  design flow/return, generator and available capacity, optional storage | EN 15316-2 source passport, C.4 hydraulics, pump/device inventories, source-exact national accounting |
| Cooling | system, emitter, distribution, cooling generator readout | EN 15316-2 cooling method and normative provenance |
| DHW | draw-off fitting, source, pipe insulation/length/circulation, storage type and volume | detailed pipe lengths, material and connection insulation |
| Ventilation | system, airflow, recovery, fans, bypass, air treatment | AHU graph, CO2 and frost source contract, n50 building-level control, ground HX |
| Lighting | calculation method, luminaires, lamps, installed power, occupancy/daylight/dimming controls | source-calibrated desk illuminance, detailed method evidence |
| District | verified supplier, carrier, meter, network, evidence summary | full source-backed contract editor |

All figures are calculated or sourced from existing state; no artificial demo values or newly invented engineering inputs are saved.

## Headless qualification

- .NET 8.0.423 monolithic Grasshopper stub Release build: **PASS**, zero errors/warnings.
- Existing + new Zone Manager runtime tests: **75/75 PASS**.
- Monolithic cold-load: **PASS**, 4812 runtime types / 2776 source-defined types / 137 concrete GH components; `PriorityLoad: Proceed`; zero external IVANCALC assembly references.
- Source exact lock: all 668 production C# files; new lock introduced, previous HF2/HF3/V3.4R2 locks preserved. Negative source tamper rejected; clean restore again PASS.
- Roslyn C#12 syntax (native and stub preprocessor branches): **PASS / PASS**. Native SDK binding/WinForms layout runtime are NOT verified by syntax parse.
- Changed `src/` path count: **1**, `StageGZoneAssignmentComponents.cs`. No solver, physics, Orchestration, DTO, GUID or port-definition file changed.

## Limitations (not silently represented as PASS)

1. Native Windows `scripts\\BUILD_GHA.bat` 7/7: **HOLD**, not executed in Linux headless environment.
2. Live Rhino 8 canvas behaviour: **HOLD**; verify picker, Basic vs Advanced, scroll, row hit targets, window resize, loading existing `.gh` documents and save/reopen.
3. Full structured District Energy editing for nested source factor and device arrays remains in advanced verified JSON editor. The Basic view gives readable source-grounded summaries without loosening validation.
4. No expansion of the physical capabilities, national FULL_AC coverage, or SourceChain frozen interzone wall fixture; those retain their separate existing statuses.

## Windows next step

Unpack **only** the full R6 ZIP into a new empty directory. Run `scripts\\BUILD_GHA.bat`, confirm SUCCESS for 7/7 gates, and load the distributed `.gha` in Rhino 8. Open an existing saved `.gh` and inspect each tab. Do not replace your production plugin before these native checks pass.
