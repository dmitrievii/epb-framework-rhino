> **Superseded for Python parity:** Stage 6E.2R1 independent Python-v1.0 audit has now been completed. The earlier `Python v1.0 unavailable` statements below describe the baseline release and must not be interpreted as current blockers. See `docs/STAGE6E2R1_PYTHON_V1_PARITY_AUDIT.md` and the 64-entry cross-language matrix.

# EPB Rhino — Stage 6E.2 — EN 15316-4-5:2017 Numerical District Energy Indicators & CHP Allocation

**Release classification:** independently callable, compilable numeric implementation with local synthetic tests. **NOT final independently certified 2017 normative formula-image parity, NOT Python-v1.0 parity, NOT native Rhino validation.** Original Stage 6E.1 frozen contract remains unchanged. This release does not post district-source indicators to Austrian H5056/H5050 accounts.

## Main changes and API

- `En15316Part45NumericalDistrictEnergy.cs`: Formula (1) single-output and (2) multi-output with separately selected fPnren/fPren/fPtot/fCO₂ (kgCO₂/kWh); explicit export weighting and no implicit credits. Physical M3-6 network balance, EN 15316-4-5 clause 7 source indicators, 6.2.2.1 CHP methods.
- `En15316Part45DetailedDistrictEnergy.cs`: external generator + district pump + CHP heat-attributed input ledger, independent metering; explicit 6.2.2.1 CHP allocation method. External network loss is physical generation-output closure and must not be added to building distribution losses. Network input for pumps is counted once, by external owner.
- `En15316Part45NumericalIndicators`: `NonRenewablePrimaryFactor`, `RenewablePrimaryFactor`, `TotalPrimaryFactor`, `KgCo2PerKilowattHour`, and optional `RenewableEnergyRatio`, `WasteHeatRatio`, `CogeneratedHeatRatio`. Optional means **undefined/unavailable**, not zero. CalculationBoundary identifies staging and forbids H505x posting.
- `AttachSourceRatios`: verifies district ID, time step, scenario ID, independent generation evidence, and total generated output = delivered plus external M3-6 losses.

## Formula and method accounting

| Standard 2017 reference | Executable scope | Additional conditions |
|---|---|---|
| (1), clause 6.1.2 | Black-box input-carrier weighting / delivery | frozen per-carrier factors, positive delivery and input evidence |
| (2), clause 6.1.3 | Multi-output weighted export credit | frozen external export ID, separate export meter and evidence; no negative-result clamping |
| (3)–(8), clause 6.2.2.1 | Isolation of cogenerated and non-cogenerated heat/electricity/fuel | metered heat/electricity, positive reference efficiencies, explicit operating-mode evidence |
| (9), clause 6.2.2.1.5.3 | Electricity production loss for simple method | physical isolation of non-cogenerated heat fuel before the power-loss numerator; provisional physical interpretation requiring formula-image review |
| (10)–(11), clause 6.2.2.1.6.1 | Heat/electricity fuel partition | sum of allocations closes original fuel, non-CHP heat/electricity flows owned once |
| (12), 6.2.2.1.6.2 | Power-loss CHP allocation | positive denominators, source-based reference efficiency |
| (13), 6.2.2.1.6.3 | Carnot CHP allocation | Kelvin temperatures, T_heat > T_ambient, isolated full-cogeneration |
| (14), 6.2.2.1.6.4 | Alternative-production allocation | explicit heat and electricity reference efficiencies, isolated full-cogeneration |
| (15), 6.2.2.1.6.5 | Residual-heat allocation | non-cogeneration electricity fuel isolation, reference electric efficiency |
| (16), 6.2.2.1.6.6 | Power-loss reference allocation | valid power loss, reference electric efficiency |
| (17), 6.2.3 | District generator output = building delivery + M3-6 network loss | no building distribution reallocation, no default network losses |
| (18)–(19), clause 7.1 | RER for district and multi-input generation | unit-consistent generator outputs/source shares, missing data rejected |
| (20)–(21), clause 7.2 | WHR for district and multi-input generation | distinct SOS/MOS/MIG owners, no double counting |
| (22), clause 7.3 | CHR = cogenerated heat / total generated heat | undefined if heat denominator is zero |

**Source hierarchy:** original BS EN 15316-4-5:2017 indexed chapter text and table titles were read; the final 2017 PDF uses graphic formula objects that were not recoverable from extracted text or rendered page images in this execution environment. The corresponding *FprEN 15316-4-5:2016* draft equation structure was used as a **secondary, non-authoritative cross-check** only. The Python v1.0 package was mentioned in Stage 6E.1, but executable bytes were unavailable, so no independent Python parity claims are made. Consequently every formula row in `stage6e2_equation_coverage.csv` remains **provisional**, not formally normative validated. The Stage 6E.1 audit inventory is retained unchanged for historical traceability.

## Semantics / physical consistency

- Energy inputs, generation output, district distribution losses, delivered and exported energy are in **kWh for the same accounting period**. CO₂ factors in **kgCO₂/kWh**; no silent 1000-fold conversion, no invented emission factors.
- `fPtot` is not forced to equal `fPnren+fPren` when a frozen published factor triple differs. A source conflict must be resolved by national/supplier evidence, not a numerical patch.
- A CHP unit is not arbitrarily divided between multiple recipient buildings or replicated as an on-site generator. The generator has one external owner; network losses belong to M3-6; building-side H505x ledger stays read-only.
- Zero denominators, negative losses, duplicate meters, unauthorized exports, incomplete evidence, invalid factor provenance (via frozen contract), mismatched timestep/scenario, and impossible energy closure fail explicitly.
- No first-party energy source default constants are embedded. A `SupplierVerified`, `National/M1-7`, or expressly selected Annex B source must be frozen by Zone Manager before numerical use.
- Detailed CHP with standalone external export is intentionally blocked until its own multi-output and export allocation topology has been independently verified. This protects from double credit. District cooling without CHP is supported through direct chiller/plant flows and optional RER/WHR; CHR is absent when cogeneration heat is undefined.

## Verification matrix (local 2026-10-31)

| Check | Outcome |
|---|---|
| Stage 6E.2 numerical test runner | 136/136 PASS |
| Unchanged Stage 6E.1 Frozen Contract test runner | 46/46 PASS |
| Main Grasshopper project with `UseGrasshopperStubs=true`, `MonolithicGhaBuild=true` | 0 errors / 0 warnings |
| Full `IVANCALC.Eaw.sln` build | **FAIL:** CS0433 duplicate type identities in Phase77.ExternalClimate and Phase78.IndoorConditions test projects, unrelated to the new EN 15316-4-5 types |
| Clean ZIP extraction + Stage6E2 / Stage6E1 tests + Grasshopper monolithic project build | **PASS: 136/136; 46/46; build 0 errors / 0 warnings** |
| Independent Python v1.0 comparison | BLOCKED, source archive bytes not accessible |
| EN 15316-4-5:2017 exact graphic formula verification | BLOCKED, PDF formula images inaccessible |
| Rhino 8 on Windows native load and end-to-end H505x | NOT TESTED |

The `.sln` problem is not silently fixed in this isolated normative stage because it affects existing test source type ownership; do not interpret the monolithic Grasshopper project build as an entire solution build.

## Reproduce / integration stage

On Windows run `scripts\RUN_STAGE6E2_EN15316_4_5_NUMERICAL.bat`; on Linux/macOS run `scripts/RUN_STAGE6E2_EN15316_4_5_NUMERICAL.sh`. Both use installed .NET 8 SDK. Test runner references Core C# project and does not need Rhino at runtime.

**Stage 6E.3** must freeze deterministic Zone Manager energy factors, choose explicit district network boundary and accounting timeslice, resolve remaining source-document parity blockers, and then atomically post the selected external supply factors to H5056/H5050 without duplicate distribution loss or external CHP fuel and export energy.
