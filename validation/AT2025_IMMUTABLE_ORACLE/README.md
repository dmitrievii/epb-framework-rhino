# AT2025 immutable Part-2 validation/oracle corpus

This directory is validation-only evidence for Phase 0. It contains independently transcribed source tables and semantic oracle cells for H 5050-2, H 5056-2 and H 5058-2. Production calculation code must never read these targets.

## Cardinality

- H 5050-2: 44 result sets / 132 numbered tables; 3224 energy-table cells + 936 certificate metrics.
- H 5056-2: 38 result tables / 113 monthly HEB vectors / 1356 monthly cells / 113 annual specific indicators.
- H 5058-2: 8 validation states / 16 result tables / 1344 monthly cells / 112 published sums.

## Immutability

`ORACLE_LOCK.sha256` locks every file in this directory. `verify_phase0_immutable_oracle.py` verifies source PDF hashes, cardinalities and the lock.

## Rounding

H5056 annual specific HEB is verified from the unrounded sum represented by the source monthly values in the PDF display; all 113 published annual indicators close at the documented 2-decimal level. H5058 published sums are independently rounded after underlying summation, so displayed monthly values may differ from the published sum by a few hundredths; this is preserved rather than 'corrected'.
