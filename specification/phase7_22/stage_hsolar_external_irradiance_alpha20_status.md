# Phase 7.22 — Stage H-SOLAR External Irradiance Exchange

Release: `0.7.22-alpha.20-phase7.22-stage-hsolar-external-irradiance-exchange+AT2025`

Status: **IMPLEMENTED / PORTABLE GATES PASS / EXTERNAL SOLVER DECOUPLED**

## Purpose
Adds a solver-neutral external raytracing route for incident short-wave irradiation without integrating or referencing the external SolarRadiation assembly. The EPB package exports stable target geometry/identity, imports manifest-mapped hourly irradiation, and feeds it to the existing ISO 52016 hourly thermal balance while preserving downstream ownership of opaque solar absorptance, window g-values, ISO 52022 product state and ISO 52016-3 control.

## Public Grasshopper additions
- `Solar Geometry Exchange`: exports deterministic outdoor targets, fixed/context shading geometry and a typed identity manifest.
- `Solar Irradiation`: selects `ISO 52010` or `External Raytracing`, validates/imports the external result and emits a typed irradiation selection for `Calculate`.

## External-raytracing contract
- Stable `SurfaceElementId` ownership for opaque exterior elements and openings.
- `TargetIndex -> SurfaceElementId` manifest; no dependency on raytracer assembly types.
- Hourly Total/Direct/Diffuse/Reflected import; Wh/m²-per-interval is converted using the actual interval duration.
- Fixed geometric shading is owned by raytracing and is never multiplied a second time in ISO 52016.
- Operable solar protection remains owned by ISO 52022 / ISO 52016-3 and is not exported as fixed context.
- Gross host + opening targets reconstruct net opaque irradiation by area/energy balance, avoiding fragile Brep boolean subtraction.
- Model, geometry, target count/order, area closure, climate/time basis, finite values and required surface-series are fail-closed.
- Legacy pre-SurfaceElement topology remains available only for the internal ISO 52010 route; External Raytracing rejects it fail-closed.

## Verification
- External Solar Exchange regression: **5/5 PASS**.
- Full Phase 7.22 Hourly Pipeline including external solar and legacy fallback: **PASS**.
- Stage H hourly -> AT monthly bridge: **19/19 PASS**.
- BuildingIntegration Release build: **0 warnings / 0 errors**.
- Strict-stub Grasshopper build: **0 warnings / 0 errors**.
- Monolithic strict-stub assembly census: **2591 assembly types / 128 concrete GH components**.
- Native Windows/Rhino 8 viewport/cold-load remains a separate platform gate and is not claimed by this portable source package.
