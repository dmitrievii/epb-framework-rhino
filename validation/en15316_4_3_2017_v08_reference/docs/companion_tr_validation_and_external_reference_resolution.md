# Companion TR validation and external-reference resolution — v0.8

## Source status

The supplied companion document is PD CEN/TR 15316-6-6:2017 / CEN/TR 15316-6-6:2017. Its Clause 1 states that it supports understanding, use and national adaptation of EN 15316-4-3 and contains no normative provision. Clause 8 contains worked examples, Clause 11 lists three accompanying spreadsheets, Clause 12 states that no validation-test results are available, and Clause 13 states that there are no quality issues.

## Validation interpretation

Clause 7.1.2 and 7.1.3 of BS EN 15316-4-3 require Method 2 and Method 3 calculation models to be validated for examples in the accompanying Technical Report. v0.8 resolves the missing reference by importing the worked-example values as `implemented_as_validation_reference`. Because the TR supplies no validation results or tolerance, package cases report `NOT_ASSESSED_NO_SOURCE_TOLERANCE`. Matching to visible decimal precision is a software replay diagnostic only.

## Method 2 findings

- Formula (16) collector area, Formula (29) storage factor, Formula (32) backup-storage losses where applicable, and Formulae (44)/(45) solar auxiliary energy replay the visible example values closely/to printed precision.
- The final Formula (34) gives Hloop = 5.65 W/(m²·K) from the printed inputs; Tables 7/8 print 5.73. No hidden spreadsheet precision is available to resolve that difference.
- The printed `Vsto;sol` values conflict with final Formula (30) and with the examples' own printed `fsto` behavior: the final-standard derivation gives 150 L for example 1 and 120 L for example 2.
- Example 2 also exposes a version drift around the backup-storage-loss addition to `Qsol;ls;us`: final Formula (35) therefore does not reproduce the printed Y sequence.
- The TR's formula reference numbers for Hloop/X/Y/Qtmp/ftmp/Qsol;st;ls and Qbu;st;ls do not align with the final published standard; the package stores a semantic crosswalk by symbol rather than silently renumbering the source.

## Method 3 findings

- Final-row Formulae (52)-(57) and (61) substantially reproduce Table 9 to printed precision.
- Table 9 uses 31.00 when loop output is positive and 2.00 when zero, i.e. pump+controller while circulating and controller-only while stopped. Final Clause 6.1.3.4.3 states the opposite branch condition.
- Table 9 labels these auxiliary values kWh but prints Wh-magnitude numerics (2 W·h -> 2.00, 31 W·h -> 31.00). The core implementation keeps the explicit /1000 conversion documented since v0.5.
- Formula (58) remains dimensionally ambiguous. The TR progression does not provide enough hidden precision/storage information to supersede the explicit SI-normalized implementation.

## External references remaining

The three spreadsheets listed by CEN/TR Clause 11 are not supplied. They are now the principal validation-resolution dependency because the TR states that its examples were processed by those sheets. The EN 15316-5 storage model, national/application choices, and the published Table B.2 missing cell also remain external/unresolved as already documented.
