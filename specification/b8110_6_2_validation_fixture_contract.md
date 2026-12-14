# ÖNORM B 8110-6-2:2025-10 validation fixture contract

## Purpose

This release converts every normative result table in sections 4.2, 5.2 and 6.2 into machine-readable validation fixtures.

The fixture is an **oracle**, not a second implementation of B 8110-6-1. It contains only:
- source identity and table references;
- sufficient object/variant metadata to identify the normative case;
- the displayed monthly target values;
- the displayed annual specific indicators;
- explicit external-module dependencies.

No fixture contains a formula for reproducing the expected result.

## Coverage

Eight variants are transcribed:

- `B8110_6_2_EFH_V1`
- `B8110_6_2_EFH_V2`
- `B8110_6_2_MFH_V1`
- `B8110_6_2_MFH_V2_1`
- `B8110_6_2_MFH_V2_2`
- `B8110_6_2_MFH_V2_3`
- `B8110_6_2_NWG_V1`
- `B8110_6_2_NWG_V2`

The oracle contains:
- 32 heating-demand monthly vectors;
- 2 cooling-demand monthly vectors;
- 4 external-cooling-demand monthly vectors;
- 456 monthly displayed values;
- 38 annual specific indicators.

## Rounding contract

B 8110-6-2 states that monthly values are displayed with two decimals and annual sums are rounded only after summation.

Therefore validation must compare:
1. each unrounded candidate monthly value against the interval represented by the displayed two-decimal oracle;
2. the annual specific value computed from unrounded monthly values against the displayed annual oracle.

The comparator uses a half-open interval of ±0.005 around each displayed value with a small floating-point guard. It does not first sum the rounded monthly oracle values to manufacture an annual target.

## External dependency boundary

Cases 3 and 4 require `QTW,beh` from H 5056-2 equipment 1. Non-residential lighting depends on H 5059.

Those transfers are not fabricated in this B 8110 release. The release gate therefore distinguishes:
- **fixture completeness** — all B 8110-6-2 targets are transcribed and structurally audited;
- **solver conformance** — a candidate result bundle produced by the actual calculation pipeline must be supplied and compared against the oracle.

A release is not promoted to validated baseline when candidate evidence is missing.

## Source references

- EFH: B 8110-6-2, tables 1–5.
- MFH: B 8110-6-2, tables 6–12.
- NWG: B 8110-6-2, tables 13–21.
