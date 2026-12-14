# WP-23 R7H6 E4D3 — fixed-runtime multicore qualification

Parent: E4D2. Linux .NET SDK 8.0.423, Grasshopper stub builds. Overall production HOLD. All builds in the reported final stages: 0 warnings/errors. Inherited topology: 457/457.

## Method

DOTNET_PROCESSOR_COUNT=4 for every worker-count comparison. Physical dispatch timing: original caller-thread profiler disabled, 3 warmups, 5 measured repetitions, 30 complete dispatches per repetition. Matrix timing: same fixture and runtime setting, 3 warmups, 5 measurements; phase counts captured in a separate fingerprint-checked observation. Process CPU time recorded on thermal timing samples; thread CPU profiling collected separately with clock_gettime(CLOCK_THREAD_CPUTIME_ID) on 64-bit Linux, Windows API implementation not natively tested. Per-body allocation counter excludes scheduler infrastructure and separately executed serial fallbacks; whole-process allocations also retained in thermal benchmark. Thread CPU and body elapsed time are different quantities; body elapsed includes scheduling/preemption. Profiles are process-local diagnostic aggregates, not concurrent-run attribution.

## Operator crossover

| Terminals | Operator | Serial ms | 2 workers ms | 4 workers ms | Pre-admission Auto ms | Final Auto ms |
|---:|---|---:|---:|---:|---:|---:|
| 8 | emitter | 66.965 | 43.248 | 35.537 | 47.748 | 48.676 |
| 8 | cooling | 32.022 | 40.219 | 30.104 | 38.717 | 69.658 |
| 16 | emitter | 140.728 | 85.071 | 54.907 | 98.623 | 88.968 |
| 16 | cooling | 129.734 | 84.623 | 76.116 | 83.888 | 85.650 |
| 32 | emitter | 298.628 | 94.675 | 116.603 | 103.265 | 119.937 |
| 32 | cooling | 107.264 | 90.553 | 129.048 | 148.903 | 159.274 |

All matched result hashes exact. Preliminary profiled sweep retained separately; it is not the timing-only result. Final policy revision raised cooling eligibility from 8 to 16 active terminals after the eight-terminal case failed to show robust parallel benefit. No physical algorithm changed between timing-only pre-admission and final builds. Heating selects two workers from eight active terminals, four from 32, subject to CPU budget and count; cooling two from 16. The policy is provisional, not a universal optimum. The final 32-terminal Auto cooling observation remains slower than the forced-serial timing; cooling performance admission is HOLD. The eight-terminal final Auto run also varies substantially from the earlier forced-serial observation despite choosing serial cooling. Raw sample variability (particularly cooling and JIT/GC) remains visible. Parallel AHU and block factorization are diagnostic-only by default pending repeatable speed evidence.

## Thermal solver and block ablation

| Fixture | 1 worker ms | 2 workers ms | 4 workers ms | Auto ms |
|---|---:|---:|---:|---:|
| grid_24 | 125.279 | 111.939 | 110.395 | 125.840 |
| grid_48 | 130.244 | 177.346 | 149.293 | 120.314 |
| pairs_64 | 178.659 | 171.972 | 173.226 | 61.581 |
| chain_128 | 310.621 | 208.782 | 303.015 | 232.862 |
| chain_256 | 480.403 | 395.267 | 326.241 | 272.405 |
| blocks_64 | 190.785 | 179.446 | 188.122 | 194.317 |

64-zone eight-zone-block fixture: 168 hours, E4D1 matched benchmark median 186.590 ms; E4D3 final Auto 186.831 ms. The block-only sweep holds RHS parallelism off, and the RHS sweep holds block parallelism off. Exact physical hashes for all comparisons. Default response selection now uses actual largest factored block size: serial below 1,024 nodes, two workers from 1,024 nodes, four from 2,048, subject to installed-control-zone and count guards. Condensation and first-law acceptance unchanged. Runtime sample variation precludes a guarantee of improvement for every topology.

## Worker phase diagnostics

| Operator | Granted workers | Batches | Items | Batch wall ms | Body elapsed sum ms | Thread CPU ms | Body allocated MiB | Peak concurrent bodies |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| ahu_coil_parallel_batch | 4 | 17 | 272 | 2.510 | 3.410 | 2.803 | 0.191 | 4 |
| ahu_pressure_parallel_batch | 4 | 4 | 128 | 6.677 | 18.722 | 18.366 | 3.138 | 4 |
| ahu_request_parallel_batch | 4 | 17 | 272 | 1.272 | 1.416 | 0.965 | 0.056 | 4 |
| ahu_steam_parallel_batch | 4 | 19 | 304 | 3.222 | 3.671 | 3.502 | 0.063 | 4 |
| cooling_control_parallel_batch | 4 | 180 | 5760 | 750.341 | 1894.882 | 1828.705 | 9.655 | 4 |
| emitter_parallel_batch | 4 | 180 | 5760 | 228.620 | 797.817 | 780.768 | 1.825 | 4 |
| heating_control_parallel_batch | 4 | 180 | 5760 | 241.098 | 813.838 | 802.876 | 3.499 | 4 |
| matrix_block_parallel_batch | 4 | 16 | 128 | 66.840 | 154.300 | 134.561 | 34.972 | 4 |
| matrix_response_parallel_batch | 4 | 8 | 2048 | 168.368 | 639.373 | 503.255 | 344.767 | 4 |

Stopwatch frequency in this Linux environment is 1 GHz (matrix evidence records frequency explicitly). Profile collection is not included in the unprofiled crossover timings. Multi-AHU steam and wet-coil integrated fingerprints match for 1/2/4 and Auto, with previous CO2 ownership correction retained. Two-hour multi-AHU fixtures include setup; no annual multi-AHU or AHU-specific robust crossover claimed.

## Targeted annual qualification

| Case | E4D2 inherited reference s | E4D3 pre-admission s | Hours | Exact export datasets |
|---|---:|---:|---:|---:|
| e2-steam | 15.789325 | 16.000730 | 9504 | 15/15 |
| e2b-changeover | 14.675135 | 12.881142 | 9504 | 15/15 |

The annual comparisons use the timing-only pre-admission source with identical thermal and AHU default policy to the final source. Final revision changes cooling worker threshold only; both annual fixtures have fewer than eight cooling terminals and cannot exercise the changed selection. Annual source is not re-executed on final binary; no fresh statistical end-to-end speedup claim. Final candidate recompilation and focused final Auto dispatch/profile/matrix tests verify policy change. Reference E4D2 evidence reused; exact hashes included.

## Limitations

Linux headless only, four runtime processors. No Windows/Rhino qualification, monolithic build, full 22-case annual campaign, or full-year >192-node integrated plant run. Thread CPU measurements are successful for all recorded Linux items; Windows implementation untested. Resource scheduler manages additional workers, not arbitrary caller threads. The operator policy is calibrated on a limited set of fixtures and hardware; no universal crossover guarantee or production admission. Complete sample distributions and all negative results retained. Final source fingerprint gate and patch reconstruction checked separately. Reproduction script syntax checked; campaign run through equivalent explicit commands.
