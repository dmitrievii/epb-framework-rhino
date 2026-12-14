# Stage 6F.4R1 — EN15316-4-8 native H5056 replay and shared EN15316-5 storage transaction

**Date**: 2026-10-31  
**Release status**: PHYSICAL SHARED STORAGE INTEGRATED; H5056 FULL GENERATOR SOURCE INJECTION NOT CLOSED; H5050 CERTIFICATION HOLD.

## Proven baseline

Source `IVANCALC_Eaw_EPB_EN15316_4_8_STAGE6F4_PARTIAL_PHYSICAL_ATOMIC_FULL_SOURCE.zip`, 2,973 files, ZIP CRC PASS, SHA256 `d462fab8d67a9765d6a9517b543f17c181cde29687ba1a727c4f70bb3cb3e0b8`.

## Implemented

1. `Stage6F4R1SharedEn48StorageTransaction.cs`: connects one or more **already calculated** EN15316-4-8 water-connected stoves to existing Stage6C7 single, multi-generator, multi-service EN15316-5 storage plan. The *other* generator sources, service loads, port geometry, controls and tank configuration remain unchanged. The existing Stage6C7 simulator executes **once** on the transformed hourly plan; no independent second generator dispatch or fictitious source-to-service fuel allocation is performed.
2. Validates frozen product ID, fuel ID, carrier provenance, Zone Manager authoring evidence, water circuit identity, 8760/8784 hours, climate/site, real monthly fuel/water/auxiliary sums, unique source and pump identities. Explicitly blocks unaccepted generator heat without authored return/dump model and duplicate device fuel.
3. A non-additive shared storage evidence receipt includes both heating and DHW output, measured/reconstructed individual device fuel receipts, total tank loss and inventory change. Independent EN48 generator auxiliary is reported separately, not silently merged with storage pumps.
4. `EawModel.Stage6F4R1SharedHydronicBindings` and `EawCalculationResultData.Stage6F4R1SharedHydronicStorage`; opt-in Calculate stage after the SAME ISO52016 and EN48 generation pass. Rejects overlapping standalone Stage6F4 tanks and independent storage dispatch controllers. No default behavior changes without explicit binding.
5. `H5056En48Stage6F4R1NativeReplay`: direct `H5056HeatingDhwCalculator.CompleteSystemCalculation` from typed real inputs; applies H5057/RLT coupling, refuses incomplete results, and permits heating-only candidate reconciliation through the existing H5056-first / H5050-second atomic coordinator. **Unlike Stage6F4's callback-only pattern, H5056 itself really runs**, but it does not receive the EN48 source as a native H5056 generation input.

## Important unresolved contract / what does NOT work yet

- H5056 `CompleteSystemCalculation` has **no dedicated EN15316-4-8 source-injection input** for the externally computed hourly fuel, generation losses, auxiliary electricity and split air/water output. A new native calculation cannot legitimately claim to have recalculated these flows unless its actual H5056 ledger independently matches the EN48 receipt; source-exact validation is fail-closed.
- Shared physical tank heating + DHW service attribution of **final generator carrier energy** is not defined by the physical first law alone. H5056 and H5050 cannot assume source-fuel fractions from tank discharge fractions. Mixed-service national posting remains intentionally disabled.
- Existing EN15316-5 multi-source implementation is a source-backed numerical physical interpretation and must not be represented as certified literal Method A/B or all national H5056 storage methods.
- Opt-in bindings require upstream explicitly authored physical storage plans and dynamic generator receipts; complete typed Zone Manager UI, identity persistence and native Windows Rhino 8 runtime have not been validated.
- No real Rhino8 GH document roundtrip or source-injected multi-generator H5056 E2E certification test was executed.

## Quality gates (original source tree)

- New Stage6F4R1 shared physical tests: 23/23 PASS, including mixed heating + DHW/backup and negative cases.
- Stage6F4 physics: 23/23 PASS.
- Stage6F3 native hourly: 47/47 PASS.
- Stage6F2 independent Python parity: 749/749 PASS (728 direct Python/C# scenarios + 21 contract cases).
- Stage6F1 frozen: 72/72 PASS.
- EN15316-5 Stage6C7: 37/37 PASS; Stage6C9: 31/31 PASS.
- EN15316-4-5 Stage6E4: 134/134, Stage6E2R1: 276/276, Stage6E1: 46/46 PASS.
- Monolithic Grasshopper .NET 8 API-stub build: zero errors, zero warnings.
- Cold-load: 135 GH components, 3,957 assembly types, 2,355 source-defined types, no external IVANCALC assemblies, PASS. SHA256 source-defined roster `ea02786f897b1822dc3eaf13e44f7a06fa5a500898905d7aea16fd1ea3947f51`.

**Conclusion**: verified **partial physical + direct normative replay capability**, NOT full automatic H5056/H5050 + mixed-service national closure. Next required task: true typed EN48 generation source injection into H5056 normative calculations, with verified service-specific H5056 treatment and atomic H5050 materialization for shared storage.
