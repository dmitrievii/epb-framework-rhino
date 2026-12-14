# WP-23 R7H6 E4 — performance verification

Status: implemented research candidate; no production or regulatory admission. Parent E3B source gate passed before edits. Environment: Linux headless .NET SDK 8.0.423, AMD EPYC 9V74 exposed VM (5 visible CPUs, cgroup 4 CPU quota and 4 GiB memory limit). No Rhino or GPU.

## Changes

- Reuse exact existing pivoted matrix factorization for every RHS within a single trial; no cross-trial caching. Original matrix binary entrypoint retained by a forwarding overload.
- Run-local terminal-ID index; streaming SHA-256 for the accepted evidence JSON; one fresh physical reconciliation and one build of each national/reference report per export operation. No cached result validation.
- Opt-in synchronous nested wall-time and managed allocation profiler. Parent time subtracts nested children; matrix assembly, factorization, RHS solutions, thermostat, AHU, comfort, envelope, preflight, dispatch group, export and reporting are separately timed. Managed allocation traffic is not live memory. Profiling does not change evidence or model state.

## Matched annual runs

Each native case accepted 9,504 hours, including 744 initialization and 8,760 reporting hours. Timing is the existing annual fixture stopwatch, including fixture/model setup, Calculate, independent harness reconciliation/service checks and Result Export. The 454/457 inherited short checks precede the stopwatch; process-level peak working set includes them. Baseline and candidate were run in isolated processes, sequentially, and not during other timed computations. Candidate runs include profiler overhead. These are single-run observations, not confidence intervals.

| Case | Baseline s | Candidate s | Speedup | Baseline peak MiB | Candidate peak MiB | Exact archive entry parity |
|---|---:|---:|---:|---:|---:|---|
| heating | 17.217735 | 15.683023 | 1.0979 | 620.793 | 473.250 | 15/15 |
| e2-steam | 37.172975 | 35.143833 | 1.0577 | 948.129 | 771.246 | 15/15 |
| e2b-envelope | 43.249454 | 40.851617 | 1.0587 | 1681.680 | 641.543 | 15/15 |

All 45 uncompressed ZIP entries match byte-for-byte via independently reconstructed SHA-256 digests, including the physical fingerprint, ledger, thermal, calendar, signed transfers and national reporting. ZIP container metadata need not be identical. All three candidate archives passed the independent E3B reporting audit. No change in physical energy or thermal residual. Two initial measured cases (heating and steam) and matrix comparison used the initial compiled E4 candidate; the final source adds only the original-signature forwarding overload, not changes to the profiled execution path. Adaptive-envelope measurement, final inherited coupled test, legacy binary compatibility and independent regression builds use final source. Earlier annual cases were not rerun after this forwarding-overload addition.

## Exclusive profile

Seconds by exclusive leaf/remainder phase; sum covers measured synchronous phases, not the entire harness. Full call counts, inclusive/exclusive times, allocations and unprofiled remainder in comparison.json.

### heating
Profiled 15.565025 s; unprofiled 0.117998 s.

| Phase | Calls | Exclusive s | Exclusive allocated MB |
|---|---:|---:|---:|
| plant_dispatch_storage_distribution | 74836 | 10.694193 | 2452.464 |
| thermal_matrix_and_iterations | 1 | 1.059603 | 1295.219 |
| accepted_fingerprint | 3 | 0.707417 | 26.010 |
| zip_serialization_compression_io | 1 | 0.649285 | 120.620 |
| matrix_rhs_solve | 449016 | 0.407450 | 179.606 |
| matrix_factorization | 74836 | 0.315993 | 598.688 |
| preflight | 1 | 0.298189 | 97.827 |
| accepted_ledger_and_plant_commit | 9504 | 0.263332 | 149.625 |
| native_calculate_other | 1 | 0.261357 | 64.503 |
| export_reconcile | 2 | 0.233066 | 52.910 |
| snapshot_binding | 4 | 0.195034 | 46.154 |
| plant_trial_materialization_and_feedback | 74836 | 0.166830 | 127.521 |
| matrix_assembly | 74836 | 0.120908 | 0.000 |
| thermal_materialization | 1 | 0.061535 | 10.456 |
| epb_model | 1 | 0.053724 | 19.794 |
| coupled_setup_and_final_reconciliation | 1 | 0.036962 | 7.682 |
| austrian_reference | 1 | 0.022250 | 3.545 |
| thermostat_active_set | 74836 | 0.014825 | 0.000 |
| national_contract | 1 | 0.003049 | 0.409 |
| export_operation | 1 | 0.000025 | 0.002 |

### e2-steam
Profiled 34.928876 s; unprofiled 0.214957 s.

| Phase | Calls | Exclusive s | Exclusive allocated MB |
|---|---:|---:|---:|
| plant_dispatch_storage_distribution | 77041 | 22.182278 | 2665.393 |
| ahu_treatment_apply | 77041 | 3.809399 | 4417.041 |
| thermal_matrix_and_iterations | 1 | 1.353502 | 1348.891 |
| native_calculate_other | 1 | 1.335738 | 287.362 |
| zip_serialization_compression_io | 1 | 1.016421 | 254.231 |
| accepted_fingerprint | 3 | 0.773547 | 27.606 |
| preflight | 1 | 0.751819 | 232.889 |
| ahu_preview | 9504 | 0.686990 | 636.935 |
| ahu_commit | 9504 | 0.452751 | 177.029 |
| matrix_rhs_solve | 462246 | 0.388272 | 184.898 |
| accepted_ledger_and_plant_commit | 9504 | 0.350484 | 154.013 |
| coupled_setup_and_final_reconciliation | 1 | 0.347378 | 99.142 |
| matrix_factorization | 77041 | 0.284289 | 616.328 |
| export_reconcile | 2 | 0.241264 | 67.803 |
| plant_trial_materialization_and_feedback | 77041 | 0.237750 | 151.001 |
| matrix_assembly | 77041 | 0.225690 | 0.000 |
| snapshot_binding | 4 | 0.142281 | 44.637 |
| austrian_reference | 1 | 0.098715 | 9.232 |
| thermal_materialization | 1 | 0.091792 | 10.456 |
| epb_model | 1 | 0.062274 | 19.388 |
| ahu_treatment_request | 77041 | 0.054777 | 26.502 |
| thermostat_active_set | 77041 | 0.038287 | 0.000 |
| national_contract | 1 | 0.003162 | 0.409 |
| export_operation | 1 | 0.000017 | 0.001 |

### e2b-envelope
Profiled 40.706160 s; unprofiled 0.145457 s.

| Phase | Calls | Exclusive s | Exclusive allocated MB |
|---|---:|---:|---:|
| plant_dispatch_storage_distribution | 70657 | 32.266556 | 3750.031 |
| thermal_matrix_and_iterations | 1 | 1.355699 | 1351.924 |
| zip_serialization_compression_io | 1 | 1.329189 | 339.695 |
| accepted_fingerprint | 3 | 1.258307 | 35.590 |
| preflight | 1 | 0.641459 | 183.653 |
| accepted_ledger_and_plant_commit | 9504 | 0.458384 | 223.444 |
| matrix_factorization | 80161 | 0.451507 | 759.926 |
| matrix_rhs_solve | 433446 | 0.442763 | 187.249 |
| native_calculate_other | 1 | 0.378800 | 133.648 |
| lighting_prepare | 2 | 0.339831 | 116.564 |
| envelope_and_daylight_control | 9504 | 0.290506 | 178.337 |
| coupled_setup_and_final_reconciliation | 1 | 0.280356 | 71.156 |
| export_reconcile | 2 | 0.263056 | 59.596 |
| matrix_assembly | 80161 | 0.223611 | 20.914 |
| plant_trial_materialization_and_feedback | 70657 | 0.196037 | 134.531 |
| snapshot_binding | 4 | 0.162994 | 46.310 |
| comfort_assessment | 9504 | 0.108766 | 15.855 |
| austrian_reference | 1 | 0.101090 | 7.970 |
| thermal_materialization | 1 | 0.063082 | 11.284 |
| epb_model | 1 | 0.032485 | 19.818 |
| envelope_commit | 9504 | 0.031557 | 5.999 |
| thermostat_active_set | 70657 | 0.017862 | 0.000 |
| comfort_control | 9504 | 0.009074 | 5.626 |
| national_contract | 1 | 0.003174 | 0.409 |
| export_operation | 1 | 0.000014 | 0.001 |

## Isolated matrix scaling

Same standalone test source compiled against explicit E3B/E4 DLLs. Separate process per size; two-hour warmup, three 168-hour measured repetitions, forced GC before each; time and allocation medians. Identical input and SHA-256 result per repetition and across versions. No full plant or AHU; physically coupled pairs, not a general fully connected building. Short timings are noisy and no statistical speedup claims for 2–8 zones.

| Zones | Baseline median s | E4 median s | Baseline allocated MB | E4 allocated MB | Residual J | Status |
|---|---:|---:|---:|---:|---:|---|
| 2 | 0.011918 | 0.010698 | 5.002 | 3.449 | 1.0943e-07 | exact parity |
| 4 | 0.051734 | 0.044322 | 21.790 | 9.345 | 3.2837e-07 | exact parity |
| 8 | 0.105005 | 0.105865 | 130.236 | 30.754 | 1.3985e-06 | exact parity |
| 16 | 0.413912 | 0.301757 | 906.769 | 110.729 | 4.1357e-06 | exact parity |
| 24 | — | — | — | — | — | WP05-R3-HOLD: matrix 204 nodes exceeds qualified dense limit 192 |
| 32 | — | — | — | — | — | WP05-R3-HOLD: matrix 272 nodes exceeds qualified dense limit 192 |

The 192-node dense admission cap is unchanged. No full building scalability claim beyond the tested two-zone native annual and 16-zone isolated matrix cases. Original baseline-compiled 2-zone matrix consumer was executed with the final candidate ISO 52016 DLL; it returned the identical result digest, proving method signature compatibility for this caller.

## Verification

- Both ordinary stub source builds: 0 warnings, 0 errors. Final topology: 457/457 PASS, including 3 new checks (canonical hash parity with escaping/named floats, exclusive timing accounting, one fresh dry-run export reconciliation). Native annual export call counts independently checked: one export operation, two reconciliation calls total (one explicit harness audit, one export); accepted fingerprint three times (creation + each reconciliation).
- Three native matched annual comparisons and three independent national archive audits PASS. Four admitted isolated matrix sizes exact result parity; two larger sizes expected HOLD.
- WP05 R5 matrix: 63/63 PASS. WP05 R6 NativeControls: 9,504 hours PASS including dynamic lighting and blind operation. WP05 R6 ISO7730/J2: 8,760 reporting plus 744 preparatory hours PASS. All three independent regression processes returned 0.
- Reproduction runner and audit scripts syntax-checked; actual benchmark executed using explicit isolated invocations, not an additional run of the combined runner.

## Limitations and further work

Plant dispatch/storage/distribution aggregate is the primary measured bottleneck (69% heating, 64% steam, 79% envelope of profiled time). Need further exclusive attribution to terminal emitter operating-point solve, static contract revalidation, generation dispatcher, hydraulic, storage and coupled-trial object lifetime. AHU treatment has substantial managed allocation traffic. Full annual trial/receipt retention remains unchanged; no lossy evidence reduction. Sparse/block matrix and fully coupled multizone >192 nodes are not admitted. Need multi-run annual benchmarking across larger systems and hardware, thermal topology/scalability, native Rhino/Windows and monolithic builds. Broader independent regression suites and all 22 annual cases were not rerun. National source requirements and prior physical restrictions unchanged. E4 is a research candidate, not production promotion.
