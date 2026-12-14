# Stage 6E.1 — EN 15316-4-5:2017 Normative Audit & Frozen District Energy Contract

## Basis and status

**Primary text:** `BS EN 15316-4-5-2017.pdf` (32 pages), read from the user library. It governs **district** heating, cooling and other district energy carriers; this is **not** EN 15316-4-4 on-site CHP generation. EN ISO 52000-1:2017 (M1-7) and EN 15316-3 (M3-6) are normative interfaces.

**Python baseline:** `BS_EN_15316_4_5_2017_v1.0_final_audit_validated.zip`, located in `Library/EPB Rhino`, metadata size 153,885 bytes. Attempted materialization in the current session returned `This Project file does not have an authorized raw-byte materialization path.` Therefore **Python package content, version markers, tests and cross-language parity could not be independently checked**. The Python archive is **not embedded or represented as tested** in this release.

**C# result:** `En15316Part45FrozenDistrictEnergyContract` in EPB Core. A contract and validator only. No district indicators are numerically executed. No existing H5056/H5050 calculated carrier, CO₂ or electricity lines are overwritten. Frozen authoring is `ZONE_MANAGER:`-originated by contract, but the user-facing Zone Manager editor has **not yet been connected**.

## Normative inventory

- Equations `(1)`–`(22)` are individually registered in `audit_inventory/en15316_4_5/equation_inventory.csv`, all **not_yet_implemented** numerically by design in Stage 6E.1.
- Tables 1–4 and A.1–A.11 / B.1–B.11 are classified in `table_inventory.csv`, Annex B strictly **informative**.
- Clauses, methods, cross-standard interfaces and source blockers are in separate machine-readable CSV inventories. Inventories are references, **not** declarations of complete normative compliance.
- Formula bodies in PDF plain-text extraction are not reliable; original page rendering / formula verification is a prerequisite for Stage 6E.2.

## Frozen architecture and physical boundary

1. **External utility / district system** has its own district network ID, supplier ID, boundary ID and delivery-meter ID. It must never be silently treated as an on-site CHP, boiler, heat pump, chiller or PV generator.
2. **Method**: `SimplifiedSingleOutput`, `SimplifiedMultiOutput` or `Detailed` selected explicitly. Multi-output requires distinct metered export and a source-verified export weighting. Detailed network CHP methods are explicit, including power bonus, power loss, Carnot, alternative production, residual heat and power-loss reference.
3. **Period evidence**: unchanged measured existing system ≥3 years; demonstrably changed system ≥1 year; otherwise explicit design scenario with no fabricated measured history.
4. **Source factors**: typed nonrenewable, renewable, total primary and CO₂ factors. Provenance must be supplier-verified, national/M1-7, or *explicitly opted into* informative Annex B. CO₂ is stored in **kg/kWh** (published Annex B tables use **g/kWh**).
5. **Annex B discrepancy**: Table B.2 has source rows in which the printed `fPtot` differs from `fPnren + fPren`. The frozen contract **never overwrites** an original table value to force arithmetic closure. A deviation must carry a source reference for audit; national-policy adjudication remains required before numerical weighting.
6. **Ownership**: external generation, district network pumps and building-side pumps have distinct immutable IDs. M3-6 network losses and building distribution losses cannot be silently double-counted.
7. **Building interfaces**: downstream H5056/H5050 receives only later verified supplier/network indicators and separately metered delivery; no independent replacement of Austria-specific primary or CO₂ factors occurs in Stage 6E.1.
8. **Single canonical calculation branch**: the contract freezes selected methodology; do not implement a separate parallel normative-literal calculation when the original conflicts with physical conservation.

## Source conflicts, limitations and next milestone

See `source_blockers_and_conflicts.csv` for explicit cases: CO₂ unit conversion, contradictory Annex B factor rows, invalid double-booking of networks/exports, measured-period requirements, Python ZIP availability and formula images.

**Stage 6E.2:** visually verify the formula bodies of EN 15316-4-5, cross-check actual Python v1.0 after obtaining its bytes, implement numeric `(1)`–`(22)` with source-backed method selectors, independent dimensional and conservation checks, and external CHP allocation when required. No unverified factor defaults.

**Stage 6E.3:** atomic district network posting into national H5056/H5050, with explicit physical-owner matching, M1-7 factor precedence and no duplicate external network loss or on-site CHP/PV export.

**Not validated:** complete numeric EN 15316-4-5, Python v1.0 test count, full native Rhino 8 operation, Austrian certification readiness and on-site district integration through actual Zone Manager UI.
