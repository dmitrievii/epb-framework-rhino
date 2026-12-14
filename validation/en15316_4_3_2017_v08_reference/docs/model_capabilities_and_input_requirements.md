# Model capabilities and input requirements — v0.8_companion_TR_validation_and_external_reference_resolution

## Available calculation surfaces

All 102 registered equation rows are implemented. Main Method 1/2/3 and PV equation kernels, Annex A/B equation helpers, source-closed Annex F branches, table/reference data, the source-default Method 3 four-pass collector/storage protocol, Clause 7 reporting/quality-control logic, Clause 8 evidence-check logic, and the Method 1-6 cross-clause traceability audit are available.

Method 3 now emits the Table 14 coupling fields across four calls, flags iteration 3 as final, applies the final storage-request cap, consumes storage feedback, and evaluates final auxiliary/recoverable-loss outputs. Storage physics itself remains an external callback.

## Input requirements

Public physical arguments use unit-bearing names. Product properties, national/application choices, climate series, regulatory test results, EPB-module outputs, and storage-module state are caller inputs unless the cited source relation provides the value. Method 3 requires a 1 h calculation interval.

Clause 7 Methods 2/3 now have a package-local replay of the supplied CEN/TR 15316-6-6 worked examples. Because the TR is informative and Clause 12 provides no validation results/tolerance, the replay is reported as review-required validation-reference evidence rather than a normative PASS. The three Clause 11 spreadsheets remain external. Method 1 still requires a test-report reference. PV quality checks require the factor tables/series specified by the source.

## Runnable examples

- `minimal_case_example.json`: audit-only runner check.
- `core_equation_smoke_case.json`: monthly PV equation smoke calculation.
- `table_lookup_case.json`: traceable table lookup.
- `annex_f_auxiliary_case.json`: Annex F auxiliary procedure smoke calculation.
- `remaining_source_blockers_case.json`: v0.5 equation/source-blocker closure replay.
- `method3_iteration_quality_control_case.json`: four-pass Method 3 storage-interface and Clause 7 Method 3 reporting smoke case.
- `compliance_cross_clause_case.json`: Clause 8 Method 6 evidence/comparison plus all-method package-local cross-clause audit.
- `companion_tr_validation_case.json`: replay of CEN/TR 15316-6-6 Method 2/3 worked-example references with explicit source-conflict reporting and no invented tolerance.

The companion-TR case is an informative validation-reference replay. Other examples are software verification cases; none creates a normative acceptance criterion not present in the source.

## Clause 8 input requirements

Method 1 requires availability of solar-system test results; product labelling is a preference. Methods 2/3 require either default or product-indicated component specifications. Methods 4-6 require photovoltaic-system test results. Method 6 additionally requires annual orientation irradiation sums and annual horizontal global irradiation for the source comparison; qualitative review remains necessary because no numerical “same range or order” threshold is defined.
