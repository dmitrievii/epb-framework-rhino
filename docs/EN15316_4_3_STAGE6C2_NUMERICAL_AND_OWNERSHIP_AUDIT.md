# Stage 6C.2 — EN 15316-4-3:2017 Numerical Solar Thermal & Photovoltaic Integration

**Status:** numerical C# source engines integrated into `IVANCALC.Epb.Core.TechnicalSystems`, compiled into the cumulative Grasshopper assembly. **Not yet H5056/H5050 posted** and no native UI method selection has been added. This release cannot legally or physically replace a source in an existing Austrian Energieausweis without exclusive ownership selection.

## Sources and source-precedence

- Original BS EN 15316-4-3:2017 was available for examination from the user's Library; compared relevant main-clause formulas/units with the user-supplied v0.8 Python audited companion in `validation/en15316_4_3_2017_v08_reference/`. The original copyright PDF is **not bundled** in this source ZIP.
- Reference Python v0.8: `501/501` tests pass. An implementation comparison on selected Methods 1–6 inputs was performed with their source-equation APIs.
- Any 2017 formula vs companion CEN/TR difference is recorded as a source conflict, not an instruction to tune the program to the numerical TR result.
- No unvalidated Annex B/default manufacturer coefficient is injected into the production numerical runtime. All test-product data, climate and correlation constants are explicit function inputs.

## Numerical routines added

| Method / clause | Native C# route | Coverage | Remaining HOLD |
|---|---|---|---|
| M1, 6.1.1.4 Eqs.1–13 | `En15316Part43SolarTestMethod1.Calculate` and equation helpers | Lab test distribution factor, interpolated test result (helper), preheat vs supplementary backup, solar fraction, storage/loop losses, recoverable losses, solar/backup auxiliary reductions | Actual measured test-report mapping, native authoring, national postings |
| M2, 6.1.2.5 Eqs.13a–48 | `En15316Part43Numerical.CalculateSolarMethod2` / `CalculateSolarMethod2Year` | Full single-service monthly F-chart: X/Y, correction polynomial, storage loss (Formula 38), useful contribution cap, backup heat and pump electricity, twelve-month energy closure | Service split with shared collector/storage (separate clause 6.1.2.5.2/5.3), zero-heat-use policy, native tank ownership |
| M3, 6.1.3.4 Eqs.49–61 + Table14 | `En15316Part43HourlySolar.Calculate` | One-hour source-owned four-pass collector–storage iteration, final cap, threshold, temperature update, auxiliary and recoverable losses; typed storage delegate | EN 15316-5 actual hourly storage callback in Calculate, hourly annual dispatcher, source conflict on printed Formula 58 |
| M4, 6.2.2 Eqs.62–64 | `En15316Part43Numerical.CalculatePv` | Annual PV generation with explicit irradiation, peak power and performance factor | Exclusive building electricity owner |
| M5, 6.2.3 Eqs.65–67 | Same, 12 source months | Monthly PV generation and yearly aggregation | H5056/H5050 national ledger replacement policy |
| M6, 6.2.4 Eqs.68–69 | Same, 8760/8784 source hours | Hourly PV generation; years 8760 or 8784; no synthetic missing intervals | Hourly PV source/bus materialization and native workflow |

The solar method 2 request is currently **one service per calculation**. The frozen authoring contract is deliberately not auto-translated from the existing H5056 solar device defaults. The EN 15316-5 frozen storage owner is required by all solar-thermal contracts, but its physical callback is still external to these kernels.

### Physical and source safeguards

- PV output is electrical energy `Eel;pv;out`. The PV sub-system reports zero thermal output, auxiliary energy and recoverable thermal losses (see 6.2.2.8–6.2.2.11). Downstream inverter or distribution accounting must not be double-charged; `f_perf` includes PV subsystem performance.
- Method 2 Eq.(38) uses the source-verified factor order: `H * (V_solar/V_total) * [T_low+(T_high-T_low)*f_tmp-T_ambient] * f_tmp * hours / 1000`.
- Method 2 energy closure is asserted independently month-by-month: `Qsolar + Qbackup = Quse + Qbackup-storage-loss` (Eq.40), within numerical precision.
- Method 3 Eq.(58) is evaluated in dimensionally consistent SI units for **one hour**: `DeltaT = Q(kWh)*1000/(2*m_dot(kg/s)*cp(J/(kg K)))`. This follows the project's single physically correct executable policy. The standard's printed units are ambiguous and remain documented, with no second literal executable branch.
- Method 3 night zero-plane-irradiance bypasses division by zero in Eq.(53), forces no collector solar output and still uses the standard's Eq.(60) zero-output auxiliary branch. This night boundary is physically inferred from the minimum-output gate, not a verbatim separately printed conditional; validate against real 24-hour cases before release posting.
- Method 3 accepts an EN 15316-5 response only when its accepted heat is finite, nonnegative and **not greater than requested input**. The four calls are always sequenced 0,1,2,3, with final flag only on call 3. No zero-energy storage placeholder is fabricated.
- Any newly created solar/PV result explicitly carries `NO_H5056_H5050_POSTING...` as its posting boundary, rather than writing an amount into native energy ledgers. The old Austrian sources remain unchanged.
- No Grasshopper component IDs, slots or authoring defaults changed.

## Tests executed (2026-10-30)

| Evidence | Result |
|---|---|
| Python reference v0.8 suite | 501 PASS |
| Stage6C1 C# frozen authoring contract | 13 PASS |
| Stage6C2 C# numerical and safety tests | 64 PASS |
| ISO 52016 | 60 PASS |
| ISO 13790 | 120 PASS |
| Stage H EPW ↔ AT bridge | 114 PASS |
| Stage 6B.6 heat-pump shared topology | 30 PASS |
| .NET 8 strict-stub monolithic build | 0 errors, 0 warnings |
| Cold load / frozen type count/hash / GH identities | 3644 CLR, 2196 source-defined, 133 components PASS |
| Real Rhino 8 / native Grasshopper execution | NOT TESTED |
| Actual PV/solar contribution posted to H5056/H5050 | NOT IMPLEMENTED, guarded intentionally |

## Decision required to proceed to Stage 6C.3

The independent BS EN and Austrian H5056 methods can both calculate solar/PV energy for the **same device**. The standards' calculation clauses do not specify how this software's two simultaneously available methodologies should arbitrate source ownership. User decision:

**When the author explicitly chooses EN 15316-4-3 for a device, should its numerical result REPLACE H5056's generation for that same device in native H5056/H5050 energy ledgers (with explicit exclusive-owner records), or should EN 15316-4-3 remain a separate research/comparison ledger while Austrian H5056 always owns Energieausweis generation?**

Until decision, **no silent replacement and no duplicate credit**.

Other open data dependencies (do not infer): Method 1 measured test report; Method 2 service split and Annex A coefficients; Method 3 native EN 15316-5 hourly storage connection; PV product test/system performance and weather plane time bases.
