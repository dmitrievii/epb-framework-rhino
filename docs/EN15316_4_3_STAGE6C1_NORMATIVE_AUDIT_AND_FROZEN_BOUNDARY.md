# Stage 6C.1 — EN 15316-4-3:2017 audit and frozen source contract

## Source inventory

Input: user-supplied `EN 15316-4-3(1).zip`; package `standard_package/`, v0.8 companion-TR validation and external-reference resolution. Embedded read-only copy: `validation/en15316_4_3_2017_v08_reference/`.

The supplied standard package registers **102 equation rows, all `implemented`**, and **103 table rows**, of which 71 are implemented as data, 19 external-reference-required, 8 no-code informative and 5 no-code explanatory (per CSV inventory). The implementation map has 25 external-reference-required records. Test suite on the supplied Python package: **501 passed**. These are software reference checks, not a normative certification.

Main standard identified by source manifest: BS EN 15316-4-3:2017, SHA-256 `fcc2ddc6a391ae97b21d90a6d8fe80ef3a3739c8c74ee61b7c1ace8931b1ca40` (the PDF is **not included**). Companion CEN/TR 15316-6-6:2017 is informative, with no published numerical validation tolerance; its three Clause-11 XLSM workbooks are not included. Source claims are grounded only in provided reference package and its audit, not independent re-extraction of either original PDF.

## Physical ownership, existing EPB Rhino and method choices

| Standard route | EPB Rhino existing input | Frozen boundary and current status |
|---|---|---|
| Method 1, solar-thermal test procedure | Stage-D SolarThermal geometry, collector area, zone/service | Separate product/test and storage/test-system reference required; `HOLD` for numerical implementation |
| Method 2, solar thermal monthly | Stage-D collector geometry, static parameters, monthly climate from AT/EPW | Explicit monthly procedure selection, service allocation, product/default provenance and EN 15316-5 storage owner required; `HOLD` |
| Method 3, solar thermal hourly | EPW/ISO 52010 climate, source-owned collector geometry | Hourly collector/storage feedback protocol (four-pass package reference); explicit 1-hour storage callback from EN 15316-5 required; `HOLD` |
| Method 4, PV annual | Existing PV geometry/technology/electrical bus | Explicit Method 4/test evidence/annual plane irradiation; avoid duplicate H5056 PV credit; `HOLD` |
| Method 5, PV monthly | Existing PV and monthly climate | Explicit Method 5/test data/irradiation and independent building electrical bus; `HOLD` |
| Method 6, PV hourly | EPW/ISO 52010 irradiation and PV face normals | Explicit Method 6 product data and hourly irradiation, qualitative annual comparison kept as review, `HOLD` |

Existing `EawSolarThermalData` contains `CollectorConversionRateEta0` and `CollectorLinearLossFactorA1WattsPerSquareMetreKelvin` defaults. These are **not** automatically interpreted as authoritative EN 15316-4-3 method parameters. Existing `EawPhotovoltaicData` has H5056-backed default module efficiencies and installation factors. They **must not be represented as EN 15316-4-3 test data** without an explicit method/evidence selection.

## Implemented Stage 6C.1 contract

`IVANCALC.Epb.Core.TechnicalSystems.En15316Part43FrozenContractValidator` validates an explicit static snapshot (`En15316Part43AuthoringSelection`) before any normative calculation. It enforces:

- Method 1–3 solar thermal versus Method 4–6 PV separation.
- Canonical device, physical geometry and positive area identity.
- Source-backed product/measurement/national evidence and irradiation source.
- Static Zone Manager provenance only — Calculate does not resolve new static assumptions.
- Heating/DHW service owner for solar thermal, building-electricity-bus service for PV.
- EN 15316-5 thermal storage owner for solar thermal, never confused with PV electrical storage.
- Hourly climate for Method 3 and Method 6.
- Unique generator/device auxiliary ownership versus distribution, with no double counting.
- Informative Annex B defaults are never silently selected.
- Explicit frozen `NO_H5056_POSTING` boundary so that an unimplemented solar/PV calculation cannot be credited by an existing H5056/H5050 path.

A separate `.NET 8` C# console suite verifies 13 cases, including negative cases. This is **foundational integration**, not a completed numerical replacement. To connect it to the native UI, the next stage must add explicit Zone Manager authoring, bind the selected method to actual generator IDs and evidence, port verified numerical procedures and prove service/carrier conservation before permitting any H5056/H5050 replacement.

## Unresolved normative-source conflicts

The supplied v0.8 documentation flags the final-standard Formula (58) dimensional ambiguity, Formulae (59)/(60) auxiliary units and branches compared with TR Table 9, Method 2 `Hloop` mismatch (5.65 from final Eq. 34 vs 5.73 in TR), and missing informative Table B.2 cell. No new executable alternative literal formula or invented coefficient has been created. Source conflicts remain traceable in the bundled `docs/limitations.md` and companion-TR audit.

## Verification

- 501 Python reference tests: PASS.
- Stage 6C.1 frozen contract: 13/13 PASS.
- Monolithic `.NET 8` stub build: 0 errors, 0 warnings.
- EPB native Rhino 8 test and independent original-standard formula audit: NOT PERFORMED.
- Real solar thermal/PV numerical energy posting to H5056/H5050: NOT IMPLEMENTED in Stage 6C.1.
