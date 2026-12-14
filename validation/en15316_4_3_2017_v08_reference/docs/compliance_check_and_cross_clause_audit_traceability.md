# Clause 8 compliance check and cross-clause audit — v0.7

## Source closure

Clause 8 was re-inspected directly in the user-supplied `BS EN 15316-4-3-2017.pdf` and visually verified on PDF page 56 (printed page 54). The local source binary has SHA-256 `fcc2ddc6a391ae97b21d90a6d8fe80ef3a3739c8c74ee61b7c1ace8931b1ca40`; the PDF is not redistributed in this package.

## Clause 8 implementation boundary

- Method 1 records availability of solar-system test results; product labelling is a source preference, not made a hard failure.
- Methods 2 and 3 accept either source-permitted default component specifications or product-indicated component specifications; product data are reported as the higher-accuracy basis without inventing an accuracy increment.
- Methods 4 and 5 record availability of photovoltaic-system test results.
- Method 6 additionally performs the annual comparison of orientation irradiation sums with annual horizontal global irradiation. The source phrase “same range or order” has no numerical tolerance/range definition, so v0.7 reports ratios/order diagnostics and requires qualitative review instead of fabricating pass/fail.

## Cross-clause audit chain

For each Method 1-6, `data/method_cross_clause_map.json` traces:

`Clause 6 input tables -> implemented equations -> Clause 6 output tables -> Clause 7 quality control -> Clause 8 compliance-check evidence`

External/runtime evidence remains explicit and does not become a local software PASS merely by being named.

## Non-claim

This package supports source-bounded evidence checking and traceability. It does not issue certification, a legal compliance determination, or a “Fully compliant with the standard” statement.
