# ISO 13790:2008 audit package

Audit-driven Python implementation scaffold for ISO 13790:2008.

## Run

```bash
python main.py
```

The run creates:

- `reports/validation_report.md`
- `reports/validation_report.json`
- `reports/final_audit_report.md`
- `reports/final_audit_report.json`
- `reports/final_audit_classification_matrix.csv`

Optional tests:

```bash
python -m pytest -q
```

## Current implementation status

Implemented:

- Clause 6 boundaries, zones and area handling:
  - Eq. (1)--(2)
  - single-zone criteria, uncoupled/coupled routing, conditioned floor-area consistency helpers
- Clause 7 building energy need for space heating and cooling:
  - Eq. (3)--(15)
  - Table 3 as explicit Python data
- Clause 8 heat transfer by transmission:
  - Eq. (16)--(19)
  - Table 4 as explicit Python data
- Clause 9 heat transfer by ventilation:
  - Eq. (20)--(33)
  - Table 5 as explicit Python data
- Clause 10 internal heat gains:
  - Eq. (34)--(39)
  - Table 6 as explicit Python data
- Clause 11 solar heat gains:
  - Eq. (40)--(51)
  - Table 7 as explicit Python data
- Clause 12 dynamic parameters:
  - Eq. (52)--(66)
  - Tables 8--12 as explicit Python data
- Clause 13 indoor conditions:
  - Eq. (67)--(72)
  - Table 13 as explicit Python data
- Clause 14 energy use for space heating and cooling:
  - Eq. (73)--(78)
  - Table 14 as explicit Python data
- Clause 15 report:
  - report schema and validation helpers
  - dynamic/simple-hourly reporting decomposition helpers
- Annex A parallel routes in normative references:
  - Table A.1 as explicit Python data
  - CEN/elsewhere route selector and CEN document checks
- Annex B multi-zone calculation with thermal coupling:
  - Eq. (B.1)--(B.4)
  - simple-hourly coupled-zone boundary helpers
  - generic monthly coupled-zone iteration controller
- Annex C full simple-hourly 5R1C method:
  - Eq. (C.1)--(C.13)
- Annex D alternative monthly cooling formulation:
  - Eq. (D.1)--(D.2)
- Annex E special elements:
  - Eq. (E.1)--(E.21)
  - Tables E.1--E.2 as explicit Python data
- Annex F climate-related data:
  - Table F.1 period lengths as explicit Python data
  - monthly/hourly climate-data contracts
  - non-leap 8760 h aggregation helpers
  - weather-station metadata validation
- Annex G simplified methods and standard input data:
  - Eq. (G.1)--(G.7)
  - Tables G.1--G.12 as explicit Python data/defaults
  - thermal-bridge surcharge, nocturnal insulation, night-ventilation defaults
  - glazing/curtain defaults, movable shading, external-obstacle shading, occupancy/internal-gain defaults
- Annex H accuracy of the method:
  - Table H.1 annual RMS deviation data
  - quality-aspect, error-analysis, validation-scope and measured/calculated warning helpers
- Annex I utilization-factor derivations:
  - Eq. (I.1)--(I.28)
  - black-box derivation, monthly-to-seasonal conversion, fixed season checks, overheating/degree-day contrast helpers
- Annex K flow charts:
  - Figure K.1--K.6 metadata
  - heating/cooling balance decomposition and system accounting helpers
- Annex J monthly-method validation arithmetic from Tables J.4 and J.5 with 2 kWh tolerance due printed-table rounding.
- Annex J Table J.3 simple-hourly reference outputs stored as data.
- Final whole-package audit: all non-header equation/table rows classified as implemented or explicitly no-code.
- EN 15265 integration scaffold: 8760-hour CSV schema, loader, validators, and Annex J Table J.3 comparison hook.

## Current validation snapshot

- Full test suite: 167/167 pass.
- Final whole-package audit: 188/188 non-header equation/table rows implemented or explicitly no-code.
- Non-header equation rows: 153/153 implemented.
- Non-header table rows: 33 implemented as Python data/reference data; 2 explicitly no-code/documentation.
- Legacy inventory count still displays 153/154 because the original first-pass equation inventory includes one header artifact.

## EN 15265 hourly climate integration

True Annex J simple-hourly reproduction from raw hourly inputs requires the EN 15265 hourly climate data. Add the data as:

```text
data/en15265/en15265_case6_hourly.csv
```

A blank template is provided at:

```text
data/en15265/en15265_case6_hourly_template.csv
```

Then run `python main.py` and inspect `reports/validation_report.json`.


## Model documentation and input schemas

Version v0.21 adds formal package documentation and machine-readable JSON schemas for two user-facing case types:

- `docs/model_capabilities_and_input_requirements.md`
- `schemas/monthly_case.schema.json`
- `schemas/simple_hourly_5r1c_case.schema.json`
- `examples/monthly_case_example.json`
- `examples/simple_hourly_5r1c_case_example.json`

The schemas define the minimum calculable input contracts for one monthly aggregated heat-balance case and one Annex C simple-hourly 5R1C case.

## Important note

This package is not a certified implementation of ISO 13790. It is a traceable development package. The audit inventory lists all detected equations and tables and the report shows implementation coverage.

## v0.20 EN 15265 integration

Version v0.20 includes the user-provided EN 15265 hourly climate extraction as `data/en15265/en15265_case6_hourly.csv`. Running `python main.py` now validates the climate file, checks the monthly climate aggregation against ISO 13790 Annex J Table J.2, and runs the Annex C 5R1C simple-hourly calculation path against Table J.3.
