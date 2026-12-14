# Validation Report — v0.8 companion TR replay

Standard: **BS EN 15316-4-3:2017**

Companion source: **PD CEN/TR 15316-6-6:2017 / CEN/TR 15316-6-6:2017**

Status: **COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE**

The Technical Report is informative and explicitly contains no normative provision. Clause 12 states that no validation-test results are available; no numerical acceptance tolerance is therefore invented.

## Replay cases

### TR-M2-EXAMPLE_1

Reference: CEN/TR 15316-6-6:2017, 8.1.2.1, Table 7, printed pp. 25-26 / PDF pp. 27-28

Pass/fail: **NOT_ASSESSED_NO_SOURCE_TOLERANCE**

Software replay status: **PARTIAL_MATCH_WITH_CROSS_DOCUMENT_CONFLICTS**

Printed-precision matches: 37 / 52

Printed-precision matching is software replay evidence only. The TR is informative, Clause 12 gives no validation results/tolerance, and hidden spreadsheet precision is unavailable.

### TR-M2-EXAMPLE_2

Reference: CEN/TR 15316-6-6:2017, 8.1.2.2, Table 8, printed p. 27 / PDF p. 29

Pass/fail: **NOT_ASSESSED_NO_SOURCE_TOLERANCE**

Software replay status: **PARTIAL_MATCH_WITH_CROSS_DOCUMENT_CONFLICTS**

Printed-precision matches: 26 / 52

Printed-precision matching is software replay evidence only. The TR is informative, Clause 12 gives no validation results/tolerance, and hidden spreadsheet precision is unavailable.

### TR-M3-EXAMPLE-1

Reference: CEN/TR 15316-6-6:2017, 8.1.3.1, Table 9, printed pp. 28-29 / PDF pp. 30-31

Pass/fail: **NOT_ASSESSED_NO_SOURCE_TOLERANCE**

Software replay status: **CORE_FORMULAE_MOSTLY_MATCH_PRINTED_PRECISION_WITH_AUXILIARY_BRANCH_UNIT_CONFLICT**

Printed-precision matches: 61 / 72

Formulae (52)-(57) and (61) substantially replay the visible Table 9 values. Auxiliary Formulae (59)/(60) conflict in both branch direction and unit magnitude; Formula (58) remains diagnostically ambiguous without the spreadsheet/hidden precision.

## Cross-document conflicts

- **TR-M2-HLOOP** — Method 2 Tables 7/8 print Hloop = 5.73 W/(m2 K), while final EN 15316-4-3 Formula (34) evaluated from the displayed a1=3.50, a2=0.01, Hloop;p=7.0 W/K and Asol=4.0 m2 gives 5.65 W/(m2 K). No hidden-precision source is available.
- **TR-M2-VSTO-SOL** — The printed Vsto;sol entries in Method 2 Tables 7/8 do not agree with the final Formula (30) values implied by the same table inputs and the printed fsto results. The replay derives Vsto;sol=150 L for SER example 1 and 120 L for PAR example 2.
- **TR-M3-AUX-BRANCH** — Table 9 uses 31.00 when Qsol;loop;out is positive and 2.00 when it is zero, corresponding to pump+controller when circulating and controller-only when stopped. Final EN 15316-4-3 Clause 6.1.3.4.3 states the opposite branch condition for Formulae (59)/(60).
- **TR-M3-AUX-UNIT** — Table 9 labels Wsol;aux as kWh but prints 2.00 and 31.00 for 2 W and 31 W over one hour, i.e. Wh-magnitude numeric values without /1000. The package core retains explicit W h to kWh normalization.
- **TR-M3-F58-UNIT** — Formula (58) remains dimensionally non-self-contained with Q in kWh, mass flow in kg/s and cw in J/(kg K). Table 9 iteration progression is closer to literal numeric evaluation than to SI-normalized evaluation, but hidden spreadsheet precision prevents an auditable exact reconstruction from the report alone.
- **TR-NO-VALIDATION-RESULTS** — CEN/TR 15316-6-6 Clause 12 explicitly states that no validation-test results are available; therefore the worked examples are validation references, not a published acceptance/tolerance set.

## Remaining external dependencies

- CEN/TR 15316-6-6 Clause 11 accompanying spreadsheets: EN 15316-4-3 method 1.xlsm, method 2.xlsm, and method 3.xlsm are not supplied.
- EN 15316-5 storage-module physics remains external to Method 3.
- Normative Annex A national/application choices remain caller/national inputs.
- Published EN 15316-4-3 Annex B Table B.2 missing worst-case a1 cell remains unresolved.
