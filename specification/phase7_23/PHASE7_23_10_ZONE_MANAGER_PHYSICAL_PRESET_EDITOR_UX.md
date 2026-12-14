# Phase 7.23.10 — Zone Manager Physical Preset Editor UX

## Purpose

Phase 7.23.10 closes the usability gap left by 7.23.9: a physical-system template must be inspectable and its supported composition must be editable without exposing internal canonical node IDs as user-facing values.

The numerical authority remains the existing Stage-D provider presets and the 7.23.6–7.23.8 canonical-to-H505x adapter. The Zone Manager must not invent H505x equation parameters from a UI label.

## 1. Left-pane layout

The Functional and Systems panes use explicit vertical sections rather than overlapping fixed coordinates. The active-set action is separated from the active-binding block. The Systems pane exposes service tabs (`Heating`, `Cooling`) and physical-layer tabs (`Emission`, `Distribution`, `Plant`, `Generator`).

Acceptance:
- `Deactivate active set` does not overlap the binding heading or fields.
- Five set rows fit in the compact set list without intersecting the following section.
- The physical editor remains inside the Zone Manager panel bounds.

## 2. Human-readable physical-system values

Internal canonical node IDs such as `AT.H5056....EM.H` are traceability identities, not UI labels. Zone Manager resolves canonical ownership to technology IDs and maps those IDs to user-facing names.

Examples include `Radiator`, `Floor heating`, `Fan coil`, `Chilled-water circuit`, and `District heating`. Unknown technology identities are normalized to readable title text rather than displayed as raw canonical node IDs.

## 3. Clear physical-system terminology

The ambiguous label `Heating · resolved physical topology` is removed. The current service is selected explicitly by `Heating` / `Cooling`, and the physical layer is selected explicitly by `Emission` / `Distribution` / `Plant` / `Generator`.

`Template details` exposes the composition and provenance of the selected base template.

## 4. Hover state

Row hover no longer produces a yellow warning-like popup. Any supplemental row detail uses a neutral background and is emitted only when it adds information not already visible in the table.

## 5. Preset transparency

The active System Set exposes an inspector for:
- base template and origin;
- emission;
- distribution;
- plant;
- generator/source;
- control where a typed Zone Manager authoring capability exists.

For template-owned values, the inspector describes the template composition even if the active set owns no zone. It must not accidentally report the resolved topology of an unrelated zone.

## 6. Physical composition editing

Physical composition overrides are owned by the project System Set. A one-zone customization is represented by a custom System Set assigned to that one zone; the immutable virtual `Default` System Set is not edited in place.

Supported editing in 7.23.10:
- Heating emission;
- Heating distribution identity;
- Heating control identity;
- Cooling emission;
- Cooling distribution identity;
- Heating/Cooling generator/source through the real Stage-D service-template selector.

`Plant` remains derived/read-only because it is a canonical assembly result of the selected source/template and circuit route; 7.23.10 does not fabricate an independent plant authoring contract.

The new `EawPhysicalServiceCustomization` is persisted with the System Set and applied as an explicit Stage-G canonical composition overlay. The project Physical System Library marks affected service instances as `Modified` and records provenance.

### Numerical-authority boundary

Changing a Stage-D Heating/Cooling template is a real provider preset change and therefore follows the existing H505x materialization/numerical path.

Emission/distribution/control overrides identify the authored physical composition. They do **not** synthesize missing numerical inputs such as pipe lengths, insulation, temperatures, surface associations or provider coefficients. Advanced numerical authoring remains fail-closed until those typed fields are supplied by the corresponding H505x/provider authoring contract.

## 7. Compatibility and unavailable combinations

The editor uses explicit capability rules. Unavailable choices remain visible and include a reason rather than silently disappearing.

Examples:
- direct-electric heating does not expose hydronic terminal/distribution editing;
- air heating is disabled in the hydronic Heating editor because it requires the H5057/AHU authoring route;
- local room DX cooling does not accept central chilled-water combinations;
- AHU/fan-coil, static-surface and central chilled-water presets expose only compatible routes.

Loaded/persisted custom states are validated again when the Assignment Plan is built. An incompatible stored combination produces fail-closed `EAW-STAGEG-MANAGER-021` diagnostics rather than being accepted because it bypassed the menu.

## 8. Adaptive table widths

Table columns are content-capped instead of sharing all extra panel width. Preferred widths are measured from the current filtered rows plus approximately one character of padding.

- `L` remains narrow.
- `Zone`, `Set` and `Current view` grow only to their current content requirement.
- When the panel becomes wider than the table requirement, extra width remains free instead of stretching every column.
- When the panel is narrower, flexible columns shrink and text is clipped/ellipsized by the existing renderer behavior.

## 9. Ownership correction

7.23.10 also fixes project Physical System Library ownership scoping. Canonical node IDs for a System Set service are selected by the set's zone IDs **and** exact authoring source, not merely by matching preset identity. Two System Sets using the same preset therefore do not mix canonical-node provenance.

## 10. Persistence

Grasshopper document state persists:
- `HeatingEmission`;
- `HeatingDistribution`;
- `HeatingControl`;
- `CoolingEmission`;
- `CoolingDistribution`.

Older documents default all fields to `TEMPLATE` and preserve 7.23.9 behavior until explicitly customized.

## 11. Deliberately deferred

7.23.10 does not fabricate:
- cross-project User Library persistence;
- arbitrary H505x numerical parameter editing from display labels;
- an independent Plant selector without a typed authoring contract;
- a full Ventilation physical-layer editor beyond the existing Stage-D ventilation template selector;
- provider-specific Cooling control editing without a typed contract.

## 12. Cold-load census

The cumulative strict monolithic release census is **1900 source-defined types**, **133 concrete Grasshopper components**, and **0 external IVANCALC assembly references**. Raw assembly type count is informational because compiler-generated lowering can change it; with the release SDK 8.0.423 the current raw count is **2996**.
