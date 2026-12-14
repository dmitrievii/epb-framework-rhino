# WP-23 R7H6 E4B2 — targeted qualification

E4B1 frozen source reference; SDK 8.0.423 Linux x64; independently built actual production assemblies, Grasshopper API stubs. Research only.

## Dispatch benchmark

3360 outcomes; 1632 successful, 1728 expected exceptional outcomes; identical complete serialized outcome SHA-256 `4E981C91095FC43F01CAB499FECD69D9071E8CC76B0AA46E619AEA1B2145860E`. Candidate public versus private prepared path also matched in every case. Private generator link mutation test passed. Five timed repetitions after warmup, 1344 calls per repetition.

| Metric | E4B1 | E4B2 |
|---|---:|---:|
| Median seconds | 0.127610 | 0.067841 |
| Median allocated bytes | 63167160 | 29972296 |

## Annual matched cases

| Case | E4B1 s | E4B2 s | Speedup | E4B1 peak MiB | E4B2 peak MiB | Exact ZIP entries | Accepted hours |
|---|---:|---:|---:|---:|---:|---:|---:|
| heating | 10.903 | 10.541 | 1.034 | 472.80 | 451.84 | 15 | 9504 |
| e2b-envelope | 21.974 | 21.921 | 1.002 | 636.48 | 642.66 | 15 | 9504 |
| e2b-buffer-coil | 54.610 | 52.818 | 1.034 | 950.46 | 948.70 | 15 | 9504 |

Both builds zero warnings/errors; both full inherited topology test runs 457/457. Annual cases each include 744 initialization plus 8760 reporting hours; the uncompressed ZIP entry hashes and accepted evidence fingerprint match. Annual timings are single observations, process-isolated with profiler enabled, not a statistical or native Rhino qualification. Allocation traffic is cumulative, not retained memory.

## Plant phase measurements

### heating

| Phase | E4B1 exclusive s | E4B2 exclusive s | E4B1 allocated bytes | E4B2 allocated bytes |
|---|---:|---:|---:|---:|
| accepted_ledger_and_plant_commit | 0.250671 | 0.252410 | 149646088 | 149589352 |
| emitter_operating_point | 3.271342 | 3.168782 | 14368512 | 14368512 |
| plant_building_dispatch | 0.832009 | 0.599389 | 794477312 | 540879552 |
| plant_canonical_materialization | 0.222700 | 0.228788 | 215838944 | 215831984 |
| plant_dispatch_admission | 0.143954 | 0.099947 | 64807776 | 56875408 |
| plant_dispatch_storage_distribution | 0.413202 | 0.442520 | 306588920 | 307147320 |
| plant_generator_dispatch | 0.464698 | 0.313069 | 522026256 | 295266200 |
| plant_invariant_preparation | 0.000000 | 0.000517 | 0 | 11904 |
| plant_terminal_hydraulic_preparation | 0.553447 | 0.577098 | 487383344 | 487296072 |
| plant_terminal_receipt_finalization | 0.089169 | 0.062275 | 65329336 | 65329336 |
| plant_trial_materialization_and_feedback | 0.132862 | 0.167671 | 127520592 | 127520592 |

Inclusive plant time: 5.998577 → 5.490987 s.
Accepted fingerprint: `6d310beb3f6dbc9355a27058482497cc4f1e1ab48a9d53110fabff73e1c1bc3a`.

### e2b-envelope

| Phase | E4B1 exclusive s | E4B2 exclusive s | E4B1 allocated bytes | E4B2 allocated bytes |
|---|---:|---:|---:|---:|
| accepted_ledger_and_plant_commit | 0.406245 | 0.415355 | 223489504 | 223391104 |
| emitter_operating_point | 9.245684 | 9.203757 | 54264576 | 54264576 |
| plant_building_dispatch | 1.412739 | 1.080310 | 1221907224 | 771244800 |
| plant_canonical_materialization | 0.405833 | 0.440031 | 338659432 | 338645992 |
| plant_dispatch_admission | 0.199825 | 0.196078 | 109485944 | 99485136 |
| plant_dispatch_storage_distribution | 0.529778 | 0.545461 | 320940920 | 321489088 |
| plant_generator_dispatch | 0.705673 | 0.464181 | 921241872 | 506853904 |
| plant_invariant_preparation | 0.000000 | 0.000756 | 0 | 21432 |
| plant_terminal_hydraulic_preparation | 0.670957 | 0.752530 | 616218784 | 616095424 |
| plant_terminal_receipt_finalization | 0.133573 | 0.169496 | 109130776 | 109130776 |
| plant_trial_materialization_and_feedback | 0.177312 | 0.215172 | 134530976 | 134532064 |

Inclusive plant time: 13.516012 → 13.082117 s.
Accepted fingerprint: `21eb2ec7fa52f535cfa6f7485c13650a84b3ca7017acce1edbc371da710f668e`.

### e2b-buffer-coil

| Phase | E4B1 exclusive s | E4B2 exclusive s | E4B1 allocated bytes | E4B2 allocated bytes |
|---|---:|---:|---:|---:|
| accepted_ledger_and_plant_commit | 1.201384 | 1.228265 | 877030552 | 876817528 |
| emitter_operating_point | 14.607153 | 14.727160 | 61534464 | 61534464 |
| plant_building_dispatch | 5.839187 | 4.836901 | 4990934800 | 3956679464 |
| plant_canonical_materialization | 1.327746 | 1.318881 | 1055407552 | 1055378032 |
| plant_dispatch_admission | 0.621323 | 0.763182 | 459066320 | 533359504 |
| plant_dispatch_storage_distribution | 2.217279 | 2.156818 | 1525279376 | 1527815648 |
| plant_generator_dispatch | 2.697718 | 2.023879 | 3026334472 | 1918037632 |
| plant_invariant_preparation | 0.000000 | 0.000656 | 0 | 12984 |
| plant_simultaneous_storage | 5.016720 | 4.949666 | 3807093280 | 3807089584 |
| plant_terminal_hydraulic_preparation | 2.583654 | 2.599074 | 2124611760 | 2124611280 |
| plant_terminal_receipt_finalization | 0.287969 | 0.263460 | 241009984 | 241009984 |
| plant_trial_materialization_and_feedback | 0.518660 | 0.510314 | 348695440 | 348695440 |

Inclusive plant time: 35.357095 → 33.792123 s.
Accepted fingerprint: `450172e23f51a4127b88238222b305c0c21c2c49ec26cf3baacac18de6f34e82`.

## Scope and holds

No physical equation, accuracy tolerance, energy accounting, convergence criterion, matrix admission limit or controller is changed. Static preparation is not zero-allocation end-to-end; trial-specific machine/receipt allocations and dynamic storage/hydraulic work remain. The full 22-case annual campaign, monolithic compile, and native Windows/Rhino qualification are not repeated. Headless scope excludes Building Creator. Production admission HOLD.

