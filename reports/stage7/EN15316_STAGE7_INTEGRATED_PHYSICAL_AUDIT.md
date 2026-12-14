# Stage 7 — Complete EN 15316 Integration Audit & Physical Closure

**Execution status: PARTIAL CLOSURE / INDEPENDENT SOURCE AUDIT INCOMPLETE.**

Date: 31 October 2026. Baseline SHA-256: `518a2578073b22460718c1aeebdefd332d6fd283e365f1d48bdda1025d2d16a5` (Stage 6G.3R1, 3,041 source ZIP files, CRC PASS).

This release implements an **integrated physical evidence gate and a correction to source-specific carrier ownership**. It does **not** assert full normative compliance with every equation, Annex, national profile or physically coupled subsystem of EN 15316. The word “Complete” in the user-specified stage goal is **not** a verified outcome.

## Physical and numerical boundaries reviewed

| Family | Existing executable route | Status and limitation |
|---|---|---|
| EN 15316-1, general | Stage 3C conservation contracts; owner-frozen boundaries | Present; no new exhaustive Annex-level revalidation in Stage 7 |
| EN 15316-2, emission | Stage 4B/4C monthly and hourly emitter delivery | Present; full multi-zone ISO feedback and owner disposition not independently demonstrated |
| EN 15316-3, distribution | Shared hydronic/distribution and auxiliary accounting | Open: device-level distribution losses, mixed service routing, and physical feedback not end-to-end certified |
| EN 15316-4-1, boiler | Stage 6A native boiler generation | No new original-standard quantitative parity in Stage 7 |
| EN 15316-4-2, HP | Stage 6B native HP/backup | Existing regression set, no full native annual multizone end-to-end qualification |
| EN 15316-4-3, solar / PV | Stage 6C solar production, PV and storage | Active; prevent re-posting total mixed tank discharge as solar and PV double credit |
| EN 15316-4-4, CHP | Stage 6D co-generation | Fuel must remain owned by generator, electrical co-product not deducted as thermal loss; native PV/CHP device-row lineage remains partial |
| EN 15316-4-5, district | Stage 6E district heating/cooling | Network-specific national energy factors remain approval / source contingent |
| EN 15316-4-8, local | Stage 6F2–6F4R3 | 749 Python/C# numerical tests; direct-room heating H5056 path; hydronic shared DHW service allocation remains blocked |
| EN 15316-4-10, wind | Stage 6G1–6G3R1 | 419 numerical tests; unresolved Annex C discrepancy; Austrian wind H5050 credit not authorized by available primary text |
| EN 15316-5, storage | Stage 6C6–6C9 unified tank | Physical shared heating+DHW tank supported, no fictitious fuel split; new Stage 7 carrier bijection strengthens the boundary |
| H5056/H5050 | Native source-qualified stages | Atomic scenarios supported conditionally; no universal shared-service normative fuel allocation or authenticated device-row PV/CHP lineage |

## Stage 7 concrete changes

1. **Bidirectional generator carrier ledger reconciliation** in `EawUnifiedStoragePhysicalEvidence.Validate()` (`src/IVANCALC.Eaw.Orchestration/EawUnifiedStoragePhysicalEvidence.cs`). The earlier validation compared device receipt totals against **only** aggregate carrier keys already present. An extra source-specific carrier receipt could be omitted from the aggregated final energy. The Stage 7 code rejects any nonzero shadow receipt, any unmatched aggregate carrier, and any unowned non-solar accepted heat. Backward compatible **zero** keys for absent carriers remain admissible (the native 6C7 ledger produces one key per carrier enum, including zero). It also rejects negative stored heat states.
2. **Integrated physical boundary validator** `Stage7IntegratedPhysicalClosureAudit.cs`: checks source-exact storage per climate and per zone, unique tank identity, SITE/REFERENCE frozen topology, complete 12 months, electrical 8760/8784 UTC continuity, first-law hourly AC and battery state closure, calendar matching across physical thermal and electric sources, monthly electrical reconstruction, and explicit national blockers. SITE and REFERENCE are alternative simulation climates: their energies are **never added together**.
3. **Opt-in native Calculate audit** in `At2025EawCalculationOrchestrator` and visible `EawOrchestrationResult.Stage7PhysicalAudit`. Only executes when physical storage or true hourly electrical evidence exists. Missing evidence is not replaced by zeros. No additional H5050 energy rows or PV/wind credits are created by this audit.
4. New Stage 7 standalone executable tests and updated frozen monolithic type census. The numerical and physical test fixtures are synthetic, not independently supplied certified national examples.

## Physics and ownership adjudication

* One physical tank inventory is conserved across heating and DHW deliveries. A mixed-source tank has no automatically assignable origin per delivered service. Fuel inputs are traced **per real generator** rather than by arbitrary heat fractions.
* Thermal storage balance per month: `E_start + Q_solar,accepted + Q_other,accepted = Q_heating + Q_DHW + Q_storage,loss + E_end`.
* Electrical AC bus balance per hour: `G_wind + G_PV + G_CHP + I_grid + D_battery = L_AC + X_grid + C_battery`.
* Battery internal energy: `SOC_next = SOC_before + C_AC - D_AC - loss_charge - loss_discharge` (where losses are AC-equivalent). All hourly entries and the monthly sums must agree.
* Existing H5056/H5050 results remain the national source of final/primary energy; the Stage 7 audit is **non-additive**. No fuel split or national credit is created merely because a physical balance closes.

## Tests in the working source tree

- **Stage 7: 26/26 PASS** (thermal carrier bijection, topology/climate, calendar, synthetic 8760-hour electric first-law and negative tampering tests).
- **Stage 6C.7/6C.8: 37/37 PASS** (including two 8760-hour shared thermal tank tests).
- **Stage 6C.9: 31/31 PASS**.
- **Stage 6G.3R1: 34/34 PASS**.
- **Stage 6G.3: 29/29 PASS**.
- **Stage 6G.2: 419/419 PASS**, from previously generated Python wind reference scenarios.
- **Stage 6F.2: 749/749 PASS**, from previously generated Python local-heating reference scenarios.
- **Stage 6F.4R3: 18/18 PASS**, positive synthetic H5056/H5050 EN48 calculation.
- Grasshopper monolithic stub: **0 errors, 0 warnings**; coldload: **135 GH components**, **2,391 source-defined types**, **0 external IVANCALC assembly references**.

These confirm regression compatibility for the listed cases. They do not constitute a final independent normative acceptance of every EN 15316 part.

## Source blockers and acceptance criteria

**B1 — H5056 mixed heating/DHW service final energy.** The common tank physically delivers source-neutral heat to two services, but an authoritative service-level fuel attribution method is not established. **HOLD**; do not allocate shares by heat delivery ratio. Close only after deriving and validating a nationally admissible service transaction that does not introduce fictitious generator ownership.

**B2 — Wind national credit.** No publicly verified clause-exact Austrian edition/Land-specific method allows automatic wind credit in H5050. **HOLD**; H5050 final/primary/CO2 unaffected.

**B3 — PV/CHP device lineage.** Meter/annual/monthly numerical totals are verified, but underlying H5056 individual native output rows are not authenticated for every generator. **HOLD** for universal device-owner closure; add producer-specific immutable IDs and source record references.

**B4 — Distribution and auxiliary flow.** No complete independent EN 15316-3 → ISO 52016 → emission feedback test covering multiple zones/partitions and all owner-specific pumps/fans. **HOLD**; requires cross-coupled dynamic tests, source traceability and physically governed heat/airflow routes.

**B5 — Native Rhino 8.** Linux .NET 8 strict stubs do not verify Windows Rhino loading, Grasshopper UI parameter authoring, actual energy simulation, file reopening or GHA install. **HOLD** pending native smoke and model tests.

**B6 — Cross-module standards completeness.** Not all EN 15316 clauses, Annex A national choices or independently measured equipment curves were independently re-audited in this Stage 7 transaction. Continue source/appendix crosswalk rather than infer completeness from build success.

**B7 — Real multi-device annual fixtures.** At least one independently supplied annual zone/plant/meter dataset across heating + DHW + cooling + renewables and SITE/REFERENCE is required before certification claims.

## Release claim

**Stage 7 hardening and integrated evidence audit implemented. EN 15316 complete system physical/normative closure remains PARTIAL.** The package deliberately fails closed for incomplete or contradictory evidence, preserves one physical owner of source energy, and does not silently declare the national remaining blockers solved.
