# WP-23 R7H6 E4E1 — Integrated large-building candidate

## Scope and source identity

24 connected zones, 382 matrix nodes, 38 shared walls, 24 heating terminals, 12 AHUs (6 hydronic coils, 6 steam humidifiers), one 60 kW shared heat pump, one 500 L direct-series storage buffer. All 24 zones have installed physical terminals. Fixed 5 °C outdoor temperature and constant humidity, no solar/internal-load variation; 20 °C heating setpoint. Sequential storage execution: the initial four-port fixture was held by the existing direct-terminal duty guard, and the initial coil/header mismatch and generator coincident-peak guards also correctly held invalid configurations. The fixture was corrected (no guard changes). The plant has sufficient installed peak capacity; a capacity-shortage campaign is not implied.

The direct integrated R7H6CoupledHour route is used, with actual ISO matrix, EN16798 Stage J/J2, generation, emission, storage, water-side treatment and energy ledger. No Building Creator, Rhino geometry, native export, national reporting, cooling, annual climate variation, or initialization replay is exercised in this new fixture. The complete AHU annual source calendar is provided and validated even in short runs.

E4D3 production assemblies match the frozen prior build SHA-256 for BuildingIntegration, Grasshopper, Epb.Core and Iso52016. E4E1 recompiles BuildingIntegration and the test harness, reusing byte-identical unchanged dependencies. Initial full project build timed out after the production dependencies; focused build of the harness and modified project subsequently passed without warnings/errors. This is not a fresh full solution/monolithic build. The annual harness differs from the final harness only by the added opt-in negative tests. Production binary hashes match.

## Source optimization

Stage J and Stage J2 calendar validation use constructor-local reusable ordinal sets for zone coverage; every hour remains checked. Dynamic error strings are assembled on failure only; redundant temporary scalar validation tuples removed. No cache of dynamic physical outputs, no skipped source validation, no accepted evidence discarded, and no physical tolerance changed. Four late-hour source corruptions (CO2, moisture, case-sensitive demand owner, exterior chronology) produce identical failure diagnostics in both reference and candidate.

## Matched integrated measurements

Single matched process runs, DOTNET_PROCESSOR_COUNT=4. Caller-thread profiler on for 24/168 hours; off for 744 hours. The final 24-hour measurement and annual candidate overlapped other qualification work, so timing is observational. Process allocation counts include workers. Peak process working set includes startup and previous inherited tests; managed after collection includes other live objects, not exclusive result retention. The measured region spans coupled calculation including calendar/factory construction, not the inherited tests, digest generation or native evidence export.

| Hours | E4D3 seconds | E4E1 seconds | E4D3 allocated MiB | E4E1 allocated MiB | E4D3 post-GC MiB | E4E1 post-GC MiB | Result hashes |
|---:|---:|---:|---:|---:|---:|---:|---|
| 24 | 1.833 | 1.739 | 526.94 | 289.28 | 80.53 | 80.36 | 5/5 exact |
| 168 | 5.625 | 5.403 | 1490.75 | 1246.94 | 91.65 | 91.55 | 5/5 exact |
| 744 | 15.889 | 15.853 | 5320.33 | 5051.84 | 136.21 | 136.16 | 5/5 exact |

## Full-week exclusive phase profile

Caller-thread exclusive time; batch remainder includes waiting and dispatch, not pure overhead. Worker allocations are included only in process-wide allocation totals.

| Phase | Reference seconds | Candidate seconds | Reference MiB | Candidate MiB |
|---|---:|---:|---:|---:|
| emitter_operating_point | 1.719087 | 1.696254 | 3.332 | 3.354 |
| coupled_setup_and_final_reconciliation | 0.643280 | 0.556316 | 357.834 | 121.186 |
| matrix_sparse_factorization | 0.386787 | 0.394068 | 181.492 | 181.492 |
| thermal_matrix_and_iterations | 0.337640 | 0.319683 | 127.364 | 127.364 |
| matrix_assembly | 0.281884 | 0.280670 | 0.109 | 0.109 |
| emitter_parallel_batch | 0.256090 | 0.212404 | 6.231 | 6.250 |
| plant_building_dispatch | 0.255038 | 0.248105 | 131.484 | 131.621 |
| ahu_preview | 0.240736 | 0.256481 | 138.827 | 137.119 |
| plant_canonical_materialization | 0.205979 | 0.169854 | 60.267 | 60.267 |
| matrix_rhs_solve | 0.192767 | 0.182671 | 130.276 | 130.276 |
| plant_terminal_hydraulic_preparation | 0.172371 | 0.155704 | 50.442 | 50.444 |
| ahu_fixed_airflow_projection | 0.149611 | 0.160918 | 42.044 | 42.044 |
| ahu_treatment_apply | 0.144604 | 0.141886 | 46.066 | 41.221 |
| plant_sequential_storage | 0.111903 | 0.110836 | 31.787 | 31.694 |
| plant_generator_dispatch | 0.076653 | 0.079364 | 44.201 | 44.156 |
| matrix_exact_reuse_check | 0.075761 | 0.075815 | 0.000 | 0.000 |
| ahu_commit | 0.075385 | 0.077421 | 30.549 | 29.934 |
| plant_terminal_receipt_finalization | 0.074220 | 0.072767 | 23.856 | 23.856 |
| plant_dispatch_storage_distribution | 0.056032 | 0.049561 | 11.586 | 11.586 |
| accepted_ledger_and_plant_commit | 0.051799 | 0.048964 | 23.424 | 23.424 |
| plant_dispatch_admission | 0.039832 | 0.038327 | 26.644 | 26.642 |
| plant_trial_materialization_and_feedback | 0.030941 | 0.028832 | 11.328 | 11.328 |
| ahu_treatment_request | 0.017021 | 0.014564 | 4.407 | 4.407 |
| thermostat_active_set | 0.014938 | 0.013843 | 0.000 | 0.000 |
| matrix_symbolic_build | 0.007982 | 0.009730 | 0.192 | 0.192 |
| cooling_supply_control | 0.006041 | 0.007441 | 1.538 | 1.539 |
| plant_invariant_preparation | 0.000811 | 0.000656 | 0.047 | 0.047 |
| matrix_symbolic_reuse | 0.000146 | 0.000083 | 0.000 | 0.000 |
| matrix_response_workers_1 | 0.000015 | 0.000018 | 0.000 | 0.000 |
| matrix_strategy_Condensed | 0.000001 | 0.000002 | 0.000 | 0.000 |

## Full-year candidate

8,760 accepted hours, constant winter boundary, no initialization. Candidate only; no full-year independent reference, no full-year exact parity claim, and elapsed time includes contention from concurrent validation tasks.

| Metric | Result |
|---|---:|
| Hours | 8760 |
| Seconds | 161.0914752 |
| CpuSeconds | 229.37 |
| Carrier | 55938.68692572183 |
| Heating | 161592.32165414933 |
| Coil | 10512.000000000531 |
| Water | 14306.690761168134 |
| Charge | 4590.639819684615 |
| Discharge | 3949.0031881833843 |
| ThermalResidual | 4.4714221303365775e-07 |
| LedgerResidual | 1.709743457922741e-14 |
| AllocatedBytes (MiB) | 58067.715 |
| PeakWorkingSetBytes (MiB) | 1086.922 |
| ManagedAfterCollection (MiB) | 756.375 |

## Remaining gaps and admission

The 744-hour comparison confirms allocation savings but no statistically established runtime improvement. The post-GC memory increase with duration remains unresolved; evidence lifecycle/compact accepted records require separate qualification. No full-year reference parity, full native evidence export, national reporting reconciliation, seasonal weather, cooling integration, 22-case annual campaign, monolithic build, or Windows/Rhino qualification. Candidate production admission remains HOLD. Reproduction script syntax checked; equivalent direct commands used for actual campaign.
