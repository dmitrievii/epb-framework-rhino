# BS EN 15316-4-3:2017 audit package — v0.8_companion_TR_validation_and_external_reference_resolution

This release resolves the supplied **PD CEN/TR 15316-6-6:2017 / CEN/TR 15316-6-6:2017** as the companion validation/explanation source required by Clause 7.1.2-7.1.3. The Technical Report is informative, explicitly contains no normative provision, and its Clause 12 states that no validation-test results are available. v0.8 therefore replays the worked examples as validation references and records cross-document conflicts without inventing a tolerance or changing the final-standard equation kernels to mimic draft/spreadsheet behavior.

## Run

```bash
python main.py
python -m pytest -q
python run_case.py examples/companion_tr_validation_case.json
```

All earlier runnable examples remain supported and have been version-bumped to v0.8.

## v0.8 scope

- Exact companion-TR PDF identity recorded; neither source PDF is redistributed.
- Method 2 Tables 7 and 8 replayed against final-standard Formulae (14)-(16), (29)-(35), (44)-(45) where source-visible inputs permit.
- Method 3 Table 9 final rows replayed against Formulae (52)-(57) and (61).
- Formula (58) dimensional/replay ambiguity retained explicitly.
- Formulae (59)/(60) auxiliary branch and unit conflict between final standard and Table 9 explicitly audited.
- Technical Report formula-number drift and Method 2 Hloop/Vsto;sol conflicts recorded.
- Clause 11 spreadsheet filenames registered as unresolved external dependencies.
- Clause 12 "No results are available" preserved; validation pass/fail is **NOT_ASSESSED_NO_SOURCE_TOLERANCE**.

## Required implementation wording

Implemented and tested the selected equations, tables, and procedures from BS EN 15316-4-3:2017, with traceability and validation status documented in the audit report.
