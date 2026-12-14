# Phase 7.23.12 — Stage E RC1 Repair3: Systems Template & Override Parity

## Baseline
Complete source archive of Repair2 (`...REPAIR2_UNIFIED_ACCORDION_SYSTEMS_EDITOR_UX_ALPHA40_SOURCE.zip`).

## Changes

- Added a typed read-only `SystemParameterRow` projection with `Template`, `Effective`, `Status` (TEMPLATE / OVERRIDE / INACTIVE), used by the Systems workspace. Unknown normative values are shown as `Provider-owned` rather than guessed.
- Heating/Cooling template switching no longer erases incompatible project overrides. The H505x customization adapter **filters inactive overrides** before numerical binding and exposes the effective preset fallback, preventing an exception or unsupported input.
- Mechanical Ventilation customization is not emitted when the selected preset is NATURAL, NOT_INSTALLED or INHERIT; stored mechanical configuration is retained for later activation.
- Lighting `INHERIT` is a numerical opt-out, while stored detailed lighting settings are preserved until explicit reset; UI displays their inactive status.
- Added `Reset all overrides` for the selected editable System Set. This preserves the chosen Heating/Cooling/Ventilation/DHW templates, StableId, assignments, priority and building-owned `n50`.
- Added individual reset operations for supported physical, ventilation and lighting parameter groups.
- Selected service templates, H5059 enum options and compatible physical options receive selection markers in menus.
- Systems rows now render labels and template/effective values on separate clipped lines even in narrow viewports. Scroll-content accounting matches row heights.
- Updated strict monolithic cold-load census **provisionally** for one newly introduced source-defined nested record (`sourceTypeCount=1923`, `assemblyTypeCount=3085`); component list and GUID identities remain unchanged. The census must be verified against the native build.

## Current verification

- `python tests/phase72312_repair3_static_gate.py`: 50/50 PASS.
- `python tests/phase72312_palette_coldload_static_gate.py`: 39/39 PASS.
- Archive content comparison against Repair2, CRC and deterministic SHA-256 verification: see packaging report.
- In this environment .NET SDK is absent, external DNS unavailable and Rhino/Windows native APIs unavailable. **Native compilation, cold-load execution, C# runtime tests and real Rhino UI mouse testing have not been rerun on this exact archive**. The package is therefore a source candidate, not a certified GHA binary.
- Some older Phase7.22 static gates are tied to obsolete historical source contracts; failures from those gates must not be counted as new numerical regressions without triage.

## Windows acceptance

1. Unzip to a new directory. Run `scripts\BUILD_GHA.bat`.
2. Confirm native cold-load `PriorityLoad: Proceed` and census values from the compiled assembly.
3. Run the Stage E release gate and H505x equivalence tests.
4. In Rhino 8: switch Heating/Cooling/Ventilation presets with stored overrides, verify INACTIVE then restored OVERRIDE, individual reset, Reset All, Lighting INHERIT, scroll and current-value display; save/reopen GH document.
5. Compare the same building's outputs with Repair2 for scenarios without modified overrides.

**Do not deploy over an existing production GHA until native build and integration gates pass.**
