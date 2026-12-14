# Stage 6E.2R1 — Independent Python v1.0 cross-language audit (2026-10-31)

## Source identity / baseline
- Baseline C# source archive: `IVANCALC_Eaw_EPB_EN15316_4_5_STAGE6E2_NUMERICAL_CHP_ALLOCATION_FULL_SOURCE.zip`, SHA-256 `13374da63bdb105730bcb192fce685ab18d8c8c160a6c1bb43609df5cc1cde09`.
- User-supplied independent reference: `BS_EN_15316_4_5_2017_v1.0_final_audit_validated.zip`, SHA-256 `6853a3353fb944fb1b1ac48c51d419021d3fc69f481001ad9627e795ace968a7`.
- Both ZIP archives: `testzip()` PASS. Python archive contains 83 members and a complete set of package tests, implementation registers, source fixtures and documentation.
- Original 2017 PDF equations were **not visually re-read** in this verification. Accordingly this audit confirms parity with the provided validated Python implementation and its companion TR examples, not independent manual verification of every graphical normative equation.

## Executed tests and their precise meaning
- Python v1.0: `python -m pytest -q tests`: **306/306 PASS**.
- Python `python run_validation.py`: **64/64 PASS**, informative CEN/TR 15316-6-8:2017 Annex B B.1–B.7 numeric reference examples.
- C# Stage6E2R1: **276/276 PASS** (includes 64 individual unrounded C#/Python comparisons, 64 individual source-displayed rounding assertions, one fixture-coverage assertion, existing regression tests, and added high-level API tests).
- Independent fixture: `tests/IVANCALC.Epb.EN15316Part45Stage6E2.Tests/companion_tr_64_reference.json`; generated from the reference package's `reports/validation_report.json`. Precision of raw C#/Python checks: `abs(delta) <= 1e-11*max(1,abs(expected))`; printed TR comparison follows source-listed decimal places with half-away-from-zero rounding, corresponding to positive/negative ROUND_HALF_UP.
- Full 64-entry numerical comparison retained in `audit_inventory/en15316_4_5/stage6e2r1_python_csharp_tr64_matrix.csv`.
- Stage6E1 frozen-contract regression **46/46 PASS**.
- Main monolithic Grasshopper .NET 8 stub build **0 errors / 0 warnings**.
- Clean-source ZIP extraction and rebuild/test: see final verification section of the release manifest.

## Differences found and repaired
1. **Formula (18), multi-carrier RER:** former scalar district SOS/MOS tuple collapsed carrier-specific factors. Added `DistrictRenewableRatio(sos[],mos[],mig,rer)` retaining every individual carrier factor. Scalar overload remains a documented restricted one-SOS/one-MOS case. Source-level input now supports arrays with a sum-to-meter reconciliation check.
2. **Formula (20), WHR MIG energy symbols:** Python distinguishes `Eout,gen,mig` used in the numerator from `Eout,mig` in the denominator. Added a six-argument explicit method and high-level required `MultiInputGenerationOutputForWhrNumeratorKWh`. Prior five-argument method is retained solely as a backwards-compatible *restricted equality case*; not used by the high-level result when MIG is nonzero. No silent equality inference.
3. **Formulae (13) and (14), hybrid CHP:** former C# implementation rejected hybrid mode altogether, despite the normative requirement to exclude non-cogeneration flows before applying the allocation. C# now computes Carnot and alternative-production alpha from isolated `Eel,cm`, and correctly attributes excluded noncog heat/electricity fuel back to its own service. Requires evidenced split (sigma and noncog efficiency, or declared full mode) and verifies source fuel conservation. No arbitrary fuel split.
4. **Full cogeneration mode:** when explicitly evidenced, `Eel,cm = Eel,pr` and `Eel,ncm=0` do not require an artificial sigma. This permits direct companion TR B.5 validation.
5. **Formula (9), mixed mode:** reviewed against Python formula and Clause 6.2.2.1.1 exclusion procedure. The scalar Python function expects isolated `Ein` from the caller; the integrated C# evaluator uses `Ein - Ein,T,ncm` for applicable methods. This is intentional input-boundary normalization, not a changed normative formula. Existing mixed-mode synthetic closure checks were retained.

## Scope / remaining blockers
- This is **not** a claim that all EN 15316-4-5:2017 source equations have been independently visually checked; only corresponding Python extraction and validation registers were available in this run.
- EN ISO 52000-1 / M1-7 weighting factors and M3-6 / EN 15316-3 external distribution loss/auxiliary calculation remain externally supplied and verified at the interface. Do **not** invent internal calculations.
- The informative CEN/TR Annex B validation examples are not all equivalent to building-project end-to-end tests. Full native Rhino 8 and H5056/H5050 integration remain untested/unconnected. Static configurations remain frozen at Zone Manager boundary.
- The existing full `.sln` has CS0433 duplicate type identities in unrelated Phase77/Phase78 test projects; success of the monolithic Grasshopper build is not success of the entire solution build.
- Higher-level strict validation is intentionally different from the permissive raw Python equation kernels: negative-energy, impossible CHR/RER/WHR, missing evidence, and inconsistent owner/meter boundaries fail explicitly.
- No default heat source primary-energy or emission factors were inserted. No modifications to H5056/H5050 calculation or other generator submodules.

## Reproduce from source
1. With .NET 8 SDK, run `scripts/RUN_STAGE6E2_EN15316_4_5_NUMERICAL.sh` (or `.bat`) from extracted archive; it executes the combined C# synthetic + parity suite.
2. For independent source: extract the separate user-supplied Python reference ZIP and run `python -m pytest -q tests` and `python run_validation.py` inside `standard_package`.
3. Check `stage6e2r1_python_csharp_tr64_matrix.csv` for individual identities, values, and rounding.
