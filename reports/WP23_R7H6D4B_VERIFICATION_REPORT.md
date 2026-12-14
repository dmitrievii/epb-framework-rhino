# WP-23 R7H6 D4B — Physical ledger export and reporting reconciliation

## Status and baseline
Research candidate only. The previously unfinished D4A source and successful 406/406 test log were recovered in the working tree. No D4A release ZIP existed; this release and patch are cumulative from the locked D3D archive, including both D4A and D4B. The combined final build uses .NET SDK 8.0.423 and ordinary Grasshopper API stubs, Debug configuration. It succeeded with zero warnings and errors; final coupled test executable exit code 0, **421/421**, comprising 392 inherited D3D checks, 14 D4A checks, and 15 D4B checks. The first D4B extended test compilation had a local-variable name collision; it was corrected before the successful final build. The broad independent suites and annual tests from D3D were not rerun for this release. Rhino/Windows and monolithic builds were not exercised.

## D4A native Calculate
The explicit R7H6PHYSICAL calculation route binds a research-only EPB Model to the canonical Assignment Plan snapshot. Physical request and source fingerprints are checked. Run=false exposes preflight without dispatch; holds/cancellation return no accepted result. No legacy fallback. The 24-hour native headless fixture builds a two-zone hourly model, uses typed supplemental shared wall ownership and hydronic passport, and calls the actual Calculate component with stub data access. Delivered heating 5.7140830288918485 kWh; max matrix residual 9.96515154838562e-08 J. This is not a test of Rhino Building Creator geometry.

## D4B evidence schema
`ivancalc.r7h6.physical.v1`. The accepted result carries a source weather calendar and an accepted-evidence fingerprint for the exported physical data projection. The Result Export V3 component appends a generic Physical Result input, retaining old port indices; legacy Result becomes optional. The physical branch requires matching model, completed execution, no legacy Result or Trace, and ZIP Evidence Bundle format. Run=false validates without writes. Explicit file path, existing parent directory; write temporary file then move without overwriting. Legacy branch remains unchanged when the new input is absent.

Files in physical bundle:
- manifest.json: schema, route, model identity, variant, snapshot/execution/accepted-evidence digests, hour counts, sign/unit/basis metadata, no national compliance claim.
- summary.json: reporting, initialization and all-period carrier totals; monthly and per-device reporting totals; residuals.
- preflight.json: resolved sources and diagnostics.
- hourly/ledger.jsonl: full accepted ledger hour rows including signed postings, carrier and zone quantities, AHU moist-air balance receipts where present.
- hourly/thermal.jsonl: accepted thermal state and initialization flags.
- hourly/comfort.jsonl, lighting.jsonl, envelope.jsonl, coil_water_side.jsonl: accepted auxiliary receipts, empty when absent.
- hourly/calendar.csv, postings.csv: explicit source timestamps, interval starts, initialization flags and signed substep postings.
- reporting/monthly_carriers.csv, device_carriers.csv: physical purchased carrier aggregates.

Only Carrier postings are purchased energy. Reconcile them independently against per-hour carrier dictionaries, reporting-month and device aggregates, and reporting plus initialization against full-run totals. Signed zone terminal and ambient thermal flows are reconciled against actual thermal matrix deliveries. Source month is local interval start, corrected for interval-end/midpoint weather metadata. Initialization rows are retained in physical evidence and excluded from reporting aggregates. No annualization or normative factors are applied. Fingerprint is an in-memory integrity guard over the exported accepted-state projection, not a digital signature or independent archival checksum of every file. It does not include all original plant trials or all native ventilation receipts.

## Actual final fixture
- Accepted/reporting hours: 24; initialization hours: 0.
- Purchased carrier energy: 1.428520757222962 kWh.
- Delivered heating: 5.7140830288918485 kWh.
- Maximum ledger node residual: 0 kWh.
- Maximum thermal matrix residual: 9.96515154838562e-08 J.
- Monthly/device/hourly purchased energy reconciled to the postings, ZIP parsed back, calendar and manifest coverage correct.
- Preflight-only, foreign model, changed ledger, unsupported format, competing legacy Result rejected. Run=false creates no file; existing file is not overwritten; no temp file remains after test.

## Limitations and next gate
Native Rhino wiring and old saved GH document migration not tested. Supplemental equipment passports remain necessary. No independent full-year D4B combined calculation, multi-month or nonzero-initialization export fixture, active AHU export fixture, memory stress or separate national reporting calculation. Existing D3D initialization/calendar regressions still execute in the coupled suite, but do not establish annual D4B export qualification. Export serializes the accepted evidence projection for fingerprinting and may incur additional memory overhead at annual scale. The physical schema is intentionally separate from legacy V3; existing Result charts, energy certificates and web visualizer must not assume compatibility until mapped. Format only ZIP; legacy CSV/JSON/PDF choices hold on this branch. Existing inherited hydraulic, AHU, HF1 and authoring limitations remain. E-stage should qualify the combined native route and reporting reconciliation before production admission; national H505x reporting must be separate and source-labelled, not force equality with a different calculation boundary.
