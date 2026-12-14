# Stage 6G.3R1 — EN 15316-4-10 / Austrian Wind Credit Adjudication, PV/CHP Lineage & Hourly Electrical Dispatch

Date: 2026-10-31. Status: **PARTIAL PHYSICAL HOURLY CLOSURE; WIND NATIONAL CREDIT NOT AUTHORIZED; PV/CHP NATIVE DEVICE LINEAGE NOT PROVEN.**

## Baseline

Original complete source: `IVANCALC_Eaw_EPB_EN15316_4_10_STAGE6G3_UNIFIED_ELECTRICAL_BUS_H5050_OWNERSHIP_FULL_SOURCE.zip`, SHA256 `9fe0ad2ae54731f476b0cebf3c31d497a06682862d4d4066d39bb75478c1133d`, 3,028 files, CRC PASS. Full baseline source retained.

## Austrian rule adjudication (no invented credit)

- EN 15316-4-10:2017 §5 specifies *wind electricity production*, not its admissibility as an Austrian EPC national credit. The calculated production must not silently become PV under H 5056 §12 or §16.
- Official OIB overview https://www.oib.or.at/kernaufgaben/oib-richtlinien/ shows a state-specific transition between 2023 and 2025 editions, plus regional implementation/transition requirements. The applicable Land, legal effective date and transitional provisions need to be frozen before any normative national credit claim.
- OIB-Richtlinie 6:2025 and Leitfaden published by OIB at https://www.oib.or.at/richtlinien/oib-richtlinien-2025/oib-richtlinie-6/ and https://www.oib.or.at/richtlinien/oib-richtlinien-2025/oib-richtlinie-6-leitfaden/.
- Official current ÖNORM H 5050-1:2025-10-15 standard listing: https://www.austrian-standards.at/de/shop/onorm-h-5050-1-2025-10-15~p4487522 . Public description establishes scope, but **does not expose a clause-exact wind-credit algorithm**, allocation restrictions or acceptance test. A rule transferring PV credit to wind is **not justified** from the available primary material. The correct executable decision is **H5050 wind credit HOLD**; EEB, PEB, CO2 and PV-specific partitions are unchanged.
- This is not a claim that Austrian law universally excludes wind; it is a lack of documentary authorization for this specific module, jurisdiction and normative profile. Full textual access to the applicable norm and explicit decision is an unresolved source blocker.

## Code changes and executable input

1. `Stage6G3R1HourlyElectricalDispatch.cs` implements strictly opt-in physical dispatch with 8760/8784 UTC hourly samples, per-device technology/identity, declared source row keys and SHA-256 bound hourly series. No interpolation from monthly wind/CHP/PV data.
2. `Stage6G3UnifiedWindPvChpElectricalBus.Apply` accepts optional independent SITE/REFERENCE hourly series. At unchanged input, prior Stage 6G.3 behavior is unchanged. For hourly storage, the monthly no-storage meter inference is bypassed and the physical state is solved hourly before meter matching. The battery and generator roster must be identical for both climate states.
3. `At2025EawCalculationOrchestrator.Calculate` exposes the optional `EawCalculationRequest.NativeHourlyElectricalBusEvidence`; the output is `EawOrchestrationResult.HourlyWindPvChpElectricalDispatch`. This is an explicit native calculation request input, **not** a new Zone Manager GUI authoring control.
4. Total electrical output of **each device** is aggregated by month and must match its EN410 wind receipt or the existing H5056-origin aggregate PV/CHP carrier entry. Device IDs and source keys are unique. This provides falsifiable **declared lineage + numerical monthly closure**, **not independently authenticated direct native H5056 device-row lineage**. H5050 provides aggregate PV/CHP, which does not prove arbitrary individual device source IDs.
5. An optional physical battery obeys an explicit dispatch policy `DEMAND_FIRST_SURPLUS_BATTERY_THEN_EXPORT-v1`, nonnegative energy, finite capacity/rate limits, 0<efficiencies<=1, no grid charging, no simultaneous charge/discharge. Per-hour AC physical balance and annual balance including initial/final stored energy and AC-equivalent losses are checked. No arbitrary technology-priority split of battery energy, import or export.
6. Optional meter receipts `METER:` require 12 exact monthly import/export matches to the computed annual hourly dispatch. Source evidence strings are provenance declarations, not cryptographically authenticated external meter data.
7. All physical exports remain non-additive to national EEB, PEB, CO2. With wind selected, the previous `EAW-EN410-6G3-NATIONAL-WIND-HOLD` diagnostic remains and certification remains incomplete.

## Conservation equations, per one-hour timestep

Let `G = Wind + PV + CHP` and `D = physical AC demand`. Direct use `U = min(G,D)`, excess `S = G-U`, deficit `F = D-U`.

- Charge from surplus: `C = min(S, charge_power, (capacity-SOC)/eta_charge)`.
- Battery SOC after charge: `SOC' = SOC + eta_charge*C`, charging loss `(1-eta_charge)*C`.
- Discharge to load: `R = min(F, discharge_power, SOC'*eta_discharge)`.
- New SOC: `SOC_next = SOC' - R/eta_discharge`, discharging loss `R*(1/eta_discharge-1)`.
- Grid import `I = F-R`; grid export `X = S-C`.
- AC balance: `G + I + R = D + X + C`.
- Storage-system annual balance: `sum(G)+sum(I)+SOC_initial = sum(D)+sum(X)+SOC_final+sum(battery_losses)`.

Source boundary: gross device electrical outputs at the common AC bus. Charging/discharging efficiency losses are additional physical losses. The demand profile must explicitly include separately owned electrical auxiliaries; no automatic assignment to generator, battery or building load is inferred. No battery degradation, self-discharge, grid charging, deliberate curtailment, export limits, transformer efficiency, local-clock/DST normalization or economics are simulated.

## Tests / reproducibility

Tests in working source tree:
- Stage 6G.3R1 hourly + native SITE/REFERENCE test: **34/34 PASS**.
- Stage 6G.3 existing physical bus tests: **29/29 PASS**.
- Stage 6G.2 Python parity numerical wind: **419/419 PASS**, including 402 Python fixtures.
- Stage 6G.1 frozen wind contract: **54/54 PASS**.
- Stage 6F.4R3 native H5056/H5050: **18/18 PASS**.
- Final monolithic .NET 8 API-stub Grasshopper compilation: **0 errors, 0 warnings**.
- Final cold-load: **135 GH components, 4,022 assembly types, 2,389 source-defined types, 0 external IVANCALC references**; SHA256 source inventory `d027626ba7f08992091e24acbec3812294c1a684e968d22394ca3f6c1cd98041`.

The new tests cover two calendar lengths, storage loss, SOC constraints, no double dispatch, month sums against H5056/EN410, meter mismatch, checksum tampering, role swaps, device duplication, battery over-capacity and static SITE/REFERENCE topology. The successful native route is a **synthetic controlled fixture** and cannot establish actual physical performance or legal compliance.

## Known blockers / next stage

1. **National wind credit: BLOCKED**, because no clause-exact jurisdiction-specific authorized wind allocation has been established from primary source text. Do not infer from H5056 PV §12.
2. **Native individual PV/CHP device lineage: PARTIAL.** Existing H5050 §16 carries aggregate monthly generation. Device-specific native H5056 rows need authoritative producers and identifiers; the current source checks uniqueness, SHA of supplied series, declared row key and matching monthly aggregates, not native source-row authentication.
3. **Hour-by-hour weather/production:** EN15316-4-10 itself is monthly. Physical hourly generation profiles must come from an independently documented 8760/8784 source. No synthetic annual wind trace is automatically generated.
4. **Native Zone Manager and Rhino 8 test:** Not implemented / not executed; Grasshopper API-stub is not a real Windows/Rhino acceptance test.
5. **National storage credit and timing:** Battery dispatch is a physical non-additive result. H5056 PV storage partition, grid-meter topology and legally allowed final-energy contributions are unchanged.
6. **Actual metered confirmation:** Test uses synthetic data only. No connected smart meter ingestion or externally attested meter evidence.
7. **Annex C EN 15316-4-10:** The unresolved simplified vs printed example difference from Stage 6G.2 persists; no coefficient was modified to force agreement.

For a full Stage 7 certification decision, obtain full OIB/H5050/H5056 primary material for the exact Land and edition, implement direct row-level H5056 PV/CHP lineage, native 8760 acquisition, plus Rhino8 verification. Until then, **release should be described as physically implemented, nationally incomplete**.
