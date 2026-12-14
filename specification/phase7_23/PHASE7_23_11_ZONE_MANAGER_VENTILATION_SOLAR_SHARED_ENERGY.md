# Phase 7.23.11 — Zone Manager Ventilation, Solar Geometry & Shared Energy

## Baseline

Phase 7.23.10 — Zone Manager Physical Preset Editor UX.

## Release intent

This release consolidates the pending Zone Manager usability, Ventilation physical-authoring, solar-geometry and mixed-use shared-energy changes without inventing provider/normative parameters that are not represented by a typed source-backed contract.

## Zone Manager

- `Assignment Plan` is the canonical first output.
- The zone table height adapts to the visible Grasshopper canvas and current row demand; the historical 455 px layout value remains only a pre-render fallback.
- Physical technology display uses semantic human labels while raw canonical/provider identities remain available to provenance/diagnostics.

## Ventilation physical configuration

The Physical Configuration surface exposes `Heating | Cooling | Ventilation`. Ventilation owns service-appropriate sections: System, Airflow, Heat Recovery, Fans, Air Treatment and Advanced.

Persisted typed customization includes system type, airflow mode/design airflow, mechanical coverage, heat-recovery mode and temperature/moisture efficiency, fan definition mode, supply/extract SFP or pressure-rise/efficiency inputs, summer bypass, ground heat exchanger efficiencies, air-treatment mode and supply-temperature limits.

Functional-owned hygienic requirements remain read-only. Incompatible natural/mechanical/HR/fan combinations fail closed. The customization is projected into the existing H5057/RLT numerical route rather than a parallel numerical model.

## Solar geometry

- Surface tilt is resolved from the signed active-face normal. `-Z` is no longer folded to `+Z`.
- The active normal participates in the geometry/PV fingerprint.
- Downward-facing PV surfaces fail closed and require an explicit surface-normal correction.
- Opaque Table 16 geometry preparation is a separate prepared/interpolated route using only Table 16 numerical nodes. Exact-node resolution remains separate; prepared results must retain PREPARED/INTERPOLATED provenance.

## Mixed-use shared energy

Electrical and regulatory ownership are separated.

- Independent physical PV is materialized once on one building-level electrical bus after WG/NWG regulatory partition calculations.
- Building-level technical PV generation, self-consumption, export, grid import and technical CO2 are recomputed with the existing `H5050OnSiteElectricitySemantics.AllocateMonth` balance.
- Normative EEB/PEB/compliance remain partition-specific and are not silently reassigned.
- Battery capacity is retained once at building level. Dispatch is source-open, therefore no charge/discharge/loss benefit is invented.
- Legal-route mixed-use PV remains fail-closed until an explicit SolG/Komp/Opt regulatory allocation contract exists.
- Solar thermal fails closed on missing Heating/DHW service topology, not on missing WG/NWG ownership.
- CHP/fuel-cell requires explicit Heating/DHW thermal dispatch and source-backed operating/electrical-yield semantics before its electricity can be placed on the shared bus.

## Verification contract

- Phase 7.23.11 static gate: 21/21 PASS.
- Phase 7.23.10 regression gate: 13/13 PASS.
- Phase 7.23.9 regression gate: 9/9 PASS.
- Strict Grasshopper-stub monolithic build: 0 warnings / 0 errors.
- Monolithic cold-load: 2998 assembly types, 1901 source-defined types, 133 concrete GH components, 0 external IVANCALC assembly references, PriorityLoad=Proceed.

Native Windows Rhino/Grasshopper visual acceptance is outside the Linux verification environment.
