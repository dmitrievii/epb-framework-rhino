# Phase 7.22 — Stage H Hourly → AT Monthly Systems Bridge

Release: `0.7.22-alpha.18-phase7.22-stage-h-hourly-at-monthly-bridge+AT2025`

Status: **IMPLEMENTED / PORTABLE GATES PASS / TEMPORARY NON-CERTIFYING BRIDGE**

## Purpose

Stage H makes the cumulative calculation workflow operational for both current time bases while the native hourly EPB systems chain is still being integrated.

- Native `AT2025` monthly calculations remain unchanged and continue through the Austrian monthly building/system route.
- Generic `ISO 52016` hourly calculations now aggregate the calculated hourly heating/cooling energy need to calendar months and pass those 12 monthly needs into the existing Austrian H5056/H5057/H5058/H5059/H5050 downstream system route.

The bridge is deliberately marked temporary and non-certifying. It is not described as an hourly implementation of H5056/H5057/H5058.

## Calculation paths

### Native AT monthly

`AT climate -> Austrian monthly building need -> H5056/H5057/H5058/H5059 -> H5050`

No Stage-H demand or climate override is present in this route.

### Hourly temporary bridge

`EPW -> ISO 52010 -> ISO 52016 hourly -> hourly QH/QC -> calendar-month aggregation -> temporary AT monthly system bridge -> H5056/H5057/H5058/H5059 -> H5050`

The bridge replaces only the monthly heating and cooling energy-need quantities used by the downstream system calculation. Austrian monthly building-physics execution is retained as an auxiliary spine for monthly state/evidence required by existing H505x implementations; it is not allowed to overwrite the aggregated ISO 52016 QH/QC values.

## Climate bridge

Hourly EPW data are aggregated to a 12-month calculation climate for the downstream monthly system route:

- monthly mean dry-bulb temperature;
- monthly global horizontal irradiation;
- monthly incident irradiation planes through the existing ISO 52010 owner;
- monthly daily and monthly temperature-amplitude evidence derived from the same EPW chronology where current H5056 generator logic requires it.

For the temporary bridge, H5050 `ReferenceClimate` and `SiteClimate` scenario labels use the same EPW-derived bridge climate. No cadastral/reference climate is invented from EPW data.

## H5050 handling

For real/reference and real/site H5050 states, the Stage-H monthly QH/QC override is preserved. Reference-ventilation and allowable benchmark states remain native Austrian monthly benchmark calculations.

A bridge-only H5050 Eq.(10) numerical convergence tolerance is used for the non-certifying bridge (`160` iterations, relative `1e-6`, absolute `1e-4`). The native monthly route retains its previous strict convergence gate (`100`, `1e-9`, `1e-8`). This affects only numerical closure of the temporary H5050 benchmark iteration and never changes the hourly ISO 52016 QH/QC series.

## Provenance / compliance safeguards

Bridge results are explicitly marked:

- `ProfileId = ISO52016-HOURLY-TO-AT2025-MONTHLY-SYSTEMS-BRIDGE-v1`;
- source module `StageH-HourlyToATMonthlyBridge`;
- `ClosureLevel = TemporaryBridge`;
- closure status `OperationalTemporaryBridge`;
- `IsComplete = false`;
- `AutomaticCompliance = false`.

This prevents a temporary bridge result from masquerading as an Austrian monthly building-demand certificate or as a native hourly H505x result.

## System/zone ownership

The bridge requires typed `EawBuildingSystems` so the downstream Austrian system materializer can reuse the authored heating, cooling, RLT, lighting, DHW and renewable definitions. Stable zone/boundary/opening IDs, mixed-use partitions and Stage-G envelope overrides remain preserved. A direct hourly-system ownership set without typed authored systems continues to produce the hourly M2 result but does not falsely enter the AT downstream bridge.

## Verification

- Stage H end-to-end acceptance: **19/19 PASS**.
- Stage G/G2 regression: **50/50 PASS**.
- Stage G/G1 regression: **51/51 PASS**.
- Stage D regression: **137/137 PASS**.
- Stage E regressions: **44/44, 29/29, 29/29 PASS**.
- Stage F/F1 regression: **164/164 PASS**.
- Stage F/F2 regression: **34/34 PASS**.
- Climate unification regression: **26/26 PASS**.
- Standard EAW / mixed-use regression: **32/32 PASS**.
- Phase 4.4 monthly calculation/results regression: **PASS** (`44/51` functional components; H5056/H5057/H5058 = `1/1/1`).
- Resolved Model / Hourly Pipeline regression: **PASS**.
- Strict-stub Grasshopper build: **0 warnings / 0 errors**.
- Monolithic strict-stub build: **0 warnings / 0 errors**.
- Monolithic cold-load: **PASS**; **2554 assembly types**, **126 concrete GH components**, **0 external IVANCALC assembly references**, `PriorityLoad=Proceed`.

## Verification boundary

This cumulative source release is certified against the Linux/.NET 8 portable Grasshopper API-stub build and monolithic cold-load oracle. The separate native Windows/Rhino 8 GHA build/cold-load and direct non-baked viewport-picking gate are not claimed by this portable package.

The bridge is intentionally transitional. The future target remains one native hourly systems model in which monthly evaluation is an aggregation/special case rather than a separate physical systems engine.
