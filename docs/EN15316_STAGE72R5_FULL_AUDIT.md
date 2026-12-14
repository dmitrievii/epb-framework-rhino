# Stage 7.2R5 — Complete Imported-Electricity Device Ownership Gate

**Status:** source release with conditional, source-backed imported-electricity device ownership verification. **NOT** full production/native H5050 or EN 15316 / ÖNORM H 505x closure.

**Baseline:** Stage 7.2R4, SHA-256 `b0f72caa6b89fa5ba5401692462a1c8531c84d5f9913c6924f47fb611d99ca3c`.

## Architectural continuity

EN 15316 provides the common physical basis; applicable Austrian H505x clauses complement, specify, or replace operations. Each physical operation has one executable implementation and one energy owner. Source-native H5050 posted electricity is immutable. The R5 device audit **does not add, subtract, reassign, or redistribute** any H5050 energy. Shared heating/DHW pump electricity is **not** split by arbitrary thermal shares. The entire plant retains physically undivided carrier consumption.

## What changed

1. `H5050NativeAuxiliaryComponent.PhysicalDeviceId` and `.FrozenDeviceEvidence` (both default empty) represent independently established *physical* equipment lineage, not an H5056/H5058 category. Existing national H505x aggregation code and preset behavior are unchanged.
2. `Stage72R5CompleteElectricalDeviceOwnership` is a source-exact optional audit: it requires the existing R4 independent per-pump/hour audit and exact native H5050 pump-component matching first, then checks the **entire imported-electricity boundary** in real SITE and REFERENCE scenarios, including non-pump electrical devices.
3. Every positive imported electricity parent row must have a complete native component decomposition. The already-existing `H5050NativeAuxiliaryProvenance.Validate` enforces equality of every one of the 12 monthly sums against the parent H5050 row, without rounding or recalculation.
4. Every decomposed source component must map to exactly one independently attested device in a frozen physical roster, with matching `PhysicalDeviceId`, `FrozenDeviceEvidence`, `IsSingleDeviceVerified=true`, source path, and topology. An unknown/unverified native component, unclassified electric row, mismatched physical pump receipt, duplicate owner, or changed SITE/REFERENCE device topology prohibits full closure.
5. New opt-in `EawCalculationRequest.NativeElectricDeviceBindings`; new result `EawOrchestrationResult.ElectricDeviceOwnershipAudit`. The orchestrator calls R5 after R4/Stage7 and before publishing final H5050, purely as an evidence audit. Absent input means the production route remains unchanged.
6. `scripts/VERIFY_STAGE72R5_TESTS.sh` and an offline NuGet configuration reproduce the tests on a properly configured .NET 8 host. Grasshopper stub build and cold-load are not an actual Windows/Rhino 8 integration test.

## Evidence and scope

| Check | Status |
|---|---|
| Stage 7.2R5 integrated R4+R5 synthetic yearly test fixture | 33/33 PASS (12 new R5 + 21 inherited R4 assertions) |
| Stage 7.2R4 original | 21/21 PASS |
| Stage 7.2R3 | 1,357/1,357 PASS |
| Stage 7.2R2 | 398/398 PASS |
| Stage 7.2 shared thermal services | 22/22 PASS |
| Stage 7 integrated physical audit | 26/26 PASS |
| EN 15316-3 physics | 28/28 PASS |
| H5057/H5058 checks | 105 scalar checks; 0 failed |
| EN 15316-5 Stage6C9 shared plant | 31/31 PASS |
| Monolithic .NET 8 strict-stub GHA build | 0 errors; 0 warnings |
| Strict GH cold-load | PASS: 135 GH components, 2,421 source-defined types, 0 external IVANCALC DLL |
| Clean-ZIP offline R5 test | 33/33 PASS from newly extracted archive |
| Clean-ZIP offline strict-stub GHA build + cold-load | PASS, 0 errors, 0 warnings |
| Actual Windows Rhino 8 / Grasshopper runtime | **NOT EXECUTED** |

Positive fixture includes one heating+DHW shared physical pump and one cooling pump, each with 8,760 independent hourly physical receipts, plus a separately source-attested ventilation fan in the native H5050 imported-electrical boundary. The synthetic/native fixture deliberately includes identity evidence; it **does not** demonstrate that production Zone Manager can supply these values. Adverse tests include missing pump R4 proof, missing native source evidence, unmapped fan, unclassified operational electricity, duplicate device/owner, mutable topology, and SITE/REFERENCE divergence.

## Unresolved source blockers — NOT certified

- **Automatic `Zone Manager → PumpId` is not implemented.** The present Zone Manager physical equipment graph has explicit emission, circuit, plant, generator, and storage identities, but no independently authored pump node/identity. A system/circuit ID or a H5056/H5058 aggregate is not a replacement for `PumpId`.
- No production source-driven hourly pump operating receipts are emitted by every heating/cooling/DHW calculation. The R4 physical receipts remain opt-in; no monthly-to-hourly data fabrication is permitted.
- Current H5056/H5058/H5057 native components are categorical/aggregate and normally have `IsSingleDeviceVerified=false`, and new `PhysicalDeviceId`/`FrozenDeviceEvidence` empty. Therefore R5's full-device-coverage predicate **cannot** be claimed for ordinary production results. A new source-backed device registry and exact native decomposition in upstream calculators are prerequisites.
- `AllImportedElectricityDeviceOwned=true` applies ONLY to imported-electricity device lineage in the two real climates, conditional upon independently attested inputs. It is not a proof of thermal ISO 52016 coupling, fuel/CHP/PV/solar posting, statutory energy conversion, full EN 15316-3 method equivalence, or external/source normative compliance.
- No actual Windows/Rhino 8 native UI and building model end-to-end acceptance; no independent real-building annual H5050 oracle has been executed in this stage.

## Next implementation — R6

1. Add a canonical `Pump` equipment node with stable project identity, branch/service links, mode/controller, hydraulic characteristics, motor and thermal-loss location in **Zone Manager frozen configuration**; refuse unresolvable or ambiguous topology. Do not infer pump identity from an H505x category label.
2. Connect hourly source/operating-state outputs from existing normative pump paths to source-backed `PhysicalPumpHour` receipts for heating, cooling, DHW, and shared devices. Use only a validated hourly solver or measured hourly data, not H505x monthly spreading.
3. Extend native H5056/H5057/H5058 decomposition to **independently** source individual physical devices, ensure no other electric source already includes the same motor, and admit R5 on production results only when both climates and every relevant electric component are complete.
4. Execute independent 8,760/8,784 h validation including Zone Manager → Calculate → native H5050 → ISO 52016 and actual Rhino 8 on Windows.

## Normative interpretation

R5 is an **ownership/provenance and conservation validator**, not a new numerical formula in EN 15316-3 or H505x. It does not assert a clause-by-clause equivalence or introduce an alternate H505x engine. Source national coefficients and operators remain unchanged and auditable in their original modules.
