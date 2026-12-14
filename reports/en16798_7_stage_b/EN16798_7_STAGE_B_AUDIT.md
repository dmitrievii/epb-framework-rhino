# EN 16798-7:2017-12 — Stage B C# numerical transposition and integration boundary

## Source and scope

- Frozen baseline: `EPB_Rhino_EN16798_7_StageA_SOURCE_CANDIDATE_FULL.zip`, derived from Stage 7.2R15, already an *uncompiled source candidate*.
- Independent normative reference: user-supplied `standard_package_EN16798_7_v1.0_final_audit_validated_selected_scope.zip`, retained unchanged in `reference_packages/`.
- This is a **source candidate**, **not** a validated C# release, a compliant implementation of all EN 16798-7 procedures, or a completed production ISO 52016 / H5057 closure.

## Transposition inventory

77 extracted equation rows in Python audited scope:

- 69 numbered equations (1–69), 1 Annex A equation (A.1), and 6 Annex B equations (B.1–B.6): **76/76 statically mapped to C# calculation methods**, see `EQUATION_CROSSWALK.csv`.
- One additional Table 11 altitude-density footnote: **external_reference_required**, with the unresolved 293 vs 288 source-family denominator conflict. It is NOT made executable via an invented coefficient.
- Static mapping means presence of callable source methods, **not** independent validation of their numerical parity.

## Expanded C# modules

- `En16798Part7NativeAirflowKernel.cs`: retains existing Stage A single-zone pressure root and Eqs. (62), (65)-(67).
- `En16798Part7Method1Expanded.cs`: Method 1 physical pressure path graph for leakage, open-window segments and pressure-based ventilation openings; independent prescribed mechanical flows; site weather wind and stack pressure; signed mass balance; separate mechanical versus uncontrolled outdoor inflow; heat boundary that does not pass infiltration through mechanical heat recovery.
- `En16798Part7AuxiliaryOperators.cs`: wind, air properties, Eqs. (7)–(69) numerical operators (mechanical scheduling, natural ducts, simplified windows, combustion, orientation and flow sums), and Annex B informative algebra without implicit national default selection.
- `En16798Part7VerificationInterfaces.cs`: external/national Method 2 validation adapter with report and input applicability evidence; Method 1 QA reporting. It NEVER creates a statistical Method 2 algorithm or national source coefficients by assumption.
- `IVANCALC.Eaw.En16798Part7.StageA.Tests`: source-derived C# numerical parity and negative-case tests added to the existing executable console runner, including 8,760 and 8,784 hours and windows.

## Repeated physical reference tests

From the user's Python package using explicit module path:

`PYTHONPATH=standard_package python -m pytest -q tests/test_core_equations.py tests/test_mass_balance_solver.py tests/test_method1_assembly.py tests/test_operating_states.py tests/test_remaining_equations_v07.py`

**245/245 Python tests PASS** (actually executed during this revision). A separate all-tests attempt reached 100% progress but was interrupted before emitting a final summary; no new full-suite PASS claim is made. The original Python package's own release reports 385 passing tests, which are distinct from the 245 rerun here.

Additional Python Method 1 reference with leakage + an N=2 window (3 segments), 100 kg/h mechanical supply, T_e=T_z=T_ref=293.15 K, rho=1.2 kg/m³: reference pressure `+0.331497072475031 Pa`. C# parity assertion is included but **NOT RUN**.

## Qualification / unresolved ownership

1. **.NET SDK unavailable** in this runtime (the separately uploaded ~217 MB SDK could not be obtained from file storage within materialization limits). No C# compilation, C# test execution or GH cold-load has occurred. `TreatWarningsAsErrors=true` remains applicable on the intended host; do not mistake static syntax checks for the build.
2. The existing standard Calculate / ISO 52016 production boundary exposes one aggregate ventilation rate. **Do not substitute EN 16798-7 Method 1 output there** until the thermal materializer separately owns mechanical (recovered) and uncontrolled outdoor air. New `SeparateSensibleBoundary` provides a typed preliminary separation, but is NOT connected to the production materializer.
3. Multizone and general duct pressure networks, hybrid switching strategies, CO2/humidity controller feedback and wind-Cp calculation methods still require physical models and user/national data. A Method 2 provider is an external source requiring public evidence; no automatic statistical method is invented.
4. One physical path must have one `PathId`; topology aliases using two IDs still need global reconciliation across Zone Manager, ventilation, H5057, and ISO52016.
5. EN 16798-1 normative required air rates must remain distinct from EN 16798-7 physical actual air movement. Mechanical heat recovery must never apply to infiltration or uncontrolled window supply.
6. No fan electricity, H5057, H5050 or auxiliary-energy ledger postings have been introduced. There is no claim of end-to-end national closure.
7. Informative Annex B data are not promoted to Austrian Annex A national selections; source-internal dimensional concern A.1/B.4 remains documented; independent normative cross-check required before live usage.

## Next release gate

- Compile cleanly with .NET 8; execute the expanded source-derived C# tests; address any compiler or numerical divergences.
- Integrate canonical physical path IDs and hour-by-hour control/topology from Zone Manager, including open-window states and actual mechanical systems (not demand-as-actual interpolation).
- Implement ISO 52016 thermal/moisture boundary with separate mechanical heat recovery and uncontrolled outdoor air, followed by independent hour-by-hour SITE/REFERENCE physical checks.
- Complete EN 16798-5-1 + H5057 fan electricity ownership and H5050 single ledger validation.
- Test Windows/Rhino 8 with real GHA and no GUID changes.

**Release status: SOURCE PORT CANDIDATE / 76 EQUATION OPERATORS MAPPED / C# EXECUTION NOT VALIDATED / H5050 HOLD.**
