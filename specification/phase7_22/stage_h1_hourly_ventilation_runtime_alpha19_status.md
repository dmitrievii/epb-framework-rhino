# Phase 7.22 — Stage H1 Hourly Ventilation Runtime Control

Release: `0.7.22-alpha.19-phase7.22-stage-h1-hourly-ventilation-runtime-control+AT2025`

Status: **IMPLEMENTED / PORTABLE GATES PASS / INTERIM EAW RUNTIME POLICY**

## Purpose

Stage H1 closes the immediate hourly mechanical-ventilation runtime gap while the full EN 16798-7 / EN 16798-5-1 airflow and ventilation-energy chain is still pending. The Stage-H hourly → AT monthly systems bridge remains unchanged and available.

## Hourly ventilation runtime

Installed mechanical ventilation design airflow is no longer interpreted as a 24/7 actual airflow. For every zone and hour the executor resolves:

`qv_actual(h) = qv_design × f_runtime(h)`

The default installed-system controller is `OccupancyWithMinimum`. The runtime factor comes from the zone operating profile or, when present, the RLT `OperatingProfileId`. An authored/source-backed hygienic air-change requirement defines the minimum occupied design-flow fraction; unoccupied mechanical flow defaults to zero rather than being invented.

Supported runtime-control contracts are `Constant`, `OccupancySchedule`, and `OccupancyWithMinimum`. `Constant` is retained as an explicit engineering contract, while current EAW authored mechanical systems default to occupancy-controlled runtime.

## Independent RLT schedule

An explicit RLT `OperatingProfileId` is resolved on the same hourly chronology and overrides only ventilation runtime. It does not overwrite zone gains, occupancy evidence, or heating/cooling criteria.

## Heat recovery and bypass

Heat recovery is evaluated only when the resolved actual mechanical airflow is positive. Therefore `ALWAYS` means always during fan runtime, not 8760 hours. `AUTO_BYPASS` remains the explicit EAW free-cooling rule using previous-hour return-air temperature and current outdoor/heating/cooling criteria.

## Night ventilation

When `NightVentilationAvailable` and positive source-backed airflow/duration evidence are available, Stage H1 executes an hourly `FreeCooling` night controller. The current interim policy allocates the available daily night duration to complete hourly intervals ending at 06:00 local source time. Night flow is enabled only when the zone is unoccupied, previous-hour return air requests cooling, outdoor air is cooler than return air, and direct outdoor supply does not cross below the heating criterion. No airflow is invented when source-backed night/hygienic airflow evidence is absent.

## Provenance boundary

The runtime diagnostics explicitly mark `EAW_INTERIM_RUNTIME_CONTROLLER_NOT_EN16798_7`. This is a functional hourly engineering bridge, not a claim of full EN 16798-7 actual-airflow compliance. Full natural/hybrid airflow, CO₂/DCV, humidity-driven control, network pressure balance, and EN 16798-5-1 fan/AHU energy remain future native hourly-system work.

## Verification

- Hourly Pipeline / ventilation runtime / Annex-D regression: **PASS**.
- Stage H bridge: **19/19 PASS**.
- Stage G/G2: **50/50 PASS**.
- Stage G/G1: **51/51 PASS**.
- Stage D: **137/137 PASS**.
- Stage E: **44/44 PASS**; Stage E2 runtime **14/14 PASS**; Stage E3 **29/29 PASS**; Stage E4 **29/29 PASS**.
- Stage F/F1: **164/164 PASS**.
- Stage F/F2: **34/34 PASS**.
- Climate unification: **26/26 PASS**.
- Standard EAW / mixed-use: **32/32 PASS**.
- Phase 4.4 monthly calculation/results regression: **PASS** (`44/51` functional components; H5056/H5057/H5058=`1/1/1`).
- Strict-stub Grasshopper build: **0 warnings / 0 errors**.
- Monolithic strict-stub build: **0 warnings / 0 errors**.
- Monolithic cold-load: **PASS**; **2559 assembly types**, **126 concrete GH components**, **0 external IVANCALC assembly references**, `PriorityLoad=Proceed`.

## Verification boundary

This cumulative source release is portable-certified on Linux/.NET 8 against the Grasshopper API stubs and monolithic cold-load oracle. It does not claim the separate native Windows/Rhino 8 viewport/cold-load gate. Stage H1 is intentionally transitional until EN 16798-7 / EN 16798-5-1 become the native hourly ventilation owners.
