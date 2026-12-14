# Table and reference-data traceability — carried into v0.4_annex_equations_and_procedures

## Separation rule

Normative Annex A application/national choices and informative Annex B/C/F values are separate datasets and separate APIs. No informative value is silently promoted to a normative choice.

## Implemented data surfaces

- Main-body Tables 6-29: machine-readable input/output/parameter/range contracts.
- Annex A: populated identifiers/schemas plus Table A.24 load-profile data.
- Annex B: source-closed informative tables except B.2 and B.22.
- Annex C: C.1-C.4 informative PV references.
- Annex F: F.2, F.4, F.5, F.6 informative reference tables.

## Explicit blockers

- B.2: one worst-case collector `a1` cell is not unambiguously exposed by supplied text extraction.
- B.22: one Ecodesign/EU monthly irradiance cell remains typographically ambiguous.
- F.1: mixed prescribed settings include expressions and are deferred to a procedure-focused phase.
- F.3: monthly irradiance row inherits the unresolved source typography.

## Preserved source tension

Annex C Table C.3 contains an informative peak-power coefficient of 0.035 kW/m2 for “other thin film layers”, while main Table 28 states a Method 6 technical-data validity interval beginning at 0.04 kW/m2. v0.3 records both values and does not reconcile them silently.

## v0.4 delta

Annex F Tables F.1 and F.3 are now source-backed implemented data surfaces. Annex B Tables B.2 and B.22 remain incomplete and are not exposed as complete lookups.
