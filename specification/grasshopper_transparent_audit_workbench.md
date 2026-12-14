# Grasshopper production/report contract — v0.5.0-beta.1

## Scope

This contract defines the public Rhino 8 / Grasshopper adapter for the OIB-Richtlinie 6:2025 / B 8110 demand layer.

## Principles

1. Normative equations live in the Rhino-independent core; GH does not duplicate them.
2. Component connections transport typed C# objects, not JSON strings.
3. User inputs represent physical/normative choices, not implementation/audit policies.
4. Normative defaults are selected through named dependent catalogues; raw coefficients are exposed only for explicit declared/validation paths.
5. Each input component emits a readable `Report` explaining resolved numeric values and source.
6. `EAW B8110 Complete Calculation` exposes Project, Thermal Bridge Method and Run only.
7. One `EAW Report` component replaces the former public stage-by-stage Audit palette.
8. OIB-Richtlinie 6:2025 is fixed as the project legal/calculation edition.

## Public categories

- `EAW Input`: Zone, Location, Ventilation, Lighting, DHW Recoverable, Opaque, Window, Thermal Bridge, Project, Complete Calculation.
- `EAW`: Report.

## Validation contract

B 8110-6-2 fixtures remain immutable oracle data. Grasshopper validation input tables are generated mechanically from the materialized execution projects and stored under `validation/grasshopper-v0.5.0-beta.1/`.

## Compatibility

Legacy helper components may remain hidden to avoid GUID/schema breakage, but are not part of the production palette.
