# Stage 6F.4R3 — EN 15316-4-8 Native Calculate, H5056/H5050 Reconciliation

Date: 2026-10-31. Base: Stage 6F.4R2 full source ZIP, SHA-256 `8775606f5a7017270908c773b81f84180106b9745570bcd717c8a6e9f3a4788`.

## Scope and outcome

The typed EN 15316-4-8 hourly input is now propagated from the frozen Zone Manager configuration and Stage 6F.3 hourly receipts into the regular Calculate route, before the H5056 run and before creating H5050. The legacy path remains unchanged if no eligible and positively verified EN48 receipts exist. This implementation is intentionally **fail closed**. It does not introduce an arbitrary fuel split for a shared heating/DHW tank or a second independently calculated thermal zone model.

**Status: positive *controlled numerical* H5056 → H5050 integration tested; real-world certification and Rhino 8 runtime unverified.** This is not a proof of full six-scenario H5050 correctness for all geometries, devices, and jurisdictions.

### Modified/new implementation files

- `src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs`: opt-in `ActivateNativeEn48InNationalCalculate` (default false).
- `src/IVANCALC.Eaw.Orchestration/H5056En48Stage6F4R3Activation.cs`: typed source selection, identity validation, H5056/H5050 numerical ownership checks, fail-closed boundaries.
- `src/IVANCALC.Eaw.Orchestration/At2025EawCalculationOrchestrator.cs`: injects EN48 source into native H5056 recalculation before publishing national results.
- `src/IVANCALC.Eaw.Orchestration/H5050ScenarioMaterializer.cs`: ensures SITE and REFERENCE H5056 use the same verified injection for H5050 materialization; validates the result.
- `src/IVANCALC.Eaw.Orchestration/H5050NativeEn48HeatingCoupling.cs`: prevents stale-generator false failures after injection, checks full hourly/monthly agreement and fuel carrier.
- `src/IVANCALC.Eaw.Grasshopper/Runtime/Phase44ComponentRuntime.cs`: activates the bridge only with candidates and passes actual frozen binding.
- `src/IVANCALC.Eaw.Grasshopper/Runtime/StageGEn15316Part4NativeH5056Runtime.cs`: binds the verified EN48 device from frozen Zone Manager; old boiler support preserved.
- `tests/IVANCALC.Eaw.EN15316Part48Stage6F4R3.Native.Tests/`: new controlled positive and negative integration fixtures.
- `specification/phase7_23/phase7_23_12_en15316_4_8_stage6f4r3_native_h5056_h5050_monolithic_component_snapshot.json`: frozen type/component inventory.
- `tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs`: selects the updated Stage 6F.4R3 census.

## Verified tests (development tree)

| Test | Status | Basis |
| --- | --- | --- |
| Stage 6F.4R3 positive/negative native H5056–H5050 | **18/18 PASS** | controlled fixture with actual H5056 and H5050 calculations |
| Stage 6F.4R2 input contract | **9/9 PASS** | actual regression execution |
| Stage 6F.4R1 shared storage | **23/23 PASS** | actual regression execution |
| Stage 6F.3 coupling | **47/47 PASS** | actual regression execution |
| Grasshopper .NET 8 monolithic API-stub build | **PASS**, 0 errors, 0 warnings | native .NET 8.0.423 Linux SDK |
| Monolithic Grasshopper cold-load | **PASS** | 135 components, 3,976 assembly types, 2,359 source-defined types, 0 external IVANCALC DLL references; PriorityLoad=Proceed |
| Full legacy `.sln` and native Windows Rhino 8 | **NOT VERIFIED** | not implied by test pass |

The new controlled positive test uses the EFH V1 normative model fixture with a controlled hourly direct-room heat schedule, rather than an independent annual ISO 52016 run through Windows/Rhino UI. The positive H5056 result is normatively marked ready for its restricted heating-only configuration. Its H5050 national PEB/CO₂ check uses H5050ScenarioCalculator and the fuel/auxiliary flows from the new H5056 output. The test does **not** claim an independent 6-scenario real Rhino end-to-end validation.

Illustrative control scenario (not a general default): delivered direct heat ~8,887.985735 kWh/a; gas ~10,665.582882 kWh/a; H5050 primary energy ~15,799.975962 kWh/a; CO₂ ~2,354.285498 kg/a. These are fixture outputs only, not certified reference values.

## Physical and normative safeguards

- Requires eligible frozen EN48 equipment, unique heater identity, climate-period agreement, month-by-month reconciliation of 8,760 or 8,784 hours.
- Rejects incompatible boiler, heat-pump, CHP, solar, shared-store, DHW, or ambiguous auxiliary electricity ownership in the limited direct-room route.
- Requires H5056 to recompute the source rather than changing the H5050 ledger alone.
- Verifies fuel and auxiliary electrical flows with strict ownership to avoid double attribution.
- Does not silently allocate the same physical generator fuel among heating and DHW services; multipurpose storage is not promoted to normative closure by this stage.

## Remaining blockers

1. **Native Windows/Rhino 8**: no Grasshopper UI, save/reopen, or real .gh document test was run.
2. **Automatic physical feedback completeness**: the controlled positive energy fixture does not prove full ISO 52016 climate/zoning/terminal loop convergence in a production model.
3. **Shared storage and DHW national service allocation**: still fails closed; requires its own source-aware method instead of proportional synthetic allocation.
4. **Independent Austrian national verification**: complete six-state H5056/H5050 and certification-grade comparison against independently published numeric examples remains outstanding.
5. **Full solution regression**: monolithic GH build plus selected positive/legacy tests were run; a successful `dotnet build` of every old `.sln` test project has not been established. Historical duplicate type errors are not claimed resolved.

No licensed ÖNORM PDFs are included in the deliverable.
