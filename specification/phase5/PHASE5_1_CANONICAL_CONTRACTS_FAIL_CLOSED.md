# Phase 5.1 — H 5056 Canonical Contracts & Fail-Closed Foundation

Release: `0.6.0-alpha.79-phase5.1-h5056-canonical-contracts-fail-closed`

Status target: `PASS_CANONICAL_CONTRACTS_FAIL_CLOSED_FOUNDATION_NOT_NUMERICAL_RECERTIFICATION`

## Purpose

Phase 5.1 repairs the data-contract and source-readiness foundation identified by the Phase 5.0 rebaseline and the independent H 5056 audit. It deliberately does **not** repair or re-certify H 5056 numerical equation chains. The purpose is to make all later numerical repairs expressible without proxies and to make unsupported routes stop rather than borrow generalized defaults.

The implementation follows the dependency-repair W1 prerequisite: actual/virtual dwelling context, physical storage topology, H 5057→H 5056 air-heating transfers, PV three-part topology, humidifier technology/carrier, PV/electricity ledger boundary, surface-heating/envelope association and generator classification are typed before Phase 5.2–5.9 arithmetic changes.

## Normative contract basis

The contract changes are restricted to source requirements already identified in the AT2025 H 5056/H 5057 corpus:

- H 5056 Annex D requires a distinguishable actual dwelling-unit count and a virtual-unit path when actual count is unavailable.
- H 5056 heating/DHW storage routes require physical service/topology identity before Eq. (71) and Tables 29–34 can be repaired.
- H 5057→H 5056 carries `QH,RLT,SO`; the Phase-1 cross-standard profile also reserves a typed boundary for the H 5057 air-heating correction `Qcorr,h`. Phase 5.1 transports both but does not resolve the documented §11 sign/allocation ambiguity.
- H 5056 §12 Eq. (197) distinguishes `PPK,SolG`, `PPK,Komp` and `PPK,Opt`. A scalar total-plus-Boolean public contract is therefore insufficient.
- H 5056 §14 Tables 61–62 distinguish evaporative topology/control and multiple steam technologies/final-energy sources. A coarse evaporative/steam flag is insufficient.
- H 5056 Annex A requires an association between a surface-heating emitter and the affected envelope surface before the transmission correction can be applied.
- H 5056 §18 default selection requires a generator classification boundary that can carry fuel/type/year semantics rather than a generic efficiency fallback.

No Part-2 target value is used to define these contracts.

## 1. Monotonic H 5056 readiness

Phase 5.1 replaces independent closure booleans with an ordered state:

1. `Blocked`
2. `TypedContractComplete`
3. `SourceInputsClosed`
4. `EquationChainRecertified`
5. `Part2NumericallyAccepted`

`ExecutionAllowed` is orthogonal: a route may be executable while still not normatively closed. `NormativelyClosed` requires both `EquationChainRecertified` or higher **and** `ExecutionAllowed=true`.

All Phase 5.1 H 5056 preset metadata is capped at `TypedContractComplete`. Therefore `SourceInputsClosed`, `EquationChainRecertified`, `Part2NumericallyAccepted` and `NormativelyClosed` are false for every full H 5056 preset in this release.

## 2. Generalized pre-balance fallback removed

`H5056HeatingDhwCatalog.ResolveForCalculation(...)` is removed. The obsolete `CompleteUsefulDemandInterface(...)` compatibility API is also removed; Phase 5 does not preserve the superseded source/binary interface.

A preset may enter H 5056 pre-balance only when one of these explicit routes exists:

- independently transcribed `H5056DhwLossCatalog` row; or
- explicit `PreBalanceParameters` attached to that preset.

Phase 5.1 inventory:

- 22 H 5056 presets registered;
- 16 have a canonical pre-balance route and may execute the pre-balance as a **repair candidate**;
- 6 special routes are blocked before unsafe generalized calculation:
  - `EfhSolarThermalWoodChip`;
  - `EfhPvDirectElectric`;
  - `EfhPvDirectElectricBattery`;
  - `EfhPvDirectElectricBatterySolarMandate`;
  - `EfhPvDirectElectricBatterySolarMandateMonthlyConversion`;
  - `EfhHydrogenFuelCell`.

Blocking these routes is expected Phase 5.1 behavior. Their numerical repair belongs to Phases 5.5, 5.7 and 5.8.

## 3. Canonical H 5056 topology contracts

Added typed contracts:

- `H5056DwellingUnitContext` — actual count, virtual-route permission, virtual reference area;
- `H5056StorageTopologyDescriptor` — service role, storage type, physical volume, location/source identity;
- `H5056PhotovoltaicPeakPowerPartition` — Solargebot / compensation / optimization peak powers and total identity;
- `H5056PhotovoltaicAllocationLedger` — monthly gross partitions, direct use, storage charge/discharge and export boundary;
- `H5056SurfaceHeatingEnvelopeAssociation` — surface-heating system to affected envelope-surface identity;
- `H5056GeneratorClassification` — §18 generator classification boundary.

`H5056HeatingDhwDefinition` carries the new contracts directly. No compatibility adapter was created.

## 4. H 5057 → H 5056 air-heating boundary

`H5057CrossStandardTransfers` now carries both:

- `HeatingConditioningToH5056` (`QH,RLT,SO`);
- `AirHeatingDemandCorrectionToH5056` (`Qcorr,h`).

Phase 5.1 does not add/subtract `Qcorr,h` numerically. The ambiguity documented for H 5056 §11 / H 5057 Eq. (104) remains fail-visible and is repaired or reconciled in Phase 5.6.

## 5. Canonical humidifier topology

The coarse H 5057 constructor is replaced directly by `H5057HumidifierDefinition`.

Typed evaporative fields:

- humidifier type;
- control kind;
- humidity setpoint;
- source-input-closure marker.

Typed steam field:

- one of the five Table-62 technology classes.

Safety guards introduced in Phase 5.1:

- an evaporative topology may not bypass the Eq. (258)/(260) requirement merely because `QSt,RLT=0`;
- a non-electric Table-62 steam technology may not silently use the old electric factor/carrier route;
- missing/unsupported physical inputs fail visibly.

Full Eq. (258)–(260) numerical repair remains Phase 5.6.

## 6. Photovoltaic public contract

`EAW Photovoltaic` is replaced in place with five inputs:

1. `PV Surfaces`
2. `Installation Type`
3. `Solargebot Peak Power`
4. `Compensation Peak Power`
5. `Optimization Peak Power`

The previous total-peak-power plus Solargebot-Boolean surface is not retained. The scalar `PvPeakPowerKilowatts` engineering override is also removed from the current H 5056 system-override contract; future §12 arithmetic must consume the typed three-part partition rather than reconstructing a total-only input. Phase 5.1 validates Eq. (197) partition identity only; `xmax`, monthly allocation and battery dispatch remain outside the current numerical claim and are Phase 5.7 work.

## 7. RLT and Annex-A Grasshopper contract

`EAW RLT Unit` has 14 inputs. The new slots are:

- Humidity Requirement;
- Humidifier Kind;
- Evaporative Type;
- Evaporative Control;
- Humidity Setpoint;
- Steam Technology.

`EAW Heat Emission` adds optional `Heated Envelope Surfaces`. It creates typed Annex-A associations for surface-heating emitters. The Annex-A formula itself is not repaired in Phase 5.1.

The current Grasshopper contract totals are:

- 51 components;
- 43 typed Goo/Param contracts;
- 49 enums;
- 0 legacy components;
- 0 migration adapters;
- 0 reserved legacy GUIDs.

## 8. Contract fingerprint

The current runtime fingerprint is SHA-256 over the five embedded contract JSON files sorted by filename. For each file the byte stream is:

`UTF8(filename) + NUL + raw file bytes`

Files:

- `grasshopper_clean_runtime_policy_v1.json`
- `grasshopper_component_contract_v1.json`
- `grasshopper_enum_contract_v1.json`
- `grasshopper_serialization_contract_v1.json`
- `grasshopper_typed_goo_contract_v1.json`

Phase 5.1 fingerprint: `7cb787020c7e796c3f6a50874a90b87faf7abadbe8f56f8830bf31f0f6f5419e`.

## 9. Deliberate cross-standard gate changes

Phase 5.1 is expected to invalidate historical green gates that depended on unsafe special-route execution.

The release gate therefore distinguishes arithmetic regressions from deliberate source blocking:

- conventional/core H 5056 and H 5057/H 5058 regression tests must continue to execute;
- special solar/PV/fuel-cell H 5056 routes must stop before generalized fallback arithmetic;
- the old H 5050 integrated/census/renewables gates are expected to return non-zero where they contain those blocked routes.

A non-zero historical gate is accepted only when its output matches the exact Phase 5.1 fail-closed signature. An unrelated failure remains a release failure.

## 10. Claim boundary

Phase 5.1 proves:

- canonical contracts are expressible and validated;
- generalized H 5056 pre-balance fallback is absent;
- unsupported special routes are fail-closed;
- source-readiness semantics are monotonic;
- unsafe humidifier fallback/bypass routes are blocked;
- Grasshopper exposes the current physical contracts without legacy compatibility.

Phase 5.1 does **not** prove:

- Eq. (71) correctness;
- Annex-D arithmetic correctness;
- heat-pump/bivalence numerical correctness;
- solar/PV/air-heating/humidification/fuel-cell numerical closure;
- Annex A/B numerical closure;
- 113/113 H 5056-2 acceptance;
- Windows/Rhino 8 runtime certification.

The next numerical repair wave is Phase 5.2 — Base Chain, Storage & Distribution.
