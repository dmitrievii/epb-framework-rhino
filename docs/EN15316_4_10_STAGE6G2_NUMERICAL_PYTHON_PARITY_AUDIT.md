# Stage 6G.2 — EN 15316-4-10:2017 numerical wind generation and independent Python parity

## Scope, inputs, and traceability

- Previous full-source baseline: Stage 6G.1 `IVANCALC_Eaw_EPB_EN15316_4_10_STAGE6G1_NORMATIVE_AUDIT_FROZEN_WIND_FULL_SOURCE.zip`.
- Original primary standard: `BS EN 15316-4-10:2017`, Clauses 5.5–5.8 and Annex A/B/C, available in user Library; licensed PDF is **not** redistributed.
- Independent oracle: the **unchanged** `reference_packages/EN15316_4_10_standard_package_v1.0_final_audit_validated.zip` included with the source. Original Python audit: `PASS_WITH_CLASSIFIED_LIMITATIONS`.
- New C# source: `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part410NumericalWind.cs`.
- Existing static contract: `En15316Part410FrozenWindGenerationContract.cs`, not altered or replaced.
- Dynamic input: `En15316Part410MonthlyWindReceipt`, validated against the frozen turbine and weather-station IDs, month duration, and provenance.
- Generated output: `En15316Part410MonthlyGenerationReceipt`: one turbine / electrical bus / generation owner, scenario, month, Weibull parameters, exact per-class electric output W and monthly production kWh. This is a **generation receipt, not an H5050 posting**.

## Normative equation inventory and program mapping

| Original | Calculation | C# callable method | Independent verification |
|---|---|---|---|
| (1) | `v2 = v1 (h2/h1)^alpha` | `HubWindSpeed` | Python monthly parity + scalar |
| (2) | Weibull **density** | `WeibullDensity` | scalar; interval integral verified against Python |
| (3) | `Pwind = 0.5 rho A v^3` | `WindPowerWatts` | scalar + 1-m/s classes |
| (4) | `Pwps = f_mean * Pwind` | `ElectricalCapacityWatts` | scalar + classes |
| (5) | multiplicative efficiency chain | `MeanPowerCoefficient` | scalar + input evidence required |
| (6) | `t_class=24 days P(class)` | `ClassOperatingHours` | scalar + per-class parity |
| (7) | `WS=2v2/sqrt(pi)` | `WeibullScale` | scalar + derived/supplied WS parity |
| (8) | `sum(Pw * hours / 1000)` | `MonthlyYieldKilowattHours` | scalar + aggregate parity |

Equation (2) returns the continuous density with reciprocal velocity units. For class durations the CDF difference `F(upper)-F(lower)` is used. The exact interval approach follows the supplied independent Python implementation, avoiding the dimensional error of treating point density directly as a percentage. The fallback route uses [v−1, v] for v = 4,...,16 m/s; this includes a class extending below nominal cut-in, as in the Python reference. A revised cut-in interpretation must be adjudicated against original source, not hidden in this stage.

## Product curve route

The explicit manufacturer class-power route uses as-supplied, complete contiguous class intervals and electrical power values. It does **not** silently interpolate manufacturer points, clamp to a nominal power plateau, or multiply a previously declared electrical class capacity by the fallback coefficient. Product provenance and immutable class list are validated by the frozen authoring contract. A manufacturer power curve must be supplied as capacity per velocity class and traceable to its manufacturer/source.

## Independent parity test design

- `scripts/stage6g2_generate_python_parity.py` extracts the **original unchanged** v1.0 Python ZIP to a temporary directory and generates reference output directly from `standard_core.monthly`.
- 400 deterministic seed `15316410` cases test two routes, varied wind speed, rotor area, height exponent, hub height, Weibull shape, density, calendar days (28/29/30/31), and measured vs calculated Weibull scale.
- Two additional Annex C diagnostic cases reproduce the fallback and the printed class-power replay.
- `tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests/fixtures/python_parity_402.json` stores reference **per-class** values and totals; the C# runner validates all classes, hours, probabilities, power and energy in double precision (3e-11 relative tolerance).
- Additional tests cover all eight scalar equations, invalid inputs, a continuous 12-month year, and prevention of incomplete year calculations.
- Tests: **419/419 PASS** in the development tree (402 Python replay cases + 17 scalar, ownership, boundary and annual tests).
- Python original package reports **83/83 PASS**, but this is not independent closure of Annex C.

## Annex C source discrepancy — preserved rather than calibrated

| Calculation | kWh |
|---|---:|
| Published Annex C result | 2,984.262000 |
| Formula-chain fallback, with published inputs | 3,174.957047772620 |
| Published class-power replay (rounded displayed powers) | 2,984.209889746066 |
| Fallback discrepancy | **+190.695047772620** |
| Published class-power discrepancy | **−0.052110253934** |

The original example's displayed power column contains rounded/implicit information and is not reproduced end-to-end using printed source inputs; the Python audit's `PASS_WITH_CLASSIFIED_LIMITATIONS` status remains. No density, coefficient, nominal-power clamp, or product curve was invented to force published agreement. The C# / Python parity shows implementation equivalence on the stated scenarios, **not** that the original example is internally consistent.

## Regression and artifact boundaries

- Stage 6G.1 Frozen Contract: **54/54 PASS**.
- Stage 6F.2 Python parity regression: **749/749 PASS**.
- Stage 6F.4R3 H5056/H5050 controlled scenario: **18/18 PASS** (diagnostic `EAW-H5050-LEDGER-CARRIER-001` retained in existing test output).
- Monolithic .NET 8 API-stub Grasshopper build: **0 errors and 0 warnings**.
- Cold-load: **135 GH components, 2,375 source-defined types, 4,009 raw assembly types, 0 external IVANCALC DLLs**, inventory SHA-256 `0aaa9a1c93619d6c5a7d660912d4f7863c6da1e8926bcb7492b0db6fb055f8c3`.
- Native Windows/Rhino 8: **NOT TESTED**.
- A separate legacy Stage 6E.1 invocation **timed out**; it must not be counted as a fresh PASS in this stage.

## Explicitly not implemented in Stage 6G.2

No device authoring UI, electrical auxiliary load deduction, shared bus PV/CHP dispatch, hourly wind profile reconstruction, grid imports/exports, native Calculate activation, H5050 final-energy offset, or national renewable indicators are calculated or posted. The energy receipt represents turbine generation only. Stage 6G.3 must reconcile turbine output and auxiliary use with a unique generation owner and one electrical balance before using it in building-energy accounting.

## Reproduce (requires .NET 8 and Python with pytest)

```sh
python scripts/stage6g2_generate_python_parity.py
DOTNET=/path/to/dotnet
$DOTNET run --project tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests.csproj
$DOTNET build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
$DOTNET run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -- --cold-load
```

For native Rhino 8, separate Windows SDK, Grasshopper document serialization, UI and Calculate tests are required.
