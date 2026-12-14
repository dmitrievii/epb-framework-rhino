# Phase 7.23.12 — Stage E RC1 Repair4: Source-aware Systems rows and calculation readouts

## Basis

Full source package: `IVANCALC_Eaw_EPB_Phase7_23_12_STAGE_E_RC1_REPAIR3_SYSTEMS_TEMPLATE_OVERRIDE_PARITY_ALPHA40_SOURCE.zip` (SHA-256 `7b4525337e4865993702cf63e8986f2d56924173e58cde6ffe24c59ba63d2e27`).

The patch preserves the same Grasshopper component classes, GUIDs, input/output port indices, and existing native GH serialization contracts. It is a source/UI fix and does **not** claim an H5056/H5057/H5058/H5059 numerical re-certification.

## Root causes

1. `StageGPhysicalSystemUiCatalog.TemplateEmission/Distribution/Control` used vague UI labels such as `Terminal not specified by template`, although actual source-transcribed H5056-2 service topology (separate from independent generator class) includes typed emission, control and distribution data. There is no globally unique control row independent of building/usage group.
2. Repair3 rendered a metadata row for each parameter **and** another `Edit ...` command for the same parameter; a user had to click the second row to change the first.
3. Numerical loss coefficients (H5056-1 Tables 22–23) and pipe length/insulation inputs (Tables 25–28) are resolved downstream in the H5056 solver, but were not surfaced by Zone Manager.
4. OIB RL6 §8 `Referenzausstattung` and installed/actual system configurations must be separated. Changing the generator name does not prove every source-transcribed emission/distribution characteristic is OIB-reference-like.

## Changes

- Parameter rows inside Systems are single clickable, context-sensitive controls showing **current effective value / status**, with provenance on the second line. No second `Edit emission technology...` row. Clicking invokes the previous typed editor (or existing menu), including `Use template`/reset.
- Heating source rows come from selected zone H5056-2 definitions in the resolved `Assignment Plan`: `H5056HeatingEmissionCatalog.Resolve` and `H5056HeatingDistributionCatalog.Resolve`. Mixed values show `Mixed ... see zones` rather than a fabricated average.
- Read-only grey H5056 inputs: emission loss and control loss in W/m² (Tables 22–23), heating circuit topology and design temperature, generator kind/carrier/sizing classification; OIB reference equipment is separately and explicitly labelled `REFERENCE ONLY`.
- Read-only pipe information: norm equations for `Ld`, `Ls`, `Lb`, nominal pipe heat-emission and equivalent-length correction (Tables 26–28); outputs explicitly state that per-zone BF and system count N are resolved by the H5056 calculation and are required for exact lengths. Shared two-pipe exception is not ignored.
- Cooling and Ventilation show the names of downstream loss/auxiliary-energy effects as read-only, without invented numeric coefficients.
- Heating Control, Cooling/Heating Emission and Distribution, Ventilation/Airtightness/Fans/HeatRecovery/Bypass/AirTreatment, Lighting settings and source-selection entry remain individually routed to their existing handlers. Expand/collapse and scrolling are unchanged.

## Known limitation / next numerical step

`Phase46ComponentRuntime.BuildHeatingSingleGroup` intentionally maps generic independent production generators to one of three **H5056-2 district-heat source-transcribed service fixtures** (`EfhDistrictHeating70_55`, `MfhDistrictHeating`, `NwgDistrictHeating60_35`). These fixture emission/control/distribution values can differ from the **OIB 2025 reference equipment** for a heat pump (surface emission; electronic room controls; 40/30 °C). Repair4 **does not silently replace the source fixture** or introduce a new default normative model. A separate, tested reference/actual equipment authoring policy and numerical binding is required.

The Zone Manager lacks the regulator-resolved per-zone `BF`/`N` and after-solver H5056 output. Therefore exact **numerical** pipe lengths, q-values per pipe and equivalent length factors per zone cannot be faithfully displayed from the present plan. The explicit formulas are temporary transparent readouts, not an assertion that the calculated lengths equal the displayed symbolic expressions in every special route. A correct next version will project H5056 calculate-trace values into a typed read-only UI model (without recalculating them independently).

## Verification

- `python tools/repair4_ui_contract_gate.py`: 23/23 static contractual checks passed.
- Source ZIP CRC, member census, and changed-file SHA-256 were verified.
- No .NET SDK or native Rhino/Grasshopper API available in this runtime. **Compilation and native UI mouse interaction are NOT verified**. On Windows run `scripts/BUILD_GHA.bat` and verify the custom System Set editors + opening saved GH files.
- Cold-load source-defined type census is intended to remain unchanged (no C# classes or GH components added), but this must be confirmed by the native gate.

## Reference

OIB-Richtlinie 6, September 2025: §8.1 `Wärmeabgabe- und Wärmeverteilsystem` and §8.2 `Wärmespeicher- und Wärmebereitstellungssystem`: https://www.oib.or.at/wp-content/uploads/oib-rl_6_september_2025.pdf
