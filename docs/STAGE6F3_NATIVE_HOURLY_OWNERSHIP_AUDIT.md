# Stage 6F.3 — EN 15316-4-8 Native Hourly Generation / ISO 52016 Coupling / H5056–H5050 Ownership

**Release classification:** SOURCE RELEASE — hourly generation evidence + conditional source-exact ownership verification. **NOT** a completed coupled thermal-feedback or H5056 energy-rebase implementation.

## Inputs / controlled baseline

- Baseline: `IVANCALC_Eaw_EPB_EN15316_4_8_STAGE6F2_NUMERICAL_HEATING_PYTHON_PARITY_FULL_SOURCE.zip`.
- EN 15316-4-8:2017 Clauses 5.2–5.3, 6 (on/off), 7 (high-low/modulating), 8.2–8.3 (stoves); Stage 6F.2 C# numeric methods cross-checked against provided Python v1.1 in 728 scenarios.
- User-confirmed architecture: Zone Manager is the sole source of frozen static parameters; Calculate consumes them without independently resolving static defaults. National H5056/H5050 is a separate monthly branch from the hourly ISO 52016 physical solver.

## Implemented sources and pathways

1. `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part48NativeHourlyCoupling.cs`
   - Consumes the *same* `EpbThermalBalanceResult` as the Grasshopper Calculate solver; strictly hourly ISO 52016 input.
   - Accepts explicit 8760/8784-hour device schedules tied to immutable Zone Manager heater identities, requiring source/scenario/year/room/system equality.
   - Excludes initialization samples; reads positive signed heating demand in watts, converts to kWh per hour.
   - Clause 5.3 proportional capacity allocation among devices in the same room; calls frozen Clause 6/7/8 Stage 6F.2 numerical methods for each hour.
   - Tracks direct room heat, unmet room demand, **available** hydronic energy (never automatically dispatched), fuel, auxiliary electricity, recoverable losses, controller provenance and monthly totals.
   - Blocks duplicate heater IDs, overlapping physical auxiliary device ownership, unsupported room transfers, missing source proof and nonconservation.
2. `src/IVANCALC.Eaw.Grasshopper/Runtime/StageGEn15316Part48NativeHourlyRuntime.cs`
   - Wires model's dynamic schedules to the exact frozen heater instances present in the Zone Manager-derived model, with reference identity and climate matching.
   - `StageCCalculateRuntime` invokes this after the real hourly ISO 52016 solve. Reports are attached to the result as non-additive evidence.
3. `src/IVANCALC.Eaw.Orchestration/H5050NativeEn48HeatingCoupling.cs`
   - Explicit SITE and REFERENCE independently calculated candidate pairs; checks physical generator, room, fuel carrier and calendar.
   - Verifies source-exact H5056 generator identity and national energy ledger; verifies H5050 existing monthly fuel and separately owned generator auxiliary match exactly the hourly EN48 result.
   - Annotates the already-equal H5050 components. Does **not** silently rebase H5050 independently from H5056, create new energy, claim hydronic heating, modify AHU electricity, or displace DHW/shared generators.
   - Source mismatch: diagnostic `EN48-6F3-H5056_FUEL_REBASE_HOLD`, `EN48-6F3-H5050_FUEL_REBASE_HOLD`, `EN48-6F3-H5056_AUX_REBASE_HOLD`, or related owner error.
4. `src/IVANCALC.Eaw.Orchestration/H5050ScenarioMaterializer.cs`: only invokes verification for user-supplied candidates with no coincident boiler/HP/CHP/shared-source posting; no automatic candidate generation from unverified data.
5. `src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs` and `src/IVANCALC.Eaw.Grasshopper/Runtime/Phase44ComponentRuntime.cs`: carry optional frozen contracts / hourly schedules / candidate evidence and route non-additive ledgers to the outputs.

## Verification executed in working tree

| Suite | Result |
|---|---|
| Stage 6F.3 native hourly generation & national ownership | **47/47 PASS** |
| Stage 6F.2 numerical parity | **749/749 PASS** (includes 728 Python ↔ C# scenarios) |
| Stage 6F.1 frozen contract | **72/72 PASS** |
| Stage 6E.1 frozen district | **46/46 PASS** |
| Stage 6E.2R1 numerical district | **276/276 PASS** |
| Stage 6E.4 multizone | **134/134 PASS** |
| Stage 6E.5R1 district cooling | **59/59 PASS** |
| Stage 6C.9 shared plant | **31/31 PASS** |
| Grasshopper .NET 8 monolithic API-stub build | **0 errors, 0 warnings** (sequential build) |
| Grasshopper strict source-type cold-load | **PASS**, 135 GH components, 2,340 source-defined types, no external IVANCALC DLL |

Strict source-defined type inventory SHA-256: `d92ae77d5ff83a959745d7780969fd7921c7884bfa0fdb8e5e3b0ee07cd25ecd`.

The archive's separate clean extraction verification is reported by the release manifest, not assumed from working-tree tests.

## OPEN / BLOCKED and why

- **ISO 52016 feedback:** hourly simulation is assessed **after** the zone load solve; insufficient heating capacity does **not** yet feed back into room temperatures, overheating, time-step loads or controller states. This is not a fully iterated thermal coupling.
- **H5056 atomic energy rebase:** existing monthly H5056 final energy has to match hourly EN48 fuel already; if it differs, a future atomic recalculation of H5056 and H5050 is required. Stage 6F.3 declines partial substitution.
- **Hydronic output:** water-connected stove water heat is only a potential output. Acceptance by EN15316-5 storage / central dispatcher, losses, heating/DHW delivery remain unimplemented. Claiming it in national totals is blocked.
- **Distribution / ducts / room transfers:** no unattended transfer to different rooms; distribution losses and effective supply-air mixing are not inferred. Non-zero unserved room heat blocks certification; a source-only post-solve report can still show it.
- **Multi-source / parallel and AHU auxiliary:** collective H5056 fuel topology or unverified overlap with AHU electrical ownership does not pass national posting; separate source-proven topology is needed.
- **Authoring/UI:** no new Zone Manager visual control for EN48 hourly device schedules, no native Windows/Rhino 8 validation, no Grasshopper document round-trip proof. API/programmatic data fields and validation exist.
- **Normative confirmation:** direct Python v1.1 parity for the Stage6F2 calculation core remains; the 2014 draft spreadsheet is not a substitute for final 2017 independent numerical examples.

## Next technically required step

**Stage 6F.4:** full Zone Manager typed authoring → source-specific H5056 atomic rebase → H5050 national energy invariants → ISO52016 unmet-load thermal feedback and hydronic acceptance by storage, with independent SITE/REFERENCE and Rhino 8 E2E test. These tasks must be implemented rather than inferred from passing Stage 6F.3 tests.
