# WP-23 R7H6 E4B3 — targeted verification

Parent: frozen E4B2. Research-only, production admission HOLD. Independent Release builds using SDK 8.0.423 Linux x64 and Grasshopper API stubs. Headless scope is the physical calculation core; Building Creator excluded.

## Exact algorithm changes

- Inverse emitter comparison: the retained inner bisection bracket proves the outer strict comparison using monotonic water-side power. Guard: bounded finite room and flow temperatures (absolute value <= 1000 C), finite positive capacity rate, finite positive rated LMTD and finite positive target, finite maximum water power. Outside this guard, call the original complete OnState solver. On the guarded interval, rounded midpoints remain inside the bracket, all evaluated temperatures are finite and ordered, and the positive water capacity rate preserves nonincreasing power. If the retained lower endpoint is mid and water power there is strictly below target, every remaining return is below the target in power; if the retained upper endpoint is mid and water power there is >= target, the strict comparison is false. Otherwise run the original steps, bitwise stagnation termination and midpoint expression. No alternative root equation, approximated COP, or tolerance change. Final operating point and maximum power are still solved fully.
- Cooling: reuse successful emitter results by terminal reference only within one preparation; preserve lazy Any traversal and source-boundary bit check at handoff. Failed evaluations are not cached. New trial always starts with an empty cache. No cross-hour emitter-result cache.
- Matrix: assemble every coefficient and RHS each trial, use only a complete bitwise comparison of the last coefficient matrix to reuse factors and response sensitivities. Factor owns its independent copy. Invalidate sensitivities on a coefficient change. Fixed emission fractions and run-local face geometry define invariant sensitivity RHS. Reset private matrix/RHS/solar/load workspaces before assembly and response source before solve; accepted states and exported receipts remain independent.
- Keep original coupled iteration sequence, relaxation, active-set rules, convergence tests, error handling, maximum iterations, energy and equipment constraints. Iteration-count-reducing acceleration (e.g. Anderson) not implemented/admitted in this increment because it changes trial trajectory and needs a separate qualified comparison.

## Emitter benchmark

2155 input cases, 4154 successful and 156 exceptional API outcomes. Both E4B2 and E4B3 SHA-256 `587EA6913753518C3C54D0E23A6427B930810E4A815400AA92AB65912CFD3277`. Five measured repetitions of 21550 calls; deterministic 1200 seeded cases plus extreme finite/near-zero boundary cases added to the previous benchmark.

Median 0.489090900 → 0.312301900 s (1.566×).

Direct Boolean predicate probe: 92835 comparisons, 13757 equality targets and 0 exceptional inputs, all matched the unchanged complete inner solver.

## Matrix benchmark

| Case | E4B2 median ms | E4B3 median ms | Speedup | E4B2 allocated bytes | E4B3 allocated bytes | Parity |
|---|---:|---:|---:|---:|---:|---|
| static2 | 7.965 | 3.631 | 2.193 | 3448576 | 1629496 | Exact result digest/residual |
| static16 | 216.791 | 37.298 | 5.812 | 110729888 | 6571936 | Exact result digest/residual |
| changing8 | 71.532 | 27.159 | 2.634 | 30754136 | 10488248 | Exact result digest/residual |
| hold24 | HOLD | HOLD | — | — | — | WP05-R3-HOLD: matrix 204 nodes exceeds qualified dense limit 192 |

168 hours, five measured repetitions. Changing ventilation case changes its coefficient every three hours; tests both cache hit and invalidation. Physically coupled zone pairs; does not measure integrated plant or annual scaling. Allocation traffic is cumulative, not retained working set.

## Annual matched cases

| Case | E4B2 seconds | E4B3 seconds | Speedup | E4B2 peak MiB | E4B3 peak MiB | Exact ZIP entries |
|---|---:|---:|---:|---:|---:|---:|
| heating | 9.959 | 8.060 | 1.236 | 484.59 | 444.48 | 15 |
| e2b-envelope | 21.534 | 13.229 | 1.628 | 640.72 | 647.34 | 15 |
| e2b-buffer-coil | 52.777 | 44.991 | 1.173 | 948.13 | 950.64 | 15 |

All completed annual pairs include 744 initialization + 8760 reporting hours. Exact comparison of every uncompressed ZIP dataset and accepted evidence fingerprint. Both builds pass inherited 457/457 assertions. Annual timings are single process-isolated observations with profiling, not statistical native Rhino performance.

### heating

Accepted fingerprint: `6d310beb3f6dbc9355a27058482497cc4f1e1ab48a9d53110fabff73e1c1bc3a`.

| Phase | E4B2 calls | E4B3 calls | E4B2 exclusive s | E4B3 exclusive s | E4B2 allocated bytes | E4B3 allocated bytes |
|---|---:|---:|---:|---:|---:|---:|
| accepted_fingerprint | 3 | 3 | 0.428938 | 0.504350 | 26009760 | 26009552 |
| accepted_ledger_and_plant_commit | 9504 | 9504 | 0.251222 | 0.256418 | 149592296 | 149492448 |
| austrian_reference | 1 | 1 | 0.021267 | 0.027471 | 3544720 | 3544720 |
| cooling_supply_control | 74836 | 74836 | 0.064364 | 0.089754 | 67177040 | 78087344 |
| coupled_setup_and_final_reconciliation | 1 | 1 | 0.023294 | 0.022962 | 7682712 | 7682712 |
| emitter_operating_point | 74836 | 74836 | 3.047599 | 1.558768 | 14368512 | 14368512 |
| epb_model | 1 | 1 | 0.061100 | 0.074829 | 19794360 | 19794360 |
| export_operation | 1 | 1 | 0.000013 | 0.000014 | 552 | 552 |
| export_reconcile | 2 | 2 | 0.254486 | 0.254423 | 52909824 | 52909824 |
| matrix_assembly | 74836 | 74836 | 0.109991 | 0.108443 | 0 | 0 |
| matrix_exact_reuse_check | 0 | 74836 | 0.000000 | 0.091713 | 0 | 0 |
| matrix_factorization | 74836 | 2557 | 0.310644 | 0.015983 | 598688000 | 20456000 |
| matrix_rhs_solve | 449016 | 159900 | 0.376233 | 0.163026 | 179606400 | 63960000 |
| national_contract | 1 | 1 | 0.002837 | 0.002721 | 408560 | 408560 |
| native_calculate_other | 1 | 1 | 0.281014 | 0.245569 | 64502752 | 64502752 |
| plant_building_dispatch | 74836 | 74836 | 0.629873 | 0.685934 | 540861296 | 541159232 |
| plant_canonical_materialization | 84340 | 84340 | 0.201320 | 0.269930 | 215831984 | 215815192 |
| plant_dispatch_admission | 74836 | 74836 | 0.107102 | 0.091715 | 56875408 | 56875408 |
| plant_dispatch_storage_distribution | 74836 | 74836 | 0.439902 | 0.433629 | 307143528 | 309036992 |
| plant_generator_dispatch | 74836 | 74836 | 0.280643 | 0.335846 | 295287848 | 295390816 |
| plant_invariant_preparation | 1 | 1 | 0.000503 | 0.000242 | 11904 | 11904 |
| plant_terminal_hydraulic_preparation | 149672 | 149672 | 0.541973 | 0.553478 | 487281720 | 487508744 |
| plant_terminal_receipt_finalization | 149672 | 149672 | 0.072261 | 0.067334 | 65329336 | 65329336 |
| plant_trial_materialization_and_feedback | 74836 | 74836 | 0.166204 | 0.155515 | 127520592 | 127520592 |
| preflight | 1 | 1 | 0.326516 | 0.247144 | 73802280 | 73801408 |
| snapshot_binding | 4 | 4 | 0.210377 | 0.125758 | 46152976 | 46152976 |
| thermal_materialization | 1 | 1 | 0.063596 | 0.062525 | 10456000 | 10456000 |
| thermal_matrix_and_iterations | 1 | 1 | 1.014958 | 0.850514 | 1295217984 | 787460088 |
| thermostat_active_set | 74836 | 74836 | 0.017770 | 0.014436 | 0 | 0 |
| zip_serialization_compression_io | 1 | 1 | 0.580397 | 0.637556 | 120620352 | 120620368 |

### e2b-envelope

Accepted fingerprint: `21eb2ec7fa52f535cfa6f7485c13650a84b3ca7017acce1edbc371da710f668e`.

| Phase | E4B2 calls | E4B3 calls | E4B2 exclusive s | E4B3 exclusive s | E4B2 allocated bytes | E4B3 allocated bytes |
|---|---:|---:|---:|---:|---:|---:|
| accepted_fingerprint | 3 | 3 | 1.278245 | 1.313704 | 35589920 | 35590128 |
| accepted_ledger_and_plant_commit | 9504 | 9504 | 0.402118 | 0.437196 | 223366032 | 223249952 |
| austrian_reference | 1 | 1 | 0.094481 | 0.111799 | 7970456 | 7970456 |
| comfort_assessment | 9504 | 9504 | 0.099214 | 0.098150 | 15854664 | 15854664 |
| comfort_control | 9504 | 9504 | 0.006270 | 0.009704 | 5626368 | 5626368 |
| cooling_supply_control | 70657 | 70657 | 0.299337 | 0.280589 | 179108832 | 202384792 |
| coupled_setup_and_final_reconciliation | 1 | 1 | 0.275079 | 0.296500 | 71155792 | 71155792 |
| emitter_operating_point | 282628 | 141314 | 9.247053 | 1.627165 | 54264576 | 27132288 |
| envelope_and_daylight_control | 9504 | 9504 | 0.263493 | 0.270330 | 178337336 | 178341800 |
| envelope_commit | 9504 | 9504 | 0.025836 | 0.028087 | 5999152 | 5999152 |
| epb_model | 1 | 1 | 0.040367 | 0.058807 | 19816368 | 19816368 |
| export_operation | 1 | 1 | 0.000017 | 0.000017 | 552 | 552 |
| export_reconcile | 2 | 2 | 0.260014 | 0.272190 | 59596112 | 59596112 |
| lighting_prepare | 2 | 2 | 0.371846 | 0.312350 | 116563768 | 116563768 |
| matrix_assembly | 80161 | 80161 | 0.208532 | 0.200019 | 20914472 | 20914472 |
| matrix_exact_reuse_check | 0 | 80161 | 0.000000 | 0.102232 | 0 | 0 |
| matrix_factorization | 80161 | 7345 | 0.464942 | 0.040438 | 759926280 | 69630600 |
| matrix_rhs_solve | 433446 | 165514 | 0.405368 | 0.187866 | 187248672 | 71502048 |
| national_contract | 1 | 1 | 0.003222 | 0.004005 | 408560 | 408560 |
| native_calculate_other | 1 | 1 | 0.392682 | 0.419388 | 133648160 | 133648160 |
| plant_building_dispatch | 70657 | 70657 | 1.006067 | 1.033322 | 771112880 | 771286256 |
| plant_canonical_materialization | 80161 | 80161 | 0.458589 | 0.449840 | 338646232 | 338623912 |
| plant_dispatch_admission | 70657 | 70657 | 0.185800 | 0.165000 | 99485136 | 99485136 |
| plant_dispatch_storage_distribution | 70657 | 70657 | 0.534699 | 0.497797 | 321486112 | 323173128 |
| plant_generator_dispatch | 141314 | 141314 | 0.447272 | 0.486989 | 506846416 | 506852848 |
| plant_invariant_preparation | 1 | 1 | 0.000639 | 0.000768 | 21432 | 21432 |
| plant_terminal_hydraulic_preparation | 141314 | 141314 | 0.716802 | 0.748817 | 616044448 | 602094392 |
| plant_terminal_receipt_finalization | 141314 | 141314 | 0.132542 | 0.155888 | 109130776 | 109130776 |
| plant_trial_materialization_and_feedback | 70657 | 70657 | 0.192292 | 0.198150 | 134532064 | 134530976 |
| preflight | 1 | 1 | 0.741871 | 0.626000 | 143734512 | 143734512 |
| snapshot_binding | 4 | 4 | 0.172018 | 0.119538 | 46310416 | 46310416 |
| thermal_materialization | 1 | 1 | 0.062814 | 0.065238 | 11284480 | 11283984 |
| thermal_matrix_and_iterations | 1 | 1 | 1.250148 | 1.052842 | 1351923224 | 768753568 |
| thermostat_active_set | 70657 | 70657 | 0.016376 | 0.019399 | 0 | 0 |
| zip_serialization_compression_io | 1 | 1 | 1.327316 | 1.381912 | 339704912 | 339695016 |

### e2b-buffer-coil

Accepted fingerprint: `450172e23f51a4127b88238222b305c0c21c2c49ec26cf3baacac18de6f34e82`.

| Phase | E4B2 calls | E4B3 calls | E4B2 exclusive s | E4B3 exclusive s | E4B2 allocated bytes | E4B3 allocated bytes |
|---|---:|---:|---:|---:|---:|---:|
| accepted_fingerprint | 3 | 3 | 1.408216 | 1.409804 | 29203016 | 29203016 |
| accepted_ledger_and_plant_commit | 9504 | 9504 | 1.177849 | 1.226941 | 876814456 | 876710952 |
| ahu_commit | 9504 | 9504 | 0.520823 | 0.521856 | 178078296 | 178078296 |
| ahu_preview | 9504 | 9504 | 0.806333 | 0.791698 | 636735448 | 636741400 |
| ahu_treatment_apply | 80123 | 80123 | 4.975981 | 4.994914 | 5185380024 | 5185337064 |
| ahu_treatment_request | 320492 | 320492 | 0.313509 | 0.318027 | 299980512 | 299980512 |
| austrian_reference | 1 | 1 | 0.124689 | 0.171593 | 21126040 | 21126040 |
| cooling_supply_control | 320492 | 320492 | 0.387827 | 0.401223 | 287267584 | 333459712 |
| coupled_setup_and_final_reconciliation | 1 | 1 | 0.423306 | 0.441626 | 128749368 | 128749368 |
| emitter_operating_point | 320492 | 320492 | 14.894519 | 8.042935 | 61534464 | 61534464 |
| epb_model | 1 | 1 | 0.034234 | 0.029760 | 19382496 | 19382496 |
| export_operation | 1 | 1 | 0.000016 | 0.000016 | 552 | 552 |
| export_reconcile | 2 | 2 | 0.423104 | 0.408835 | 73421664 | 73421664 |
| matrix_assembly | 80123 | 80123 | 0.232218 | 0.246315 | 0 | 0 |
| matrix_exact_reuse_check | 0 | 80123 | 0.000000 | 0.092171 | 0 | 0 |
| matrix_factorization | 80123 | 8776 | 0.339811 | 0.041972 | 640984000 | 70208000 |
| matrix_rhs_solve | 480738 | 195350 | 0.452937 | 0.204884 | 192295200 | 78140000 |
| national_contract | 1 | 1 | 0.003344 | 0.003167 | 408560 | 408560 |
| native_calculate_other | 1 | 1 | 1.196589 | 0.944084 | 290167432 | 290167432 |
| plant_building_dispatch | 320492 | 320492 | 4.648442 | 4.865634 | 3956590064 | 3956810872 |
| plant_canonical_materialization | 358508 | 358508 | 1.340534 | 1.300417 | 1055378032 | 1055360992 |
| plant_dispatch_admission | 320492 | 320492 | 0.677126 | 0.745595 | 533346592 | 533374000 |
| plant_dispatch_storage_distribution | 80123 | 80123 | 2.173779 | 2.175937 | 1527815632 | 1527798304 |
| plant_generator_dispatch | 320492 | 320492 | 2.055413 | 1.954379 | 1917993528 | 1918080736 |
| plant_invariant_preparation | 1 | 1 | 0.000597 | 0.000801 | 12984 | 12984 |
| plant_simultaneous_storage | 320492 | 320492 | 4.982568 | 4.901979 | 3807014856 | 3814885072 |
| plant_terminal_hydraulic_preparation | 640984 | 640984 | 2.579150 | 2.549018 | 2124576720 | 2124638736 |
| plant_terminal_receipt_finalization | 640984 | 640984 | 0.274232 | 0.277415 | 241009984 | 241009984 |
| plant_trial_materialization_and_feedback | 80123 | 80123 | 0.504152 | 0.522470 | 348695440 | 348696528 |
| preflight | 1 | 1 | 0.937338 | 0.894125 | 355013448 | 355013448 |
| snapshot_binding | 4 | 4 | 0.218230 | 0.158095 | 53019896 | 53019896 |
| thermal_materialization | 1 | 1 | 0.071486 | 0.066236 | 10456000 | 10456000 |
| thermal_matrix_and_iterations | 1 | 1 | 1.737114 | 1.470611 | 1401967840 | 868031680 |
| thermostat_active_set | 80123 | 80123 | 0.051053 | 0.051545 | 0 | 0 |
| zip_serialization_compression_io | 1 | 1 | 2.470308 | 2.450962 | 664931096 | 664932832 |

## Remaining holds

192-node dense matrix admission unchanged. No sparse solver, changed convergence trajectory, native Windows/Rhino build, full monolithic build, or complete 22-case annual campaign. Production admission HOLD.
