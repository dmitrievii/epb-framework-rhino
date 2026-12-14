# WP-23 R7H6 E4E3 — Consolidated qualification

Status: qualification increment, production HOLD. No production C# modification. E4E2C source is frozen. Focused test harness compilation uses verified compiled E4E2C dependencies; final assembly comparison excludes the changed test executable only. Linux .NET 8.0.423, DOTNET_PROCESSOR_COUNT=4, cgroup four CPU quota, 4 GiB memory cap. All timed runs are single observations; the native, size and extended campaigns overlapped, including compilation and checks. They are not controlled speedup estimates.

## Reference provenance

The available baseline is E4A (`e4baselinebin`), previously compiled for E4B1 and identified by the archived `e4bbench.sh`. It is not E3B. Historical E3B direct heating 17.217735 s and adaptive envelope 43.249454 s are described by the E4 verification report. E3B binaries are not available for a fresh comparison. The native candidate uses the final E4E2C release assembly. No new physical equations or convergence changes.

## Fresh annual native calculations

| Fixture | E4A s | E4E2C RAM s | E4E2C disk s | Peak MiB E4A/RAM/disk | RAM/disk exact datasets | E4A exact/diagnostic-only |
|---|---:|---:|---:|---|---:|---:|
| heating | 15.479 | 9.067 | 11.139 | 446.0/475.0/477.0 | 15/15 | 10/5 |
| e2b-envelope | 43.315 | 13.709 | 20.442 | 639.2/624.9/611.0 | 15/15 | 10/5 |
| e2b-buffer-coil | 87.012 | 45.052 | 59.334 | 803.6/676.6/824.8 | 15/15 | 10/5 |
| e2b-changeover | 18.788 | 15.784 | 23.990 | 606.5/731.2/608.2 | 15/15 | 10/5 |

All 12 native runs completed, 9,504 accepted hours each (744 initialization and 8,760 reporting). RAM/disk 60/60 byte-identical uncompressed datasets, four matched annual configurations. Against E4A: 40/60 byte-identical; 20/60 differ only in the stable thermal-residual diagnostic and derived fingerprint. All 38,016 hourly thermal rows exactly match after excluding that diagnostic; other datasets compared by exact JSON equality after removal of the one intended differing field. Both residual values remain inside the original 0.001 J gate. No arbitrary numeric tolerance used to reconcile physical data. Adaptive envelope exercises room cooling, comfort and lighting; automatic dry/wet case varies humidity seasonally, includes latent cooling and reheat; storage/AHU exercises shared constrained generation and four substeps per hour. These native fixtures contain two zones and are not a seasonal large-building test.

## Connected building scaling

24/48/96/192 connected zones; six-column rectangular grid; one heating terminal per zone; one physical AHU per two zones; half have heating coils, half steam humidifiers; 60 kW heat pump at 24 zones scaled in proportion; one unchanged 500 L buffer; sequential storage. Constant 5 °C winter conditions. Full-year ventilation source input calendars are validated even for short windows. 24-hour fixtures at all sizes and 168-hour fixtures at 48/192; no initial replay or native export in these integrated benchmarks. All six RAM/disk comparisons have exact complete thermal, plant, ledger, AHU and water-side fingerprints.

| Zones | Nodes | Hours | RAM s | Disk s | RAM/disk retained MiB | RAM/disk peak MiB | Scratch MiB | Thermal residual J | Ledger residual kWh |
|---:|---:|---:|---:|---:|---|---|---:|---:|---:|
| 24 | 382 | 24 | 1.869 | 2.334 | 79.41/79.44 | 379.76/385.09 | 2.67 | 3.68972e-07 | 9.32587e-15 |
| 48 | 794 | 24 | 3.411 | 3.835 | 80.95/79.73 | 492.42/493.77 | 5.29 | 6.69285e-07 | 5.13478e-14 |
| 96 | 1618 | 24 | 5.647 | 6.485 | 84.05/80.38 | 687.93/714.71 | 10.52 | 1.29458e-06 | 1.01641e-13 |
| 192 | 3266 | 24 | 10.367 | 10.532 | 89.17/81.68 | 1118.54/1185.77 | 21.07 | 3.20335e-06 | 6.43763e-13 |
| 48 | 794 | 168 | 10.223 | 11.346 | 95.76/80.40 | 511.95/506.48 | 37.05 | 6.69285e-07 | 5.4512e-14 |
| 192 | 3266 | 168 | 47.720 | 55.853 | 142.94/83.24 | 1304.08/1654.31 | 147.60 | 3.20335e-06 | 7.61724e-13 |

## Archived annual reference (not fresh)

24-zone winter annual E4E2 compact RAM: 161.2558 s, 549.73 MiB retained, 870.21 MiB peak; E4E2C hybrid disk: 201.7886 s, 100.30 MiB retained, 421.44 MiB peak, 977.76 MiB scratch. All five serialized fingerprints match. Archived annual source provenance and E4E2C final RAM-only ownership refinement limitations remain as reported in E4E2C. Larger annual RAM/disk tests remain outstanding.

## Calibrated resource estimator

Use a fixture-specific diagnostic estimator, not a production policy. Training: four 24-hour size pairs and archived 24-zone annual pair. Additional RAM receipt bytes = 3,072 ZH; scratch bytes = 6,144 ZH. Rate maxima rounded upward after 25% margin. Provisional fixed working baseline 256 MiB, size increment 8 MiB/zone (rounded upward with margin from measured peak envelope), index allowance 128 bytes/zone-hour. Disk working peak is a conservative proxy, not a measurement of working-only memory; combined RAM estimate adds observed post-GC RAM excess. Neither margin nor coefficients guarantee future memory consumption. Holdout: 48-zone week and 192-zone week; all six measurements covered. Actual production C# admission Select checked 16 synthetic scenarios, all passed; existing native transactional tests 20/20, adaptive checks 6/6, inherited topology assertions 457/457. Caller-supplied estimates retained, no production model-derived estimator.

| Zones | Hours | Resource | Observed MiB | Estimate MiB |
|---:|---:|---|---:|---:|
| 48 | 168 | RamBytes | 15.36 | 23.62 |
| 48 | 168 | DiskBytes | 37.05 | 47.25 |
| 48 | 168 | WorkingBytes | 506.48 | 640.98 |
| 192 | 168 | RamBytes | 59.70 | 94.50 |
| 192 | 168 | DiskBytes | 147.60 | 189.00 |
| 192 | 168 | WorkingBytes | 1654.31 | 1795.94 |

## Residual bottleneck assessment

192-zone week, caller-thread exclusive phase profiler. Emitter phase excludes equivalent worker execution and matrix parallel-batch phase includes worker wait; not pure worker CPU or scheduling overhead. Integrated timer excludes fingerprint generation after the calculation.

| Phase | RAM s | Disk s | RAM allocated MiB | Disk allocated MiB |
|---|---:|---:|---:|---:|
| emitter_operating_point | 8.9717 | 9.6189 | 24.23 | 24.26 |
| coupled_setup_and_final_reconciliation | 4.6688 | 5.9877 | 1000.63 | 1772.92 |
| matrix_response_parallel_batch | 4.6629 | 4.8225 | 3072.70 | 3132.05 |
| plant_canonical_materialization | 4.2575 | 4.5174 | 475.56 | 475.56 |
| plant_building_dispatch | 2.9559 | 3.1803 | 976.70 | 977.03 |
| ahu_treatment_apply | 2.8218 | 2.9693 | 312.89 | 312.89 |
| ahu_fixed_airflow_projection | 2.7615 | 2.9001 | 327.54 | 327.54 |
| plant_terminal_hydraulic_preparation | 2.1837 | 2.2972 | 304.99 | 305.00 |
| plant_terminal_receipt_finalization | 2.0166 | 1.9521 | 189.98 | 189.98 |
| thermal_matrix_and_iterations | 1.8977 | 2.4425 | 679.78 | 804.59 |
| ahu_preview | 1.7626 | 2.4452 | 1089.63 | 1089.61 |
| matrix_sparse_factorization | 1.6775 | 1.6923 | 1618.94 | 1618.94 |
| matrix_assembly | 1.3552 | 1.4419 | 1.09 | 1.09 |
| thermostat_active_set | 1.1441 | 1.0802 | 0.00 | 0.00 |
| emitter_parallel_batch | 1.0236 | 1.4527 | 30.04 | 30.07 |

## Admission limitations

No full 22-case annual campaign, no independently repeated full-year 24-zone pair in this increment, no full-year 48/96/192-zone integrated seasonal test, no monolithic compilation or native Windows/Rhino verification. No new production code or adaptive UI. No broad generalization from fixture-specific estimates; no concurrent archive reservation, actual filesystem exhaustion, abnormal cleanup, or universal scheduler qualification. Cooling multicore performance remains HOLD. Source/ZIP verification and exact patch reconstruction are covered by release packaging; reproducibility script syntax checked, actual qualification used direct commands and the same compiled test harness.

## Recommended next decision

Keep E4E2C physics frozen; E4E3B should exercise a full-year 48-zone seasonal heating/cooling/AHU/storage fixture and controlled matched RAM/disk run, then address fixed source-calendar footprint and canonical materialization only if measured end-to-end gains justify it. Obtain E3B archive if fresh E3B comparison is required. E5 admission remains HOLD.
