# WP-23 R7H6 E4D1 — verification

Parent: E4C3. Ordinary Linux .NET 8.0.423 Grasshopper-stub source candidate. Production admission HOLD.

## Architecture and invariants

The admitted Stage J2 route explicitly holds the pressure-network source frame and previous accepted air temperature fixed for the coupled hour. The EN16798-7 SolveHour operation is independent of supply temperature until sensible projection. Preview solves the airflow per zone once each hour; treatment Apply calls the original sensible projection with the same airflow receipts and current supply temperature. Vapor transport is recalculated each trial. Reuse of dew point requires identical raw humidity bits during the same hour; previous humidity and atmospheric pressure are fixed for the hour. Static water-side IDs, coil order, steam/coil ownership are prepared from private roster copies. No cross-hour treatment result cache; no bypass of water-side peak checks, capacity constraints, controller convergence, energy or mass closure. Public SolveHour continues to calculate and validate the network. ReprojectFixedAirflow is explicitly for an already admitted fixed flow and requires the caller to retain the same frame/climate/previous accepted zone temperature.

Adaptive thermal entry point parallelizes independent response RHS only for at least 16 zones and nodes × zones ≥8192, with degree bounded by runtime processor count and zone count. Each row is independently assigned; scratch is worker-local; numeric factors/geometry read-only; responses published after join. No changes to the original active-set or Picard order, shared dispatch, AHU controller or accepted ledger assembly. No profiling callback on worker threads: caller-thread profiling includes parallel batch wall time but not all worker allocation traffic. Benchmark allocation measures process-wide GC bytes. No system-wide arbitration across concurrent runs, no parallel AHU/terminal dispatch, no changed resource limits.

## Isolated fixed-airflow test

1320 byte-identical full serialized outcomes (120 source frames × 11 supply temperatures), invalid temperature rejected. Frames include leakage, wind, windows, imbalanced supply/extract, different outdoor and room temperatures and cp. The optimized benchmark includes one necessary pressure solve per frame. Five measured repetitions after warmup.

Median seconds: 0.087332900 → 0.009280700; ratio 9.410. Process allocated bytes: 35966744 → 3934936.

## Thermal processor-budget test

Same compiled candidate and physical fixture across 1/2/4 processors exposed to the runtime via DOTNET_PROCESSOR_COUNT, one warmup and five measured repetitions each. These timings include runtime/GC/scheduling effects, not a pure thread-count ablation. Thermal/thermostat only. All 21 runs pass and fingerprints match within each physical fixture. The 4-zone and 24-zone fingerprints also match the stored E4C3 results with identical fixture inputs.

| Fixture | Nodes | Hours | 1 CPU s | 2 CPU s | 4 CPU s | 1/4 ratio | Result SHA-256 |
|---|---:|---:|---:|---:|---:|---:|---|
| chain_4 | 47 | 168 | 0.013460 | 0.013773 | 0.012126 | 1.110 | `21605539BBAA19A8158B828104C89C6D188EA6EEEEB9F038346B15743173C16D` |
| grid_24 | 382 | 168 | 0.377445 | 0.253975 | 0.253501 | 1.489 | `DA2B2EDD38CC08DA8AEEDF2A9527DEBCBE6859631A4D7C5A44E4EDC98F4C01A5` |
| grid_48 | 794 | 168 | 1.125693 | 0.328913 | 0.437922 | 2.571 | `1E602771E29E888B86C6E3A600FD63618694D0A8D33F27807D364D7F556897CB` |
| pairs_64 | 672 | 168 | 0.696829 | 0.187322 | 0.152937 | 4.556 | `384FBD2E3CB294FB14D3E53DB90BA04BF2AC895194E09D27AF3D1230DE2CE838` |
| chain_128 | 1659 | 168 | 1.592146 | 0.737797 | 0.640805 | 2.485 | `E300BEFE23834318987A407BD8430C0502419971EA9950485FB6CE969DF9E98B` |
| grid_200 | 3455 | 48 | 1.857288 | 0.782520 | 0.657855 | 2.823 | `79E74D86FFBE35413D4EFCA95E41C54FFED883F7FFD89D90D37706CB3845E6C1` |
| chain_256 | 3323 | 48 | 1.404481 | 0.689675 | 0.511415 | 2.746 | `CCC55BA8B9EC524759AD711C6B77D357813EB0901B9E3F7334EC36B213BD3C1E` |

The 48-zone case is faster with two processors than four, so the scheduler is not universally optimal. All previous tolerance and resource gates remain unchanged.

## Integrated annual physical runs

Fresh paired runs using frozen independently compiled E4C3 and E4D1 binaries, 744 initialization and 8760 reporting hours each. Single observations; no statistical end-to-end speed claim. The AHU treatment phase is inclusive (candidate adds the nested fixed-flow projection); its allocation sums exclusive parent and child allocations.

| Case | E4C3 s | E4D1 s | AHU apply old s | AHU apply new s | AHU apply old MiB | AHU apply new MiB | Export parity |
|---|---:|---:|---:|---:|---:|---:|---:|
| e2b-buffer-coil | 44.396130 | 41.555511 | 4.867687 | 1.459360 | 4945.117 | 871.306 | 15/15 |
| e2-steam | 19.360385 | 15.196293 | 3.931485 | 0.775286 | 4212.369 | 464.957 | 15/15 |
| e2b-changeover | 16.411043 | 13.939593 | 4.335258 | 1.071735 | 4775.212 | 708.458 | 15/15 |

All summary quantities except timing and process working set match exactly; all 45 datasets byte-identical. Full accepted thermal/energy/ledger fingerprints therefore unchanged. Integrated annual fixtures are two-zone tests and do not activate multicore matrix scheduling.

## Integrated 24-zone processor-budget test

24-hour connected grid, one installed actual heating terminal, generator and distribution circuit, 23 free-floating zones, no AHU; coupled physical plant and accepted ledger exercised (not full-year or Grasshopper native Calculate/export). Compiled candidate production source unchanged; opt-in test harness added after main annual measurements. All 3 processor budgets pass and thermal, plant and ledger SHA-256 are identical.

Nodes 382, hours 24, carrier 3.01334943465 kWh, heat 10.5078065438 kWh, thermal residual 5.41163445e-07 J, ledger residual 6.10622664e-16 kWh.

## Remaining limitations

No complete 22-case annual campaign, monolithic compilation, native Windows/Rhino verification or annual integrated plant execution above 192 nodes. No global hardware contention arbitration or optimum worker count qualification. No added parallel AHU or emitter operators; shared storage/plant and ledger posting intentionally serial. Production HOLD. The final candidate source incorporates the same three production files compiled for the annual qualification; the extra integrated test harness is separately compiled. Initial parallel MSBuild emitted a transient file-copy retry warning; subsequent single-worker build passed 0 warnings/errors.
