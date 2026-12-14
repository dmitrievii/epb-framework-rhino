# AT2025 Reconciled Interpretation Profile — Phase 1

**Profile:** `AT2025-Reconciled-Interpretation-Profile`  
**Version:** `1.1-phase1`  
**Status:** `FOUNDATIONS_AND_CROSS_STANDARD_CONTRACTS`

Phase 1 is the first production repair against the Phase-0 immutable oracle. It changes only foundational and cross-standard contracts that were source-, cross-standard-, or explicit digital-policy resolved. It does **not** replace the audited H 5056/H 5058 proxy branches and does not claim numerical acceptance.

## Implemented decisions

- `AT25-X-001` — B 8110 monthly time basis: usage days × daily usage hours. Calendar hours remain audit-only.
- `AT25-X-002` — H 5050 Eq.(9): residential B 8110-5 reference air-change rate and standardized `BGF × 2.6 × 0.8` reference volume.
- `AT25-X-003` — H 5056 `dHeiz` and `fH` are separate quantities; Eq.(59)–(63) are materialized without annual-day redistribution.
- `AT25-H56-002` — zero denominator / missing next-positive-gamma cases fail visible rather than manufacturing a value.
- `AT25-VAL-002` — immutable Part-2 oracle is isolated from production source by a static gate.

## Partially implemented decisions

- `AT25-X-004` — H 5057/H 5056 energy levels are typed; `QSt,RLT` is correctly retained as useful energy, but exact H 5056 final-energy conversion and Eq.(258) auxiliary remain open.
- `AT25-VAL-003` — broad H 5050/H 5056/H 5058 source-closure flags are downgraded, while complete UI/report claim separation remains a later governance task.

## Phase-1 cross-standard contracts

See `AT2025_PHASE1_CROSS_STANDARD_CONTRACT_REGISTER.json`.

Key boundaries are now explicit:

`B8110-5 usage → B8110 time`  
`B8110-5 residential usage → H5050 reference ventilation`  
`H5056 dHeiz → H5057 operating periods`  
`H5057 QH,RLT,SO [USEFUL] → H5056 §11 typed boundary; Eq.(178) maps Qlh=QH,RLT,SO, but no room-demand injection is allowed`  
`H5057 QLF,h [AUX_ELECTRICITY] → H5056 Eq.(244) auxiliary ledger and QHEB/QHTEB`  
`H5057 QSt,RLT [USEFUL] → H5056 typed boundary, final conversion still fail-visible`  
`H5057 QC,RLT,SO [USEFUL] → H5058 typed boundary`

## Still intentionally open

The Phase-0 open decisions remain open unless listed above. In particular Phase 1 does not resolve:

- B 8110 Eq.(34), Eq.(48), Eq.(62), wintergarden, transparent insulation or high-altitude Eq.(7)/(8);
- H 5050 real/reference/allowable gain-state conflicts, exact BGF=1000 boundary, NWG §7.2.7 production route or H5050-2 NWG overlay;
- H 5056 `theta_ed/theta_gr`, no-RLT extra ventilation, solar limiting referent, PV `xOpt`, Eq.(258) humidifier airflow basis;
- H 5057 20/22 °C basis, VVS time semantics, cooling correction sign, generic moisture recovery;
- H 5058 multi-machine, monthly-generation and full pump/rejection topology.

## Claim boundary

Phase 1 may be described as **foundational contract repair**, not as normative numerical closure. The immutable Phase-0 oracle remains unchanged and production has no read path to its expected values. A Windows/.NET compiled gate is required before this branch can become the next executable baseline.
