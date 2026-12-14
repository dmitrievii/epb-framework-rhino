# BESTEST940 v2.93 neutral input extraction and cached-output comparison — v0.74

Workbook: `Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm`
Case: `BESTEST940`
Input workbook copied into calculation workbook: `ISO_52016-1_INPUT_v2.30_BESTEST940_2023-11-21.xlsx`
Climate workbook copied into calculation workbook: `Demo_ISO_52010-1_Output_DRYCOLD_TMY_2019-11-19_8_planes.xlsx`

## Neutral input extraction

- Useful floor area: 48.0 m²
- Air volume: 129.6 m³
- Extracted active elements: 7
- Full-year hourly rows: 8760

## Package post-processing comparison from cached Output_t

- Status: `passed_cached_hourly_to_monthly_postprocessing_check`
- Package annual heating from cached Output_t: 1289.1894698920553 kWh
- Package annual cooling from cached Output_t: 3216.7755731418224 kWh
- Max monthly heating difference vs cached Output_m: 2.2737367544323206e-13 kWh
- Max monthly cooling difference vs cached Output_m: 6.821210263296962e-13 kWh

## Full thermal solver gate

- Status: `blocked_not_executed_in_v0_74`
- Reason: The workbook input basis is now in a neutral schema, and cached hourly Output_t postprocessing is reproduced. The package thermal solver is still not bound to the complete BEST940 workbook input route, including the 744 h initialization period, full element solar series, ground-floor virtual-temperature route, and exact matrix time-loop execution.

No Excel VBA macro was executed and no final Clause 7.2 validation/certification is claimed.
