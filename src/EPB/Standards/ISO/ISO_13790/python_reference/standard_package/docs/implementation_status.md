# ISO 13790:2008 implementation status

Package version: `v0.21_model_documentation_and_input_schemas`

## Implemented blocks

| Block | Implemented |
|---|---:|
| Clause 6 — Boundaries, zones and area handling | Eq. (1)--(2) |
| Clause 7 — Energy need procedure completion | Eq. (3)--(15) via core primitives and completion helpers |
| Clause 8 — Transmission heat transfer | Eq. (16)--(19), Table 4 |
| Clause 9 — Ventilation heat transfer | Eq. (20)--(33), Table 5 |
| Clause 10 — Internal heat gains | Eq. (34)--(39), Table 6 |
| Clause 11 — Solar heat gains | Eq. (40)--(51), Table 7 |
| Clause 12 — Dynamic parameters | Eq. (52)--(66), Tables 8--12 |
| Clause 13 — Indoor conditions | Eq. (67)--(72), Table 13 |
| Clause 14 — Energy use | Eq. (73)--(78), Table 14 |
| Clause 15 — Report | Report schema, report validation helpers, dynamic-method decomposition helpers |
| Annex A — Parallel routes in normative references | Table A.1, CEN/elsewhere route selector, CEN document checks |
| Annex B — Multi-zone thermal coupling | Eq. (B.1)--(B.4) |
| Annex C — Simple-hourly 5R1C | Eq. (C.1)--(C.13) |
| Annex D — Alternative monthly cooling formulation | Eq. (D.1)--(D.2) |
| Annex E — Special elements | Eq. (E.1)--(E.21), Tables E.1--E.2 |
| Annex F — Climate-related data | Table F.1, climate input contracts, monthly aggregation helpers |
| Annex G — Simplified methods and standard input data | Eq. (G.1)--(G.7), Tables G.1--G.12 |
| Annex H — Accuracy of the method | Table H.1, quality/uncertainty/validation diagnostic helpers |
| Annex I — Utilization-factor derivations | Eq. (I.1)--(I.28) |
| Annex J — Worked example | Tables J.1--J.5 as validation/reference data; monthly method validation helper |
| Annex K — Flow charts | Figure K.1--K.6 metadata and balance-accounting helpers |
| Final package audit | All non-header equation/table rows classified |
| EN 15265 integration scaffold | 8760-hour CSV schema, loader, validators, Annex J Table J.3 comparison hook |
| Model capabilities and input requirements | Formal documentation and JSON input schemas for monthly and simple-hourly cases |

## Final whole-package audit result

```text
Equations, non-header rows: 153
Equations implemented: 153
Equation unresolved rows: 0
Tables, non-header rows: 35
Tables implemented as Python data or validation references: 33
Tables explicitly classified as no-code/documentation: 2
Table unresolved rows: 0
Overall audit pass: True
```

Explicit no-code classifications:

| Audit ID | Reason |
|---|---|
| TBL_1 | Symbols and units table: documentation/symbol dictionary, not executable equation logic. |
| TBL_2 | Subscripts table: documentation/naming convention, not executable equation logic. |

## Current validation result

`python main.py` returns:

```text
Clause 6 self-checks: 7/7 pass
Clause 7 self-checks: 15/15 pass
Clause 8 self-checks: 9/9 pass
Clause 9 self-checks: 18/18 pass
Clause 10 self-checks: 14/14 pass
Clause 11 self-checks: 21/21 pass
Clause 12 self-checks: 11/11 pass
Clause 13 self-checks: 16/16 pass
Clause 14 self-checks: 12/12 pass
Clause 15 self-checks: 7/7 pass
Annex A self-checks: 8/8 pass
Annex B self-checks: 10/10 pass
Annex D self-checks: 6/6 pass
Annex E self-checks: 13/13 pass
Annex F self-checks: 9/9 pass
Annex G self-checks: 19/19 pass
Annex I self-checks: 20/20 pass
Annex H self-checks: 12/12 pass
Annex K self-checks: 10/10 pass
EN 15265 integration self-checks: 4/4 pass
Final whole-package audit: 188/188 rows implemented or explicitly no-code; unresolved=0
Annex C self-checks: 3/3 pass
Monthly heating: 12/12 rows pass with 2 kWh tolerance
Monthly cooling: 12/12 rows pass with 2 kWh tolerance
Implemented inventory equation rows: 153/154
```

The `153/154` line still includes the header artifact in the original first-pass equation inventory. The final audit filters header rows and therefore reports `153/153` implemented non-header equation rows.

`python -m pytest -q` returns:

```text
169 passed
```

## EN 15265 integration status

The package is ready to accept the EN 15265 Test Case 6 hourly climate data file:

```text
data/en15265/en15265_case6_hourly.csv
```

A blank schema template is provided at:

```text
data/en15265/en15265_case6_hourly_template.csv
```

The actual EN 15265 hourly data are not bundled. After adding them, run `python main.py` and inspect the `en15265_integration_status` block in `reports/validation_report.json`.
