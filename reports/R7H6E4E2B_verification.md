# WP-23 R7H6 E4E2B — Experimental disk-backed accepted evidence

## Architecture and scope

Adds explicit caller-owned AcceptedEvidenceArchive and AcceptedReceiptBuffer<T>. The archive uses private temporary files with offset/length indexes, append-only revisions, UTF-8 JSON serialization, a serialized round-trip equality gate and SHA-256 record integrity on every read. Public result access is IReadOnlyList; detached deserialized objects cannot alter the accepted evidence. Finite double precision values and the canonical diagnostic floating-point values are qualified. Noncanonical NaN payload bits are not a qualified contract. The archive is single-use and ephemeral, not a durable recovery journal. The caller must keep it alive while consuming results and dispose it afterwards. No automatic disk mode or Grasshopper UI selection.

The new CalculateDiskBacked and ExecuteDiskBacked APIs route thermal, plant, ledger, controller, AHU, water-side, comfort, envelope and lighting receipt collections through the disk-backed buffer. Stage J supply history is released as hours commit and can be reconstructed from J2 where applicable. Some receipts are duplicated across controller and physical result tables; revised ledger records append rather than overwrite. Source calendar and precomputed lighting preparation remain resident; the index itself scales with row count. Existing physical equations and acceptance tolerances unchanged. Existing ZIP publication writes a temporary file and moves it to a nonexisting final destination after successful validation/serialization. No new public exporter schema. Existing national reporting GroupBy and annual/monthly materializations remain; bounded-memory export of very large models is NOT qualified.

## Integrated paired measurements

24 zones, 382 nodes, 38 walls, 24 heating emitters, 12 AHUs, shared heat pump and sequential buffer; constant 5 C winter conditions. The 24 h memory reference is historical, 168/744 h are fresh same-candidate memory vs disk. Timings overlap other work, include coupled calculation and reconciliation, exclude result hash generation/native export. Post-GC whole-process memory, not exact heap census; peak working set includes process startup. Disk bytes include obsolete revisions and duplicate controller histories.

| Hours | Memory s | Disk s | Memory post-GC MiB | Disk post-GC MiB | Memory peak MiB | Disk peak MiB | Disk MiB | Parity |
|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 24 | 1.867 | 2.024 | 79.44 | 79.46 | 376.39 | 380.90 | 4.52 | 5/5 |
| 168 | 5.504 | 7.272 | 87.34 | 79.96 | 396.86 | 394.77 | 31.68 | 5/5 |
| 744 | 16.531 | 20.987 | 118.04 | 81.17 | 427.04 | 397.99 | 140.37 | 5/5 |

## Annual integrated qualification

Completed 8,760 hours with all five hashes identical to archived E4E2. No fresh full-year memory-mode rerun. Observational wall time; no statistical performance admission.

| Metric | Archived compact memory | Disk |
|---|---:|---:|
| Hours | 8760 | 8760 |
| Seconds | 161.2558088 | 232.6378661 |
| CpuSeconds | 229.69 | 285.22 |
| Carrier | 55938.68692572183 | 55938.68692572183 |
| Heating | 161592.32165414933 | 161592.32165414933 |
| Coil | 10512.000000000531 | 10512.000000000531 |
| Water | 14306.690761168134 | 14306.690761168134 |
| Charge | 4590.639819684615 | 4590.639819684615 |
| Discharge | 3949.0031881833843 | 3949.0031881833843 |
| ThermalResidual | 4.4714221303365775e-07 | 4.4714221303365775e-07 |
| LedgerResidual | 1.709743457922741e-14 | 1.709743457922741e-14 |
| AllocatedBytes (MiB) | 58196.446 | 70156.557 |
| PeakWorkingSetBytes (MiB) | 870.215 | 418.582 |
| ManagedAfterCollection (MiB) | 549.735 | 100.382 |
| DiskBytes (MiB) | 0.000 | 1653.432 |

## Native annual export and reporting

| Case | Accepted hours | Byte-identical entries |
|---|---:|---:|
| heating | 9504 | 15/15 |
| e2b-envelope | 9504 | 15/15 |
| e2b-buffer-coil | 9504 | 15/15 |

Heating and envelope compare archived E4E2 exports; buffer-coil compares archived E4D2. Exact uncompressed datasets, not ZIP container metadata.

## Direct and native fault injection

16 standalone archive checks plus 20 native/direct probes. Includes detached read, order, boundary double, revision, sealed writes, checksum mismatch, truncated record, unsupported lossy DTO, disposal, no overwrite, corruption rejection before publication, pre-cancellation, stale preflight, cancellation after accepted hour, corrupt-ledger reconciliation failure, failure during ZIP serialization and rejecting reuse without invalidating previous results. Initial deliberately lossy DTO probe used a getter that serialized identically after round trip; corrected fixture and reran 16/16. Final focused build and 457 assertions pass, and the final-source 24-hour integrated run reproduces all five fingerprints and removes its spool on disposal. Timing and annual native runs preceded final private-directory permission and archive-reuse guards; final probe validates these guards. Windows permission/handle behavior is not yet verified.

## Admission limits

Experimental opt-in only. No durable reopen after process exit, process-crash cleanup, disk-quota/free-space admission, disk-full fault injection, concurrent lifecycle/disposal stress,. Existing report materializations, repeated reads, serialization round-trip CPU overhead and append-only ledger revisions remain optimization targets. The 64 MiB record cap applies to encoded records; disk indexes and annual sources are not constant size. Full 22-case campaign, large-building annual native export memory, monolithic build and Windows/Rhino remain outstanding. No physical tolerance relaxed. Overall production HOLD. Reproduction script syntax checked, actual campaign uses direct equivalent commands.
