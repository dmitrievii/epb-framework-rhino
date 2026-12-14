# Zone Manager — Systems quick guide (WP-23 R6 candidate)

Zone Manager remains the sole author of static system properties; Calculate reads the frozen configuration and computes accepted hourly physical energy. The national H 505x layer is reporting/adaptation, not a competing physical solver.

1. In **Systems > Assignments**, activate **Default** or a custom System Set and assign the intended zones. Custom System Sets only override their declared fields; do not assume that `INHERIT` installs new equipment.
2. Open **Heating**, **Cooling**, **DHW**, **Ventilation** or **Lighting**. The button **Choose [service] system** is the primary way to select equipment or retain the current provider. With **Not installed**, the Basic parameter list is intentionally empty.
3. In **Basic**, expand the descriptive physical sections. Click a value to edit using the existing validated setter. Use **Info** to inspect its full source, effect, units/calculation and origin. `From source` is not a user override; `Not supplied` does not automatically mean that a mandatory input has been proven missing.
4. Select **Advanced settings** for complete EN 15316-2 source-backed normative declarations, Annex C.4 physical emitter inputs, source-exact device inventories, pumps, AHU network and national reporting controls. Search includes all parameters, even when Basic is selected.
5. **DHW** source may be linked to the existing heating generator. The UI does not assume a shared physical tank merely because a generator is shared.
6. **Lighting** inherits from the Functional provider until you explicitly select a calculation method. Source-calibrated daylight response is not automatically synthesized from W/m².
7. **District** shows supplier / delivery-meter / network-boundary / evidence summary for verified authoring records. Editing full nested contract fields remains an advanced source-validated JSON operation. National H5050 district-cooling posting remains HOLD.
8. Save and reopen a copy of a pre-existing `.gh` and confirm System Set ownership, GUID/ports and selected parameters are preserved. Run a representative Calculate and validate the actual energy-ledger ZIP separately.

No new default numeric values or engineering material/equipment characteristics were introduced by this UX change.
