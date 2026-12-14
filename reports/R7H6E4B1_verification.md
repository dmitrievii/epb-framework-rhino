# WP-23 R7H6 E4B1 — targeted scientific verification

Parent: E4 supplied source archive, source gate verified. SDK 8.0.423 Linux x64; Grasshopper API stubs; actual independently built production assemblies. Research-only.

## Annual matched cases

| Case | E4 s | E4B1 s | Speedup | E4 peak MiB | E4B1 peak MiB | Exact ZIP entries | Accepted hours |
|---|---:|---:|---:|---:|---:|---:|---:|
| heating | 15.647 | 12.161 | 1.287 | 473.45 | 472.72 | 15 | 9504 |
| e2b-envelope | 41.307 | 22.375 | 1.846 | 641.14 | 640.91 | 15 | 9504 |

Each run completed 744 initialization + 8760 reporting hours. Uncompressed ZIP entry SHA-256 equality includes canonical accepted fingerprint, physical ledger and reporting. Annual runs are one measurement per configuration, separate sequential processes, profiler enabled. No claim of statistical production performance. The new finer scopes add overhead; inclusive parent timing is compared rather than exclusive parent timing.

## Emitter benchmark

930 physical boundary cases; 1,860 API outcomes, 1852 successful and 8 exceptional, exact raw IEEE-754 property / exception type and message digest `CC8576A595F7B4D2C8CD98F414ECCF3985ACAAB8435CDB955E07D8663556EBAD`. Five measured repetitions after warmup; 9,300 API calls each.
Median 0.653399 → 0.228353 s (2.861×).

## Exclusive profiling

### heating

| Phase | Calls | Exclusive s | Inclusive s | Exclusive allocated bytes |
|---|---:|---:|---:|---:|
| emitter_operating_point | 74836 | 3.318916 | 3.318916 | 14368512 |
| thermal_matrix_and_iterations | 1 | 1.118695 | 8.843041 | 1295218000 |
| plant_building_dispatch | 74836 | 0.917589 | 1.419175 | 794293120 |
| accepted_fingerprint | 3 | 0.789831 | 0.789831 | 26009552 |
| zip_serialization_compression_io | 1 | 0.749816 | 0.749816 | 120620368 |
| plant_terminal_hydraulic_preparation | 149672 | 0.646849 | 3.965765 | 487323336 |
| plant_generator_dispatch | 74836 | 0.501586 | 0.501586 | 521876816 |
| preflight | 1 | 0.465011 | 0.556584 | 73799872 |
| plant_dispatch_storage_distribution | 74836 | 0.453520 | 6.348490 | 306560264 |
| matrix_rhs_solve | 449016 | 0.451225 | 0.451225 | 179606400 |
| matrix_factorization | 74836 | 0.350929 | 0.350929 | 598688000 |
| native_calculate_other | 1 | 0.305478 | 10.162915 | 64502768 |
| accepted_ledger_and_plant_commit | 9504 | 0.279111 | 0.279111 | 149639816 |
| export_reconcile | 2 | 0.272494 | 0.856873 | 52909824 |
| plant_canonical_materialization | 84340 | 0.271186 | 0.271186 | 215838944 |
| snapshot_binding | 4 | 0.233457 | 0.233457 | 46155368 |
| plant_trial_materialization_and_feedback | 74836 | 0.154973 | 6.503463 | 127520592 |
| plant_dispatch_admission | 74836 | 0.137867 | 1.557042 | 64778688 |
| matrix_assembly | 74836 | 0.122384 | 0.122384 | 0 |
| plant_terminal_receipt_finalization | 149672 | 0.105234 | 0.105234 | 65329336 |
| cooling_supply_control | 74836 | 0.087316 | 0.209257 | 67207328 |
| epb_model | 1 | 0.075580 | 0.173762 | 19794360 |
| thermal_materialization | 1 | 0.063274 | 0.063274 | 10456000 |
| coupled_setup_and_final_reconciliation | 1 | 0.053811 | 8.896852 | 7682584 |
| austrian_reference | 1 | 0.045656 | 0.045656 | 3544720 |
| thermostat_active_set | 74836 | 0.017234 | 0.017234 | 0 |
| national_contract | 1 | 0.003475 | 0.003475 | 408560 |
| export_operation | 1 | 0.000014 | 1.084514 | 552 |

Accepted fingerprint: `6d310beb3f6dbc9355a27058482497cc4f1e1ab48a9d53110fabff73e1c1bc3a`.

### e2b-envelope

| Phase | Calls | Exclusive s | Inclusive s | Exclusive allocated bytes |
|---|---:|---:|---:|---:|
| emitter_operating_point | 282628 | 9.001800 | 9.001800 | 54264576 |
| zip_serialization_compression_io | 1 | 1.507417 | 1.507417 | 339698648 |
| plant_building_dispatch | 70657 | 1.465493 | 2.187077 | 1220893016 |
| thermal_matrix_and_iterations | 1 | 1.330556 | 16.610320 | 1351923192 |
| accepted_fingerprint | 3 | 1.275774 | 1.275774 | 35590128 |
| preflight | 1 | 0.787447 | 1.095141 | 143735368 |
| plant_generator_dispatch | 141314 | 0.721584 | 0.721584 | 920870688 |
| plant_terminal_hydraulic_preparation | 141314 | 0.675246 | 3.387600 | 615930784 |
| native_calculate_other | 1 | 0.519179 | 19.311594 | 133648152 |
| plant_dispatch_storage_distribution | 70657 | 0.513974 | 13.356751 | 320924792 |
| plant_canonical_materialization | 80161 | 0.451740 | 0.451740 | 338658992 |
| matrix_rhs_solve | 433446 | 0.408886 | 0.408886 | 187248672 |
| coupled_setup_and_final_reconciliation | 1 | 0.378198 | 17.105669 | 71155664 |
| accepted_ledger_and_plant_commit | 9504 | 0.376610 | 0.376610 | 223447904 |
| matrix_factorization | 80161 | 0.354471 | 0.354471 | 759926280 |
| cooling_supply_control | 70657 | 0.306369 | 9.615266 | 179055648 |
| lighting_prepare | 2 | 0.303131 | 0.303131 | 116563768 |
| export_reconcile | 2 | 0.272255 | 1.163905 | 59596112 |
| envelope_and_daylight_control | 9504 | 0.237508 | 0.237508 | 178335440 |
| snapshot_binding | 4 | 0.206620 | 0.206620 | 46310128 |
| plant_dispatch_admission | 70657 | 0.203722 | 2.390799 | 109194872 |
| matrix_assembly | 80161 | 0.196965 | 0.196965 | 20914472 |
| plant_trial_materialization_and_feedback | 70657 | 0.193006 | 13.549757 | 134530976 |
| plant_terminal_receipt_finalization | 141314 | 0.138536 | 0.138536 | 109130776 |
| comfort_assessment | 9504 | 0.099028 | 0.099028 | 15854664 |
| epb_model | 1 | 0.082583 | 0.141952 | 19818088 |
| austrian_reference | 1 | 0.060232 | 0.060232 | 7970456 |
| thermal_materialization | 1 | 0.060231 | 0.060231 | 11284480 |
| envelope_commit | 9504 | 0.033490 | 0.033490 | 5999152 |
| thermostat_active_set | 70657 | 0.017433 | 0.017433 | 0 |
| comfort_control | 9504 | 0.005615 | 0.005615 | 5626368 |
| national_contract | 1 | 0.003948 | 0.003948 | 408560 |
| export_operation | 1 | 0.000016 | 2.202620 | 552 |

Accepted fingerprint: `21eb2ec7fa52f535cfa6f7485c13650a84b3ca7017acce1edbc371da710f668e`.

## Qualification limits

Both topology builds: zero warnings/errors; 457/457 inherited assertions. This increment changes no physical equation, tolerance, convergence policy, equipment definition, energy ledger, source reporting or matrix admission cap. The fixed-point termination compares raw endpoint bits, not a relaxed tolerance. Profiling is synchronous and opt-in. No static validation bypass or caching was introduced. The full annual matrix, active AHU and storage full-year cases, monolithic build, native Windows/Rhino and the sparse solver are not qualified in this increment. Repeated plant invariant contract reuse, generator and hydraulic collection allocations, and further coupled-trial optimizations remain E4B2 work. Headless scope excludes native Building Creator. Production admission HOLD.
