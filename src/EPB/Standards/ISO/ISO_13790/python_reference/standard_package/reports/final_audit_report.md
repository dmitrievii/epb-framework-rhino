# ISO 13790 final whole-package audit

## Summary

- Equations, non-header rows: 153
- Equations implemented: 153
- Equation unresolved rows: 0
- Tables, non-header rows: 35
- Tables implemented as Python data or validation references: 33
- Tables explicitly classified as no-code/documentation: 2
- Table unresolved rows: 0
- Overall audit pass: True

## Explicit no-code classifications

| Audit ID | Classification | Reason |
|---|---|---|
| TBL_1 | no_code_documentation | Symbols and units table: treated as documentation/symbol dictionary, not executable equation logic. |
| TBL_2 | no_code_documentation | Subscripts table: treated as documentation/naming convention, not executable equation logic. |

## Unresolved rows

None. Every non-header equation/table inventory row is implemented or explicitly classified as no-code/documentation.

## EN 15265 integration readiness

This package contains a data contract and loader for the EN 15265 Test Case 6 hourly climate data needed to reproduce Annex J Table J.3 from raw hourly inputs. The actual EN 15265 hourly climate file is not bundled. Place it under `data/en15265/` using the documented CSV schema, then run `python main.py`.
