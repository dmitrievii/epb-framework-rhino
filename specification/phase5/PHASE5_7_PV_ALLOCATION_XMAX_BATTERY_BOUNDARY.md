# Phase 5.7 — H 5056 §12 photovoltaic allocation, xmax and battery boundary

Release candidate: `0.6.0-alpha.85-phase5.7-h5056-pv-allocation-xmax-battery-boundary`.

## Scope

- H 5056-1 §12 Eq. (197)–(222).
- Three-part PV topology: `PPK,SolG`, `PPK,Komp`, `PPK,Opt`.
- Residential 24 h `xmax` boundary: 0.60 without electrical storage / 0.70 with electrical storage.
- Compensation-only Path 2 isolation from Solargebot and optimization PV.
- Direct-electric DHW storage topology for the four H 5056-2 PV equipment rows.
- H 5056 → H 5050 canonical PV allocation ledger.
- Battery dispatch remains source-open; presence affects only the legally sourced `xmax` branch.

## Findings

- `AUD-H5056-031`: repaired — PV presets now include direct-electric DHW storage and execute Eq. (35).
- `AUD-H5056-032`: repaired — no implicit `xmax=1`; residential 24 h 0.60/0.70 is materialized.
- `AUD-H5056-033`: repaired — SolG/Komp/Opt are independent typed flows and Path 2 consumes Komp only.
- `AUD-H5056-034`: retained source-open — no battery SOC/efficiency/dispatch model is invented.
- `AUD-H5056-035`: retained source-open where `PPK,Opt>0`; explicit optimization power is a named reconciliation because `xOpt` is not printed.
- `AUD-H5056-036`: retained validation limitation — H 5056-2 publishes no §12 intermediate oracle.
- `AUD-H5056-037`: repaired — H 5056 no longer emits a false zero usable-PV ledger and H 5050 consumes the same partitioned boundary.
- `AUD-H5056-038`: numerically materialized through the already-canonical three-part GH authoring contract.
- `AUD-TEST-H5056-007`: repaired for this scope by dedicated scalar and end-to-end discriminators plus Phase-5.7 GH identity checks.

## Fail-closed rules

1. Legacy aggregate `PhotovoltaicGeneration` is rejected by production allocation (`EAW-H5050-PV-033`).
2. PV with unresolved legal `xmax` is rejected (`EAW-H5050-PV-032`).
3. Non-residential PV without a typed legal-use category is rejected rather than assigned a guessed cap (`EAW-H5050-PV-XMAX-NWG`).
4. Battery charge/discharge/SOC remain zero/not-source-closed until an authoritative battery algorithm is available.
5. H 5056-2 total-PV examples are represented by an explicit validation reconciliation only; Part-2 targets are never read.
