# Stage 7.2R4 — Shared Physical Pump Identity & Auxiliary Energy Ownership

**Release qualification: VERIFIED DEVICE-LEVEL PHYSICAL AUDIT + NATIVE H5050 NON-ADDITIVE MATCHING; NOT FULL NORMATIVE POSTING CLOSURE.**

## Frozen architectural requirement

EN 15316 and ÖNORM H 505x are one complementary executable method, not two alternative profiles.
Source-exact national coefficients and system operation rules remain in their original H505x callers.
The new R4 code does not recalculate H5056 or H5058 outputs and never posts an extra
pump kWh to H5050. One physical PumpId owns electricity once; thermal heat contributions
are coupled through independently sourced circuit branches. Fuel consumed by a shared
plant is NOT apportioned by heating/DHW heat shares.

## Source changes

1. `Stage72SharedThermalServiceLedger.Plan.PhysicalPumpHours` is an optional device-hour
   receipt collection. When supplied, electricity MUST NOT also be carried by the service
   circuits (`PUMP_CIRCUIT_DOUBLE_POSTING`). Every device-hour must be unique and all
   referenced devices must have complete 8760 / 8784 time series.
2. For a pump used by multiple services the service `Month.PumpElectricKwh` remains zero:
   the complete amount exists exclusively in `Result.PhysicalPumpMonths`. A pump used
   only by one service retains the old month's reporting total. Both use the SAME
   canonical physical device receipts. `AnnualPhysicalPumpElectricKwh` sums the
   canonical ledger once and is NOT a second energy posting.
3. Independent physical pump electric and thermal receipts are verified against actual
   circuit heat-to-fluid and heat-to-zone. No inferred electricity split based on
   service demand or pump capacity. Simultaneous hot and chilled circuits cannot
   refer to the same device.
4. `Stage7IntegratedPhysicalClosureAudit` also checks the frozen physical pump
   roster and evidence across SITE and REFERENCE while permitting different
   climate-specific energy consumption.
5. `Stage72R4PumpOwnershipClosure.Audit` matches canonical device kWh to a unique,
   independently verified, ALREADY posted H5050 native electricity component.
   Native monthly component decomposition must conserve its H5050 parent electrical
   row. Duplicate components, wrong climate, changing topology, and mismatched kWh
   reject the transaction.
6. Existing `At2025EawCalculationOrchestrator` calls the audit when shared thermal
   plans were supplied. Its result is available as
   `EawOrchestrationResult.PhysicalPumpOwnershipAudit`.
   Optional frozen `EawCalculationRequest.NativePumpH5050Bindings` maps devices to
   independently proven source component paths, not to invented percentages.

## Boundaries, not yet proved

- H5056 `HEATING_HYDRONIC_DISTRIBUTION`, `DHW_DISTRIBUTION`, storage, generation and
  H5058 cooling pump labels are national CATEGORY calculations: **not themselves
  canonical physical device identities**. Ordinary production configurations do not
  supply verified individual pump-hour receipts/bindings automatically. The new
  ownership audit is opt-in, fail-closed and has no power to certify unmatched legacy
  H5050 aggregates.
- A positive physical-to-native component match does not establish that all OTHER
  auxiliary categories are disjoint from this physical device. Accordingly
  `FullyReconciled=false` and blocker
  `OTHER_NATIVE_AUXILIARY_DEVICE_DISJOINTNESS_NOT_ESTABLISHED` are retained even
  when every matched pump-month is exact. A source-backed complete native device
  roster is needed before full ownership closure can be asserted.
- Source applicability/equivalence of all EN 15316-3 and H5056/H5058 pump and
  control-law methods remains open beyond the clause-level R3 migration.
- Windows Rhino 8 actual GH/Zone Manager/Calculate operation is not executed by
  the API-stub cold load. Native annual H5050/ISO52016 cross-ledger acceptance
  with real frozen authoring receipts remains open.

## Reproducible checks (Linux, .NET 8.0.423 API stubs)

Run `scripts/VERIFY_STAGE72R4_TESTS.sh`. The R4-specific tests are in
`tests/IVANCALC.Eaw.Stage72R4.PhysicalPumpOwnership.Tests`.

| Test suite | Result |
|---|---|
| Stage 7.2R4 independent physical pump / native matching | 21/21 PASS |
| Stage 7.2R3 clause pump and distribution | 1357/1357 PASS |
| Stage 7.2R2 effective equations | 398/398 PASS |
| Stage 7.2 original shared thermal service | 22/22 PASS |
| Stage 7 integrated physical audit | 26/26 PASS |
| EN 15316-3 physics | 28/28 PASS |
| H5057/H5058 | 105 scalar checks; 0 failed |
| EN 15316-5 Stage 6C9 shared plant | 31/31 PASS |
| Grasshopper monolithic .NET 8 strict stub compilation | 0 errors, 0 warnings |
| Clean-ZIP offline restore, build and cold-load | PASS |
| Strict monolithic cold load | PASS; 135 GH components, 2416 source-defined types, 0 external IVANCALC DLL |

`Stage71.CrossZoneClosure` was attempted in this session but did not finish within
its execution window; no PASS is claimed for it in this release. All other stated
results were executed against the R4 source, not copied from historical reports.

## Next step

Produce canonical pump hourly receipts from frozen Zone Manager configuration for
all pumps, reconcile all H5056/H5058 auxiliary components to disjoint physical
DeviceIds, and run independent annual H5050/ISO52016 numerical and native Rhino8
acceptance before marking full R4/H505x closure. No new parallel energy ledger.
