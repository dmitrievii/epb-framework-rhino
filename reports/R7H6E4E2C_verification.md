# WP-23 R7H6 E4E2C — Scientific verification report

Candidate; overall production admission HOLD.

## Scope and implementation

Frozen E4E2B source gate verified before changes. The original compact RAM and JSON disk signatures remain. Explicit binary codecs for thermal hourly state and ledger postings encode finite IEEE-754 doubles and preserve ordered map/list identity. Complex envelope, lighting and moist-air fields remain JSON in binary frames; all other receipt tables retain the validated JSON format. Every record still undergoes decode/re-encode equality and SHA-256 verification; explicit typed codec coverage is established by complete result/export parity. Binary mode is hybrid, not universal binary serialization. No change to physical equations, convergence or conservation criteria.

Disk-mode coupled AHU receipts share the Stage J2 committed history. RAM mode retains its original separate receipt list to preserve result ownership. Final ledger metadata and lighting revisions are coalesced; ventilation still revises the initial plant ledger in a separate pass. Reporting-carrier aggregation now checks each hour once per pass rather than rereading the first hour and repeatedly deserializing each row. Austrian monthly transfers, physical device totals, and carrier totals accumulate in original chronological order. No change to national factors or normative scenario separation. Some annual source/calendar/index and reporting structures remain resident.

## Resource admission

Opt-in native ExecuteAdaptiveEvidence chooses compact RAM, hybrid binary disk or HOLD using caller-supplied resource estimates, advisory GC/process memory and scratch-volume observations, and explicit reserves. The disk archive enforces a hard logical byte quota (payload+checksum) before publishing each index, plus a configurable free-space reserve checked against the resolved volume. Selection does not guarantee actual free RAM or future filesystem space; no cross-process reservation, calibrated model-derived estimator, UI selector or mid-run migration. Scratch root must exist and be trusted. Symlink/mount and native Windows behavior require additional platform tests. Quota exhaustion and reserve rejection are simulated admission failures, not a true disk-full campaign. Existing archive ownership, failure cleanup, disposal and transactional export semantics retained.

## Fresh matched integrated qualification

Same E4E1 24-zone, 382-node, 24-terminal, 12-AHU shared heat-pump/buffer fixture; sequential storage, constant winter 5 C. DOTNET_PROCESSOR_COUNT=4. Fresh E4E2B disk binary vs final disk candidate at 168/744 hours; archived E4E2B comparison for annual. Multiple native tests and builds overlapped parts of measured simulations, so timings are observational rather than statistically controlled. The annual timer excludes native export, national reporting and final harness digest. Memory after forced collection is whole-process live managed memory; peak working set is captured before harness digest/analysis. Scratch bytes include superseded revisions. All physical hashes cover thermal, plant, ledger, AHU and coil-water evidence.

| Hours | Reference origin | Ref s | Candidate s | Ref scratch MiB | Candidate scratch MiB | Ref managed MiB | Candidate managed MiB | Ref peak MiB | Candidate peak MiB | Parity |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 168 | Fresh E4E2B binary | 8.094 | 8.421 | 31.68 | 18.74 | 79.59 | 79.48 | 400.92 | 399.22 | 5/5 exact |
| 744 | Fresh E4E2B binary | 22.192 | 23.425 | 140.37 | 83.01 | 80.96 | 80.89 | 399.09 | 400.14 | 5/5 exact |
| 8760 | Archived E4E2B annual result | 232.638 | 201.789 | 1653.43 | 977.77 | 100.38 | 100.30 | 418.58 | 421.44 | 5/5 exact |

| Hours | Ref cumulative allocations MiB | Candidate cumulative allocations MiB |
|---:|---:|---:|
| 168 | 1476.82 | 1444.84 |
| 744 | 6080.71 | 5937.55 |
| 8760 | 70156.56 | 68462.83 |

## Annual integrated physical result

5/5 exact archived E4E2B fingerprints, all 8,760 hours accepted.

| Quantity | Result |
|---|---:|
| Hours | 8760 |
| Carrier | 55938.68692572183 |
| Heating | 161592.32165414933 |
| Coil | 10512.000000000531 |
| Water | 14306.690761168134 |
| Charge | 4590.639819684615 |
| Discharge | 3949.0031881833843 |
| ThermalResidual | 4.4714221303365775e-07 |
| LedgerResidual | 1.709743457922741e-14 |
| Seconds | 201.7885502 |
| DiskBytes | 1025270078 |

## Preliminary codec-mode comparison (before AHU deduplication)

All three durations reproduce five exact hashes in both preliminary modes and archived E4E2B. Observations overlap other qualification activity.

| Hours | Archived E4E2B scratch MiB | Preliminary JSON scratch MiB | Preliminary hybrid scratch MiB | JSON s | Hybrid s |
|---:|---:|---:|---:|---:|---:|
| 24 | 4.52 | 3.79 | 3.31 | 2.359 | 2.177 |
| 168 | 31.68 | 26.58 | 23.23 | 6.770 | 7.073 |
| 744 | 140.37 | 117.76 | 102.90 | 23.052 | 24.172 |

## Isolated codec timing

24 hours of actual integrated fixture records, repeated 20 times (480 records per repetition); same candidate production assemblies, 5 measured repetitions after warmup, alternating order. Timing includes round-trip check and checksummed archive write/seal or indexed verified read. Serialization fingerprints compared outside timed regions.

| Receipt | Encoding | Write median ms | Read median ms | Scratch MiB | Allocated MiB |
|---|---|---:|---:|---:|---:|
| Thermal | JSON | 240.175 | 54.585 | 5.678 | 71.69 |
| Thermal | Hybrid binary | 36.082 | 16.483 | 3.158 | 75.14 |
| Ledger | JSON | 235.857 | 105.726 | 14.571 | 116.53 |
| Ledger | Hybrid binary | 122.787 | 44.470 | 9.942 | 159.55 |

## Native annual exports

All uncompressed ZIP dataset bytes match archived E4E2B exports, not ZIP container metadata. Three cases cover 28,512 physical hours including initialization.

| Case | Hours | Dataset parity | Archived native total s | Candidate native total s | Archived export-reconcile s | Candidate export-reconcile s |
|---|---:|---:|---:|---:|---:|---:|
| heating | 9,504 | 15/15 exact | 18.541 | 11.814 | 6.293 | 0.565 |
| e2b-envelope | 9,504 | 15/15 exact | 33.699 | 22.518 | 10.657 | 1.002 |
| e2b-buffer-coil | 9,504 | 15/15 exact | 97.304 | 59.837 | 29.726 | 2.498 |

Archived profile comparison, not a controlled paired timing experiment. Candidate native tests overlap one another and integrated qualification. Phase allocation is cumulative caller-thread allocation, not retained RAM.

| Case | Ref export-reconcile MiB | Candidate export-reconcile MiB | Ref Austrian projection s | Candidate Austrian projection s |
|---|---:|---:|---:|---:|
| heating | 2619.66 | 598.50 | 0.145 | 0.079 |
| e2b-envelope | 5113.29 | 1045.56 | 0.328 | 0.081 |
| e2b-buffer-coil | 13093.73 | 2314.96 | 1.014 | 0.246 |

## Resource and transaction tests

Final focused release compilation: zero warnings/errors, 457 inherited assertions; 26 standalone archive/resource tests, 20 inherited native fault/lifecycle tests in hybrid mode, 6 additional native adaptive-resource tests. Adaptive RAM and binary disk reproduce native 24-hour fingerprint; working budget HOLD and simulated quota failure publish no result and clean scratch. Existing destination ZIP protection, corruption/truncation rejection, post-reconciliation ZIP write cleanup, cancellation and disposal remain tested. Final release includes a RAM-only receipt-ownership guard restoring separate RAM AHU receipt list; long-duration disk campaign and native annual cases preceded this guard, whose disk branch is unchanged except a null conditional. Final release 24-hour RAM and disk repeats reproduce all five archived fingerprints. Codec-only benchmark uses final release production assemblies. Initial resource test-harness build had a naming conflict, corrected.

## Limits and admission

The remaining receipt tables (plant, AHU controller histories, coil, comfort, envelope and lighting) are JSON and may dominate scratch and serialization overhead. No complete binary conversion, deduplication of distinct Stage J vs J2 histories, compression, durable restart, true disk-full campaign, simultaneous lifecycle stress, full annual large-building native export, UI selector, or qualified model-derived resource predictor. Archive offset indexes, input calendars and some reporting structures continue to scale with calendar. The previous annual constant-winter fixture is not a realistic energy prediction. No monolithic compilation, full 22-case annual campaign, higher-count annual integrated building or Windows/Rhino qualification. The reproduction script was syntax-checked; actual qualification used equivalent direct build/execution commands. Production admission HOLD.
