# EN 16798-7:2017-12 integration — Stage A (implementation candidate)

Source baseline: EPB Rhino Stage 7.2R15 full source (itself an uncompiled implementation candidate).
Reference: `standard_package_EN16798_7_v1.0_final_audit_validated_selected_scope.zip` provided by the user.

## Verified in this preparation

- Python normative package inspected: 125 archive entries; v1.0 selected-scope audit reports 76 of 77 equation rows implemented; 40/40 audit gates; 385 tests (author's prior release results).
- Independent Python execution in the current session: 244 selected equation/assembly/solver/state/QA tests PASS, plus 14 release/companion tests PASS. The original full run timed out at ~92% with no reported failures and is NOT claimed complete.
- Implemented a **C# source candidate** `src/IVANCALC.Eaw.BuildingIntegration/En16798Part7NativeAirflowKernel.cs` and an executable-console test project. C# compilation and all C# assertions are **NOT RUN** because `dotnet` is not available in this environment.
- Only a narrow, physically explicit portion is ported: Eq. (62) leakage, (65)/(66) density-based signed mass conversion, (67) zone balance, and a strictly bracketed Method 1 numerical root with user-specified tolerances. This is not full transposition of 76 equations.

## Numerical source-derived reference values (Python)

A synthetic single zone, one leakage path `C=100 m3/(h Pa^n)` and `n=0.65`, external equivalent pressure 0 Pa, `rho_external=1.20 kg/m3`, `rho_zone=1.18 kg/m3`, bracket [-40,40] Pa, mass tolerance 1e-7 kg/h, pressure tolerance 1e-12 Pa:

| Mechanical source (kg/h) | p_zone (Pa) | Mass residual (kg/h) | Source |
|---|---:|---:|---|
| +100 supply | +0.7751973811537027 | -6.251836737e-8 | Python `leakage_path_airflow_m3_h`, `solve_zone_reference_pressure_pa` |
| -100 extract | -0.755409945268184 | -3.022556427e-8 | Same |
| +80 supply, -30 extract | +0.2668635291047394 | +8.963498033e-8 | Same |

The C# console test contains comparisons for the first two cases and 8760/8784 hour loops, but is NOT executed.

## Physical identity and normative ownership

1. EN 16798-1 specifies required indoor-environment and air-quality parameters; its required airflow is **not** converted into the EN 16798-7 actual airflow.
2. EN 16798-7 Method 1 owns pressure-driven envelope path flows and actual ventilation mass balance. Mechanically supplied/extracted mass is accepted only as separately sourced M5-6 data.
3. Physical path IDs must be unique. Same physical leakage/duct airflow may not be inserted as both an external prescribed path and an Eq. (62) path. The current source can reject duplicate IDs, but it cannot detect an alias with a different ID; topology adjudication is still required.
4. Density uses explicitly supplied air states. The unresolved Table 11 altitude/density denominator (293 vs 288 source-family conflict) is not resolved by a hidden default.
5. Pressure-dependent window openings, wind field, stack-pressure construction, multizone networks, natural/hybrid duct laws, Method 2, national Annex A selections and controllers are **not implemented in this Stage A C# subset**. Existing Python reference covers selected additional procedures or exposes explicit external interfaces.
6. The source reference's informative CEN/TR 16798-8 example reaches **24/24 direct** displayed-precision matches and **7/10 integrated** matches using printed inputs. No invented numerical tolerance or recovered hidden spreadsheet input is applied.
7. Mechanical, infiltration/window/pressure-driven flows must remain separate at the ISO 52016 boundary. The current `EawHourlyVentilationControlResult` exposes a **single aggregate flow**, and the mechanical HR control uses that aggregate. Therefore Stage A **does not wire the new flow directly into ISO 52016**: such wiring would incorrectly apply heat recovery to uncontrolled outdoor inflow.
8. No new fan electricity or H5057/H5050 postings are created. EN 16798-5-1 and H5057 must be reconciled before energy ownership is enabled.

## Release gates for next Stage B

1. Run `.NET 8` console tests from this ZIP and all existing R15/ISO52016/ventilation regression suites.
2. Provide an explicit hour-by-hour path topology from Zone Manager: leakage areas/coefficients, openings, elevation, wind pressure, mechanical supply/extract source IDs and actual operation states; no generation of 8760 synthetic pressure states from monthly data.
3. Add boundary integration to ISO 52016 with separate mechanical supply temperature/heat-recovery and uncontrolled infiltration/window outdoor temperatures. Include mass/enthalpy balances and demand-vs-actual comparison for IAQ control.
4. Implement fixed-schedule, CO2-demand, natural-window displacement and hybrid hystereses only from explicit controller designs, with feedback from temperature/CO2/humidity states; no fabricated normative thresholds.
5. Run Python-to-C# differential cases from genuine, named reference examples, with explicit tolerance/source provenance, then yearly SITE and REFERENCE with 8760/8784 hours, mixed-mode controls, and other HVAC devices.
6. Prove lack of double count in H5057 electricity and H5050 final-energy ledger.

Status: **SOURCE IMPLEMENTATION CANDIDATE / NO COMPILE / NO PRODUCTION H5050 CLOSURE**.
