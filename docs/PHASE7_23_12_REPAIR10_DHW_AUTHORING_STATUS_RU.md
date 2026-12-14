# Phase 7.23.12 Repair10 — Complete DHW System Authoring & Numerical Parity: source-candidate status

**Base:** Repair9 source ZIP. **Status:** SOURCE CANDIDATE / numerical and native acceptance **NOT completed**. The name Repair10 describes the requested scope, not a claim of certified closure.

## Implemented in source

1. **Typed per-System-Set DHW overrides.** `EawDhwPhysicalCustomization` stores generator mode, draw-off fittings/accounting, circulation, pipe location/insulation, distribution/riser/branch/circulation lengths, pipe material, tank type/volume/location/connection insulation. Null means inherit; original template is immutable. New keys are optional in legacy GH documents. `Reset all overrides` and parameter reset also cover DHW.
2. **One user-visible parameter row and effect origin.** `Zone Manager > Systems > DHW` exposes Emission / Distribution / Generation / Storage with editable source/effective/status and read-only actual/reference diagnostics. A visible editable choice reaches `H5056DhwLossInput`; unsupported generator choices are not fabricated.
3. **Numerical source binding.** `StageGDhwSystemCustomizationRuntime` composes a *zone-specific* `AuthoredLossInput`, with duplicate DHW and Heating ownership diagnostics. `Phase43ComponentRuntime` consumes this authored row for H5056 instead of silently resolving another historical preset. Heating/DHW groups can be partitioned into zone-level H5056 rows without requiring identical multi-zone membership.
4. **Source-closure distinction.** `ProjectDeclaredAndValidated` indicates project-declared physical inputs that passed H5056 topology checks. It is distinguished from `SourceTranscribed` (unchanged H5056-2 example data). DHW losses and auxiliary closed-source checks recognize valid project inputs; no claim is made that they are copied from a reference test.
5. **Separate direct-electric DHW where heating is a heat pump.** Independent electric DHW is a distinct generator definition (not a second heat pump). Shared Heating/DHW references the same heat generator. Stage A equipment registry does not attach canonical Heating generator equipment to the independent DHW owner; it leaves separate electrical equipment unregistered rather than inventing an equipment ID.
6. **Numerical sensitivity validation source.** New C# test project verifies that pipe length, storage volume and circulation choices propagate into H5056 and alter relevant losses; Windows gate runs builds, Repair8/9/10 tests and optionally native BUILD_GHA.

## Support/acceptance matrix

| Route | Repair10 source status | Required evidence before normative release |
|---|---|---|
| Heating + DHW sharing same heater | Typed source and per-zone route wired | Compiled H5056 end-to-end, existing joint HP tests, H5056-2 comparison |
| Heating HP + independent direct electric DHW | Source route exists, physical registry no false generator ownership | Compare annual DHW source energy, dispatch, auxiliary and owner fingerprints |
| Same heating system, different DHW assignments by zone | Per-zone split and collision diagnostics | Multiple-zone H5056 monthly energy and no duplicate accounting |
| DHW-only without Heating | **BLOCKED**, no fictitious Heating inserted | Genuine independent H5056 calculation path and normative regression |
| Independent DHW boiler or separate DHW heat pump | **BLOCKED** (not equivalent to independent electric) | Separate typed physical generator with sizing/dispatch/H5056 validated source |
| DHW=Not installed in one otherwise serviced zone | **BLOCKED** if combined H5056 definition still contains DHW | Validated zero-DHW service and energy exclusion |
| Shared HP operational priority/storage and partial load | Repair9 candidate model preserved, not certified | Monthly H5056-2 sensitivity and compressor run-hour validation |
| Native Rhino/Grasshopper UI & prior GH-file loading | Serialization and GUID preserved in source | Windows Rhino 8 manual opening, controls, save/reopen and full BUILD_GHA.bat |

## Important strict constraints

- Do not use OIB reference `f0 = 0.36` as actual heat-pump efficiency. Repair8/9 Table41 source/age selection remains separate.
- H5056-2 validation example names are not a list of permitted technology combinations.
- Do not automatically remove a blocker for DHW-only or unimplemented independent generators; these are **calculation routes not yet demonstrated**.
- Do not infer physical equipment IDs when only the H5056 numerical source knows about a producer. No duplicate canonical generator is created.
- No claim is made about certified normative equivalence without execution on .NET 8 and independent H5056-2 comparisons.

## Tests actually run in this environment

- `python tests/repair10_dhw_editor_static_gate.py`: **76/76 PASS** (structural code, persistence key symmetry, GUID preservation, lexical delimiters, Stage A DHW registry references). These are not compilation or numerical execution.
- Full ZIP integrity and package inventory will be generated separately.

## Tests prepared but not run

- `tools/IVANCALC.Eaw.H5056.Repair10Validation` (numeric DHW sensitivities and invalid topology tests).
- `scripts/RUN_H5056_REPAIR10_GATE.ps1 -Native` on Windows (Stub, Repair8/9/10 C# and native GHA build).
- Rhino interactive GH persistence and cross-zone ownership tests.

Reason: no accessible .NET SDK or Windows Rhino in current runtime. This is a **partial implementation of requested full DHW parity**, not a release closure.
