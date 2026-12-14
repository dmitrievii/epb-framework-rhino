# Stage 6D.2 — EN 15316-4-4:2017 normative load-profile numerical CHP physics

Date: 2026-10-31. Source: BS EN 15316-4-4:2017 (user Library, 32 pp.); Python v0.9 `standard_package_v0.9_final_audit_original_normative_priority.zip` from Stage6D1. This is **a source-verified, tested numerical implementation**, NOT independent product validation, accreditation, native Rhino verification, or end-to-end Energieausweis compliance.

## Executable scope

- `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part44LoadProfileCalculator.cs`: one physical CHP generator, Eq.(1)-(29) plus alternative Eq.(7a), EN 15316-4-4 §6.4, §7.
- `En15316Part44FrozenChpContract.cs`: unchanged Stage6D1 frozen authoring, explicit M10-8 dispatch and manufacturer product data.
- No change to Calculate, Zone Manager authoring UI, EN15316-5, national H5056/H5050, net-electricity exchange, generation device topology, Grasshopper component GUIDs or existing launchers. No actual dispatch is invented.

### Calculation by source equation

| Equations | Implementation and boundary |
|---|---|
| (1) | `min(P_th,100+sup100, Q_CHW,gen,out/t)`; infeasible **confirmed** generation receipts above capacity are rejected instead of silently treating unmet heat as delivered. Required generation output is an independently resolved M10-8 receipt, NOT automatically the Table11 `Q_CHW,dis,in`. |
| (2), (3), (4) | Piecewise linear electrical power, converted to gross electricity (kWh). Standby abscissa provenance and strict test-point ordering required. |
| (5), (6), (7) | Independent piecewise auxiliary power and electric energy. |
| (7a) | Explicit alternative when ONLY net electrical production is known; uses standby auxiliary power and positive recorded standby time. Gross electrical generation is still a separate manufacturer value, **not automatically derivable from net power**. |
| (8)–(12) | Pilot + standby loss; manufacturer input and algebraic heat loss at the two test points. Signed raw values preserved. |
| (13)–(15) | Piecewise generation losses; absolute values from (11)/(12) are used for interpolation as the final EN text commands. If raw algebraic losses are negative, the inconsistency remains inspectable. |
| (16), (17) | Recoverable **standby** losses only if `CGN_LOC=INT`, never the full generation loss. |
| (18), (19), (20)–(24) | Fuel input by first-law sum of useful heat, gross generated electricity, and generation losses. One and only one immutable Annex A fuel code (BF/BG/BM/NG/OI). Electrical auxiliaries remain an **independent** electrical energy entry and are not silently netted from fuel or output. |
| (25)–(29) | Diagnostic electrical/thermal efficiency, full-load equivalent hours, expenditure and net electric/heat ratio. Undefined zero-denominator ratios are null, not made up. |

### Approved architecture

- CHP generator owns fuel intake, useful thermal output, gross electrical generation, generator standby/pilot losses, and its own auxiliary power.
- EN 15316-5 owns **separate external storage** losses and state. If the CHP has a manufacturer-tested integrated supplementary burner, the combined second test point owns that heat; do **not** also post it as an independent boiler. M10-8 controls demand and external dispatch, not this calculation kernel.
- Generation energy is **not** a fraction of common heating+DHW storage discharge. No imaginary source-of-heat shares.
- H5056 and H5050 posting, electrical grid self-consumption/export allocation, PV coexistence, and national fuel factors are **not** activated by Stage6D2. Subsequent stage must prove exclusive ownership and avoid duplicate electrical/fuel accounting.

## Validation and provenance

- Original user Python v0.9 suite: **205/205 PASS** (re-executed).
- **112** new Python v0.9 procedure-level fixtures independently computed by executing the original unmodified `standard_core.load_profile.calculate_load_profile_step`, persisted in `tests/IVANCALC.Epb.EN15316Part44Stage6D2.Tests/python_v09_reference.csv`.
- Fixtures cover seven thermal operating points (`0,1,4,8,12,16,20 kW`) × two time bases (1 and 2 h) × INT/EXT × Eq.(7)/Eq.(7a) × ordinary and algebraically-negative test point losses.
- Numeric parity checks individual energy/power outputs, efficiency, diagnostic ratios and signed/algebraic test point losses (not just annual fuel).
- Additional 8760-hour synthetic trajectory checks conservation per hour; aggregate heat, electrical output, auxiliary electricity and recoverable losses. Distinct physical identities and climate scenarios cannot be aggregated. Synthetic profiles are NOT a normative manufacturer calibration or independent standard example.
- New C# tests: **11,381/11,381 PASS**; frozen Stage6D1: **43/43 PASS**.
- Monolithic .NET8 strict-stub build: **0 errors, 0 warnings**; cold-load: **133 components, 2267 source-defined types, zero external IVANCALC DLL dependencies**.
- Stage6C9 **31/31**, Stage-H **114/114**, Stage6B6 **30/30**: previously built regression executables pass; their dependency assemblies were not freshly rebuilt in this pass. New core files do not change those algorithms.
- Strict Windows Rhino8 build / native Grasshopper user run: **NOT tested**.

### Not independently validated / open normative source conflicts

1. The Python v0.9 final audit has **no independent clean end-to-end normative reference**; C#–Python agreement is parity with the user's implementation, not an independent EN certification.
2. The original EN 15316-4-4 Eq.(12) and the companion CEN/TR 15316-6-7 worked example differ. Original standard governs; no executable fallback/alternate TR literal. The published TR number around `33.431 kW` is NOT forced to match the original EN result around `33.793 kW`.
3. The EN instructs use of absolute (11)/(12) losses before interpolation. Negative algebraic source values signal test-data quality/energy-closure inconsistency; that risk is exposed in step results and must be adjudicated before legal H505x use.
4. Test-point consistency (independent EN 50465 manufacturer evidence) and installed CHP boundary must be verified. Illustrative synthetic tests are not product test validation. No automatic default test points, standby abscissa, corrections for ambient/water temperatures or external storage losses.
5. Eq.(1) by itself describes a cap but does not resolve upstream unmet demand. For a frozen receipt claiming already-generated useful heat above capacity, this C# API rejects rather than silently truncates; physical dispatcher must settle unmet demand before submitting a receipt.
6. If initial requested useful output lies **below a positive** measured standby interpolation abscissa, the standard has no prescribed branch: fail closed.
7. Exact annual heat/electricity balances should be validated end-to-end with real CHP product, storage charge, boiler supplement, carrier demand, export and national H505x before enabling Calculate.

## Test launch and reproducibility

- Windows: `scripts/RUN_STAGE6D2_CHP_NUMERICAL.bat` (requires installed .NET8 SDK). Root `build.bat` and `install.bat` unchanged.
- Linux/CI: `dotnet run --project tests/IVANCALC.Epb.EN15316Part44Stage6D2.Tests/IVANCALC.Epb.EN15316Part44Stage6D2.Tests.csproj -c Release`.
- Python reference regeneration (optional, **only after extracting reference ZIP and identifying `standard_package/`**): `python tests/IVANCALC.Epb.EN15316Part44Stage6D2.Tests/generate_python_reference.py <path-to-standard_package>`; commit generated fixtures only after review against the known audited v0.9 ZIP.

## Next step

Stage 6D.3: EN 15316-4-4 CHP + EN 15316-5 Storage + H5056/H5050 **single-device-ownership integration**. Must explicitly model CHP heat-to-storage, gross generated electricity vs pump/auxiliary draw, net/self-consumed/exported electricity, independent fuel carrier and one provenance ledger. No duplicate CHP integrated burner with an outside generator.
