# Stage 6F.4R2 — Native EN15316-4-8 Source Injection into H5056 & Atomic H5050 Service Reconciliation

Date: 2026-10-31. Input: Stage 6F.4R1 full source ZIP, exact SHA-256 `9c720f84cb61a2f09df03eaecca8106fb1f640706f566389b727c45cd54e5dd9`.

## Implementation

1. `H5056En48NativeGenerationSource` is a typed, immutable, twelve-month posting to the actual H5056 generator engine. Explicit identifiers: zone, system, heater, fuel, frozen Zone Manager receipt, verified hourly provenance. It carries room heat, independent fuel input, and source-owned generator auxiliary electricity.
2. `H5056HeatingDhwCalculator.CompleteSystemCalculation` accepts an optional frozen EN48 source lookup. Calls without it retain the historical behavior. Zone identity and source consistency are checked before generator calculation.
3. `H5056FullSystemCalculator.Calculate` handles this source by bypassing legacy national generator defaults, maintaining the heating demand boundary, replacing only obsolete generator-owned auxiliary electricity, calculating explicit generator energy balance, and using the native H5056 energy equations to reconstruct final energy and carriers. If the native H5056 result differs from verified hourly fuel/heat inputs, it refuses instead of adjusting H5050 after the fact.
4. `H5056En48Stage6F4R2NativeTransaction.CommitHeatingOnly` coordinates calculation: verified hourly EN48 receipts -> new native H5056 result -> H5057 RLT coupling -> separately materialized new H5050 ledger -> carrier/auxiliary provenance and 12 monthly equalities -> atomic return of the pair. A failed comparison never returns a partially committed result.
5. Cold-load release snapshot records 135 Grasshopper components and the exact source-defined type roster.

## Deliberate constraints / unresolved blockers

- **HEATING ONLY, DIRECT ROOM**: no mixed heating/DHW energy-carrier allocation. A common tank may physically serve heating and DHW, but its discharge fractions alone are not a lawful or physically unique fuel-allocation method. No synthetic attribution was introduced.
- **NO UNPROVEN NETWORK**: source injection refuses unaccounted room emission losses, building distribution, thermal storage and supply-air AHU paths. Water-connected stove discharge cannot yet be posted directly as a single room-heating generator input to H5056.
- **NO AUTOMATIC GRASSHOPPER ACTIVATION**: native transaction is a callable opt-in API; the normal user-controlled Calculate path does not automatically select and commit it. The passed `nativeH5050Materialize` delegate must be the actual national materializer; this code does not substitute a handcrafted national summary.
- **NO VERIFIED END-TO-END NATIONAL FIXTURE**: Stage 6F.4R2 tests assert the input contract and refusal conditions (9/9). An independently audited complete H5056 + H5050 positive fixture using the typed input is still required for normative certification. Compilation and preexisting regression passes must not be called that fixture.
- No Rhino 8 Windows cold-start or native GH interaction has been executed. Linux .NET 8 API-stub assembly/cold-load is not a substitute.
- Existing legacy full `.sln` test-project name/type collisions are outside this incremental stage. Do not claim all solution tests pass.

## Verification from Stage 6F.4R2 working source tree

| Test | Result |
| --- | --- |
| R2 source-contract | 9/9 PASS |
| R1 shared storage | 23/23 PASS |
| F4 physical | 23/23 PASS |
| F3 hourly | 47/47 PASS |
| F2 Python parity / ownership | 749/749 PASS |
| F1 frozen contract | 72/72 PASS |
| C7 | 37/37 PASS |
| C9 | 31/31 PASS |
| E4 | 134/134 PASS |
| E2R1 | 276/276 PASS |
| E1 | 46/46 PASS |
| Grasshopper .NET 8 stub build | 0 errors, 0 warnings |
| Monolithic cold-load, source roster | PASS: 135 components, 2358 source-defined types, 0 external IVANCALC DLL |

## Next work

Create a fully reproducible real national H5056/H5050 fixture with a direct-room EN48 generator and verifiable annual and monthly expected output; connect the typed transaction to the actual Zone Manager authoring/Calculate user flow; resolve multi-service allocation through measured or normatively specified attribution without guessing generator fuel fractions; test Rhino 8 on Windows.
