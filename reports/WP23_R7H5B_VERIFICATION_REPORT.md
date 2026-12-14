# WP-23 R7H5 B — Multi-circuit storage discharge and DHW thermal-state coupling

Parent: R7H5 A. Status: ordinary headless stub compilation and focused numerical regression passed; research candidate only.

## Changes

The existing R7E mixed-water inventory now accepts explicit discharge targets with individual demand, temperature and priority. One tank has one thermal state and one aggregate discharge power limit. Allocation is sequential by ascending priority and ordinal target ID; state is updated after each target. The per-target energy and start temperature are returned in read-only maps. Existing single-target calls use the same calculation. Charge and passive exchange retain the original R7E calculation. R7H5StorageCoupler maps authored storage-to-circuit links to the prepared R7H4 heating/cooling demands; no direct generator bypass or two tanks claiming the same branch are admitted. Final branch delivery uses the actual allocated discharge and the existing terminal finish interface. Positive delivery with different tank and branch temperatures requires a declared mixer; cold storage supply below a branch's dew-point-plus-margin requires declared cold header protection. These checks use the actual post-charge/pre-branch tank temperature.

DHW cylinders use a separate potable-water inventory, explicit draw volume, cold inlet and required tap temperature. Useful draw energy = litres * density * specific heat * (tap - cold inlet). Under ideal thermostatic mixing and equal mass replacement, that energy is withdrawn from the fully mixed inventory only while sufficient temperature and transfer capacity remain. Actual delivered litres and unmet thermal demand are returned. Generator-side DHW links and tank-side charging links are reconciled, identical IDs deduplicated, contradictory generator DHW target links rejected. All direct and charging requests enter the same canonical dispatch. Storage charge receipt is the actual dispatch result, not the requested heat. No independent carrier-energy ledger.

## Qualification

- .NET SDK 8.0.423 Linux, ordinary Grasshopper API stub build: PASS, 0 warnings / 0 errors.
- Coupled topology: 80/80 PASS (17 new assertions).
- Generation: 130/130 PASS.
- R7E storage: 113/113 PASS.
- Monolithic build attempt on intermediate source did not finish within execution window; stopped. Final monolithic configuration not verified. No Windows/Rhino runtime verification.
- Previous HF1 broader regression blockers remain unresolved; full suite not repeated.

New checks: shared hot discharge cap, priority, terminal closure, enumeration invariance, temperature-limited branch, actual DHW charge, delivered volume, useful enthalpy, inventory closure, required DHW boundary, generator-side DHW connection, below-temperature unmet draw, shared cold discharge and signed closure, four-port rejection, missing mixer rejection, unprotected cold header rejection.

## Qualification boundary and decisions

This is ideal sequential charge then discharge, fully mixed sensible storage, not a pressure/flow network solution. Multiple branches may be fed from one tank but each branch has only one storage owner; ideal downstream regulation is explicit, not independently solved for valve flow or return mixing. DHW is an ideal potable-water draw/replacement and thermostatic mixing energy boundary, not a stratified cylinder, indirect heating coil, recirculation, hygiene/disinfection or anti-scald qualification. Direct-series topology is the only admitted R7E hydraulic enum. Four-port, indirect HX, parallel bypass, booster-source, tank-in-tank, ice and stratified models are excluded. Canonical topology connections are used; no new advanced hydraulic solver or UI implemented. Caller supplies hourly states, charge boundaries, DHW draws and terminal boundaries. Recoverable heat to zones, pump and distribution losses, automatic state integration, production Calculate admission and global fixed point remain pending. No claim of full R7H5B hydraulic completion.
