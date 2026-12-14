# Stage 6C.4 — Native renewable thermal settlement and guarded H5056/H5050 posting

**Date:** 2026-10-30. **Baseline:** Stage 6C.3.1 explicit dual PV factor, full clean development source. **Status:** runnable, explicitly supplied native C# posting route; not an automatic Grasshopper/Zone Manager Method 2/3 dispatch.

## Exact implemented path

1. EN 15316-4-3 solar Method 2 useful heat, or EN Method 3 collector heat **accepted by storage** (or H5056 simplified collector-to-storage) is wrapped in one source-owned `RenewableMonth`.
2. A `Settlement` gives physical `DeviceId`, month, zone, storage ID, service owner, auxiliary owner, heating/DHW useful delivery, storage loss, beginning/end storage energy, curtailment, pipe heat recovery, and evidence.
3. `H5056En15316Part43NativePosting.Prepare` validates exclusivity per device/month, one method per device/year, 12 explicit months, one closure per physical store per month, no PV thermal posting, no negative/nonfinite quantities, source/storage/service provenance. It enforces energy conservation for collector-to-storage routes:

   `SolarAccepted + StorageInitial = HeatingDelivered + DhwDelivered + StorageLoss + StorageFinal + Curtailed`.

   Monthly storage continuity is enforced. For Method 2, **already-useful** heat is assigned to exactly one service; the method's own storage loss is checked but NOT subtracted again. Monthly source auxiliary is assigned to exactly one service in the H5056 auxiliary ledger.
4. New optional `renewablePostings` dictionary on `H5056HeatingDhwCalculator.CompleteSystemCalculation` feeds `H5056FullSystemCalculator` at the pre-generation stage. The native H5056 solar allocation is REPLACED (never summed); `Eq.(15)/(16)`, generator required heat, auxiliary, source carrier and H5050 downstream balances see the final service deliveries. H5056's old solar auxiliary is removed before adding the source-owned collector auxiliary, when it is identifiable in the section-13 auxiliary ledger.
5. `EawCalculationRequest.NativeSolarThermalPostingsByClimate` is explicitly keyed by `ClimateBasis.Reference` or `ClimateBasis.Site`. `At2025EawCalculationOrchestrator` passes the matching physical climate receipt into H5056, including Annex B reruns. `H5050ScenarioMaterializer` passes receipts **only to physical real-reference/real-site scenarios**, never to hypothetical reference ventilation/allowable states. If a nonempty source map lacks a required physical climate, it fails closed.
6. A snapshot protecting all 133 GH component identities was frozen as a new Stage6C4 census. No GH parameters or component GUIDs changed. The previous PV 0.82 / 1.00 list and the P2 profiler are unchanged.

## Deliberate physical/source blockers — NOT completed

- **Actual EN 15316-5 storage callback / source-specific storage loss provenance.** The posting accepts signed, externally produced storage settlements; it does not itself execute EN 15316-5. The existing H5056 heating/DHW storage ledgers have no trustworthy per-solar-source loss partition. If either H5056 monthly storage loss is nonzero, the new route raises `EN43-6C4-STORAGE-OVERLAP` until the actual shared storage owner provides a coherent source-specific reconciliation. No invented subtraction.
- **Hourly EN Method 3 -> shared tank -> actual heating/DHW dispatch.** Hourly source input requires actual storage-state feedback. The new contract can settle annual monthly receipts but does not synthesize an hourly storage dispatch or invent heat delivered from collector heat.
- **Grasshopper Zone Manager authoring.** No auto-generated Method 2 system coefficients or tank link. The new route is available to native C# clients through `EawCalculationRequest`, not automatically authored by existing GH Solar Thermal component.
- **Multi-zone shared storage and Annex D.** One storage owner cannot be closed by two independent device receipts in one month. Existing H5056 virtual-dwelling-unit Annex D aggregation blocks a source receipt until an attributable storage-source per-unit allocation exists.
- **PV:** no new legal Solargebot/Komp/Opt allocation or electricity bus change. Both 0.82 and 1.00 explicit choices from Stage6C3.1 remain. A PV gross kWh amount is NEVER fed into a thermal-storage receipt.
- **Input evidence:** an externally supplied provenance string is not independent proof that a real EN15316-5 storage dynamic simulation ran. Native Windows/Rhino 8 and a building-level source-specific storage test still remain outstanding. Do not call the source status fully normative-close solely on these contracts.

## Source-level validation

- 35 Stage6C4 independent C# settlement tests PASS.
- 58 Stage6C3 common numerical tests PASS (before climate map finalization; same numerical code, no changes).
- 64 Stage6C2 numerical tests PASS (before climate map finalization; same numerical code, no changes).
- Stage-H 114/114 PASS (after native wiring and climate selection).
- Stage6B6 shared plant 30/30 PASS (after native wiring, before climate selection change; no default-path behavioral change).
- Standalone orchestration and monolithic .NET8 builds PASS, zero errors/warnings.
- Monolithic cold-load PASS, 133 GH components, 2,208 source-defined types, frozen roster hash `bc6bf0abf5bc1879c7c3b72d767671d76e809e00e353cc36966c214111c13ea6`; 0 external IVANCALC references.
- Native Windows Rhino8 compile/install/load and end-to-end complete solar-storage physical model NOT tested.

## Interpretation of EN 15316-4-3 and ÖNORM H 5056-1

H 5056 §10.1 explicitly admits detailed EN 15316-4-3 and time-step simulation, in addition to an admissibility-restricted simplified monthly route. EN Method 2's F-chart useful energy has already had solar storage losses deducted. EN Method 3's accepted-to-storage collector heat has **not** yet become delivered heat. H5056 §10 service allocation and §13 auxiliary accounting remain relevant downstream. One device/month has one source method and one posting owner. Separate national compliance/posting semantics do not justify multiple physical solar computations.

## Recommended Stage 6C.5

Connect actual existing EN15316-5 coupled hourly storage, with a per-physical-tank source-owned annual energy ledger (`solar charge`, `backup charge`, `heating delivery`, `DHW delivery`, `ambient losses`, `dE`, `curtailment`). Attribute losses by physical tank owner, not arbitrary fractions, then feed a source-closed settlement into the same single H5056 posting. Until then keep overlapping tanks blocked. Test multiple simultaneous heat sources, winter carryover, cooling, annual conservation and OIB real/reference scenario separation.
