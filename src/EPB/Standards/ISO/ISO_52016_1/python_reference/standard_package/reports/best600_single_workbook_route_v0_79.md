# BESTEST600 single-workbook route — v0.79

Package version: `v0.79_best600_v293_or_v230_single_workbook_route`

## Source decision

Selected source: `v3_00_calculated_workbook_from_official_demo_archive`

The v2.30 BESTEST600 workbook is treated as input-only. The available v3.00 calculated workbook is registered as the single workbook containing both cached inputs and outputs.

## Cached workbook targets

- Annual heating: 5384.667145 kWh
- Annual cooling: 8041.145969 kWh
- Annual average operative temperature: 23.278966 °C
- Peak heating: 4303.916524 W, Jan 4 hour 2
- Peak cooling magnitude: 6743.040731 W, Oct 16 hour 13

## Clause 7.2 screening

Status: `screening_only_not_final_pass_fail_validation`

| Metric | Cached workbook | Clause 7.2 reference | Difference | Relative difference |
|---|---:|---:|---:|---:|
| annual_heating_need_kwh | 5384.667145 | 5133.000000 | 251.667145 | 4.903 % |
| annual_cooling_need_kwh | 8041.145969 | 7503.000000 | 538.145969 | 7.172 % |

## Claim gates

- BEST600 cached source registered: `True`
- Package solver equivalence claim allowed: `False`
- Final multi-case Clause 7.2 claim allowed: `False`

No Excel VBA macro execution, package time-loop equivalence, final multi-case Clause 7.2 validation, or legal certification is claimed in v0.79.
