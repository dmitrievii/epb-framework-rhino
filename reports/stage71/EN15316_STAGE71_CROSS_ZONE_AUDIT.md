# Stage 7.1 — EN 15316-3 / EN 15316-2 / ISO 52016 Cross-Zone Physical Closure

**Release status: PHYSICAL CROSS-ZONE HARDENING COMPLETED FOR THE SUPPORTED, FROZEN HYDRONIC HEATING TOPOLOGY; FULL EN 15316-3 NORMATIVE COVERAGE REMAINS PARTIAL.**

## Source provenance and baseline

- Base: `IVANCALC_Eaw_EPB_EN15316_STAGE7_INTEGRATED_PHYSICAL_AUDIT_PARTIAL_FULL_SOURCE.zip`, SHA-256 `356f67fcf3d8482e0c2d11b6fd08f75aa94cf618dcdee9ef3da3adcf18386476`, 3,058 ZIP entries, CRC PASS.
- Primary standard text available: BS EN 15316-3:2017 (`BS EN 15316-3-2017.pdf`, 42 pages), particularly §5–§6 distribution heat flux and pump auxiliary energy. Existing source labels EN3-3 Eqs (3), (5), (7), (8)–(9), (11)–(13), (17)–(19) are preserved. EN 15316-2:2017 handles emitter delivery. ISO 52016-1 supplies zone temperatures and load feedback.
- Additional EN3-3 source files or Python independent verification fixtures were **not** newly uploaded for this stage; existing tests and the original standard remain evidence, not an assertion of exhaustive clause-level conformity.

## Findings / fixes

### F1 — System source overwrite (fixed fail-closed)

`StageGEn15316Part3ThermalFeedbackRuntime.Apply` previously overwrote existing `AdditionalSystemConvectiveHeatWatts` and `AdditionalSystemRadiantHeatWatts` arrays with pipe/pump heat from the source dispatch. If another physically sourced system had written those slots, the heat would silently disappear; adding instead would risk double counting without an immutable upstream device owner. New **EN3-5B-077 to 079** checks compare per-zone axes, reject nonfinite values and reject any nonzero pre-existing unowned system heat. Explicit all-zero arrays are accepted, matching the no-other-owner authoring case. This limitation must be lifted only via a future multi-source device-identified aggregation mechanism.

### F2 — Cross-zone / per-hour receipt integrity (fixed)

New `VerifyCrossZoneHourlyClosure` is invoked on the **final committed** plant, never on candidate iterations. It replays the distinct physical pipe IDs and pump IDs; verifies each hour's pipe heat against its unique source loss and each pump's electrical/thermal split against its hydronic owner; rebuilds each zone's signed convective and radiant heat [W] from accepted receipts [kWh] and the actual solver time step [h]; and compares every reported room/hour entry. Source-owned heat from a pipe in an unconditioned space cannot be assigned to a conditioned room. Full signed quantities are retained (no `abs()` or clipping). Country-level H505x posting is unchanged.

Compared with previously implemented annual sums, this detects a *compensating* wrong-zone transfer that leaves the building-wide yearly total unchanged.

### F3 — Premature fixed point on temperature (fixed)

`StageGEn15316SourceChainRuntime.Execute` previously used room/return-temperature convergence to break the iteration, but the mandatory final acceptance condition omitted that criterion. After its 16th pass it could accept a still-changing zone/return temperature if the room power and energy residuals were small. A single `IsNumericallyConverged(...)` predicate is now reused both at loop break and final commitment. Under the sourced Stage5B thermal-feedback topology it requires maximum room-power change ≤1 W, terminal difference ≤0.002 kWh, and **maximum room/return temperature change ≤0.015 K**, with finite nonnegative values. This tolerance is inherited from the existing implementation and is a numerical algorithm tolerance, **not** an EN 15316-3 normative limit.

## Validated execution route

`Zone Manager frozen circuit/source/pipe/pump inventory → StageGEn15316SourceChainRuntime.Resolve → Dispatch candidate → StageGEn15316Part3ThermalFeedbackRuntime.Apply → ISO 52016 (same coupled zone model, not standalone additional heat) → room temperature / emitter delivery → return-water update → fixed point → committed plant → thermal feedback Audit → StageGEn15316Part2BuildingLedger (single pump device owner).`

The production test fixture has **two dynamically coupled zones** with distinct conditioned/unconditioned pipe routing, a shared pump, water emitters, and real `StageCCalculateRuntime.Execute`. Test tampering shifts a portion of heat to the other zone while preserving the building-wide total: this now rejects the receipt.

## Tests in working tree

| Test | Observed |
|---|---|
| Stage 7.1 two-zone source/ISO/emitter/cross-zone suite | 343/343 PASS |
| Stage 7 integrated physical audit | 26/26 PASS |
| EN 15316-3 selected physical equations / pumps | 28/28 PASS |
| EN 15316-5 shared plant / heating + DHW | 31/31 PASS |
| .NET 8 Grasshopper monolithic API-stub build | 0 errors, 0 warnings |
| Monolithic API-stub cold-load | 135 GH components, 2,391 source-defined types, no external IVANCALC DLL |

The 343 count is a **cumulative** test assertion count for the existing Stage4C2/4C3/5A–5F scenario extended by the new Stage 7.1 checks, not 343 wholly new tests. The source-type roster is unchanged; compiler-generated assembly types increased from 4,027 to 4,029.

## Remaining blockers to complete Stage 7.1 / EN 15316-3

1. **Scope:** The proven coupled route is opt-in **hydronic heating** for frozen single-source plants with explicit common pumps, pipe inventory, and emitters. It does not demonstrate all multizone cooling/reversible or air-handler distribution topologies, DHW recirculation/transient tapping, multiple shared networks, or arbitrary three-way hydraulics.
2. **National energy:** The physical pump/distribution heat feedback intentionally does **not** write H5056/H5050 energy rows; authenticated source/exclusive ownership is still required for national posting. Mixed heating/DHW shared-source attribution remains blocked rather than assigned arbitrary fuel fractions.
3. **Other additional system heat:** Current solver boundary lacks a device-identified multi-owner system-heat aggregator. Nonzero existing source terms must fail closed instead of being overwritten or counted twice.
4. **Normative completeness:** Not every formula, Annex A national input decision, Annex B optional table or certified manufacturer dataset for EN 15316-3 is independently validated. The original 2017 normative text takes precedence over secondary prEN2014/CEN/TR worksheets.
5. **Real integration:** No Windows/Rhino 8 Grasshopper install/UI/zone-model persistence tests; no separately supplied measured annual multizone reference fixture.

## Claim

This release closes specific observed **cross-zone first-law and source-ownership defects** and adds a stricter source/ISO fixed-point acceptance test. It is **not** a claim of comprehensive EN 15316-3 normative certification or complete all-services thermal closure.
