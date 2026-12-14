# Limitations — v0.8_companion_TR_validation_and_external_reference_resolution

- The package does not issue certification or a legal compliance determination. Clause 8 is implemented as a source-bounded evidence/check procedure.
- Clause 8.2.3 says annual orientation irradiation sums should be in the “same range or order” as annual global horizontal irradiation, but gives no numerical threshold. v0.8 performs and reports the comparison; standard-derived pass/fail remains undefined.
- The supplied CEN/TR 15316-6-6:2017 is informative and explicitly contains no normative provision. Its Clause 12 states that no validation-test results are available and gives no numerical tolerance, so its worked examples are `implemented_as_validation_reference` rather than normative PASS cases.
- The companion TR lists three `.xlsm` calculation files in Clause 11 and states that its examples are processed by those sheets. Those spreadsheets are not supplied; hidden precision and spreadsheet-specific behavior remain `external_reference_required`.
- Method 2 companion examples expose source-version conflicts with the final standard, including the printed `Hloop = 5.73 W/(m²·K)` versus 5.65 from the final Formula (34) and conflicting printed `Vsto;sol` values.
- Method 3 Table 9 applies auxiliary pump/controller branching opposite to the final Clause 6.1.3.4.3 text and prints Wh-magnitude numerics in a column labelled kWh. The final-standard core is not modified to mimic the TR.
- Formula (58) remains explicitly unit-normalized; Formulae (59)-(60) retain explicit W·h-to-kWh conversion because the final printed presentation is not dimensionally self-contained.
- The published informative Table B.2 omits one worst-case `a1` value; the cell remains `null` pending authoritative external clarification.
- Method 3 storage physics remains external EN 15316-5 / M3-7/M8-7 functionality; only the source coupling/orchestration is implemented here.
- Annex A.3.3 permits alternative finalization criteria but gives no numerical change-rate criterion/tolerance.
- Normative Annex A application/national choices are not populated automatically from informative Annex B defaults.
