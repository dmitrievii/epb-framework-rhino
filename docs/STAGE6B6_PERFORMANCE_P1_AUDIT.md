# Stage 6B.6 performance P1 — fixed-matrix reuse and measured profiler

## User benchmark (external, Rhino 8, 60-storey building)

- AT Profile + AT normative climate, monthly: 0.032 s
- AT Profile + EPW, monthly: 6 s
- ISO 13790 hourly legacy: 9.9 s
- ISO 52016-1 hourly: 72 s
- SIA 2024 Profile + EPW, MONTHLY-selected: 72 s

These are supplied user measurements, not reproduced by this development package. BuildingCreator describes 60 zones, 1,752 surface elements, 1,508 openings, 57,745 cached curved cells, and 59 interstorey pairs. BC time 11.104 s is a distinct component time, not part of the quoted Calculate timings unless Grasshopper upstream recomputation is triggered.

## Source audit

The SIA 2024 + EPW MONTHLY route runs the complete ISO 52016 hourly engine, then sums results into calendar months. It is NOT the same underlying thermal method as AT-native monthly B 8110-6-1. Hence its 72 s versus the ISO 52016 hourly route 72 s is expected from code-path identity; optimizing a monthly aggregation alone will not remove the hourly time loop.

The hourly executor iterates over 60 zones and each EPW timestep, creating one-step boundary inputs and calling the ISO 52016 solver for each zone-hour. Each solver call previously constructed the same matrix for provisional, free-floating, heating/cooling trial and final loads. Only the thermal load differs, and it changes the RHS, not the matrix, for a fixed hourly model. The solver refactorized the matrix each time.

## Optimizations

1. In the fixed-coefficient case (no interactive simple/detailed window or internal-gain controller and no scheduled detailed window properties), factorize the matrix ONCE per hourly solver invocation; replay the exact original Gaussian pivot/elimination sequence for each RHS. Never reuse between hours; hourly ventilation and time-step duration change the coefficients.
2. Reuse the existing provisional state as free-floating for static input (no intervening controller changes).
3. Reuse the free-floating solution for a zero-HVAC-load final state, which is mathematically identical.
4. ISO 13790: move a window-ID lookup out of the hourly solar-protection loop; maintain the original order of controls and irradiance evaluation.
5. Add concise `EAW-PERF-52016`, `EAW-PERF-SIA-MONTHLY`, and `EAW-PERF-13790` diagnostics exposing materialization, thermal solve, and downstream-to-diagnostics elapsed milliseconds. Performance metadata is observational and does not change outputs.

No heat-transfer equation, system-energy posting, H505x factor, numerical tolerance, or Grasshopper public component identity was changed. Dynamic/adaptive/detailed states retain the original factorization path.

## Independent Linux .NET 8 verification

- ISO 52016 regression: 60 PASS (52 existing + 8 original-baseline frozen H/C checks across heating, cooling, free and mixed operation)
- ISO 13790 regression: 120 PASS
- Stage-H integration: 114 PASS
- Stage 6B.6 source allocation: 30 PASS
- Strict monolithic stub build: zero errors, zero warnings
- Frozen performance P1 census: 2,168 source-defined types, 133 GH components, zero external IVANCALC assembly references, `PriorityLoad: Proceed`. Prior Stage 6B.6 census kept unchanged.
- Original-versus-optimized 48-hour fixtures: identical SHA-256 hashes of hourly signed loads, air/operative/radiant temperatures, solar gains and final state for heating, cooling, free-floating and mixed conditions.

### Controlled microbenchmark

Environment: Linux .NET SDK 8.0.423; 20 thermal elements (12 opaque, 8 transparent), 24 hourly steps, 120 repeated calculations, fixed static conditions, same input and hardware.

- Unmodified solver: 678.21 ms
- Optimized solver: 401.35 ms
- Reduction: 40.8% (1.69x speed), measured on that fixture only.
- Annual heating checksum: 3727.1255373675413 kWh across 120 runs in BOTH versions.

Microbenchmark performance is not transferable directly to the user's 60-zone Rhino model: that also includes 8,760-hour EPW preparation, SIA profile resolution, interzone coupling, system projections, and Grasshopper overhead.

## Further work after Windows measurement

1. Compare the three new EAW-PERF markers with wall-clock Calculate times. If `materialize` dominates, prioritize ISO 52010 and unique façade-orientation preprocessing. If `thermal-solver` dominates, profile the repeated one-hour boundary allocations, sparse couplings and matrix dimension by zone. If downstream dominates, inspect EN 15316 loops and trace creation.
2. Validate `Run` times with identical warm/cold caches and identical model settings. Do not conflate BuildingCreator's ~11-second geometry generation with Calculate unless it is rerun.
3. Implement optional per-zone throughput trace and allocation count only after the initial profile; avoid verbose per-window/per-hour diagnostics.
4. Do not substitute a true SIA monthly solver without an explicitly defined and audited normative calculation method.

## Limitations

Native Windows/Rhino 8 execution and actual 60-zone timing are pending. The high-DPI and Construction Rose corrections, GHA scripts and all generation physics from the prior clean development baseline remain intact.
