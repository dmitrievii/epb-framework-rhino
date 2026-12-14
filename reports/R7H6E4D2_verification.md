# WP-23 R7H6 E4D2 — scientific verification

Parent: E4D1 candidate. Production HOLD. Linux .NET SDK 8.0.423, Grasshopper stubs. Final release and benchmark build: 0 warnings/errors. Inherited topology: 457/457.

## Implementation and admission

Shared process-local additional-worker budget; nonblocking reservation, deterministic indexed results, nested admission rejected, serial fallback under contention. The worker budget does not include caller threads not owned by the scheduler or other software. Tested cancellation is pre-cancelled scheduler admission; matrix uses run token, physical operator APIs without token retain cancellation at enclosing calculation boundaries. Exception order for independent failures is deterministic by index; invalid inputs spanning separate validation/evaluation stages may report a different first diagnostic, without committing results.

Heating emitter operating points, heating and cooling circuit control, independent AHU pressure frames, treatment requests, non-reheat coil thermodynamics and steam states are parallel candidates. Header reconciliation, plant/storage competition, per-AHU reheat dependency, Stage J2 controller updates and ledger posting stay serial. A multi-AHU test exposed an inherited Stage J2 ownership failure: the complete building CO2 dictionary was passed to the per-AHU Stage I solver. The fixed path supplies the previous accepted concentrations only for the owning AHU. No equation or tolerance changed; the prior failure is intentionally not parity.

Natural sparse independent-block factorization is admitted only if at least two blocks have >=64 nodes, the sum of squared dimensions is within the inherited 2,000,000-entry ceiling, and cubic-work heuristic/worker budget admits it. Tiny blocks and condensed factorization remain serial. Thermal response scheduling requires >=16 zones and >=4 installed-control zones, uses a nodes × zones work estimate, caps <64 zones at two workers, and preserves all response rows. No change in matrix factor pivot order, topology or accepted first-law gate.

## Scheduler and integrated physical operators

1/2/4 runtime processors (DOTNET_PROCESSOR_COUNT; not a fixed-runtime thread-only ablation). Same final binary; five measured dispatch repetitions after warmup, 30 calls per repetition; 32 terminals in 32 circuits. All complete result digests match. Scheduler contention/nesting/indexed failure tests exercised for 2/4 processors and pre-cancellation for all.

| Operator | 1 CPU s | 2 CPU s | 4 CPU s | Best 1/n ratio | SHA-256 |
|---|---:|---:|---:|---:|---|
| emitter | 0.268828 | 0.168612 | 0.104352 | 2.576 | `243D2539707D64759C95D0D11B60F8AF495CCF025D8643ED471C6CD90F1FDF92` |
| cooling | 0.251778 | 0.100474 | 0.117566 | 2.506 | `BABB90793CB82964441E1B4D9DB75B923E4C741B57E570100EE63DB99EDF5C7A` |

Integrated independent-AHU fixtures: 16 AHUs, 32 zones, 16 physical shared walls, two accepted hours, complete CO2 and humidity state continuity. Separate steam and wet-cooling configurations. Same final assembly. Single end-to-end observations include construction of the annual controller source data. All thermal, AHU, ledger and (wet case) coil-water result SHA-256 match across 1/2/4 processors. No direct multi-AHU baseline parity because the inherited ownership bug prevents acceptance.

| Case | 1 CPU s | 2 CPU s | 4 CPU s | Purchased electricity kWh | Water/condensate kg |
|---|---:|---:|---:|---:|---:|
| ahu | 0.757099 | 0.896723 | 0.755233 | 7.31883006401 | 8.71031400984 |
| wet | 0.876289 | 0.813951 | 0.920731 | 23.9575841332 | 50.3065059955 |

All 2/4 processor runs exercise the admitted parallel pressure and steam or coil operators. The wet case includes 17 request and treatment batches, with serial posting after join. The steam case includes 19 parallel steam batches. The earlier preliminary heating/steam comparisons are retained separately and should not substitute for final-build timing.

## Matrix processor-budget qualification

Same physical matrix benchmark harness built against frozen E4D1 and E4D2 DLLs, baseline 4 processors, candidate 1/2/4 processors. Three measured repetitions following warmup. All 28 runs pass; per-fixture result SHA-256 identical. The runtime processor setting also affects GC/runtime behavior; timing ratios are not pure parallel efficiency. Thermal/thermostat calculation only.

| Fixture | Nodes | Hours | E4D1 4 CPU s | E4D2 1 CPU s | E4D2 2 CPU s | E4D2 4 CPU s |
|---|---:|---:|---:|---:|---:|---:|
| chain_4 | 47 | 168 | 0.013455 | 0.013010 | 0.012711 | 0.012003 |
| grid_24 | 382 | 168 | 0.406552 | 0.364995 | 0.389674 | 0.417804 |
| grid_48 | 794 | 168 | 0.431032 | 0.901260 | 0.341757 | 0.443458 |
| pairs_64 | 672 | 168 | 0.242800 | 0.593302 | 0.154946 | 0.252482 |
| blocks_64 | 792 | 168 | 0.282161 | 0.896939 | 0.344481 | 0.392029 |
| chain_128 | 1659 | 168 | 0.665151 | 2.329910 | 0.741996 | 0.681328 |
| chain_256 | 3323 | 48 | 0.660869 | 1.941559 | 0.802733 | 0.680989 |

The first increment scheduled tiny block factorization and regressed; final scheduling keeps pairs serial. The 8-zone-block fixture activates 56 factorization batches at 2/4 CPUs with exact parity, but still regresses against E4D1 at matched 4 CPUs. The thermal-block path is not performance-admitted. Selection thresholds remain heuristic. No universal runtime improvement is established.

## Integrated 24-zone plant and ledger

24 accepted hours, connected 382-node grid with one installed emitter and 23 free-floating zones. The new lightly-controlled model guard chooses serial response assembly at both 1 and 4 runtime processors. Full thermal, plant and ledger hashes match.

1/4 CPU seconds: 0.348545 / 0.365903; thermal residual 5.41163445e-07 J; ledger residual 6.10622664e-16 kWh.

## Matched annual physical-system qualification

Independently compiled frozen E4D1 vs final E4D2 with four runtime processors. Two-zone native annual fixtures: 744 initialization + 8,760 reporting hours each. Single observations; no statistically qualified annual runtime speedup. All summary values except runtime and peak working set match exactly; all 45 exported datasets byte-identical. These small annual fixtures do not activate the new parallel scheduling.

| Case | E4D1 s | E4D2 s | E4D1 peak MiB | E4D2 peak MiB | Carrier kWh | Export parity |
|---|---:|---:|---:|---:|---:|---:|
| e2-steam | 16.333409 | 15.789325 | 781.535 | 776.480 | 2727.82695735 | 15/15 |
| e2b-changeover | 13.367554 | 14.675135 | 783.082 | 785.059 | 6318.86658897 | 15/15 |
| e2b-buffer-coil | 40.331907 | 42.245517 | 953.438 | 946.953 | 1521.04600499 | 15/15 |

## Limitations and outstanding work

Full 22-case annual campaign, monolithic build, native Windows/Rhino qualification and full-year >192-node integrated physical plant calculation not performed. Multi-AHU qualification is two hours, no cross-AHU moisture/CO2 transport extension. No parallelization of shared generators/storage, mutable AHU fan-network/controller solves, or reheat dependency; cooling parallelism is at independent-circuit preparation level and residual intra-circuit calculations remain serial. No parallel condensed factorization. Physical operator cancellation at outer boundaries as before. Caller-thread profiler includes batch wall time but does not capture all worker allocations or CPU time. No guarantee of a globally optimal scheduler or global caller-thread arbitration; resource limits unchanged. Independent thermal-block performance is still HOLD. The bundled reproducibility script has been syntax-checked; the reported campaign used equivalent direct build/run commands, not a separate end-to-end execution of the bundled script. This release is a candidate, not a production admission.
