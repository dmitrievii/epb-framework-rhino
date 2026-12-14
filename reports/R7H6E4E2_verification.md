# WP-23 R7H6 E4E2 — Accepted-hour memory architecture

## Scope

The E4E1 24-zone, 382-node, 38-shared-wall synthetic building has 24 heating terminals, 12 AHUs, six hydronic coils and six steam humidifiers, one 60 kW shared heat pump and one 500 L sequential buffer. The long-duration fixture uses constant 5 °C winter conditions, no seasonal cooling or initialization replay. Its direct coupled calculation excludes native evidence export and national reporting. Separate two-zone native annual cases exercise these export contracts.

The E4E1 source lock passed before edits. The two modified production projects (ISO 52016 and Grasshopper with API stubs) were compiled against unchanged compiled dependencies. SHA-256 comparison confirms exactly those two production DLLs changed. An additional test harness build verifies the compact receipt contract; its only differing DLL is the test assembly. No fresh monolithic solution or Windows/Rhino build.

## Implementation

The adaptive matrix path packs accepted zone/surface/wall dictionaries into immutable run-local shared layouts with ordinal lookup and insertion-ordered private arrays after accepted-hour callbacks. The original trial dictionaries and legacy entry points remain unchanged. Numeric values and per-wall temperature arrays are retained without precision conversion. Packed maps implement the original IReadOnlyDictionary contract. Public key views are read-only and backing value arrays are not exposed. The run-local posting endpoint pool canonicalizes equal strings and exact-sized arrays at plant commit and after ventilation/lighting augmentation. No global string interning or physical-value deduplication. The ledger remains an ordered sequence of complete posting objects.

Water-side reconciliation indexes one committed hour at a time, consumes the chronological accepted water sequence, removes matched entries and rejects duplicate, missing, mismatched or leftover receipts. This strengthens one-to-one matching without changing the 1e-9 kWh comparison tolerance. Direct UTF-8 JSONL serialization avoids allocating the complete UTF-16 row and retains the platform newline convention, ZIP entry names and atomic publication behavior. The existing exporter was already row-streaming. No disk-backed accepted-hour archive or online reporting accumulator is introduced. All accepted evidence remains resident in memory.

## Matched integrated measurements

Single process observations with DOTNET_PROCESSOR_COUNT=4, caller-thread phase profiler disabled. Process post-GC managed memory includes other live objects, not an isolated heap census of the result. Peak working set includes startup/inherited tests. Measured region is the coupled calculation before digest generation. Other qualification processes overlapped part of the timing campaign; runtime is observational, not statistical admission. Allocation traffic includes worker threads.

| Hours | E4E1 s | E4E2 s | E4E1 allocated MiB | E4E2 allocated MiB | E4E1 peak MiB | E4E2 peak MiB | E4E1 post-GC MiB | E4E2 post-GC MiB | Hashes |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 24 | 1.916 | 1.867 | 288.62 | 288.96 | 378.46 | 376.39 | 80.25 | 79.44 | 5/5 exact |
| 168 | 5.764 | 5.802 | 1242.71 | 1244.74 | 395.73 | 396.05 | 91.56 | 86.96 | 5/5 exact |
| 744 | 17.348 | 15.830 | 5052.35 | 5063.19 | 444.91 | 427.85 | 136.05 | 118.02 | 5/5 exact |

## Full-year qualification

The candidate completes 8,760 accepted hours. All five complete result hashes match the archived E4E1 full-year run. That reference was not freshly rerun; memory and wall-time comparison is historical and observational. Both runs retain all evidence.

| Metric | E4E1 archived | E4E2 |
|---|---:|---:|
| Hours | 8760 | 8760 |
| Seconds | 161.0914752 | 161.2558088 |
| CpuSeconds | 229.37 | 229.69 |
| Carrier | 55938.68692572183 | 55938.68692572183 |
| Heating | 161592.32165414933 | 161592.32165414933 |
| Coil | 10512.000000000531 | 10512.000000000531 |
| Water | 14306.690761168134 | 14306.690761168134 |
| Charge | 4590.639819684615 | 4590.639819684615 |
| Discharge | 3949.0031881833843 | 3949.0031881833843 |
| ThermalResidual | 4.4714221303365775e-07 | 4.4714221303365775e-07 |
| LedgerResidual | 1.709743457922741e-14 | 1.709743457922741e-14 |
| AllocatedBytes (MiB) | 58067.715 | 58196.446 |
| PeakWorkingSetBytes (MiB) | 1086.922 | 870.215 |
| ManagedAfterCollection (MiB) | 756.375 | 549.735 |

## Native annual export

| Case | Candidate accepted hours | Byte-identical ZIP datasets |
|---|---:|---:|
| heating | 9504 | 15/15 |
| e2b-envelope | 9504 | 15/15 |

The complete uncompressed content of every ZIP dataset is compared, not the ZIP container bytes (metadata/compression can differ). The report JSON includes all dataset SHA-256 digests.

## Direct compact contract

The opt-in check confirms shared key layouts across different fields/hours, immutable public key and value access, missing-key lookup semantics, coverage, and ordinal posting identity pooling. The 24-hour fixture has 8,688 endpoint occurrences and 130 distinct endpoint strings. Inherited assertions 457/457 pass. Initial focused test-harness compile failed on three local variable name collisions; renamed locals and clean rebuild passed. No production assembly changed between the timed runs and direct contract test.

## Limits and admission

All accepted thermal, plant, ventilation and ledger records are still retained. Plant and AHU receipts have not yet been comprehensively compacted. This increment does not establish bounded-RAM annual calculation or hundreds-zone annual integrated qualification. Water-side duplicate/missing guards are implemented; no dedicated injected-corruption campaign for this reconciliation helper was run. No full 22-case annual campaign, monolithic compilation or native Windows/Rhino verification. Reproduction script syntax checked; equivalent focused builds and direct execution commands used in the actual campaign. Overall production admission HOLD.
