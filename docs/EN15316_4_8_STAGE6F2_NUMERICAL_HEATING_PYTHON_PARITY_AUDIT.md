# Stage 6F.2 — EN 15316-4-8:2017, Clauses 6/7/8 Numerical Heating Physics & Independent Python Parity

**Scope:** complete source tree continuation from Stage 6F.1; isolated executable generation physics in EPB Core, without posting to H5056/H5050. This document distinguishes executable numerical equivalence from normative approval and Rhino-native integration.

## Sources and precedence

1. Primary source: user Library original **BS EN 15316-4-8:2017** (66 pages). The original is **not redistributed** in the source archive.
2. Supporting commentary: PD CEN/TR 15316-6-9:2017 (informative; original not redistributed).
3. Independently supplied Python `EN15316_4_8_2017_standard_package_v1.1_final_2017_spreadsheet_validation.zip`, SHA-256 `198dd8060ced72ef2380b16c032eb3f9375dee78fa8473d1d23c415b22e73415`, included unmodified in `references/en15316_4_8_2017/`.
4. The supplied spreadsheet derives from **2014 preliminary material**, not a proven final-2017 numerical workbook. Python v1.1 contains documented source-disposition choices and is a useful numerical oracle, **not** an independent certification of the final standard.

## Executable map: clause → frozen boundary → C# implementation → Python cross-check

| Part of EN 15316-4-8:2017 | Native implementation | Python oracle | Covered outputs |
|---|---|---|---|
| §5.3 multiple heaters in one room | `AllocateRoomDemand` | source §5.3 selection rule | Proportional room load by rated direct heat; energy sum retained; cannot allocate to unrelated room |
| §6, Eqs. (11)–(40), on/off | `CalculateOnOff` | `standard_core.solvers.calculate_onoff_heater` | Capacity / actual room output; iterative burner factor; fuel / auxiliaries; on/off times; recoverable losses |
| §7, Eqs. (41)–(73), high-low / modulating | `CalculateModulating` | `standard_core.high_low_modulating.calculate_high_low_modulating_heater` | Min-power cycling / intermediate continuous mode; capacity / factor; fuel / auxiliaries |
| §8.2, Eqs. (74)–(76), dry stove | `DryStoveRatedFuelInputKw`, `DryStoveChimneyLossPct` | `standard_core.product_data` | Rated fuel input and nonnegative flue loss; route otherwise reuses §6/7 |
| §8.3, Eqs. (77)–(81), water-connected local stove | `CalculateWaterStove` | `standard_core.water_connection.calculate_water_connected_stove` | Direct room heat / hydronic heat, rated ratio, on/off fuel/auxiliaries, optional automatic-feed factor |
| Stage 6F.1 frozen contract | `CalculateForFrozen` overloads | Frozen authoring/receipt tests | Identity, method, room demand and available static parameter agreement, AHU fan ownership, water feed identity |

All source quantities are **explicit** in the numerical input records, with power in kW, time in h, energy in kWh, temperatures in °C and loss/efficiency factors in numeric percent. Temperature/ventilation/loss operating inputs not represented in the Stage 6F.1 static parameter enumeration **must be resolved upstream**; no default is silently inserted. Frozen checking compares quantities present in the contract; it does **not** imply that every numerical parameter is fully authored by Zone Manager.

## Reproducible independent parity

- `scripts/GENERATE_STAGE6F2_PYTHON_PARITY.py` uses the **actual Python v1.1 implementation** (not equations transcribed from C#) to write immutable, deterministic `python_v11_independent_parity.json` with fixed random seed 20261031.
- The immutable fixture contains **728** cases, including canonical examples, randomized load/auxiliary/temperature/power profiles, zero-operation boundaries and 12 deliberate invalid inputs.
- `tests/IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests` compares **every returned field** to the independently computed Python expected output, including operating branch, iteration count, intermediate factors and all energy outputs; a C# rejected input must also be rejected by Python. Tolerance: relative `1e-8`, scaled at 1 for small quantities; this is a **floating-point cross-language tolerance, not a normative acceptance tolerance**.
- Additional **21** tests verify frozen identity, rated input, static parameter provenance, shared-AHU fan ownership, water/air heat separation, exact §5.3 room-demand share, and §8.2 Eqs. (74)–(76).
- Independent sanity invariants: no reported heat above declared maximum; nonnegative fuel and auxiliary demands; §8.3 water heat proportional to actual room heat.
- Local verification: **749/749 C# PASS** (728 oracle replay + 21 boundary checks); **526/526 Python v1.1 PASS**. All checks were then repeated after extraction of the distributable Source ZIP (see clean verification log).

## Previous-stage regression results

- Stage 6F.1 contract: 72/72 PASS.
- Stage 6E.1: 46/46 PASS.
- Stage 6E.2R1: 276/276 PASS.
- Stage 6E.4: 134/134 PASS.
- Stage 6E.5R1: 59/59 PASS.
- Stage 6C.9: 31/31 PASS.
- Monolithic `.NET 8` API-stub Grasshopper: 0 errors, 0 warnings.
- Grasshopper cold load: 135 concrete components, 2,332 source-defined types, 0 external IVANCALC DLL. Updated strict type-name SHA-256: `d34695fc13306e3b520c2379934527b01fb98c610461532cd874f2c9ebcac38c`.

**Do not add the above test counts together** without accounting for overlapping regression suites.

## Unclosed work / certification blockers

1. The main numerical kernels are isolated callable EPB Core methods, *not* an active dispatch from Zone Manager/Calculate. No H5056/H5050 entries are produced. A complete frozen, source-traceable authoring route for every explicit numerical input still needs implementation.
2. The other clauses, including §5.5 net/gross fuel basis Eqs. (1)–(3) and §6/7 external input preparation Eqs. (4)–(10), are not automatically resolved by this stage.
3. No on-the-fly Annex B default / national Annex A choice: external evidence remains compulsory. The Python audit has 37 source issues, including disputed references and interpretation decisions; these have not been legally adjudicated.
4. The Python-produced test vectors are **not independently published final-2017 validation examples**; this validates Python–C# equivalence over tested inputs, not universal normative correctness.
5. On/off / modulating boundary models are time-step steady and follow Python's stipulated zero-operation policy. The source does not invent transient thermal inertia or storage coupling.
6. Real Rhino 8 for Windows and live Grasshopper UI behavior are **not tested**. Only `.NET 8` API-stub build and managed cold-load are proven.
7. §5.3 dedicated transfer to neighboring rooms may be modeled only after its capacity and transfer device are proven; this release does not create an implicit duct or assign heat to an arbitrary adjacent room.
8. Shared-air-handler fan, burner electrical power and hydronic circulation remain distinct ownership categories. Water-connected stove output is heat **available to the water circuit**, not a second direct-zone emission.

## Reproduction

- Python reference: extract the included original ZIP; `cd standard_package; python -m pytest -q`.
- C# parity: `scripts/RUN_STAGE6F2_EN15316_4_8_NUMERICAL_PARITY.bat` on Windows with .NET 8; `.sh` on Linux.
- Rebuild vectors: `python scripts/GENERATE_STAGE6F2_PYTHON_PARITY.py <extracted-standard_package> tests/IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests/data/python_v11_independent_parity.json`.
- Monolith test: `dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true`; then `dotnet run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release -- --cold-load`.

**Suggested next:** Stage 6F.3 — frozen device-data resolution + hourly ISO 52016 heat-service ownership + Stage 6F.2 calculated generation into H5056/H5050, with UI and Rhino-native validation tracked separately.
